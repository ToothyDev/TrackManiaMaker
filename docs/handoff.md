# Handoff — after session 40 (9.22 banked roulettes; 9.14 every block accounted for: PR scope complete)

For the next session: where things stand, how to reproduce the data work, what is next.
Branch `claude/gallant-cerf-x1cfcl` (open PR). Decisions up to 137 in
[decisions.md](decisions.md), tasks in [plan.md](plan.md). All tests pass (`dotnet test`, several minutes here: the fullspeed seed tests generate 30 s tracks, ~1–2.5 min each).

**Scope of this PR (user, session 19, trimmed in session 35): 8.x and 9.x.** **All of it is done** (9.22 added
and done, 9.14 done, session 40); what's left is the user's review and merge. Moved out (session 35): loops
(→ 10.3) and tubes (→ 10.4) to the prefab rework, X crossings and landing angles to Later. User, session 24: the PR
should add **all drivable blocks, all wall pieces included** (pending in
`data/catalog/Stadium.coverage.json`: 9 — tubes and the tube-road ring 10.4, `PlatformToRoad` 10.1).
The thin platform set is knowingly excluded (decision 130), the platform bumps too (decision 133).
User, session 27: the task order is "a mess", fine for now; sorted out after this PR.

## Session 40

- Start: shallow clone again; `git fetch --unshallow origin` + `git merge --ff-only`.
- User: the bump demo (session 39) was fine.
- 9.14 prep (user): blocks the user explicitly excluded are exempt; more join them this session
  ("blocks that cannot reasonably be placed by the generator the way the game expects").
- **Showroom map 1** (scratch, `MapWriter` with raw blocks; not kept): the blocks neither generated
  nor excluded/deferred, decoration aside: wavy dirt ×3, `RoadDirtToRoadGrass`, grass checkpoint,
  banked roulettes ×2, multilap start. User's answers (decisions 134, 135): banked roulettes → 9.22
  (done: catalogued like the banked turbos, script option `directionFrom`, turbo 1.1, weight 1,
  generator 0.37.0); multilap, grass checkpoint, roulette strength (100/150/200 %) → Later; wavy
  dirt needs dirt terrain → Later "Dirt track generation" (user: dirt tracks as a whole later, "icky
  rules"). The user's replay of their rebuilt map: `testdata/replays/unused-blocks.Replay.Gbx`
  (dirt patch + hill; shapes in decision 135).
- **Showroom map 2 sent** (`demo.Challenge.Gbx`, scratch, not kept): every block deliberately not
  generated (weight 0 or none, excluded by the user, pending), decoration, terrain, supports, the
  auto-placed border walls, the ring checkpoint and map 1's already-decided blocks aside; 50 blocks
  in rows by group, legend sent alongside. 👤 The user checks nothing is on the "don't generate"
  list by accident. User: "looks very much how I expected it to".
- **Showroom maps 3** (scratch, not kept): everything else the generator never places, bisected
  because the first map crashed the game: decoration, supports and the extra road shapes are fine
  (rightly not generated); the unused smart road shapes (variants 0, 1) → Later "Grass-driven
  routes"; **terrain pieces placed alone crash the game** (decision 136). User: "that should be all".

- **9.14 done** (decision 137): no separate test status for deferred blocks (user); every game
  block is in the catalog (weight-0 ones say why in their description) or in
  `Stadium.coverage.json` (excluded with a reason — new `no-model` —, pending with a task, or an
  unused smart road variant). Test `EveryBlockOfTheGame_IsCatalogued_Excluded_OrPending`.

### Next steps (session 41)

1. The 8.x/9.x PR's scope is complete: the user reviews and merges it. Then the plan's order is
   to be sorted out (user, session 27) — Phase 10 (dynamic prefabs) is next in the file.

## Session 39

- Start: shallow clone again; `git fetch --unshallow origin` + `git merge --ff-only`.
- **9.21 done** (decision 133). Physics block field `dip` (m): a cosine dip across the block on top
  of its normal heights; `road-bump`, `-slope`, `-tilt` 1.83. No new rule: the crest flights judge
  the hop out of the dip. Catalog weights from the survey via `scripts/stadium-catalog.py` (2/3/1).
  User: platform bumps are decoration / "do not drive here" in real maps → excluded (reason `user`).
- Track types don't list the bumps: tech at weight 1 gave ~2 bumps per 30 s track (seeds 0–15),
  ~40× real maps (→ Later, "Street bumps in the track types"). Untyped seeds 0–15: 4 tracks with one
  bump. Generator 0.35.0.
- The user's replays of a new bump map (`TMMakerTest`, slow 22.2 s and fast 9.6 s; session uploads,
  not in the data repo): the sloped bump is a slope straight, sloped at both ends ("mid climb") —
  the catalog had its low end flat (the survey's grade near the end is bent by the dip); fixed via
  the catalog script's new `inclines` option, generator 0.36.0, `bump-test.spec.json`'s climb
  reworked. Model vs replays otherwise close (decision 133). Tool: a scratch console probe
  (Core reference) writing the line points (piece, S, X, Z, height, grade, curvature) and flights
  for a spec; `import --replay` gives the spec, `analyze-replay` the samples; car centre 1.36 m up.
- The model hops at least as far as the replays (strict side): 190 km/h ~0.6 s, 290 km/h ~0.9 s
  (replays: 0–0.7 s at 231–433 km/h, 1.5 s at 510); a bump costs the model's car 5–20 km/h.
- **Demo sent** (`demo.Challenge.Gbx` = untyped seed 2 at 0.35.0 (the spec is kept in no file; regenerate at 0.35.0 = commit 7aed6be), 30 s): a `road-bump` (piece 21) at
  ~290 km/h, then a checkpoint the model's hop passes 3 m up. 👤 Waiting for the user's in-game
  check (does the hop match; is the checkpoint taken).

### Next steps (session 40)

1. The user's feedback on the bump demo, if any. Then **9.14** last (ask the user how deferred
   pending blocks — tubes, `PlatformToRoad`, the tube-road ring — count there).

## Session 38

