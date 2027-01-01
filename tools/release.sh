#!/usr/bin/env bash
# Builds bin/BladeBoss.exe, the file attached to a GitHub release, and prints its version and checksum. Close the tray program first.
# The name must stay the same: the Download button in README.md points at releases/latest/download/BladeBoss.exe.
set -e
cd "$(dirname "$0")/.."; bash build.sh >/dev/null
# every text of the program has a row in src/Texts.cs, or it would stay English in seven languages
grep -oh 'L\.T("\([^"\\]\|\\.\)*"' src/BladeBoss.cs src/Window.cs | cut -c5- | LC_ALL=C sort -u | while IFS= read -r k; do
  grep -qF -- "new[] { $k," src/Texts.cs || { echo "no translation: $k"; exit 1; }
done
echo "version $(./bin/blade-cli.exe version | tr -d '\r')"; ./bin/blade-cli.exe selftest | grep -c '^ok'; ! ./bin/blade-cli.exe selftest | grep '^FAIL'
sha256sum bin/BladeBoss.exe
