#!/bin/bash
# usage: regress.sh <bindir> <outfile>
BIN=$1
OUT=$2
S=/tmp/claude-0/-home-user-TrackManiaMaker/8b53fcef-809c-5463-b2ab-611390321d5b/scratchpad/gen-cleanup-agent
W=$(mktemp -d -p $S/work)
add() { # type seeds-from seeds-to time
  for s in $(seq $2 $3); do echo "$1 $s $4"; done
}
{
  add none 0 15 30; add none 0 5 60
  add tech 0 15 30; add tech 0 3 90
  add dirt 0 15 30
  add fullspeed 0 11 30; add fullspeed 0 3 60
} > $W/jobs.txt
run() {
  BIN=$1; W=$2; t=$3; s=$4; sec=$5
  args=(generate --environment Stadium --seed $s --time $sec -o $W/$t-$s-$sec.json)
  [ "$t" != none ] && args+=(--type $t)
  "$BIN/trackmaniamaker" "${args[@]}" >/dev/null 2>$W/$t-$s-$sec.err
  echo "$t $s $sec rc=$? $(md5sum < $W/$t-$s-$sec.json 2>/dev/null | cut -c1-12) $(head -c 60 $W/$t-$s-$sec.err | tr '\n' ' ')" > $W/$t-$s-$sec.res
}
export -f run
export BIN W
xargs -P ${PAR:-3} -L1 bash -c 'run $BIN $W $0 $1 $2' < $W/jobs.txt
cat $W/*.res | sort > $OUT
rm -rf $W
