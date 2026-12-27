# TrackManiaMaker

An app (and command-line tool) that generates tracks for **TrackMania Nations Forever (TMNF)** and
writes them as real map files (`.Challenge.Gbx`) you can open, drive and validate in
the game.

The goal: stitch preset track pieces into random tracks that are always drivable,
checked by fixed geometry and physics rules before a map is built. See
[`docs/brief.md`](docs/brief.md) for the full idea and the [open issues](https://github.com/ToothyDev/TrackManiaMaker/issues)
for what is planned.

## What it can do today

Each item names where its details live; the reasons behind the rules are in [`docs/decisions/`](docs/decisions/README.md).

- ✅ **Build a map from a track description** (`build <spec>`, format in [docs/spec-format.md](docs/spec-format.md)). The track is
  checked first (`validate`) and not built if it has errors. The map comes with **medal times** (the simulated driving time
  is the author time, gold, silver and bronze are spaced behind it as the editor does, decision 193) and a **thumbnail**,
  the map seen from above with the racing line coloured by speed (decisions 194, 195; saving the map in the editor
  replaces it with the editor's own screenshot). `build` also adds first-person camera clips through stunts (decisions 173,
  174) and the editor's grate on road ends that join nothing (decision 189).
  `build --demo` makes a fixed demo: a straight Stadium road (start, 3 straights, finish), tested in TMNF 2.11.25.
- ✅ **Block catalog** (`data/catalog/Stadium.json`, made by `scripts/stadium-catalog.py`; [docs/catalog-format.md](docs/catalog-format.md)):
  the game blocks the tool may use, with their shape, connectors and how often real maps use them. Junctions
  are in but never generated (driven straight through, their open branches confuse the driver); crossings only where the track crosses itself. Quarter pipes and platform walls are only used by stunts. Every game block
  that is not in, and why: `data/catalog/Stadium.coverage.json`.
- ✅ **Dirt terrain** (decisions 221, 222): dirt blocks that need it (hills, banked hillside road, wavy road, fences, …) stand on dirt
  patches with a border and hills, laid automatically under the track; plain dirt road elsewhere stays on the grass.
  The car drives on dirt as in the game: it speeds up less and corners slower than on road (measured from replays, decision 223).
- ✅ **Prefabs** (`data/prefabs/Stadium.json`, [docs/prefab-format.md](docs/prefab-format.md)): elements made of several blocks that must
  sit exactly right, laid by rules from arrangements copied from maps built in the game: the **road loop**, **road
  wallrides** and **road pipe loops**. A prefab is one piece in a track description, picked by `generate` like a block.
- ✅ **Check a track against the rules** (`validate`, JSON result). Geometry: known blocks only; start first and finish last;
  every piece joins the previous one (position, height, direction, road type, and no sudden slope change: flat to sloped
  needs a transition piece); inside the map and not below ground; ground-only and air-only blocks in the right place; no two
  pieces in one spot; no platform floor running into a slope's side wall (you could drive off behind it); every
  checkpoint on the driven line (driven backwards is a warning); a prefab's approach and departure rules. **Physics**, from
  a simulated run ([docs/physics-format.md](docs/physics-format.md#how-the-physics-model-works)): full throttle, braking for curves,
  turbos, free wheel; no flying off a crest over a curve or stunt, no landing so close before a curve, stunt or checkpoint
  that the car hasn't settled, no landing too steeply or too hard on a climb, no taking off inside a platform area, no arriving at a curve too fast, every loop and
  wallride entered fast enough, every climb made. **Jumps over gaps** (a piece straight ahead of the previous one, further
  on, higher or lower) must reach the road beyond with speed to spare and land cleanly, and no flight, over a gap or
  off a crest, may pass through or too close below another piece or a border wall; a **ring
  checkpoint** hung in the air may sit on a jump's flight, and the car must fly through its opening. A track with **turbo
  roulettes** must pass with them at their weakest and at their strongest boost.
- ✅ **Estimate driving time and speeds** (`simulate`): speed on every piece, where the car flies and how far, and the time. The
  numbers come from a physics table measured from the user's replays ([docs/physics-format.md](docs/physics-format.md),
  `data/physics/Stadium.json`). On "TrackMaster's 014" the estimate is 23.7 s; the user drove it in 23.64 s, the author in 22.92 s.
- ✅ **Random tracks** (`generate`): a track description from a seed and a driving time, always passing the checks, physics
  included. Same seed = same track. Without `--type`, blocks and prefabs are picked weighted by how often real maps use
  them.
- ✅ **Track types** (`generate --type`, [docs/track-types.md](docs/track-types.md), `data/track-types/Stadium.json`): **tech** (road
  only: tight corners, small curves, banked road, never faster than 330 km/h), **fullspeed** (starts up high and drops onto
  wide platform areas it crosses in big curves at 300-650 km/h, with turbos, checkpoints, stunts and big road curves; at
  least 65 % of the distance on the platform, never below 180 km/h once up to speed, and the last time off it launches
  straight into the finish), **dirt** (at least half the driven distance on dirt), **race**, **speed** and **obstacle** (block mix
  measured in Nadeo's campaign tracks), **amplified** (rare blocks all the time) and **chaos** (anything at any point). A type is data: how often each block,
  prefab or stunt is picked, plus optional speed and surface rules. As Nadeo's tracks aren't all alike, race, speed and obstacle come in **subtypes**
  (`race/platform`, `race/banked`, `race/hills`, `race/dirt`, `speed/no-stunts`, `speed/stunts`, `speed/dirt`, `obstacle/stunts`,
  `obstacle/hazards`, `obstacle/platform`): the seed picks one per track, or you do. A 30 s track takes about 1 to 2 s to generate on 4 cores, a 90 s one 1 to 25 s, depending on the type (start spots are searched side by side; the track is the same on any number of cores, decision 239).
- ✅ **Platform areas** ([docs/spec-format.md](docs/spec-format.md#areas), [docs/platform-areas.md](docs/platform-areas.md)): one piece of
  wide open platform floor laid along a driving line (a width and a path of straight runs and quarter turns), ringed by the
  circuit border pieces with smooth walls at turns. A step of the path can carry turbos (a cell, a few cells, or a strip
  across), a checkpoint, a slope (straight, sideways over a lane change, or while turning), or a **banked hairpin
  or 90° curve** with a banked turbo or checkpoint.
- ✅ **Stunts on platform areas** (Phase 10, [docs/dynamic-prefabs.md](docs/dynamic-prefabs.md), steps in
  [docs/spec-format.md](docs/spec-format.md#areas)), all built as the user's maps build them and driven as the replays do (the physics
  table holds each one's minimum entry speed and speed kept):
  **wallrides** (walled turns: quarter pipes with walls on them along the outside of a corner, the curved corner wall at
  radius 2 or 3, a smooth 180° `uturn`), **rows of quarter pipes** beside a straight, **lane-swap pipe loops** and **gap
  loops** (up or down several levels, a gap loop up may show the game's up arrow) and **turnarounds** (up a row of pipes and
  back on the lane beside, now and then down onto a small ramp, or over a ramp through a ring checkpoint). Fullspeed tracks lay them where the car's speed and the room ask for them.
- ✅ **Road stunts** (the prefabs above): `loop`, `road-wallride` (radius 3), `-r2` and `-uturn`, `road-lane-swap-loop` and
  `road-gap-loop` with their `-from-platform` / `-to-platform` variants, `pipe-into-loop` and `-from-platform` (up a pipe,
  down half a road loop), `loop-onto-pipe` and `-to-platform` (up half a road loop, down a pipe),
  `pipe-row-into-loop` and `-from-platform` (up a row of pipes, down half a road loop, heading back). Tracks without a type lay them about as often as
  the user's replays have them; fullspeed lays the wallrides and lane-swap and gap loops often, the road loop now and
  then and, after a fast run-up off the platform, `pipe-into-loop` and `loop-onto-pipe`(`-to-platform`); race and speed some, obstacle, amplified and chaos many; tech and dirt none.
- ✅ **Ramps, jumps, rings and bumps**: road and platform ramps throw the car into the air, and a track can jump over a gap
  onto road further on, as often as the user's replays of that style do; about one jump in ten (four in ten in fullspeed) flies through a ring
  checkpoint. Street bumps (flat, sloped, banked) dip the road about 1.8 m, so at speed the car hops out of them; tracks
  without a type use them now and then, tech and fullspeed tracks rarely, as real maps do. Platform bumps are never generated.
- ✅ **Crossings**: a track can cross itself: an X crossing on road or dirt road (a straight driven earlier turns into the
  crossing), a dirt bridge driven both over and under, or two wide platform areas crossing on one level. As rare
  as in real maps on one level (they can confuse the driver), at most once per track, and always with a checkpoint between the
  two visits, so turning off there is no shortcut.
- ✅ **Tools around it**: read block data from the game files (`extract-blocks`; 308 blocks of TMNF's `Stadium.pak`), count how
  real maps and replays use blocks and measure road surfaces (`survey`, results in `data/raw/`), measure physics numbers
  (`analyze-replay`) and turn a real map into a track description (`import`, also following a replay's route; used to test the
  rules on maps like "TrackMaster's 014", `testdata/specs/real/trackmaster-014.spec.json`). See [Usage](#usage).

Demo maps for most of the above are in `demos/<name>/demo.Challenge.Gbx`.

**Not yet** (planned, see the [open issues](https://github.com/ToothyDev/TrackManiaMaker/issues)):

- ❌ Scenery ([#29](https://github.com/ToothyDev/TrackManiaMaker/issues/29))
- ❌ Multilap tracks ([#39](https://github.com/ToothyDev/TrackManiaMaker/issues/39)); the grass checkpoint ([#40](https://github.com/ToothyDev/TrackManiaMaker/issues/40))
- ❌ AI mode: an agent writing track descriptions ([#28](https://github.com/ToothyDev/TrackManiaMaker/issues/28))

## The app

A desktop app styled after TMNF's own menus: choose a style, a length and (if you like) a seed, look at the track from above
with its medal times, and send it to the game.

- **New Track** makes a random track. Type any length in seconds; up to two minutes nearly every seed gives a
  track (long ones can take up to about half a minute to find); longer ones may take very long or not be found, but you can
  stop the search. The seed can be a number or any words: the same style, length and seed give the same track. No seed: a different one every time.
- **My Tracks** keeps every track you made.
- **Send to Game** saves the map in the folder `TrackManiaMaker` of the game's track list. The app looks for the game's
  folder itself; if yours is elsewhere, set it in **Settings**.

The window's title shows the program's version, the bottom right corner the generator's: the same style, length and seed give the
same track only with the same generator version. A build that isn't a release calls itself `0.0.0-dev`.

When a newer version is out, a small note on the main menu says so, with a button to its download page; nothing is downloaded or
installed by itself. For this the app asks GitHub at every start. Turn it off under **Settings** → **Look for updates**.

Make the portable Windows version (needs the .NET SDK once; the result runs without it):

```
dotnet publish src/TrackManiaMaker.Gui -p:PublishProfile=portable
```

This fills `out/TrackManiaMaker/` (about 46 MB). Copy that folder anywhere and start `TrackManiaMaker.Gui.exe`; the `.dll` files must
stay beside it. There is no installer: settings and tracks stay in that same folder, so deleting it removes everything but the maps you sent
to the game.

To just run it from the source: `dotnet run --project src/TrackManiaMaker.Gui`.

## Releases

There is none yet. Each will have one archive for Windows (`win-x64.zip`) and one for Linux (`linux-x64.tar.gz`) with both the app and
the command line (`trackmaniamaker`), which need no .NET, plus checksums. `scripts/package.sh <version> <win-x64|linux-x64>` makes the
same archive in `out/release/` (the Windows one needs `7z`).

To make a release: GitHub → Actions → **Release** → Run workflow, with a version such as `1.0.0`. It runs the tests, builds and tries
both archives and publishes them with the **Unreleased** items of [`CHANGELOG.md`](CHANGELOG.md) as the text. Then merge the changelog
branch it links to in its summary. **Dry run** does everything but publish.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- TrackMania Nations Forever to play the generated maps

## Build and test

```
dotnet build
dotnet test
```

The build also compiles the program ahead of time, so each command starts at full speed. The first build downloads
the compiler for that from NuGet (~190 MB unpacked, once per machine). To build without it, add
`-p:PublishReadyToRun=false`: same results, slower starts.

## Usage

Run commands with:

```
dotnet run --project src/TrackManiaMaker.Cli -- <command> [options]
```

`--help` works on its own and after any command, e.g. `build --help`. `--version` shows the program's and the generator's version.

When a newer version is out, a command ends with two lines saying so and where to get it. They go to the error output and only
appear in a terminal, never in scripts or pipes. The app's setting **Look for updates** counts here too; without the app, put
`{"LookForUpdates": false}` into a file `settings.json` beside the program.

### `build` – write a map file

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

### `validate` – check a track description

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
| `--type` | Track type: `tech`, `fullspeed`, `dirt`, `race`, `speed`, `obstacle`, `amplified` or `chaos`, or one of the subtypes of race, speed and obstacle, e.g. `race/banked`; without one the seed picks it (optional; see [docs/track-types.md](docs/track-types.md)). |
| `--time` | Wanted driving time in seconds (default 30). Blocks are added until a careful simulated run takes at least this long (see `simulate`), so the real time is roughly this, a bit less for a fast driver. |
| `--output`, `-o` | Where to write the track description (required). |

The track description records the seed, time and type, so it can be made again.

### `import` – turn a map into a track description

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
second, and how the car lies: each sample in the output also has its rotation, spin, which wheels are on the
ground (`wheelsDown`, front left, front right, rear right, rear left: `"1100"` = only the front ones) and sliding,
and how far it points away from its path (`slipDegrees`) — that's how a sideways landing shows. The command prints what it could measure from that: top speed, gravity while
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

### `survey` – measure how blocks are used in real maps and replays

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
surfaces ([docs/physics-format.md](docs/physics-format.md)). The result for Stadium is
already in `data/raw/stadium-survey.json`.

### Playing a generated map

Copy the `.Challenge.Gbx` file into your TMNF tracks folder, usually
`Documents\TrackMania\Tracks\Challenges\`. It then appears in the game's track list
and in the editor. A map built with a physics table carries medal times from the simulated run
(see `build`); without one it is unvalidated: drive it once in the editor to set them.

**Copper price is an estimate.** The price shown in the game (e.g. "570 C") is not what the game
itself would calculate: its formula is unknown. We estimate it as a base plus a price per block,
fitted to the prices stored in real maps (`data/coppers/`, decision 199): typically within ~4 %,
sometimes 10 % or more off. It has no effect on driving.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Success |
| 2 | Wrong usage (e.g. `build` without a spec and without `--demo`, or no `packlist.dat` in `--packs`) |
| 3 | Input could not be used: a broken catalog, a file that can't be read, or game files that can't be read |
| 4 | The track is invalid (`validate`, or `build` refusing an invalid track), or a map can't be imported |

## How it works (short)

Generated maps are written into a real map that serves as a *template*
(`data/templates/`): its blocks are replaced by ours, its name, author, password and ID are reset,
and its medal times and thumbnail are replaced (when the physics table allows). Map files are read and written with
[GBX.NET](https://github.com/BigBang1112/gbx-net).

```
src/TrackManiaMaker.Core   map and replay reading, map writing, track spec, catalog, validator, physics, generator
src/TrackManiaMaker.Cli    the command-line tool
src/TrackManiaMaker.Gui    the desktop app
scripts/                   helper scripts (installing .NET, generating the Stadium catalog)
tests/                     automated tests
data/                      block catalog, prefabs, physics table, track types, map templates, raw game data (game block data, block survey)
testdata/                  reference maps made in the TMNF editor, test track specs
demos/                     demo maps (`demo.Challenge.Gbx`) for trying features in the game
tools/research/            throw-away research scripts over the user's maps and replays
docs/                      brief, plan, formats, design decisions
```

## License

GPL-3.0 (see [`LICENSE`](LICENSE)). Reading and writing TMNF maps needs the LZO
compression library, which is GPL-licensed (via GBX.NET.LZO); GBX.NET and GBX.NET.PAK
are MIT.

The app's font is made from Gillius ADF No2 by Arkandis Digital Foundry (GPL with font exception, see
[`Gillius-COPYING.txt`](src/TrackManiaMaker.Gui/Assets/Fonts/Gillius-COPYING.txt)); its globe uses coastlines from
[Natural Earth](https://www.naturalearthdata.com/) (public domain). Nothing in it is taken from the game.
