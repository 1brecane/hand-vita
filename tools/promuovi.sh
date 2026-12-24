#!/bin/sh
# Makes the tested new build (work/play/game-nuova) the one that is played; the one before it goes to work/play/game-vecchia.
cd "$(dirname "$0")/../work/play" || exit 1
[ -f game-nuova/GameAssembly.so ] || { echo "no work/play/game-nuova"; exit 1; }
rm -rf game-vecchia; mv game game-vecchia && mv game-nuova game && echo "real exit 0"
