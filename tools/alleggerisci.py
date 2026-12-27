"""Makes a translated pair of Cg programs (traduci_effetti.py) cheaper for the PS Vita's GPU, with the same picture:
- what is linear in the interpolated values (fog and shadow coordinates, a position on the screen) is worked out at each
  vertex and interpolated, not at each pixel; a texture read from an interpolated coordinate is also one the GPU
  fetches ahead of the program;
- colour arithmetic (texture results, vertex colours and what comes from them) is half precision, two at a time;
- a mip bias that is always 0 goes.
Only programs without branches are rewritten, and _Magic/MinimapUI, whose loops are written out (rings). light(frag, vert) returns (frag, vert, body), the body being the fragment
program's with the vertex's share worked out in place, to compile back for the PC; or None if nothing can be done."""
import re
C = 'xyzw'
TEX = ('tex2D', 'tex2Dbias', 'tex2Dlod', 'tex3D', 'texCUBE', 'texCUBEbias', 'texCUBElod')
MAX_LINKS = 10
TOK = re.compile(r'\s*(\d+\.?\d*(?:e[+-]?\d+)?|[A-Za-z_]\w*|<=|>=|==|!=|[-+*/()\[\],.?:<>])')


class No(Exception): pass


class Parser:
    def __init__(s, text):
        s.t = []; i = 0; text = text.strip()
        while i < len(text):
            m = TOK.match(text, i)
            if not m: raise No('token ' + text[i:i + 10])
            s.t.append(m[1]); i = m.end()
        s.i = 0

    def peek(s): return s.t[s.i] if s.i < len(s.t) else ''
    def take(s, want=None):
        t = s.peek(); s.i += 1
        if want and t != want: raise No(f'{want} expected, {t} found')
        return t

    def all(s):
        e = s.tern()
        if s.peek(): raise No('left over ' + s.peek())
        return e

    def tern(s):
        c = s.binary(0)
        if s.peek() == '?': s.take(); a = s.tern(); s.take(':'); return ('tern', c, a, s.tern())
        return c

    LEVELS = (('<', '>', '<=', '>=', '==', '!='), ('+', '-'), ('*', '/'))
    def binary(s, l):
        if l == 3: return s.unary()
        a = s.binary(l + 1)
        while s.peek() in s.LEVELS[l]: a = ('bin', s.take(), a, s.binary(l + 1))
        return a

    def unary(s):
        if s.peek() == '-':
            s.take(); x = s.unary(); return ('num', '-' + x[1]) if x[0] == 'num' and x[1][0] != '-' else ('neg', x)
        return s.post()

    def post(s):
        t = s.take()
        if t == '(': e = s.tern(); s.take(')')
        elif t[0].isdigit(): return ('num', t)
        elif s.peek() == '(':
            s.take(); a = []
            while s.peek() != ')':
                a.append(s.tern())
                if s.peek() == ',': s.take()
            s.take(); e = ('call', t, a)
        else:
            ix = None
            if s.peek() == '[': s.take(); ix = s.tern(); s.take(']')
            e = ('ref', t, ix, None)
        if s.peek() == '.':
            s.take(); w = s.take(); e = ('ref', e[1], e[2], w) if e[0] == 'ref' else ('swz', e, w)
        return e


def walk(n):
    yield n
    k = n[0]
    for x in {'neg': n[1:2], 'bin': n[2:], 'tern': n[1:], 'swz': n[1:2]}.get(k, n[2] if k == 'call' else ()): yield from walk(x)
    if k == 'ref' and n[2]: yield from walk(n[2])


class Var:
    def __init__(s, name, n): s.name, s.n = name, n; s.half = s.bounded = s.live = s.precise = False; s.comps = [None] * n; s.stmt = None


