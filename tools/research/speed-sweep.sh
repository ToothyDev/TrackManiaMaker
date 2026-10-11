#!/bin/bash
# Generation speed sweep (decisions 185–188): times `generate` per seed, 4 at once, and prints totals and track statistics.
# usage: speed-sweep.sh BINDIR OUTDIR [seeds...]   (BINDIR: a Release CLI bin folder; copy the base build's first to compare)
# Default: fullspeed 30 s, seeds 0–47 (24 seeds were too noisy, decision 187). TYPE and TIME override.
B=$1; O=$2; shift 2; mkdir -p "$O"; rm -f "$O"/*
TYPE=${TYPE:-fullspeed}; TIME=${TIME:-30}
one() { s=$1; t0=$(date +%s.%N); "$B"/trackmaniamaker generate --environment Stadium --type "$TYPE" --time "$TIME" --seed "$s" -o "$O/t$s.json" >"$O/log$s" 2>&1
  echo "$s $(echo "$(date +%s.%N)-$t0" | bc)" >> "$O/times"; }
export -f one; export B O TYPE TIME
SEEDS=${@:-$(seq 0 47)}
printf "%s\n" $SEEDS | xargs -P4 -I{} bash -c 'one {}'
found=$(ls "$O"/t*.json 2>/dev/null | wc -l); tot=$(awk '{s+=$2} END {printf "%.0f", s}' "$O/times")
echo "sum $tot s, found $found, s/found $(echo "scale=1; $tot/$found" | bc)"
# Means over found tracks: pieces, area pieces, distinct parts (block, prefab or area id), turns in areas.
for f in "$O"/t*.json; do jq -c '[(.pieces|length), ([.pieces[]|select(.path)]|length), ([.pieces[]|(.prefab // .block // .area)]|unique|length),
  ([.pieces[]|.path//[]|.[]|select(has("left") or has("right"))]|length)]' "$f"; done \
  | awk -F'[][,]' '{p+=$2;a+=$3;d+=$4;t+=$5;n++} END {printf "pieces %.1f areas %.1f distinct %.1f turns %.1f\n",p/n,a/n,d/n,t/n}'
