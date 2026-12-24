#!/usr/bin/env python3
"""Legge un psp2dmp della Vita: thread, registri, e indirizzi del gioco trovati sulla pila.
uso: leggi_errore.py <file.psp2dmp> <elf con simboli>"""
import bisect, gzip, struct, subprocess, sys
raw = open(sys.argv[1], 'rb').read(); elf = sys.argv[2]
if raw[:2] == b'\x1f\x8b': raw = gzip.decompress(raw)
u32 = lambda d, o: struct.unpack_from('<I', d, o)[0]
cs = lambda d, o: d[o:o+32].split(b'\0')[0].decode('latin1')
phoff = u32(raw, 28); phsz, phn = struct.unpack_from('<HH', raw, 42)
notes, segs = {}, []
for i in range(phn):
    t, off, va, _, fs, ms, fl, al = struct.unpack_from('<8I', raw, phoff + i*phsz)
    if t == 1: segs.append((va, raw[off:off+fs]))
    elif t == 4:
        o = off
        while o + 12 <= off + fs:
            ns, ds, _ = struct.unpack_from('<3I', raw, o); o += 12
            n = raw[o:o+ns].split(b'\0')[0].decode('latin1'); o += (ns+3) & ~3
            notes[n] = raw[o:o+ds]; o += (ds+3) & ~3
print('note:', {k: len(v) for k, v in notes.items()})
mods = []; d = notes['MODULE_INFO']; o = 8
for _ in range(u32(d, 4)):
    n, name = u32(d, o+0x4C), cs(d, o+0x24); o += 0x50
    for s in range(n):
        size, start = u32(d, o+8), u32(d, o+0xC) if False else u32(d, o+8)
        mods.append((name, s, struct.unpack_from('<5I', d, o))); o += 0x14
    o += 0x10
syms = []
for l in subprocess.run(['arm-vita-eabi-nm', '-n', elf], capture_output=True, text=True).stdout.splitlines():
    p = l.split(maxsplit=2)
    if len(p) == 3 and p[1] in 'tTwW' and not p[2].startswith('$'): syms.append((int(p[0], 16) & ~1, p[2]))
ks = [s[0] for s in syms]
ranges = []
for name, s, f in mods:
    # f = size, attr, start, memsz, align: si prende la coppia plausibile
    st = next((x for x in f if x >= 0x81000000 and x < 0xF8000000), 0)
    sz = max((x for x in f if x < 0x10000000), default=0); ranges.append((name, s, st, sz))
main = [r for r in ranges if r[0].startswith('radical')] or ranges[:2]
print('modulo:', [(n, s, hex(a), hex(z)) for n, s, a, z in main])
base = main[0][2]; size = main[0][3]
def where(a):
    if base <= a < base+size:
        v = a - base + 0x81000000; i = bisect.bisect(ks, v & ~1) - 1
        return f'{syms[i][1]}+{(v & ~1)-syms[i][0]:#x} [{v:#x}]'
    for n, s, st, sz in ranges:
        if st and st <= a < st+sz: return f'{n}@{s}+{a-st:#x}'
def mem(a):
    for va, b in segs:
        if va <= a < va+len(b): return b[a-va:]
regs = {}; d = notes['THREAD_REG_INFO']; o = 8
for _ in range(u32(d, 4)):
    regs[u32(d, o+4)] = struct.unpack_from('<16I', d, o+8); o += u32(d, o)
d = notes['THREAD_INFO']; o = 8
for _ in range(u32(d, 4)):
    uid, name, stop = u32(d, o+4), cs(d, o+8), u32(d, o+0x74)
    r = regs.get(uid)
    if stop: 
        print(f'\n*** {name} motivo {stop:#x}')
        for i, v in enumerate(r): print(f'  r{i:<2} {v:#010x} {where(v) or ""}')
        st = mem(r[13]) or b''; k = 0
        print('  pila', len(st))
        for q in range(0, len(st)-3, 4):
            v = u32(st, q); w = where(v)
            if w and v & 1 and base <= v < base+size: print(f'   +{q:#06x} {w}'); k += 1
            if k > 70: break
    else: print('thread', name, hex(r[15]) if r else '', (where(r[15]) or '') if r else '')
    o += u32(d, o)
