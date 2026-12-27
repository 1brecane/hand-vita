#!/usr/bin/env python3
"""Translates the game's Direct3D shader programs (DXBC) into Cg for the PS Vita.
Usage: traduci_effetti.py <folder RADICAL_DXBC_DUMP wrote> <out folder> [--hlsl <folder>]
--hlsl also writes the same bodies with Direct3D declarations, one <id>.hlsl per program: compiled back
(tools/prova_effetti.sh) they draw on the PC in place of the originals, so pictures tell whether a translation is right.
Writes <out>/cg-programs.txt (work/radical/docs/vita-shaders.md) and one .cg per program.

D3D registers hold untyped bits; Cg has floats. Each register component carries a kind while the code is read in order:
'b' for a comparison's result (kept as 0 or 1, not as a bit mask), 'i' for an integer (kept as its value), else 'f'."""
import os, re, struct, sys
from collections import Counter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from alleggerisci import light
C = 'xyzw'
OPS = dict(enumerate('''add and break breakc call callc case continue continuec cut default deriv_rtx deriv_rty discard div dp2 dp3 dp4 else
emit emitthencut endif endloop endswitch eq exp frc ftoi ftou ge iadd if ieq ige ilt imad imax imin imul ine ineg ishl ishr itof label ld
ld_ms log loop lt mad min max customdata mov movc mul ne nop not or resinfo ret retc round_ne round_ni round_pi round_z rsq sample sample_c
sample_c_lz sample_l sample_d sample_b sqrt switch sincos udiv ult uge umul umad umax umin ushr utof xor dcl_resource dcl_cb dcl_sampler
dcl_index_range dcl_gsout dcl_gsin dcl_maxout dcl_input dcl_input_sgv dcl_input_siv dcl_input_ps dcl_input_ps_sgv dcl_input_ps_siv dcl_output
dcl_output_sgv dcl_output_siv dcl_temps dcl_indexable_temp dcl_global_flags'''.split()))
OPS.update({122: 'deriv_rtx', 123: 'deriv_rtx', 124: 'deriv_rty', 125: 'deriv_rty', 129: 'rcp', 108: 'lod'})
INT = {'iadd', 'ieq', 'ige', 'ilt', 'imad', 'imax', 'imin', 'imul', 'ine', 'ineg', 'ishl', 'ishr', 'itof', 'udiv', 'ult', 'uge', 'umul', 'umad',
       'umax', 'umin', 'ushr', 'utof'}

PLAIN = bool(os.environ.get('EFFETTI_SEMPLICI'))  # 1: the programs as they are, not made lighter (alleggerisci.py)


class Unsupported(Exception): pass


class Operand:
    def __init__(s): s.neg = s.abs = False; s.idx = []; s.swz = [0, 1, 2, 3]; s.mask = None; s.imm = None


