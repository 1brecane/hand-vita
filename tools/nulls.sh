#!/bin/sh
# Plays under gdb and prints, for each null reference the game throws, the function and the test that failed.
# Usage: tools/nulls.sh [frames] (RADICAL_INPUT_SCRIPT for keys)
cd "$(dirname "$0")/../work" || exit 1
cat > play/nulls.gdb <<'G'
set pagination off
set debuginfod enabled off
set breakpoint pending on
handle SIGPWR SIGXCPU nostop noprint pass
break dn2cpp_throw_null_reference
commands
silent
printf "\nNULLREF "
bt 5
up
printf "RET %#lx\n", $pc
cont
end
run
kill
G
SDL_VIDEODRIVER=x11 RADICAL_VSYNC=0 RADICAL_WINDOW=normal RADICAL_AUDIO=null DXVK_LOG_PATH=none timeout "${BOOT_SECONDS:-60}" gdb -q -batch -x play/nulls.gdb --args ./play/radical \
  --game "${HAND_GAME:-/mnt/dati/SteamLibrary/steamapps/common/Have A Nice Death}" --work play/run --schemas typetrees \
  --game-assembly play/game/GameAssembly.so --frames "${1:-8000}" > play/nulls.txt 2>&1
grep -E '^(NULLREF|#[0-4]|RET)' play/nulls.txt | cut -c1-150
