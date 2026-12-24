#!/bin/sh
# Builds the PS Vita package from work/vita/cpp
# (tools/container/run.sh nice python3 -I tools/prova_taglio.py --vita --trim-reflection): work/vita/build/radical_vita_game.vpk.
# Usage: tools/build_vita.sh [ninja target]   (JOBS=6)   Contains code made from the game: never publish it.
root=$(cd "$(dirname "$0")/.." && pwd); cd "$root" || exit 1
# MISURE=1: a build that measures (slow frames' stacks, times by scope, GPU times); slower, for a playtest whose log is read.
[ -n "$MISURE" ] && MISURA="env RADICAL_STALL_SECONDS=0.4
env RADICAL_PROFILE=1
env RADICAL_PROFILE_ICALLS=0
env RADICAL_PROFILE_WINDOW=1500-2100
env RADICAL_PROFILE_SLOW_MS=100000
env RADICAL_GPU_PROFILE=gpu
env RADICAL_GPU_PROFILE_WINDOW=1500-1800"
P=work/vita/pkg; mkdir -p $P work/vita/build
rsync -a --delete --checksum --include='*.cpp' --include='*.h' --include='*.inc' --include='*/' --exclude='*' \
  "${HAND_CPP:-work/vita/cpp}/" $P/cpp/
rsync -a --delete --checksum work/cg/ $P/cg/
cat > $P/radical-game.txt.new <<T
title_id HAND00001
title Have a Nice Death
data ux0:radical-data/hand/Data
platform WindowsPlayer
texture_subst ux0:radical-data/hand/immagini/manifest.bin
cg_programs app0:cg/cg-programs.txt
env RADICAL_SCENE_PREWARM=0
env RADICAL_VITA_PAD=xbox
env RADICAL_JSON_COMPACT=1
env RADICAL_GXM_CDRAM_FIRST_MIB=20
env GC_FREE_SPACE_DIVISOR=30
env RADICAL_SCENE_GC_MIB=4
env RADICAL_RENDER_SCALE=0.75
$MISURA
T
cmp -s $P/radical-game.txt.new $P/radical-game.txt && rm $P/radical-game.txt.new || mv $P/radical-game.txt.new $P/radical-game.txt
exec tools/container/run.sh sh -c "nice cmake -S work/radical -B work/vita/build -G Ninja -DCMAKE_TOOLCHAIN_FILE=\$VITASDK/share/vita.toolchain.cmake \
  -DCMAKE_BUILD_TYPE=Release -DRADICAL_VITA_GAME=$root/$P -DRADICAL_AOT_BACKEND=dn2cpp -DDN2CPP_ROOT=$root/work/radical/work/dn2cpp \
  -DRADICAL_VITA_HEAP_MB=192 -DRADICAL_VITA_USER_RESERVE_MB=8 -DRADICAL_DN2CPP_OPT=-Os -DRADICAL_VITA_LTO=ON -DRADICAL_VITA_TEST_CONTROLS=ON -DRADICAL_PHYSICS3D=OFF \
  -DRADICAL_NAVMESH=OFF -DRADICAL_GC_INCREMENTAL=ON -DRADICAL_GC_TIME_SLICE_MS=3 && nice ninja -C work/vita/build -k 0 -j${JOBS:-6} $*"