class Light:
    def __init__(s, frag, vert, coords_only=False):
        s.frag, s.vert, s.coords_only = frag, vert, coords_only     # coords_only: the vertex works out texture coordinates alone
        head, body = frag.split(')\n{\n', 1); s.head = head
        s.uni = {}     # name -> (declared line, width, is array)
        for l in head.split('\n'):
            m = re.match(r'uniform float(\d?) (\w+)(\[\d+\])?;', l)
            if m: s.uni[m[2]] = (l, int(m[1] or 1), bool(m[3]))
        s.samplers = re.findall(r'^uniform (sampler\w+) (\w+);', head, re.M)
        s.links = {int(a): int(b) for a, b in re.findall(r'float4 v(\d+) : TEXCOORD(\d+)', head)}
        s.others = re.findall(r'(float4 v\d+ : WPOS|float face : FACE)', head)
        s.outs = re.findall(r'out float4 o(\d+) : (COLOR\d*)', head); s.depth = 'oDepth' in head
        if 'icb[' in frag: raise No('constant table')
        s.decl, s.st = [], []
        for l in body.split('\n'):
            l = l.strip()
            if not l or l == '}' : continue
            if re.match(r'(float4 r\d+ = |o\d+ = float4\(0|float4 t\d+;)', l): continue
            if re.match(r'float4 v\d+ = ', l): s.decl.append(l); continue
            if l == 'return;' : raise No('return')
            m = re.match(r'if \((.*) (!=|==) 0\.0\) discard;$', l)
            if m: s.st.append(('discard', m[2], Parser(m[1]).all())); continue
            m = re.match(r'(r\d+|t\d+|o\d+)\.([xyzw]+) = (.*);$', l) or re.match(r'(oDepth)() = (.*);$', l)
            if not m: raise No('statement ' + l[:40])
            s.st.append((m[1], m[2], Parser(m[3]).all()))
        # Vertex colours: an output that only copies the mesh's colour
        s.color = set()
        cols = set(re.findall(r'float4 (v\d+) : COLOR', vert))
        for reg in s.links:
            w = re.findall(rf'^\s*o{reg}\.\w+ = (.*);', vert, re.M)
            if w and all(re.fullmatch(r'(v\d+)\.\w+', x) and x.split('.')[0] in cols for x in w): s.color.add(reg)

    # ---- one variable per assignment
    def ssa(s):
        now, s.vars, new = {}, {}, []
        def rd(n):
            k = n[0]
            if k == 'ref' and re.fullmatch(r'[rt]\d+', n[1]):
                got = [now.get((n[1], c)) for c in (n[3] or 'xyzw')]
                if all(g and g[0] is got[0][0] for g in got if got[0]) and got[0]: return ('var', got[0][0], [g[1] for g in got])
                return s.join([('num', '0.0') if g is None else ('var', g[0], [g[1]]) for g in got])
            if k == 'ref': return ('ref', n[1], rd(n[2]) if n[2] else None, n[3])
            if k == 'call': return s.unbias(('call', n[1], [rd(x) for x in n[2]]))
            if k == 'neg': return ('neg', rd(n[1]))
            if k == 'swz': return ('swz', rd(n[1]), n[2])
            if k == 'bin': return ('bin', n[1], rd(n[2]), rd(n[3]))
            if k == 'tern': return ('tern',) + tuple(rd(x) for x in n[1:])
            return n
        for d, m, e in s.st:
            e = rd(e)
            if d[0] in 'rt':
                v = Var(f's{len(s.vars)}', len(m)); s.vars[v.name] = v; v.stmt = e
                for i, c in enumerate(m): now[(d, c)] = (v, i)
                v.comps = s.linear(e, len(m)); new.append((v, None, e))
            else: new.append((d, m, e))
        s.st = new

    @staticmethod
    def join(parts):
        out = []
        for x in parts:  # neighbours of one variable read together
            if out and x[0] == 'var' == out[-1][0] and x[1] is out[-1][1]: out[-1] = ('var', x[1], out[-1][2] + x[2])
            elif out and x[0] == 'ref' == out[-1][0] and x[1:3] == out[-1][1:3] and x[3] and out[-1][3]: out[-1] = ('ref', x[1], x[2], out[-1][3] + x[3])
            else: out.append(x)
        return out[0] if len(out) == 1 else ('call', f'float{len(parts)}', out)

    def unbias(s, n):
        """tex2Dbias(t, float4(uv, 0, _GlobalMipBias.x)): the game leaves that bias at 0."""
        if n[1] in ('tex2Dbias', 'texCUBEbias') and n[2][1][0] == 'call':
            a = n[2][1][2]
            if a[-1][:2] == ('ref', '_GlobalMipBias'):
                a = a[:-2] if n[1] == 'tex2Dbias' else a[:-1]
                return ('call', n[1][:-4], [n[2][0], a[0] if len(a) == 1 else s.join(a)])
        return n

    # ---- what is linear in the interpolated values: per component ('U'|'A', text) or ('P', numerator, denominator)
    def width(s, n):
        k = n[0]
        if k == 'num': return 1
        if k == 'var': return len(n[2])
        if k == 'ref': return len(n[3]) if n[3] else 4 if n[2] or n[1] not in s.uni else s.uni[n[1]][1]
        if k == 'swz': return len(n[2])
        if k == 'neg': return s.width(n[1])
        if k == 'bin': return max(s.width(n[2]), s.width(n[3]))
        if k == 'tern': return max(s.width(n[2]), s.width(n[3]))
        f = n[1]
        if f == 'dot': return 1
        if f.startswith('tex'): return 4
        m = re.fullmatch(r'float(\d?)', f)
        return int(m[1] or 1) if m else max(s.width(x) for x in n[2])

    def linear(s, n, w):
        r = s.lin(n)
        if len(r) == 1 and w > 1: r = r * w
        return [x if x is None or max(len(y) for y in x) < 700 else None for x in r] if len(r) == w else [None] * w

    def lin(s, n):
        k = n[0]
        if k == 'num': return [('U', n[1] if n[1][0] != '-' else f'({n[1]})')]
        if k == 'var': return [n[1].comps[i] for i in n[2]]
        if k == 'ref':
            w = s.width(n); z = n[3] or C[:w]; reg = re.fullmatch(r'v(\d+)', n[1])
            if reg: return [('A', f'{n[1]}.{c}') if int(reg[1]) in s.links else None for c in z]
            if n[1] not in s.uni or (n[2] and n[2][0] != 'num'): return [None] * w
            b = n[1] + (f'[{n[2][1]}]' if n[2] else '')
            return [('U', f'{b}.{c}' if s.uni[n[1]][1] > 1 or n[2] else b) for c in z]
        if k == 'swz':
            r = s.lin(n[1]); return [r[C.index(c)] if C.index(c) < len(r) else None for c in n[2]]
        if k == 'neg': return [x and (x[0], f'(-{x[1]})') + x[2:] for x in s.lin(n[1])]
        if k == 'bin' and n[1] in '+-*/':
            a, b = s.lin(n[2]), s.lin(n[3]); w = max(len(a), len(b)); a, b = a * (w // len(a)), b * (w // len(b))
            return [s.op(n[1], x, y) for x, y in zip(a, b)] if len(a) == len(b) == w else [None] * w
        if k == 'call':
            m = re.fullmatch(r'float(\d?)', n[1])
            if m and not any(x[0] == 'bin' and x[1] not in '+-*/' for x in n[2]):
                r = [y for x in n[2] for y in s.lin(x)]; w = int(m[1] or 1)
                return r if len(r) == w else r * w if len(r) == 1 else [None] * w
            if n[1] == 'dot':
                a, b = s.lin(n[2][0]), s.lin(n[2][1]); r = None
                if len(a) == len(b):
                    for x, y in zip(a, b): p = s.op('*', x, y); r = p if x is a[0] and r is None else s.op('+', r, p)
                return [r]
        return [None] * s.width(n)

    @staticmethod
    def op(o, x, y):
        if not x or not y: return None
        t = lambda a, b, c=o: f'({a} {c} {b})'
        if x[0] == y[0] == 'U': return ('U', t(x[1], y[1]))
        if o in '+-':
            if 'P' not in (x[0], y[0]): return ('A', t(x[1], y[1]))
            if x[0] == y[0]: return ('P', t(x[1], y[1]), x[2]) if x[2] == y[2] else None
            if x[0] == 'P': return ('P', f'({x[1]} {o} ({y[1]} * {x[2]}))', x[2]) if y[0] == 'U' else None
            return ('P', f'(({x[1]} * {y[2]}) {o} {y[1]})', y[2]) if x[0] == 'U' else None
        if o == '*':
            if x[0] == 'U': x, y = y, x
            return (x[0], t(x[1], y[1])) + x[2:] if y[0] == 'U' else None
        if y[0] == 'U': return (x[0], t(x[1], y[1])) + x[2:]
        return ('P', x[1], y[1]) if x[0] in 'UA' and y[0] == 'A' else None

    # ---- the vertex's share
    @staticmethod
    def plain(t): return re.fullmatch(r'v\d+\.[xyzw]', t)

    def hoist(s, n, coord=False):
        """The expression with its linear parts read from interpolators."""
        r = s.lin(n)
        if n[0] == 'var' or n[0] in ('bin', 'neg', 'swz', 'call'):
            if all(r) and any(x[0] != 'U' for x in r):
                if all(x[0] == 'A' and s.plain(x[1]) for x in r): return s.pick([x[1] for x in r])
                if all(x[0] != 'P' for x in r):
                    if coord: return s.link(tuple(x[1] for x in r))
                    return s.join([s.one(x) for x in r])
                if all(x[0] == 'P' for x in r) and len({x[2] for x in r}) == 1:
                    q = s.link(tuple(x[1] for x in r) + (r[0][2],)); w = len(r)
                    return ('bin', '/', q[:3] + (q[3][:w],), q[:3] + (q[3][w] * w,))
        k = n[0]
        if k == 'var':
            if n[1].name not in s.done: s.done.add(n[1].name); n[1].live = True; n[1].stmt = s.hoist(n[1].stmt)
            return n
        if k == 'ref': return n if not n[2] else ('ref', n[1], s.hoist(n[2]), n[3])
        if k == 'neg': return ('neg', s.hoist(n[1]))
        if k == 'swz': return ('swz', s.hoist(n[1]), n[2])
        if k == 'bin': return ('bin', n[1], s.hoist(n[2]), s.hoist(n[3]))
        if k == 'tern': return ('tern',) + tuple(s.hoist(x) for x in n[1:])
        if k == 'call':
            if n[1] in TEX: return ('call', n[1], [n[2][0]] + [s.hoist(x, n[1] in ('tex2D', 'tex3D', 'texCUBE')) for x in n[2][1:]])
            return ('call', n[1], [s.hoist(x) for x in n[2]])
        return n

    def pick(s, l):
        if len({x.split('.')[0] for x in l}) == 1: return ('ref', l[0].split('.')[0], None, ''.join(x[-1] for x in l))
        return s.join([('ref', x.split('.')[0], None, x[-1]) for x in l])

    def one(s, x):
        if x[0] == 'U': return Parser(x[1]).all()
        if s.plain(x[1]): return ('ref', x[1].split('.')[0], None, x[1][-1])
        if s.coords_only: return Parser(x[1]).all()
        if x[1] not in s.singles: s.singles.append(x[1])
        i = s.singles.index(x[1]); return ('ref', f'k{i // 4}', None, C[i % 4])

    def link(s, t):
        if s.coords_only and t not in s.groups and len(s.groups) >= MAX_LINKS - len(s.links): return s.join([Parser(x).all() for x in t])
        if t not in s.groups: s.groups.append(t)
        return ('ref', f'h{s.groups.index(t)}', None, C[:len(t)])

    # ---- precision
    WIDE = {'frac', 'sin', 'cos', 'exp2', 'log2', 'rsqrt', 'sqrt', 'ddx', 'ddy', 'trunc', 'floor', 'ceil', 'round', 'fmod', 'tex2Dlod', 'texCUBElod'}
    TAME = {'sin', 'cos', 'frac', 'saturate'}

    def precise(s, n, on=False):
        """Marks what texture coordinates come from."""
        if n[0] == 'var':
            if on and not n[1].precise: n[1].precise = True; s.precise(n[1].stmt, True)
            return
        if n[0] == 'call' and n[1] in TEX:
            for x in n[2][1:]: s.precise(x, True)
            return
        if n[0] == 'ref':
            if n[2]: s.precise(n[2], True)
            if on and n[1][0] == 'v' and n[1][1:].isdigit(): s.color.discard(int(n[1][1:]))
            return
        for x in {'neg': n[1:2], 'bin': n[2:], 'tern': n[1:], 'swz': n[1:2], 'call': n[2] if n[0] == 'call' else ()}.get(n[0], ()): s.precise(x, on)

    def tame(s, n):
        """Whether half precision holds every step of n."""
        k = n[0]
        if k == 'num': return n[1].lstrip('-') in ('0.0',) or 1e-3 <= abs(float(n[1])) <= 1000
        if k == 'var': return n[1].bounded
        if k == 'ref':
            if n[1] in s.uni: return not n[2] or n[2][0] == 'num'
            return n[1][0] == 'v' and n[1][1:].isdigit() and int(n[1][1:]) in s.color
        if k == 'call' and n[1] in TEX: return n[1] not in s.WIDE
        if k == 'bin' and n[1] == '/': return False
        if k == 'call' and n[1] in s.WIDE: return False
        return all(s.tame(x) for x in {'neg': n[1:2], 'bin': n[2:], 'tern': n[1:], 'swz': n[1:2], 'call': n[2] if k == 'call' else ()}[k])

    def bounded(s, n):
        """A result known to be small, though it was worked out in full precision."""
        if n[0] == 'call' and n[1] in s.TAME: return True
        if n[0] == 'call' and n[1] in ('float', 'float2', 'float3', 'float4') and all(x[0] == 'bin' and x[1] not in '+-*/' for x in n[2]): return True
        if n[0] == 'call' and n[1] == 'min': return any(x[0] == 'num' and abs(float(x[1])) <= 1000 for x in n[2]) and any(x[0] == 'call' and x[1] in ('abs', 'max') for x in n[2])
        return n[0] == 'call' and n[1] in ('tex2Dlod', 'texCUBElod')

    # ---- writing
    def show(s, n, half=False, top=False):
        k = n[0]; T = 'half' if half else 'float'
        if k == 'num': return n[1] if n[1][0] != '-' else f'({n[1]})'
        if k == 'var':
            v, ix = n[1], n[2]
            if v.n == 1: e = v.name if len(ix) == 1 else f'{"half" if v.half else "float"}{len(ix)}({", ".join([v.name] * len(ix))})'
            else: e = v.name + ('' if ix == list(range(v.n)) else '.' + ''.join(C[i] for i in ix))
            return f'{T}{len(ix) if len(ix) > 1 else ""}({e})' if half and not v.half else e
        if k == 'ref':
            e = n[1] + (f'[{s.index(n[2])}]' if n[2] else '') + (f'.{n[3]}' if n[3] else ''); w = s.width(n)
            return f'half{w if w > 1 else ""}({e})' if half and n[1] in s.uni else e
        if k == 'neg': return f'(-{s.show(n[1], half)})'
        if k == 'swz': return f'{s.show(n[1], half)}.{n[2]}'
        if k == 'bin': return f'({s.show(n[2], half)} {n[1]} {s.show(n[3], half)})'
        if k == 'tern': return f'({s.show(n[1], half)} ? {s.show(n[2], half)} : {s.show(n[3], half)})'
        f = n[1]
        if f in TEX: e = f'{f}({", ".join([n[2][0][1]] + [s.show(x) for x in n[2][1:]])})'; return f'((half4){e})' if half else e
        f = re.sub('^float', T, f)
        a = [s.show(x, half) for x in n[2]]
        if re.fullmatch(r'(half|float)[234]', f) and len(a) == 1 and s.width(n[2][0]) == 1: a = a * int(f[-1])
        if re.fullmatch(r'(half|float)[234]?', f): a = [x[1:-1] if x[0] == '(' and y[0] == 'bin' else x for x, y in zip(a, n[2])]
        return f'{f}({", ".join(a)})'

    def index(s, n): return n[1] if n[0] == 'num' else s.show(n)

    def run(s):
        s.ssa(); s.groups, s.singles, s.done = [], [], set()
        out = []
        for d, m, e in s.st:
            if not isinstance(d, Var): out.append((d, m, s.hoist(e)))
        body = [(v, None, v.stmt) for v in s.vars.values() if v.live]
        # in the order they were written: outputs and discards keep their place among the variables
        order = {id(x): i for i, x in enumerate(s.st)}; it = iter(out); st = []
        for d, m, e in s.st:
            if isinstance(d, Var):
                if d.live: st.append((d, None, d.stmt))
            else: st.append(next(it))
        for d, m, e in st: s.precise(e)
        if s.coords_only:   # the map's noise: a hash of a rounded position, which half precision would move
            for d, m, e in st:
                for x in walk(e):
                    if x[0] == 'call' and x[1] in ('round', 'frac'): s.precise(x[2][0], True)
        for v in s.vars.values():
            if v.live and v.precise: s.precise(v.stmt, True)
        for d, m, e in st:
            if isinstance(d, Var):
                d.half = not d.precise and s.tame(e); d.bounded = d.half or s.bounded(e) or (d.precise and s.tame(e))
        lines = []
        for d, m, e in st:
            if isinstance(d, Var):
                t = ('half' if d.half else 'float') + (str(d.n) if d.n > 1 else ''); x = s.show(e, d.half)
                if s.width(e) == 1 and d.n > 1: x = f'{t}({", ".join([x] * d.n)})'
                lines.append(f'{t} {d.name} = {x};')
            elif d == 'discard': lines.append(f'if ({s.show(e)} {m} 0.0) discard;')
            else:
                h = d != 'oDepth' and s.tame(e); x = s.show(e, h)
                if m and s.width(e) == 1 and len(m) > 1: x = f'{"half" if h else "float"}{len(m)}({", ".join([x] * len(m))})'
                lines.append(f'{d}{"." + m if m else ""} = {x};')
        text = '\n'.join(lines)
        reads = lambda name: re.search(rf'\b{name}\b', text)
        keep = {r: l for r, l in s.links.items() if reads(f'v{r}')}
        free = [i for i in range(MAX_LINKS) if i not in keep.values()]
        packs = [tuple(s.singles[i:i + 4]) for i in range(0, len(s.singles), 4)]
        new = [(f'h{i}', g) for i, g in enumerate(s.groups)] + [(f'k{i}', g) for i, g in enumerate(packs)]
        if len(new) > len(free): raise No('interpolants')
        where = dict(zip([n for n, _ in new], free))
        fl = lambda g: 'float' + (str(len(g)) if len(g) > 1 else '')
        # the fragment program
        args = s.others + [f'{"half4" if r in s.color else "float4"} v{r} : TEXCOORD{l}' for r, l in sorted(keep.items())]
        args += [f'{fl(g)} {n} : TEXCOORD{where[n]}' for n, g in new]
        args += [f'out half4 o{r} : {sem}' for r, sem in s.outs] + (['out float oDepth : DEPTH'] if s.depth else [])
        head = [l for l in s.head.split('\n') if l.startswith('//')]
        head += [s.uni[u][0] for u in sorted(s.uni) if reads(u)] + [f'uniform {t} {n};' for t, n in s.samplers if reads(n)]
        zero = [f'o{r} = half4(0.0, 0.0, 0.0, 0.0);' for r, _ in s.outs]
        frag = '\n'.join(head + ['void main(' + ',\n          '.join(args) + ')\n{'] + ['    ' + x for x in s.decl + zero + lines] + ['}', ''])
        # the vertex program
        vert = s.vert; add, need = [], set()
        for n, g in new:
            for i, x in enumerate(g):
                need |= {u for u in s.uni if re.search(rf'\b{u}\b', x)}
                add.append(f'    {n}{"." + C[i] if len(g) > 1 else ""} = {re.sub(r"\bv(\d+)\.", r"o\1.", x)};')
        for r, l in s.links.items():
            if r not in keep: vert = re.sub(rf',\s*out float4 o{r} : TEXCOORD{l}(?=[,)])', '', vert); vert = re.sub(rf'^(\s*)o{r} = float4\(0', rf'\1float4 o{r} = float4(0', vert, count=1, flags=re.M)
        have = set(re.findall(r'^uniform float\d? (\w+)', vert, re.M)); i = vert.index('void main(')
        vert = vert[:i] + ''.join(s.uni[u][0] + '\n' for u in sorted(need - have)) + vert[i:]
        j = vert.index(')\n{'); vert = vert[:j] + ''.join(f',\n          out {fl(g)} {n} : TEXCOORD{where[n]}' for n, g in new) + vert[j:]
        k = vert.rindex('}'); vert = vert[:k] + '\n'.join(add + ['']) + vert[k:]
        here = [f'{fl(g)} {n} = {fl(g)}({", ".join(g)});' for n, g in new]
        return frag, vert, here + lines


RINGS = re.compile(r'''    r0\.xy = float2\(0\.0, 0\.0\);
    r2\.x = 0\.0;
    for \(int i\d+ = 0; .*?
            r5\.xyzw = \(r3\.xzyw \+ v2\.xyxy\);
.*?
        r0\.xy = r2\.zy;
    }
''', re.S)


def rings(frag):
    """_Magic/MinimapUI draws the rooms' outlines from the sums of 3 x 3 alphas, 1 and 2 thicknesses apart, each cut at 1:
    18 texture reads in two loops at every pixel of the map. The corners and the centre cover the same shape: on a
    straight edge two corners stand for the three reads of a side, hence the 1.5. The bounds of the coordinates go: what
    is outside the texture is its border for a clamped one."""
    if '_Outline2Thickness' not in frag: return frag
    add = ['r6.xyzw = tex2D(_MainTex, v2.xy).xyzw;', 'r0.xy = r6.ww;']
    for out, thick in (('y', '_OutlineThickness'), ('x', '_Outline2Thickness')):
        for x, y in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            add += [f'r5.xy = ((float2({x}.0, {y}.0) * (_MainTex_TexelSize.xy * float2({thick}, {thick}))) + v2.xy);',
                    'r6.xyzw = tex2D(_MainTex, r5.xy).xyzw;', f'r0.{out} = (r6.w * 1.5 + r0.{out});']
    new, n = RINGS.subn(lambda m: ''.join('    ' + l + '\n' for l in add), frag)
    if n != 1: raise No('the loops of the outlines are not as expected')
    return new


def light(frag, vert):
    try:
        less = rings(frag)
        return Light(less, vert, coords_only=less != frag).run()
    except No: return None
