#!/bin/sh
# Plays under gdb and prints the stack where the game stops. Usage: tools/crash.sh [frames] (RADICAL_INPUT_SCRIPT for keys)
cd "$(dirname "$0")/../work" || exit 1
SDL_VIDEODRIVER=x11 RADICAL_WINDOW=normal RADICAL_AUDIO=null DXVK_LOG_PATH=none timeout "${BOOT_SECONDS:-90}" gdb -q -batch \
  -ex 'set pagination off' -ex 'set debuginfod enabled off' -ex 'set breakpoint pending on' -ex 'handle SIGPWR SIGXCPU nostop noprint pass' -ex run -ex bt -ex 'info registers rip rdi rax' -ex kill --args ./play/radical \
  --game "${HAND_GAME:-/mnt/dati/SteamLibrary/steamapps/common/Have A Nice Death}" --work play/run --schemas typetrees \
  --game-assembly play/game/GameAssembly.so --frames "${1:-2000}" > play/gdb.txt 2>&1
grep -vE '^[IWE] |New Thread|Thread .* exited' play/gdb.txt | cut -c1-230 | tail -50
