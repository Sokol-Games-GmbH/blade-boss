#!/usr/bin/env bash
# Runs the tray program in Auto, Quiet and Game under load and prints temperature / fan rpm every 3 s. About 7 minutes, ends in Auto.
cd "$(dirname "$0")/.."; C=./bin/blade-cli.exe
start() { taskkill /F /IM BladeControl.exe >/dev/null 2>&1; sleep 1; echo "$1" > bin/mode.txt; powershell.exe -NoProfile -Command "Start-Process ./bin/BladeControl.exe -ArgumentList '--tray'"; sleep 7; }
trace() { for _ in $(seq "$1"); do t=$($C get 0D85 00 00 00 | cut -c10-11); f=$($C get 0D88 00 01 00 00 | cut -c13-14); printf '%s/%s ' $((16#$t)) $((16#$f))00; sleep 3; done; echo; }
load() { # name mode threads seconds
  start "$2"; echo "## $1: $($C status | tr -d '\r')"
  $C limits "$4" "$3" > "$TMPDIR/load.txt" & trace $(($4 / 4)); wait; tr -d '\r' < "$TMPDIR/load.txt"
  echo "after: $(trace 14)"
}
echo "temperature/rpm"
load "one busy core, Auto" Auto 1 40
load "one busy core, Quiet" Quiet 1 30
load "all cores, Auto" Auto 32 60
load "all cores, Game" Game 32 60
start Auto; sleep 20; $C status; grep -a "$(date +%Y-%m-%d)" bin/blade-control.log | tail -40 | cut -c12-120
rm -f "$TMPDIR/load.txt"
