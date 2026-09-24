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
- ✅ **Read block data from the game files** (`extract-blocks`): each block's name, the
  grid cells it covers, its connectors ("clips") and its copper price, straight from
  TMNF's own `.pak` files. This feeds the block catalog. Tested on TMNF's
  `Stadium.pak`: 308 blocks.
- ✅ **Block catalog** (internally): the game blocks the tool may use, with their
  size and connectors, taken from the game data
  ([docs/catalog-format.md](docs/catalog-format.md), `data/catalog/Stadium.json`). So far:
  start, finish, checkpoint, straight road, GT curves 2 to 5, the 7 road slope blocks
  the two loop halves, and the platform pieces for wallrides (road-to-platform, quarter
  pipe, curved and straight walls).
- ✅ **Build a map from a track description** (`build <spec>`): a JSON file listing
  every piece with its position ([docs/spec-format.md](docs/spec-format.md)), using
  the blocks in the catalog. The track is checked first (`validate`) and not built
  if it has errors.
- ✅ **Check a track against the rules** (`validate`): prints the result as JSON.
  Checks: known blocks only; start first and finish last; every piece joins the
  previous one (position, height, direction, road type; a slope change at a joint is
  a warning); everything inside the map and not below ground; ground-only/air-only
  blocks in the right place; no two pieces in the same spot; every checkpoint on the
  driven line; a checkpoint driven through backwards is a warning. Physics (speed,
  jumps) comes later.
- ✅ **Prefabs** (internally): elements made of several blocks that must sit exactly
  right, like a loop's two halves ([docs/prefab-format.md](docs/prefab-format.md),
  `data/prefabs/Stadium.json`). A track description can use them as pieces; they are
  checked, built and picked by `generate` like blocks. Each one is copied from a map
  built in the game. So far: the road loop (left or right) and the platform wallride
  (90° or 180°, left or right). **Very early stage:** a foundation only, far from the
  intended variety.

**Not yet** (planned, see the roadmap):

- ✅ **Random tracks** (`generate`): a random track description from a seed and a
  length, always passing the checks. Same seed = same track. Tracks use every catalog
  block about equally often, so for now they are very hilly. Tested in-game: they
  drive.

- ❌ Physics checks (speed, jumps), track types (tech, fullspeed, dirt)
- ❌ Stunt-block wallrides, jumps, dirt and other surfaces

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

Build a map from a track description:

```
dotnet run --project src/TrackManiaMaker.Cli -- build testdata/specs/curves-test.spec.json --output curves.Challenge.Gbx
```

The map name is the spec's `name`, or the file name without `.spec.json`.

Build the demo map:

```
dotnet run --project src/TrackManiaMaker.Cli -- build --demo --output demo.Challenge.Gbx
```

| Option | Meaning |
|---|---|
| `--output`, `-o` | Where to write the map (required). Use the `.Challenge.Gbx` ending. |
| `--demo` | Build the fixed demo track (start, 3 straights, finish). |
| `<spec>` | A track description file (JSON) to build, e.g. `testdata/specs/curves-test.spec.json`. |

Running the same command twice gives byte-identical files.

### `validate` – check a track description

```
dotnet run --project src/TrackManiaMaker.Cli -- validate testdata/specs/curves-test.spec.json
```

Prints the result as JSON: `valid`, then a list of `errors` (the track won't be built)
and `warnings` (it will, but drives worse, e.g. a sloped road end joined to a flat
one). Each entry says which piece (`pieceIndex`, 0 = the start), which field (`path`),
which rule (`checkId`), what's wrong (`message`) and where useful what was expected,
what was found and the difference (`expected`, `actual`, `delta`). A spec file that
can't even be read gives the same kind of JSON.

### `generate` – make a random track

```
dotnet run --project src/TrackManiaMaker.Cli -- generate --environment Stadium --seed 42 --length 30 --output random.spec.json
dotnet run --project src/TrackManiaMaker.Cli -- build random.spec.json --output random.Challenge.Gbx
```

| Option | Meaning |
|---|---|
| `--environment` | Which catalog to use, e.g. `Stadium` (required). |
| `--seed` | Any number from 0 up (required). Same seed + length = same track, byte for byte. |
| `--length` | Number of pieces including start and finish (default 20). |
| `--output`, `-o` | Where to write the track description (required). |

The track description records the seed and length, so it can be made again.

### `extract-blocks` – read block data from the game

Reads every block definition from TMNF's `.pak` files and writes it to a JSON file.
You need TMNF installed; point `--packs` at its `Packs` folder (the one containing
`packlist.dat` and `Stadium.pak`):

```
dotnet run --project src/TrackManiaMaker.Cli -- extract-blocks --packs "C:\Program Files (x86)\TmNationsForever\Packs" --output data/raw/tmnf-blocks.json
```

| Option | Meaning |
|---|---|
| `--packs` | The game's `Packs` folder (required). |
| `--output`, `-o` | Where to write the JSON (required). |

Only facts about the blocks (names, sizes, connectors, prices) are written, no game
content. The result for Stadium is already in `data/raw/tmnf-blocks.json`. Blocks or paks that can't be read are listed with an `error` field instead of
stopping the run.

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
| 2 | Wrong usage (e.g. `build` without a spec and without `--demo`, or no `packlist.dat` in `--packs`) |
| 3 | Input could not be used: a broken catalog, a file that can't be read, or game files that can't be read |
| 4 | The track is invalid (`validate`, or `build` refusing an invalid track) |

## How it works (short)

Generated maps are written into a real map that serves as a *template*
(`data/templates/`): its blocks are replaced by ours, and its name, author, medal times,
password and ID are reset. Map files are read and written with
[GBX.NET](https://github.com/BigBang1112/gbx-net).

```
src/TrackManiaMaker.Core   map reading/writing, track spec, block data extraction (later: catalog, validator, generator)
src/TrackManiaMaker.Cli    the command-line tool
tests/                     automated tests
data/                      game data (map templates; later: block catalog, physics)
testdata/                  reference maps made in the TMNF editor
docs/                      brief, plan, design decisions
```

## License

GPL-3.0 (see [`LICENSE`](LICENSE)). Reading and writing TMNF maps needs the LZO
compression library, which is GPL-licensed (via GBX.NET.LZO); GBX.NET and GBX.NET.PAK
are MIT.
