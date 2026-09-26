# Platform areas (task 8.5)

**Status: approved with the user's answers and implemented (task 8.5, decision 94).** The spec format is in [spec-format.md](spec-format.md#areas); what was decided is in decision 94. The draft below is kept as the record of the data behind it.

Full-speed tracks drive on the platform (the flat concrete "circuit" blocks) as open
ground. Today the generator lays a chain of single cells, so every platform turn is a
90° corner inside one 32 m cell. At full speed the physics correctly finds that
undrivable. This draft is about laying **wide platform areas** and letting the driving
line curve across them.

## What the user's full-speed maps show

Data: the user's 167 maps and 486 replays (uploaded in session 10; 321 replays are
Stadium). A run counts as **full speed** when more than half of its samples are on
platform blocks (`StadiumCircuit*`, `StadiumPlatform*`): **174 runs**. Their median speed
is 425–605 km/h (10th–90th percentile); 169 of them have a median speed of at least 300 km/h.
Measured with throw-away scripts over a JSON dump of all replays (car samples + blocks),
the same method as decisions 88–91.

**1. Where the car is** (share of driving time in those runs):

| Share | Blocks |
|---|---|
| 28 % | flat platform floor (`CircuitBase`, platform turbos/checkpoints, border pieces, `PlatformRoad`) |
| 21 % | quarter pipes and walls: `CircuitLoopStart` 9 %, `PlatformLoopEnd` 7 %, `PlatformLoopStart` 5 % (plus `PlatformWall4`, `GTCurve3Wall*`, `WallPub2` another ~6 %) |
| ~5 % | platform slopes |
| ~10 % | road (start, a few curves and checkpoints) |
| 3 % | in the air |

**2. How wide the driving area is.** At every moment on the flat floor, we counted the
floor cells in a row across the driving direction, through the car:

| Cells across | 1 | 2 | 3 | 4 | 5 | 6 | 7+ |
|---|---|---|---|---|---|---|---|
| Share | 13 % | 20 % | 24 % | 16 % | 10 % | 6 % | 10 % |

So the platform is usually **2–4 cells wide** (median 3). That matches what the user
said: "2–3+ wide platform areas".

**3. How tightly drivers turn on it.** Turn radius on the flat floor (5th percentile =
the tightest turns people take at that speed):

| Speed (km/h) | 200 | 300 | 400 | 500 | 600 | 700 |
|---|---|---|---|---|---|---|
| Tightest radius (m) | 54 | 89 | 135 | 181 | 254 | 355 |
| In cells (32 m) | 1.7 | 2.8 | 4.2 | 5.7 | 7.9 | 11 |

The physics table's grip curve already predicts this (at 500 km/h: 166 m). So **no new
physics numbers are needed**. The generator can compute the radius from the speed.

**4. What a turn covers.** A 60–120° turn on the floor at 500–600 km/h spans a box of
about 8 × 12 cells but uses only ~17 floor cells. It is a **curved band**, not a filled
rectangle.

**5. The typical full-speed pattern** (most common block sequences in the runs):

```
floor → quarter pipe (CircuitLoopStart) → wall (PlatformWall4 / LoopEnd / WallPub2 / GTCurve3Wall) → quarter pipe → floor
floor → slope up/down → floor
```

The wallride off the platform's edge is the signature element (this is task 10.1).

**6. Height and edges.** Most floors are raised (90 % of floor blocks are not on the
ground; driven heights range over levels 1–28). What lies beside a driven floor cell:
a quarter pipe 20 %, a lower platform (drop) 15 %, nothing (open drop) 13 %, a border
wall 5 %, the rest mixed (slopes, pillars, ramps).

## Proposal

### A. A new piece kind: the platform area

A spec piece today is one block or one prefab. We add a third kind, **`area`**: a set of
flat platform floor cells at one height, with an entry and an exit on its border. In
driving order it is **one piece**, like a prefab, so the rest of the pipeline (piece
index in validator errors, the connection check at its entry and exit) stays the same.

```json
{ "area": "platform", "y": 5,
  "cells": [[3,10],[4,10],[3,11],[4,11],[5,11], …],
  "entry": {"x": 3, "z": 10, "side": "South"},
  "exit":  {"x": 9, "z": 17, "side": "East"},
  "line":  [[3.5,10.0],[4.1,11.2], …] }
```

- `cells`: the floor cells (x, z) at height `y`. The builder places `StadiumCircuitBase`
  on each one (it is in the catalog as `circuit-base`).
- `entry`/`exit`: where the car comes in and leaves, as road ends on a cell side (type
  `platform-surface`), so any platform piece (slope, turbo, checkpoint,
  platform-to-road, later a quarter pipe) attaches as it does today.
- `line`: the driving line the generator planned (points in cell units). The validator
  and physics use it instead of the cell-to-cell centre line. Without it, a
  hand-written or AI spec gets a line computed from the cells (a smooth path from entry to
  exit through the middle of the band).

This **changes the spec format** (a new piece kind), which needs your OK.

### B. How the generator lays an area

When the track is on the platform (fullspeed type), the generator:

1. Picks a **turn** (left or right, 0–120°) or goes straight on. The **radius** comes from the
   simulated speed there and the grip curve (point 3 above), plus a margin, so the
   tighter the turn, the slower the car must be.
2. Traces that arc, then marks every cell within **half the width** of it as floor.
   The width is picked from **2, 3 or 4 cells**, weighted like the real maps (20 / 24 / 16).
3. Ends the area where the band leaves a cell side. The next piece attaches there, as
   today. An area can be followed by another area at another height via a slope.

Checks for an area (new validator checks, JSON like the others):

- the line stays inside the area, at least half a cell from open edges;
- the area doesn't overlap anything else on the track (as today, per cell);
- the physics runs on the planned line (speed, grip, flight checks unchanged).

### C. What stays out of this task

- **Wallrides off the platform edge** (quarter pipe → wall → quarter pipe → back onto the
  floor): the most typical full-speed element. It is task 10.1 (dynamic prefabs). Areas
  make it possible: the quarter pipe sits on an area's edge.
- **Border walls / decoration**: a later phase (the user). Edges stay open (the most
  common case after quarter pipes and drops).
- **Ramps and jumps between areas**: task 9.5.

## Questions for the user

1. **Spec change**: OK to add the `area` piece kind as above?
2. **Width**: random 2–4 cells as in the real maps, or always 3?
3. **Open edges**: fine for now (the car can fall off a raised area if it leaves the
   line), or should areas sit on the ground until border walls exist?
4. **Planned line**: the validator judges the generator's own line, the one a
   driver can take in the game. Drivers pick their own line in a wide area; the check
   only proves that one line works. OK?
5. **Afterwards**: with areas done, bring `minShare` ≥ 50 % platform back into the
   fullspeed type (it failed every seed before, decision 93)?
