#!/usr/bin/env python3
"""Writes pack/game-pack.json: Radical's description of Have a Nice Death (hashes only, no game files)."""
import hashlib, json, sys
from pathlib import Path

GAME = Path(sys.argv[1] if len(sys.argv) > 1 else "/game")
MANAGED = "HaveaNiceDeath_Data/Managed"
# The game's own code and the packages it ships, dependencies included. Editor, Burst compiler and recorder tools are left out.
ASSEMBLIES = """UnityEngine.UI Unity.InternalAPIEngineBridge.001 Unity.TextMeshPro Unity.Mathematics Unity.Burst Unity.Burst.Unsafe
Unity.Timeline Cinemachine Unity.RenderPipelines.Core.Runtime Unity.RenderPipelines.Universal.Runtime
Unity.VisualEffectGraph.Runtime VFXGraph.OutputEventHandlers Unity.ResourceManager Unity.Addressables
Unity.2D.Common.Runtime Unity.2D.Animation.Runtime Unity.2D.IK.Runtime Unity.2D.SpriteShape.Runtime
Sirenix.OdinInspector.Attributes Sirenix.Serialization.Config Sirenix.Serialization
FMODUnity FMODUnityResonance Rewired_Core MDS.Rewired I2Localization
MDSMultiplatformBase MagicPlatformSteam MDS.Octopus.Runtime MagicLib MagicVisual MagicUI MagicLoading MagicGenerator
Unity.MagicGPE MDS.MagicSound MDS.MagicDebug MDS.MagicRoomEditor MagicGameplay Assembly-CSharp-firstpass Assembly-CSharp""".split()

# Assemblies whose native plugin calls are stubbed (tools/pinvokes lists them).
NATIVE = {"FMODUnity", "Rewired_Core", "MagicLib", "MagicUI", "Assembly-CSharp-firstpass"}

ODIN = {"Sirenix.Serialization", "Sirenix.Utilities"}

# Assemblies that list the loaded assemblies or create objects by type (pack/passes/RuntimeTypes.cs).
RUNTIME_TYPES = {"Sirenix.Serialization", "Rewired_Core", "Unity.Addressables", "Unity.ResourceManager",
                 "Unity.RenderPipelines.Core.Runtime", "Unity.Burst", "MagicGameplay"}

managed = GAME / MANAGED
missing = [a for a in ASSEMBLIES if not (managed / f"{a}.dll").is_file()]
if missing:
    sys.exit(f"missing assemblies: {missing}")
files = {f"{MANAGED}/{p.name}": hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(managed.glob("*.dll"))}
pack = {
    "format": 1, "name": "hand",
    "game": {"scripting": "mono", "install": "/game", "managed_dir": MANAGED,
             "builds": [{"name": "Steam build 20286098", "files": files}]},
    "toolchain": {"cecil": "../work/ext/cecil/x/lib/net40/Mono.Cecil.dll"},
    "pass_sources": ["passes/*.cs", "shared/*.cs"],
    "assemblies": [{"name": a, "passes": (["NativeStubs"] if a in NATIVE else []) + (["OdinAot"] if a in ODIN else []) + (["SteamOut"] if a == "Assembly-CSharp" else []) + (["DebugServerOut"] if a == "MDS.MagicDebug" else []) + (["AddressablesAot"] if a == "Unity.Addressables" else []) + ["BurstOff", "ListedStubs"]} for a in ASSEMBLIES],
}
root = Path(__file__).resolve().parent.parent
stubs = [l.split("\t")[:3] for l in (root / "pack/stubs.txt").read_text().splitlines() if l and not l.startswith("#")]
rows = "".join("        new[] { %s },\n" % ", ".join(json.dumps(x) for x in s) for s in stubs)
(root / "pack/passes/StubList.cs").write_text(
    "// Written by tools/make_pack.py from pack/stubs.txt.\nstatic class StubList\n{\n    public static readonly string[][] Entries =\n    {\n" + rows + "    };\n}\n")
for a in pack["assemblies"]:
    if a["name"] in RUNTIME_TYPES:
        a["passes"].append("RuntimeTypes")
(root / "pack/compat/HandAssemblies.cs").write_text(
    "// Written by tools/make_pack.py.\npublic static class HandAssemblies\n{\n    public static readonly string[] Names =\n    {\n"
    + "".join(f'        "{n}",\n' for n in ["UnityEngine.CoreModule", *ASSEMBLIES]) + "    };\n}\n")
pack["assemblies"].insert(0, {"name": "HandCompat", "replacement": {"sources": ["compat/*.cs", "shared/*.cs"], "new_assembly": True, "references":
                              ["mscorlib.dll", "System.dll", "System.Core.dll", "UnityEngine.CoreModule.dll", "Sirenix.Serialization.dll", "Unity.ResourceManager.dll"]}})
for a in pack["assemblies"]:
    if a["name"] == "MagicPlatformSteam":      # our own: no Steam
        a.clear()
        a.update({"name": "MagicPlatformSteam", "replacement": {"sources": ["platform/*.cs"], "bound_by": ["Assembly-CSharp"], "references":
                  ["mscorlib.dll", "System.dll", "System.Core.dll", "UnityEngine.CoreModule.dll", "UnityEngine.JSONSerializeModule.dll", "MDSMultiplatformBase.dll", "MagicLib.dll", "MagicGameplay.dll", "Rewired_Core.dll",
                   "MagicLoading.dll", "UnityEngine.Physics2DModule.dll"]}})
out = Path(__file__).resolve().parent.parent / "pack/game-pack.json"
out.write_text(json.dumps(pack, indent=1) + "\n")
print(out, len(files), "files pinned,", len(ASSEMBLIES), "assemblies")
