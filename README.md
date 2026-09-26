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
  start, finish, checkpoint, straight road, tight 1 × 1 corner, GT curves 2 to 5, the 7
  road slope blocks, the two loop halves, and the platform pieces for wallrides
  (road-to-platform, quarter pipe, curved and straight walls).
- ✅ **Build a map from a track description** (`build <spec>`): a JSON file listing
  every piece with its position ([docs/spec-format.md](docs/spec-format.md)), using
  the blocks in the catalog. The track is checked first (`validate`) and not built
  if it has errors.
- ✅ **Check a track against the rules** (`validate`): prints the result as JSON.
  Checks: known blocks only; start first and finish last; every piece joins the
  previous one (position, height, direction, road type; a slope change at a joint is
  a warning); everything inside the map and not below ground; ground-only/air-only
  blocks in the right place; no two pieces in the same spot; every checkpoint on the
  driven line; a checkpoint driven through backwards is a warning; a wallride needs 2
  cells of straight road (or a curve turning its way) before it and after it. **Physics:** a
  simulated run (full throttle, braking for curves) must not fly off a crest into a curve
  or over a checkpoint, arrive at a curve too fast after a flight, or fail to climb.
- ✅ **Estimate driving time and speeds** (`simulate`): speed on every piece, where the
  car flies and how far, and the estimated time. Numbers come from a physics table
  ([docs/physics-format.md](docs/physics-format.md), `data/physics/Stadium.json`),
  measured from the user's replays (acceleration, braking, grip, gravity). On
  "TrackMaster's 014" the estimate is 23.7 s; the user drove it in 23.64 s, the author
  in 22.92 s.
- ✅ **Measure physics from replays** (`analyze-replay`): gravity, acceleration and
  braking, measured from the car's recorded movement.
- ✅ **Turn a real map into a track description** (`import`): follows the road of a
  map from the start to the finish. Works when every road block on the way is in the
  catalog; scenery is left out. Used to test the rules on maps known to be drivable,
  e.g. "TrackMaster's 014" from the user's collection
  (`testdata/specs/real/trackmaster-014.spec.json`).
- ✅ **Prefabs** (internally): elements made of several blocks that must sit exactly
  right, like a loop's two halves ([docs/prefab-format.md](docs/prefab-format.md),
  `data/prefabs/Stadium.json`). A track description can use them as pieces; they are
  checked, built and picked by `generate` like blocks. Each one is copied from a map
  built in the game. So far: the road loop (left or right) and the platform wallride
  (90° or 180°, left or right). **Very early stage:** a foundation only, far from the
  intended variety.
- ✅ **Random tracks** (`generate`): a random track description from a seed and a
  driving time, always passing the checks, physics included (no crest throws the car
  into a curve). Same seed = same track. Tested in-game (before physics): they drive.
- ✅ **Track types** (`generate --type`): **tech** (mostly tight corners and small
  curves, never faster than 250 km/h) and **fullspeed** (big curves, straights, loops
  and wallrides, no tight corners, never below 180 km/h once up to speed). A type is
  data ([docs/track-types.md](docs/track-types.md), `data/track-types/Stadium.json`):
  how often each block or prefab is picked, plus a speed range. Without `--type`,
  every block is picked about equally often, so tracks are very hilly.

**Not yet** (planned, see the roadmap):

- ❌ The dirt track type (needs dirt blocks in the catalog)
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

Prints the result as JSON: `valid`, the `estimatedSeconds` of a careful run (when the
track's geometry is fine), then a list of `errors` (the track won't be built)
and `warnings` (it will, but drives worse, e.g. a sloped road end joined to a flat
one). Each entry says which piece (`pieceIndex`, 0 = the start), which field (`path`),
which rule (`checkId`), what's wrong (`message`) and where useful what was expected,
what was found and the difference (`expected`, `actual`, `delta`). A spec file that
can't even be read gives the same kind of JSON.

