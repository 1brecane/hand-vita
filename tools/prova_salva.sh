#!/bin/sh
# Plays the walk in work/prova-salva, away from the user's saves, and lists what the save holds. Run it again to load what
# the first run saved; "nuova" as the first argument starts from no save. Usage: [HAND_BUILD=game-nuova] tools/prova_salva.sh [nuova]
cd "$(dirname "$0")/.." || exit 1
P=$PWD/work/prova-salva; mkdir -p "$P/shots"
[ "$1" = nuova ] && rm -rf "$P/sandbox"
# hidden: the scripted buttons count whatever window is in front
export RADICAL_WINDOW=${RADICAL_WINDOW:-hidden} RADICAL_SCENE_PREWARM=0 RADICAL_FIXED_DISPLAY=960x544 RADICAL_TEXTURE_SUBST=${RADICAL_TEXTURE_SUBST:-$PWD/work/immagini/manifest.bin} RADICAL_FIXED_DT=0.0166667 \
  RADICAL_INPUT_SCRIPT=${SCRIPT:-$PWD/tools/cammina.txt} RADICAL_VSYNC=0 RADICAL_RENDER_PROBE_DIR=$P/shots RADICAL_RENDER_SHOT=${SHOTS:-700,1885}
timeout ${LIMITE:-110} tools/gioca.sh --work prova-salva --frames "${FRAMES:-1900}" | cut -c1-120; cp work/play/log.txt "$P/log.txt"
grep -aE '^E .*(Serializ|[Ss]ave|metadata)' "$P/log.txt" | cut -c1-260 | sort | uniq -c
python3 -I -c "
import json,glob,struct
def blocks(b):
    if b[:4]!=b'HDS1': return [(e.get('dataType'),len(e.get('data') or [])) for e in json.loads(b)['dataArray']]
    p=12; out=[]
    for _ in range(struct.unpack_from('<i',b,8)[0]):
        n=b[p]; t=b[p+1:p+1+n].decode(); p+=1+n; k=struct.unpack_from('<i',b,p)[0]; p+=4+k; out.append((t,k))
    assert b[p:]==b'HDS1'; return out
for f in glob.glob('$P/sandbox/*/*/*.gd'):
    print(f.split('/')[-1]); [print(' ',i,*e) for i,e in enumerate(blocks(open(f,'rb').read()))]"
