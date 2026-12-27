# Test data

| Path | What |
|---|---|
| `reference-stadium*.Challenge.Gbx` | Reference maps the user built in the TMNF editor (decisions 33, 35). |
| `specs/` | Track specs: in-game-tested ones, `physics-test` (calibration map, task 7.7), `tech-test`/`fullspeed-test` (track types, task 8.1), `wallride-bad-approach` (the first fullspeed test: a right curve into a left wallride, barely drivable in-game, decision 81), `wallride-bad-departure` (the second: a left wallride's exit straight into a right curve, clunky, decision 82), `platform-area-test` (fullspeed seed 7, 30 s: three wide platform areas, task 8.5, the demo map of session 10), `launch-finish-test` (fullspeed seed 18, generator 0.19.0: a launch onto road and one into the finish, task 8.14), `banked-area-test` (hand-made: a sideways slope down and a banked hairpin, task 8.9), and further test and demo specs of Phases 8 and 9 (e.g. `phase9-test`, `min-speed-test`, `jump-test`, `bump-test`; each is named in the plan task that made it and pinned by a test). |
| `prefabs/Stadium.json` | The prefab library as it was before task 10.5: with the old fixed `wallride` prefab (the user's four hand-fixed layouts, decision 66), removed from `data/` by decision 142. The specs with that wallride and the approach/departure tests use it. |
| `maps/phase9-test.Challenge.Gbx` | The built map of `specs/phase9-test` (generator seed 66, task 9.6): a negative example for task 9.8 (too slow for its first wallride and loop). |
| `replays/physics-test.Replay.Gbx` | The user's run of "TMMaker physics test" (27.39 s, keyboard): the source of the measured braking and gear accelerations (decision 78). |
| `replays/unused-blocks.Replay.Gbx` | The user's slow run (24.64 s) of a showroom map of blocks not yet generated, rebuilt by the user with a dirt terrain patch: the wavy dirt blocks' shapes (decision 135). |

Only the user's own or generated maps and replays belong here, never other authors' (decision 242).
