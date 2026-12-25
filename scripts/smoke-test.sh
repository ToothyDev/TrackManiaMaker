#!/usr/bin/env bash
# Try a release archive as a user would: unpack it, make a track with the command line, open the app (decision 203).
#   scripts/smoke-test.sh <archive> <version>
# Runs on the archive's own platform; on Linux without a display, start it with xvfb-run.
set -euo pipefail
archive=${1:?archive missing}
version=${2:?version missing}

dir=$(mktemp -d)
trap 'rm -rf "$dir" || true' EXIT # Windows may still hold a file of the app just closed.
case $archive in
  *.zip) 7z x -bso0 -bsp0 -o"$dir" "$archive"; exe=.exe ;;
  *) tar -xzf "$archive" -C "$dir"; exe= ;;
esac
cd "$dir"/TrackManiaMaker-*

cli="./trackmaniamaker$exe"
shown=$("$cli" --version | tr -d '\r')
[ "${shown%%$'\n'*}" = "TrackManiaMaker $version" ] || { echo "trackmaniamaker --version says '$shown', not $version" >&2; exit 1; }
# Seeds of short tracks without a type nearly always find one; a few tries keep generator changes from failing this.
for seed in 1 2 3 4 5; do
  if "$cli" generate --environment Stadium --seed "$seed" --output track.spec.json; then break; fi
done
"$cli" validate track.spec.json
"$cli" build track.spec.json --output track.Challenge.Gbx
[ -s track.Challenge.Gbx ]

"./TrackManiaMaker.Gui$exe" &
app=$!
sleep 10
kill -0 "$app" 2>/dev/null || { echo "The app closed by itself:" >&2; wait "$app"; exit 1; }
kill "$app"
wait "$app" 2>/dev/null || true
echo "OK: $(basename "$archive")"
