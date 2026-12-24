#!/bin/sh
# Puts the saved pictures of the last try.sh side by side in work/play/cam.png.
cd "$(dirname "$0")/../work/play/shots" && magick montage $(ls -v ${1:-shot-*}) -tile 3x -geometry 480x270+4+4 -background gray30 ../cam.png
