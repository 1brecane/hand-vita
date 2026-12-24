#!/usr/bin/env python3
"""Converts the linked game again with dn2cpp's trimming, into work/taglio/cpp. The build that is played is not touched.
Usage (in the container): prova_taglio.py [extra dn2cpp options]
--vita as the first option: for tools/build_vita.sh, against the Windows .NET libraries (work/net-win, from Microsoft's
nuget package), whose system calls Radical's Vita layer knows, into work/vita/cpp."""
import glob, json, os, subprocess, sys
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
W, A = ROOT + '/work', ROOT + '/work/build/recovered/linux-x64-release-dn2cpp'
names = [a['name'] for a in json.load(open(ROOT + '/pack/game-pack.json'))['assemblies']]
root = f'{A}/linked/{names[0]}.dll'
vita = sys.argv[1:2] == ['--vita']; extra = sys.argv[2:] if vita else sys.argv[1:]
out = W + ('/vita' if vita else '/taglio')
cmd = [os.environ['DOTNET_ROOT'] + '/dotnet', W + '/radical/tools/dn2cpp-radical/bin/Release/net11.0/dn2cpp.dll', root,
       '-o', out + '/cpp', '--auto-ref', '--no-ildiet', *extra]
if vita:
    cmd += ['-r', *glob.glob(W + '/net-win/rt/runtimes/win-x64/lib/net*/System.Private.CoreLib.dll')]  # brings the rest
for r in sorted(glob.glob(A + '/linked/*.dll')):
    if r != root: cmd += ['-r', r]
shake = {l.strip() for l in open(ROOT + '/pack/shake.txt') if l[0] != '#'}
for n in names:
    if n not in shake: cmd += ['--root-assembly', n]
cmd += ['--link-xml', ROOT + '/pack/link.xml', '--persistent-calls', A + '/persistent-calls.tsv',
        '--engine-classes', A + '/engine-classes.txt']
sys.exit(subprocess.run(cmd, cwd=out).returncode)
