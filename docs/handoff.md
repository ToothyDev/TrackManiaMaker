# Handoff — after session 9 (Phases 8 + 9 merged)

For the next session: where things stand, how to reproduce the data work, what is next.
Branch `claude/gallant-cerf-x1cfcl` (main merged in, open PR). Decisions up to 93 in
[decisions.md](decisions.md), tasks in [plan.md](plan.md). All tests pass (`dotnet test`,
329, ~4 min: generator tests generate many tracks).

## This session

- **9.8 done** (decision 91): minimum entry speeds — loop 278 km/h (user's own test,
  "bare minimum"), wallride 275 km/h (slowest replay runs that made it), + 10 % margin; a
  prefab piece is judged on the block its entry road end is on. In-game (seed 27,
  `testdata/specs/min-speed-test.spec.json`): "nothing I couldn't take for speed reasons".
- **Merged main (Phase 8, track types)** (decision 92): generator 0.9.0; this branch's
  decisions renumbered 80–88 → 83–91; open questions 14/15 → 15/16.
- **8.3 + 8.4 done** (decision 93): `generate --type dirt|tech|fullspeed` with the Phase 9
  blocks; new type fields `minShare` and `maxTransitions`. **In-game test of the three
  types pending 👤** (not built yet: e.g. `generate --type dirt --seed 1 --time 45`, then
  `build`, as demo.Challenge.Gbx).

## What exists now

| Piece | Where | What |
|---|---|---|
| Survey | `Core/GameData/BlockSurvey.cs`, `BlockSurveyJson.cs`, `BlockShapes.cs`; CLI `survey` | Reads maps + replays, writes `data/raw/stadium-survey.json` (decision 83). |
| Replay route | `Core/GameData/ReplayRoute.cs`; CLI `import --replay <file>` | Cells the car drove through; the importer follows them (decision 86). |
| Catalog | `scripts/stadium-catalog.py` → `data/catalog/Stadium.json` | 161 blocks (26 hand-confirmed kept verbatim + 135 generated). Re-run the script after changing its `BLOCKS` table or the survey. |
| Catalog format | `Catalog/CatalogJson.cs`, `BlockCatalog.cs` | New: `connectorPairs` + `BlockCatalog.Fits` (decision 84), block `weight` (decision 85), source type `survey`. |
| Prefab format | `Prefabs/PrefabJson.cs` | New optional `weight` (loop 9, wallride 17). |
| Physics | `Physics/PhysicsTable.cs`, `PhysicsJson.cs`, `DrivingLine.cs`, `SpeedSimulation.cs`, `data/physics/Stadium.json` | New: `surfaces` (height + slopeGrade per connector type, decision 88), `turbo` (speed curves) + `blocks.<id>.turbo` (strength), `blocks.<id>.freeWheel` (decision 89), `maxSpeed` now replaces the grip formula (decision 90). |
| Generator | `Generation/RandomGenerator.cs` (version 0.9.0) | One weighted shuffle: the blocks' own weights, or a track type's (decision 92); multi-exit pieces simulated through the exit really used; loops/wallrides only where the car is fast enough (decision 91); type rules: speed range, `minShare`, `maxTransitions` (decision 93). |
| Track types | `Generation/TrackTypes.cs`, `data/track-types/Stadium.json`, [track-types.md](track-types.md) | tech (road), fullspeed (platform-first, ≤ 2 road ↔ platform transitions), dirt (≥ 50 % dirt). |
| Importer | `Maps/MapImporter.cs` | Breadth-first (fewest pieces) or replay-guided (decision 86); several catalog entries per game block. |
| Tests | `BlockShapesTests`, `BlockSurveyTests` (new); catalog, connector, importer, CLI, generator tests extended | `StadiumCatalog_MatchesTheGameData` now also checks `platform-surface` ends against the survey. |

## Reproducing the data work

The user's maps and replays are **not** in the repository (only a few test maps are); they
were uploaded as 7z archives (`Challenges.7z`, `Autosaves.7z.001–003`). A new session needs
them re-uploaded to re-run the survey. Then:

```
7z x Challenges.7z; 7z x Autosaves.7z.001        # apt-get install -y p7zip-full
dotnet run --project src/TrackManiaMaker.Cli -- survey --maps <maps folders…> --replays <replay folder> -o data/raw/stadium-survey.json
python3 scripts/stadium-catalog.py                # rebuilds data/catalog/Stadium.json
dotnet run --project src/TrackManiaMaker.Cli -- import --replay <file.Replay.Gbx> -o x.spec.json
```

