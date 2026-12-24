#!/bin/sh
# Plays the current engine build in the window for N frames, saves some pictures and sums up the errors.
# Usage: tools/try.sh [frames] [frames to save]
cd "$(dirname "$0")/.." || exit 1
cp work/radical/build-gpu/radical work/play/radical.new && mv work/play/radical.new work/play/radical
export RADICAL_VSYNC=0 RADICAL_RENDER_SHOT="${2:-60,300,599}" RADICAL_RENDER_PROBE_DIR="$PWD/work/play/shots"
rm -f work/play/shots/shot-*-backbuffer.png
timeout "${BOOT_SECONDS:-70}" tools/gioca.sh --frames "${1:-600}"
O=work/play/log.txt
echo "field warnings: $(grep -c '^W fields' $O)"
grep -E '^[EF] ' $O | cut -c1-240 | sed -E 's/\[[0-9.,]+ - [0-9]+\]//' | sort | uniq -c | sort -rn | head -40
grep -E 'LoadScene|active scene' $O | tail -5 | cut -c1-200
ls -s work/play/shots
