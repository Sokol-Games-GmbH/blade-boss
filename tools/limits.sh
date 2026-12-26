#!/usr/bin/env bash
# What each mode really allows: fastest core with 1 thread, all cores under full load, GPU power limit. About 4 minutes.
cd "$(dirname "$0")/.."; C=./bin/blade-cli.exe
trap '$C set auto >/dev/null' EXIT
for m in "quiet" "auto" "auto boost" "build" "max"; do
  echo "##### $m"; $C set $m >/dev/null; sleep 5
  $C limits 10 1; $C limits 24 32
  echo "gpu: $(nvidia-smi --query-gpu=enforced.power.limit,power.draw,temperature.gpu --format=csv,noheader)"; sleep 6
done