- Start: shallow clone again; `git fetch --unshallow origin` + fast-forward. Data repo attached
  (`add_repo`, clone, `py7zr` extraction as in session 27; the dump probe now also writes each
  block's world cells, from `BlockShapes.Place`, and sanitises map names with tabs/newlines).
- **9.17 done** (decision 132): `checkpoint-ring` (StadiumCheckpointRingV) is a checkpoint piece
  on a jump's flight, jumped to and from (`ring-hoop` road ends lead into the air, derived);
  physics `ringBelow`/`ringAbove` (the opening, from the replays' passes), `physics.jump-ring`;
  track types' `rings` (10 %), generator 0.34.0 (own random stream for rings). Tests in
  `RingTests.cs`; demo spec `testdata/specs/ring-test.spec.json` (jump-test + a ring on each jump).
- **Demo sent** (`demo.Challenge.Gbx` = `ring-test`); user: "jump checkpoints work as expected".
- Generator: a failed ring attempt first used up the search budget (fullspeed seed 2, a test seed,
  found no track); now it is undone completely (budgets and random state restored,
  `SeededRandom.State`/`Restore`), so tracks without a ring stay as with 0.33.0.
- **Bumps**: the user wanted a test map first. Built one without validation (road bumps from the
  spec, platform bumps swapped into the platform floor, billboards above each; scratch, not kept).
  The user's slow replay (`Bump test`, sent as a session upload, not in the data repo) gave the
  height profiles now in decision 132 (all bump findings are there; the map's road part is
  `testdata/specs/bump-test.spec.json`); user: street bumps are all the same dip (tilted / sloped), platform bumps
  round humps; the raised `BumpUp2` copies were wrong (flush is right). → task 9.21, next.
- Rings are rare in generated tracks: jumps are rare (decision 124) and ground-level jumps can't get
  one (decision 47). Fullspeed seeds 0–17 at 0.34.0 (rings 10 %): 8 find a 30 s track (2, 4, 5, 6, 8, 9, 11, 17), none with a ring.

### Next steps (session 39)

1. **9.21** bumps (plan entry has the measurements and the modelling idea), then **9.14** last
   (ask the user how deferred pending blocks — tubes, `PlatformToRoad`, the tube-road ring — count there).

## Session 37

- Start: the local branch looked diverged from the remote (shallow clone again);
  `git fetch --unshallow origin` + `git merge --ff-only origin/claude/gallant-cerf-x1cfcl` fixed it.
- **9.16 done** (decision 131). The inner curved slope step pieces (Top and Bottom, left and right)
  are laid between three slope straights; the flush straight is stretched back (turn start) or on
  (turn end) to make room. Then the outer pieces too (the user: "outer pieces no" had been a
  wording mix-up): at a 1-cell step next to a walled step, in place of the diagonal pair and the
  wall's corner; not in 1-cell staircases (real maps: diagonal pairs ~20× as often). Second
  showroom map (four 5-row descents, sizes 15/14) checked in-game: correct. Generator 0.33.0.
- Measured with a throw-away probe over the data repo (maps + replays' maps, 359 deduplicated):
  each curved piece's neighbourhood in its own frame. Lesson: the first try put the Top piece at the
  flush row's y (2 too high) and next to slope starts; comparing the built map's neighbourhoods with
  the real ones (same probe on `demo.Challenge.Gbx`) caught both before the user saw it. Do that for
  any new wall piece.
- **Demo sent and checked in-game** (`demo.Challenge.Gbx`, not kept): two size-20, 5-row descents
  (left and right turn) with a floating `platform-wall-pub-h2` billboard 3 levels above each curved
  piece, built without validation (`TrackBuilder.ToBlocks` + `MapWriter.Write`). User: "every
  occurrence used them as intended". Markers above new pieces made checking easy — the user asked
  for that ("messing around with these wall pieces has been a huge pain").
- Layout scan tool (scratch): lay 16,800 sloped-turn paths (sizes 3–30, 2–6 rows, widths 1–4, all
  shifts, up/down, left/right) and count the pieces laid; 14,700 lay before and after.

### Next steps (session 38)

1. **9.17** ring checkpoints and bumps, then **9.14** last (ask the user how deferred pending
   blocks — tubes, `PlatformToRoad` — count there).

## Session 36

- Start: shallow clone again; `git fetch --unshallow` + fast-forward.
- **9.13 done** (decision 129). Thin slopes `platform-slope-straight`/`-end` (catalog format: a road
  end may sit on the cell beneath the block); quarter pipes and walls catalogued without road ends
  (prefabs only, weight 0: the user wants them never generated). User, after a check map: `CircuitHole` never generated
  (excluded, reason `user`), `PlatformToRoad` only in prefabs (pending 10.1).
- Generator bug found (seed 76 untyped): two pieces touching through several road ends (wide
  platform border curves) were simulated along another joint by the validator → the generator
  now keeps only the validator's joint. Generator 0.32.0.
- **Demo sent** (`demo.Challenge.Gbx`, spec in the scratchpad, not kept): `thin-slope-test` plus a
  showroom platform with every new wall/quarter-pipe piece, built without validation (the
  showroom pieces aren't part of the drive). User: the showroom pieces are all for the prefab work
  (weight 0), the thin set is excluded (decision 130) — no in-game check left.
- Tools: scratch console projects referencing `TrackManiaMaker.Core` — build a spec without
  validation (`TrackBuilder.ToBlocks` + `MapWriter.Write`), generate seeds and catch generator bugs.

- **Thick vs thin platform** (user's question after the demo; scratch analysis of the 358 Stadium maps
  in `ToothyDev/TrackManiaMakerData`, maps + replays' maps, deduplicated): 194 maps mix both sets, 64
  thick only, 27 thin only, 73 no platform. Connected flat regions (same level): 15 740 thick, 2 607
  thin, 389 mixed (but large: 11 945 cells). Turbos always match the region (thick regions: 2 566 thick turbos, 0 thin; thin: 614 thin, 0 thick). Thick is
  stacked (35 % of flat thick cells have thick right below; 11.5 % of the top ones stand on the
  ground), thin almost never (air only). Same spread of widths (floor neighbours 0–4) and heights for
  both; next to tubes 14 % (thin) vs 7 % (thick); fullspeed maps a little more thin (median 12 % vs
  5 %). Thick slopes sit beside thick floor (start: 1 636 vs 85), thin slopes beside both. `PlatformRoad`
  is a smart block: variant 0 alone, 1 one neighbour, 2 corner, 3 straight, 4 T, 5 all four (neighbours
  = PlatformRoad or tube road), but ~⅓ of placements don't match their neighbours.
  Conclusion: no functional rule beyond "one set per area, thick only on the ground" — a style choice.
  User: exclude the thin set from generation (decision 130); no task 9.20.

### Next steps (session 37)

1. **9.16** curved slope step pieces, then 9.17, then 9.14 last (ask the user how deferred pending
   blocks — tubes, `PlatformToRoad` — count there).

## Session 35

- Start: shallow clone behind the remote again; `git fetch --unshallow` + fast-forward.
- Loop sweep (for 9.11): seeds 1–20 at 60 s, untyped and tech — no loop in any of the 40
  (one wallride, untyped seed 20). Tech can't have one (250 km/h cap, no loop weight).
- User re-scoped the PR (decision 128): 9.11 → 10.3, 9.15 → 10.4 (prefab rework), 9.12 and
  9.18 → Later, 9.14 moved to the end. Tube blocks in `Stadium.coverage.json` now say task 10.4.
  Docs only; no code changed.

### Next steps (session 36)

1. **9.13** tilted and sloped platform pieces (the biggest remaining one), then 9.16, 9.17,
   and 9.14 last (ask the user how deferred pending blocks — the tubes — count there).

## Session 34

- Start: shallow clone again (`git pull` refused); `git fetch --unshallow` + fast-forward.
- **9.10 done** (decision 127). User: stop generating junctions until they are supported
  (they have their own plan for it; don't add a plan task). Weight 0 for every T and Y
  junction and every crossing taken straight (road, dirt, high dirt, one-level dirt/high-dirt
  cross; the latter two also removed from the dirt type). Bridges (`dirt-high-bridge-*`) stay.
  Also set in `scripts/stadium-catalog.py` (not in KEEP, so a rerun would reset them; a rerun
  now gives the catalog unchanged).
- Untyped seeds changed: `Generator_PlacesPrefabs` seed 7 now lays a jump and failed, because the
  test validated without physics (then the validator doesn't follow jumps); it now passes the
  physics table, like the generator. All 499 tests pass.

### Next steps (session 35)

1. 9.x in plan order: 9.11 (loops, ask the user), 9.12 …; 9.16 near the end; 9.13/9.14 last.
   (Superseded in session 35, see above.)

## Session 33

- Start: local shallow clone behind the remote again (`git pull` refused, "unrelated histories");
  `git fetch --unshallow`, local HEAD was an ancestor → fast-forward.
- **9.9 done** (decision 126). The user sent a turbo test replay (`TMMakerTest`, not in the repo:
  full gas / brake / idle on four turbos). Braking on a turbo at 285 km/h: −18 m/s² (plain braking
  −54, boost +39) → braking and boost add up. Model: while boosted, braking slows by
  `braking − boost`; the backward pass (where to brake) ignores boosts, i.e. the driver doesn't
  brake before a turbo for what's after it (a boost-aware backward pass was tried: the driver
  crawled into the turbo and got stuck on the hill before it — dropped). Where a boost keeps the
  car above the speed it meant to brake to, curves are judged without the 10 % margin (else
  `jump-test`, `banked-platform-test` failed, which the user drove fine), and prefabs not at all.
- `min-speed-test` now fails at 5/6 (turbo → corner, 193 vs 115) and 58 (roulette → corner).
- User: wallrides are modelled completely wrongly → wallride generator test removed, note in 10.1.
- Tools: a throw-away console project in the scratchpad printing `ReplayReader.Read` samples
  (time, cell, km/h, gas, brake, steer). Braking after the finish line is weak (~25 m/s²):
  the game's after-finish state, ignore those samples. To find why a seed's track changed: log
  every `Physics()` call in `RandomGenerator` (path ids, problems, accepted) for old and new code
  and diff the first call whose accept/reject differs (the search is deterministic).

### Next steps (session 34)

1. 9.x in plan order: 9.10 (dead-end junctions — ask the user a/b/c), 9.11 (loops, ask),
   9.12 …; 9.16 near the end; 9.13/9.14 last.

## Session 32

- Start: local branch was behind a force-updated remote on a shallow clone (`git merge` refused:
  "unrelated histories"); no local commits, clean tree → `git reset --hard origin/<branch>`.
- User asked why the area walls are only added when the map is written. Answer (decision 125):
  where walls *can* stand is fixed by the spec (the side ring is part of the area's shape, the
  generator keeps pieces out of it); only which border piece goes where is picked by the builder,
  and the end rows are closed only where free. All of it is a pure function of the spec, so
  generator, validator and builder now share the rule (`AreaBorders.WallCells`/`EndFree`/`Jumped`).
- **9.5 fixed** (decision 125). Cause of the in-game wall hit: the builder closed the row in front
  of the landing area's entry (decision 96, nothing joins there), and `jump-blocked` only saw the
  pieces' cells. Now: where a car jumps into/out of an area, the end-row cell it crosses and its
  two neighbours stay open (builder; user: not the whole row, and jumps are always straight), and a jump's whole
  flight must miss every border-wall cell (validator + generator; `borderWall: true` in the issue).
  `AreaLayout.Ends` split into `EntryEnd`/`ExitEnd`. Tests: `JumpTests.JumpTestSpec_LandingAreaEntry_StaysOpen`,
  `JumpTestSpec_WalledLandingEntry_IsBlocked`. Fullspeed seed 2 still gives `jump-test` exactly
  (generator stays 0.31.0); a first version that also counted end cells filled by pieces as walls
  broke that (6 seed-2 tests) — don't reintroduce it.
- **demo.Challenge.Gbx** = `jump-test` rebuilt (after the user's re-test: three cells open in the
  landing area's front row, the rest walled).

- User re-tested: jump 2 works. They asked to open less wall: first the whole row came out
  (~150 m), then only the crossed cell; settled on the crossed cell + its two row neighbours
  (jumps are always straight). Their replay (`Random_fullspeed_2_Superracer911002894.Replay.Gbx`,
  28.94 s) compared with the model → new **9.19** (model flights 12–16 % long: no air drag;
  also GT5 curve and banked-area speeds off). Tools used: `analyze-replay -o` for the samples,
  a throw-away probe calling `TrackPhysics.Simulate(blocks, ends, physics, startKmh, variants)`
  on pieces 5–8 and 11–14 at the replay's takeoff speeds. User: air resistance yes, but not in
  this PR → plan "Later" (Air resistance in flights); the final demo (3 cells open) "looks good".
  Piece 9 (GT5 curve) was flat out through to jump 2 (racing line) → Later ("GT5 road curve too
  slow"); piece 14's low speed was the user's driving — no conclusions from it.

### Next steps (session 33)

1. 9.x in plan order (9.9 turbo before a tight turn next; 9.16 near the end; 9.13/9.14 last).

## Session 31

- Start: `git pull` refused (shallow clone): `git fetch --unshallow` + fast-forward.
- User: do 9.5, but no jump prefabs yet: the generator should allow disconnected jumps, with
  the ramp blocks (road ramp, platform ramps with shallower angles) and without them; land
  "somewhat cleanly, not 'lands at all, good enough'"; data from the replays OK, keeping the
  user's limitations in mind; gaps are rare, keep them as often as real maps, per track type.
  Subagents allowed (one updated the format docs).
- **9.5 done** (decision 124, generator 0.31.0). Data repo attached, extracted with `py7zr`; a
  throw-away probe (Core reference: `ReplayReader`, `MapReader`) dumped samples and blocks to TSV,
  Python found flights (free fall ≥ 3 samples), gaps (a column with no block under the car), ramp
  takeoff grades, landing angles vs. speed kept, gaps per 1000 cells by run style.
  - Spec: no new field; a piece straight ahead of an exit but not touching it is jumped to
    (only with a physics table). Catalog: ramp lips (`ramp-lip-*`, flow out, into the air);
    3 platform ramps added. Physics: gap points, forced takeoff at the exit, `jump-short`
    (90 % speed margin), `jump-landing` (10°, the user's clean-landing p90), `jump-blocked`.
  - Generator: track type `gaps` (fullspeed 1.8, tech 2.3, dirt 0.3 per 1000 cells), ramps
    weight 1 in fullspeed/tech; at most 4 jumps simulated per step; landings on the same road
    kind (areas too) unless off a lip. Fullspeed: 11 of seeds 0–17 find a track (10–160 s);
    the first version found 3 of 16 (see decision 124). Test seeds: fullspeed 11 and 2,
    wallrides 60–79 (25 s) and 6 (60 s).
  - Ring checkpoints and bumps moved to new **9.17**; **9.18** asks whether crest flights
    should get the 10° landing rule too.
- **demo.Challenge.Gbx** = `testdata/specs/jump-test.spec.json` (fullspeed seed 2, 30.5 s): a
  big platform ramp at 444 km/h over a platform-to-road onto the road (125 m, 6°), later a low
  road ramp at 421 km/h onto a platform area (179 m, 6°). To test in-game: do both ramps
  throw the car where the model says (does it clear the gap, land on the road/platform after
  it, and land cleanly)? Is the landing after the big platform ramp OK (it flies over the
  platform-to-road block)?

- **In-game verdict (user)**: "looks good so far, surprisingly smooth". Jump 1 (big platform
  ramp → road) works flawlessly. **Jump 2 (low road ramp → platform area) flies straight into
  the area's border wall**; with the wall deleted it works nicely. So 9.5 stays open.

### Next steps (session 32)

1. **9.5: check the flight path properly.** `jump-blocked` (SpeedSimulation.Fly, `solid` from
   the pieces' cells) misses the area border walls, which only the builder adds
   (`AreaBorders.Place`, decision 95), and checks only the cell at the car's bottom. Include
   the border ring (the validator and the generator both need it; the generator already
   tracks slope walls), the car's height, and the landing piece's own walls/edges; then
   rebuild `jump-test` (or regenerate) and have the user re-test.
2. 9.x in plan order (9.9 turbo before a tight turn next; 9.16 near the end; 9.13/9.14 last).

## Session 30

- Start: local branch diverged again (an old Phase 9 copy); reset to
  `origin/claude/gallant-cerf-x1cfcl`, old state in local `backup-local-before-sync` (not pushed).
- **8.18 in-game verdict (user)**: "good for what was worked on".
- The user sent the map and a replay (40.28 s). Wallride analysis (`analyze-replay` samples
  against the spec's pieces 7 and 12; map blocks identical to ours) noted under **10.1**: the
  physics drives a 90° wallride as a flat 90° curve (1.6 s, ≥ 249 km/h), the car does a U-turn
  up the wall with counter-turns on the ground (~4 s, down to ~160–175 km/h, out at ~180–200).
  Not part of this PR.
- **8.24 done** (decision 123, generator 0.30.0). Data repo attached again, extracted with `py7zr`;
  throw-away probe (Core reference: `MapReader`, `ReplayReader`) dumped blocks and samples to TSV,
  Python joined banked turbo cells (`CircuitTurboLeft/Right`; uphill = facing turned +1 step for
  Left, −1 for Right) into patches and matched replay passes. Only 78 patches (34 on 2+-row
  banks), few passes. Rule: by the bank's slope straights (2: half one row / half all rows; 3+:
  mostly one row); along the row 1–6 cells. Spec `"along"`/`"across"` on a banked turbo; the
  generator shortens one that the line leaves before its end.
- Fullspeed test seeds now **28** and **6** (tests took 12 min before; 28 is 17 s, 6 is 35 s).
- **demo.Challenge.Gbx** = `testdata/specs/bank-turbo-shapes-test.spec.json` (hand-made, 17.3 s):
  a left banked hairpin with 3 banked turbos along the row, then a right one with a turbo on both
  rows. To test in-game: do the turbos sit where you drive, and do they look like real maps?

### Next steps (session 31)

1. In-game verdict on the banked turbo demo (user): both turbo strips sit too high, the user
   drives lower on the bank; noted under the plan's "Later" with drift above ~500 km/h
   (a more conservative smallest turn). Both after this PR.
2. 9.x (9.16 near the end; 9.13/9.14 last, the PR's final check).

## Session 29

- Start: the local branch had diverged from the remote (the remote was rewritten and already held
  all local work, up to session 28); reset to `origin/claude/gallant-cerf-x1cfcl`, the old local
  state kept in the local branch `backup-local-before-sync` (not pushed).
- **8.18 done for flat areas** (decision 122, generator 0.29.0). User: find a *rule* for where each
  turbo shape goes, not just percentages. Data repo attached, extracted with `py7zr`; throw-away
  probe (Core reference: `MapReader`, `ReplayReader`) dumped blocks and replay samples to TSV
  (sanitise map names: some contain newlines/tabs); Python joined turbo cells into patches and read
  each pass's heading, lateral position, sweep and turns. Rules: the pattern follows the line's
  sweep across the surface (keeps its lane → single; cuts across → wide); a 2-wide surface driven
  on its seam gets a full strip; a single cell sits on the line (outside of the next turn 2:1).
  Speed, turn sharpness, per-map style and room along the straight don't decide it (style only
  weakly). Our line keeps its lane on straights → the generator uses the in-lane weights by width.
- Spec: `"across": n` on a straight step's `floor` (default: whole width). Physics: each strip row
  restarts the turbo. Banks → new task **8.24**.
- Fullspeed test seeds now **15** (quick, turbos of every flat shape), 20 (banked hairpin +
  checkpoint in an area), 25 (sloped turn). Seed search (30 s, 0–25): 0, 5, 12, 13, 15, 16, 17,
  20, 25 find a track.
- **demo.Challenge.Gbx** = `testdata/specs/turbo-shapes-test.spec.json` (generated: fullspeed seed
  15, 30 s, valid): a full-width strip (3-wide area after the first turn), single cells on the
  line in 2-wide areas (one 2 rows deep, right after the left 9 turn) and in the 8-wide area.
  To test in-game: do the single cells lie where you drive, and does the mix look like real maps?

### Next steps (session 30)

1. User's in-game verdict on the turbo shapes demo.
2. 8.24 banked turbos, then 9.x (9.16 near the end; 9.13/9.14 last, the PR's final check).

## Session 28

- Start: `git pull` refused (shallow clone); `git fetch --unshallow` + fast-forward.
- **8.21 done** (decision 121, generator 0.28.0). Data repo attached, extracted with `py7zr` to the
  scratchpad. Throw-away probe (Core reference; `ReplayReader.Read(f).Map` for the blocks,
  `Gbx.ParseNode<CGameCtnReplayRecord>` for the raw samples): the samples carry **per-wheel ground
  contact** (`CSceneVehicleCar.Sample.FL/FR/RL/RROnGround`, set in TMNF replays), so airtime is read
  directly — useful for any future takeoff question. Block names in replays carry a `Stadium` prefix.
- Found: the physics already matched the replays (lift above ~29 m/s across the slope end); the
  generator's `CrestFit` proposed turns the validator refused. First committed as findings only,
  the user chose "b": the car starts a sloped turn a quarter cell from the top edge (`AreaLayouts.
  SlopedTurnEdgeGap`), `CrestFit` reads the row as the physics does. Demo 22 → 16.
- User idea (session 28): the far-out corner of a sloped turn could converge towards the slope's
  start to save space — already so (the band follows the curve, the walls step along it).
- **demo.Challenge.Gbx** = `testdata/specs/sloped-turn-test.spec.json` (size 16, ~450 km/h).
  **In-game verdict (user)**: "looks really good". Noticed: the top row runs back along the whole
  run-up (a long strip that seems to invite you down; decision 116, and the demo's run-up grew
  from 1 to 7 cells) → plan "Later", after this PR.

### Next steps (session 29)

1. In-game verdict (user): "looks really good" — the car stays down at size 16, 8.21 closed.
   The long strip of the top row beside the run-up (decision 116) is noted under the plan's
   "Later" (user: quality of life, after this PR).
2. 8.18 turbo layouts ("fix it later"), then 9.x (9.16 curved slope step pieces near the end —
   tighter turns may now make room for them; 9.13/9.14 last, the PR's final check).
3. Fullspeed test seeds now 4, 16, 19 (generator 0.28.0).

## Session 27

- Start: `git pull` refused again (shallow clone); `git fetch --unshallow` + fast-forward.
- User: do 8.10, "reference how real maps use these pieces … see if you can make them all appear".
- **8.10 done** (decision 120). Data repo attached, extracted with `py7zr` (`pip install py7zr`;
  no 7z here: `cat Autosaves.7z.00* > auto.7z` first), a throw-away probe (Core reference;
  `MapReader`, `ReplayReader(...).Map`) dumped the 358 Stadium maps' blocks to TSV; Python placed
  each block's cells (`airUnits` from `data/raw/tmnf-blocks.json`, turned like `Placement`) and
  looked at every border piece's neighbourhood in its own frame. Found: the diagonal pair along
  45° steps, and a floor template per GT curve (cells floor in ≥ 60 % / open in ≤ 10 % of
  placements); where a template fits, real maps mostly use that curve.
- Code: `AreaBorders.Place` lays the curves first (largest first, anywhere their template fits,
  cells = ring or free cells behind it), then the cell pieces with the diagonal rule. Catalog:
  `border.diagIn/diagOut/curves` (format doc updated); 4 new outer pieces. The catalog script was
  missing decision 117's slope curve pieces (hand-added last session): now in the script.
- Tests: blocks may share a stored position (a curve's smallest x/z need not be its cell), so the
  tests check shared *cells* (`tests/.../BuiltBlocks.cs`).
- **demo.Challenge.Gbx** = `testdata/specs/border-walls-test.spec.json` (hand-chained, valid):
  every flat border piece (straight, square corners, diagonal pair, all 6 GT curves) — 6-wide into
  2-wide (2 × 2 inner curves), a 2-wide right 5 (inner 2 × 2, outer 3 × 3), a 3-wide left 3 (inner
  4 × 4, outer 2 × 2), 8-wide into 2-wide (inner 3 × 3), a 2-wide left 10 (diagonals, outer 4 × 4).
  **In-game verdict (user)**: "looks good", 8.10 done. Noticed: tracks randomly go super wide
  and tighten again; polishing for later, not this PR (plan, "Later").

### Next steps (session 28)

1. 8.21 tighter sloped turns, 8.18 turbo layouts ("fix it later"), then 9.x (9.16 curved slope
   step pieces near the end, 9.13/9.14 last, the PR's final check).
2. Fullspeed test seeds still 9, 10, 20 (borders are built, not generated: specs unchanged).

## Session 26

- Start: `git pull` refused again (shallow clone); `git fetch --unshallow` + fast-forward, as in session 25.
- The user uploaded their `demo.Challenge.Gbx` (identical to what `stepped-slope-test` builds) and
  clarified: the gap is at the **lower level**, where the slope start row ends at the **south end**,
  not at the top row's far end (the plan's guess). "The game appears to have no corner
  slope-to-level piece like the one that would be needed there"; check real maps.
- **8.22 done** (decision 118, generator 0.26.0). Data repo attached and extracted to the scratchpad
  (133 distinct Stadium maps from challenges and replays); throw-away C# dump + Python. The slope
  start row was shorter than the straight above it (decision 116's bottom wall ran on past it), so
  the ramp's side stayed open. Real walled maps: flush with the row above 192, shorter 59. Now the
  bottom row reaches as far back as the row above, in its side border, with the floor in front
  running to its end. A side effect: the demo now shows 8.20's curved inner piece.
- In-game test 2 (user): an improvement, but the curved piece now laid beside the slope start
  clashed with it (screenshot); the user fixed the map by hand (square corner, bottom wall, the
  start's side border). That is now the rule (decision 119, generator 0.27.0): the curved piece is
  never laid over a slope start, which was the only place it fit, so its layout code is gone.
- **demo.Challenge.Gbx** = `stepped-slope-test` rebuilt, identical to the user's fixed map. The user
  considers 8.22 done; they don't like that the curved pieces are never used → task 9.16.

### Next steps (session 27)

1. 8.10 smoother flat walls (with the flat DiagOut/GTCurveOut pieces), 8.21 tighter sloped turns,
   8.18 turbo layouts ("fix it later"), then 9.x (9.13/9.14 last, the PR's final check).
2. Fullspeed test seeds now 9, 10, 20 (decision 118).
3. **9.16** (user, end of session 26): the curved slope step pieces must get used somewhere; revisit
   near the end of the PR, before 9.14's final check.

## Session 25

- Start: `git pull` refused (a shallow clone of an older commit, not a real divergence);
  `git fetch --unshallow` showed the local branch was simply behind → fast-forward.
- User on the open question (flat corner vs running the top row back): "look at the real maps
  and do what's done most frequently"; "keep going until done or you need info; when unsure,
  use the real maps as reference".
- **8.19 finished** (decision 116, generator 0.25.0). Data work: data repo attached
  (`ToothyDev/TrackManiaMakerData`, 7z-extracted to the scratchpad), a throw-away C# probe
  (references Core; `MapReader`/`ReplayReader`; strip control characters from map names — one
  has a newline) dumped all 358 Stadium maps' blocks to TSV (map, name, x, y, z, dir), Python
  looked at slope row ends in the slope's frame (uphill = the facing, Right = turned right),
  only walled fields (a slope border within 2 cells). Results: start row shorter than the row
  above → that row's bottom wall over its end cell, a diagonal outer corner past it; top row never
  shorter than the row below; floor beside a top row mostly ends with the row → the top row runs
  back beside the floor before the turn and ends in its own side border.
- Areas whose sloped turn starts at the entry are one cell longer behind the entry: hand-made
  specs with such areas move by one (both demos: area z 3 → 2).
- **demo.Challenge.Gbx** = `testdata/specs/stepped-slope-test.spec.json` rebuilt. In-game check
  pending 👤: no gaps where the slope start row ends under the longer row, the top row's end at
  the turn's end, and the top row's start (now its sloping side border at the area's entry).

- **In-game test of `stepped-slope-test`** (user, end of session 25): "almost flawless
  wall-wise", one wall missing at one end of the slope end (top) row, next to a flat wall
  "occupying the same space". Which end (the entry end beside the platform-to-road, or the far
  end beside the flat border corner) was asked; the far end matches real maps exactly.
- **8.20 done** (decision 117): the 8 curved slope step pieces catalogued; the inner Bottom
  ones laid where real maps prefer them (tight descents only; no demo).

### Next steps (session 26)

1. 8.22: the gap at the top row's far end (user's screenshot: between the flat wall and the step
   walls). Investigate walled real examples (list them for the user), likely fix: the floor
   beside the top row runs to the row's end. Decide with the user.
2. 8.20 demo: none possible yet (the curve's spot only exists in tight descents the physics
   refuses at full throttle); the user was asked whether a look-only map is wanted.
3. 8.10 smoother flat walls (with the flat DiagOut/GTCurveOut
   pieces), 8.21 tighter sloped turns, 8.18 turbo layouts ("fix it later"), then 9.x (9.13/9.14
   last, the PR's final check).

## Session 24

- Start of session: the local branch had diverged from the remote (an older copy of the Phase 9
  commits with other hashes); the remote had all of it and more, so the local branch was reset to
  it. If `git pull` refuses again, compare before merging.
- `bank-gate-test` verdict (8.17): "the corners are there, works as expected".
- **8.19 done** (decision 115, generator 0.24.0). Measured with the data repo attached
  (`ToothyDev/TrackManiaMakerData`, extracted to the scratchpad; a throw-away C# probe dumped
  every Stadium map's blocks to TSV, Python looked at each slope wall piece's 3 × 3
  neighbourhood in the slope's frame). Rules: inner piece (DiagIn / CornerIn) in the shorter
  slope straight row's end cell, the longer row's wall over the gap (StraightBottom / top wall),
  outer piece (DiagOut / CornerOut) beside the longer row's end cell. 15 new catalog blocks, the
  slope border's new `steps` group; `CircuitSlopeCornerInLeftBottom` is the game's name for the
  missing `CircuitBorderSlopeCornerOutLeftBottom`.
- Sloped turn layout: each row as long as the band needs (the top row as long as the floor
  beside it); the steps get the pieces. Seeds changed (smaller footprints): fullspeed tests now
  use seeds 9, 2 and 10 (0 and 4 no longer find a 30 s track).
- The user offered to build a map with all the wall pieces for block data; not needed so far (the
  358 maps had enough), but useful if a piece's look/height needs checking.
- **In-game test 1 of `stepped-slope-test`** (user): width better, but the slope end row's low
  edge was open ("drops into nowhere") and other walls missing — my rule "open edges of slope
  end/start rows stay empty" came from counting all maps, many of which have no walls at all.
  Recounted over walled fields only: walls run under slope end rows and over slope start rows
  too. Fixed (every open edge gets its wall; a gap check over the built map finds none). Lesson:
  **when measuring wall pieces, count only fields that have walls.**
- **Open 👤**: the user wants the slope's own sloping side border at the top row's start instead
  of the flat curved corner (decision 113). Not possible while the band runs on beside that cell
  (the floor would be open behind the wall; the validator refuses it). Asked: keep the flat
  corner, or run the top row back along the approach to the area's start.
- **demo.Challenge.Gbx** = `testdata/specs/stepped-slope-test.spec.json` rebuilt (5 rows, 6 levels
  down, ~610 km/h). In-game re-check pending 👤. Only right-hand pieces are in it; the mirrored
  ones appear in generated fullspeed tracks with a climbing right turn.

- **In-game test 2** (user, end of session): most open areas closed and look correct, but gaps
  remain around places where a slope row starts (from flat) or ends: "there seems to be no wall
  piece for a slope beginning that is also a corner". Not fixed; the user's limit ran out.

- **Known open / broken at the end of session 24** (pushed as is, the user's limit ran out):
  1. 8.19 gaps (above; the user's in-game test 2).
  2. Fullspeed seeds after the wall fix (0–17 scanned): 0, 5, 6, 9, 10, 13, 16 find a 30 s track;
     only 16 has a sloped turn (a 3-row climbing left turn). Tests use 9 (bank), 0 (checkpoint in
     an area) and 16 (sloped turn). All 458 tests pass.

### Next steps (session 25)

1. **Finish 8.19** (see its plan note): study real walled maps for the end cells of slope start
   and end rows at a step (and the top row's start beside the flat approach, the flat curved
   corner the user dislikes); use the piece real maps use or avoid the situation (keep slope
   start/end rows flush with their neighbour; step only between straights). Rebuild
   `stepped-slope-test`, gap-check it (every slope cell side and every corner, not only empty
   cells), send it as demo.Challenge.Gbx.
2. 8.20 (curved slope border pieces), 8.10 smoother flat walls (with the flat DiagOut/GTCurveOut
   pieces), 8.21 tighter sloped turns, 8.18 turbo layouts ("fix it later"), then 9.x (9.13/9.14
   last, the PR's final check).

## Session 23

- **8.17 done** (decision 114). Measured (data repo attached, maps dumped with a throw-away probe
  in the scratchpad): banks shaped like ours (top row ending in the slope's side border) close
  each end of the top wall with `CircuitBorderSlopeDiagOut{Left,Right}Top` (17 of 24), beside the
  wall's end, at its y, facing uphill. Catalog: slope border `topLeft`/`topRight`. Decoration
  only; generator and specs unchanged.
- **demo.Challenge.Gbx** = `testdata/specs/bank-gate-test.spec.json` rebuilt (two banked hairpins,
  four corner pieces). **In-game test pending 👤**: are the wall ends closed, do the diagonal
  pieces line up with the top wall and the side walls?

### Next steps (session 24)

1. `bank-gate-test` corner verdict (user).
2. 8.19 (diagonal slope borders, staircase rows; the measuring probe of decision 114 is the
   starting point: `DiagIn`/`CornerIn` pieces at non-rectangular banks' top-row ends), 8.10 smoother
   walls, 8.18 turbo layouts ("fix it later"), then 9.x (9.13/9.14 last, the PR's final check).

## Session 22

- **8.16 done** (decision 113, generator 0.23.0). Measured first (user: "grab real examples
  from my uploaded maps"; data repo attached and dumped as in decision 112, throw-away probe
  in the scratchpad): fast runs (400–640 km/h) cross a descent's slope end 1–21° off along it
  (median 12°) while turning (radius ~15–110 cells) and stay on the floor; the approach runs
  on beside the top row, whose end there is closed by a flat border.
- Spec: a turn may slope, `{"right": 22, "slope": "down", "rows": 3}` (up: the same turn
  driven backwards). Rows = a rectangle along the turn's start heading, right beside the band's
  inside edge; the band takes the level of its side of the rows. The crest angle is
  acos(1 − (inside extra + ½) / R): shift the band to the outside for fast turns.
- Generator: in turning areas a drawn slope makes the first turn sloped (3 in 4), the size also
  chosen for the crest (`CrestFit`). Fullspeed seeds 0–11: 6 find a track (4–66 s), seed 4 has
  an uphill sloped turn; descents at 400+ km/h need size 14–21 and rarely fit on the map.
  Tests now use fullspeed seeds 0 (was 3 and 0) and 4.
- **demo.Challenge.Gbx** = `testdata/specs/sloped-turn-test.spec.json` (hand-made with a
  throw-away chaining tool): two turbos, a right turn of size 22 going down 3 rows (4 levels)
  at ~450 km/h, a launch into the finish. **In-game test pending 👤**: does the car stay on the
  floor over the top edge, do the walls close (top row's near end = flat border)? → yes (see Next steps).

### Next steps (session 23)

1. `sloped-turn-test` verdict (user, session 22): stays grounded at full throttle at a slight
   enough angle, walls closed; a bit large (the user can turn much tighter) but fine for now;
   the slope start row's end wall should be the diagonal downward piece (→ 8.19).
2. 8.17 corner walls with 8.19 (diagonal slope borders, staircase rows), 8.10 smoother walls,
   8.18 turbo layouts ("fix it later"), then 9.x (9.13/9.14 last, the PR's final check).
2. Fullspeed test seeds now 9, 10, 20 (decision 118).
3. **9.16** (user, end of session 26): the curved slope step pieces must get used somewhere; revisit
   near the end of the PR, before 9.14's final check.

## Session 21

- **User's in-game verdict on `banked-area-test`** (replay 17.64 s = the model's 17.64 s): walls
  right except the bank's missing **corner wall pieces** (→ new task 8.17); the sideways descent
  is **way too big** for its speed and the area **way too wide**, most of it not needed (→ 8.16);
  the banked hairpin a bit too big, "might be alright".
- **8.15 done** (decision 111, generator 0.22.0): a banked turn may carry a banked turbo
  (`"floor"`) or checkpoint on the slope straight the line runs along just past the turn's end.
  Catalog: the area slope's new `bank` group (`circuit-bank-straight`, the two banked turbos and
  checkpoints); the block is turned to match the bank straight's bank ends (so a left hairpin
  takes the `-left` blocks, the wrong one is refused naming the right one). Fullspeed weighs
  them 1 each against the top wall's 8 (≈ a quarter of banked hairpins).
- Fullspeed seeds: 11 no longer finds a track; tests use 3 (34 s, banked hairpin) and 0 (area
  checkpoint, slow: ~280 s with 3 parallel). Only seeds 0–6 were scanned (0, 3, 4 find one).
- **demo.Challenge.Gbx** = `testdata/specs/bank-gate-test.spec.json` (hand-made with a throw-away
  chaining tool, 18.8 s, valid): a left banked hairpin with a banked checkpoint, then a right
  banked hairpin with a banked turbo, a launch into the finish. **In-game test pending 👤**: are
  the banked checkpoint and turbo the right way round (tilted with the bank, facing along it),
  does the car pass through them, does the turbo fire?

### Next steps (session 22)

1. `bank-gate-test` verdict (user, session 21): tilts right, checkpoint fine, replay 18.81 s
   vs the model's 18.79 s. Turbo layout measured (decision 112): real maps mix single cells,
   partial and full-width strips, on the flat and on banks → new task 8.18 (the user: "fix it
   later"). Dump method in decision 112 (data repo cloned to /home/user/trackmaniamakerdata).
2. 8.16 (with the user's size feedback), 8.17 corner walls, 8.10 smoother walls, then 9.x
   (9.13/9.14 last, the PR's final check).

## Session 20

- **7.9 done** (decision 109, generator 0.20.0). Replays: on the block before a banked road
  corner drivers are as fast as in it (median difference −13…+4 km/h, 12 corner types). Plain
  road where the racing line already bends into a curve takes that curve's measured top speed.
  Follow-on: the driver who can't brake over a crest flight also allows for the speed the drop
  adds. `min-speed-test` 63.0 → 56.3 s with one new, recorded error (a tilt-transition hop over
  a GT5 at 331 km/h; tilt transitions throw most fast cars in the replays).
- **8.9 done** (decision 110, generator 0.21.0). Measured in the user's maps/replays (data
  repo attached, dumped with a throw-away C# probe, Python per question): banks are **banked
  turns** — the car enters from the flat floor over the slope start, turns 36° (median, up to
  85°) on the bank and comes back down; the bank sits on the turn's outside. So:
  - `{"left": 9, "bank": 3}, {"left": 9}` = a **banked hairpin**: the rows at the first turn's
    end (up to the band's outer edge) are a slope start + straights rising outwards, as wide as
    the floor there, with the new top wall `circuit-border-slope-straight-top` and the slope's
    side borders. The line (the turn) rides up and back.
  - `{"straight": 18, "slope": "down", "side": "right", "rows": 2}` = a **sideways slope**:
    rows beside the band after a one-cell shoulder, a band at the new level beyond; the line
    changes lanes (half cosine). Slope ends crossed sideways are still crests: ~20 cells
    needed at 290 km/h, 25+ at full speed → the generator never gets one in at full speed
    (task **8.16**: go down while turning instead, as real maps do).
  - First try (dropped): a bank beside a straight, lane change up and back — 25+ cells at speed,
    not a real pattern.
  - Physics: per line point the row it is on (`LineRow`); crest curvature = the row's own ×
    (crossing rate)², 0 on slope straights (planes).
  - Fullspeed: 12 of seeds 0–23 find a track, 6 with a banked hairpin; ~179 s per found track
    (was 79 s) — slower; worth a look if it bothers the user (11.x).
- **demo.Challenge.Gbx** = `testdata/specs/banked-area-test.spec.json` (hand-made with a
  throw-away chaining tool, 17.6 s, valid): start → 2-level sideways slope down over 18 cells
  (138 → 402 km/h) → banked hairpin (3 rows) at 400–520 km/h → launch into the finish.
  **In-game test pending 👤**: do the bank and the sideways slope look right (walls, no gaps),
  does the hairpin drive like a real banked turn, does the sideways slope feel gradual enough?
  Also useful: a replay of the run.
- Not done in 8.9 (→ 8.15): banked turbos/checkpoints on banks; the diagonal/corner slope
  borders real banks also use.

### Next steps (session 21)

1. The user's in-game verdict on `banked-area-test` (fix what they find).
2. 8.10 smoother walls, 8.15, 8.16, then 9.x (9.13/9.14 last, the PR's final check).

## Session 19

- **8.14 done** (decision 108, generator **0.19.0**). The model braked before the
  platform-to-road (650 → 465 km/h) for the diagonal behind it; no driver does (0 of 102
  fast passes in the replays). Now: no braking before/in a launching block, no braking in
  the air (crest flights: the driver brakes before the crest), new `physics.landing-speed`,
  diagonals count like curves for landings. The diagonal's own limit was fine.
- Fullspeed: `maxTransitions` 4 + new `lastIntoFinish` (user's idea: full-speed maps end with
  platform-to-road into the finish). 12 of seeds 0–23 find a track, ~79 s per found track.
  With only 2 transitions (platform all the way) no seed made 30 s: the car keeps
  accelerating, turns get wider than the map. **User: speed draining with wallrides, quarter
  pipes, tight turnarounds belongs to the prefab rework (10.1)**; a note is in the plan.
- Found, not fixed: **7.9** (road before a banked corner gets a flat-road limit; the model
  brakes needlessly there). Ask the user whether it's part of this PR.
- Memory: a fullspeed search at 700+ km/h fills GBs with cached area layouts
  (`laidOut` in the generator; ~3 GB per run on failing seeds). Run at most 3 seeds in
  parallel in a 16 GB container. Not fixed (bounded per run, fine for single runs).
- Replays: the data repo was attached and extracted to the scratchpad (`add_repo
  ToothyDev/TrackManiaMakerData`, see below). Probe: a C# console project dumping all
  samples (file, time, block under the car, velocity, position, gas, brake, steer) to TSV,
  then Python scripts per question.
- **demo.Challenge.Gbx** = `testdata/specs/launch-finish-test.spec.json` (fullspeed seed 18,
  30.8 s): start, platform (2 areas), platform-to-road at ~400 km/h onto straight road,
  slopes with a 211 m jump over a valley, 2 wallrides, back onto the platform (6 areas up to
  614 km/h), platform-to-road into the finish. **User: "it actually works"** — the first
  launch lands clean on the turbo ("works super well"); their replay shows two jumps 0.4 s
  apart (hop ~75 m onto the slope's foot, then ~185 m off its crest), as the model has
  them (49 m + 211 m): no model issue. Finish nice but a bit dragged out;
  both wallrides impossible at 340 / 308 km/h (no max entry speed) → noted in 10.1.

### Next steps (session 20)

1. **8.9** banked areas + sideways descent,
   8.10 smoother walls, then 9.x (9.13/9.14 last, the PR's final check).

## Session 18

- **11.1 done** (decision 106): only exact changes, so every seed gives the **same spec as
  before** (checked byte for byte on 30 specs: fullspeed 2, 5, 6, 8, 18, 23; tech, dirt,
  untyped 0–7 each; and 43,906 real area layouts hashed old vs new). Generator version
  stays 0.17.0, no test or demo changed.
  - The big one: every time the walk looked for a next piece it laid out 18 area shapes,
    also when the track ended on road where no area can attach (98 % of all layouts).
    Now they are still drawn (same random numbers) but only laid out where one fits.
  - Also: area layouts cached per run; `AreaLayouts.Lay` ~1.9× faster (band marking skips
    repeats, border ring without LINQ); physics solves the curve-speed iteration once per
    radius, looks block physics up once per piece; `PhysicsCurve.At` on arrays.
  - Timings (old → new, Release build; seeds 6–23 ran 4 at a time, both versions alike):

    | Run | Old | New |
    |---|---|---|
    | fullspeed seed 2 | 5.4 s | 2.6 s |
    | fullspeed seed 5 | 46.7 s | 8.5 s |
    | fullspeed seed 6 / 8 | 150 / 132 s | 26 / 26 s |
    | fullspeed seed 18 / 23 | 30 / 31 s | 9 / 9 s |
    | fullspeed seed 0 (finds none) | 141 s | 25 s |
    | tech / dirt / untyped | 0.6–3.6 s | 0.4–3.2 s |
    | `dotnet test` (399 tests) | 1 min 59 s | 1 min 29 s |

    (Session 17's "~6 min per failing seed" was an overestimate: 141 s measured now.)
  - Left: the physics is now ~70 % of generation (racing line + speed passes, ~0.2 µs per
    line point each, no hot spot). An incremental simulation (only the new piece) would
    change the numbers slightly, so the tracks: not done.
- **Why fullspeed seeds fail** (counted per rejected candidate, seeds 0, 9, 13): ~90 % is
  the 65 % platform share. Half: not on the platform by 7.5 s (opened with a long road
  curve, then the search wastes its budget on the last pieces before 7.5 s). Half: left
  the platform again (often straight away) and the road after it dilutes the share.
  Smaller budgets with more start spots (100 × 750, 300 × 250) change nothing: 6 of seeds
  0–23 find a track either way. → new task **11.2** with options (a)–(d) for the user.
- Method (throw-away, scratchpad): `dotnet-trace` (`dotnet tool install -g dotnet-trace`)
  for a first look — it over-reports GC here, so the real split came from temporary
  `Stopwatch` counters in the generator; a small console project replayed the 43,906 layout
  requests of seed 5 (dumped from the generator) to time `Lay` and hash its results;
  the old code built in a `git worktree` for side-by-side runs.

- **11.2 done** (decision 107, generator **0.18.0**; the user let Claude choose): for the
  first half of the run, fullspeed tries the pieces leading onto the platform first, then
  those staying on it (areas); nothing else changed (same rules, same validator). Applies to
  types with `minShare` + `maxTransitions` on the same surface, i.e. fullspeed only; dirt,
  tech, untyped are byte-identical.
  - Seeds 0–23: 6 → **13** find a track (1, 2, 3, 5, 7, 8, 13, 14, 18, 19, 21, 22, 23);
    cost per found track 95 s → 37 s. Tried and rejected: stay-only (7), first third /
    75 % (10 / 10), a random 0–4 s road run first (8).
  - Stats (means, before → after): on areas 42 → 50 % of the distance, areas 3.7 → 4.2,
    area turns 2.0 → 2.8, avg 314 → 318 km/h, top 542 → 561 km/h, piece kinds 11.8 → 12.6,
    stunts 4.2 → 2.8. Trade-off: the platform now always starts right after the start
    block (road lead 1.6 s; was 1.6–7.1 s).
  - Fullspeed tests use seed 23 (6 s, a checkpoint inside an area).
- **demo.Challenge.Gbx** = `testdata/specs/platform-first-test.spec.json` (fullspeed seed 23,
  0.18.0, 32.5 s): start, straight down onto the platform, 4 areas (turbo strips, a checkpoint),
  off by `platform-to-road`, road curves and slopes to the finish. In-game check 👤 (optional):
  does the new style feel right? **User's verdict: "looks good"**, except the car gets
  "launched into orbit" by the `platform-to-road` exit → that is **8.14**, next session.

### Next steps (session 19)

1. **8.14** launch landing, **8.9** banked areas + sideways descent, 8.10 smoother walls,
   then the older lists below.

## Session 17

- **8.12 + 8.13 done** (decision 105, generator 0.17.0), measured on the user's 486 replays
  (throw-away C# probe: every pass over `StadiumCircuitSlopeEnd` / `StadiumPlatformToRoadMain`,
  heading vs the block's axis, free fall = vertical acceleration < −15 m/s²):
  - New error `physics.area-takeoff`: no flight may take off inside an area. Real
    full-speed maps cross slope ends sideways (hops ≤ 0.7 m); straight on they fly 94–141 m.
  - Physics block field `launch` (rise per metre): `platform-to-road` 0.057, only leaving
    through its upper (road) end; the existing landing / gate rules judge the flight.
  - All three area demos now fail (`physics.landing` at their last platform-to-road into
    a GT curve; the sloped two also `physics.area-takeoff`); tests expect exactly that.
- Fullspeed generation got much harder: of seeds 0–11 only 2 (15 s), 5, 6 find a 30 s
  track; tests use seed 2 only.
- **demo.Challenge.Gbx** = `testdata/specs/launch-test.spec.json` (fullspeed seed 2, 30.7 s):
  in-game check 👤: does the car fly off the platform-to-road (piece 10, 464 km/h) about
  79 m and land cleanly before the diagonal / GT5 curve?
- **User: next 11.1 generation speed, then 8.9 banked areas incl. going down slopes
  sideways** ("kind of a major map feature"); the plan says so at the top.

### Next steps (session 18)

1. **11.1** generation speed (also: why most fullspeed seeds give up after ~6 min).
2. **8.9** banked areas + sideways descent (measure the pieces leading onto slopes sideways).
3. 8.10 smoother walls, then the older lists below.

## Session 16

- User's in-game verdict on the 8.11 fix (`sloped-area-test`): "does everything
  concerning walls nicely now".
- User: clear the older backlog first → **8.7 before 8.12**.
- **8.7 done** (decision 104, generator 0.16.0): area path step
  `{"straight": 1, "checkpoint": "platform-checkpoint"}` puts the gate on the one floor
  cell the line passes (the rest of the row stays `circuit-base`). Catalog area field
  `checkpoints` (a list: the user wants it to work for **banked areas** later, 8.9 lists
  `platform-checkpoint-left/right` there). Physics: `DrivingLine.Gates` (checkpoint/finish
  pieces + area gates) for gate-overflight and the free-wheel engine reset.
  `track.checkpoint-unreachable` covers areas with a gate.
- Fullspeed test seeds 0, 9, 14 → **1, 2** (quick, ≥ 30 % on areas; seed 9 finds no track
  any more); the sloped-area test uses seed 0. Seed scan: 1, 2, 0, 5 take 15–27 s.
- **demo.Challenge.Gbx** = `testdata/specs/area-checkpoint-test.spec.json`
  (`sloped-area-test` with its two one-cell checkpoints moved into the areas; 31.85 s,
  valid, no warnings). **User's in-game verdict: "the checkpoints are nicely right where
  they belong, and work".** New from that test → **8.13**: `platform-to-road` always
  launches the car (a ~30 cm step between the surfaces); the physics doesn't see it.

### Next steps (session 17)

1. **8.12** downhill entry (physics must flag the take-off first), **8.13** the
   `platform-to-road` launch (measure it in the replays first).
2. **8.9 banked areas** (checkpoints included), **8.10 smoother walls**. **11.1** generation speed.
3. The older lists below.

## Session 15

- **8.11 done** (decision 103): the wall gap in `sloped-area-test` was piece 3's 2-wide
  floor running into the *end* of piece 4's slope side wall (`CircuitBorderSlopeEndLeft`
  at (15, 11, 9)): the 3-wide slope sat one cell off (shift 1). No flat border can go there
  (the cell is the slope's wall), so it is now an error, `geometry.open-edge`
  (`Validation/Checks/AreaEdgeCheck.cs`, rule in `AreaBorders.FloorBesideSlopeWalls`), and
  generator 0.15.0 refuses such joints while placing (`Walk.OpenEdge`).
- Fullspeed test seeds 0, 5, 9 → **0, 9, 14** (seed 5 finds no track any more with the
  new rule). All 385 tests pass, ~5 min.
- Demo fixed: piece 4 without shift (x 15 → 14); slope lines up with the area. New tests:
  the old joint is rejected; built area demos have no floor side open (a block beside
  every floor cell at its level, never a slope wall's side).
- **demo.Challenge.Gbx** = `sloped-area-test` again: in-game re-test pending (the joint
  into the downhill slope should now be walled).
- Found with a throw-away scratch program that builds a spec and prints the blocks per cell
  as an ASCII map (quick to redo: `TrackBuilder.ToBlocks` + group by x/z).

### Next steps (session 16)

1. **8.12** downhill entry (physics must flag the take-off first), **8.13** the
   `platform-to-road` launch (measure it in the replays first).
2. **8.9 banked areas**, **8.10 smoother walls**, 8.7. **11.1** generation speed.
3. The older lists below.

## Session 14

- **7.8 done** (decision 102): new physics field `slopeGravity` = 30 m/s² — slopes pull
  the car along the road harder than free fall (24, still used for flights and crests).
  Measured from 712 replay samples on straight slope blocks (full gas, on the ground),
  checked on 94 whole climbs (median error +1.2 km/h at the top; 24 gave +4.7).
  Demo slope: 138 → 114 km/h now (was 138 → 169; in-game 105).
- Consequences: fullspeed generation is slower (12 of seeds 0–23 within 5 min; quickest
  5, 9, 0, 8); test seeds moved (fullspeed 0, 5, 9 — 9 has a sloped area; untyped
  wallride 10 → 4); `platform-area-test` area speed bound 150 → 120.
- Method (throw-away, scratchpad): C# console project referencing Core dumped every Stadium
  replay sample (speed, sine of the velocity, acceleration, vertical acceleration,
  gas/brake/steer, block under the car via `BlockShapes.Place`) to CSV; Python fitted it.
- Optional for the user: a replay of the `sloped-area-test` run would show whether the
  concave bottom transition costs extra speed (model 114 vs in-game 105 km/h).

### Next steps (session 15)

1. **8.11** wall gap, **8.12** downhill entry (physics must flag the take-off first).
2. **8.9 banked areas**, **8.10 smoother walls**, 8.7. **11.1** generation speed matters
   more now.
3. The older lists below.

## Session 13

- User: the survey file stays as it is; smoother walls on turns wanted → new task **8.10**.
- **8.8 done** (decision 101, generator 0.14.0): area path step
  `{"straight": n, "slope": "up"|"down"}` = rows of slope start / straights / end across the
  whole width, flat to flat, with `CircuitBorderSlope{Start,Straight,End}{Left,Right}` beside
  them (six new catalog blocks, weight 0; catalog area field `slope`). Physics follows the
  rows' heights (line knots). Fullspeed never lays single slope pieces any more.
- Measurements came from the user's maps (`ToothyDev/TrackManiaMakerData`; the session had
  to ask the user before attaching it). Tool: a throw-away console program dumped all
  Stadium maps (challenges + replay maps, 358 distinct) to JSON, then a Python script
  counted each block's 3 × 3 neighbours in its own frame (offset, neighbour, dy, relative
  direction). Quick to redo; results in decision 101 and plan 8.9.
- **demo.Challenge.Gbx** = `testdata/specs/sloped-area-test.spec.json` (hand-made from
  `platform-area-test`: its one-cell slope lines replaced by a 2-wide slope up 10 levels and a
  3-wide slope down 4, 30.2 s, valid, no warnings). In-game test pending: do the slopes and
  their walls look and drive right?

- **User's in-game verdict** on the sloped demo: "looks better", four issues, all tracked in
  the plan: **8.11** a wall gap at the joint into the first downward slope (2-wide area into
  the 3-wide slope top; you could drive off); **8.12** going straight onto a downward slope
  the car flies far — real maps take the transitions sideways while turning, never taking
  off (the physics didn't flag it either); **8.7** checkpoints are still one-cell necks
  between areas (known, the generator has no area checkpoints yet); **7.8** the car can't
  hold speed uphill: 143 → 105 km/h on the first slope in-game, the simulator says
  138 → 169 (it accelerates uphill) — the slope climbing model is wrong.

### Next steps (session 14)

1. **7.8** slope climbing physics (measure from replays; it changes which tracks pass),
   **8.11** wall gap, **8.12** downhill entry (physics must flag the take-off first).
2. **8.9 banked areas** (measure how banks are entered from flat floor first; Top/Bottom
   borders measured already), **8.10 smoother walls** (diagonal / GT curve borders), 8.7.
3. The older list below (9.13 rest, 9.9–9.12, 9.5, 10.x, 11.1).

## Session 12

- User's in-game verdict on the area demo (seed 1): "really impressive". Problem → **8.8**:
  slopes are one-cell lines between areas and have no sloped border walls.
- **Done, pushed** (decision 99, generator 0.13.0, 372 tests):
  - Generator: a finish that makes the run shorter than the wanted time is refused (the
    59.75 s bug from session 11).
  - 9.13 part 1: `platform-turbo-up/down`, `circuit-turbo-down`, `platform-checkpoint-up/down`;
    **banked platform** = platform slope driven across: connector pair
    `platform-bank-left/right` (script options `bank` + `high`, checked against the survey:
    every joint left-to-right), `circuit-bank-straight`, `circuit-slope-turn-low/high-west/east`,
    `circuit/platform-turbo-left/right`, `platform-checkpoint-left/right`. Physics: bank height
    14.25 m, turbos 1. Coverage: 63 pending (9.13: 49).
  - Wallride test seeds moved (8 → 10; 0–19 → 20–39): the new blocks change the draws.
- **demo.Challenge.Gbx** = `testdata/specs/banked-platform-test.spec.json` (hand-made):
  up a slope, turn onto the bank, banked turbo + checkpoint, off the top, then
  `platform-checkpoint-up`. User: tilt and checkpoints right, but flat → slope without
  slope start/end is "a no go". Fixed (17 pieces, slope start/end added, no warnings);
  re-test: "drives well, all good".
- **Decision 100** (user): rough joints (incline mismatch) are now an **error**, not a warning.
- Not in fullspeed yet (they would be one-cell necks): wait for 8.8 (sloped/banked areas).

### Next steps (session 13)

1. **8.8 sloped (and banked) platform areas** + `CircuitBorderSlope*` walls: measure in the
   user's maps how slope rows sit side by side (survey: side-by-side `CircuitSlopeStart`
   crossed 388 times, `SlopeStraight` 1589) and where the sloped borders stand.
   **User: the transitions (slope start/end) must span the whole area width too** — one
   transition piece into a 3-wide banked area is "hardly drivable". See plan 8.8.
2. Rest of 9.13 (see plan), 8.7, then the older list below.

## Session 11

Done and pushed:

- **8.6 border walls** (decisions 95, 96). First try `StadiumPlatformWallBorder` was the
  wrong wall (user). Now every area is ringed by `StadiumCircuitBorder` Straight / CornerIn
  / CornerOut, measured from the user's maps (they sit *outside* the floor, facing it;
  mostly banked wall, 2 levels tall). Areas reserve the ring beside their sides
  (`AreaLayout.Ring`); the builder picks the pieces for the whole track at once
  (`Core/Areas/AreaBorders.cs`) and closes the rows at area ends wherever free, so width
  changes are walled too. User's in-game verdict on the first ring version: "looks really
  good, corners mostly right"; the width-change gaps are fixed since (not yet seen in-game).
  Funny rare case the user wants kept: the start can sit inside a later driving area.
- **Turbo strips** (decision 97): area path step `{"straight": 1, "floor": "circuit-turbo"}`
  = turbo across the whole width (catalog area field `strips`); the physics starts the turbo
  where the area's line reaches it (`PrefabVariant.LineEffects` → `LinePoint.Effect`).
  Generator 0.12.0: types that lay areas no longer place strip blocks as one-cell necks;
  fullspeed `circuit-turbo` 10, `platform-turbo` removed. Fullspeed test seeds 1, 12, 13.
- **Test / demo track**: `testdata/specs/platform-area-test.spec.json` = fullspeed seed 1
  (areas 2 → 3 → 6 → 2 wide, turbo strip in the 6-wide one). **demo.Challenge.Gbx built from
  it — in-game test pending** (check: walls at the width changes, the turbo strip).
- **9.14 check** (decision 98): `data/catalog/Stadium.coverage.json` + test
  `EveryBlockInTheUsersMaps_IsCatalogued_Excluded_OrPending`. 146 catalogued, 73 excluded
  (decoration / support / terrain / multilap), **74 pending** (9.13: 60, 9.5: 7, 9.15 tubes:
  7). 9.14 is done when pending is empty (then make the test forbid pending entries).
- Survey file question (user): recommended keeping `data/raw/stadium-survey.json`; offered
  one-line-per-block formatting. No answer yet.

**Not pushed (half done, discarded — redo in the next session):**

1. `StadiumPlatformTurboUp` as catalog block `platform-turbo-up` (script `BLOCKS` entry
   before `StadiumPlatformTurbo`, surface `0,0,0 South` / `0,2,0 North`, directional; the
   survey backs both ends, 18/19 crossings) + physics `turbo` 1 (`estimate`, decision 89:
   all measured turbos boost the same) + drop it from `pending`. Adding it changed untyped
   generation and made two seed-dependent tests fail
   (`ManySeeds_GiveValidTracksOfTheRightTime(60, 2)`: 59.75 s for 60;
   `PrefabsWithAMinimumSpeed_AreStillPlaced(8, wallride)`).
2. The 59.75 s case is a **real generator bug**: once the finish is added the whole run can
   be a bit shorter than the unfinished one (racing line changes near the end). Planned fix
   in `Walk.Extend`: when `isLast`, reject a finish whose run is under `seconds` (Pop and
   try another), bump the generator version, re-check seeds.

## Next steps (session 12)

1. ~~User: in-game test of demo.Challenge.Gbx~~ — done (session 12): "really impressive".
   Problem found → new task **8.8 sloped platform areas** (slopes are one-cell lines, no
   sloped border walls).
2. Redo the two "not pushed" items above.
3. **9.13 — ask the user first**, the survey shows three groups of the 60 pending pieces:
   - clean: `PlatformTurboUp` (above); `CircuitTurboDown`, `PlatformTurboDown`,
     `PlatformCheckpointDown/Up` have the same geometry but too few measured crossings
     (< 12): add as `unconfirmed`, or ask the user for an in-game check?
   - **tilted (banked) platform**: Turbo/Checkpoint Left/Right — the car crosses them 2–4 m up
     in the level above (the surface rises a level across the cell). Needs a new connector
     type pair (like the banked road's Left/Right clips) and physics for a banked platform.
   - **quarter pipes / walls**: `CircuitLoopStart`, `PlatformLoopEnd`, `GTCurve3Wall1/2/4`,
     `PlatformWall1/2/4`, `WallPub2`, `PlatformWallBorder` — the car rides on the wall; the
     physics can't model that. Belongs with 10.1 (wallrides off the platform).
   - sloped circuit borders (`CircuitBorderSlope*`, 0–19 crossings each): borders for
     sloped areas, which don't exist; `PlatformRoad` (smart road with `StadiumTubeRoadClip`
     → with 9.15 tubes); `PlatformSlope2Straight`, `PlatformBiSlope2End`,
     `PlatformToRoad` (thin platform set: its surface is at the cell floor, not 6.7 m up —
     needs its own surface type); `CircuitHole`.
4. **8.7** checkpoints on the racing line inside areas (user's bonus, part of this PR).
5. Diagonal / GT curve border pieces for smoother walls on turns (ask the user).
6. 11.1 generation speed (fullspeed: many seeds find no 30 s track).

Tools used this session (throw-away, in the scratchpad, not kept): C# console projects
referencing `TrackManiaMaker.Core` to (a) analyse block neighbourhoods in the user's maps
(`MapReader`), (b) histogram car positions inside blocks from replays (`ReplayReader`),
(c) generate/validate seeds and print per-piece metres/speeds, (d) render a built map's
platform level as ASCII and list empty cells touching the floor (gap check).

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
