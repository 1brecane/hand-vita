#!/bin/sh
# Boots the game on this PC, drawing off screen. Usage: tools/boot.sh [frames] [frames to save as PNG, comma separated]
# Output goes to work/run/out.txt, pictures to work/run/shots. Prints radical's real exit code.
cd "$(dirname "$0")/../work" || exit 1
mkdir -p run/shots
HAND_IMAGE=hand-vita-gpu ../tools/container/run.sh sh -c "RADICAL_WINDOW=hidden RADICAL_AUDIO=null \
  RADICAL_RENDER_SHOT=${2:-60,119} RADICAL_RENDER_PROBE_DIR=run/shots timeout ${BOOT_SECONDS:-90} \
  xvfb-run -a ./radical/build-gpu/radical --game /game --work run --schemas typetrees \
  --game-assembly build/recovered-build/linux-x64-dn2cpp/GameAssembly.so --frames ${1:-120} > run/out.txt 2>&1; echo \"exit \$?\""
