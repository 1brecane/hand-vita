#!/usr/bin/env python3
"""Makes the PS Vita's copy of the game's textures: half the size, in the console's own formats (a Radical texture
substitution pack, work/radical/docs/texture-subst.md). The game's files are only read.
Usage: work/venv/bin/python -I tools/immagini.py <out folder> [--log <run log>] [--jobs N] [--scale 2]
--log keeps only the asset files that run opened, for a quick pack of the scenes it visited."""
import argparse, collections, hashlib, json, os, re, sys, time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / 'work/radical/tools/texture-subst'))
import numpy as np
import subst
DATA = Path('/mnt/dati/SteamLibrary/steamapps/common/Have A Nice Death/HaveaNiceDeath_Data')
# TextureFormat: RGB24, RGBA32, ARGB32, BGRA32, DXT1, DXT5, their Crunch forms, BC7, RGB565, ARGB4444, RGBA4444
COLOR = {2, 3, 4, 5, 7, 10, 12, 13, 14, 25, 28, 29}


def pow2(v):
    """The power of two nearest to v by ratio, from 4 to 2048."""
    return min((4 << i for i in range(10)), key=lambda p: max(p / v, v / p))


def shrink(rgba, w, h):
    from PIL import Image
    a = rgba.astype(np.float32); a[..., :3] *= a[..., 3:4] / 255
    ch = [np.asarray(Image.fromarray(a[..., i]).resize((w, h), Image.BOX)) for i in range(4)]
    out = np.stack(ch, -1); al = out[..., 3:4]
    out[..., :3] = np.where(al > 0, out[..., :3] * 255 / np.maximum(al, 1e-6), 0)
    return np.clip(out + .5, 0, 255).astype(np.uint8)


def one(job):
    path, wanted, scale = job
    import UnityPy, lz4.block
    env = UnityPy.load(path)
    items, skipped = [], collections.Counter()
    for obj in env.objects:
        if obj.type.name != 'Texture2D': continue
        file = obj.assets_file.name
        if wanted and file.lower() not in wanted: continue
        t = obj.read(); info = subst.asset_info(t)
        full = info.complete_image_size
        if info.readable: skipped['readable'] += full; continue
        if info.texture_format not in COLOR: skipped[f'format {info.texture_format}'] += full; continue
        if info.width < 8 or info.height < 8: skipped['tiny'] += full; continue
        try:
            raw = t.get_image_data(); rgba = np.flipud(np.asarray(t.image.convert('RGBA')))
        except Exception as e:
            skipped[f'unreadable: {e}'[:80]] += full; continue
        info.source_sha256 = hashlib.sha256(raw).digest()
        w, h = pow2(info.width / scale), pow2(info.height / scale)
        small = shrink(rgba, w, h)
        fmt = subst.DXT1 if small[..., 3].min() >= 250 else subst.DXT5
        mips = 1
        if info.mip_count > 1:
            mips = min(subst.max_mips(w, h), info.mip_count)
        data = subst.mip_chain(small, fmt, mips)
        z = lz4.block.compress(data, mode='high_compression', compression=9, store_size=False)
        codec, stored = (subst.CODEC_LZ4, z) if len(z) < len(data) else (subst.CODEC_NONE, data)
        items.append((file, obj.path_id, info, fmt, w, h, mips, stored, codec, len(data)))
    return items, skipped


def names(path):
    import UnityPy
    return path, [getattr(f, 'name', n).lower() for b in UnityPy.load(path).files.values() for n, f in getattr(b, 'files', {}).items()]


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('out'); ap.add_argument('--log'); ap.add_argument('--jobs', type=int, default=5)
    ap.add_argument('--scale', type=float, default=2); a = ap.parse_args()
    t0 = time.time()
    bundles = sorted(str(p) for p in (DATA / 'StreamingAssets/aa').rglob('*.bundle'))
    plain = [str(DATA / n) for n in subst.serialized_files(DATA)]
    wanted = None
    with ProcessPoolExecutor(a.jobs) as ex:
        index = ROOT / 'work/bundle-files.json'
        if index.exists(): inside = json.load(open(index))
        else:
            inside = dict(ex.map(names, bundles, chunksize=4)); json.dump(inside, open(index, 'w'))
        if a.log:
            log = open(a.log, errors='replace').read()
            wanted = {m.lower() for m in re.findall(r'CAB-[0-9a-f]{32}', log)} | {Path(p).name.lower() for p in plain}
            bundles = [b for b in bundles if wanted & set(inside[b])]
        jobs = [(p, wanted, a.scale) for p in sorted(bundles + plain, key=lambda p: -os.path.getsize(p))]
        w = subst.Writer('have-a-nice-death'); skipped = collections.Counter(); before = after = 0
        for items, sk in ex.map(one, jobs):
            skipped += sk
            for file, pid, info, fmt, tw, th, mips, stored, codec, size in items:
                w.add_stored(file, pid, info, fmt, tw, th, mips, stored, codec); before += info.complete_image_size; after += size
    w.write(Path(a.out))
    print(f'{len(jobs)} files, {len(w.items)} textures: {before/2**20:.0f} MB on disk -> {after/2**20:.0f} MB in memory; {time.time()-t0:.0f} s')
    print('left as they are (MB):', {k: round(v / 2**20, 1) for k, v in skipped.most_common()})


if __name__ == '__main__': main()
