#!/bin/sh
# Translates the effects in work/dxbc for the Vita (work/cg) and compiles the same bodies back for the PC
# (work/dxbc-tradotti). Then RADICAL_DXBC_REPLACE=$PWD/work/dxbc-tradotti tools/try.sh ... draws with the translations.
cd "$(dirname "$0")/.." || exit 1
rm -rf work/cg work/hlsl work/dxbc-tradotti; mkdir -p work/dxbc-tradotti
python3 tools/traduci_effetti.py work/dxbc work/cg --hlsl work/hlsl
podman run --rm --security-opt label=disable --userns=keep-id -v "$PWD/work:/w" -w /w/hlsl hand-vita-effetti sh -c '
one() { b=${1%%.*}; p=${1#*.}; p=${p%.hlsl}; vkd3d-compiler -x hlsl -b dxbc-tpf -p ${p}_5_0 -o ../dxbc-tradotti/$b.dxbc "$1" 2>&1 | grep -E "error|E[0-9]{4}" | head -2; [ -s ../dxbc-tradotti/$b.dxbc ] || rm -f ../dxbc-tradotti/$b.dxbc; }
for f in *.hlsl; do one $f; done'
echo "$(ls work/hlsl | wc -l) programs, $(ls work/dxbc-tradotti | wc -l) compiled"
