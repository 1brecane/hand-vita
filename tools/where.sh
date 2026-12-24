#!/bin/sh
# Names the functions of the crash at the end of a log. Usage: tools/where.sh [log]
cd "$(dirname "$0")/../work/play" || exit 1
sed -n '/^E native   signal/,$p' "${1:-log.txt}" | sed -nE 's/^([^ ]*)\((.*)\+0x([0-9a-f]+)\).*/\1 \2 \3/p' | head -${N:-30} | while read -r m f o; do
  case "$m" in *GameAssembly.so|*radical) [ -n "$o" ] && addr2line -Cfpse "$m" "0x$o" | cut -c1-220;; *) echo "$m $f";; esac
done
