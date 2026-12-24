#!/bin/sh
# Translates and compiles the game, into work/play/game-nuova: test it with HAND_BUILD=game-nuova tools/try.sh, then tools/promuovi.sh
# makes it the copy tools/gioca.sh plays (work/play/game).
cd "$(dirname "$0")/.." || exit 1
tools/build.sh il2cpp package > work/il2cpp.status 2>&1; r=$?
grep units: work/stage-il2cpp.log | cut -c1-120
if [ $r != 0 ]; then tail -6 work/il2cpp.status | cut -c1-400; echo "real exit $r"; exit $r; fi
mkdir -p work/play; rm -rf work/play/game-nuova
cp -r work/build/recovered-build/linux-x64-dn2cpp work/play/game-nuova
r=$?; echo "real exit $r"; exit $r
