# Handoff: wallrides after the second in-game test (10.5b → 10.5d)

**For the next session.** Session 43 fixed the four issues of the first in-game test (10.5b, decision
144). The user then tested the second demo, sent a replay and two screenshots, and said "definitely an
improvement! However, still a few things to fix". Only the corner floor is fixed so far (decision 145,
generator 0.40.0). This file holds all the feedback, what the data says about each point, and what to
do next. The follow-up task is **10.5d** in `docs/plan.md`.

> **The corner floor is temporary.** The user (session 43): the floor at wallride corners is "a process
> and not a get-it-right-instantly kinda thing". Decision 145 ("lanes stop early", 2-wide bands) is one
> step in it, up to the user's judgement and further elaboration. Don't treat it as final or build on it
> staying; ask the user before changing it or calling it settled.

> **10.5d is done (session 47).** The user tested the step-4 demo: "Looks good"; the 3-high corner "a lil slim but
> definitely doable"; corner floor "leave it as is for now" (still provisional). Next task: **10.5c** (road-level
> wallrides). This file stays as background for wallrides.
>
> **Session 47 update (generator 0.44.0, decision 150).** Step 4 is done: a walled turn needs 8.8 cells of
> straight line after its curved wall (`RideLine` refuses less; the generator leaves 9), measured on the user's
> 180° run (heading 16° into the inside, no correction) and the corners' ~9 cells back to the lane. The demo is
> re-routed (`demos/drift-room/`): corner, corner, smooth 180° last (a corner right after a U hits the U's entry
> lane). Fullspeed test seeds **28 and 30** (+ 11). Next: step 5, the user's in-game test and the corner floor.
> Tools: `tools/chain` now caches each area's layout (fast enough to try many routes).
>
> **Session 46 update (generator 0.43.0, decision 149).** Step 3 is done: the area's line follows the car's
> measured wall path (`RideLine` in `AreaLayout.cs`; tools `wallpath.py`, `wallpath-stats.py`). When the area
> ends soon after a wall, the move back to the lane is squeezed to fit: step 4 (exit drift) should look at
> that too. Next: steps 4 and 5.
> The user then sent a run of the demo's smooth 180° (decision 149, "Checked afterwards"): the curve is right;
> after the wall the car drifts across at ~17° for ~6 cells and doesn't straighten up by itself, while the
> model's return was squeezed into the 5 cells left in the area. For step 4: give a walled turn room after it
> (or carry the line's drift on into the next piece) instead of squeezing. Replay dump: run
> `tools/dump/` on the replay (the session-46 upload; ask the user again if needed), samples 15.4–22.6 s.
>
> **Session 45 update (generator 0.42.0, decision 148).** Before step 3 the user asked that no wallride can
> be driven round on the floor (border pieces count as drivable). Every walled turn is now checked
> (`DrivenRound` in `AreaLayout.cs`): corner lanes stop one cell earlier with the cell between their ends
> empty; a smooth 180°'s lanes are split by two border walls back to back (`P#||#P`, the user's maps), so
> its band's second cell must be on the turn's side. Tools: `tools/conn.py` (corner floors joined or
> not), `tools/ucon.py` (smooth 180°s' lanes). Fullspeed test seeds are now 17 and 29 (seeds 0–39: 17 find a 30 s track).
> Steps 3–5 below are unchanged.

> **Session 44 update (generator 0.41.0). Read this first.** Steps 1 and 2 of the proposed order
> below are done; steps 3–5 are for the next session (user).
> - **Taper (decision 146):** each free row of pipes steps down `min(h, j)` to a bare pipe at its far end
>   (needs h + 1 pipes, validated); corners 2–4 high in the generator. User on demo 1
>   (`demos/taper/`): "Wall tapering looks really good! That demo is actually properly drivable now too
>   (altho the corners are still an issue but thats for later)". The corner floor (decision 145) is
>   still provisional: ask the user.
> - **Smooth 180° (decision 147):** `{"left": 3, "wall": 4, "runIn": a, "runOut": b, "uturn": true}`:
>   lanes side by side, two corner walls touching past their end, the 2 × 4 cells inside empty; the line a
>   half ellipse 2.5 cells past the lanes (a stand-in for step 3). Code: `UWall` in `AreaLayout.cs`.
>   User on demo 2 (`demos/uturn/`): "drop the old U-turn, use only the smooth 180°, this is better. The
>   routing makes this one in particular a bit awkward, but the general design works." The generator now
>   lays a corner or a smooth 180° (half each), never the joined U-turn (the spec still reads it).
> - **Demo spec** `testdata/specs/wallride-demo.spec.json`: right corner 4 high, left corner 3 high
>   (area shifted −1 so the lanes line up at the join), left smooth 180° → finish on the return lane.
>   The U returns right beside its entry, so routes after a U need room (the old demo route collided).
> - **Generation:** fullspeed test seeds are 17 and 33. Seeds 0–39: 16 find a 30 s track (0.40.0: 21 of
>   32), 11 with walled turns, 2 with a smooth 180°. The longer rows make walled layouts harder to fit.
> - **Iteration tools** (scratch, not in the repo; quick to rewrite): a top-view printer of one area's
>   layout (`AreaLayouts.Lay` → floor, ring, pipes with wall height, corner cells) and of a whole spec
>   (`TrackBuilder.ToBlocks`); `tools/chain` re-places a demo's pieces.
> - **Next:** step 3 (the line follows the car's wall path; also the smooth 180°'s line), step 4 (exit
>   drift: measure, then a spacing rule, and lane alignment at area joins via `shift`), step 5 (new demo,
>   in-game test, ask about the corner floor). Then 10.5c.

## State before session 44 (generator 0.40.0)

- Spec: `{"left": 3, "wall": 4, "runIn": 6, "runOut": 6}`. `wall` is the height in levels (at least 2),
  stacked from the area's stunt `walls` and `corners`, highest first (decision 144).
- Layout: `AreaLayouts.Lay` → local function `Wall(WalledTurn w)` in `src/TrackManiaMaker.Core/Areas/AreaLayout.cs`.
  - Pipes run along side A from `-RunIn` to `side - 3` and along side B from `Out - 2` to
    `-(Size-1) - RunOut`, each carrying the full wall stack.
  - The corner stack stands on the five corner cells at `y + 5`.
- **Floor (decision 145, the user's choice "lanes stop early"; TEMPORARY):**
  - lane A (the straight before) ends at its last pipe (`a <= side - 3`);
  - lane B (the straight after) starts after the corner (`b <= Out - 2`);
  - everything else in the turn's square is added to `empty` (no floor, no border), and the
    turn's arc points are `unbanded`;
  - walled turns need a band exactly **2 wide** (`AreaLayouts.WalledWidth`), and the generator
    forces width 2 for walled layouts.
  - The user wants to verify in-game whether this is truly best; they noticed that "many
    [downloaded maps] just have no floor at all past the last quarter pipe, and basically let the
    last platform piece run into air with no wall".
- Catalog: the area's stunt `signs` holds `platform-wall-pub-h2` (not a wall). No two walls or corners
  of an area are the same height.
- Generator: heights weighted 2:2, 3:7, 4:62, 5:6, 6:4, 8:1 (corner counts). Half the walled layouts
  are a corner, half a U-turn (two corners with a 1–4 cell straight wall between).
- Test seeds: fullspeed tests use seeds **18 and 23** (seed 4 no longer finds a track at 0.40.0).
  Fullspeed 0.40.0, seeds 0–31: 21 find a 30 s track, 20 of them with walled turns (the seed search
  took 6–76 s per seed).
- Demo: `testdata/specs/wallride-demo.spec.json` is rebuilt with 2-wide bands (right 3 / 6 high,
  left 3 / 3 high, U-turn 4 + 4). It is valid, estimated at 14.5 s. **Not sent to the user yet.** It
  still has the 6-high corner and the old U-turn; fix those first (below).

## The user's feedback on demo 2 (session 43)

Screenshots: `wallride-demo2-1.png` (a corner's floor with two square holes),
`wallride-demo2-2.webp` (the U-turn). Replay trace: `wallride-demo2-replay-trace.txt`: one row per
0.1 s with position in cells, height above the floor's level 2 (m), speed, heading, vertical speed,
steer, gas and brake, and the blocks under the car. The replay itself is in the user's upload, not in
the repo; the dump tool reads it.

1. **The first wallride (6 high) "is much better and drivable, but it's much too high"**
   (driven "like I normally would").
2. **"The corners are definitely not how they should be"** (screenshot 1: the holes of decision 144's
   diagonal). Addressed **provisionally** by decision 145 (lanes stop early).
3. **"Walls also shouldn't be forced to be 2 high, and in general, they should 'go down' as the
   run-out / run-in progresses away from the actual wallride itself."**
4. **The U-turn is "still just a huge monstrosity".** "What I'd do to improve it is cut out the middle
   part to make it a smooth 180° wallride, with no walls connecting the 90° walls. This is possible,
   but feels odd to drive and often isn't needed."
5. **Model what isn't modelled yet** ("to allow for as precise judgements by the generator as
   possible, but you are the expert"): the climb up the wall, the timing on the wall.
6. **"The transition from the second to the third wallride is basically impossible"**: the user "had
   to do some magic to stay on track". "No idea how the simulated driver does it there."
7. The user forgot the last wallride is a 180°, so going off it early in the replay should be ignored.

## What the data says

### The replay (item 1, 5, 6)

Heights are above the floor's level. The platform surface is at +8 m and the pipes' top (5 levels) at
+48 m.

| Wallride | Wall | Entry → exit (km/h) | Peak height | Wall layer used | Time on pipe/wall |
|---|---|---|---|---|---|
| 1 (right, 3-wide band then) | 6 high | 565 → 503–513 | 59.8 m | ~1.5 of 6 levels | 3.4 s (6.0–9.4) |
| 2 (left) | 3 high | 576 → 518–536 | 52.2 m | ~0.5 of 3 levels | 2.8 s (10.4–13.2) |
| U-turn (driven wrong, item 7) | 4 high | 471 → 364 → 264–278 | 56.5 m | ~1 level | 3.6 s |

- The car uses at most **1–1.5 levels** of wall at 520–575 km/h. Decision 142 already found that peaks
  are 47–50 m whatever the wall height. So a 6-high wall is pure show; 4 is the maps' standard, and
  the user liked 4. Proposal: the generator picks 2–4 (drop 5, 6 and 8), perhaps lower at lower speed.
  The spec may keep allowing more.
- **Exit drift (item 6):**
  - After landing, the car heads **20–35° towards the inside of the turn it just made**, not along
    the lane: wallride 1 lands at −120° on a −90° lane and is still −115° 4 cells later; wallride 2
    lands at +28–41° on a 0° lane.
  - With lateral speed ~75 m/s (2.3 cells/s), a 2-wide lane can't hold it. After wallride 1 the car
    simply ran diagonally into wallride 2's pipes (the next wall was on that side, ~10 cells on:
    fine).
  - After wallride 2 it hit the U-turn's run-in pipes after only ~0.6 s (2 cells). The areas'
    2-wide bands were also offset by one cell at the join (area 2's lane x 7–8, area 3's 6–7), so the
    user had to lift off (gas 0 from 13.2 to 14.2 s).
  - The model drives the line's centre with no drift, so it saw no problem.
- **Speeds:** the physics expects wallride 2's piece to end at 620 km/h and the U-turn to keep
  617–632 km/h. The replay has ~536 after wallride 2 and 471 into the U-turn, but that includes the
  user's lift. The per-corner exit ÷ entry of 0.89–0.93 on the two clean corners fits decision 142's
  p10–median (0.90–0.95).
- **Time:** the physics estimates 14.5–14.9 s for the demo, the replay took 22.47 s. Most of the gap
  is the collapsed U-turn and the slow exit after it (item 7), not the clean corners. The horizontal
  path of a clean corner is close to the model's line. The climb (up ~45–52 m and back at 40–54 m/s
  vertical) adds only a few percent of length, so the timing error per clean corner is small.

### Wall heights along the rows (item 3): `tools/wall-taper.py`

There are 82 corners with pipes on both sides. The wall height on each pipe, counted from the corner
outwards (distance 0 = the pipe next to the corner):

- Distance 0–2: mostly the corner's height (4: 122 / 111 / 92 of ~160 rows).
- Then it **steps down one level per cell to a bare pipe (0)**. The typical rows are
  `4 4 4 4 4 4 3 2 1 0`, `4 4 4 4 4 3 2 1 0`, `4 4 4 4 4 4 4 3 2 1 0`, `4 4 3 2 1 0 0`,
  `4 3 2 1 0 0 0`, and `6 6 6 6 6 6 5 3 2 1 0` for 6 high.
- Row lengths: 6–11 pipes (median ~8). The full-height part is 2–9 cells, and a few bare pipes may
  follow the taper.
- Proposal: height at a pipe `j` cells from the row's far end = `min(h, j)`, so the far pipe is bare,
  with a full-height part of 2–6 cells. Each row then needs at least `h + 1` pipes (validate it; the
  generator sizes `runIn`/`runOut` from `h`).
- "Not forced to be 2 high" is about these tapering straight walls (1 high and bare pipes are
  normal). The corner itself stays at least 2 (the user in session 42: a 1-high corner is "much too
  precise"). Confirm with the user if unsure.

### The smooth 180° (item 4): `tools/bays.py`, `tools/bays-ascii.py`

- Of 104 pairs of `GTCurve3Wall` corners at one height forming a U (turned 90° to each other, squares
  in line), **70 touch directly (gap 0)**, 13 have 1 cell between them, and the rest 2–8. So the real
  180° is two radius-3 corner walls side by side: a semicircle 6 cells across outside, 4 inside, with
  pipes leading in on one side and out on the other. The 40 such pairs with circuit quarter pipes
  nearby are printed by `bays-ascii.py`.
- **This does not fit the band model.** Two walled quarter turns of size S with k cells between,
  band `Out` cells outside the line: the middle ring side has `2·Out + 2·S + k` cells between the
  outer rings. The corners touch only at 4, but a 2-wide band needs S ≥ 2 → at least 6. So a smooth
  180 needs its own step, e.g. `{"uturn": "left", "wall": 4, "runIn": a, "runOut": b}`:
  - entry lane (2 wide) beside side A's pipes, exit lane (2 wide) right beside it going back,
    together the 4 cells inside the semicircle;
  - two corner stacks side by side at the far end, no pipes or walls between them;
  - the area's line jumps from the entry lane's centre to the exit lane's (1–2 cells over): the car
    is on the wall in between.
- The line through it should be the car's wall path (below), not a floor arc.
- The user: connecting walls between the two 90° walls are "possible, but feel odd to drive and often
  isn't needed". So drop the old U-turn (two corners with a straight wall between) from the
  generator, or keep it rare.

### Corner floor (item 2): `tools/corner-patterns.py`

- In the 82 corners, the most common pattern of the cells beside the corner square (x −3..1, z 1..4,
  corner-square frame) is exactly decision 144's for a 2-wide lane, holes included. It is not the only
  one: many have lanes ending 1–3 cells before the corner and nothing near it.
- In-game, the 3-wide lanes of demo 2's first corner left holes enclosed by floor, which looked
  wrong. The user chose "lanes stop early" for now (decision 145) and will verify.

## Proposed order for 10.5d

1. **Heights and taper:**
   - taper `min(h, j)` along each row, with a validation of the row length;
   - the generator picks corner heights 2–4 (4 mostly) and sizes the runs from the height;
   - update the demo's 6-high corner.
2. **Smooth 180° step:** a new path step and layout (see above). The generator lays it instead of
   today's U-turn; keep or drop the old U-turn after asking the user.
3. **Wall ride model (item 5):**
   - the line of a walled turn follows the car's measured wall path: around the corner at radius
     ~2.5–3 cells about the corner square's inner corner, up to ~45–60 m and back;
   - keep `wallExit` for the speed.
   - Measure the path from the 76 replay runs of decision 142: `tools/ride.py` + `tools/cornerdrive2.py`
     give the entry/exit headings and positions; add the peak height and the horizontal radius.
4. **Exit drift and what follows a wallride (item 6):**
   - measure in the replays how far the car travels, and how far sideways, before its heading is
     back along the lane;
   - then a rule: no pipes, turn or wall on the drift side within that distance after a walled turn,
     or model the drift in the line so the physics or validator sees it;
   - also check the join between two areas (the 1-cell lane offset in demo 2 made it worse).
5. New demo, `demo.Challenge.Gbx`, in-game test (items 1–4 and 6, and whether "lanes stop early" is
   right).
6. Then 10.5c (road-level wallrides, a must in this PR).

## Tools (all in `docs/handoff/tools/`, run in the dump directory; see `wallrides-10.5.md` for the dump)

- `corner-floor.py` / `corner-ascii.py N` / `corner-stacks.py`: the 82 corners (floor, top views,
  stacks).
- `corner-patterns.py`: the most common 5 × 4 cell patterns beside the corner square.
- `wall-taper.py`: wall height per pipe by distance from the corner, row lengths, typical rows.
- `bays.py`: corner pairs forming a U, by the cells between them.
- `bays-ascii.py N`: top views of touching pairs with quarter pipes nearby.
- `dump/`: also reads a single replay. Put it in its own directory; its `s` samples are
  `[t, x, y, z, vx, vy, vz, gas, brake, steer]`, x/z in metres (÷ 32 = cells), y ÷ 8 = levels.
- `chain/`: rebuilds a demo spec from pieces without positions. It was used for demo 2 with 2-wide
  bands and printed piece speeds 563 → 620 → 632 → 705 km/h.
