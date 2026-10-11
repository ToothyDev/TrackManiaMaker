# Plan

Open work only. Finished phases are in `docs/archive/plan-done.md`; decisions in `docs/decisions/`.
A session takes the task **Next up** names (or the first unchecked one), reads its handoff if it has
one, does it, ticks it, and moves a finished phase to the archive. Task ids are stable: never renumber;
new tasks get the next free id (e.g. `13.1`), splits get a letter (`12.3b`). Backlog items keep their `L` id
when they become a task (say "from L7").

**Next up:** nothing scheduled: pick the next task from the backlog with the user.

## Backlog (not scheduled yet)

- **L1** Stunt combos from 10.9 (user, session 60: "the only ones worth adding (for now)", not in the Phase 10 PR; numbers and
  method in decision 177; one real example of each in `demos/stunt-check/demo.Challenge.Gbx`, the trimmed copy):
  - **Pipe down into a road loop** (10 maps): the car comes over a loop end and down a platform quarter pipe straight into
    a road loop half (~3 levels down). Example: "Standortfaktor" (#6 in the demo).
  - **Pipe U-turn, then a ramp (+ ring)** (pipe stunt then a ramp: 62 maps): a U-turn over a loop end that drops
    straight onto a small circuit ramp, often then through a vertical ring checkpoint. Example: "Raiders of Rampage" (#3).
  - **Road loop up onto a pipe** (24 maps): a road loop half whose exit runs up a loop end and down a quarter pipe, ~3
    levels up onto the platform. Example: "Nitro_GO_45 easyer" (#5).
  Each its own task: measure how the user's maps build and drive it first (as 10.7), then a prefab or area step.
- **L2** Gap loop arrows (found in 10.7f, decision 164): real maps put the game's `SignUp.bik` on a gap loop up's entry column
  (8 rides, 4 maps; downloaded up arrows in 12 more) and `SignDown.bik` on a gap loop down's exit column (3 rides). Was
  held back for the lane-swap arrows, which are done (10.7f); nothing lays these two yet.
- **L3** Open road ends look abrupt (user, session 53, not in the 10.7 PR): road pieces with an open end (e.g. a floating
  finish) are built as their "attached" version, ending abruptly, where the game would use the "unattached" version
  whose open edge has a grate. Find how the game picks the unattached look (block variant or flag, GBX.NET) and use it
  wherever a road end joins nothing.
  Found (session 61, 132 of the user's Stadium maps vs 40 generated seeds): a map stores **no** road clip blocks (its
  `IsClip` blocks are only grass/dirt/water terrain), and a classic road block with an open end (finish, checkpoint,
  slope, ramp, curve) is stored exactly as when joined: variant 0, sub-variant 0, same flags as ours (finish entered
  by a jump: 30 in real maps, all variant 0). The only stored difference is the "smart" road (`StadiumRoadMain`,
  dirt, platform road, …): a free end makes it the dead-end variant 1 (3 of 4 sides free), not the straight's 3 —
  and no generated track has a smart road with a free end. So the map file can't make a classic block look
  unattached; waiting on the user for which demo and which piece showed the abrupt end.
- **L4** AI mode: agent-facing docs for the spec + validator errors; MCP server wrapper.
- **L5** Scenery (castles, trees, airships, …; ground only): blocks around the track, not driven. Today all 50 are
  excluded as `decoration` in `Stadium.coverage.json` (decision 136). The rest of the old item is done or tracked
  elsewhere: platform floors and walls are laid by the platform areas (Phases 8–10), the grass checkpoint is L16.
- **L6** Other TMUF environments (bonus) — catalog + physics data per environment.
- **L7** Area width polish (user, session 27, not in the 8.x/9.x PR): tracks randomly go super wide
  only to tighten again right after. Smooth the widths chosen for consecutive areas.
- **L8** Sloped turn's top row along the whole run-up (user, session 28, after the in-game test of
  8.21; quality of life, not in the 8.x/9.x PR): beside the run-up a long strip of slope end
  pieces seems to invite you down, while the part you take comes a few hundred metres later.
  Cause: decision 116 runs the top row back beside the floor as far as that floor goes (real
  walled maps: the floor ends where the row ends 162 of 224). Options: (a) start the row a
  little before the turn, its end closed with the flat border (decision 113's look; real maps
  62 of 224); (b) run it back at most 2–3 cells, then as (a) — suggested; (c) only shorten
  the demo's run-up.
- **L9** Banked turbos too high on the bank (user, session 30, in-game test of 8.24's
  `bank-turbo-shapes-test`; not in the 8.x/9.x PR): the user drives lower on the bank; reaching
  the turbos takes a much wider curve than that speed needs. The area's line rides up to the
  bank's row at the hairpin's end (decision 111), a real line cuts lower. Let the line (and so
  the turbos) sit lower on the bank, e.g. from replays of banked hairpins at speed.
- **L10** Street bumps in the track types (from 9.21, decision 133): the types' smallest weight (1) gave
  tech ~2 bumps per 30 s track, ~40× real maps, so no type lists them. Needs finer type weights
  (e.g. every weight of a type scaled up) — part of sorting out the type weights after the 8.x/9.x PR.
- **L11** Air resistance in flights (user, session 32, from 9.19; not in the 8.x/9.x PR): the model flies
  without drag (decision 76, "the longest flight"), so jumps come out 12–16 % long against the
  user's replay of `jump-test` (low ramp at 514 km/h: 308 m vs 276 m; the car loses ~6 m/s²
  horizontally at 500 km/h, ~3.3 at 410, about v² × 0.0003/m). Measure drag (and gravity in
  flight, ~25 m/s² there vs the table's 24) over the replays' flights, add them to the physics
  table and the flight model, then re-check `jump-short`'s 90 % margin (it covers the overshoot
  today) and the landing angles. Note: since decision 183 `jump-test` itself fails `physics.landing` (both jumps land
  too close to the next curve to settle), so compare against the replay, not a fresh build of it.
- **L12** GT5 road curve too slow in the model (user, session 32, replay of `jump-test`; not in the
  8.x/9.x PR): piece 9 (`road-curve-gt5`, right after jump 1's turbo) — the model brakes to its
  391 km/h limit, the user went 441 → 492 km/h through it at full throttle all the way to jump 2:
  "a little sketchy but absolutely doable as a human driver by taking a racing line". The curve
  limit comes from the centre line; a racing line (cutting the curve) allows more. Check the GT
  curves' limits against replays taken flat out (racing line, not the lane centre). The banked
  area's gap in the same replay (model 644 km/h, user 493) is the user's driving, not the model:
  draw no conclusions from it. Since decision 183 the landing before this curve (35 m, needs 61 to settle) is refused,
  so generated tracks no longer reach it this way; the curve limit question itself is still open.
- **L13** Drift (user, session 30; not in the 8.x/9.x PR): above ~500 km/h, or in some situations below
  it (e.g. entering a slope while turning fast), the car starts to drift, which limits how hard
  it can turn. The physics has no drift yet; above ~500 km/h the smallest turn it allows
  (curve speed, `TurnFit`) should be more conservative. Measure from replays (grip against
  speed above 500 km/h, slope entries while turning).
- **L14** Dirt track generation (user, session 40): dirt tracks as a whole, with "lots of icky rules, like
  that one bridge piece having to go over a very particular type of hill" (the hill wave over a
  2-cell `StadiumDirtHill` ridge). Includes laying dirt terrain (a `StadiumDirt` patch ringed by
  `StadiumDirtBorder`, hills), which the wavy dirt blocks (`dirt-wave1`, `dirt-wave2`,
  `dirt-hill-wave`) and `StadiumRoadDirtToRoadGrass` need: on bare grass they clip into the ground.
  Their shapes and the terrain found in the user's replay of the showroom map are in decision 135
  (`testdata/replays/unused-blocks.Replay.Gbx`).
- **L15** Multilap start/finish (`StadiumRoadMainStartFinishLine`; user, session 40: "might be possible
  later, maybe we can make it work"). The tool makes point-to-point tracks today.
- **L16** Grass-driven routes (user, session 40: "more difficult to make work … maybe later, not now"):
  the track leaving the road and driving on the grass. The pieces: the smart road shapes the
  generator never uses (variants 0 and 1 of `StadiumRoadMain`, `StadiumRoadDirt`,
  `StadiumRoadDirtHigh`: road ending onto grass, grass → road → grass) and the grass checkpoint
  (`StadiumGrassCheckpoint`; "might be rough to do. Later, if ever"), a checkpoint driven on grass,
  no road ends.
- **L17** Roulette turbo strength (user, session 40, not in the 8.x/9.x PR): in the game a roulette boosts at
  100, 150 or 200 %; the physics uses one median (1.1, decision 89). Explore modelling the
  range (e.g. the weakest case for what must be reached, the strongest for landings).
- **L18** X crossings (was 9.12; user, session 10; session 35: "way later", not in the 8.x/9.x PR):
  the track may cross itself — the same crossing block driven twice, or one piece passing over/under another at a crossing.
  Today every cell belongs to one piece (the overlap check) and junction/crossing blocks
  are out of all track types (9.10). Needs a spec/validator rule for a piece visited twice.
- **L19** Landing angle for every flight? (was 9.18, from 9.5; user, session 35: not in the 8.x/9.x
  PR) Only jumps over gaps are held to the 10° landing (decision 124). Partly answered by decision 183: every flight,
  crests and launches included, now needs road to settle after a rough landing (slip and hit) before a curve or stunt,
  and a crest landing without that room is braked for. Left: ask the user whether the 10° angle should also apply to
  crests and launches, or whether the settling rule is enough and this item can go.
- **L20** `scripts/stadium-catalog.py` is behind `data/catalog/Stadium.json` (found 2026-10-08): rerunning it
  drops `StadiumPlatformWallPub2`'s skins and description from decision 164 (task 10.7f edited the JSON, not the
  script). Port that entry into the script before the catalog is next regenerated.
- **L21** Split `AreaLayouts.Lay` (was 12.6; optional, user to decide): its ~40 local functions share its
  locals, so splitting by topic means a layouter class with fields (a refactor, not a move; decision 181).
- **L22** Tube-road ring checkpoint (`StadiumCheckpointRingHRoad`, drivable; decision 168 kept it when the tubes went):
  the user (2026-10-08): "would only ever be part of a prefab, but never fully randomly generated". Rare in real maps
  (4 maps, decision 177). Needs a prefab that carries it; never a weighted piece on its own.
- **L23** Repetitive fullspeed openings (user, session 65, after the 0.64.0 demos): many fullspeed tracks start with the
  same first pieces. In the seeds 0–47 sweep (decision 188), 7 of 48 tracks open with the same 7 parts (road start,
  platform-to-road, area, platform-to-road, `road-curve-gt3`, platform-to-road, area) and 4 more share another; 0.63.0
  had at most 3 of 44. The demos `demos/fullspeed-1/` and `-7/` share their first 7 pieces. Likely causes: the fixed
  start height (`startHeight` 2) and road-to-platform drop limit the first steps, and the depth-first search keeps the
  first opening that works. Measure what makes openings alike first, then look for ways to vary them at equal speed.
## Open questions

Numbers are stable; closed ones are in the archive.

2. **Road sub-variant rules:** in a straight line the editor stores sub-variant 2 next to
   start/finish and 0 between roads (decision 35), but the curve map has 3 next to the
   start. What decides it for other neighbours? The BlockInfo dump (3.2) has no variant
   data, so: more
   reference maps before the builder places roads next to curves/checkpoints.
4. **Template leftovers:** the copper price (decision 36) and the thumbnail image are
   the template's, not recomputed. Harmless in all in-game tests; the user noticed the
   thumbnail (shows their first test map) — not worth fixing now, maybe not fixable.
5. **Copper prices:** the game files give 100 for almost every block (0 for grass,
   dirt, water), but the user's 6-block map showed 329 C, not 600. The real price
   must be computed differently (maybe per cell or with a formula). Needs a few more
   hand-built maps with known prices, or a source that explains the formula.
15. **Dirt surface physics:** acceleration/grip on dirt road barely measured (few clean
    samples); dirt uses road numbers for now (decision 88). More dirt replays would help.
16. **Blocks left out (decision 87):** `StadiumPlatformRoad`, platform slopes starting a
    level below their block, ring checkpoints, platform ramps/bumps, terrain driving.
17. **Fullspeed at 60 s** (seen in session 57): no fullspeed seed of 0–19 finds a 60 s track (all give up; at the
    default 30 s 16 of 20 do). Decision 91's check found some at 60 s back then. Not looked into: is 60 s fullspeed
    wanted, and should the search get more room for it?
18. **`handoff-cleared` as a required check** (from Phase 12): make it a required status check for `main`
    (GitHub Settings → Rules → Rulesets, or Branches), so a PR with a handoff left in can't be merged (decision 180).