### `simulate` – speeds and driving time

```
dotnet run --project src/TrackManiaMaker.Cli -- simulate testdata/specs/slopes-test.spec.json
```

Prints a simulated run as JSON: the estimated time and length, then for every piece the
speed going in and out, the lowest and highest speed, the curve's speed limit, the time
spent and how far the car flew there, and a list of `flights` (where the car takes off,
how fast, how far and high it flies, where it lands). The simulated driver keeps full
throttle and brakes only for curves, as late as possible, taking them at 90 % of the
grip limit.

### `generate` – make a random track

```
dotnet run --project src/TrackManiaMaker.Cli -- generate --environment Stadium --seed 42 --time 45 --output random.spec.json
dotnet run --project src/TrackManiaMaker.Cli -- build random.spec.json --output random.Challenge.Gbx
```

| Option | Meaning |
|---|---|
| `--environment` | Which catalog to use, e.g. `Stadium` (required). |
| `--seed` | Any number from 0 up (required). Same seed + time = same track, byte for byte. |
| `--type` | Track type: `tech` or `fullspeed` (optional; see [docs/track-types.md](docs/track-types.md)). |
| `--time` | Wanted driving time in seconds (default 30). Blocks are added until a careful simulated run takes at least this long (see `simulate`), so the real time is roughly this, a bit less for a fast driver. |
| `--output`, `-o` | Where to write the track description (required). |

The track description records the seed, time and type, so it can be made again.

### `import` – turn a map into a track description

```
dotnet run --project src/TrackManiaMaker.Cli -- import "My map.Challenge.Gbx" --output my-map.spec.json
```

| Option | Meaning |
|---|---|
| `<map>` | The map file (`.Challenge.Gbx`). |
| `--output`, `-o` | Where to write the track description (required). |

Starts at the map's start block and follows the road from road end to road end until a
finish, using only blocks that are in the catalog. If the road continues with a block
the catalog doesn't have, it stops and names the blocks it found there (exit code 4).
Prints the map's author time if it has one.

### `analyze-replay` – measure physics numbers from a replay

```
dotnet run --project src/TrackManiaMaker.Cli -- analyze-replay "My run.Replay.Gbx" --output my-run.json
```

| Option | Meaning |
|---|---|
| `<replay>` | A TMNF replay (`.Replay.Gbx`). The game saves your best run of every map in `Documents\TrackMania\Tracks\Replays\Autosaves\`. |
| `--output`, `-o` | Where to write the numbers and all recorded samples (JSON, required). |

Give a folder instead of a file to measure all Stadium replays in it together (e.g. your
whole `Autosaves` folder); then only the numbers are written, not the samples.

A replay records the car's position, speed and your gas/brake/steering 10 times a
second. The command prints what it could measure from that: top speed, gravity while
flying, and on flat road the acceleration at full throttle, the braking and the
cornering grip, each by speed. These numbers feed the physics table.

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
| 4 | The track is invalid (`validate`, or `build` refusing an invalid track), or a map can't be imported |

## How it works (short)

Generated maps are written into a real map that serves as a *template*
(`data/templates/`): its blocks are replaced by ours, and its name, author, medal times,
password and ID are reset. Map files are read and written with
[GBX.NET](https://github.com/BigBang1112/gbx-net).

```
src/TrackManiaMaker.Core   map and replay reading, map writing, track spec, catalog, validator, physics, generator
src/TrackManiaMaker.Cli    the command-line tool
tests/                     automated tests
data/                      block catalog, prefabs, physics table, track types, map templates, raw game data
testdata/                  reference maps made in the TMNF editor, test track specs
docs/                      brief, plan, design decisions
```

## License

GPL-3.0 (see [`LICENSE`](LICENSE)). Reading and writing TMNF maps needs the LZO
compression library, which is GPL-licensed (via GBX.NET.LZO); GBX.NET and GBX.NET.PAK
are MIT.
