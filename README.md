# TrackManiaMaker

A command-line tool that generates tracks for **TrackMania Nations Forever (TMNF)** and
writes them as real map files (`.Challenge.Gbx`) you can open, drive and validate in
the game.

The goal: stitch preset track pieces into random tracks that are always drivable,
checked by fixed geometry and physics rules before a map is built. See
[`docs/brief.md`](docs/brief.md) for the full idea and [`docs/plan.md`](docs/plan.md)
for the roadmap.

## What it can do today

- ✅ **Build a demo map**: a straight Stadium road on the ground (start, 3 straight
  road blocks, finish). It shows up in the game with its own name, has no editor
  password, drives and can be validated (tested in TMNF 2.11.25).
- ✅ **Read map files** (internally): list every block of a TMNF map. This is how we
  learn the game's real block names and shapes.
- ✅ **Track spec format** (internally): a track is described as a JSON file listing
  every piece with its position ([docs/spec-format.md](docs/spec-format.md)). The tool
  can read and write these files; the commands don't use them yet.

**Not yet** (planned, see the roadmap):

- ❌ Random track generation (`generate`)
- ❌ Checking tracks against the rules (`validate`)
- ❌ Building a map from a track description (`build <spec>`)
- ❌ Curves, slopes, jumps, loops, track types (tech, fullspeed, dirt)

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- TrackMania Nations Forever to play the generated maps

## Build and test

```
dotnet build
dotnet test
```

## Usage

Run commands with:

```
dotnet run --project src/TrackManiaMaker.Cli -- <command> [options]
```

`--help` works on its own and after any command, e.g. `build --help`.

### `build` – write a map file

Build the demo map:

```
dotnet run --project src/TrackManiaMaker.Cli -- build --demo --output demo.Challenge.Gbx
```

| Option | Meaning |
|---|---|
| `--output`, `-o` | Where to write the map (required). Use the `.Challenge.Gbx` ending. |
| `--demo` | Build the fixed demo track (start, 3 straights, finish). |
| `<spec>` | A track description file to build. *Not implemented yet.* |

Running the same command twice gives byte-identical files.

### `generate` and `validate`

Their options are already in place (see `--help`), but they only print
"not implemented yet".

### Playing a generated map

Copy the `.Challenge.Gbx` file into your TMNF tracks folder, usually
`Documents\TrackMania\Tracks\Challenges\`. It then appears in the game's track list
and in the editor. Generated maps are not validated yet: drive them once in the editor
to set medal times.

**Known quirk:** the copper price shown in the game (e.g. "329 C") is copied from the
template map, not calculated from the blocks you get. The map works fine regardless.
It will be calculated once we have each block's price from the game data.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Success |
| 1 | Command not implemented yet |
| 2 | Wrong usage (e.g. `build` without a spec and without `--demo`) |

## How it works (short)

Generated maps are written into a real map that serves as a *template*
(`data/templates/`): its blocks are replaced by ours, and its name, author, medal times,
password and ID are reset. Map files are read and written with
[GBX.NET](https://github.com/BigBang1112/gbx-net).

```
src/TrackManiaMaker.Core   map reading/writing, track spec (later: catalog, validator, generator)
src/TrackManiaMaker.Cli    the command-line tool
tests/                     automated tests
data/                      game data (map templates; later: block catalog, physics)
testdata/                  reference maps made in the TMNF editor
docs/                      brief, plan, design decisions
```

## License

GPL-3.0 (see [`LICENSE`](LICENSE)). Reading and writing TMNF maps needs the LZO
compression library, which is GPL-licensed (via GBX.NET.LZO); GBX.NET itself is MIT.
