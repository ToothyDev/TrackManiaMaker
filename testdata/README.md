# Test data

| Path | What |
|---|---|
| `reference-stadium*.Challenge.Gbx` | Reference maps the user built in the TMNF editor (decisions 33, 35). |
| `specs/` | Track specs: in-game-tested ones, `physics-test` (calibration map, task 7.7), `tech-test`/`fullspeed-test` (track types, task 8.1), `wallride-bad-approach` (the first fullspeed test: a right curve into a left wallride, barely drivable in-game, decision 81), `wallride-bad-departure` (the second: a left wallride's exit straight into a right curve, clunky, decision 82), `platform-area-test` (fullspeed seed 7, 30 s: three wide platform areas, task 8.5, the demo map of session 10), `launch-finish-test` (fullspeed seed 18, generator 0.19.0: a launch onto road and one into the finish, task 8.14), `banked-area-test` (hand-made: a sideways slope down and a banked hairpin, task 8.9), and `real/` specs imported from real maps. |
| `maps/trackmaster-014.Challenge.Gbx` | "TrackMaster's 014" by tutur, a certified map from the user's collection (author time 22.92 s), committed with the user's permission as a real-map test case. |
| `replays/physics-test.Replay.Gbx` | The user's run of "TMMaker physics test" (27.39 s, keyboard): the source of the measured braking and gear accelerations (decision 78). |
| `replays/trackmaster-014.Replay.Gbx` | The user's run of TrackMaster's 014 (23.64 s). |
| `replays/unused-blocks.Replay.Gbx` | The user's slow run (24.64 s) of a showroom map of blocks not yet generated, rebuilt by the user with a dirt terrain patch: the wavy dirt blocks' shapes (decision 135). |
