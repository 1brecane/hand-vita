# hand-vita

An unofficial, work-in-progress port of **Have a Nice Death** to the PlayStation Vita. It runs natively: the game's C#
code is translated to C++ with [dn2cpp](https://github.com/takuma-komatsu/dn2cpp), and
[Radical](https://github.com/xob0t/radical), an open runtime, takes the place of the Unity engine.

**No game files here, and no VPK.** You need your own copy of the game (Steam build 20286098). What the build makes
contains code and data from the game: don't share it.

## State

The tutorial and the first levels can be played on a real Vita, mostly at 30-55 fps, with drops when many enemies are on
screen. The longest test so far, 17 minutes with several level changes, a boss, the shop and a death, ended without a
crash. Not finished:

- free memory runs very low after several levels, so a crash is still possible
- long loads (15-35 seconds for a level, close to a minute to start the game)
- no audio and no videos
- effects made with VFX Graph (dash trail, hits) aren't drawn
- some colours and fog are wrong; the button icons are Xbox ones

## What's here

| Folder | Content |
| --- | --- |
| `patches/` | changes to Radical and dn2cpp |
| `pack/` | what Radical needs to know about this game: assembly hashes, IL passes, small replacements |
| `tools/` | build scripts, shader and texture converters, test and crash-reading tools |
| `work/` | everything built or taken from the game (ignored by git) |

## Building

The scripts are written for my Linux PC and there is no one-command build yet. The pieces are:

1. podman, [VitaSDK](https://vitasdk.org) in `~/vitasdk` (or `VITASDK`), and `HAND_GAME` set to the game's folder.
   The container images are in `tools/container/`.
2. Radical in `work/radical` at `35b2959531c6586f2c40ed923a80c788d25abfd6` with `patches/radical.patch`, and dn2cpp in
   `work/radical/work/dn2cpp` at `6d496ed1aa6ce8a9c45d1015542b2c974cd1ca2c` with `patches/dn2cpp-full.patch`.
3. `tools/build.sh` and `tools/build_game.sh` for the PC build, `tools/prova_taglio.py` and `tools/build_vita.sh` for the
   Vita package, `tools/prepara_scheda.sh` for the data that goes in `ux0:`. The Python tools run in a virtual
   environment in `work/venv` with numpy, Pillow, UnityPy and lz4.

Each script says what it does at the top.

## Credits

Radical by xob0t and dn2cpp by Takuma Komatsu, both under the MIT license; the patches are changes to their code, and
to the Boehm garbage collector that dn2cpp includes. Their licenses are in `licenses/`. My own code is MIT too (`LICENSE`).
Have a Nice Death belongs to Magic Design Studios and its publisher. This project isn't affiliated with them.
