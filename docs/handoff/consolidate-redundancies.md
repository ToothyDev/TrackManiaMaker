# Handoff: codebase-wide redundancy cleanup

Branch `claude/consolidate-redundancies`. One Sonnet agent per area did a pure refactor in its own
worktree. Rule for every code branch: the output must stay bit-identical, so `GeneratedTrackSnapshotTests`
passes without `UPDATE_SNAPSHOTS`. Work that is not merged yet is backed up on
`claude/consolidate-redundancies-wip-<area>` branches. To resume, merge each one, run the full
`dotnet test`, and fix any conflicts.

## Status per area

| Area | Backup branch | State |
|---|---|---|
| scripts/, tools/ | merged (62545d4) | done: stadium-catalog.py rebuilds the committed catalog again (L20, still to tick in plan), stale research-script paths, 3 unreferenced prototypes deleted |
| docs/, README | `-wip-docs` | WIP cf98695: README 551→~303 lines, stale design drafts and format notes fixed. Review the README cut before merging. Open: catalog-format "re-run stadium-catalog.py" vs L20 (now fixed by the scripts merge) |
| Core/Physics | `-wip-physics` | WIP d38db2d: shared sim helpers, `Rule` record in PhysicsJson, `FirstDifference<T>`. Targeted tests and snapshot pass; full suite not run yet |
| Core/Areas | `-wip-areas` | running |
| Core/Generation | `-wip-generation` | running |
| Core/Catalog, Specs, Validation | `-wip-catalog-specs` | running |
| Core/Prefabs, Geometry | `-wip-prefabs` | running |
| Core/Maps, Building, GameData, Replays, Cli | `-wip-maps-cli` | running |
| tests/ | `-wip-tests` | running |

## Second round: duplicates that cross folders (not started)

Do these after all area branches are merged (a scout found them; line numbers are from before the merge):
1. Five copies of the JSON field readers (`Fields`/`NonEmpty`/`Text`/`Int`/`WrongType`, BOM strip,
   "Not valid JSON (line, byte)") in CatalogJson, PrefabJson, SpecJson, PhysicsJson and TrackTypes.
   Five `*FormatException` classes share one shape. Home: one shared reader plus a common exception base.
   That also shrinks the `Describe` switch in CliApp.
2. Seven copies of the indented `Utf8JsonWriter` setup, plus `Number`/`WriteOptional`/`WriteString`.
   Home: one `JsonOut` helper.
3. Direction↔(dx,dz) tables in DrivingLine.Segments, AreaLayout, RoadWallrides and BlockSurvey.
   Turn-right duplicated in AreaBorders. Home: Geometry/Placement.
4. World position → GridCell computed in 3 places, with 32/8 hardcoded in ReplayRoute and BlockSurvey.
5. The wall-hug lane offset and `Smooth` are duplicated between AreaLayout.Lay and RoadWallrides.
6. Manhattan distance written 4 times. Home: GridCell.
7. The `<dir>/<environment>.json` path rule is written 4 times in Core and 6 times in CliApp.
8. TrackTypes.cs:124 should use `PrefabLibrary.Find`. `AreaLayouts.UTurnSize` is unused.
