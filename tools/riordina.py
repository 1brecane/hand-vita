#!/usr/bin/env python3
"""Puts the objects of the game's asset bundles in the order the engine asks for them: each prefab's own pieces one after
the other, as they refer to one another, instead of scattered over the whole file by their IDs. A load then goes through
a bundle once instead of jumping about in it, which on the PS Vita means unpacking the same blocks again and again.
Only where each object lies changes; every object's bytes are compared with the original's before anything is written.
Usage: riordina.py <in.bundle> <out.bundle>   (the Steam game is only read; the result is made from it: never publish it)
Bundles of scenes are copied as they are: a scene is read whole."""
import os, shutil, struct, sys
import lz4.block, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'work/radical/tools'))
import serialized_order
BLOCK = 128 << 10


def cstr(b, p):
    e = b.index(b'\0', p); return b[p:e], e + 1


def unpack(b):
    """(the bytes before the sizes, version, flags, info prefix, nodes, stream)"""
    sig, p = cstr(b, 0); ver, = struct.unpack_from('>I', b, p); p += 4
    _, p = cstr(b, p); _, p = cstr(b, p)
    head = b[:p]; size, cinfo, uinfo, flags = struct.unpack_from('>qIII', b, p); p += 20
    if sig != b'UnityFS' or ver < 7 or size != len(b) or flags & 0x80 or not flags & 0x40: raise ValueError('not a bundle this reads')
    p += -p % 16
    info = b[p:p + cinfo]; p += cinfo
    if flags & 0x3f: info = lz4.block.decompress(info, uinfo)
    if flags & 0x200: p += -p % 16
    out, q = [], 20; n, = struct.unpack_from('>i', info, 16)
    for _ in range(n):
        u, c, f = struct.unpack_from('>IIH', info, q); q += 10
        out.append(b[p:p + c] if not f & 0x3f else lz4.block.decompress(b[p:p + c], u)); p += c
    n, = struct.unpack_from('>i', info, q); q += 4; nodes = []
    for _ in range(n):
        off, sz, f = struct.unpack_from('>qqI', info, q); name, q = cstr(info, q + 20); nodes.append((off, sz, f, name))
    return head, flags, info[:16], nodes, b''.join(out)


def pack(head, flags, prefix, files):
    """files: (flags, name, bytes)"""
    stream = b''.join(d for _, _, d in files); info = [prefix]; blocks = []; rec = []
    for i in range(0, len(stream), BLOCK):
        u = stream[i:i + BLOCK]; c = lz4.block.compress(u, mode='high_compression', compression=9, store_size=False)
        f = 3
        if len(c) >= len(u): c, f = u, 0
        blocks.append(c); rec.append(struct.pack('>IIH', len(u), len(c), f))
    info += [struct.pack('>i', len(rec)), *rec, struct.pack('>i', len(files))]; off = 0
    for f, name, d in files: info.append(struct.pack('>qqI', off, len(d), f) + name + b'\0'); off += len(d)
    info = b''.join(info); c = lz4.block.compress(info, mode='high_compression', compression=9, store_size=False)
    out = bytearray(head + bytes(20)); out += bytes(-len(out) % 16); out += c
    if flags & 0x200: out += bytes(-len(out) % 16)
    for x in blocks: out += x
    struct.pack_into('>qIII', out, len(head), len(out), len(c), len(info), flags)
    return bytes(out)


def order(lay):
    """The objects as a load meets them: from each asset of the bundle's list, everything it refers to in this file, depth
    first in the order of the fields. A reference is a zero file ID and the 64-bit ID of an object of the file."""
    objs = [o for o in lay.physical if o.size]; ids = np.array([o.path_id for o in objs], np.int64)
    if len(ids) > 9 and np.abs(ids).max() < 1 << 32: return None        # small IDs, as in scenes, look like any number
    base = lay.base; n = (len(lay.data) - base) // 4
    a = np.frombuffer(lay.data, '<u4', n, base); lo, hi = a[1:-1].astype(np.int64), a[2:].astype(np.int64)
    at = np.flatnonzero((a[:-2] == 0) & (lo | hi != 0)); val = lo[at] | (hi[at] << 32)
    s = np.argsort(ids); k = np.minimum(np.searchsorted(ids[s], val), len(ids) - 1); ok = ids[s][k] == val
    at, to = at[ok] * 4 + base, s[k[ok]]
    starts = np.array([o.start for o in objs]); who = np.searchsorted(starts, at, 'right') - 1
    first = np.searchsorted(who, np.arange(len(objs) + 1)); to = to.tolist(); first = first.tolist()
    seen = bytearray(len(objs)); out = []
    roots = [i for i, o in enumerate(objs) if o.cls == 142]             # the AssetBundle object: its list, in order
    for r in roots: seen[r] = 1; out.append(r)
    top = [t for r in roots for t in to[first[r]:first[r + 1]]]
    # The list of assets comes after the table of what each needs: the assets themselves are its GameObjects first.
    for i in [t for t in top if objs[t].cls == 1] + top + list(range(len(objs))):
        stack = [i]
        while stack:
            i = stack.pop()
            if seen[i]: continue
            seen[i] = 1; out.append(i); stack.extend(reversed(to[first[i]:first[i + 1]]))
    return [objs[i].path_id for i in out]


def main(src, dst):
    b = open(src, 'rb').read(); name = os.path.basename(src)
    head, flags, prefix, nodes, stream = unpack(b); files = []; moved = 0; del b
    single = sum(1 for n in nodes if not n[3].endswith((b'.resS', b'.resource'))) == 1
    for off, sz, f, node in nodes:
        d = stream[off:off + sz]
        if single and f & 4:
            lay = serialized_order.Layout(d); ids = order(lay)
            if ids: d = lay.pack(ids); lay.verify(d); moved = len(ids)
        files.append((f, node, d))
    if not moved: shutil.copyfile(src, dst); print(name, 'as it is'); return
    del stream
    new = pack(head, flags, prefix, files)
    _, f2, p2, n2, s2 = unpack(new)
    if (f2, p2) != (flags, prefix) or [(n[2], n[3], s2[n[0]:n[0] + n[1]]) for n in n2] != [(f, n, d) for f, n, d in files]:
        raise SystemExit(name + ': the new bundle does not read back')
    with open(dst + '.tmp', 'wb') as f: f.write(new)
    os.replace(dst + '.tmp', dst); print(name, moved, 'objects in order,', len(new), 'bytes')


main(*sys.argv[1:3])
