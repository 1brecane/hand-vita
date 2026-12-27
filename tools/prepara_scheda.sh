#!/bin/sh
# Gathers what goes on the Vita's memory card in work/vita/scheda: copy its content to ux0: . The Steam game is only read.
# Made from the game: never publish it.
cd "$(dirname "$0")/.." || exit 1
G="${HAND_GAME:-/mnt/dati/SteamLibrary/steamapps/common/Have A Nice Death}/HaveaNiceDeath_Data"; O=work/vita/scheda/radical-data/hand
mkdir -p $O/typetrees $O/immagini
A=StreamingAssets/aa/StandaloneWindows; R=work/riordinati; mkdir -p $R $O/Data/$A
# The bundles of assets with their objects in the order the engine reads them (tools/riordina.py): much shorter loads.
for f in "$G/$A"/*_assets_all*.bundle; do
  n=$(basename "$f"); [ "$R/$n" -nt "$f" ] && [ "$R/$n" -nt tools/riordina.py ] || printf '%s\0%s\0' "$f" "$R/$n"
done | xargs -0 -r -n2 -P2 work/venv/bin/python -I tools/riordina.py || exit 1
rsync -a --delete --exclude=/Managed --exclude=/Plugins --exclude='*_assets_all*.bundle' "$G/" $O/Data/ && rsync -a $R/ $O/Data/$A/ && rsync -a work/typetrees/ $O/typetrees/ \
  && rsync -a --delete work/immagini/ $O/immagini/ && du -shL $O $O/*