class Program:
    def __init__(self, path):
        self.id = os.path.basename(path)[:-5]
        d = open(path, 'rb').read()
        n = struct.unpack_from('<I', d, 28)[0]
        self.isgn, self.osgn, code = [], [], None
        for off in struct.unpack_from(f'<{n}I', d, 32):
            tag, size = d[off:off + 4], struct.unpack_from('<I', d, off + 4)[0]; b = d[off + 8:off + 8 + size]
            if tag in (b'ISGN', b'OSGN'):
                sig = []
                for i in range(struct.unpack_from('<I', b)[0]):
                    name, index, sysv, typ, reg, mask = struct.unpack_from('<6I', b, 8 + 24 * i)
                    sig.append((b[name:b.index(0, name)].decode(), index, sysv, typ, reg, mask & 15, mask >> 8 & 15))
                setattr(self, tag.decode().lower(), sig)
            elif tag in (b'SHDR', b'SHEX'): code = struct.unpack(f'<{size // 4}I', b)
        self.vertex = (code[0] >> 16) == 1
        self.consts, self.tex = [], []
        for l in open(path[:-5] + '.txt'):
            f = l.rstrip('\n').split('\t')
            if f[0] == 'constant': self.consts.append((f[1], int(f[2]), int(f[3]), int(f[4])))
            if f[0] == 'texture': self.tex.append((f[1], int(f[2]), int(f[3])))
        self.ins = []; self.icb = []; self.dims = {}; self.temps = 0; self.itemps = {}
        i = 2
        while i < code[1]:
            t = code[i]; op = OPS.get(t & 0x7ff, f'op{t & 0x7ff}')
            if op == 'customdata':
                ln = code[i + 1]
                if t >> 11 == 3: self.icb = code[i + 2:i + ln]
                i += ln; continue
            ln = t >> 24 & 127; end = i + ln; j = i + 1
            if t >> 31:
                while code[j] >> 31: j += 1
                j += 1
            if op == 'dcl_resource': self.dims[code[j + 1]] = t >> 11 & 31
            elif op == 'dcl_temps': self.temps = code[j]
            elif op == 'dcl_indexable_temp': self.itemps[code[j]] = code[j + 1]
            elif not op.startswith('dcl_') and op != 'nop':
                ops = []
                while j < end: o, j = self.operand(code, j); ops.append(o)
                self.ins.append((op, bool(t >> 13 & 1), bool(t >> 18 & 1), ops))
            i = end

    def operand(self, code, j):
        t = code[j]; j += 1; o = Operand(); o.type = t >> 12 & 255; o.n = (0, 1, 4, 0)[t & 3]
        if t >> 31:
            m = code[j]; j += 1
            if m & 63 == 1: o.neg = bool(m >> 6 & 1); o.abs = bool(m >> 6 & 2)
        if o.n == 4:
            mode = t >> 2 & 3
            if mode == 0: o.mask = [k for k in range(4) if t >> 4 + k & 1]
            elif mode == 1: o.swz = [t >> 4 + 2 * k & 3 for k in range(4)]
            else: o.swz = [t >> 4 & 3] * 4
        elif o.n == 1: o.swz = [0] * 4; o.mask = [0]
        if o.type == 4:
            k = 4 if o.n == 4 else 1; o.imm = list(code[j:j + k]); j += k
            if k == 1: o.imm *= 4
            o.swz = [0, 1, 2, 3]; return o, j
        for k in range(t >> 20 & 3):
            r = t >> 22 + 3 * k & 7; base, rel = 0, None
            if r in (0, 3): base = code[j]; j += 1
            if r in (2, 3): rel, j = self.operand(code, j)
            if r not in (0, 2, 3): raise Unsupported('index form')
            o.idx.append((base, rel))
        return o, j


def fnum(v):
    s = repr(v)
    if 'inf' in s or 'nan' in s: raise Unsupported('inf')
    return s if '.' in s or 'e' in s else s + '.0'


