#!/bin/sh
# Compiles Radical (the engine) for this PC. Usage: tools/build_radical.sh
cd "$(dirname "$0")/.." || exit 1
HAND_IMAGE=hand-vita-gpu tools/container/run.sh sh -c 'cd work/radical && nice cmake --build build-gpu --target radical -j4 > ../gpu-build.log 2>&1; r=$?; grep -E "error|undefined" ../gpu-build.log | head -20; tail -1 ../gpu-build.log; exit $r'
r=$?; echo "real exit $r"; exit $r
