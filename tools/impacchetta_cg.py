#!/usr/bin/env python3
"""Copies a folder of Cg programs with its sources in one file, cg-sources.pack: on the PS Vita each file opened from the
package takes tens of milliseconds, and the game has over 500. Usage: impacchetta_cg.py <from> <to>"""
import sys
from pathlib import Path
src, dst = Path(sys.argv[1]), Path(sys.argv[2]); dst.mkdir(parents=True, exist_ok=True)
manifest = (src / 'cg-programs.txt').read_bytes()
out = b''.join(f'{p.name}\t{p.stat().st_size}\n'.encode() + p.read_bytes() for p in sorted(src.glob('*.cg')))
for name, data in (('cg-programs.txt', manifest), ('cg-sources.pack', out)):
    f = dst / name
    if not f.exists() or f.read_bytes() != data: f.write_bytes(data)
print(f'{dst}: {len(list(src.glob("*.cg")))} sources, {len(out)} bytes')