class Writer:
    def __init__(self, p, links):
        self.p, self.links = p, links; self.kind = {}; self.out = []; self.ind = 1; self.used_c = {}; self.used_t = {}; self.notes = set()
        self.inputs = {}; self.outputs = {}; self.used_in = set(); self.samplers = {}
        sig = p.isgn
        for name, index, sysv, typ, reg, mask, used in sig: self.inputs.setdefault(reg, []).append((name, index, sysv, mask, typ))
        for name, index, sysv, typ, reg, mask, used in p.osgn: self.outputs.setdefault(reg, []).append((name, index, sysv, mask))

    # ---- reading
    def comp(self, o, c, want):
        """One component of a source, as (expression without swizzle, letter or None, kind)."""
        k = o.swz[c]
        if o.type == 4:
            bits = o.imm[k]; f = struct.unpack('<f', struct.pack('<I', bits))[0]; small = bits and (bits < 1 << 16 or bits > 0xffff0000)
            if want == 'i' or small:
                v = bits - (1 << 32) if bits >> 31 else bits
                return fnum(float(v)), None, 'i'
            if f != f: return '1.0', None, 'b'
            return fnum(f), None, 'f'
        if o.type == 0: return f'r{o.idx[0][0]}', C[k], self.kind.get((o.idx[0][0], k), 'f')
        if o.type == 3: return f'x{o.idx[0][0]}[{self.index(o.idx[1])}]', C[k], 'f'
        if o.type == 1:
            reg = o.idx[0][0]; self.used_in.add(reg)
            return f'v{reg}', C[k], 'f'
        if o.type == 9:
            base, rel = o.idx[0]
            if rel is None: return fnum(struct.unpack('<f', struct.pack('<I', self.p.icb[base * 4 + k]))[0]), None, 'f'
            self.used_icb = True; return f'icb[{self.index(o.idx[0])}]', C[k], 'f'
        if o.type == 8:
            slot, (base, rel) = o.idx[0][0], o.idx[1]; at = base * 16 + k * 4
            for name, s, off, size in self.p.consts:
                if s == slot and off <= at < off + max(size, 4):
                    self.used_c[name] = size; at -= off
                    if rel is not None: return f'{name}[{self.index((at // 16, rel))}]', C[k], 'f'
                    if size > 16: return f'{name}[{at // 16}]', C[at % 16 // 4], 'f'
                    return (name, C[at // 4], 'f') if size > 4 else (name, None, 'f')
            if rel is not None: raise Unsupported('indexed constant without a name')
            self.notes.add(f'cb{slot}[{base}].{C[k]} has no name: 0'); return '0.0', None, 'f'
        raise Unsupported(f'operand type {o.type}')

    def index(self, ix):
        base, rel = ix
        if rel is None: return str(base)
        e, l, _ = self.comp(rel, 0, 'i'); return f'int({e}{"." + l if l else ""})' + (f' + {base}' if base else '')

    def src(self, o, comps, want='f', signed=False):
        """A source read for these destination components: (expression, kinds)."""
        got = [self.comp(o, c, want) for c in comps]; kinds = [g[2] for g in got]; n = len(got)
        if all(g[1] for g in got) and len({g[0] for g in got}) == 1: e = got[0][0] + '.' + ''.join(g[1] for g in got)
        elif n == 1: e = got[0][0] + ('.' + got[0][1] if got[0][1] else '')
        elif len({(g[0], g[1]) for g in got}) == 1 and got[0][1] is None and o.type == 4: e = f'float{n}({", ".join([got[0][0]] * n)})'
        else: e = f'float{n}(' + ', '.join(g[0] + ('.' + g[1] if g[1] else '') for g in got) + ')'
        if o.abs: e = f'abs({e})'
        if o.neg: e = f'(-{e})'
        if want == 'i' and set(kinds) == {'b'} and signed: e = f'(-{e})'
        return e, kinds

    # ---- writing
    def put(self, o, e, comps, kind='f', sat=False):
        if o.type == 13: return
        if sat: e = f'saturate({e})'
        m = ''.join(C[c] for c in comps)
        if o.type == 0:
            t = f'r{o.idx[0][0]}'
            for c in comps: self.kind[(o.idx[0][0], c)] = kind
        elif o.type == 2: t = f'o{o.idx[0][0]}'
        elif o.type == 3: t = f'x{o.idx[0][0]}[{self.index(o.idx[1])}]'
        elif o.type == 12: self.depth = True; t, m = 'oDepth', ''
        else: raise Unsupported(f'destination type {o.type}')
        self.line(f'{t}{"." + m if m else ""} = {e};')

    def line(self, s): self.out.append('    ' * self.ind + s)

    def texture(self, o, s):
        slot = o.idx[0][0]
        for name, ts, ss in self.p.tex:
            if ts == slot: self.samplers[slot] = s.idx[0][0]; self.used_t[name] = self.p.dims.get(slot, 3); return name, self.used_t[name]
        raise Unsupported(f'texture {slot} has no name')

    def cond(self, o, nz):
        e, k = self.src(o, [0]); return f'{e} {"!=" if nz else "=="} 0.0'

    def run(self):
        for op, sat, nz, a in self.p.ins: self.one(op, sat, nz, a)

    def one(self, op, sat, nz, a):
        d = a[0] if a else None; m = (d.mask if d and d.mask is not None else [0]) if d else []
        S = lambda i, want='f', signed=False, comps=None: self.src(a[i], m if comps is None else comps, want, signed)
        n = len(m); T = 'float' + (str(n) if n > 1 else '')
        def sel(c, x, y):  # componentwise choice
            return f'({c} ? {x} : {y})'
        fun = {'frc': 'frac', 'exp': 'exp2', 'log': 'log2', 'sqrt': 'sqrt', 'rsq': 'rsqrt', 'round_ni': 'floor', 'round_pi': 'ceil', 'round_z': 'trunc',
               'round_ne': 'round', 'deriv_rtx': 'ddx', 'deriv_rty': 'ddy'}
        if op == 'mov': e, k = S(1); self.put(d, e, m, k[0] if len(set(k)) == 1 else 'f', sat); self.mixed(d, m, k)
        elif op in fun: self.put(d, f'{fun[op]}({S(1)[0]})', m, 'f', sat)
        elif op == 'rcp': self.put(d, f'(1.0 / {S(1)[0]})', m, 'f', sat)
        elif op in ('add', 'mul', 'div'): self.put(d, f'({S(1)[0]} {dict(add="+", mul="*", div="/")[op]} {S(2)[0]})', m, 'f', sat)
        elif op == 'mad': self.put(d, f'({S(1)[0]} * {S(2)[0]} + {S(3)[0]})', m, 'f', sat)
        elif op in ('min', 'max'): self.put(d, f'{op}({S(1)[0]}, {S(2)[0]})', m, 'f', sat)
        elif op in ('dp2', 'dp3', 'dp4'):
            c = list(range(int(op[2]))); e = f'dot({S(1, comps=c)[0]}, {S(2, comps=c)[0]})'
            self.put(d, e if n == 1 else f'{T}({", ".join([e] * n)})', m, 'f', sat)
        elif op in ('lt', 'ge', 'eq', 'ne', 'ilt', 'ige', 'ieq', 'ine', 'ult', 'uge'):
            i = op[0] in 'iu'; w = 'i' if i else 'f'; o = {'lt': '<', 'ge': '>=', 'eq': '==', 'ne': '!='}[op[-2:]]
            if i and {**dict.fromkeys(S(1)[1])} == {'b': None} and a[2].type == 4:  # a mask compared with 0 or -1
                x, y = S(1)[0], S(2, 'i', True)[0]; self.put(d, f'{T}({f"abs({x})"} {o} abs({y}))', m, 'b'); return
            self.put(d, f'{T}({S(1, w, True)[0]} {o} {S(2, w, True)[0]})', m, 'b')
        elif op == 'movc':
            c, _ = S(1); x, kx = S(2); y, ky = S(3)
            z = '0.0' if n == 1 else f'{T}({", ".join(["0.0"] * n)})'
            self.put(d, sel(f'{c} != {z}', x, y), m, kx[0] if kx == ky and len(set(kx)) == 1 else 'f', sat); self.mixed(d, m, [p if p == q else 'f' for p, q in zip(kx, ky)])
        elif op in ('and', 'or', 'xor'):
            x, kx = S(1); y, ky = S(2); bx, by = set(kx) == {'b'}, set(ky) == {'b'}
            if op == 'and' and (bx or by): self.put(d, f'({x} * {y})', m, 'b' if bx and by else (ky if bx else kx)[0]); return
            if op == 'or' and bx and by: self.put(d, f'max({x}, {y})', m, 'b'); return
            if op == 'or': self.put(d, f'({x} + {y})', m, 'f'); self.notes.add('or of two values, taken as disjoint'); return  # the two arms of a select
            if op == 'xor' and bx and by: self.put(d, f'abs({x} - {y})', m, 'b'); return
            if op == 'and' and a[2].type == 4:
                v = [a[2].imm[c] for c in m]
                if all(q and (q & (q + 1)) == 0 and q < 1 << 24 for q in v):
                    self.put(d, f'fmod({S(1, "i")[0]}, {T}({", ".join(fnum(float(q + 1)) for q in v)}))', m, 'i'); return
            raise Unsupported(f'{op} of {kx} and {ky}')
        elif op == 'not':
            e, k = S(1)
            if set(k) != {'b'}: raise Unsupported('not of a value')
            self.put(d, f'(1.0 - {e})', m, 'b')
        elif op in ('ftoi', 'ftou'): self.put(d, f'trunc({S(1)[0]})', m, 'i')
        elif op in ('itof', 'utof'): self.put(d, S(1, 'i', True)[0], m, 'f', sat)
        elif op == 'iadd': self.put(d, f'({S(1, "i", True)[0]} + {S(2, "i", True)[0]})', m, 'i')
        elif op == 'ineg': self.put(d, f'(-{S(1, "i", True)[0]})', m, 'i')
        elif op in ('imax', 'imin', 'umax', 'umin'): self.put(d, f'{op[1:]}({S(1, "i", True)[0]}, {S(2, "i", True)[0]})', m, 'i')
        elif op == 'imad' or op == 'umad': self.put(d, f'({S(1, "i", True)[0]} * {S(2, "i", True)[0]} + {S(3, "i", True)[0]})', m, 'i')
        elif op in ('imul', 'umul'):
            m = a[1].mask or [0]; self.put(a[1], f'({self.src(a[2], m, "i", True)[0]} * {self.src(a[3], m, "i", True)[0]})', m, 'i')
            if d.type != 13: raise Unsupported('high half of a product')
        elif op in ('ishl', 'ishr', 'ushr') and a[2].type == 4:
            s = 2.0 ** (a[2].imm[m[0]] & 31); x = S(1, 'i', True)[0]
            self.put(d, f'({x} * {fnum(s)})' if op == 'ishl' else f'floor({x} / {fnum(s)})', m, 'i')
        elif op == 'sincos':
            ms, mc = (a[0].mask or [0]) if a[0].type != 13 else [], (a[1].mask or [0]) if a[1].type != 13 else []
            hold = None
            if ms and mc:  # the sine may overwrite the angle
                hold = f't{len(self.out)}'; c = sorted(set(ms) | set(mc)); self.line(f'float4 {hold};'); self.line(f'{hold}.{"".join(C[i] for i in c)} = {self.src(a[2], c)[0]};')
            g = lambda mm: f'{hold}.{"".join(C[i] for i in mm)}' if hold else self.src(a[2], mm)[0]
            if ms: self.put(a[0], f'sin({g(ms)})', ms, 'f', sat)
            if mc: self.put(a[1], f'cos({g(mc)})', mc, 'f', sat)
        elif op in ('sample', 'sample_l', 'sample_b', 'sample_d'):
            name, dim = self.texture(a[2], a[3]); w = {3: 2, 5: 3, 6: 3}.get(dim)
            if not w: raise Unsupported(f'texture dimension {dim}')
            f = {3: 'tex2D', 5: 'tex3D', 6: 'texCUBE'}[dim]; uv = self.src(a[1], list(range(w)))[0]; pad = '' if w == 3 else '0.0, '
            if op == 'sample': e = f'{f}({name}, {uv})' if not self.p.vertex else f'{f}lod({name}, float4({uv}, {pad}0.0))'
            elif op == 'sample_d': e = f'{f}({name}, {uv}, {self.src(a[4], list(range(w)))[0]}, {self.src(a[5], list(range(w)))[0]})'
            else: e = f'{f}{"lod" if op == "sample_l" else "bias"}({name}, float4({uv}, {pad}{self.src(a[4], [0])[0]}))'
            self.put(d, e + '.' + ''.join(C[a[2].swz[c]] for c in m), m, 'f', sat)
        elif op == 'discard': self.line(f'if ({self.cond(a[0], nz)}) discard;')
        elif op == 'if': self.line(f'if ({self.cond(a[0], nz)}) {{'); self.ind += 1
        elif op == 'else': self.ind -= 1; self.line('} else {'); self.ind += 1
        elif op in ('endif', 'endloop'): self.ind -= 1; self.line('}')
        elif op == 'loop': self.line('for (int i%d = 0; i%d < 256; i%d++) {' % ((len(self.out),) * 3)); self.ind += 1
        elif op == 'break': self.line('break;')
        elif op == 'breakc': self.line(f'if ({self.cond(a[0], nz)}) break;')
        elif op == 'ret': self.line('RETURN') if self.ind > 1 else None
        else: raise Unsupported(op)

    def mixed(self, d, m, k):
        if d.type == 0:
            for c, q in zip(m, k): self.kind[(d.idx[0][0], c)] = q

    # ---- the whole program
    def text(self):
        p = self.p; self.used_icb = False; self.depth = False; self.run()
        args, head, tail, decl = [], [], [], []
        if p.vertex:
            for reg in sorted(self.used_in):
                (name, index, sysv, mask, typ), = self.inputs[reg][:1]
                name = name.upper()
                if sysv or name not in ('POSITION', 'NORMAL', 'TANGENT', 'COLOR', 'TEXCOORD'): raise Unsupported(f'vertex input {name}')
                args.append(f'float4 v{reg} : {name}{index if name in ("TEXCOORD",) else ""}')
        else:
            for reg in sorted(self.used_in):
                name, index, sysv, mask, typ = self.inputs[reg][0]
                if sysv == 1: args.append(f'float4 v{reg} : WPOS')
                elif sysv == 9: args.append(f'float face : FACE'); decl.append(f'float4 v{reg} = float4(face > 0.0, 0.0, 0.0, 0.0);')
                elif sysv: raise Unsupported(f'fragment input {name}')
                elif reg not in self.links: decl.append(f'float4 v{reg} = float4(0.0, 0.0, 0.0, 0.0);'); self.notes.add(f'v{reg} ({name}{index}) is not written by the vertex program')
                else: args.append(f'float4 v{reg} : TEXCOORD{self.links[reg]}')
        for reg, sig in sorted(self.outputs.items()):
            name, index, sysv, mask = sig[0]
            if reg == 0xffffffff: args.append('out float oDepth : DEPTH'); continue
            if p.vertex: sem = 'POSITION' if sysv == 1 else f'TEXCOORD{self.links[reg]}' if reg in self.links else None
            else: sem = 'COLOR' + (str(index) if index else '')
            if sem is None: decl.append(f'float4 o{reg};'); continue
            args.append(f'out float4 o{reg} : {sem}'); decl.append(f'o{reg} = float4(0.0, 0.0, 0.0, 0.0);')
        L = [f'// {p.id}: made by tools/traduci_effetti.py from the game\'s own program'] + [f'// note: {x}' for x in sorted(self.notes)]
        for name, size in sorted(self.used_c.items()):
            L.append(f'uniform float{ {1: "", 2: "2", 3: "3", 4: "4"}[(size + 3) // 4]} {name};' if size <= 16 else f'uniform float4 {name}[{(size + 15) // 16}];')
        for name, dim in sorted(self.used_t.items()): L.append(f'uniform {dict([(3, "sampler2D"), (5, "sampler3D"), (6, "samplerCUBE")])[dim]} {name};')
        if self.used_icb:
            v = [fnum(struct.unpack('<f', struct.pack('<I', x))[0]) for x in p.icb]
            L.append(f'static const float4 icb[{len(v) // 4}] = {{' + ', '.join(f'float4({", ".join(v[i:i + 4])})' for i in range(0, len(v), 4)) + '};')
        L.append('void main(' + ',\n          '.join(args) + ')\n{')
        regs = sorted({int(x) for x in re.findall(r'\br(\d+)\b', '\n'.join(self.out))})
        L += ['    ' + x for x in decl] + [f'    float4 r{i} = float4(0.0, 0.0, 0.0, 0.0);' for i in regs]
        L += [f'    float4 x{i}[{n}];' for i, n in p.itemps.items()]
        cg = '\n'.join(L + [x.replace('RETURN', 'return;') for x in self.out] + ['}', ''])
        return cg

    def hlsl(self):
        """The same body (after text()) as a Direct3D program with the original's registers."""
        p = self.p; L = [f'// {p.id}']; args, decl = [], []
        slots = {}
        for name, slot, off, size in p.consts:
            if name in self.used_c: slots.setdefault(slot, []).append((name, off, size))
        for slot, cs in sorted(slots.items()):
            L.append(f'cbuffer cb{slot} : register(b{slot}) {{')
            for name, off, size in cs:
                t = f'float{ {1: "", 2: "2", 3: "3", 4: "4"}[(size + 3) // 4]} {name}' if size <= 16 else f'float4 {name}[{(size + 15) // 16}]'
                L.append(f'    {t} : packoffset(c{off // 16}{"." + C[off % 16 // 4] if off % 16 else ""});')
            L.append('};')
        seen = set(); sampler_of = {}
        for name, slot, ss in p.tex:
            if name in self.used_t:
                L.append(f'{ {3: "Texture2D", 5: "Texture3D", 6: "TextureCube"}[self.used_t[name]]} {name} : register(t{slot});')
                k = self.samplers.get(slot, slot); sampler_of[name] = f'sampler{k}_'
                if k not in seen: seen.add(k); L.append(f'SamplerState sampler{k}_ : register(s{k});')
        for f in ('tex2D', 'tex3D', 'texCUBE'):
            w = 'xy' if f == 'tex2D' else 'xyz'
            L.append(f'#define {f}(n, s, uv) n.Sample(s, uv)\n#define {f}lod(n, s, uv) n.SampleLevel(s, (uv).{w}, (uv).w)\n#define {f}bias(n, s, uv) n.SampleBias(s, (uv).{w}, (uv).w)')
        if self.used_icb:
            v = [fnum(struct.unpack('<f', struct.pack('<I', x))[0]) for x in p.icb]
            L.append(f'static const float4 icb[{len(v) // 4}] = {{' + ', '.join(f'float4({", ".join(v[i:i + 4])})' for i in range(0, len(v), 4)) + '};')
        link = p.osgn if p.vertex else p.isgn
        pos = {s[4] for s in link if s[2] == 1}; face = {s[4] for s in link if s[2] == 9}
        if p.vertex:
            for reg in sorted(self.used_in): name, index = self.inputs[reg][0][:2]; args.append(f'float4 v{reg} : {name}{index}')
        for reg in range(max([s[4] for s in link if s[4] < 99], default=-1) + 1):
            if reg in face: args.append('bool face : SV_IsFrontFace'); decl.append(f'float4 v{reg} = float4(face ? 1.0 : 0.0, 0.0, 0.0, 0.0);'); continue
            args.append(('out float4 o' if p.vertex else 'float4 v') + f'{reg} : ' + ('SV_Position' if reg in pos else f'LINK{reg}'))
            if p.vertex: decl.append(f'o{reg} = float4(0.0, 0.0, 0.0, 0.0);')
        if not p.vertex:
            for reg, sig in sorted(self.outputs.items()):
                if reg == 0xffffffff: args.append('out float oDepth : SV_Depth'); continue
                args.append(f'out float4 o{reg} : SV_Target{sig[0][1]}'); decl.append(f'o{reg} = float4(0.0, 0.0, 0.0, 0.0);')
        regs = sorted({int(x) for x in re.findall(r'\br(\d+)\b', '\n'.join(self.out))})
        L.append('void main(' + ',\n          '.join(args) + ')\n{'); L += ['    ' + x for x in decl]
        L += [f'    float4 r{i} = float4(0.0, 0.0, 0.0, 0.0);' for i in regs] + [f'    float4 x{i}[{n}];' for i, n in p.itemps.items()]
        return '\n'.join(L + [re.sub(r'\b(tex2D|tex3D|texCUBE)(lod|bias)?\((\w+), ', lambda t: f'{t[1]}{t[2] or ""}({t[3]}, {sampler_of[t[3]]}, ', x.replace('RETURN', 'return;')) for x in self.out] + ['}', ''])


def main():
    src, out = sys.argv[1:3]; os.makedirs(out, exist_ok=True)
    back = sys.argv[4] if sys.argv[3:4] == ['--hlsl'] else None
    if back: os.makedirs(back, exist_ok=True)
    pairs = {}
    for l in open(src + '/pairs.tsv'):
        shader, pas, kw, vs, ps = l.rstrip('\n').split('\t')
        pairs[(shader, pas, frozenset(kw.split()))] = (vs, ps)
    lines, bad, notes, lighter = ['# Made by tools/traduci_effetti.py from the game\'s own programs.', 'radical-cg-programs 1'], Counter(), Counter(), 0
    for (shader, pas, kw), (vs, ps) in sorted(pairs.items(), key=lambda x: (x[0][0], x[0][1], sorted(x[0][2]))):
        try:
            V, P = Program(f'{src}/{vs}.dxbc'), Program(f'{src}/{ps}.dxbc')
            need = {s[4] for s in P.isgn if not s[2] and s[6]}
            regs = [s for s in sorted({s[4] for s in V.osgn if not s[2]}) if s in need]
            if len(regs) > 10: raise Unsupported(f'{len(regs)} interpolants')
            links = {r: i for i, r in enumerate(regs)}
            wv, wp = Writer(V, links), Writer(P, links); tv, tp = wv.text(), wp.text()
        except Unsupported as e:
            bad[str(e)] += 1; print(f'NOT translated: {shader} pass {pas} [{" ".join(sorted(kw))}]: {e}'); continue
        cheap = None if PLAIN else light(tp, tv)
        if cheap: tp, tv, body = cheap; wp.out = ['    ' + re.sub(r'\bhalf(?=[234]?\b)', 'float', x) for x in body]; lighter += 1
        for n in wv.notes | wp.notes: notes[re.sub(r'\d+', 'N', n)] += 1
        a, b = f'{vs}-{ps[:6]}.vert.cg', f'{ps}-{vs[:6]}.frag.cg'
        open(f'{out}/{a}', 'w').write(tv); open(f'{out}/{b}', 'w').write(tp)
        if back:
            open(f'{back}/{vs}.vs.hlsl', 'w').write(wv.hlsl()); open(f'{back}/{ps}.ps.hlsl', 'w').write(wp.hlsl())
        lines.append('\t'.join(['program', shader, pas, ' '.join(sorted(kw)) or '-', a, b]))
    open(out + '/cg-programs.txt', 'w').write('\n'.join(lines) + '\n')
    print(f'{len(lines) - 2} of {len(pairs)} translated, {lighter} made lighter'); print('failures:', dict(bad)); print('notes:', dict(notes))


if __name__ == '__main__': main()
