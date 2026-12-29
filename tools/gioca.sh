#!/bin/sh
# Opens the game in a window on this PC, from the copy in work/play. Usage: tools/gioca.sh
# Saves and logs stay in work/play/run; the Steam game is only read.
cd "$(dirname "$0")/../work" || exit 1
[ -f play/game/GameAssembly.so ] || { echo "La copia giocabile non è ancora pronta (work/play/game)."; exit 1; }
mkdir -p play/run
# X11 (through XWayland): the window's own size, which Wayland leaves to the program.
SDL_VIDEODRIVER=x11 RADICAL_VSYNC="${RADICAL_VSYNC:-1}" RADICAL_WINDOW="${RADICAL_WINDOW:-normal}" RADICAL_AUDIO=null DXVK_LOG_PATH=none ${HAND_GDB:+gdb -q -batch -x "$HAND_GDB" --args} ./play/radical \
  --game "${HAND_GAME:-/mnt/dati/SteamLibrary/steamapps/common/Have A Nice Death}" --work play/run --schemas typetrees \
  --game-assembly "play/${HAND_BUILD:-game}/GameAssembly.so" "$@" > play/log.txt 2>&1
r=$?
echo "Chiuso (codice $r). Registro: $PWD/play/log.txt"
exit $r
