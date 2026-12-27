# Building and releasing

## Building

The build also compiles the program ahead of time, so each command starts at full speed. The first build downloads
the compiler for that from NuGet (~190 MB unpacked, once per machine). To build without it, add
`-p:PublishReadyToRun=false`: same results, slower starts.

## Portable Windows app

Make the portable Windows version (needs the .NET SDK once; the result runs without it):

```
dotnet publish src/TrackManiaMaker.Gui -p:PublishProfile=portable
```

This fills `out/TrackManiaMaker/` (about 46 MB). Copy that folder anywhere and start `TrackManiaMaker.Gui.exe`; the `.dll` files must
stay beside it. There is no installer: settings and tracks stay in that same folder, so deleting it removes everything but the maps you sent
to the game.

## Releases

Each release has one archive for Windows (`win-x64.zip`) and one for Linux (`linux-x64.tar.gz`) with both the app and
the command line (`trackmaniamaker`), which need no .NET, plus checksums. `scripts/package.sh <version> <win-x64|linux-x64>` makes the
same archive in `out/release/` (the Windows one needs `7z`). The folder inside has the same name in every version, so unpacking a new one
over the old keeps the user's tracks and settings.

A new or removed library also belongs in [`THIRD-PARTY-NOTICES.txt`](../THIRD-PARTY-NOTICES.txt), which every archive contains.

To make a release: GitHub → Actions → **Release** → Run workflow, with a version such as `1.0.0`. It runs the tests, builds and tries
both archives and publishes them with the **Unreleased** items of [`CHANGELOG.md`](../CHANGELOG.md) as the text. Then merge the changelog
branch it links to in its summary. **Dry run** does everything but publish.
