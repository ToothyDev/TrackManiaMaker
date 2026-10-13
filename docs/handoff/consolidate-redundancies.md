# Handoff: codebase-wide redundancy cleanup

Branch `claude/consolidate-redundancies`. One Sonnet agent per area did a pure refactor in its own
worktree. Rule for every code branch: the output must stay bit-identical, so `GeneratedTrackSnapshotTests`
passes without `UPDATE_SNAPSHOTS`. Work that is not merged yet is backed up on
`claude/consolidate-redundancies-wip-<area>` branches. To resume, merge each one, run the full
`dotnet test`, and fix any conflicts.

## Status per area

| Area | Backup branch | State |
|---|---|---|
| scripts/, tools/ | merged | done: stadium-catalog.py rebuilds the committed catalog again (L20 removed from plan), stale research-script paths fixed, 3 unreferenced prototypes deleted |
| docs/, README | merged | done: README 551→~303 lines (details now linked to format docs/decisions), stale drafts dropped from platform-areas.md and dynamic-prefabs.md, format docs match code. Left for finish-pr: closed open question 16 → archive; catalog-format.md's "re-run stadium-catalog.py" is fine again now L20 is fixed |
| Core/Physics | `-wip-physics` | WIP d38db2d: shared sim helpers, `Rule` record in PhysicsJson, `FirstDifference<T>`. Targeted tests and snapshot pass; full suite not run yet |
| Core/Areas | `-wip-areas` | WIP 5b59986 builds, AreaTests+snapshot pass: Candidate record, FrameCell/FrameOf shared by the frame layouters, BankedTurn record, Smooth/ByRow/Rise, PutCurve, dead UTurnSize removed. Left: half-ellipse dedupe (U-turn/turnaround, Lay.cs ~397-425), PutWall stack helper (pipe/gap ~1194-1370), validation helpers (~30-105), then LAY_LOG digest compare and full suite |
| Core/Generation | `-wip-generation` | WIP cf2aa2a builds, targeted + snapshot pass: shared InMap/ExitTo/Enterable/PieceOf/Shaped/weighted-pick helpers, draw order kept. Left: TrackTypes.cs Gaps()/Rings() merge (~239-253), old-vs-new CLI hash check over 70+ tracks, full suite |
| Core/Catalog, Specs, Validation | `-wip-catalog-specs` | WIP: 5995212 is the last building commit (adds Specs/JsonFormat.cs, not wired in). Later commits half-migrate CatalogJson (do not build). Left: CatalogJson helpers (FindBlock/BlockList/ReadSources/Reader), SpecJson ReadAreaPath split + JsonFormat, ValidationResult/TrackValidator use JsonFormat, ApproachCheck Before/After, ConnectorCheck duplicate warning, CatalogGrid doc comment in BlockCatalog.cs |
| Core/Prefabs, Geometry | `-wip-prefabs` | WIP 9f9d4b5 builds, targeted + snapshot pass: new Prefabs/RoadLayout.cs (Step/Smooth/RoadEnd/Shape shared by the 3 road layouters), PrefabJson Open()/Reader.At()/one build loop. Left: re-run equivalence dumper after PrefabJson changes, full suite |
| Core/Maps, Building, GameData, Replays, Cli | `-wip-maps-cli` | WIP 1e04e90 builds, targeted tests pass: CliApp shared option/path/load helpers, new Core/StableJson.cs (JSON writer setup, 4 copies replaced), TrackBuilder.PlaceAll, Vec3.Cell, ReplayAnalysis constants. Left: TrackThumbnail shadow/outline constants, Placement.Neighbour in Blocks.Joined |
| tests/ | `-wip-tests` | WIP 155bb37 builds, full suite 717/717 (= baseline): TestData.cs (PathTo, shared prefab/type loads, RunCli, TempDir), AreaTestData.cs, ValidatorTestData/PhysicsTestData helpers. Left: RunCli in CliTests/BlockInfoExtract/RandomGenerator/TrackBuilder/Validator tests, TempDir for try/finally dirs, WithoutTurbos/WallPathSeconds in GapLoop/PipeLoop/Turnaround, ErrorsOf in Overlap/Checkpoint/Bounds |

