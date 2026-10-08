# Plan

How to use this file: each session takes the **first unchecked task** whose
prerequisites are met, does it, ensures `dotnet build` + `dotnet test` pass, ticks it,
and updates this file if something was learned. If the task changes what the tool can
do or how it is used, it also updates `README.md` (task 0.4).

**Next up:** Phase 10 (dynamic prefabs, user, session 42: a multi-session PR, one kind of
stunt element per session, `docs/dynamic-prefabs.md`). Next: **10.5d** (wallride fixes after the second in-game test; handoff in `docs/handoff/wallrides-10.5d.md`), then **10.5c** (road-level wallrides).

Legend: 👤 = needs the user (in-game test or domain input) · 📝 = doc for user review, no code

---

## Phase 0 — Environment & scaffold

- [x] **0.1 .NET SDK in the cloud container.** SessionStart hook
  (`.claude/settings.json` → `scripts/install-dotnet.sh`) installs Ubuntu's
  `dotnet-sdk-10.0` package via apt when no .NET 10 SDK is present (cloud sessions only).
  `dotnet-install.sh` does not work here: its download host is blocked (decision 26).
  Verified: SDK 10.0.112 installs in ~30 s; NuGet restore + an xUnit test run work.
- [x] **0.2 Solution scaffold.** `TrackManiaMaker.sln` with `src/TrackManiaMaker.Core`
  (classlib), `src/TrackManiaMaker.Cli` (console), `tests/TrackManiaMaker.Tests` (xUnit).
  Shared settings (net10.0, nullable, warnings-as-errors, deterministic) live in
  `Directory.Build.props`.
- [x] **0.3 CLI skeleton.** `generate`, `validate`, `build` commands parse their args and
  print "not implemented" (exit code 1). Uses `System.CommandLine` 2.0.12 (decision 27).
  Tests cover `--help`, per-command help, arg parsing and a missing required option.
- [x] **0.4 README.** Create `README.md` for users: what the tool can do today (and what
  not yet), how to install/build it, and how to use each CLI command with examples
  (e.g. `build --demo`), plus the license (GPL-3.0, decision 29; add a `LICENSE` file).
  From then on it is **kept up to date**: every task that adds or changes functionality
  or usage updates the README in the same commit (see "How to use this file").

## Phase 1 — GBX.NET round trip (de-risk map I/O first)

- [x] **1.1 👤 Provide a reference map.** User's map "TMMakerTest" (start, 2 straights,
  GT curve, checkpoint, finish) is in `testdata/reference-stadium.Challenge.Gbx`.
- [x] **1.1b Use the reference map.** Test pins its exact blocks; facts recorded in
  decision 33 (North = +Z, straight road = variant 3). It is now the Stadium template.
- [x] **1.2 Read a map.** GBX.NET 2.4.5 + GBX.NET.LZO 2.1.6 (GPL-3, decision 29).
  `MapReader` lists name, coord, direction, ground flag and variant of every block.
  First tested on an interim TMNF 2.11.25 Stadium sample map from GBX.NET's test
  files (since replaced by the user's reference map); real block names found there include
  `StadiumRoadMainStartLine`, `StadiumRoadMain`, `StadiumRoadMainCheckpoint`,
  `StadiumRoadMainFinishLine`. Ground height is y = 1 (decision 32).
- [x] **1.3 Write a map.** `MapWriter` writes blocks into the template map (decisions 30,
  31); tests: write → read back gives the same blocks, same input = identical bytes,
  password removed, header updated. CLI: `build --demo --output out.Challenge.Gbx`
  (start + 3 straights + finish, facing North along +Z at x = 16).
- [x] **1.4 👤 In-game test 1.** Name, no password, placement, start direction and
  validation all OK; roads showed as separate single pieces → fixed via the road
  variant from the reference map (decision 34).
- [x] **1.5 👤 In-game test 2.** Road is connected and straight. Road textures looked
  slightly odd compared with the user's hand-built copy → sub-variants now copied from
  it (decision 35); a test checks the demo equals the hand-built map.

## Phase 2 — Track spec format (doc first)

- [x] **2.1 📝👤 Spec format doc.** `docs/spec-format.md`, reviewed by the user. Pieces
  in driving order, **each with its grid position and rotation** (so elevation and gaps
  are possible; the first piece is the start, no default placement); a piece is a catalog
  `block` or a `prefab` with `params`; left/right follows from placement, not a setting;
  unknown fields are errors; optional `name` (decisions 38–41).
- [x] **2.2 Spec model + JSON (de)serialization.** `Core/Specs`: `TrackSpec` model and
  `SpecJson` strict reader (errors with `checkId`, JSON-Pointer `path`, `pieceIndex`) and
  stable writer. Tests: byte-identical round trip, the reference map as a spec
  (`testdata/specs/`), every kind of format error.

## Phase 3 — Block catalog

- [x] **3.1 📝👤 Catalog schema doc.** `docs/catalog-format.md`, reviewed by the user.
  One file per environment (`data/catalog/Stadium.json`); own block ids + game name;
  `role`; cells and connectors (cell + side + connector type + in/out/both) in the
  North-facing local grid; rotation rule; grid size + ground level; `placement`
  (any/ground/air); `intendedEntry` for checkpoints; per-block `sources` and
  `unconfirmed` (decisions 43–47).
- [x] **3.2 Block data from the game files (spike).** GBX.NET.PAK can read Nadeo `.pak`
  files; TMNF's Stadium pak contains the BlockInfo files with block units (footprint)
  and clips (connectors) — the authoritative source. Find out (docs/small samples only):
  does it open TMNF paks, which key/path is needed, which BlockInfo fields GBX.NET
  exposes. Also the game's connector types (user: yellow = road, blue = tilted road,
  red/white/black = dirt road, …) and each checkpoint's intended orientation. Write a tiny extractor that dumps names + units + clips to JSON. If it works,
  👤 user runs it locally against their TMNF install and commits the dump to
  `data/raw/`. Record findings in decisions.md. Also look for each block's copper
  cost (map price, decision 36) and what decides road variants/sub-variants.
  *Done (session 6, decisions 48, 49): `extract-blocks --packs <Packs folder>` works on
  the user's TMNF Stadium.pak: 308 BlockInfos, no errors, dump in
  `data/raw/tmnf-blocks.json`. Clips per cell are in N, E, S, W order; 8 road connector
  types; ground-only/air-only follows from which unit lists exist. Matches both
  reference maps. Not answered: sub-variants (open question 2), real copper prices
  (open question 5), checkpoint intended orientation (open question 6).*
- [x] **3.3 Fallback / cross-check: pygbx data.** *Not needed (session 6): 3.2 worked
  and matches the reference maps.* (See "Research notes" below.) Use pygbx's
  Stadium block names + unit offsets only to cross-check 3.2 or as fallback if 3.2 fails.
- [x] **3.4 Seed set of Stadium road blocks** from 3.2/3.3 data + reference maps: road
  straight, start, finish, checkpoint, smallest curve, slope up/down. Road only
  (decision 20). Create `data/catalog/Stadium.json` with provenance per entry. 👤 user
  confirms anything that data can't tell us (e.g. which clip = drivable road end).
  From the dump: connectors = sides with a clip, type = clip name (decision 49); cells
  and connectors from the **ground** units for ground blocks (ground and air versions
  can differ, e.g. `StadiumRoadMainBiSlopeStart`); `placement` from which unit lists
  exist; `cost` left out until open question 5 is answered.
  *Done (session 6, decision 50): 7 blocks — start, finish, checkpoint, straight
  (`StadiumRoadMain` variant 3), GT curve 2, slope base, slope straight. The slopes are
  marked unconfirmed (open question 7).*
- [x] **3.5 Catalog loader + schema validation.** Load catalog, reject malformed entries
  with clear errors. Tests with the seed set. *Done (session 6): `Core/Catalog`
  (`BlockCatalog`, strict `CatalogJson` reader, errors with `checkId`, JSON Pointer
  `path` and block id). A test checks every catalog block against the game data dump.*
- [x] **3.6 Builder: spec of raw blocks → .Gbx.** Place catalog blocks via GBX.NET using
  connector math (position + rotation). Test: build → read back → compare. Also
  set the map's copper price from the catalog's block costs if 3.2 found them
  (decision 36). *Done (session 6, decision 51): `Core/Building/TrackBuilder` +
  `build <spec>`. Positions come from the spec, so the builder only looks up names and
  variants, sets the ground flag and picks sub-variants. Demo spec = demo track = the
  user's hand-built straight; reference spec = reference map except one sub-variant.
  Copper price not set (open question 5).*
- [x] **3.7 👤 In-game test** of a builder-generated track with a curve and a slope.
  *Part 1 ready (session 6): `testdata/specs/curves-test.spec.json` → "TMMaker curves
  test", 18 blocks: 2 right + 2 left GT curves, straights facing North/East/West, a
  checkpoint. Positions computed by chaining connectors with the catalog's rotation rule
  (the same helper reproduces the reference map exactly). **User: works flawlessly,
  nothing looks wrong** (left turns, East/West straights, checkpoint all fine).
  Part 2: `testdata/specs/slopes-test.spec.json` → "TMMaker slopes test", 19 blocks:
  S-slope up, long slope start, straight slope, crest, valley, long slope end, straight
  on top (y = 5), and all of it back down to a checkpoint and finish. **User:
  perfectly smooth, everything looks how it should** (so slope variant 0 and road
  floating without pillars are fine).* **Phase 3 complete.**

## Phase 4 — Validator: geometry & connectivity (one check per task)

Each check: pure function, structured JSON error (`pieceIndex`, `checkId`, `message`,
`expected`, `actual`, `delta`), unit tests for pass + fail cases.

- [x] **4.1 Validation result model + `validate` CLI** printing JSON. No checks yet.
  *Done (session 6, decision 56): `Core/Validation` (`ValidationResult` with errors and
  warnings, `TrackValidator` running a fixed list of checks, `ValidationJson`).
  `validate` prints JSON, exit 4 when invalid; spec reading errors and unknown blocks
  come back as validation errors. `build` validates first and refuses invalid specs.*
- [x] **4.2 Start and finish exist** (exactly one start, ≥1 finish, start first).
  *Done: `track.start-first`, `track.extra-start`, `track.finish-last`,
  `track.finish-early` (decision 57).*
- [x] **4.3 Connector compatibility** (exit of piece *i* matches entry of *i+1*: position,
  direction, height, connector type). An incline mismatch is a **warning**, not an
  error (decision 53), so the result model (4.1) needs warnings as well as errors.
  *Done: `Core/Geometry/Placement` (rotation rule), `TrackPath` (follows the track),
  checks `geometry.connector` (expected/actual end + delta), `geometry.connector-type`,
  warning `geometry.incline`. All three in-game-tested specs pass with no warnings.*
- [x] **4.4 Grid bounds** (all blocks inside the environment's map size, from data).
  *Done: `geometry.out-of-bounds` (every cell, incl. gates; nothing below `groundY`),
  plus the catalog's per-block rules `geometry.placement` (ground/air only) and
  `geometry.direction` (allowed rotations).*
- [x] **4.5 No self-intersection** (occupied grid cells don't overlap; include clearance
  rules if the catalog defines them). *Done: `geometry.overlap`, once per pair of
  pieces, on the later one. No clearance rules in the catalog yet.*
- [x] **4.6 Checkpoints are reachable** — checkpoints are optional, ordinary blocks with
  no spacing rules; only check that each one lies on the driven path (decision 21).
  *Done: `track.checkpoint-unreachable`, naming the nearest road break before or after
  the checkpoint.* **Phase 4 complete.**

## Phase 5 — Random generator (minimal)

- [x] **5.1 Seeded RNG wrapper** with deterministic behavior across platforms; tests.
  *Done: `Core/Generation/SeededRandom` (xoshiro256** + SplitMix64, decision 58); output
  pinned by a test and cross-checked against a Python implementation.*
- [x] **5.2 Random walk over raw catalog blocks** producing a spec that passes Phase 4
  checks (backtracking on failure). Params: environment, target length, seed.
  Until physics exists, length = piece count; switch to estimated driving time in 7.x
  (decision 22). *Done (decision 59): `Core/Generation/RandomGenerator`, depth-first
  random walk with backtracking; every result passes the validator with no warnings.
  Blocks are picked uniformly, so 7 of 9 choices are slopes → very hilly tracks; the
  mix is for track types (Phase 8).*
- [x] **5.3 `generate` CLI → spec JSON; `build` CLI → .Gbx.** Test: same seed = same bytes.
  *Done: `generate --environment --seed [--length 20] --output`; test: generate +
  build twice → identical map bytes.*
- [x] **5.4 👤 In-game test** of 3 random seeds. **Milestone A: random driveable-ish track.**
  *Done (session 6): seeds 1, 2, 3, length 30 all drive and check all boxes; seed 2 is
  a "holy rollercoaster" (needs lots of braking for the slopes — physics, Phase 7).
  4 of 5 checkpoints were backwards: they were entered from their North end. Fixed:
  the generator honours `intendedEntry`, the validator warns (`track.orientation`),
  generator version 0.2.0 (decision 60).* **Milestone A reached.**

## Phase 6 — Prefabs

> **Very early stage (user, end of Phase 6):** good foundation work, but definitely not
> where prefabs should end up. The format, loader and pipeline are in place; the actual
> prefab set (1 loop, 4 fixed wallrides) is minimal and will need much more work later.

- [x] **6.1 📝👤 Prefab format + initial prefab list.** Doc: how a prefab is defined in data
  (blocks relative to entry, parameters as discrete options, exit connector). User
  confirms list and block composition (see open questions).
  *Done: [docs/prefab-format.md](prefab-format.md), approved with changes (decisions
  61–63): prefabs only for multi-block arrangements road ends can't guarantee (loops,
  stunt blocks); single blocks, straights, curves, slopes stay catalog blocks; prefabs
  declare their own 2 road ends; tracks are expanded block by block for checks,
  physics and building.*
- [x] **6.2 GT curves 3, 4, 5 in the catalog** (user: "just curves of increasingly big
  radii") + 👤 in-game test map.
  *Catalog entries added from the game data (cells + road ends, variant 0 assumed like
  GT curve 2, marked unconfirmed); `testdata/specs/gt-curves-test.spec.json` drives
  each new curve left and right; generator version 0.3.0 (the curves change what
  seeds give). In-game test passed.*
- [x] **6.3 Prefab loader + expansion** (prefab + params → blocks in driving order with
  piece/block index), `data/prefabs/Stadium.json` (empty list). Tests with test prefabs.
  *Done: `Core/Prefabs/` — `PrefabJson` (strict reader), `PrefabLibrary` (each variant
  has a `Shape`: a block-like view with all cells and the 2 road ends, so placement and
  connecting reuse the block code), `PrefabExpansion` (prefab piece → its blocks where the
  game stores them). A test checks the expanded blocks cover exactly the prefab's cells in
  all 4 directions.*
- [x] **6.4 Validator, builder and generator use expanded tracks**: prefab pieces in
  specs are checked, built and can be picked by the generator next to blocks.
  *Done: `validate`/`build`/`generate` load `data/prefabs/<Environment>.json`. A prefab
  piece is placed and connected as its shape; the ground/air rule is checked for each
  block inside it, and such errors carry `blockIndex`. The builder writes the blocks in
  driving order (a prefab entered through its exit is written last block first). The
  generator treats each prefab as one option next to the blocks, variant picked at
  random among those that fit. Tracks without prefabs come out exactly as before.*
- [x] **6.5 👤 Loop prefab** from a user-built reference map (start → loop → finish).
  *Done (decision 64); in-game test of `testdata/specs/loops-test.spec.json` (a left
  loop, then a right loop) passed.*
- [x] **6.6 👤 Wallride prefab(s)** from a user-built reference map (quarter pipe +
  wallride blocks); may need a new connector type if entered from platform, and a
  catalog format change: blocks without road ends can't be in the catalog yet.
  *Done (decisions 65, 66): the first, derived version failed in-game (misaligned
  exits, a too-thin wall); the prefab is now the user's 4 hand-fixed layouts (left/right
  × 90°/180°), copied exactly. **Phase 6 complete.***