The archives were re-uploaded in session 9 (not kept: the container is temporary). Minimum
speeds (decision 91) and the full-speed block usage (decision 93) were measured with
throw-away C# console programs referencing `TrackManiaMaker.Core`; note that replay files
are named `*.Replay.gbx` (lowercase) in the archive, and only Stadium maps count (the
collection has other environments too).

Physics numbers of decisions 88–90 were measured with throw-away Python scripts over a JSON
dump of all replays (car samples + block list); the method is described in the decisions
(turbo: boosted 0.1 s steps with full gas, no brake, flat; banked curves: 90th percentile
of per-run top speed through the block, runs on the ground only). If a number needs
re-measuring, the quickest route is a small C# console project referencing
`TrackManiaMaker.Core` (`ReplayReader.Read`, `BlockShapes.Place`) — `analyze-replay` does
the flat-road numbers already.

## Real-map check (task 9.4b)

Replay-guided import of all 321 Stadium replays: 13 import fully, 10 validate. Simulated vs
driven: TrackMaster's 014 23.7/23.6 s, StadiumA3 20.7/18.9, TMN B6 16.6/15.9, C01 30.6/28.7,
GT curves test 17.1/17.7. Invalid: Random 1 and 2 (old unphysical generator tracks —
expected) and **C10-Acrobatic** (`physics.stuck` at the finish). C01's false landing error
is fixed: diagonals counted as curves (hazards) in the physics; now only pieces that come
out beside or behind their entry do (decision 79 refined). C10 follows the real speeds
closely up to piece 10, then the model takes a zig-zag of banked 1 × 1 corners and a
sloped diagonal at ~120 km/h where the driver held ~175 (the racing line's radius there is
too small, and the straight banked blocks between banked corners use flat-road grip);
after a free wheel the car then runs out of speed. The model errs on the slow side there,
which is the safe side for flight checks; improving it (e.g. a grip factor for banked
surfaces, or measured speeds for straight banked blocks) is open.

The other replays stop where the car leaves the block chain: wallrides (quarter pipes,
walls), driving on terrain (grass/dirt), stadium tubes, `StadiumPlatformRoad`, ring
checkpoints. That is expected for now.

## Next steps (plan order; ask the user where marked)

1. **8.5 Platform as a wide surface** (design with the user first). Fullspeed tracks
   aren't platform-majority: the generator lays one-cell chains, so every platform turn
   is a 90° corner inside one cell; "≥ 50 % platform" failed every seed. The user: the
   platform is open flat ground, turn as tightly as your speed allows; their full-speed
   maps have none or very few road ↔ platform transitions, and ~40 % of their driving
   is on stunt blocks we can't place alone (quarter pipes/loop starts, curved walls,
   flat platform road).
2. **9.9 Turbo right before a tight turn.** The user's replay (Random 27, not in the
   repo) shows full brake on a turbo at 185 km/h still *accelerates* to 201 km/h over
   0.8 s. The model lets braking cancel the boost; it must not brake during a boost
   (measure brake-vs-boost from the replays with brake pressed on a turbo).
3. **9.10 Dead-end T/Y junctions** — ask the user: (a) stop generating them
   (recommended), (b) only obvious stubs, (c) other. Junctions/crossings are already out
   of every track type; untyped tracks still use them.
4. **9.11 Loops are never generated** (need ~306 km/h) — ask the user: build a run-up on
   purpose (turbos/downhill before a loop), or loops only in a fast type.
5. **9.4b** C10 (optional, model too slow on banked zig-zags).
6. **9.5 ramps/jumps** — needs the user's OK: jumps as prefabs copied from real maps
   (widens decision 63 "prefabs from hand-built maps").
7. **10.1 dynamic prefabs** (👤): incl. a platform → quarter pipe → wall → platform
   wallride (not a transition, user).
8. **8.3 follow-up:** none; dirt physics still uses road numbers (open question 15).

The user offered to do in-game speed checks for single blocks: ask them instead of
guessing numbers.

## Known limits / ideas not done

- Dirt uses road acceleration/grip (open question 15).
- Generated platform "lanes" are single cells without border walls (→ 8.5).
- `road-free-wheel` is generated in untyped tracks (weight 11) but in no track type.
- The validator skips the physics when a geometry rule fails (e.g. `phase9-test` stops at
  the wallride approach rule); tests that need the physics run `PhysicsCheck` directly.
