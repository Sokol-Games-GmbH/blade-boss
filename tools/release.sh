#!/usr/bin/env bash
# Builds and packs bin/BladeControl-<version>.zip, the file attached to a GitHub release. Close the tray program first.
set -e
cd "$(dirname "$0")/.."; bash build.sh
V=$(./bin/blade-cli.exe version | tr -d '\r'); Z="bin/BladeControl-$V.zip"; rm -f "$Z"
powershell.exe -NoProfile -Command "Compress-Archive -Path bin/BladeControl.exe, LICENSE -DestinationPath $Z"
echo "$Z"; sha256sum "$Z"
