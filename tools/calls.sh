#!/bin/sh
# Plays under gdb and prints a short stack whenever one of the named game functions runs.
# Usage: tools/calls.sh <frames> <symbol pattern>...   (names as in: nm -C work/play/game/GameAssembly.so)
cd "$(dirname "$0")/../work" || exit 1
N=$1; shift
# The names are read once per build: the library is over 500 MB.
[ play/syms.txt -nt play/game/GameAssembly.so ] || nm play/game/GameAssembly.so | grep -E " [tT] .*_m[0-9]" | awk '{print $3}' > play/syms.txt
{ echo 'set pagination off'; echo 'set debuginfod enabled off'; echo 'set breakpoint pending on'; echo 'handle SIGPWR SIGXCPU nostop noprint pass'
for p in "$@"; do for s in $(grep -E "[0-9]${p}_m[0-9]" play/syms.txt | head -4); do
printf 'break %s\ncommands\nsilent\nprintf "\\nCALL "\nbt %s\ncont\nend\n' "$s" "${DEPTH:-6}"; done; done; echo run; echo kill; } > play/calls.gdb
grep -c '^break' play/calls.gdb
SDL_VIDEODRIVER=x11 RADICAL_VSYNC=0 RADICAL_WINDOW=normal RADICAL_AUDIO=null DXVK_LOG_PATH=none timeout "${BOOT_SECONDS:-50}" gdb -q -batch -x play/calls.gdb --args ./play/radical \
  --game "${HAND_GAME:-/mnt/dati/SteamLibrary/steamapps/common/Have A Nice Death}" --work play/run --schemas typetrees \
  --game-assembly play/game/GameAssembly.so --frames "$N" > play/calls.txt 2>&1
grep -E '^(CALL|#[0-9])|LoadScene\(|UnloadScene\(' play/calls.txt | sed -E 's/0x[0-9a-f]{12,} in //; s/ from .*//; s/_m[0-9]{12,}//g; s/\(.*//' | cut -c1-130
