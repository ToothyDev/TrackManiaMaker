# Command line

Everything the app does, and the tools behind it. In a release the program is called `trackmaniamaker`; from the source, run
commands with:

```
dotnet run --project src/TrackManiaMaker.Cli -- <command> [options]
```

`--help` works on its own and after any command, e.g. `build --help`. `--version` shows the program's and the generator's version.

When a newer version is out, a command ends with two lines saying so and where to get it. They go to the error output and only
appear in a terminal, never in scripts or pipes. The app's setting **Look for updates** counts here too; without the app, put
`{"LookForUpdates": false}` into a file `settings.json` beside the program.

## `build` – write a map file

Build a map from a track description:

```
dotnet run --project src/TrackManiaMaker.Cli -- build testdata/specs/curves-test.spec.json --output curves.Challenge.Gbx
```

The map name is the spec's `name`, or the file name without `.spec.json`. The output line
lists the medal times written into the map (author = the simulated time; no physics table for
the environment → no medals, the map stays unvalidated). The map's thumbnail is drawn from the
track (no physics table → the template's thumbnail stays).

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

## `validate` – check a track description

```
dotnet run --project src/TrackManiaMaker.Cli -- validate testdata/specs/curves-test.spec.json
```

Prints the result as JSON: `valid`, the `estimatedSeconds` of a careful run (when the
track's geometry is fine), then a list of `errors` (the track won't be built)
and `warnings` (it will, but drives worse, e.g. a checkpoint driven through
backwards). Each entry says which piece (`pieceIndex`, 0 = the start), which field (`path`),
which rule (`checkId`), what's wrong (`message`) and where useful what was expected,
what was found and the difference (`expected`, `actual`, `delta`). A spec file that
can't even be read gives the same kind of JSON.

## `simulate` – speeds and driving time

```
dotnet run --project src/TrackManiaMaker.Cli -- simulate testdata/specs/slopes-test.spec.json
```

Prints a simulated run as JSON: the estimated time and length, then for every piece the
speed going in and out, the lowest and highest speed, the curve's speed limit, the time
spent and how far the car flew there, and a list of `flights` (where the car takes off,
how fast, how far and high it flies, where it lands). The simulated driver keeps full
throttle and brakes only for curves, as late as possible, taking them at 90 % of the
grip limit.

## `generate` – make a random track

```
dotnet run --project src/TrackManiaMaker.Cli -- generate --environment Stadium --seed 42 --time 45 --output random.spec.json
dotnet run --project src/TrackManiaMaker.Cli -- build random.spec.json --output random.Challenge.Gbx
```

| Option | Meaning |
|---|---|
| `--environment` | Which catalog to use, e.g. `Stadium` (required). |
| `--seed` | Any number from 0 up (required). Same seed + time = same track, byte for byte. |
| `--type` | Track type: `tech`, `fullspeed`, `dirt`, `race`, `speed`, `obstacle`, `amplified` or `chaos`, or one of the subtypes of race, speed and obstacle, e.g. `race/banked`; without one the seed picks it (optional; see [docs/track-types.md](track-types.md)). |
| `--time` | Wanted driving time in seconds (default 30). Blocks are added until a careful simulated run takes at least this long (see `simulate`), so the real time is roughly this, a bit less for a fast driver. |
| `--output`, `-o` | Where to write the track description (required). |

The track description records the seed, time and type, so it can be made again.

## `import` – turn a map into a track description

```
dotnet run --project src/TrackManiaMaker.Cli -- import "My map.Challenge.Gbx" --output my-map.spec.json
dotnet run --project src/TrackManiaMaker.Cli -- import --replay "My run.Replay.Gbx" --output my-map.spec.json
```

| Option | Meaning |
|---|---|
| `<map>` | The map file (`.Challenge.Gbx`). Not needed with `--replay` (the replay brings its own map). |
| `--replay` | A replay of the map (`.Replay.Gbx`). The import then follows the cells the car actually drove through, instead of just finding the shortest way through the map. |
| `--output`, `-o` | Where to write the track description (required). |

Finds a way from the map's start block to the finish through road ends, using only
blocks that are in the catalog. Without `--replay` this is the fewest pieces, which
can take a shortcut through a junction or crossing the map's author never meant to be
driven; `--replay` avoids that by following the car's own route instead. If the road
leaves the catalog's blocks (or the replay's route), it stops and names what it found
there (exit code 4). Prints the map's author time if it has one.

## `analyze-replay` – measure physics numbers from a replay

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
second, and how the car lies: each sample in the output also has its rotation, spin, which wheels are on the
ground (`wheelsDown`, front left, front right, rear right, rear left: `"1100"` = only the front ones) and sliding,
and how far it points away from its path (`slipDegrees`) — that's how a sideways landing shows. The command prints what it could measure from that: top speed, gravity while
flying, and on flat road the acceleration at full throttle, the braking and the
cornering grip, each by speed. These numbers feed the physics table.

## `extract-blocks` – read block data from the game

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

## `survey` – measure how blocks are used in real maps and replays

```
dotnet run --project src/TrackManiaMaker.Cli -- survey --maps "C:\...\Tracks\Challenges" --replays "C:\...\Tracks\Replays\Autosaves" --output data/raw/stadium-survey.json
```

| Option | Meaning |
|---|---|
| `--maps` | Folder(s) with maps (`.Challenge.Gbx`), searched with subfolders. Can be given more than once. |
| `--replays` | Folder(s) with replays (`.Replay.Gbx`); each replay also brings its own map. Can be given more than once. |
| `--environment` | Environment to survey (default `Stadium`). |
| `--blocks` | Block data from `extract-blocks` (default `data/raw/tmnf-blocks.json`). |
| `--output`, `-o` | Where to write the survey (JSON, required). |

For every block, counts how often it is placed and driven. From replays it also
measures, wherever the car crosses from one block into the next, where the road
surface really is and how steep it is at that kind of road end (a banked road's
surface sits up on the bank, a platform's near the top of the block, and so on). This
feeds both the block catalog (`scripts/stadium-catalog.py`) and the physics table's
surfaces ([docs/physics-format.md](physics-format.md)). The result for Stadium is
already in `data/raw/stadium-survey.json`.

## Copper price

The price shown in the game (e.g. "570 C") is not what the game
itself would calculate: its formula is unknown. We estimate it as a base plus a price per block,
fitted to the prices stored in real maps (`data/coppers/`, decision 199): typically within ~4 %,
sometimes 10 % or more off. It has no effect on driving.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Success |
| 2 | Wrong usage (e.g. a missing or unknown option, `build` without a spec and without `--demo`, or no `packlist.dat` in `--packs`) |
| 3 | Input could not be used: a broken catalog, a file that can't be read, or game files that can't be read |
| 4 | The track is invalid (`validate`, or `build` refusing an invalid track), or a map can't be imported |
