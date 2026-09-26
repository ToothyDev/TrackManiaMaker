# Handoff — session 11 (task 8.6 border walls; 9.13 and 9.14 next, same PR)

For the next session: where things stand, how to reproduce the data work, what is next.
Branch `claude/gallant-cerf-x1cfcl` (open PR). Decisions up to 95 in
[decisions.md](decisions.md), tasks in [plan.md](plan.md). All tests pass (`dotnet test`).

## Session 11 (so far)

- **8.6 done** (decision 95): first `StadiumPlatformWallBorder` (user: wrong walls); now a
  ring of circuit border pieces (Straight / CornerIn / CornerOut) around each area's floor,
  ends open. Measured from the user's maps: the pieces sit outside the floor, facing it.
  The user's reference map with every border piece: uploaded in session 11 (not in the
  repo). Generator 0.11.0, `platform-area-test` regenerated. demo.Challenge.Gbx = it,
  in-game test pending. Cost: seeds 2, 3, 6 find no fullspeed track; tests use 0, 1, 4.
- **User: 9.13 (tilted/sloped platform pieces) and 9.14 (every block in the user's maps is
  in the catalog or excluded with a reason) are must-haves for this PR.** Next: 9.13.
- User asked whether `data/raw/stadium-survey.json` (32 000 lines) can go: recommended
  keeping it (catalog script + catalog test + 9.14 read it; no map content in it); offered
  to write it one line per block. Awaiting answer.

## Session 10

- **8.5 done** (decision 94): wide **platform areas** — spec piece `area` (width, shift,
  path of straight/left/right steps), catalog `areas` (platform-area on circuit-base,
  clearance 1, width weights), `Core/Areas/AreaLayout.cs` lays them out (resolved to a
  prefab variant with its own driving line), the physics drives that line, generator
  0.10.0 lays areas for types that weigh them. Fullspeed: `platform-area` 30,
  `startHeight` 2, `minShare` 65 % on the platform + wallride (new type fields
  `startHeight`, `minShare.parts`). Data behind it: [platform-areas.md](platform-areas.md)
  (174 full-speed replays: 2–4 cells wide, radii as the grip curve says).
- **In-game tested**: demo.Challenge.Gbx = `testdata/specs/platform-area-test.spec.json`
  (fullspeed seed 7, 30 s; 64 % of the distance on three areas at 280–590 km/h). Also still
  pending from session 9: dirt/tech types in-game.
- **New tasks from the user**: 8.6 border walls for areas, 9.5 now includes jumps over
  nothing, 9.12 X crossings (track crosses itself), 10.2 prefabs from the user's maps,
  **11.1 generation speed** ("it really really eats time"). Working rule from the user:
  think first, generate test tracks late and rarely — each fullspeed track costs 5–60 s.

## What exists now

| Piece | Where | What |
|---|---|---|
| Survey | `Core/GameData/BlockSurvey.cs`, `BlockSurveyJson.cs`, `BlockShapes.cs`; CLI `survey` | Reads maps + replays, writes `data/raw/stadium-survey.json` (decision 83). |
| Replay route | `Core/GameData/ReplayRoute.cs`; CLI `import --replay <file>` | Cells the car drove through; the importer follows them (decision 86). |
| Catalog | `scripts/stadium-catalog.py` → `data/catalog/Stadium.json` | 161 blocks (26 hand-confirmed kept verbatim + 135 generated). Re-run the script after changing its `BLOCKS` table or the survey. |
| Catalog format | `Catalog/CatalogJson.cs`, `BlockCatalog.cs` | New: `connectorPairs` + `BlockCatalog.Fits` (decision 84), block `weight` (decision 85), source type `survey`. |
| Prefab format | `Prefabs/PrefabJson.cs` | New optional `weight` (loop 9, wallride 17). |
| Physics | `Physics/PhysicsTable.cs`, `PhysicsJson.cs`, `DrivingLine.cs`, `SpeedSimulation.cs`, `data/physics/Stadium.json` | New: `surfaces` (height + slopeGrade per connector type, decision 88), `turbo` (speed curves) + `blocks.<id>.turbo` (strength), `blocks.<id>.freeWheel` (decision 89), `maxSpeed` now replaces the grip formula (decision 90). |
| Areas | `Areas/AreaLayout.cs`, catalog `areas`, spec `area` pieces | Wide open floor along a driving line (decision 94); validator/builder resolve an area to a prefab variant. |
| Generator | `Generation/RandomGenerator.cs` (version 0.10.0) | One weighted shuffle: the blocks' own weights, or a track type's (decision 92); multi-exit pieces simulated through the exit really used; loops/wallrides only where the car is fast enough (decision 91); type rules: speed range, `minShare`, `maxTransitions` (decision 93). |
| Track types | `Generation/TrackTypes.cs`, `data/track-types/Stadium.json`, [track-types.md](track-types.md) | tech (road), fullspeed (platform-first, ≤ 2 road ↔ platform transitions), dirt (≥ 50 % dirt). |
| Importer | `Maps/MapImporter.cs` | Breadth-first (fewest pieces) or replay-guided (decision 86); several catalog entries per game block. |
| Tests | `BlockShapesTests`, `BlockSurveyTests` (new); catalog, connector, importer, CLI, generator tests extended | `StadiumCatalog_MatchesTheGameData` now also checks `platform-surface` ends against the survey. |

