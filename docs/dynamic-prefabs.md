# Dynamic prefabs (task 10.1)

**Status: built** (Phase 10; the user's review of the design is decision 140). Stunts are steps on a platform area's path
([spec-format.md](spec-format.md#areas)) or road prefabs ([prefab-format.md](prefab-format.md)). The tasks are in
`docs/archive/plan-done.md`. This file keeps the survey of what real maps contain and the design rules.

Why: a prefab used to be a fixed list of blocks copied from one map (decision 63): the wallride had four layouts, short
run-ups, road to road only, and the physics drove it as a flat curve. Real full-speed maps turn around and drain speed on
walls, so stunts are now laid by rules from catalog parts.

## Which elements real maps use (all kinds)

User (session 42): there are many kinds of prefab, not only wallrides. One example is
quarter-pipe "loops" with a gap the car jumps across, built in many ways: switching pipes
mid-loop, gaining or losing a level, and so on. So Phase 10 first mapped every common kind,
then added one kind per task.

Data: the 453 Stadium maps and replays in `ToothyDev/TrackManiaMakerData` (358 different
maps, 321 replays). The method is the same as decisions 88–91: a throw-away C# dump
(`MapReader`, `ReplayReader`, `BlockShapes.Place`) plus Python. Every replay sample is
tagged by what the car is in or on:

- **Q**: a quarter pipe or platform wall (`CircuitLoopStart`, `PlatformLoopStart`,
  `PlatformLoopEnd`, `PlatformWall*`, `GTCurve2/3Wall*`, not the border walls)
- **L**: a road loop half
- **T**: a tube road piece
- **R**: a ramp
- **H**: a hole or bump
- **K**: a ring checkpoint or arch
- **A**: in the air (free fall, measured gravity 24 m/s²)
- anything else is plain driving

An **element** is what happens between two stretches of at least 0.5 s of plain driving.
"Level change" means the car leaves at least 6 m higher or lower than it came in.

| Kind | Elements | Maps | Turn (median) | Level change | Entry km/h (p10 / median) | Exit ÷ entry |
|---|---|---|---|---|---|---|
| **Wall U-turn** (wallride, one wall contact, 120°+) | 334 | 148 | 193° | 54 % | 481 / 578 | 0.92 |
| **Wall 90° turn** | 72 | 47 | 109° | 47 % | 150 / 543 | 0.95 |
| **Along a quarter pipe** (banked edge, < 60°)¹ | 472 | 171 | 6° | 48 % | 228 / 498 | 0.95 |
| **Pipe to pipe** across floor or air (the quarter-pipe "loop" with a gap) | 276 | 136 | 133° | 55–66 % | 301–409 / 566–571 | 0.90–0.91 |
| **Pipe to pipe through a ring** | 53 | 33 | 141° | 60 % | 494 / 595 | 0.96 |
| **Pipe to pipe through a tube** | 24 | 21 | 154° | 83 % | 343 / 607 | 0.85 |
| Pipe + ramp / tube / ring (in any order) | ~250 | ~100 | 29–180° | 53–90 % | | 0.91–0.98 |
| **Road loop** | 51 | 44 | 5° | 2 % | 394 / 509 | 0.92 |
| **Road loop into a quarter pipe** | 35 | 30 | 32° | 74 % | 441 / 524 | 0.86 |
| **Tube** | 424 | 121 | 6° | 20 % | 101 / 308 | 1.02 |
| Ramp / jump | 349 | 144 | 1° | 31 % | 227 / 469 | 1.01 |
| Hole / bump | 197 | 82 | 5° | 26 % | 131 / 284 | 1.03 |
| Ring checkpoint | 137 | 71 | 1° | 44 % | 192 / 410 | 1.00 |

¹ Task 10.6 (decision 155) looked closer: ~365 of these go head-on into a pipe with the loop end on it, over the
top and down another pipe facing the other way (a pipe loop: a quarter-pipe loop that changes level, task 10.7); the turn reads small because
the car comes out heading the same way. Only ~75 rides (60 maps) really run along a row: the car brushes its lower
part on the outside of a bend at ~490 km/h, turning 10–50° and keeping its speed.

What this shows:

- **Quarter pipes are the backbone.** Wall U-turns, runs along a pipe and pipe-to-pipe
  jumps together make up ~1,300 elements in ~200 maps. About half of them change level.
- **Pipe to pipe** (up one quarter pipe, over a gap, a ring, a tube or plain floor, onto
  another) is as common as the plain wallride. It usually turns the car round (130–150°)
  and loses ~10 %.
- Ramps, holes, bumps and rings are already plain blocks the generator places. They only
  need prefab work where they are combined with pipes.

## How wallrides are built and driven

A **wall episode** is the time the car
spends inside the cells of a stunt block: quarter pipes (`CircuitLoopStart`,
`PlatformLoopStart`), `PlatformLoopEnd`, and the straight and curved platform walls.
Border walls are not counted. Gaps of up to 0.5 s are joined, and episodes shorter than
0.5 s are dropped. The result is 1,384 episodes.

**1. Which blocks.** Two sets are used: the circuit quarter pipe (`CircuitLoopStart`,
5 high) and the platform quarter pipe (`PlatformLoopStart`, 4 high). A wall stack stands
**directly on top** of them, at +5 or +4 levels: `PlatformWall4` / `LoopEnd` / `Wall2` /
`Wall1` / `WallPub2`, sometimes two stacked (`Wall4` + `Wall2`). The most common columns
the car rides on in U-turns:

| Columns | Count |
|---|---|
| `CircuitLoopStart` + `Wall4` at +5 | 306 |
| `CircuitLoopStart` + `LoopEnd` at +5 | 302 |
| `CircuitLoopStart` alone | 274 |
| `GTCurve3Wall4` (corner) | 212 |
| `PlatformLoopStart` alone | 167 |
| `PlatformLoopStart` + `LoopEnd` at +4 | 123 |

Corners use the **radius-3** curved walls (`GTCurve3Wall1/2/4`, often stacked). They sit
in the wall layer, on top of the quarter-pipe row (at +5 over the circuit quarter pipes,
+4 over the platform ones), the same way your hand-fixed layouts do. The radius-2 walls the old
fixed prefab used are rare in the ones people drive (~5 %).

**2. How they are driven** (episodes that climb at least 12 m and turn at least 120°:
652, mostly U-turns). Figures are 10th / 50th / 90th percentile.

| Entry speed (km/h) | Runs | Exit ÷ entry | Lowest ÷ entry | Time (s) | U-turn width (m) |
|---|---|---|---|---|---|
| under 400 | 26 | 0.74 (under 300) – 0.98 | 0.30–0.81 | 2.8–4.0 | 72 |
| 400–500 | 96 | 0.79 / 0.94 / 1.02 | 0.88 | 2.9 | 213 |
| 500–600 | 255 | 0.81 / 0.93 / 1.00 | 0.90 | 3.1 | 282 |
| 600–700 | 199 | 0.80 / 0.91 / 0.98 | 0.90 | 3.0 | 309 |
| 700+ | 78 | 0.83 / 0.91 / 0.98 | 0.90 | 3.1 | 346 |

- **Full-speed wallrides are big and keep speed.** A U-turn at 500–700 km/h spans about
  9–10 cells, over 10–12 columns of wall, and loses only ~7 % (p10: 20 %). For comparison,
  the tightest turn on the flat floor at 600 km/h has a 254 m radius (platform-areas.md),
  about 16 cells across, and the car must brake for it.
- **Height:** the car climbs 35–60 m. The structures are 9–11 levels high (quarter pipe +
  wall, median).
- **No top entry speed** for these structures: entries up to 1,000 km/h make it. The
  "too fast" problem is the small radius-2 layout. Slow wallrides (under 350 km/h, like the old
  road prefab) lose 25–40 %, as in your replay (312 → ~190).

## Design (as built)

1. **Parts are data.** The catalog area's `stunt` section lists the blocks by role: the quarter pipe (circuit: 5 high,
   standing at the floor's level, its North side facing the floor), the straight walls and the loop end stacked
   directly on it, the curved corner walls by height ([catalog-format.md](catalog-format.md#areas), decision 141). The
   platform quarter pipe (4 high) stands beside roads in the user's maps, so it serves the road prefabs.
2. **One layout rule per kind, in code** (a small module each, in `src/TrackManiaMaker.Core/Areas/` and `Prefabs/`), turning a few parameters
   into blocks. No general rule language in the data files (a speculative abstraction). A kind with nothing to vary
   stays a fixed prefab.
3. **On an area, a stunt is a step on its path** (next to `straight`, `left` / `right`, `slope`, `bank`), laid from the
   band the car is on; the area goes on after it (decision 140: the user preferred this to pieces of their own). Road
   tracks reach the platform through `platform-to-road` and a short area; road stunts are prefabs built by a `layout`.
4. **Physics per kind is a measured table model**, not a simulation of riding a wall: path and time from its shape, exit
   speed = entry × a measured factor (the typical run, not the worst: decision 140), a minimum entry speed, the height
   gained or lost (`minEntrySpeed`, `wallExit`, `wallPath`, `wallClimb`, `wallTime`: [physics-format.md](physics-format.md#values)).
5. **Validator and generator use the same layout module**; the generator picks kinds by track type weights.
6. **Arrangements come from the user's maps and replays**, per speed; no hand-built reference maps (decisions 63, 140).

## The kinds and where each is built

| Kind (table above) | Built as |
|---|---|
| Wall U-turn / 90° turn | A walled turn of an area (`wall`, `runIn`, `runOut`, `radius`, `uturn`; tasks 10.5–10.5g, decisions 142–154). On road: the `road-wallride`, `-r2`, `-uturn` prefabs (10.5c, 10.5e, decisions 151, 152). The turnaround (10.10, decisions 169, 170), with a ramp or a ramp and a ring where it comes down (#25, decision 208). |
| Along a quarter pipe | A `pipe` row on a straight step (10.6, decision 155). |
| Pipe to pipe | Lane-swap and gap loops on areas (10.7a–c, e, h, j; decisions 156–163) and from roads (10.7d, decision 159). |
| Road loop | The `loop` prefab, driven as the replays do (10.3, decisions 165, 166). |
| Pipe to pipe through a ring or tube, pipe + ramp / tube / ring, road loop into a quarter pipe | Not built; the combos worth adding are issues #24, #25, #26. |
| Tube | Removed (decision 168: the tube pieces aren't drivable). |
| Ramp / jump, hole / bump, ring checkpoint | Plain blocks (decisions 124, 132). |
