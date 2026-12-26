#!/usr/bin/env bash
# Builds bin/BladeControl.exe, the file attached to a GitHub release, and prints its version and checksum. Close the tray program first.
# The name must stay the same: the Download button in README.md points at releases/latest/download/BladeControl.exe.
set -e
cd "$(dirname "$0")/.."; bash build.sh >/dev/null
echo "version $(./bin/blade-cli.exe version | tr -d '\r')"; ./bin/blade-cli.exe selftest | grep -c '^ok'; ! ./bin/blade-cli.exe selftest | grep '^FAIL'
sha256sum bin/BladeControl.exe
