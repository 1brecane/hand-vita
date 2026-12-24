#!/bin/sh
# Gathers what goes on the Vita's memory card in work/vita/scheda: copy its content to ux0: . The Steam game is only read.
# Made from the game: never publish it.
cd "$(dirname "$0")/.." || exit 1
G="${HAND_GAME:-/mnt/dati/SteamLibrary/steamapps/common/Have A Nice Death}/HaveaNiceDeath_Data"; O=work/vita/scheda/radical-data/hand
mkdir -p $O/typetrees $O/immagini
rsync -a --delete --exclude=/Managed --exclude=/Plugins "$G/" $O/Data/ && rsync -a work/typetrees/ $O/typetrees/ \
  && rsync -a --delete work/immagini/ $O/immagini/ && du -shL $O $O/*
