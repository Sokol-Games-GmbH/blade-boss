#!/usr/bin/env bash
# Speed, watts and temperature of a full load with frequency caps "P-cores:E-cores" in MHz (0 = no cap).
# Close the tray program first. About 40 s per pair. Usage: caps.sh "0:0" "4000:3600" ...
cd "$(dirname "$0")/.."; C=./bin/blade-cli.exe
cap() { powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCFREQMAX1 "$1"; powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCFREQMAX "$2"; powercfg /setactive SCHEME_CURRENT; }
trap 'cap 0 0; $C fan auto >/dev/null; $C raw 0' EXIT
$C raw 4 3 0 >/dev/null; $C fan max >/dev/null; sleep 12
for x in "$@"; do
  cap "${x%:*}" "${x#*:}"; sleep 12
  r=$($C burn 24 hiqos | tr -d '\r' | sed 's/.*work/work/' | tr '\n' ' ')
  t=$($C get 0D85 00 00 00 | cut -c10-11)
  echo "$x $r cpu $((16#$t))C right after"
done
