#!/usr/bin/env python3
"""Checks that every texture in the PS Vita's pack was made from this copy of the game: each original's fields and
SHA-256 against the manifest's. When all match it writes work/vita/fiducia/radical-textures.required, which goes in the console's
Data folder: the engine then trusts the pack instead of reading and hashing each original at its first use
(work/radical/docs/texture-subst.md, "Binding to the data"). The game's files are only read.
Usage: work/venv/bin/python -I tools/controlla_immagini.py [pack folder] [--jobs N]"""
import argparse, gc, hashlib, json, os, sys, time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from immagini import DATA, ROOT, subst


def originals(job):
    path, wanted = job
    import UnityPy
    out = []; env = UnityPy.load(path)
    for obj in env.objects:
        key = (obj.assets_file.name.lower(), obj.path_id)
        if obj.type.name != 'Texture2D' or key not in wanted: continue
        t = obj.read()
        out.append((key, subst.asset_info(t, hashlib.sha256(t.get_image_data()).digest())))
    del env; gc.collect()  # UnityPy's objects hold each other: without this each file read stays in memory
    return out


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('pack', nargs='?', default=str(ROOT / 'work/immagini'))
    ap.add_argument('--jobs', type=int, default=2); a = ap.parse_args(); t0 = time.time()
    pack = Path(a.pack) / 'manifest.bin'; m = subst.read_manifest(pack.read_bytes())
    want = {(r.file.lower(), r.path_id): r for r in m.textures}
    paths = [str(p) for p in (DATA / 'StreamingAssets/aa').rglob('*.bundle')] + [str(DATA / n) for n in subst.serialized_files(DATA)]
    index = ROOT / 'work/bundle-files.json'  # made by immagini.py: skips the bundles with none of the pack's files
    if index.exists():
        inside = json.load(open(index)); files = {f for f, _ in want}
        paths = [p for p in paths if p not in inside or files & set(inside[p])]
    seen, bad = set(), []
    with ProcessPoolExecutor(a.jobs) as ex:
        keys = frozenset(want)
        for found in ex.map(originals, [(p, keys) for p in sorted(paths, key=os.path.getsize, reverse=True)]):
            for key, info in found:
                r = want[key]; seen.add(key)
                if info != r.asset: bad.append((key, info, r.asset))
    missing = set(want) - seen
    print(f'{len(want)} textures in the pack: {len(seen) - len(bad)} match, {len(bad)} differ, {len(missing)} not found; {time.time()-t0:.0f} s')
    for x in (bad + sorted(missing))[:10]: print(' ', x)
    if bad or missing or not want: sys.exit(1)
    print('written:', *subst.write_required(ROOT / 'work/vita/fiducia', pack))


if __name__ == '__main__': main()
