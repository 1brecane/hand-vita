#!/bin/sh
# Builds the PS Vita package from work/vita/cpp
# (tools/container/run.sh nice python3 -I tools/prova_taglio.py --vita --trim-reflection): work/vita/build/radical_vita_game.vpk.
# Usage: tools/build_vita.sh [ninja target]   (JOBS=5)   Contains code made from the game: never publish it.
root=$(cd "$(dirname "$0")/.." && pwd); cd "$root" || exit 1
# VSYNC=2: a picture every 2 of the screen's 60 refreshes, 30 fps; heavy scenes miss that and get slower, so 0: as fast as it goes.
# MISURE=1: a build that measures (slow frames' stacks, times by scope, GPU times); slower, for a playtest whose log is read.
[ -n "$MISURE" ] && MISURA="env RADICAL_STALL_SECONDS=0.4
env RADICAL_PROFILE=1
env RADICAL_PROFILE_ICALLS=0
env RADICAL_PROFILE_WINDOW=1500-2100
env RADICAL_PROFILE_SLOW_MS=100000
env RADICAL_GPU_PROFILE=gpu
env RADICAL_GPU_PROFILE_WINDOW=1500-1800"
# LENTI=1: the log says what the slow frames of play (30 to 100 ms) spend, by scope.
[ -n "$LENTI" ] && MISURA="env RADICAL_PROFILE=1
env RADICAL_PROFILE_ICALLS=0
env RADICAL_PROFILE_WINDOW=1000-1000000
env RADICAL_PROFILE_WINDOW_MIN_MS=30
env RADICAL_PROFILE_HITCH_MS=70
env RADICAL_PROFILE_EVENT_MS=40
env RADICAL_PROFILE_SLOW_MS=100000"
P=work/vita/pkg; mkdir -p $P work/vita/build
# --no-times: a file made again with the same content keeps its date here, or ninja compiles them all again.
rsync -a --delete --checksum --no-times --include='*.cpp' --include='*.h' --include='*.inc' --include='*/' --exclude='*' \
  "${HAND_CPP:-work/vita/cpp}/" $P/cpp/
# The Cg programs in one file each set (tools/impacchetta_cg.py); cg/semplici is the set before tools/alleggerisci.py.
rm -rf $P/cg.new; python3 -I tools/impacchetta_cg.py work/cg $P/cg.new && { [ ! -d work/cg/semplici ] || python3 -I tools/impacchetta_cg.py work/cg/semplici $P/cg.new/semplici; } || exit 1
rsync -a --delete --checksum --no-times $P/cg.new/ $P/cg/ && rm -rf $P/cg.new
# The game's loading animation for the host's own thread; made from the game's files, so it stays in work/.
[ -f work/vita/animazione.bin ] || work/venv/bin/python -I tools/animazione_caricamento.py \
  "${HAND_GAME:-/mnt/dati/SteamLibrary/steamapps/common/Have A Nice Death}/HaveaNiceDeath_Data" work/vita/animazione.bin || exit 1
cmp -s work/vita/animazione.bin $P/loading.bin || cp work/vita/animazione.bin $P/loading.bin
cat > $P/radical-game.txt.new <<T
title_id HAND00001
title Have a Nice Death
data ux0:radical-data/hand/Data
platform WindowsPlayer
texture_subst ux0:radical-data/hand/${IMMAGINI:-immagini-ordinate}/manifest.bin
cg_programs app0:cg/cg-programs.txt
env RADICAL_SCENE_PREWARM=0
env RADICAL_TEXTURE_SUBST_REUSE_HEADER=1
env RADICAL_VITA_PAD=xbox
env RADICAL_JSON_COMPACT=1
env RADICAL_GXM_CDRAM_FIRST_MIB=20
env GC_FREE_SPACE_DIVISOR=30
env RADICAL_SCENE_GC_MIB=16
env RADICAL_BURST_GC_MIB=6
env RADICAL_RENDER_SCALE=0.75
env RADICAL_RENDER_SCALE_MIN=0.5625
env RADICAL_RENDER_TEXTURE_ASSET_HEIGHT=544
env RADICAL_VSYNC=${VSYNC:-0}
env RADICAL_MAX_DELTA=0.04
env RADICAL_ANIM_READ_AHEAD_KB=768
env RADICAL_LOADING_ICON=LD_Loading
env RADICAL_SCENE_SKIP=Shop_01:5557:InGameShop
env RADICAL_TOP_FIRST_CAMERA=LightCamera
env RADICAL_KEEP_RUNS=3
env RADICAL_NEAR_TEXTURES=4
env RADICAL_NEAR_TEXTURES_RESERVE_MIB=12
env RADICAL_TEXTURE_STAGE_MIB=6
env RADICAL_TEXTURE_STAGE_RESERVE_MIB=12
env RADICAL_SCENE_RECLAIM_WAIT=4
env RADICAL_UI_OPAQUE=sactx-1-2048x2048-Crunch-FxTransitionScreen:0,0.265625,0.46875,0.529297
$MISURA
T
cmp -s $P/radical-game.txt.new $P/radical-game.txt && rm $P/radical-game.txt.new || mv $P/radical-game.txt.new $P/radical-game.txt
exec tools/container/run.sh sh -c "nice cmake -S work/radical -B work/vita/build -G Ninja -DCMAKE_TOOLCHAIN_FILE=\$VITASDK/share/vita.toolchain.cmake \
  -DCMAKE_BUILD_TYPE=Release -DRADICAL_VITA_GAME=$root/$P -DRADICAL_AOT_BACKEND=dn2cpp -DDN2CPP_ROOT=$root/work/radical/work/dn2cpp \
  -DRADICAL_VITA_HEAP_MB=192 -DRADICAL_VITA_USER_RESERVE_MB=8 -DRADICAL_DN2CPP_OPT=-Os -DRADICAL_VITA_LTO=ON -DRADICAL_VITA_TEST_CONTROLS=ON -DRADICAL_PHYSICS3D=OFF \
  -DRADICAL_NAVMESH=OFF -DRADICAL_GC_INCREMENTAL=ON -DRADICAL_GC_TIME_SLICE_MS=3 && nice ninja -C work/vita/build -k 0 -j${JOBS:-5} $*"