## Final state of the backup branches (all agents stopped)

| Backup branch | Tip | Last commit known to build |
|---|---|---|
| `-wip-areas` | 5b59986 | 5b59986 (tip) |
| `-wip-physics` | d38db2d | d38db2d (tip) |
| `-wip-prefabs` | 9f9d4b5 | 9f9d4b5 (tip) |
| `-wip-generation` | e334fd5 = snapshot of uncommitted edits | cf2aa2a |
| `-wip-maps-cli` | 11cddcb = snapshot of uncommitted edits | 1e04e90 |
| `-wip-tests` | 5d4c98c = snapshot of uncommitted edits | 155bb37 (full suite 717/717) |
| `-wip-catalog-specs` | 13e19b2 = snapshot on top of 3b72f09, both mid-refactor | 5995212 |

For a snapshot tip, try building it; if it fails, merge the last commit known to build instead (or finish the
half-done step the State column describes).

## How to resume in a new session

1. `git fetch origin` and list `git branch -r | grep consolidate-redundancies-wip`.
2. For each backup branch: `git merge origin/claude/consolidate-redundancies-wip-<area>`. The areas are
   disjoint folders, so conflicts should be rare.
3. A backup branch whose tip says "WIP snapshot of uncommitted … work (backup, may not build)" is a raw copy
   of an agent's half-finished tree: build it first, and fix or drop the broken part. The State column says what was left. Finishing it is
   optional; merging the checkpoint alone is fine once it passes the tests.
4. `dotnet build -v q 2>&1 | tail -n 3`, then the full `dotnet test 2>&1 | tail -n 3`. The snapshot test
   must pass without updating snapshots. If one branch breaks it, revert that branch's merge rather than
   updating the snapshot.
5. Before merging a code branch, it is worth running its equivalence check from `consolidate-tools/` (see its
   README), base build vs branch build. The snapshot test alone covers only a few seeds.
6. Then do the second round below, then `/finish-pr`.

## Second round: duplicates that cross folders (not started)

Do these after all area branches are merged (a scout found them; line numbers are from before the merge):
1. Five copies of the JSON field readers (`Fields`/`NonEmpty`/`Text`/`Int`/`WrongType`, BOM strip,
   "Not valid JSON (line, byte)") in CatalogJson, PrefabJson, SpecJson, PhysicsJson and TrackTypes.
   Five `*FormatException` classes share one shape. Home: one shared reader plus a common exception base.
   That also shrinks the `Describe` switch in CliApp.
2. **Two agents each made a JSON helper: `Core/StableJson.cs` (maps-cli, writer) and `Specs/JsonFormat.cs` (catalog-specs, parse + write). Merge them into one first.** Seven copies of the indented `Utf8JsonWriter` setup, plus `Number`/`WriteOptional`/`WriteString`.
   Home: one `JsonOut` helper.
3. Direction↔(dx,dz) tables in DrivingLine.Segments, AreaLayout, RoadWallrides and BlockSurvey.
   Turn-right duplicated in AreaBorders. Home: Geometry/Placement.
4. World position → GridCell computed in 3 places, with 32/8 hardcoded in ReplayRoute and BlockSurvey.
5. The wall-hug lane offset and `Smooth` are duplicated between AreaLayout.Lay and RoadWallrides. After the merge, Lay's copies of `Smooth` should use `RoadLayout.Smooth` (new in the prefabs branch).
6. Manhattan distance written 4 times. Home: GridCell.
7. The `<dir>/<environment>.json` path rule is written 4 times in Core and 6 times in CliApp.
8. TrackTypes.cs:124 should use `PrefabLibrary.Find`. `AreaLayouts.UTurnSize` is unused.
