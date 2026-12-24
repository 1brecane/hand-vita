#!/usr/bin/env python3
"""Rebuilds until the translation passes, listing in pack/stubs.txt each game method dn2cpp refuses. Stops on any other error."""
import re, subprocess, sys
from pathlib import Path

root = Path(__file__).resolve().parent.parent
LOG = root / "work/build/recovered/linux-x64-release-dn2cpp/dn2cpp.log"
OWNERS = root / "work/methods.tsv"      # assembly, Cecil type name, method
owners = {}
for line in OWNERS.read_text().splitlines():
    a, t, m = line.split("\t")
    owners.setdefault((t.replace("/", ".") + "." + m), set()).add((a, t, m))
    owners.setdefault((t.split("/")[-1] + "." + m), set()).add((a, t, m))

# Libraries the loop may stub by itself. The game's own code, Odin and Addressables get a real fix by hand.
AUTO = {"Unity.RenderPipelines.Core.Runtime", "Unity.RenderPipelines.Universal.Runtime", "Unity.Burst", "Unity.Burst.Unsafe",
        "Unity.VisualEffectGraph.Runtime", "VFXGraph.OutputEventHandlers", "Facepunch.Steamworks.Win32", "MagicPlatformSteam",
        "FMODUnityResonance", "MDS.MagicDebug"}

def run(*cmd):
    return subprocess.run(cmd, cwd=root, capture_output=True, text=True)

for i in range(int(sys.argv[1]) if len(sys.argv) > 1 else 40):
    r = run("tools/container/run.sh", "python3", "-I", "tools/make_pack.py", "/game")
    if r.returncode: sys.exit(r.stdout + r.stderr)
    r = run("tools/build.sh", "tools", "recover", "repair", "link")
    if r.returncode: sys.exit("prepare failed\n" + r.stdout)
    r = run("tools/build.sh", "il2cpp")
    if r.returncode == 0:
        print("il2cpp stage passed"); break
    err = next((l for l in LOG.read_text().splitlines() if l.startswith("error:")), None)
    if not err:
        sys.exit("not a translation error\n" + r.stdout[-1500:])
    # The method refused, then what reaches it: the nearest one that is in a library the loop may stub.
    m = re.match(r"error: (\S+?): (.*)", err)
    chain = re.search(r"\[chain: (.*?)\]?$", err)
    names = ([m.group(1)] if m else []) + (chain.group(1).split(" <- ")[1:6] if chain else [])
    listed = (root / "pack/stubs.txt").read_text()
    pick = None
    for name_ in names:
        hit = owners.get(name_)
        if not hit: continue
        a, t, name = next(iter(hit))
        if len(hit) == 1 and a in AUTO and name not in (".ctor", ".cctor") and f"{a}\t{t}\t{name}\t" not in listed: pick = (a, t, name)
        break
    if not pick: sys.exit(f"needs a real fix: {err[:900]}")
    a, t, name = pick
    row = f"{a}\t{t}\t{name}"
    why = re.sub(r"\s*\[chain:.*", "", m.group(2))[:200]
    with open(root / "pack/stubs.txt", "a") as f: f.write(f"{row}\t{why}\n")
    print(f"{i + 1}. {a}: {t}::{name}  ({why})", flush=True)
