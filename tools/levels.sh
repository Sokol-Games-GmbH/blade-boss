#!/usr/bin/env bash
# Real speed of the laptop's power levels, three interleaved rounds. Close the tray program first. About 6 minutes.
cd "$(dirname "$0")/.."; C=./bin/blade-cli.exe
trap '$C raw 0' EXIT
for r in 1 2 3; do for m in "0" "4 2 1" "4 3 0"; do
  $C raw $m >/dev/null; sleep 8; printf '%s [%-5s] ' $r "$m"; $C burn 30 hiqos | head -1
done; done
