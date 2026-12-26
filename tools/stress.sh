#!/usr/bin/env bash
# Sets 60 mode combinations and checks each one with a separate process. Prints only mismatches.
cd "$(dirname "$0")/.."; C=./bin/blade-cli.exe; bad=0
modes=("0" "4 2 1" "5" "4 1 0" "4 3 2" "0" "4 0 0" "4 2 2")
for i in $(seq 0 59); do
  m="${modes[$((i % 8))]}"; set -- $m; $C raw $m >/dev/null; r=$($C status | tr -d '\r')
  want="perf=$1/$1 "; [ -n "$2" ] && want2="cpuBoost=$2 gpuBoost=$3 " || want2=""
  case "$r" in *"$want"*"$want2"*) ;; *) bad=$((bad+1)); echo "step $i wanted [$m] got: $r";; esac
done
echo "mismatches: $bad of 60"; $C raw 0
