# Handoff — Phase 9 (every drivable block), session 9

For the next session: where Phase 9 stands, how to reproduce the data work, what is next.
Branch `claude/gallant-cerf-x1cfcl`. Decisions 83–92 in [decisions.md](decisions.md), task
list in [plan.md](plan.md) (Phase 9). All tests pass (`dotnet test`, 322).

## What exists now

| Piece | Where | What |
|---|---|---|
| Survey | `Core/GameData/BlockSurvey.cs`, `BlockSurveyJson.cs`, `BlockShapes.cs`; CLI `survey` | Reads maps + replays, writes `data/raw/stadium-survey.json` (decision 83). |
| Replay route | `Core/GameData/ReplayRoute.cs`; CLI `import --replay <file>` | Cells the car drove through; the importer follows them (decision 86). |
| Catalog | `scripts/stadium-catalog.py` → `data/catalog/Stadium.json` | 161 blocks (26 hand-confirmed kept verbatim + 135 generated). Re-run the script after changing its `BLOCKS` table or the survey. |
| Catalog format | `Catalog/CatalogJson.cs`, `BlockCatalog.cs` | New: `connectorPairs` + `BlockCatalog.Fits` (decision 84), block `weight` (decision 85), source type `survey`. |
| Prefab format | `Prefabs/PrefabJson.cs` | New optional `weight` (loop 9, wallride 17). |
| Physics | `Physics/PhysicsTable.cs`, `PhysicsJson.cs`, `DrivingLine.cs`, `SpeedSimulation.cs`, `data/physics/Stadium.json` | New: `surfaces` (height + slopeGrade per connector type, decision 88), `turbo` (speed curves) + `blocks.<id>.turbo` (strength), `blocks.<id>.freeWheel` (decision 89), `maxSpeed` now replaces the grip formula (decision 90). |
| Generator | `Generation/RandomGenerator.cs` (version 0.7.0) | Weighted order of blocks/prefabs; multi-exit pieces are simulated through the exit really used; loops/wallrides only where the car is fast enough (decision 91). |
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

## Merge with main (Phase 8, track types)

Main got Phase 8 while this branch did Phase 9; merged in this branch (decision 92):
generator 0.9.0 (track-type weights replace the blocks' own, one weighted shuffle), this
branch's decisions renumbered 80–88 → 83–91, open questions 14/15 → 15/16. The loop's
minimum is now the user's measured 278 km/h. New open tasks: 8.4 (types use the new
blocks), 9.9 (turbo before a tight turn), 9.10 (dead-end junctions, ask the user),
9.11 (loops never generated). All tests pass (322).

## Next steps (in order)

1. **9.4b** above: C10 (optional, model too slow on banked zig-zags).
2. **9.6 in-game test — done**, and **9.8 — done** (decision 91): measured minimum entry
   speeds, loop 312 km/h and wallride 275 km/h (+ 10 % margin); a prefab piece is judged
   on the block its entry road end is on. `phase9-test` now fails at pieces 1 and 35 (the
   in-game problems) and narrowly at 23. The measuring program was throw-away (crossings
   of `StadiumLoopLeft/Right` and `StadiumPlatformToRoad2(Mirror)` through their road end,
   "made it" = loop top reached / ≥ 24 m up a wall within 5 s). **Pending 👤:** the user
   drives `testdata/specs/min-speed-test.spec.json` (seed 27, 60 s, wallrides at pieces
   36 and 79). *User: drivable, nothing too slow; but a turbo into a tight turn at the
   start (hit the wall) → task 9.9, and dead-end T/Y junctions → task 9.10.* Only ~1 in
   4 generated tracks now has a loop or wallride; Phase 8 track types (fullspeed) can
   raise their weights. The prefab layouts themselves (user: "still kinda suck") are a
   later phase.
3. **9.7 docs — done** (README incl. old merge-conflict markers removed, catalog/physics/prefab format docs).
4. **9.5 ramps/jumps.** Proposal: jumps as prefabs copied from real maps (ramp + gap +
   landing), with the entry speed range measured from the replays that drove them — the
   same idea could turn any replay segment between two road ends (wallrides, stunt areas)
   into a prefab. Needs the user's OK: it widens "prefabs come from hand-built maps"
   (decision 63) to "from real maps".
5. Decorations (border walls, signs): a later phase, mostly for AI mode (user).

## Known limits / ideas not done

- Dirt uses road acceleration/grip (open question 15).
- Generated platform "lanes" are single cells without border walls.
- The generator's weights make the platform rare in a full-catalog track (it needs a
  `platform-to-road` at height); `RandomGeneratorTests.ReachesThePlatform` checks the
  platform works with a reduced catalog.
- `road-free-wheel` is generated (weight 11): tracks after it are slow until a checkpoint —
  correct physics, maybe not fun; Phase 8 track types can lower it.
