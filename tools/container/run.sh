#!/bin/sh
# Runs a command in the build container, in the current folder. The game library is mounted read only.
# HAND_IMAGE=hand-vita-gpu selects the image that can draw (DXVK-native and a software Vulkan driver).
set -e
root=$(cd "$(dirname "$0")/../.." && pwd)
exec podman run --rm --security-opt label=disable --userns=keep-id \
  -v "$root:$root" -v "$HOME/.dotnet:$HOME/.dotnet:ro" -v "${VITASDK:-$HOME/vitasdk}:/vitasdk:ro" \
  -v "${HAND_GAME:-/mnt/dati/SteamLibrary/steamapps/common/Have A Nice Death}:/game:ro" \
  -e VITASDK=/vitasdk -e DOTNET_ROOT="$HOME/.dotnet" -e DOTNET_CLI_HOME="$root/work/dotnet-home" \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 -e RADICAL_CSC=/usr/bin/mcs -e RADICAL_BUILD_JOBS="${JOBS:-6}" -e RADICAL_DN2CPP_UNPINNED=1 -e RADICAL_DN2CPP_SHAKE="${HAND_SHAKE:-}" \
  -e VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.x86_64.json \
  -w "$PWD" "${HAND_IMAGE:-hand-vita-build}" "$@"
