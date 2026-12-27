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
# The same folder in every version: a new one unpacked over the old keeps the user's settings and tracks (decision 241).
folder="TrackManiaMaker"

rm -rf "$stage" "out/release/$name".*
mkdir -p "$stage/$folder/licenses" out/release
for project in Gui Cli; do
  # A full path: a relative one would start at the project's folder. pwd -W: the Windows spelling in Git Bash.
  dotnet publish "src/TrackManiaMaker.$project" -v q -p:PublishProfile=portable -p:RuntimeIdentifier="$rid" \
    -p:Version="$version" -p:PublishDir="$(pwd -W 2>/dev/null || pwd)/$stage/$folder/"
done

cp CHANGELOG.md THIRD-PARTY-NOTICES.txt src/TrackManiaMaker.Gui/Assets/Fonts/Gillius-COPYING.txt "$stage/$folder/"
cp LICENSE "$stage/$folder/LICENSE.txt"

# The long notices of .NET and Skia come from the packages just built in, so they always fit the version.
packages=$(dotnet nuget locals global-packages -l | sed 's/^global-packages: *//' | tr -d '\r' | tr '\\' '/')
newest() { ls -d "${packages%/}/$1"/*/ | sort -V | tail -n 1; }
case $rid in win-*) skia=win32 ;; *) skia=linux ;; esac
dotnet=$(newest "microsoft.netcore.app.runtime.$rid")
cp "${dotnet}LICENSE.TXT" "$stage/$folder/licenses/dotnet-LICENSE.txt"
cp "${dotnet}THIRD-PARTY-NOTICES.TXT" "$stage/$folder/licenses/dotnet-THIRD-PARTY-NOTICES.txt"
cp "$(newest "skiasharp.nativeassets.$skia")THIRD-PARTY-NOTICES.txt" "$stage/$folder/licenses/SkiaSharp-THIRD-PARTY-NOTICES.txt"

cd "$stage"
case $rid in
  win-*) 7z a -bso0 -bsp0 "../release/$name.zip" "$folder" ;;
  *) tar -czf "../release/$name.tar.gz" "$folder" ;;
esac
echo "out/release/$name"
