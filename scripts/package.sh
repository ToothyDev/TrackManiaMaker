#!/usr/bin/env bash
# Make the release archive of one platform: the app and the command line in one folder (decision 203).
#   scripts/package.sh <version> <win-x64|linux-x64>
# Writes out/release/TrackManiaMaker-<version>-<platform>.zip (Windows, needs 7z) or .tar.gz (Linux: keeps the files executable).
set -euo pipefail
cd "$(dirname "$0")/.."

version=${1:?version missing}
rid=${2:?platform missing}
name="TrackManiaMaker-$version-$rid"
stage="out/package-$rid"

rm -rf "$stage" "out/release/$name".*
mkdir -p "$stage/$name" out/release
for project in Gui Cli; do
  # A full path: a relative one would start at the project's folder. pwd -W: the Windows spelling in Git Bash.
  dotnet publish "src/TrackManiaMaker.$project" -v q -p:PublishProfile=portable -p:RuntimeIdentifier="$rid" \
    -p:Version="$version" -p:PublishDir="$(pwd -W 2>/dev/null || pwd)/$stage/$name/"
done

cp CHANGELOG.md "$stage/$name/CHANGELOG.md"
cp LICENSE "$stage/$name/LICENSE.txt"
cp src/TrackManiaMaker.Gui/Assets/Fonts/Gillius-COPYING.txt "$stage/$name/"

cd "$stage"
case $rid in
  win-*) 7z a -bso0 -bsp0 "../release/$name.zip" "$name" ;;
  *) tar -czf "../release/$name.tar.gz" "$name" ;;
esac
echo "out/release/$name"