- Later (need hand-built maps; prefabs are a side quest, user): stunt-block wallride (`StadiumCircuitBase` +
  `StadiumCircuitLoopStart` + platform walls), wallrides with radius-3 walls
  (`…GTCurve3Wall*`) or straight walls, 270° turns.
- Later: ramp/jump prefabs (need the "cells kept empty" rule, prefab-format.md).

## Phase 7 — Physics

Ran in parallel with Phase 6; merged after it (decision 79). Physics looks at a prefab
piece as one piece (its outside shape), not yet at the blocks inside it.

Note from Phase 6: loops and wallrides need enough entry speed; the user added turbo
roulettes (`StadiumRoadMainTurboRoulette`) before the wallrides to make them work.

- [x] **7.0 Physics research (time-boxed).** Look for published TMNF Stadium car numbers
  (top speed by surface, acceleration curve, braking, grip/turn radius vs. speed,
  gravity/air behavior). Sources: TMInterface docs/community, TMNF-X, speedrun/TAS
  write-ups. Session 2 found nothing reliable in a quick search. Record sources in
  decisions.md; anything not sourced is marked `"estimate"`.
  *Done (session 8, decisions 70, 71): still no published numbers, and most TM wikis
  are blocked from the cloud container. The game's car tuning file can't be read
  (GBX.NET has no TMNF reader for it). What works: **replays**. A TMNF replay stores
  the car's position, velocity and gas/brake/steer 10 times a second, and GBX.NET reads
  them (needs GBX.NET.ZLib, MIT). First numbers measured from a TMNF test replay in
  GBX.NET's repository: in-air gravity ≈ 24.4 m/s² (2.5 × Earth), full-throttle
  acceleration ≈ 15.7 m/s² up to ~100 km/h and ≈ 9 m/s² at ~160 km/h, slope grade 0.25,
  a 1 × 1 corner taken at 150–165 km/h.*
- [x] **7.0b Real maps as test cases.** `import <map>` follows a map's road from start to
  finish through catalog blocks and writes a spec (decision 72). Of the user's 133
  Stadium maps only "TrackMaster's 014" (tech zigzag, author time 22.92 s) uses nothing
  but catalog road blocks, once the 1 × 1 corner (`StadiumRoadMain` variant 2) is added
  (decision 73). Its spec is `testdata/specs/real/trackmaster-014.spec.json`; the next
  closest maps need platform, turbo and ramp blocks. Generator version 0.3.0 (the
  corner changes what seeds give).
- [x] **7.1 📝👤 Physics table format + initial conservative values.** `data/physics/Stadium.json`:
  e.g. max speed, acceleration per surface/slope, speed loss per curve radius, gravity,
  jump model inputs, safety margins. Values from user or clearly marked "estimate".
  *Done (decisions 74, 78): [docs/physics-format.md](physics-format.md); the user left the
  format to us. Every number has a source; measured: gravity, acceleration up to 200
  km/h, grip, block size, slope grade, start/finish run; estimates: braking, acceleration
  above 200 km/h, margins, gate and bump height.*
- [x] **7.2 Speed simulation along a spec** (pure function: speed in/out per piece).
  *Done (decisions 75, 76): `Core/Physics` — `DrivingLine` (centre line from the catalog
  shapes, then a smoothed racing line), `SpeedSimulation` (natural run: full throttle,
  late braking for curves, flights at crests), `simulate <spec>` prints speeds per piece,
  flights and the estimated time. TrackMaster's 014: 27.0 s estimated, author time
  22.92 s.*
- [x] **7.3 Check: curve radius vs. entry speed.** *Done: `physics.curve-speed` — only
  possible after a flight, since the natural driver brakes for curves.*
- [x] **7.4 Check: jump distance / height / landing zone.** *Done for crests and slopes
  (the only things that launch the car so far): `physics.landing`,
  `physics.gate-overflight`. Jumps over gaps need ramp blocks (Phase 6 later).*
- [x] **7.5 Check: loops/wallrides minimum entry speed.** *Done as data:
  `blocks.<id>.minEntrySpeed` in the physics table → `physics.min-speed`. No loop in the
  catalog on this branch; the loop halves (Phase 6) need a measured minimum speed.*
- [x] **7.6 Generator respects physics checks; length becomes estimated driving time.**
  *Done (decision 77): `generate --time <seconds>` (default 30) replaces `--length`;
  the walk simulates the track after each block and drops blocks that break a physics
  rule. Generator version 0.4.0. Tracks are still hilly: the block mix is Phase 8.*
- [x] **7.7 👤 Calibration hook-up:** user supplies measured data; confirm it drops into the
  table with no code change.
  *Hook-up done: `analyze-replay` measures gravity, acceleration and braking by speed
  from any replay; the numbers are copied into `data/physics/Stadium.json` with
  `"source": "measured"` (a test shows a changed number changes the result, no code
  involved). Calibration map `testdata/specs/physics-test.spec.json` ("TMMaker physics
  test"): 17 straights of full throttle, a checkpoint, a braking zone, two GT2 curves, a
  checkpoint, and a crest that should launch the car ~134 m at ~245 km/h. Waiting for
  👤 the user's replay of it (and any autosaved replays, especially of TrackMaster's
  014) to replace the estimates: braking, acceleration above 200 km/h, grip in GT
  curves, the crest's real shape.* *Done (decision 78): the user's calibration run and 321
  autosaved Stadium replays replaced the estimates for acceleration (gears), braking and
  grip (both now speed curves). TrackMaster's 014 simulates at 23.7 s vs the user's 23.64 s.
  **Phase 7 complete.***

## Phase 8 — Track types

- [x] **7.8 Climbing slopes is too fast in the model** (user, session 13, in-game test of
  `sloped-area-test`): on the first slope up (2-wide, 6 rows, 10 levels) the car drops from
  143 km/h at the entry to 105 km/h; the simulator says 138 → 169 km/h (it accelerates
  uphill). The engine can't hold speed up a steep platform slope. Measure from replays
  (speed along `CircuitSlopeStraight` driven uphill vs. entry speed; the survey has the
  runs in `ToothyDev/TrackManiaMakerData`) and fix the gravity/acceleration model for
  slopes (`gravity`, `slopeGrade` in `data/physics/Stadium.json`; the platform slope is
  steeper than the road slope the climb value was measured on). Then re-check fullspeed
  seeds (slow climbs matter for `minSpeed` 180).
  *Done (decision 102): slopes pull with `slopeGravity` 30 m/s² (measured from 712 replay
  samples; free fall stays 24). The demo slope now simulates 138 → 114 km/h (in-game 105:
  a replay of that run would show whether the concave bottom transition costs extra).
  Fullspeed seeds got slower to find (12 of 0–23 within 5 min) → more reason for 11.1.*
- [x] **8.1 📝👤 Track type definitions as data.** Draft from the user's description, then
  user reviews: **tech** = many tricky turns, braking, ideal-line demands, small/medium
  curves, lower speeds; **fullspeed** = big blocks, big maps, very high speed, many stunts
  (wallrides, big loops, combined elements), large radii; **dirt** = ≥ ~40% of the track is dirt blocks (decision 24).
  *Drafted (decision 80): [docs/track-types.md](track-types.md), `data/track-types/Stadium.json`
  — per type, a weight per block/prefab and an optional speed range (tech ≤ 250 km/h,
  fullspeed ≥ 180 km/h once reached). Dirt waits for dirt blocks (9.4).
  In-game (user): **tech works**; fullspeed seed 3 was "a bit undrivable": right curves
  straight into a left-turning wallride leave no room to get up the quarter pipe. Fixed
  with a prefab approach rule (decision 81, generator 0.7.0). Retest (seed 12): drivable
  but clunky — the wallride's own quarter-pipe run-up and exit are short (the fixed layout,
  see 10.1), and its exit went straight into a curve the other way. Fixed with a departure
  rule (decision 82, generator 0.8.0). Retest (seed 16): "still very clunky and feels
  computer generated", but **good enough for now** (user) — the rest is task 10.1. The user wonders whether a type should be a
  fixed set of blocks, and finds the set small (Phase 9 grows it) — fine for now.*
- [x] **8.2 Generator honors track type.** *Done: `generate --type tech|fullspeed`,
  generator version 0.6.0 (without `--type` the tracks are the same as 0.5.0 gave).
  Tests: typed tracks are valid, use only their type's parts, tech stays under its
  ceiling and is slower than fullspeed, fullspeed stays above its floor.*
  **Milestone B reached** (random mode complete for tech and fullspeed); dirt follows 9.4 (task 8.3).
- [x] **8.3 Dirt track type.** User: at least 50 % of the track is dirt "in some way";
  the other types never contain drivable dirt. *Done (decision 93): type field
  `minShare` (share of driven distance on pieces with a dirt road end), `generate --type
  dirt`. First try hopped between dirt and road (up to 16 transitions); lower transition
  weights: 4–6.*
- [x] **8.4 Track types use the Phase 9 blocks.** *Done (decision 93): tech = road only
  incl. diagonals and the banked family; fullspeed = platform floor/slopes/turbos/
  checkpoints, big road curves, loops, wallrides, and `maxTransitions` 2 road ↔ platform
  (user: full-speed maps have none or very few transitions). Not platform-majority yet →
  8.5. In-game test of all three types pending 👤.*
- [x] **8.5 Platform as a wide surface (fullspeed).** User: platform blocks are open
  flat ground; you turn however tightly your speed allows. The generator lays a one-cell
  chain, so on the platform every turn is a 90° corner inside one cell, far too tight at
  fullspeed; a "≥ 50 % platform" rule made every seed fail. Needs: lay platform areas
  several cells wide and let the driving line curve across them (the "blocks without
  connectors" idea under Later). Also the stunt blocks full-speed maps drive on (~40 %
  of the time in the user's replays: quarter pipes/loop starts, curved walls, flat
  platform road) can't be placed on their own yet. Design with the user first.
  *Session 10: the user uploaded all maps/replays again (167 maps, 486 replays). Analysis
  of the 174 full-speed runs (> 50 % on platform blocks, median 425–605 km/h): the
  driving area is 2–4 cells wide (median 3), turn radii match the grip curve (no new
  physics numbers), a turn is a curved band, not a filled rectangle; 21 % of the time is
  on quarter pipes/walls (→ 10.1). Draft design with questions: 👤
  [platform-areas.md](platform-areas.md) (a new spec piece kind `area`).*
  *User's answers: new piece kind OK; width varied, weighted towards 3, wider allowed;
  platform stays in the air; one checked line is enough; fullspeed ≥ 65 % platform,
  quarter pipes, wallrides. **Done (decision 94):** spec piece `area` (width, shift,
  path of straight/left/right steps), catalog `areas` (platform-area on circuit-base),
  physics drives the area's own line, generator 0.10.0 lays areas for types that weigh
  them; fullspeed: `platform-area` 30, `startHeight` 2, `minShare` 65 % platform +
  wallride. `testdata/specs/platform-area-test.spec.json` (seed 7). In-game test 👤
  done (demo.Challenge.Gbx = `platform-area-test`, fullspeed seed 7, 30 s): "drivable, of course very basic, but good progress"; no wallrides in it. Generation is slow (5–60 s,
  seed 2 finds none) → 11.1.*
