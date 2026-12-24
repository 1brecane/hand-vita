#!/bin/sh
# Runs the given Radical build stages for the PC (Linux x64) and keeps the real exit code.
root=$(cd "$(dirname "$0")/.." && pwd); cd "$root" || exit 1
# What the converter leaves out: reflection tables nobody asks for, and the code of these libraries that nothing reaches.
# HAND_CONVERT="" HAND_SHAKE="" keeps all.
HAND_CONVERT=${HAND_CONVERT---dn2cpp-trim-reflection}
export HAND_SHAKE="${HAND_SHAKE-$(grep -v '^#' pack/shake.txt | paste -sd,)}"
for s in "$@"; do
  tools/container/run.sh nice python3 -I work/radical/tools/recovered/build.py --pack pack --work work/build --arch linux-x64 \
    --game /game --dotnet "$HOME/.dotnet/dotnet" --dn2cpp work/radical/work/dn2cpp $HAND_CONVERT "$s" > "work/stage-$s.log" 2>&1
  r=$?; echo "== $s: exit $r"; [ $r = 0 ] || { tail -12 "work/stage-$s.log" | cut -c1-600; exit $r; }
done