## Block coverage (end of session 10)

The game has 308 Stadium blocks; the catalog knows 146 (161 entries), covering ~70 % of
the driving time in the user's 321 Stadium replays. 8 are never picked (bumps, ramps, dirt
waves: not modelled), ~10 only inside the loop/wallride prefabs.

| Family | Known / total |
|---|---|
| Road / dirt road / banked road | 48/52, 34/40, 21/23 |
| Platform / circuit / circuit border | 9/27, 6/23, 6/42 |
| Platform ↔ road | 3/4 |
| Tubes, ring checkpoints, sculpt, fabric | 0/14, 0/2, 0/19, 0/11 |
| Inflatables, water, grass, dirt ground, control | 0 (mostly decoration) |

The gaps are on the full-speed side, about a third of full-speed driving time: platform
turbos up/down/left/right, banked and sloped platform checkpoints, `PlatformSlope2Straight`,
`PlatformBiSlope2End`, `CircuitLoopStart` (the most driven stunt block, 9 %),
`PlatformLoopEnd`, `PlatformWallBorder`, `PlatformRoad`, `PlatformGTCurve3Wall1/2/4`,
`PlatformWallPub2`, `PlatformWall1`, and 36 of 42 circuit border pieces (all sloped
ones). Sloped/banked platform pieces need a way to describe a tilted platform surface
(today only the flat `platform-surface`). **Proposed task 9.13 "Tilted and sloped
platform pieces", before 10.1 — waiting for the user's OK.**

User feedback on the platform-area demo (seed 7): "drivable, of course very basic, but
good progress"; it had no wallrides (nothing forces them; the fixed wallride prefab
starts and ends on road, weight 3 vs 30 for areas; platform wallrides are 10.1).

## Reproducing the data work

The user's maps and replays are **not** in this repository (only a few test maps are).
Since session 10 they live in the private repository **`ToothyDev/TrackManiaMakerData`**
(`Challenges.7z`: 167 maps; `Autosaves.7z.001–003`: 486 replays; see its README). **Don't
ask the user to upload them again:** attach that repository to the session (`add_repo`
ToothyDev/TrackManiaMakerData), clone it, extract into a scratch directory (never into
this repository). Then:

```
git clone --depth 1 https://github.com/ToothyDev/trackmaniamakerdata /home/user/trackmaniamakerdata
7z x /home/user/trackmaniamakerdata/Challenges.7z; 7z x /home/user/trackmaniamakerdata/Autosaves.7z.001   # apt-get install -y p7zip-full
dotnet run --project src/TrackManiaMaker.Cli -- survey --maps <maps folders…> --replays <replay folder> -o data/raw/stadium-survey.json
python3 scripts/stadium-catalog.py                # rebuilds data/catalog/Stadium.json
dotnet run --project src/TrackManiaMaker.Cli -- import --replay <file.Replay.Gbx> -o x.spec.json
```

Minimum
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

1. **8.5 in-game test: done** (drivable, basic). **8.6 border walls** — ask the user
   which edges get walls. **9.13** (proposed, see Block coverage) if the user agrees.
2. **9.9 Turbo right before a tight turn.** The user's replay (Random 27, not in the
   repo) shows full brake on a turbo at 185 km/h still *accelerates* to 201 km/h over
   0.8 s. The model lets braking cancel the boost; it must not brake during a boost
   (measure brake-vs-boost from the replays with brake pressed on a turbo — replays in
   ToothyDev/TrackManiaMakerData).
3. **9.10 Dead-end T/Y junctions** — ask the user: (a) stop generating them
   (recommended), (b) only obvious stubs, (c) other.
4. **9.11 Loops are never generated** (need ~306 km/h) — ask the user: build a run-up on
   purpose, or loops only in a fast type.
5. **9.12 X crossings**, **9.5 jumps** (incl. over nothing; prefabs from real maps OK'd
   by the user via 10.2).
6. **9.4b** C10 (optional).
7. **10.1 dynamic prefabs** (👤), **10.2 prefabs from the user's maps**.
8. **11.1 generation speed** — could move earlier if generation time blocks work.

The user offered to do in-game speed checks for single blocks: ask them instead of
guessing numbers.

## Known limits / ideas not done

- Dirt uses road acceleration/grip (open question 15).
- Platform areas have open edges (→ 8.6); a platform turbo/checkpoint between two areas
  is a one-cell neck.
- `road-free-wheel` is generated in untyped tracks (weight 11) but in no track type.
- The validator skips the physics when a geometry rule fails (e.g. `phase9-test` stops at
  the wallride approach rule); tests that need the physics run `PhysicsCheck` directly.