- [x] **8.6 Border walls for platform areas** (user: part of this or a tracked task).
  Areas have open edges; real full-speed maps line some edges with
  `StadiumPlatformWallBorder` (5 % of what lies beside a driven floor cell) or quarter
  pipes (20 %, → 10.1). *User: walls on either side, except where the track goes on
  (e.g. into a quarter pipe on that side). **Done (decision 95):** first with `StadiumPlatformWallBorder` — the
  user: wrong walls, and placed the circuit border pieces beside the map. Now a ring of
  `StadiumCircuitBorder` Straight / CornerIn / CornerOut around the floor (measured in the
  user's maps: outside the floor, facing it); ends open. Generator 0.11.0; fewer
  fullspeed seeds find a track (2, 3, 6 of 0–8 don't) → 11.1. In-game test 👤 pending:
  demo.Challenge.Gbx = `platform-area-test` (fullspeed seed 1): done, "really impressive"; sloped pieces → 8.8. Open: diagonal
  and GT curve borders for smoother turns (ask the user).*
- [x] **8.7 Platform checkpoints on the racing line inside areas** (user, session 13: the
  one-cell checkpoint necks between areas are still there — not a seed's bad luck, the
  generator only knows `platform-checkpoint` as a one-cell piece; user, session 11: bonus,
  part of the 8.x/9.x PR later). Today `platform-checkpoint` is a one-cell piece between two
  areas (a neck, like the turbos were before decision 97). Idea: an area step that puts the
  checkpoint gate on the cell the racing line passes (the gate is 3 levels tall: the area
  needs clearance there), counted by the checkpoint checks and the physics' gates.
  **Done (session 16, decision 104)**: area path step `{"straight": 1, "checkpoint":
  "platform-checkpoint"}`, catalog area field `checkpoints` (a list, so banked areas, 8.9,
  can list the banked gates), generator 0.16.0. Demo `area-checkpoint-test`; **in-game (user): the checkpoints sit right where they belong and work.**
- [x] **8.8 Sloped platform areas** (user, session 12, in-game test of
  `platform-area-test`: "really impressive"; walls at width changes and turbo strip OK).
  Problems: the sloped platform pieces (`circuit-slope-start/straight/end`,
  `platform-slope-start`) are laid as a one-cell line between areas instead of across the
  area's width like the flat floor, and they have no border walls (the flat floor has
  `StadiumCircuitBorder`). Needs: an area step that slopes the whole width (like the turbo
  strips, decision 97) and the sloped circuit border pieces (`CircuitBorderSlope*`, from
  9.13) beside it. Measure their placement in the user's maps first.
  **Transitions are part of it** (user, session 12): a sloped or banked area is led into
  and out of by transition pieces (slope start/end) across its **whole width**, never by
  one transition piece into a wide area ("hardly drivable"). Also no rough joints anywhere
  (decision 100). Banked areas belong here too (a row of sideways slopes, decision 99).
  *Session 13, **done (decision 101)**: measured in the user's 358 maps (3 × 3 neighbourhoods):
  slope pieces stand side by side at the same y facing the same way (Start 2005, Straight
  3448, End 890 times), in rows start → straights → end; `CircuitBorderSlope{Start,Straight,End}{Left,Right}`
  beside them (left/right looking uphill, same y, same way). Area path step
  `{"straight": n, "slope": "up"|"down"}` lays those rows across the whole width, flat to
  flat, with the sloped borders; catalog area field `slope`; the physics follows the rows'
  heights. Generator 0.14.0: fullspeed lays slopes only inside areas (no one-cell slopes,
  `platform-slope-start`/`circuit-turbo-up` out). Test track `sloped-area-test` (=
  `platform-area-test` with its one-cell slope lines replaced by a 2-wide slope up 10
  levels and a 3-wide slope down 4). In-game test 👤 done: "looks better"; issues →
  8.11 (wall gap), 8.12 (downhill take-off), 7.8 (climbing too fast), 8.7 (checkpoint necks).
  Banked areas split off → 8.9.*
- [x] **8.9 Banked platform areas** (split from 8.8, decision 101): an area driven along a
  row of sideways slopes (`circuit-bank-straight`, decision 99) across its whole width, with
  full-width transitions from and to flat floor (user: never one transition piece into a
  wide banked area) and `CircuitBorderSlopeStraightTop/Bottom` borders (measured session
  13: Top stands above the bank's high edge, 2 levels up, facing the same way; Bottom below
  its low edge). Measure first how banks are entered from flat floor in the user's maps
  (which pieces lead onto a row of side-by-side slopes), and the banked-turbo/checkpoint
  strips (`circuit-turbo-left/right`, `platform-checkpoint-left/right`).
  Checkpoints must work there too (user, session 16): the banked gates go on the line's
  cell like the flat one (decision 104; the catalog area's `checkpoints` list takes them).
  **Going down sideways** (from 8.12, decision 105): real full-speed maps go down a slope by
  crossing the slope ends at 30–150° off their axis while turning (the crest is then bent
  far less, the car stays down). Measure which pieces lead there, then let areas descend
  that way; until then `physics.area-takeoff` refuses fast straight-on down slopes.
  *Done (decision 110, generator 0.21.0; user, session 20: transitions sideways, their length
  by speed; banks mostly but not always driven sideways; straight up must stay possible).
  Replays: banks are banked turns (145 of 183 fast passes turn on them, median 36°), entered
  and left over the slope start from the flat floor beside it. Spec: a turn may be banked
  (`{"left": 9, "bank": 3}, {"left": 9}` = a banked hairpin: slope rows rising outwards across
  its end, top wall `circuit-border-slope-straight-top`, side borders); a straight step's slope
  may be laid sideways (`{"straight": 18, "slope": "down", "side": "right", "rows": 2}`: a lane
  change over rows beside the band to a band at the new level). Physics: heights and crests
  from the rows the line crosses, at the angle it crosses them. Generator: fullspeed banks
  some hairpins, lays 3 of 4 slopes sideways. Sideways descents stay long at speed (~20 cells
  at 290 km/h) → 8.16. Banked turbos/checkpoints → 8.15. Demo `banked-area-test` 👤: do the
  bank and the sideways slope look and drive right?*
  *In-game test (user, session 21, replay 17.64 s = the model's 17.64 s): the walls are placed
  right, except the bank's missing corner wall pieces (→ 8.17). The sideways descent is far
  too big for its speed (18 cells for 2 levels) and the area as a whole far too wide, most of
  it isn't needed (→ 8.16). The banked hairpin is a bit too big, "but that might be alright"
  (→ 8.16: keep an eye on bank sizes).*
- [x] **8.15 Turbos and checkpoints on banks** (from 8.9): real banks carry banked turbos
  and checkpoints in their rows (`circuit-turbo-left/right`, `platform-checkpoint-left/right`,
  measured in 8.9's data: they sit in the slope straight rows, facing along the bank). Put them
  on the line's cell of a bank row (like decision 104), with the gate/turbo on the line.
  *Done (decision 111, generator 0.22.0): a banked turn may name a bank turbo (`floor`) or
  checkpoint; it replaces the slope straight the line runs along just past the turn's end,
  turned to the bank's tilt (catalog: the area slope's new `bank` group, the tilt read from the
  blocks' bank ends, so a left hairpin takes the `-left` blocks). Fullspeed puts one on about a
  quarter of its banked hairpins. Demo `bank-gate-test` 👤: are the banked checkpoint and turbo
  the right way round, and does the car go through them?*
  *In-game test (user, session 21): both tilts correct; the checkpoint looks good ("maybe one
  block too high in this map", fine if it's on the ideal line — it sits on the bank's first
  slope straight row, where the line runs at the apex). Open 👤: one banked turbo cell (now) or
  a turbo strip across the bank? Flat areas use full-width strips (decision 97, user), real
  full-speed maps mix both → measure in the user's maps how banked turbos are laid (cells per
  bank, across how many rows) before changing it.* *Measured (decision 112): on banks one cell
  across is the most common (20 of 30), a row of 2–6 along the bank as common as a single
  cell, all rows across 9 of 30; the change goes with the flat turbos in 8.18. In-game replay
  of the demo: 18.81 s = the model's 18.79 s.*
- [x] **8.16 Going down while turning** (from 8.9): a sideways slope on a straight step needs
  ~20+ cells at speed (the slope end is a crest unless crossed at a very flat angle), so
  full-speed tracks still hardly descend. Real maps descend while turning. Idea: the bank's
  rows-over-a-turn model (decision 110) with a slope end and a lower floor beyond, laid where
  an S-bend's two turns meet (the line crosses the slope end almost along it there). Needs the
  area's levels to change inside a turn.
  User, session 21 (in-game test of `banked-area-test`): at that speed the sideways descent
  (2 levels over 18 cells) is **way too big**, and the area in general **way too wide** — most
  of it isn't needed (the band + shoulder + slope rows + shoulder + a second band as wide).
  So: shorter, narrower descents; the lower band only as wide as the line needs. The banked
  hairpin (size 7, 3 rows, ~2 cells wide) was "a bit too big, but that might be alright".
  *Done (decision 113, generator 0.23.0). Measured in the user's maps and replays: fast runs
  (400–640 km/h) cross a descent's slope end 1–21° off along it (median 12°) while turning
  (radius ~15–110 cells), and stay on the floor. A turn may now slope:
  `{"right": 22, "slope": "down", "rows": 3}` lays the rows along the heading the turn starts
  with, right beside the band, and the area goes on 4 levels lower (`"up"`: the same turn driven
  backwards). No shoulders and no second band: the floor beyond the rows is only the band the
  line needs. The faster the car, the wider the turn (the crest angle shrinks with the radius);
  the generator sizes it for that. Rows are still a rectangle (unused cells where the turn
  starts); following the curve needs the slope's diagonal borders → 8.19.
  Demo `sloped-turn-test` 👤: does the descent drive right at ~450 km/h (the car should stay on
  the floor over the top edge), do the walls close (the top row's end at the flat border)?*
  *In-game test (user, session 22): full throttle at a slight enough angle stays grounded; all
  walls closed. Still on the large side (the user can turn much tighter than the turn is) but
  "fine for now"; the only artifact: where the slope start row ends, the wall isn't the
  diagonal downward piece (→ 8.19).*
- [x] **8.17 Corner walls of a bank** (user, session 21 in-game test of `banked-area-test`:
  "the banked turn is missing corner wall pieces"). Decision 110 leaves the two cells beside
  the top wall's ends empty (mostly empty in the user's maps) and doesn't use the slope's
  diagonal/corner border pieces real banks also use. Measure in the user's maps what stands
  at a bank's corners (beside the top wall's ends and the side borders' tops), then place it.
  Candidates seen in the user's maps (session 21 dump): `CircuitBorderSlopeCornerIn/Out`
  (`Left/Right` × `Top/Bottom`, 65–81 each), `CircuitBorderSlopeDiagIn/Out…` (98–216 each),
  `CircuitBorderSlopeStraightBottom` (445) — none in the catalog yet.
  **Done** (session 23, decision 114): `CircuitBorderSlopeDiagOutLeft/RightTop` beside the top
  wall's ends (17 of 24 matching banks). In-game check 👤 done (session 24, `bank-gate-test`):
  "the corners are there, works as expected".
- [x] **8.19 Sloped turns that follow the curve** (from 8.16): real descents are often not
  rectangles (64 of 177): the rows get shorter along the car's curve, the staircase edge closed
  with `CircuitBorderSlopeDiagIn/Out…` (not in the catalog yet, like 8.17's corners). Measure
  which diagonal/corner piece stands where, add them to the catalog, then trim the rows to the
  band. Do with or after 8.17. User, session 22: at the slope start row's end the wall should be
  the diagonal downward piece. Also: the turn is sized conservatively (the user turns much tighter
  in-game); revisit the crest sizing (`CrestFit`) once rows follow the curve.
  *Done (session 24, decision 115, generator 0.24.0). Measured in the user's maps: stepped slope
  rows are closed with 16 step pieces (diagonal and square inner/outer corners, Top/Bottom,
  Left/Right; the bottom wall `StraightBottom`); all added to the catalog (the slope's
  `border.steps`), including `CircuitSlopeCornerInLeftBottom`, the game's name for the missing
  `CircuitBorderSlopeCornerOutLeftBottom`. Each row of a sloped turn now reaches only as far as
  the band does in it; the steps get the pieces real maps use. Only slope straights take the
  diagonal/corner pieces (as in the user's maps); a slope start or end row keeps its side border.
  Crest sizing not revisited (→ 8.21).
  In-game test 1 (session 24): open edges under the slope end row / over the slope start row
  ("drops into nowhere") → fixed, walls on every open edge. **Open 👤**: at the top row's start
  the user wants the slope's own sloping side border instead of the flat curved corner; with the
  band running on beside that cell it would leave the floor open (validator refuses it). Options
  asked: keep the flat corner (as the one real walled example), or run the top row back along the
  approach to the area's start so the floor ends where the row ends (as walled real maps do).
  In-game test 2 (session 24, user): most open areas closed and correct, but **still not
  finished**: gaps remain where a slope row starts (from flat) or ends at a step — there seems to
  be no wall piece for "slope start/end row end that is also a corner" (a slope start or end row
  whose end cell also has to close a step to the neighbouring row). **Next session**: look at
  real (walled!) map examples again for exactly these cells (the end cells of slope start/end
  rows next to a longer or shorter row, and the top row's start beside the flat approach), and
  either use the piece real maps use there or avoid the situation entirely (e.g. keep slope
  start/end rows flush with their neighbour row, stepping only between straights; or run the top
  row back to the area's start). Count only fields that have walls. The user will test again.*
  *Finished (session 25, decision 116, generator 0.25.0; the user: "do what's done most
  frequently"). Walled real maps: a slope start row shorter than the row above gets that row's
  bottom wall over its end cell (18 of 25; a diagonal outer corner past it), no side border; a top
  row is never shorter than the row below (0 of 56), so it now reaches as far on; and the floor
  beside a top row mostly ends where the row ends (162 vs 62), so the top row runs back beside the
  floor before the turn (to the area's start in the demos) and ends in its own sloping side border
  — the user's wish; the flat corner stays only where something is in the way. Demo
  `stepped-slope-test` rebuilt 👤: in-game re-check (no gaps at the row ends? the side border at
  the top row's start?).*
- [x] **8.20 Curved slope border pieces** (from 8.19; user, session 24: "the 8.x/9.x PR adds all
  drivable blocks, including all the wall pieces"): `CircuitBorderSlopeGTCurve2In/Out`
  (`Left/Right` × `Top/Bottom`, 8 pieces, 4–42 placements each) are still pending in the
  coverage file. They round off the steps of slope rows along a curve (2-cell pieces). Measure
  where they stand (as decision 115), add them, and use them where a step allows (likely instead
  of a square corner pair). The flat `CircuitBorderDiagOut` and `CircuitBorderGTCurve2–4Out`
  belong to 8.10.
  *Done (session 25, decision 117): all 8 in the catalog (the slope border's `curves`); only the
  inner Bottom ones are laid, where a straight row is 2+ shorter than the row above and flush with
  the row below (real maps: curve ~68 vs square 32); inner Top and outer ones lose to the square /
  diagonal pieces in their places and are not laid. Occurs only in tight descents (no demo).*
  *Session 26 (decision 119): over a slope start the curved piece clashes in-game; that was the
  only place it fit, so it is no longer laid → task 9.16.*
- [x] **8.22 Gap at the slope start row's end** (user, session 25 in-game test of
  `stepped-slope-test`; first guessed to be at the top row's far end, the user clarified in
  session 26 with the map: the lower level, where the slope start row ends at the south end).
  *Done (session 26, decision 118, generator 0.26.0): the slope start row was shorter than the
  straight above it, whose bottom wall ran on past it, so the ramp's side stayed open (the game
  has no piece for that corner). Real walled maps have that row flush with the row above 192
  times, shorter 59: the bottom row now reaches as far back as the row above, ends in its side
  border, and the floor in front runs to its end. In-game test 2 (user): the 8.20 curved piece
  that then appeared clashed with the slope start; the user's hand fix (square corner, bottom wall,
  the start's side border) is now the rule (decision 119, generator 0.27.0); the rebuilt demo
  matches the user's map exactly; the user considers it done. The curved pieces are never laid
  now → task 9.16.*
- [x] **8.21 Tighter sloped turns** (from 8.16/8.19; user, session 22: "I can turn much
  tighter in-game"): revisit `CrestFit` (the turn sized so the slope end, half a cell beside
  the line, is crossed at arrival speed + 60 km/h without lifting the car) against the replays'
  fast descents (radius 15–110 cells, median ~41) now that the rows follow the curve.
  *Done (session 28, decision 121, generator 0.28.0): replays confirm the physics (the car lifts
  once its speed across the slope end passes ~29 m/s). Tighter now because the car starts the
  turn a quarter cell from the edge (user: "go with b"): the demo is size 16 at ~450 km/h (was
  22); the generator sizes turns exactly as the validator judges them (it proposed refused ones).
  In-game check (user, session 28): "looks really good"; the long top row beside the run-up is
  noted under "Later".*
- [x] **8.18 Turbos laid like real maps** (user, session 21: "real full speed maps kind of have
  a mix of both"; measured in decision 112). Decision 97 always lays a flat turbo as a one-row
  strip across the whole area; real fast maps (surfaces ≥ 2 wide): one cell across 49 %, full
  width 32 %, partial 19 %; along the driving direction 1 row 55 %, 2–5 rows most of the rest.
  Width matters (2 wide: half single, half full; 3+ wide: mostly single). On banks (8.15, one
  cell now): single cell most common, rows of 2–6 along the bank as common, all rows across
  sometimes. Let the spec and generator lay all three (single cell on the line, partial, full
  width) and 1–5 rows deep, weighted as measured. A single cell must sit on the line (drivers
  miss real single turbos in 41 % of passes; ours are placed where the model drives).
  *Done for flat areas (decision 122, generator 0.29.0; banks → 8.24). User, session 29: find a
  rule, not just percentages. Found: the pattern follows how far the line sweeps across the
  surface over the turbo (keeps its lane → mostly single; cuts across → wide), a 2-wide surface
  driven on its seam gets a full strip, and a single cell sits on the line (outside of the next
  turn 2:1). Our line keeps its lane on straights, so the generator uses the in-lane weights by
  width; rows 1–5 by pattern. Spec: `"across": n` on a floor step; each row restarts the turbo. In-game verdict
  (user, session 30): "good for what was worked on".*
- [x] **8.24 Banked turbos laid like real maps** (from 8.18, decision 112): on banks a single
  cell is most common (8.15 lays that), a row of 2–6 cells along the bank row about as common,
  all rows across sometimes. Let a banked turn's `floor` cover more cells along its row / all
  rows; weigh as measured (30 patches). Check first whether the line's sweep across the rows
  explains it, as on the flat (decision 122).
  *Done (decision 123, generator 0.30.0). The sweep doesn't explain it (all-rows patches are
  driven almost along the row); the number of slope straights does: 2 → half one row, half all
  rows; 3+ → mostly one row. Spec: `"along": k` (1–6) and `"across": n` on a banked turbo.
  Fullspeed test seeds now 28 and 6. Demo `bank-turbo-shapes-test` (hand-made from 8.15's): 3
  cells along the first bank's row, both rows on the second. In-game (user): the turbos sit higher
  than they would drive (→ Later, with drift).*
- [x] **8.11 Wall gap where an area meets a wider slope** (user, session 13 in-game test of
  `sloped-area-test`): at the transition into the first downward slope (piece 4: the 2-wide
  area's exit into the 3-wide slope's top row) a wall section is missing, so the car could
  drive off there. Likely the seam logic (decision 96) closes end rows only against flat
  floor: the slope's overhanging top row cell gets no wall at the joint. Find the exact cell
  (render the built map around it), fix, add a test that no floor cell edge is left open.
  *Done (decision 103): the area was one cell off the slope, its floor ran into the end of
  the slope's side wall. New error `geometry.open-edge` (validator + generator 0.15.0); demo
  re-aligned (piece 4 without shift); test that built area floor has no open side.
  In-game re-test pending.*
- [x] **8.12 Downhill slopes are entered sideways while turning, not straight on** (user,
  session 13): driving straight onto the downward slope the car flies a long way; in real
  maps the transition pieces are taken sideways while turning, so the car never takes off.
  Needs: (a) the physics must see that take-off (the demo track validated with no warning:
  the crest at the slope's top is too gentle in the model at ~370 km/h); (b) a layout where
  a turn leads onto the slope (a slope turn / the slope rows entered from the side, cf. the
  banked transitions of 8.9) — measure in the user's maps how full-speed tracks go down a
  slope (which pieces, entered from which side). Until then down slopes straight on at
  high speed should be refused by the physics.
  *Done (decision 105): (a) the model did see the flight (156 m, 21 m high in the demo) but
  no rule judged it; new error `physics.area-takeoff`: no flight may take off inside an area.
  Replays: real full-speed maps cross slope ends sideways (239 of 332 passes, hops ≤ 0.7 m);
  straight on at 270–350 km/h they fly 94–141 m. (b) the sideways layout moved to 8.9.
  Until then full-speed areas practically lay no down slopes (the crest takes off from
  ~130 km/h). In-game check 👤 of the next demo.*
- [x] **8.13 `platform-to-road` launches the car** (user, session 16, in-game test of
  `area-checkpoint-test`: "it always does, it's like a 30 cm height difference between the
  surfaces"): driving from the platform onto the road over `StadiumPlatformToRoad` the car
  jumps, at full speed at least. The physics doesn't see it (the joint is flat in the model).
  Measure the step and the jumps in the replays first (car height over the block, how far
  and at which speeds it flies), then let the physics flag it (e.g. a flight at a small step
  down, so nothing tight follows) — only as a rule if the measurements show it matters.
  *Done (decision 105): physics block field `launch` = 0.057 (rise per metre) on
  `platform-to-road`, fitted on 91 replay flights (at ≥ 250 km/h nearly every run flies:
  ~50 m at 400 km/h, ~130 m at 550); only leaving through the road end. No rule of its own:
  the landing / gate rules judge the flight (all three area demos now fail `physics.landing`:
  their last platform-to-road hops 43 m over the GT curve behind it).*
- [x] **8.14 A launch must land with room to brake for what follows** (user, session 17,
  replay of `launch-test` = fullspeed seed 2, 48.4 s driven vs 30.7 s modelled: "I still had
  to brake hard before the platform-to-road transitions"). The replay: 543 → 400 km/h braking
  before piece 10, then ~0.5 s / ~55 m in the air (the model's launch says 58 m at 400: the
  launch itself is right), landing in the 4x3 diagonal (piece 12) and hitting its wall
  despite braking (330 → 196 km/h: the wall, user). The model flies at 464, lands *inside* the diagonal and brakes there to its
  limit 288: (a) the landing rule only protects curves, not diagonals or any other piece
  whose speed limit is below the landing speed: a flight must land with enough road to
  brake down to the next limit (plus the landing clearance), and the backward pass must not
  assume braking in the air; (b) check the diagonal's limit (288) against the replays (this run's 196 was a wall hit,
  not the limit). Result: nothing that needs braking right after
  a launch, so platform-to-road can be taken at full speed.
  *Done (session 19, decision 108): the model no longer brakes before or in a launching block
  (no driver in 102 replay passes did) nor in the air (it brakes before a crest instead);
  new rule `physics.landing-speed` (a flight must not pass over or land on road it can't
  drive that fast, and must land with room to brake for what follows); diagonals count like
  curves for landings. (b) the diagonal's own limit (~413 km/h at a 4x3's bend) fits the
  replays (464–480 km/h); the 268/288 was the GT curve after it. Fullspeed: `maxTransitions`
  4 with the new `lastIntoFinish` (the last time off the platform launches into the finish,
  user's idea); generator 0.19.0, 12 of seeds 0–23. Demo `launch-finish-test` (seed 18).
  **In-game (user): "it actually works"**: the launch at ~400 km/h (piece 4) carries the car
  in one jump over the slopes and lands it clean right on the turbo (piece 12), "works super
  well". The user's replay (session 19) shows it is really two jumps 0.4 s apart, as the
  model has them: the platform-to-road hop at 403 km/h (~75 m, ~1.7 m high; model 49 m,
  0.9 m) lands at the foot of the slope up, the slope throws the car off its crest (still
  rising at 24 m/s there) ~185 m onto the turbo (model 211 m, landing on the turbo too). No
  deeper model issue; the hop is a bit short in the model (launch grade 0.057 is the replay
  median). The finish
  launch "feels nice, maybe a bit dragged out with not much happening". Both wallrides are
  "impossible" at the speed the car arrives (340 / 308 km/h) → 10.1 (prefab work).*
- [x] **7.9 The road before a banked corner gets a flat-road speed limit** (found in 8.14;
  user, session 20: check it, part of the 8.x/9.x PR): the racing line is smoothed, so a banked
  corner's bend starts on the piece before it, where the flat grip formula applies instead
  of the corner's measured top speed (e.g. 154 km/h on the slope before
  `tilt-corner-down-right`, whose own limit is 375). The model then brakes hard for nothing
  (min-speed-test: 140 km/h before the tilt corners at pieces 13 and 25). A fix tried in 8.14
  (use the neighbour's measured speed within the smoothing's reach) changed min-speed-test
  from 60.4 to 55.7 s: check against the user's replays of banked corners before adopting it.
  *Done (decision 109, generator 0.20.0): in the replays drivers are as fast on the block
  before a banked corner as in it (median difference −13 to +4 km/h per corner type, 12
  types, 215 passes; braking there in 9 of them). Plain road whose racing line bends within
  the smoothing's reach (96 m) of a curve now takes that curve's measured top speed when it
  has one. The car then sometimes flies off a crest faster: the driver who can't brake in the
  air now also allows for the speed a drop adds. min-speed-test 63.0 → 56.3 s, one new error:
  a flight off a tilt transition (piece 72, 331 km/h) over the GT5 behind it (tilt
  transitions throw most cars in the replays: 2+ airborne samples in 60–70 % of fast passes).*
- [x] **8.10 Smoother border walls on turns** (user, session 13: "smoother is always better";
  session 27: make every non-straight edge piece appear). *Done (decision 120): measured in the
  user's maps; the diagonal pair (`CircuitBorderDiagIn/Out`) along 45° stair steps, the GT curves
  (`CircuitBorderGTCurve2–4 In/Out`) wherever the floor has the shape real maps use them in,
  largest first. The 4 outer pieces are in the catalog (coverage pending 31 → 27). Every flat
  border piece stands in `testdata/specs/border-walls-test.spec.json`. In-game (user, session 27):
  "looks good", done.*
- Seen in 8.2: fullspeed loops mostly come right after the start (before the speed floor
  applies), at 60–80 km/h. *Fixed by 9.8 (loops need ~306 km/h); now loops are never
  generated (10.3).*

## Phase 9 — More blocks (session 9)

The catalog had 13 road blocks; the game has ~300. Each new block needs its shape (game
data), how it is used (the user's maps and replays) and, if it launches or boosts the car,
physics data. Decisions 83–91.

- [x] **9.1 Block usage report.** `survey --maps … --replays … -o data/raw/stadium-survey.json`
  (decision 83): per block how often it is placed and driven, measured road ends (surface
  height, grade, direction), clip pairs, smart-road variants. The 321 Stadium replays
  bring their own maps (386 distinct maps in all).
- [x] **9.2 Plain road family:** T junction, crossing, diagonals (flat, sloped), Y
  junctions (split per branch), stretch, holes, sloped/banked checkpoints, free wheel;
  bumps and ramps are in the catalog with weight 0 (not modelled). Catalog generated by
  `scripts/stadium-catalog.py` (decision 87), block weights from real usage (decision 85).
- [x] **9.3 Turbo road** (+ physics, decision 89): road, sloped, banked, roulette, dirt,
  platform turbos; measured boost curve; free wheel (engine off until a checkpoint, user).
- [x] **9.4 Tilted road, dirt road, platform** — banked road (Left/Right clip pairs,
  decision 84; measured curve speeds, decision 90), dirt, high dirt, hillside dirt and
  their transitions; platform surface as our own connector type `platform-surface`
  (decision 87); per-surface road height and slope grade (decision 88).
  Importer: breadth-first, and `import --replay` follows a real run (decision 86).
- [x] **9.4b Real-map check.** 13 of 321 replays import fully, 10 validate
  (simulated vs driven, e.g. TrackMaster's 014 23.7/23.6 s, C01 30.6/28.7 s; the others stop
  where the car leaves the block chain: wallrides, terrain, tubes, ring checkpoints). Fixed: diagonals counted as curves (hazards) in the physics. Open: the
  model is too slow through zig-zags of banked 1 × 1 corners (C10), the safe side.
- [x] **9.5 Ramps / jumps** (needs gaps in specs, Phase 6's "cells kept empty").
  User (session 10): there must be **disconnected jumps** — over nothing, with no track
  connection between takeoff and landing — that work.
  Proposal: jumps as prefabs copied from real maps (ramp + landing), since
  replays show which ramp/landing pairs work at which speed.
  *Done (decision 124, generator 0.31.0; user, session 31: no jump prefabs yet, the generator
  just allows jumps, with the ramp blocks, and without them; clean landings; as rare as real
  maps, per track type). A piece straight ahead of an exit but not touching it is jumped to;
  ramps (2 road, 3 platform) have a lip into the air. The physics wants the road after the gap
  reached at 90 % of the takeoff speed, a landing of 10° at most (the user's clean landings, p90)
  and free air (`physics.jump-short`, `jump-landing`, `jump-blocked`). Track types: `gaps` per
  1000 cells (fullspeed 1.8, tech 2.3, dirt 0.3), ramps weight 1. Jump prefabs from real maps:
  later (10.2). In-game check (user, session 31, `jump-test`): "surprisingly smooth"; the first
  jump (big platform ramp onto the road) works flawlessly; the second (low road ramp onto a
  platform area) flew straight into the area's border wall. Fixed in session 32 (decision 125):
  that wall was the row the builder closes in front of an area's entry when nothing joins
  there; where a car jumps into or out of an area, the cell it crosses in that row and its two
  neighbours now stay open (the rest stays walled), and `physics.jump-blocked`
  sees every area border wall anywhere on a jump's flight (generator too). `jump-test` is
  unchanged as a spec (seed 2 still gives it); rebuilt as demo.Challenge.Gbx for a re-test.
  Car height not added (walls fill whole cells; see decision 125).*
- [x] **9.6 👤 In-game test** of generated tracks with the new families (demo.Challenge.Gbx).
  `testdata/specs/phase9-test.spec.json` = generate seed 66, 60 s ("Random 66", 76 pieces;
  the built map is kept as `testdata/maps/phase9-test.Challenge.Gbx`, a negative example
  for 9.8). *User: "looks much more impressive than before"; quirks: a T junction in an
  otherwise straight road (alright). Real problems: the car is too slow for the first
  wallride and gets stuck; a turbo followed by an immediate right turn needs so much
  braking that the loop after it can't be made.*
- [x] **9.8 Loops and wallrides need their entry speed.** The physics has
  `minEntrySpeed` but no value for loops or wallrides, so the generator places them after
  slow sections (see 9.6). Measure the entry speeds of loops and wallrides in the replays
  (the survey data has the crossings; e.g. the lowest speeds that still made it), put them
  in the physics table, and re-check `phase9-test` (it must then fail at the first
  wallride and the loop). The prefabs themselves are a later phase (user).
  *Done (decision 91): loop 312 km/h, wallride 275 km/h (slowest replay runs that made
  it), + 10 % margin; a prefab is judged on its entry block. `phase9-test` now fails at
  pieces 1 and 35 (and narrowly at 23, 293 vs 302 km/h). Generator 0.7.0: only ~1 in 4
  tracks still gets a loop/wallride. In-game check (user, `testdata/specs/min-speed-test.spec.json`,
  seed 27): "drivable now … nothing I couldn't take for speed reasons". New problems → 9.9, 9.10.*
- [x] **9.9 Turbo right before a tight turn.** In `min-speed-test` the car hits a turbo
  (piece 4) at 190 km/h and the next piece is a 1 × 1 corner (piece 5); the user hit the
  wall even while braking. The model has the car brake on the turbo from 190 to 143 and
  take the corner at 104 km/h, i.e. it lets braking cancel the boost. Same pattern as the
  turbo → right turn in 9.6. Check in the replays what braking on a turbo really does
  (boost keeps pushing while braking?) and fix the model so such a track fails.
  *User's replay of it (Random 27, not in the repo): full brake from 185 km/h right on
  the turbo, yet the car sped up to 201 km/h over the next 0.8 s; only then did it slow
  down. So the boost beats full braking; the model must not brake during a boost.*
  *Done (decision 126), from the user's turbo test replay (gas / idle / brake on a turbo):
  braking and boost add up (−18 m/s² braking on a turbo at 285 km/h, −54 without it). The
  driver doesn't brake before a turbo for what lies after it; where the boost keeps the car
  too fast, a curve is judged without the 10 % margin, and a prefab (wallride) not at all
  (its limit is a flat-curve guess; → 10.1). `min-speed-test` now fails at pieces 5/6
  (193 km/h into a corner good for 115) and 58 (roulette → corner). Generated tracks are
  unchanged for the test seeds (fullspeed seed 2 still gives `jump-test`).*
- [x] **9.10 Junctions with a dead-end branch.** A T or Y junction used as a plain road
  piece leaves one branch leading nowhere; the user doesn't know which way to go
  (`min-speed-test`: Y at piece 7, T at 41, 45, 53; 9.6 already had one, then accepted).
  User (session 34): stop generating junctions (T, Y and crossings taken straight) until
  they are supported → weight 0 (decision 127).
- [x] **9.13 Tilted and sloped platform pieces** (user, session 11: must-have for this
  PR). About a third of full-speed driving time is on platform blocks the catalog lacks:
  platform turbos up/down/left/right, banked and sloped platform checkpoints,
  `PlatformSlope2Straight`, `PlatformBiSlope2End`, `CircuitLoopStart`, `PlatformLoopEnd`,
  `PlatformRoad`, `PlatformGTCurve3Wall1/2/4`, `PlatformWallPub2`, `PlatformWall1/2/4`,
  and 36 of 42 circuit border pieces (the sloped ones). Needs a way to describe a tilted
  platform surface (today only the flat `platform-surface`).
  *Session 12, part 1 done (decision 99): turbos and checkpoints up/down/left/right of both
  platform sets; banked platform = a platform slope driven across (connector pair
  `platform-bank-left/right`, checked against the user's maps), its straight and four
  turns off the slope; generator 0.13.0. Not yet in fullspeed (necks → 8.8). In-game
  test 👤 done: tilt and checkpoints right; the test map lacked slope start/end pieces
  between flat and slope ("bumpy, a no go"; fixed, re-test: "drives well"). Rough joints
  are now an error (decision 100). Left: quarter pipes / walls (→ 10.1), sloped borders (→ 8.8), the thin set's
  `PlatformSlope2Straight`/`BiSlope2End`/`PlatformToRoad`, `PlatformRoad` (→ 10.4),
  `CircuitHole`, slope corners, `CircuitLoopStart`/`PlatformLoopEnd`.*
  *Session 36, **done (decision 129)**: thin slopes `platform-slope-straight`/`-end` (a road end may
  now sit on the cell beneath the block); quarter pipes and walls (`CircuitLoopStart`,
  `PlatformLoopEnd`, `PlatformWall1`, `WallPub2`, `WallBorder`, `GTCurve3Wall1/2/4`) catalogued without
  road ends for the prefabs (10.1), weight 0 (user: never generated). User: `CircuitHole` never (excluded),
  `PlatformToRoad` only in prefabs (→ 10.1). Generator 0.32.0 (joint fix).
  Then (decision 130, user): the whole thin platform set is knowingly left out of generation (it
  drives like the thick set; checkpoints and `platform-to-road` kept); `PlatformRoad` excluded.*
- [x] **9.16 Make the curved slope step pieces work** (user, session 26: "those blocks clearly
  can be used somewhere"; do near the end of the 8.x/9.x PR, before 9.14's final check).
  `CircuitBorderSlopeGTCurve2In/Out` (`Left/Right` × `Top/Bottom`, 8 pieces) are in the catalog
  (decision 117) but never laid: the only step they fitted was over the slope start, where the
  in-game test showed a clash (decision 119), and 2,820 layouts with 4–6 rows have no other spot.
  Look again at where real maps use them (27 of 31 inner Bottom ones over slope straights; Top
  and Out ones beside the diagonal/square pieces), after 8.21 (tighter sloped turns) has changed
  the row shapes; find layouts (or a layout change) that give them a place, lay them, and have
  the user check one in-game.
  *Session 37 (decision 131): the inner pieces (Top and Bottom) are laid between three straights;
  the flush row is stretched to make room (user's choice). Turns of 5+ rows only. The outer pieces
  too, at a 1-cell step beside a walled one (not in 1-cell staircases, where real maps use the
  diagonal pairs ~20× as often). User's in-game checks of two showroom maps: "every occurrence
  used them as intended"; outer pieces "correct like this".*
- [x] **9.17 Ring checkpoints and bumps** (split off 9.5 in session 31: not jumps).
  `StadiumCheckpointRingV` (a checkpoint ring in the air, 680 placements, driven through in 89
  replays), `StadiumCheckpointRingHRoad` (tube road), `StadiumCircuitBumpUp`/`BumpUp2` (platform
  bumps) are still pending in `Stadium.coverage.json`; the road bumps are catalogued with weight 0.
  Needs: how a ring is passed (in the air, after a jump?) and how bumps throw the car (replays).
  *Session 38 (decision 132): the vertical ring (`checkpoint-ring`) is a piece on a jump's flight,
  jumped to and from; the physics checks the flight passes its opening (`physics.jump-ring`);
  track types' `rings` = 10 % of jumps try one (generator 0.34.0). Only jumps from 2+ levels up can
  get one (no air-only block on the ground). Tube-road ring → 10.4 (user: prefabs only). Bumps
  measured with the user's bump-test replay → 9.21 (user: rings first, then bumps). In-game test of
  `ring-test` (jump-test with a ring on each jump), user: "jump checkpoints work as expected".*
- [x] **9.21 Bumps** (from 9.17, user, session 38: "keep their occurrences similar to how they occur
  in real maps"). Measured (decision 132): street bumps (`road-bump`, `-slope`, `-tilt`, catalogued,
  weight 0) are one smooth dip ~1.83 m deep across the cell, the same both ways; the user: "the
  exact same apart from their tilt / banking", the slope one "the same, just sloped". Platform
  `CircuitBumpUp` a round hump ~2.0 m high across its cell, `CircuitBumpUp2` ~1.37 m high, ~32 m
  long, centred between its 2 cells, both flush with the floor (still pending in the coverage list;
  the user: "may be trickier to model due to them being weird round bumps"). Plan: a height profile
  per block along its line (physics table), so the existing crest flights judge the hops (a 2 m hump
  throws the car from ~90 km/h, the replay hopped at 100); street bumps as road pieces, platform
  bumps as area floor strips; weights from real maps' use. Data: decision 132 keeps the height
  profiles from the user's `Bump test` replay (session 38; the replay itself was a session upload,
  not in the data repo) and the real-map numbers; the test map's road part is
  `testdata/specs/bump-test.spec.json` (the platform bumps were swapped into its area by hand, see
  decision 132).
  *Done, session 39 (decision 133): street bumps dip 1.83 m (physics `dip`, a cosine across the
  block), the crest flights judge the hop; catalog weights from the survey (2/3/1): untyped tracks
  only (tech at weight 1 gave ~2 bumps per track, ~40× real maps; the track types need finer
  weights first); generator 0.35.0. The sloped bump is a slope straight (both ends sloped,
  user), generator 0.36.0. User: platform bumps are decoration / "do not drive
  here" blocks in real maps → never generated (excluded, reason `user`). Checked against the
  user's slow and fast replays of a bump map (session 39): dip shape within ~0.25 m, hops close
  (decision 133). 👤 Demo map (untyped seed 2 at 0.35.0: bump before a checkpoint) not driven yet.*
- [x] **9.19 Replay of `jump-test` vs the model** (user, session 32: "better to catch jump
  calculation errors now"). The user's run: 28.94 s (model 30.46 s). Jumps, the model run at the
  replay's own takeoff speed:
  - Low road ramp at 514 km/h: replay 276 m from the lip, 2.02 s, peak 8.3 m above the landing
    platform, lands at 8.2°, 514 → 475 km/h in the air. Model: 308 m (+12 %), ~2.2 s, peak
    9.7 m, 8.8°, 514 → 501 km/h.
  - Big platform ramp at 409 km/h: both leave the ramp about a third of the way up it
    (x ≈ 10.8); replay ~93 m, 0.83 s; model 108 m (+16 %), ~0.95 s, lands 6.3°.
  - Why: no air drag in flights (decision 76: "the longest flight"); the replay loses ~6 m/s²
    horizontally at 500 km/h (~3.3 at 410), i.e. about v² × 0.0003/m. Gravity in these flights
    ~25 m/s² from the positions (table: 24). Together that explains most of jump 2; jump 1
    keeps ~9 % unexplained (takeoff/landing heights?).
  - Safe as is: `jump-short` wants the gap cleared at 90 % of the takeoff speed (~81 % of the
    distance), which covers a 12–16 % overshoot; landings come out slightly steeper than real
    (stricter). Longer flights are the careful side for landings before curves, not for walls
    or for how far the car really gets.
  - Not jumps, but seen: the GT5 curve (piece 9) — model brakes to its 391 km/h limit, the user
    went 441 → 492 km/h through it; the banked area (piece 14) — model reaches 644 km/h
    (limit 645), the user 475 → 493 km/h.
  *User, session 32: air resistance "should 100 % be a thing, but not in the 8.x/9.x PR" → under Later
  ("Air resistance in flights"). Gravity is modelled already (24 m/s², decision 71); the ~25 seen
  here gets re-measured with it. User on the other two: piece 9 (GT5 curve) was flat out → Later
  ("GT5 road curve too slow"); piece 14 was their own driving, not a model error.*
- [x] **9.7 Docs:** README (survey, import --replay, new blocks), catalog-format.md
  (connectorPairs, weight, survey source, platform-surface), physics-format.md (surfaces,
  turbo, freeWheel, maxSpeed), prefab-format.md (weight).
- [x] **9.22 Banked roulette turbos** (user, session 40, from a showroom map of the blocks not yet
  generated): `StadiumRoadMainTurboRouletteLeft`/`Right`, in none of the user's maps. Catalogued like
  the banked turbos (same cells and clips; driving direction from them, catalog-script option
  `directionFrom`), physics turbo 1.1 like the flat roulette, weight 1 (the flat roulette/turbo
  ratio would round to 0). Generator 0.37.0. Decision 134.
  *Session 40, same map (decision 135): multilap start, grass checkpoint → Later; wavy dirt and the
  dirt-terrain road transition only work on dirt terrain → Later, "Dirt track generation".*
- [x] **9.14 Every block in the user's maps is covered** (user, session 11: final check of
  the 8.x/9.x PR). Every Stadium block in the survey (the user's maps) is either in the catalog
  or listed as excluded with a reason (decoration, water, not drivable, …); a test fails
  on any block that is neither. *Session 11: the check exists
  (`data/catalog/Stadium.coverage.json`, test `EveryBlockInTheUsersMaps_IsCatalogued_…`,
  decision 98): 146 blocks catalogued, 73 excluded (decoration 49, support 12, terrain 11,
  multilap 1), **74 pending** (9.13: 60, 9.5: 7, 9.15: 7). Session 12: 157 catalogued,
  63 pending (9.13: 49). Done when pending is empty (then
  the test should forbid pending entries).*
  *Session 35 (user): the last task of the 8.x/9.x PR. The tubes (now 10.4) stay pending past the 8.x/9.x PR,
  so "pending is empty" can't hold at the end; decide then how the test treats blocks moved to
  a later task (ask the user).*
  *Session 40 (user): blocks the user explicitly excluded are exempt, and more will join them this
  session: some blocks can't reasonably be placed by the generator the way the game expects them
  to be used. Showroom sweep (decision 136): every block of the game data is now either generated
  or reviewed by the user as rightly not generated; nothing was on the list by accident.*
  *Done, session 40 (decision 137). User: no separate test for deferred blocks is needed, "as long
  as every block is noted as added / not added and with a reason". Every block of the game data
  (not only the user's maps) is now accounted for: in the catalog, whose weight-0 blocks say why in
  their description ("Not generated: …" or "only placed as part of the … prefab"), or in
  `Stadium.coverage.json`: excluded with a reason (new reason `no-model`: the pylon and the clip
  pieces; `StadiumFabricStraight1x1Air` decoration), pending with a task (tubes 10.4,
  `PlatformToRoad` 10.1), and the smart road variants the catalog leaves out (`unusedVariants`:
  variants 0 and 1 of plain, dirt and high dirt road, for grass-driven routes). The test
  (`EveryBlockOfTheGame_IsCatalogued_Excluded_OrPending`) checks all of it. **The 8.x/9.x PR scope
  is complete.***
- Later (new phase, user: mostly for the AI mode): decorations — signs, pillars
  (platform border walls: 8.6); the generator can't place them smartly yet.

## Phase 10 — Dynamic prefabs (user, after the fullspeed wallride test)

> The prefab system is "kind of clunky": prefabs are hard-copied, static layouts. The
> wallride's quarter-pipe run-up and exit are too short, and there is no way to make them
> longer without a new hand-built layout per case.

- [x] **10.1 📝👤 Dynamic prefabs.** *Doc approved (session 42): `docs/dynamic-prefabs.md`,
  waiting for the user's review. It maps every common kind of element in the user's
  453 Stadium maps and replays (wall U-turns, quarter pipes, pipe to pipe with gaps /
  rings / tubes, loops, tubes, …) and proposes one framework (parts as catalog data, one
  layout rule per kind, stunts as area path steps, measured physics) with one task per kind
  (10.2, 10.5–10.9 below; user: one prefab per session, all in this PR).
  Reviewed (session 42, decision 140): arrangements and driving measured from the replay data
  (no reference maps), typical speed loss, the old wallride removed and remade, a final check
  of all kinds (10.9), stunts as steps on an area's path (option A).* (User, session 9: a wallride from the platform, via
  quarter pipes and a wall, back onto the platform is not a transition; the fixed
  layouts start and end on road.) Let the generator build a prefab from parts as needed
  instead of copying fixed layouts: e.g. for the wallride, several configurations (entry
  and exit quarter-pipe run length, wall radius and height, angle, turn), assembled by
  rules; similar per prefab as needed. Doc first (how a prefab's parts and assembly rules
  are described as data; which reference maps are needed), user reviews, then tasks.
  *From 8.14 (user, session 19): real full-speed maps use wallrides, quarter pipes and similar
  elements a lot to drain speed and turn around tightly; today fullspeed can only turn on
  the platform with ever wider area turns (at 700+ km/h a quarter turn needs ~9 cells), so a
  track can't stay on the platform for 30 s and must leave it for road stretches (decision 108).
  "Being so limited to platform-only curves really isn't good": this is where it gets fixed.
  In-game test of `launch-finish-test` (8.14): both wallrides are impossible when entered
  at 340 / 308 km/h — the fixed wallride layouts have a minimum entry speed but no maximum;
  wallrides need a top entry speed (measure from replays) or layouts built for the speed.
  The last platform stint (6 areas up to 614 km/h into the finish) felt "a bit dragged out
  with not much happening": speed drains and turnarounds on the platform would help there too.*
  *Replay of the 8.18 demo (user, session 30: fullspeed seed 15, both wallrides `angle` 90,
  `turn` left; the user's saved map has exactly the blocks we built; "tried my absolute best").
  Main issue: **the simulation drives a 90° wallride as a flat 90° curve, the car drives a
  U-turn up a wall.** Physics: ~120 m in 1.6 s, capped at 249 km/h, exit 268 km/h. Replay:
  - Line: a counter-turn of ~45° on the ground towards the quarter pipe, a ~180° turn up on the
    wall, then ~45–75° back on the ground to the exit road (full steering lock nearly all the way).
    That is ~270–315° of turning, not 90°: 3.8–4.4 s and roughly twice the distance.
  - Height: the car climbs 5 levels (~37–40 m, almost to the top of the wall) and comes down
    steeply (−30 to −34 m/s vertical at the foot of the quarter pipe); the landing throws that
    away. Lowest speed 157 / 175 km/h (physics 249), out at ~190 / ~180 km/h (physics 268).
  - Entry: the physics expected 340 / 308 km/h; the user came in at 312 / 247, and lifted for
    1.5 s before wallride 1 to be able to make it (the missing top entry speed, above).
  So a dynamic wallride needs its own line (the counter-turns, the U-turn on the wall, climb and
  drop as height) and its speed loss measured from replays, not the curve model (decision 79),
  plus a top entry speed. Longer quarter-pipe run-ups and exits would shorten the counter-turns.*
  *From 9.9 (user, session 33: "wallrides are modelled completely wrongly"): the test that a
  60 s untyped track still gets a wallride (`PrefabsWithAMinimumSpeed_AreStillPlaced`, seed 6)
  was removed, and a turbo's boost that carries the car past a prefab's curve limit is not
  judged (decision 126). With the rework: bring back a wallride test and judge the entry speed
  after a turbo against the wallride's real (measured) top entry speed.*

- [x] **10.2 Stunt parts in the catalog** (proposed in 10.1; was "prefabs from the user's
  maps", user, session 10, which every kind task below now does for its own kind). Done
  (session 42, decision 141): the platform area's `stunt` section (catalog-format.md): the
  circuit quarter pipe, walls 1/2/2/4 high and the loop end stacked on it, curved corners
  1/2/4 high; reader, checks, tests. No generation yet. Measured in the user's maps and
  replays: which way each part faces, and that walls stand directly on the pipe. The
  platform quarter pipe is a road-level part, not an area part.
- [x] **10.5 Wall bay (wallride U-turn / 90°)** (proposed in 10.1, kind 1). Done (session 42,
  decision 142, generator 0.38.0): a turn of a platform area can be **walled** (`"wall"`,
  `"runIn"`, `"runOut"` in the path): its outside a square corner lined with circuit quarter
  pipes carrying a wall, the radius-3 curved corner wall at the corner, exactly as the 342 corners
  of the user's maps; two walled turns the same way make a U-turn. Physics from 76 replay runs: no
  grip limit on the wall, 95 % of the speed kept (the typical run), 399 km/h minimum entry (+10 %).
  Fullspeed lays them (a third of its turning layouts when fast enough, also where a flat turn
  can't be laid at all): 6 of the 7 seeds of 0–15 that find a 30 s track have 1–4. The old fixed
  wallride prefab is removed (kept in `testdata/prefabs/` for the approach-rule tests).
  👤 In-game test: `testdata/specs/wallride-demo.spec.json` (a loop-end corner, a thin-wall
  corner, a U-turn of a Wall4 and an advert-wall corner, 563–632 km/h), sent as `demo.Challenge.Gbx`.
  Not modelled yet: the car's climb up the wall (the line stays flat; timing from the floor's arc,
  a little short), and the U-turn is as tight as the band allows (real ones at 600 km/h are ~9 cells
  across, ours 6–8): the in-game test decides whether bays need to be bigger with speed.
  `dotnet test` now takes ~1 min 45 s (was ~55 s): the fullspeed test seeds (4, 23) are slower to find.
  *Open question: untyped (and tech/dirt) tracks have no areas, so they lost their wallrides with the
  old prefab; a road wallride would need the platform quarter pipe set (road level, decision 141).*
- [x] **10.5b Wallrides, after the first in-game test** (user, session 42: "getting there, but
  still a way to go"; feedback and tools in `docs/handoff/wallrides-10.5.md`). Done (session 43,
  decision 144, generator 0.39.0), measured in the 82 corners of the user's maps with pipes on both sides:
  1. forced: no square of floor; a lane (the band's width) along each pipe row, the corner's inside
     and the diagonal of the lanes' crossing empty, so the lanes only touch at cell corners;
  2. the wall is a height (`"wall": 4`), stacked from the area's walls and corners highest first
     (Wall4 + Wall2 for 6, …); the loop end is no longer a wall;
  3. at least 2 high; fullspeed picks the height as the maps build corners (4 high 62 of 82);
  4. the advert wall is a stunt `sign` (catalog), not a wall: for 10.7.

  Then (session 43, decision 145, generator 0.40.0; user: "option 2, lanes stop early", **provisional**:
  a step in an ongoing process, up to the user's judgement and further elaboration): each lane ends at its last pipe and the whole crossing square is empty, no border, the
  floor running into the air (as in many downloaded maps, user); walled turns need a 2-wide band.
  User (session 43): the U-turn's size "felt okay" (unchanged). Fullspeed: 7 of seeds 0–15 find a
  30 s track, 6 with walled turns (as before).
  👤 In-game test: `testdata/specs/wallride-demo.spec.json` (the same path as before: a corner 6 high,
  a corner 3 high, a U-turn of two 4-high corners), sent as `demo.Challenge.Gbx`. Check that no corner
  can be skipped on the floor (the lanes now stop before the corner square: is that best?), that the stacked walls ride well, and whether the 3-high corner is thick enough.
- [x] **10.5d Wallrides, after the second in-game test** (user, session 43: "definitely an
  improvement! However, still a few things to fix"). **Read `docs/handoff/wallrides-10.5d.md` first**
  (feedback, replay analysis, measurements, proposed order). Done so far, **provisionally**: the corner
  floor (decision 145, lanes stop early, 2-wide bands); the user decides how it evolves (not final).
  Done (session 44, generator 0.41.0):
  1. ✅ walls step down one level per pipe away from the corner to a bare pipe; corners 2–4 high
     (decision 146; user: "Wall tapering looks really good!");
  2. ✅ a smooth 180° wallride, `"uturn": true` (decision 147; user: "this is better"); the generator
     no longer lays the joined U-turn. Demo maps `demos/taper/`, `demos/uturn/` (the U's routing in the
     demo "a bit awkward, but the general design works"). Fullspeed test seeds now **17 and 33** (33 has a
     smooth 180°). Fullspeed 0.41.0, seeds 0–39: 16 find a 30 s track (0.40.0: 21 of 32), 11 with walled
     turns, 2 with a smooth 180°: the longer pipe rows make walled layouts harder to fit. Worth a look
     when the generator gets walled turns right (step 4).
  Steps 3–5 are for another session (user, session 44).
  Done (session 45, generator 0.42.0, decision 148; user: "the wallride shouldn't be circumventable …
  do that right now before step 3"):
  - ✅ no floor, border piece or quarter pipe joins a wallride's entry and exit (checked for every walled
    turn): corner lanes stop one cell earlier, the cell between their ends stays empty; a smooth 180°'s
    lanes are split by border walls back to back (`P#||#P`, as in the user's maps), its band's second
    cell on the turn's side. Demo spec rebuilt the same way (`testdata/specs/wallride-demo.spec.json`,
    still valid; map `demos/no-bypass/demo.Challenge.Gbx`). Fullspeed test seeds now **17 and 29**;
    0.42.0, seeds 0–39: 17 find a 30 s track (0.41.0: 16), 16 with walled turns, 9 with a smooth 180°.
    👤 In-game check of the demo welcome; otherwise it goes with step 5's demo.
  Done (session 46, generator 0.43.0, decision 149):
  3. ✅ the line rides the wall as measured in the replays (31 clean runs): over to the pipes from ~8 cells
     before the curve, 0.04 cells off the wall's face round it (radius 3 about the corner square's inner
     corner; a smooth 180°: two quarters about the middle of the U's end), back in the lane ~9 cells after
     it. The wall run (wallExit, entry speed) is where the car is over the pipes or the wall; the move from
     the lane and back has no grip limit (`LineRides`). Corner path +1.4 % on the replays' (the old line
     was ~13 % short). Demo estimate 14.9 → 18.6 s (map unchanged, no new demo needed). Fullspeed test
     seeds now **2 and 29**; 0.43.0, seeds 0–39: 26 find a 30 s track, all with walled turns, 12 with a
     smooth 180°.
  Done (session 47, generator 0.44.0, decision 150):
  4. ✅ room after a wallride: the user's run of the smooth 180° leaves the wall heading 16° into the U's
     inside and doesn't straighten up by itself; the line must now run straight 8.8 cells after the curved
     wall (the modelled move back into the lane, the replays' ~9) before the area ends or turns, no longer
     squeezed; the generator leaves 9. Demo re-routed (the old one ran off the map): 4-high corner, 3-high
     corner, smooth 180° last; map `demos/drift-room/demo.Challenge.Gbx`. Fullspeed 0.44.0, seeds 0–39: 23 find
     a 30 s track, 21 with walled turns, 6 with a smooth 180°; test seeds now **28 and 30** (+ 11 for checkpoints).
  5. ✅ in-game test of `demos/drift-room/demo.Challenge.Gbx` (session 47; user: "Looks good", "all looks good"; the
     3-high corner "a lil slim but definitely doable"); the user's clean run (22.94 s) matches the model (22.2 s,
     piece speeds within ~1 %, decision 150 "Checked afterwards"). Corner floor: the user didn't look at it this time,
     "leave it as is for now" (decision 145 stays provisional; ask again when it comes up).
- [x] **10.5c Road-level wallrides** (user, session 43: "definitely mandatory during this phase / PR"):
  untyped, tech and dirt tracks have no platform areas, so they have had no wallrides since the old
  fixed prefab went (decision 142). A road wallride would use the road-level `platform-quarter-pipe`
  set (decision 141). Measure first how the user's maps build and drive them (the 10.1 survey: kind 1
  wall bays next to roads; `docs/handoff/tools/`), then a layout rule and physics like 10.5, and bring
  back a wallride test for untyped tracks (from 9.9, decision 126).
  Done (session 48, decision 151, generator 0.45.0): the prefab `road-wallride`, built by a layout rule
  (prefab format: `layout`) as the user's and Nadeo's maps build them: road → flat road-to-platform piece
  in front of the first two road-level quarter pipes → no floor → radius-3 corner wall on the pipes' top →
  second row → road-to-platform piece → road; walls 2–4 high stepping down; rows 5–9 pipes; the platform
  wallride's line and physics (411 km/h in, 98 % kept). Plain 60 s tracks get one in 3 of 80 seeds (the test
  uses seed 5): roads seldom reach the speed.
  👤 In-game test: `demos/road-wallride/demo.Challenge.Gbx` (spec `testdata/specs/road-wallride-demo.spec.json`):
  a right wallride (4 high) and a left one (3 high). Check the pieces sit right, that the car gets onto the pipes
  from the road-to-platform piece, rides round and lands back on the road.
  In-game test (session 48): "Works, no notes".
- [x] **10.5e Road wallrides: how often, U-turns, radius 2** (user, session 48, after 10.5c: as often as in real maps;
  U-turns "if it does exist in real maps, yes"; radius 2 "works great", keep it; "wallrides should be able to come in
  all possible radii (probably depends on the speed which one is best)"). Done (session 48, decision 152, generator
  0.46.0): TMNF has curved platform walls of radius 2 and 3 only; road wallrides now come in both (`road-wallride`,
  `road-wallride-r2`; the speed picks: radius 2 from ~321 km/h, radius 3 from ~411) and as a radius-3 smooth 180°
  (`road-wallride-uturn`); plain 60 s tracks get one every ~3.8 minutes of driving (the user's replays: ~3.7).
  In-game test: `demos/road-wallride-uturn/demo.Challenge.Gbx` (a left smooth 180°, then a right radius-2 corner):
  check the U-turn's two corner walls and lanes, and that the car makes it round.
  In-game test (session 49): "The previous demo worked great".
- [x] **10.5f Radius-2 platform wallrides** (user, session 48: "add a 2-radius platform wallride if that doesn't exist
  yet"; wallrides in "all possible radii", the best one depending on the speed). Done (session 49, decision 153,
  generator 0.47.0): a walled corner may be `"radius": 2` (spec format changed), the catalog's platform corners include
  the radius-2 parts; the rows run one pipe closer to the corner, the lanes stay as at radius 3; the wall physics are the
  radius-2 corner's (from ~321 km/h, 0.94 kept, as road wallrides); fullspeed picks the radius by speed and by the maps'
  counts (357 : 139). The smooth 180° stays radius 3: see 10.5g.
  👤 In-game test: `demos/wallride-r2/demo.Challenge.Gbx` (spec `testdata/specs/wallride-r2-demo.spec.json`, the
  wallride demo with radius-2 corners): a 4-high and a 3-high radius-2 corner, then the radius-3 smooth 180°. Check the
  corner walls sit on the pipes (the pipe beside each corner end now faces air, as at radius 3), and that the car rides round.
  In-game test (session 49): "track works. Bit slower (23.8) despite trying my best, but good enough" (estimate 22.3 s).
- [x] **10.5g Radius-2 smooth 180°** (user, session 49: "check how it's usually done in the real maps and copy it").
  Measured (decision 153): only 9 radius-2 smooth 180°s on circuit pipes, in 4 maps (radius 3: 16 in 15). Two radius-2
  walls side by side leave 2 cells between the pipe rows: the maps fill them with two 1-cell lanes of floor that touch
  (CCP#21, twice) or two border pieces back to back with no floor (Sinn – Wah, twice); the other 5 vary. The user: "do
  build them but with the appropriate rarity factor … touching floor tiles are okay, since taking a 180 via a wallride
  is much faster than doing it on the ground anyway". Done (session 49, decision 154, generator 0.48.0): `"uturn": true,
  "radius": 2`, size 2, on a 1-wide band, lanes touching; fullspeed lays smooth 180°s radius 3 : 2 as 16 : 9, and after a
  radius-2 one turns the area away from its entry lane (the exit lane touches it); 5 in 64 fullspeed tracks (seeds 0–95).
  👤 In-game test: `demos/wallride-r2-uturn/demo.Challenge.Gbx` (spec `testdata/specs/wallride-r2-uturn-demo.spec.json`):
  a run-up with three turbos, a left radius-2 smooth 180° (4 high), a right turn away and the finish. Check the two
  corner walls and the touching lanes, and that the car makes it round.
  In-game test (session 51): good.
- [x] **10.6 Along a quarter pipe** (proposed in 10.1, kind 2): a pipe row (walls optional) beside a
  band the car rides up on a turn. Done (session 50, decision 155, generator 0.49.0): surveyed first — most of 10.1's
  "along a pipe" rides are pipe loops (→ 10.7); ~75 real ones brush a row on a bend's outside at ~490 km/h and keep
  their speed. `{"straight": n, "pipe": "left"|"right", "wall": h}` lays the area's quarter pipes beside the step in
  the border's place; no physics change. Fullspeed adds one on a floor turn's outside about once per five walled turns,
  as the user's maps (seeds 0–95: 22 rows to 130 walled turns in 61 tracks). Test seeds now 14 and 23.
  👤 In-game test: `demos/pipe-row/demo.Challenge.Gbx` (spec `testdata/specs/pipe-row-demo.spec.json`): three turbos,
  8 bare pipes on the outside (left) of the straight before a right bend, 6 with a 4-high wall on the outside after it
  (~570 km/h). Check the rows and their border ends, and that brushing them feels natural.
  In-game test (session 51): good.
- [x] **10.7 Pipe loops** (user, session 51, replacing the old "pipe to pipe" 10.7 and "pipe loops" 10.7b: "these are
  kind of the same thing, but not"; the major variants are the three below, each common in the user's full-speed maps).
  A pipe loop is the area's quarter pipe with the loop end (`platform-loop-end`) stacked on it: the car drives head-on
  into it, goes up, over the top upside down and down a second pipe facing the other way, heading on as before.
  Measured over the user's maps and replays (session 51, decision 156; scripts `docs/handoff/tools/loops/`): of the
  rides through a loop end, 259 (123 maps) are lane-swap loops, 56 gap loops up, 18 gap loops down (1 wide), plus
  ~19 / ~5 gap loops 2 wide. Always check the real maps for references (user).
  - [x] **10.7a Lane-swap loops** (2 wide, the car swaps lanes mid-loop): entry pipe in one lane, exit pipe one cell
    back in the next lane facing the other way, the two loop ends' tops widened by two lone loop ends over the lanes
    (255 of 256: a 2 × 2 roof of loop ends); lanes 1 cell wide. Level change by a wall stacked under one loop end (the
    roof stays level): same level 67, up 1 / 2 / 4: 22 / 67 / 31, down 2: 24. Entry from 304 km/h (the slowest of
    259 runs; next 336, 339), median 553, keeping 0.84. Done (session 51, decision 156, generator 0.50.0):
    `{"straight": 2, "loop": "left"|"right", "climb": k}` on a 1-wide area; the loop end's physics (334 km/h with the
    margin, 0.84 kept, its real 272 m path for the time); fullspeed lays ~0.7 per walled turn. Test seeds now 1, 72, 87.
    👤 In-game test: `demos/pipe-loop/demo.Challenge.Gbx` (spec `testdata/specs/pipe-loop-demo.spec.json`): three
    turbos, a loop to the right at the same level, five straights, a loop to the left climbing 2 (estimate 13.3 s).
    Check the roof of loop ends, that the car swaps lanes over the top and lands in the next lane, and the climb.
    In-game test (session 51): "Yup, looks good to me".
  - [x] **10.7b Gap loops up** (user: "you hit a single-wide quarter pipe head on, jump straight up (leaving a gap),
    then the 3 remaining quarter pipe pieces complete the loop, and you jump through the gap left by the first jump,
    leaving you higher than you were before"). Done (session 52, decision 157, generator 0.51.0): the front column is the
    pipe with walls and a one-level gap over a dead-end road (`road-dead-end`, new), the exit pipe (`platform-quarter-pipe`)
    on another dead-end road one cell back over the entry floor, loop ends level; `{"straight": 2, "loop": "gap",
    "climb": 5|6|8}` on a 1-wide area; physics 352 km/h (387 with the margin), 0.80 kept, 302 m path (44 replay runs).
    Fullspeed weighs it 1, 3 times rarer than that weight alone (the user: lane-swap loops are at the right frequency,
    fit gap loops to it): seeds 0–95 lay 13 gap loops to 69 lane-swap loops (0.19; the user's replays 0.22) and 0.61
    lane-swap loops per walled turn (maps ~0.6). Test seeds now 48, 28, 38; the radius-2 smooth 180° check uses seed 51.
    👤 In-game test: `demos/gap-loop/demo.Challenge.Gbx`: "The demo works fine, REALLY smoothly even (a bit close for
    comfort even maybe)".
  - [x] **10.7c Gap loops down** (user: "a very similar setup exists for the reverse … a little harder to build, but
    doable"): driven the other way, from the upper level through the gap. Done (session 53, decision 158, generator
    0.52.0). First try (the 10.7b build mirrored, with the dead-end road in the gap) failed in-game (the user: "I just fly
    under the road (which shouldn't be there at all)"): the real builds with a road there are all entered from a road.
    From a platform floor (Wilde, FunSpeed ×2, ShOCK) there is no road: a small ramp (`circuit-ramp-small-1x1`) right
    before the front column, the front column's walls up to the upper floor (their top flush with it), two levels of
    air, a 2-high wall, the loop end; the second pipe is the area's circuit pipe standing on the upper floor's level.
    `{"straight": 2, "loop": "gap", "climb": -4|-5|-6}` lays that; physics the exit pipe's `down` values (10 replay runs
    through the gap, 8 maps): 434 km/h (477 with the margin), 0.86 kept, 289 m path. Fullspeed draws one only where
    the drop fits above the ground, favoured there to match the replays' 10 down : 44 up (seeds 0–95: 2 down, 10 up).
    Test seeds now 9, 25, 16; gap loops up 48, 63, down 2, 5; radius-2 smooth 180° 32.
    👤 In-game test: `demos/gap-loop-down/demo.Challenge.Gbx` (spec `testdata/specs/gap-loop-down-demo.spec.json`):
    five turbos on a 1-wide area 12 levels up, a gap loop dropping 6, two turbos, a gap loop dropping 5, finish
    (estimate 13.1 s). Check the hop off the ramp through the gap, the loop and coming out under the second pipe.
    In-game test (session 53): "Yep, works nicely as expected".
  - [x] **10.7d Road pipe loops** (user, session 53: "add these 3 pipe loop variants as road versions as well, copying
    as much as possible from the platform variants"): lane-swap loops, gap loops up and gap loops down built from roads
    (the user's road builds: e.g. the gap loops down entered from a road with a dead-end road in the gap, Route ×2, Moon,
    4our, [GR] Night Hawk, decision 158). Done (session 54, decision 159, generator 0.53.0): every pipe the car drives
    into or out of has the one-cell road-to-pipe piece (`StadiumPlatformToRoad`, new catalog block `road-to-pipe`) in
    front of it; prefabs `road-lane-swap-loop` (`side`, `climb` −2/0/1/2/4; 41 rides in 29 maps) and `road-gap-loop`
    (`climb` 5/6 up, −4/−5 down; 4 + 5 rides), built by layout rules; physics the platform loops' (the road rides measure
    the same).
    In-game test: `demos/road-pipe-loop/demo.Challenge.Gbx` (spec
    `testdata/specs/road-pipe-loop-demo.spec.json`): three turbos, a lane-swap loop to the right climbing 2, a turbo, a
    gap loop up 5, two turbos, a gap loop driven down 5, finish (estimate 16.7 s). Check the road-to-pipe pieces line up
    with the pipes, that the car swaps lanes, flies out through the gap onto the upper road, and on the way down crosses
    the dead-end road into the far pipe and comes out under it.
    In-game test (session 54): "demo works and feels okay, the first jump lands a little bumpy but that's alright for now".
    Then (the user): the gap loop up from a road onto a platform, `road-gap-loop-to-platform` (`climb` 4/5; 9 rides in 9
    maps; the platform build of decision 157 with the road-to-pipe piece, the floor the next piece). Plain tracks: seeds
    0–159 lay 28 lane-swap loops, 3 gap loops on roads and 6 onto a platform to 37 road wallrides (replays 41, 9, 9 to 85).
    👤 In-game test: `demos/road-gap-loop-platform/demo.Challenge.Gbx` (spec
    `testdata/specs/road-gap-loop-platform-demo.spec.json`): three road turbos, the gap loop onto a platform 4 levels up,
    platform floor with a turbo, back onto a road, finish (estimate 10.5 s). Check the hop through the gap onto the platform.
    In-game test (session 54): works, finished in ~10.3 s. Then (the user): lane-swap loops between a platform and a road,
    `road-lane-swap-loop-from-platform` / `-to-platform` (52 / 30 rides: the platform's lane has the circuit quarter pipe
    on a circuit floor cell; climb 0 = same height, no walls). Plain tracks, seeds 0–159: lane-swap loops 17 on roads, 22
    from a platform, 15 onto one; gap loops 5 on roads, 8 onto a platform; 34 road wallrides (replays 41, 52, 30, 9, 9 to 85).
    👤 In-game test: `demos/road-platform-swap-loop/demo.Challenge.Gbx` (spec
    `testdata/specs/road-platform-swap-loop-demo.spec.json`): three road turbos, a lane-swap loop to the left onto a
    platform at the same height, two platform turbos, a lane-swap loop to the right back onto a road 2 levels up, finish
    (estimate 11.5 s). Check the circuit pipe on the platform side and the road-level one on the road side line up.
    In-game test (session 54): "Yup, looks good".
  - [x] **10.7e Gap loops 2 wide with a lane change** (split from 10.7b: the user: rarer; 19 rides, 17 maps): measure the
    build first (`gapsig.py` with lat 1). Done (session 55, decision 160, generator 0.54.0): they are lane-swap loops with
    wall borders and air in the climb column (the scripts didn't count borders); about half climb −2…+2, the rest 5–9 up
    or 3–9 down. The user chose to fold them into lane-swap loops: climbs −9, +7, +9 added to the weights, and climbing 5
    or more the loop end's new `climb` physics (422 km/h, 464 with the margin; 0.79 kept; 312 m; 12 replay runs). Built
    with the area's walls as before. No in-game test needed beyond a fullspeed seed with a high climb (17: up 7, 88: up 9).
  - [x] **10.7h Road and platform pipe-loop variants alike** (user, session 55: "make sure that both road and platform
    pipe-loop prefabs have all the same variants available, and if not, list which are missing"; 👤 review the list).
    Missing on the **road** side: lane-swap climbs −9, −6, −5, −4, −3, −1, 3, 5, 6, 7, 9 (road prefabs offer −2, 0, 1, 2,
    4; the user's road builds also have 3, −1, −4, −8, decision 159), the same for `-from-platform`, and 4 too for
    `-to-platform`; gap loop up 8, driven down −6; gap loops between a road and a platform other than road → platform up
    (platform → road up, and driven down either way). Missing on the **platform** side: a gap loop up 4 (road → platform
    has it; a platform gap loop needs 5+, the wall under the gap must be at least 1 high with the Stadium pieces).
    Checked against the replays (session 55, `variants.py`: the surface under the car before and after each ride, the
    climb the car's level change; between a road and a platform gap loops' climbs can be one off the prefab's, which
    counts block levels). Rides (maps) that **exist**: road lane swaps −9 1, −4 1, −3 2 (2), −1 5 (5), +3 4 (3), +5 1,
    −6 1 (also −8 1); from a platform onto a road −6 2, −5 2, −4 2, −3 2, −1 6 (5), +3 1, +5 3, +6 2, +7 1 (also +8 1);
    from a road onto a platform −6 1, −1 3, +3 1, +4 3, +5 1, +6 1; gap loops up platform → road 12 (8 maps) at +5, +6 1,
    +8 1; gap loops driven down platform → road −6 2 (2), road → platform −5 1. **Not seen**: road lane swaps −5, +6, +7,
    +9; from a platform −9, +9; onto a platform −9, −5, −4, −3, +7, +9; road gap loop up +8 (but +7 2 (2)); road gap loop
    down −6 (but −3 2 (2)); platform gap loop up 4. Also seen but not generated on the platform: lane swaps −8 2, −7 2,
    +10 1; gap loops up +7 1, +14 1; down −7 1, −3 1, −2 1.
    Done (session 55, decision 161, generator 0.55.0; the user: "make them all appear, with the ones appearing most often
    in real maps also being generated most often"): every family's climbs weighted 2 × replay rides, 1 for those not seen
    (lane swaps −10…+10, gap loops up to +8, down to −7), prefab options get `weights`; new `road-gap-loop-from-platform`
    (up, and down over a ramp), `road-gap-loop-to-platform` also drives down; high lane-swap climbs drawn a third as often.
    (The platform → road gap up count above was the trap noted in decision 161: 1 ride, not 12.)
    👤 In-game test: `demos/pipe-loop-variants/demo.Challenge.Gbx` (spec `testdata/specs/pipe-loop-variants-demo.spec.json`):
    road lane swap left climbing 7, road gap loop up 8, a curve, gap loop driven down 5 onto a platform, gap loop up 5 from
    the platform onto a road, a curve, gap loop driven down 6 from a platform (over a small ramp) onto a road, finish
    (estimate 30.8 s). The user records a replay of it: the borrowed speeds of the unseen climbs can be measured from it.
    In-game test (session 55): driven clean in 27.64 s ("Goddamn that feels oddly nice"); the replay against the
    simulation in decision 161 (each loop 0.3–0.6 s slower in the estimate than driven: task 10.7g). The user: good enough as is;
    room after a pipe loop (the one save, the curve right after the gap loop up 8) is quality-of-life work for later.
  - [x] **10.7g Loop times on climbs** (found in 10.7d): a loop's measured path (`wallPath`) is spread over the line's
    flat length but counted along its sloped length, so a gap loop (5–8 levels over 2 cells) comes out ~0.5 s too slow in
    the estimate (platform and road alike; lane-swap loops climbing 2 ~0.1 s). Count it over the sloped length; the
    fullspeed test seeds will need re-picking.
    Done (session 56, decision 162, generator 0.56.0): spread over the run's sloped length. The variants demo now
    estimates 27.42 s (driven 27.64; was 30.85); climbs of 5–6 match per loop, the highest (+7, +8) come out 0.2–0.5 s
    fast (one run with a save: not acted on). Fullspeed test seeds re-picked (25, 1, 29; gap down 153, sloped turn 62,
    lane swap +9 on 60).
    👤 In-game test: `demos/loop-timing/demo.Challenge.Gbx` (spec `testdata/specs/loop-timing-demo.spec.json`): one
    straight road with a flat lane-swap loop, a lane swap climbing 4, a gap loop up 6 and one driven down 6 (estimate
    17.37 s). The user drives it clean and sends the replay: each loop's time is read against the simulation (decision
    162 lists the simulated entry speeds and times); if the climbing loops still differ, adjust `wallPath` per climb.
    In-game test (session 56): driven clean in 17.57 s (estimate 17.37, old code 18.89); gap loops' paths match within
    3 %, lane swaps' paths grow with their climb (decision 162): task 10.7j.
  - [x] **10.7j Lane-swap loop paths by climb** (found in 10.7g's replay, decision 162): a lane swap's real path is
    ~255 m flat plus ~8 m per level climbed, but the simulation uses one `wallPath` (272 m, 312 m from +5 up), so a
    flat swap comes out ~0.15 s slow and one climbing 4 ~0.13 s fast. Changes the physics table's schema (a path per
    level climbed, or per climb): ask the user first. Fullspeed test seeds will need re-picking again.
    Done (session 56b, decision 163, generator 0.57.0): physics field `wallClimb` (the user approved the schema change):
    `platform-loop-end` 256 m + 1.02 m per metre climbed or dropped, from 230 replay rides; the `climb` variant takes it.
    The demo's lane swaps simulate at 2.31 s each, as driven. Test seeds unchanged.
  - [x] **10.7f Arrow signs in the pipe loops** (user, session 53: the last task for the 10.7 PR): replace the
    medium-high (2-high) walls the pipe loops stack (`platform-wall-h2`: the wall over a gap loop's gap, those in
    lane-swap climbs and gap walls, and the road pipe loops' of 10.7d) with the area's stunt `signs` (`platform-wall-pub-h2`), the left / right arrow
    pointing the appropriate way, "which is how it's usually done in real maps". Check in the user's maps which loop
    walls are signs and which way their arrows point (the 10.7 scripts: `PlatformWallPub2` in the columns, its
    direction against the pipe's), as decision 144 did for walled turns.
    Done (session 56c, decision 164): lane swaps only (the user: focus on those). The arrow is the sign's skin (the game's
    `SignLeft.bik` / `SignRight.bik`), at the foot of the entry column's walls where they are 2+ high (the rest above);
    catalog `skins`, road layout `signs`, the map writer stores skins. Dropping swaps keep plain walls (no arrows in the data).
    👤 In-game test: `demos/loop-signs/demo.Challenge.Gbx` (road lane swaps right +2, left +4, right +6, left −2 without a
    sign) and `demos/loop-signs-fullspeed/demo.Challenge.Gbx` (fullspeed seed 29, two area lane swaps to the left): do the
    arrows show, point the right way, and sit right?
    In-game test (session 56c): passed (the user: "lgtm, really starting to look more and more like real actual maps").
- [x] **10.3 Loops are generated again** (was 9.11). They need ~306 km/h (278 bare minimum,
  user, + 10 %); no loop in 15 plain and 10 fullspeed seeds at 60 s (decision 91). Options:
  let the generator build a run-up (turbos, downhill) before a loop on purpose, or a
  loop-friendly track type. Ask the user.
  *Session 35: still none in 40 seeds at 60 s (20 untyped, 20 tech; tech is capped at 250 km/h
  and has no loop weight, so it never can). User: out of the 8.x/9.x PR, with the prefab rework.*
  Session 57 (user: recheck seeds first, the generator changed a lot): speed was no longer the problem (35 of 40 plain
  tracks reach 306+ km/h on road), but the physics modelled the loop as one flat sideways curve (it had no line) and
  braked to ~40–190 km/h for it, so every loop then failed its own minimum. Done (decision 165, generator 0.58.0): the
  `loop` prefab is built by a `road-loop` layout with the line the user's replays drive (61 runs), ridden over the top
  with no grip limit, `wallExit` 0.89 and `wallPath` 293 m measured; a stunt's ride right after another's is now its
  own (it was merged into the first and skipped its checks). No run-up rule or track type needed: plain seeds 0–199 at
  60 s 33 loops in 29 tracks (58 road wallrides, 82 road pipe loops), fullspeed seeds 0–159 15 in 9 of 147 tracks.
  👤 In-game test: `demos/road-loop/demo.Challenge.Gbx` (three turbos, a loop to the left at ~460 km/h, a turbo, a
  loop to the right at ~500 km/h, finish; estimated 11.7 s): do both loops drive cleanly, and is the time close?
  In-game test (session 57): driven clean, 12.26 s, no respawn (the user: "fit enough"). Per loop (decision 165): speeds
  and path as modelled (in 455 / 488 km/h, kept 0.91 / 0.90, path 294 / 295 m), but each loop took ~0.27 s longer than
  simulated (2.70 / 2.52 s against 2.42 / 2.25): the car slows at the top and speeds up again coming down, the model
  loses the speed evenly. The user's 61 replay runs: 7 % longer than the model's timing (p10 5 %, p90 10 %): task 10.3b.
- [x] **10.3b Loop time** (from 10.3's in-game test): a loop's simulated time is ~7 % short of the replays' (0.15–0.3 s
  per loop) because the speed loss is spread evenly instead of dipping at the top. Small: a measured time factor on the
  loop half's physics (a new physics field: needs the user's OK for the schema change), or the dip modelled from the
  loop's height. Ask the user which.
  Done (decision 166, generator 0.59.0; the user: the time factor): `wallTime` 1.07 on the loop halves; the demo's loops
  2.59 / 2.41 s (driven 2.70 / 2.52), the track 12.0 s (driven 12.26).
- [x] **10.3a 👤 Loop frequency** (from 10.3): plain tracks get about one loop per 7 tracks (33 in 200, weight 9), fewer
  than road wallrides (58); the user's replays ride loops about as often as road wallrides (79 runs to ~85, decision 91).
  Raise the loop's weight, or keep it? Ask the user after the in-game test.
  Done (decision 167, generator 0.60.0; the user: "about as often as in the real maps", not hyper-accurate): weight 14,
  plain seeds 0–199 at 60 s 40 loops in 35 tracks to 47 road wallrides (the replays: 80 to ~85).
- [x] **10.10 Turnaround** (user, session 58: "probably the most complicated prefab"): a row of quarter pipes with loop
  ends the car drives up beside its lane, a catch of the same columns 90° offset at the row's end (1–2 wide) that sends
  it back the way it came, and usually a checkpoint right after the catch so it can't be skipped. The car leaves where
  it came in, so the track must turn away or cross over its old path afterwards. Steps (user: get it in and tuned
  first, tests and seed runs last):
  - [x] measured in the user's maps and replays (37 driven in 29 maps, decision 169); area turn
    `{"left"|"right": 1, "turnaround": n}` on a 1-wide band, physics `circuit-quarter-pipe` `turnaround`; demo
    `testdata/specs/turnaround-demo.spec.json` (`demos/turnaround/`).
  - [x] 👤 in-game test of the demo (works; the checkpoint was easy to miss): checkpoints and 1-wide catches as the maps
    build them (decision 170).
  - [x] 👤 in-game test of the second demo (works; signs to show arrows, decision 171).
  - [x] 👤 in-game test of both sides (`demos/turnaround/`, `demos/turnaround-left/`), the sign arrows: fine; the checkpoint
    and signs 3 cells nearer the catch (decision 172).
  - [x] the generator places it (fullspeed; the area ends with the lane back, the track leads away from beside the lane
    in), tests and seed runs (decision 172).
  - [x] 👤 the user drives generated turnarounds (`demos/turnaround-generated/`): "looks good", though "still noticing
    some funny driving line the model must use".
  - [x] ~~which driving lines look funny?~~ Dropped (user, session 59: "just a comment", not important).
- [x] **10.11 Camera switching** (user, session 59): real maps switch the camera to first person before a stunt
  (typically pipes) and back after it with MediaTracker triggers; every prefab and area stunt gets them, the trigger
  zones covering the whole stunt (the user: "make sure they can't be missed", a whole row of quarter pipes, not only
  the driving line). Done in code (decision 173): `build` writes a "CamChange" (in-car camera) and a "CamReset" clip.
  Demos: `demos/camera/` (generated fullspeed seed 21: a walled corner with long pipe rows, a turnaround, two road
  loops), `demos/camera-pipe-loops/` (road lane-swap and gap loops), `demos/camera-road-wallride/`.
  - [x] 👤 in-game test (session 59): "works really nice" on all three demos (the first first person from just after the
    start to almost the finish: its stunts are less than 6 cells apart). The clips need no ghost of ours: validating the
    track in-game records one (the editor then lets the user edit the clips too).
  - [x] 👤 the user: a strip at the entrance is plenty, "see how the maps do it and copy that": first person now on top
    of each stunt's first row of quarter pipes, as the maps (decision 174). Demos rebuilt.
  - [x] 👤 re-check: the generated demo fine; the pipe loops and road wallrides switched a little late, and a reset cut into a
    pipe loop (the car hit it mid-loop). Fixed as the maps lay them (decision 175): 2 cells of run-up, resets one cell wide
    on the line past the stunt, never in a loop's column.
  - [x] 👤 in-game re-check of the rebuilt demos: "all good now".
  - [x] every stunt kind checked over all test specs (decision 176): the 10 prefabs and the areas' walled turns (radius 3
    and 2), smooth 180°s, turnarounds, lane-swap and gap loops (up and down) all get first person; pipe rows beside a
    straight none (the user: only touched at a curve's apex).
- [x] **10.9 👤 Check every kind** (user, session 42): the user checks all stunt kinds against
  real maps for any that are missing (also covers the combos of the removed 10.8, and the tube-road ring checkpoint
  `StadiumCheckpointRingHRoad`, the one drivable piece of the removed 10.4; decision 168).
  Session 60 (decision 177): the replays checked; not generated yet, by maps: ring checkpoint in a wallride (39), pipe
  stunt then a ramp (62), ramp jump into a pipe (51), tube in a pipe stunt (38), road loop up onto a pipe (24), pipe down
  into a road loop (10); the tube-road ring only 4 maps.
  👤 The user looks at `demos/stunt-check/demo.Challenge.Gbx` (one real example of each, copied 1:1; `topview.png` shows
  where) and picks which to add; each picked kind becomes its own task.
  The user's pick (session 60): worth adding, not in the Phase 10 PR: the pipe down into a road loop, the pipe U-turn
  then a ramp (+ ring), and the road loop up onto a pipe; see "Later". The others (ring in a wallride, ramp jump into a
  pipe, tube in a pipe stunt) are not added for now.

## Phase 11 — Generation speed (user, session 10: "it really really eats time")

- [x] **11.1 Faster generation.** Done (session 18, decision 106): the same tracks
  (byte-identical specs, no version bump), fullspeed seed 5 46.7 s → 8.5 s, seed 2
  5.4 s → 2.6 s, seeds 6 / 8 150 / 132 s → 26 s, a fullspeed seed that finds nothing gives
  up after 25 s instead of 141 s (seed 0); `dotnet test` 1 min 59 s → 1 min 29 s.
  Areas are laid out only where one can attach (98 % of the layouts never could), layouts
  cached, `Lay` and the physics' curve speeds cheaper. What's left is the physics
  (~70 %, no single hot spot). Why fullspeed seeds fail: ~90 % of rejections are the
  65 % platform share (see 11.2).
- [x] **11.2 More fullspeed seeds that find a track.** Done (session 18, decision 107; the
  user let Claude pick): option (a) plus "stay on it": for the first half of the run the
  search tries the pieces leading onto the platform first, then those staying on it (areas);
  no rule changed. Generator 0.18.0: 6 → 13 of seeds 0–23 find a 30 s track, cost per found
  track 95 s → 37 s, more of the distance on areas (42 → 50 %). Trade-off: the platform
  starts right after the start block every time (was 1.6–7.1 s of road first). Dirt, tech
  and untyped unchanged. In-game check 👤 (optional): `testdata/specs/platform-first-test.spec.json`.

- [x] **11.3 Speed pass over everything** (user, session 41). Done (decision 138): the same
  tracks (byte-identical specs, no version bump). `dotnet test` 3 min 39 s → ~55 s. Generation
  (Release CLI): fullspeed seed 2 83 s → 30 s, seed 5 178 s → 73 s, seed 11 13.4 s → 7.7 s, a
  failing seed (0) 260 s → 107 s; untyped 60 s seed 1 8.6 s → 7.2 s; short tech/dirt tracks
  (~1 s, mostly start-up) unchanged. What's left: in fullspeed, laying out areas (now on all
  cores) and the physics (~half each); in the other types the physics (~80 %), each simulation
  running the whole track so far. Further gains would change the tracks (see decision 138).

## Later (not scheduled yet)

- Stunt combos from 10.9 (user, session 60: "the only ones worth adding (for now)", not in the Phase 10 PR; numbers and
  method in decision 177; one real example of each in `demos/stunt-check/demo.Challenge.Gbx`, the trimmed copy):
  - **Pipe down into a road loop** (10 maps): the car comes over a loop end and down a platform quarter pipe straight into
    a road loop half (~3 levels down). Example: "Standortfaktor" (#6 in the demo).
  - **Pipe U-turn, then a ramp (+ ring)** (pipe stunt then a ramp: 62 maps): a U-turn over a loop end that drops
    straight onto a small circuit ramp, often then through a vertical ring checkpoint. Example: "Raiders of Rampage" (#3).
  - **Road loop up onto a pipe** (24 maps): a road loop half whose exit runs up a loop end and down a quarter pipe, ~3
    levels up onto the platform. Example: "Nitro_GO_45 easyer" (#5).
  Each its own task: measure how the user's maps build and drive it first (as 10.7), then a prefab or area step.
- Gap loop arrows (found in 10.7f, decision 164): real maps put the game's `SignUp.bik` on a gap loop up's entry column
  (8 rides, 4 maps; downloaded up arrows in 12 more) and `SignDown.bik` on a gap loop down's exit column (3 rides). Not
  done: the user asked for lane swaps first.
- Open road ends look abrupt (user, session 53, not in the 10.7 PR): road pieces with an open end (e.g. a floating
  finish) are built as their "attached" version, ending abruptly, where the game would use the "unattached" version
  whose open edge has a grate. Find how the game picks the unattached look (block variant or flag, GBX.NET) and use it
  wherever a road end joins nothing.
- AI mode: agent-facing docs for the spec + validator errors; MCP server wrapper.
- Blocks without connectors: concrete platform blocks that form a drivable surface by
  being placed next to each other, their walls/decorations, the checkpoint without road
  (ground only), scenery (castles, trees; ground only). Needs its own rules beyond a
  chain of connected pieces (catalog doc, "Not covered").
- Other TMUF environments (bonus) — catalog + physics data per environment.
- Area width polish (user, session 27, not in the 8.x/9.x PR): tracks randomly go super wide
  only to tighten again right after. Smooth the widths chosen for consecutive areas.
- Sloped turn's top row along the whole run-up (user, session 28, after the in-game test of
  8.21; quality of life, not in the 8.x/9.x PR): beside the run-up a long strip of slope end
  pieces seems to invite you down, while the part you take comes a few hundred metres later.
  Cause: decision 116 runs the top row back beside the floor as far as that floor goes (real
  walled maps: the floor ends where the row ends 162 of 224). Options: (a) start the row a
  little before the turn, its end closed with the flat border (decision 113's look; real maps
  62 of 224); (b) run it back at most 2–3 cells, then as (a) — suggested; (c) only shorten
  the demo's run-up.
- Banked turbos too high on the bank (user, session 30, in-game test of 8.24's
  `bank-turbo-shapes-test`; not in the 8.x/9.x PR): the user drives lower on the bank; reaching
  the turbos takes a much wider curve than that speed needs. The area's line rides up to the
  bank's row at the hairpin's end (decision 111), a real line cuts lower. Let the line (and so
  the turbos) sit lower on the bank, e.g. from replays of banked hairpins at speed.
- Street bumps in the track types (from 9.21, decision 133): the types' smallest weight (1) gave
  tech ~2 bumps per 30 s track, ~40× real maps, so no type lists them. Needs finer type weights
  (e.g. every weight of a type scaled up) — part of sorting out the type weights after the 8.x/9.x PR.
- Air resistance in flights (user, session 32, from 9.19; not in the 8.x/9.x PR): the model flies
  without drag (decision 76, "the longest flight"), so jumps come out 12–16 % long against the
  user's replay of `jump-test` (low ramp at 514 km/h: 308 m vs 276 m; the car loses ~6 m/s²
  horizontally at 500 km/h, ~3.3 at 410, about v² × 0.0003/m). Measure drag (and gravity in
  flight, ~25 m/s² there vs the table's 24) over the replays' flights, add them to the physics
  table and the flight model, then re-check `jump-short`'s 90 % margin (it covers the overshoot
  today) and the landing angles.
- GT5 road curve too slow in the model (user, session 32, replay of `jump-test`; not in the
  8.x/9.x PR): piece 9 (`road-curve-gt5`, right after jump 1's turbo) — the model brakes to its
  391 km/h limit, the user went 441 → 492 km/h through it at full throttle all the way to jump 2:
  "a little sketchy but absolutely doable as a human driver by taking a racing line". The curve
  limit comes from the centre line; a racing line (cutting the curve) allows more. Check the GT
  curves' limits against replays taken flat out (racing line, not the lane centre). The banked
  area's gap in the same replay (model 644 km/h, user 493) is the user's driving, not the model:
  draw no conclusions from it.
- Drift (user, session 30; not in the 8.x/9.x PR): above ~500 km/h, or in some situations below
  it (e.g. entering a slope while turning fast), the car starts to drift, which limits how hard
  it can turn. The physics has no drift yet; above ~500 km/h the smallest turn it allows
  (curve speed, `TurnFit`) should be more conservative. Measure from replays (grip against
  speed above 500 km/h, slope entries while turning).
- Dirt track generation (user, session 40): dirt tracks as a whole, with "lots of icky rules, like
  that one bridge piece having to go over a very particular type of hill" (the hill wave over a
  2-cell `StadiumDirtHill` ridge). Includes laying dirt terrain (a `StadiumDirt` patch ringed by
  `StadiumDirtBorder`, hills), which the wavy dirt blocks (`dirt-wave1`, `dirt-wave2`,
  `dirt-hill-wave`) and `StadiumRoadDirtToRoadGrass` need: on bare grass they clip into the ground.
  Their shapes and the terrain found in the user's replay of the showroom map are in decision 135
  (`testdata/replays/unused-blocks.Replay.Gbx`).
- Multilap start/finish (`StadiumRoadMainStartFinishLine`; user, session 40: "might be possible
  later, maybe we can make it work"). The tool makes point-to-point tracks today.
- Grass-driven routes (user, session 40: "more difficult to make work … maybe later, not now"):
  the track leaving the road and driving on the grass. The pieces: the smart road shapes the
  generator never uses (variants 0 and 1 of `StadiumRoadMain`, `StadiumRoadDirt`,
  `StadiumRoadDirtHigh`: road ending onto grass, grass → road → grass) and the grass checkpoint
  (`StadiumGrassCheckpoint`; "might be rough to do. Later, if ever"), a checkpoint driven on grass,
  no road ends.
- Roulette turbo strength (user, session 40, not in the 8.x/9.x PR): in the game a roulette boosts at
  100, 150 or 200 %; the physics uses one median (1.1, decision 89). Explore modelling the
  range (e.g. the weakest case for what must be reached, the strongest for landings).
- X crossings (was 9.12; user, session 10; session 35: "way later", not in the 8.x/9.x PR):
  the track may cross itself — the same crossing block driven twice, or one piece passing over/under another at a crossing.
  Today every cell belongs to one piece (the overlap check) and junction/crossing blocks
  are out of all track types (9.10). Needs a spec/validator rule for a piece visited twice.
- Landing angle for every flight? (was 9.18, from 9.5; user, session 35: not in the 8.x/9.x
  PR) Only jumps over gaps are held to the 10° landing (decision 124); crest flights and launches keep their rules, since in-game-tested
  demos land steeper. Ask the user whether rough crest landings should fail too.

---

## Research notes

- **Grid:** Stadium block unit is 32 × 8 × 32 m (W × H × D) per community sources (e.g.
  vjeux/trackmania-tas "Tiny Blocks" notes, TM2/TM2020 context). Stadium map is commonly
  32 × 32 blocks. *Still to verify for TMNF* from the reference map in 1.2 (grid size is
  stored in the map; block coords are in units).
- **pygbx** (GPL-3.0): `stadium_blocks.py` has ~360 Stadium block names → ids;
  `stadium_block_offsets.py` has each block's unit offsets (footprint). Offsets were
  generated with a ManiaScript editor plugin, i.e. from **TM2 (ManiaPlanet) Stadium**,
  not TMNF — names mostly overlap but must be verified. **No connector/clip data.**
  GPL-3 license: don't copy the file into our repo; use it only for cross-checking
  (decision 19).
- **TMTrackNN:** encodes blocks as one-hot block id + normalized XYZ offset from the
  previous block + one-hot rotation (N/E/S/W). Its `block_utils.py` has a `CONNECT_MAP`
  (which block ids may follow which) for tech tracks — a hint, not data we rely on.
  Nothing else useful for our catalog.
- **GBX.NET:** has `GBX.NET.PAK` (MIT) for reading Nadeo `.pak` files, which contain the
  real BlockInfo (units + clips). Most promising authoritative source → task 3.2.

## Open questions

1. **Elevated road / pillars:** decided to start on flat ground at base height; revisit
   when slopes/jumps arrive (decision 20).
2. **Road sub-variant rules:** in a straight line the editor stores sub-variant 2 next to
   start/finish and 0 between roads (decision 35), but the curve map has 3 next to the
   start. What decides it for other neighbours? The BlockInfo dump (3.2) has no variant
   data, so: more
   reference maps before the builder places roads next to curves/checkpoints.
3. ~~Block ids in specs~~ — answered in 3.4: the catalog uses the same ids as the
   reference spec (`road-start`, `road-straight`, `road-curve-gt2`, …), nothing to rename.
4. **Template leftovers:** the copper price (decision 36) and the thumbnail image are
   the template's, not recomputed. Harmless in all in-game tests; the user noticed the
   thumbnail (shows their first test map) — not worth fixing now, maybe not fixable.
5. **Copper prices:** the game files give 100 for almost every block (0 for grass,
   dirt, water), but the user's 6-block map showed 329 C, not 600. The real price
   must be computed differently (maybe per cell or with a formula). Needs a few more
   hand-built maps with known prices, or a source that explains the formula.
6. ~~Checkpoint intended orientation~~ — confirmed in-game (task 5.4): entering from
   the local South end is the intended way (decision 60).
7. ~~Slopes~~ — answered by the user's description of the 7 slope blocks (decision 52):
   connectors now have an `incline` (flat/up/down).
8. ~~Elevated road without pillars~~ — the slopes test (road floating at y = 2 and 5)
   drove perfectly and looked right; pillars are not needed (see open question 1).
9. ~~Prefab format review~~ — answered (decisions 61–63).
10. **Loop and wallride reference maps (tasks 6.5, 6.6):** a map with one loop, and one
    with a wallride, built in the editor, plus which way they are driven and how the car
    gets onto the wallride.

11. ~~Physics format review (task 7.1)~~ — the user left it to us.
    Was: [docs/physics-format.md](physics-format.md) and
    the rules in decisions 74–77 (numbered 11+ because Phase 6 uses 9 and 10).
12. ~~Replays for calibration (task 7.7)~~ — received (decision 78). Was: the user's replay of "TMMaker physics test"
    (driving instructions in the PR), and autosaved replays (`Tracks\Replays\Autosaves\`)
    of maps in their collection, especially TrackMaster's 014.
13. ~~Real maps in the repository~~ — allowed by the user. Was: may maps from the user's collection (made by other
    people) be committed as test data, or only the specs we import from them?
14. ~~Track types (task 8.1)~~ — tech works; fullspeed "good enough for now" after the
    wallride rules (decisions 81, 82). The doc's questions (speed limits, per-type prefab
    parameters, fixed block sets) stay open until more blocks and dynamic prefabs exist.
15. **Dirt surface physics:** acceleration/grip on dirt road barely measured (few clean
    samples); dirt uses road numbers for now (decision 88). More dirt replays would help.
16. **Blocks left out (decision 87):** `StadiumPlatformRoad`, platform slopes starting a
    level below their block, ring checkpoints, platform ramps/bumps, terrain driving.
17. **Fullspeed at 60 s** (seen in session 57): no fullspeed seed of 0–19 finds a 60 s track (all give up; at the
    default 30 s 16 of 20 do). Decision 91's check found some at 60 s back then. Not looked into: is 60 s fullspeed
    wanted, and should the search get more room for it?

## Answered (session 2)

- Block data source → check GBX.NET first (task 3.2), pygbx as cross-check.
- Simple facts → Claude looks them up via web search.
- Game version → TMNF, latest 2.11.25.
- Scope of surfaces → start with very basic road only.
- Checkpoints → optional ordinary blocks, no spacing rules; player must pass all to finish.
- Track length → estimated driving time (preferred).
- Physics numbers → Claude researches; best estimates if nothing is found.
- Game files → user will provide game files (e.g. Stadium pak) for task 3.2 as needed.
- Dirt track type → ≥ ~40% dirt blocks.
- .NET install → SessionStart hook (decision 18). GBX.NET → pin latest stable.
