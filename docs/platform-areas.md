# Platform areas (task 8.5)

**Status: built** (task 8.5, decision 94; borders, turbos, slopes, banks and stunts followed in decisions 95–123 and Phase 10). The spec step formats are in [spec-format.md](spec-format.md#areas), the catalog side in [catalog-format.md](catalog-format.md#areas). This file keeps the data behind the design: how the user's full-speed maps and replays use the platform.

Full-speed tracks drive on the platform (the flat concrete "circuit" blocks) as open ground. A chain of single
cells can only turn inside one 32 m cell, which at full speed the physics finds undrivable. So the platform is laid
as **wide areas** with the driving line curving across them.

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

(These shares count the border pieces beside the floor, which an area's `width` does not; without them real floors are
narrower, decision 213.)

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

The wallride off the platform's edge is the signature element (Phase 10).

**6. Height and edges.** Most floors are raised (90 % of floor blocks are not on the
ground; driven heights range over levels 1–28). What lies beside a driven floor cell:
a quarter pipe 20 %, a lower platform (drop) 15 %, nothing (open drop) 13 %, a border
wall 5 %, the rest mixed (slopes, pillars, ramps).

## What was built from it

- A third piece kind, `area`: `width`, `shift` and a `path` of straight / quarter-turn steps; the floor cells are
  derived from them, not listed (decision 94; the draft's `cells` / `entry` / `exit` / `line` fields were dropped).
- Widths drawn by the catalog's `widthWeights` (point 2 above; weighted towards 2, decision 232), at most a cell from the area before (decision 213).
- A turn's size comes from the car's speed and the grip curve (point 3): no new physics numbers.
- The validator judges the one planned line; drivers choose their own in a wide area (decision 94).
- Point 5's wallrides, quarter pipes and slopes became steps on an area's path ([dynamic-prefabs.md](dynamic-prefabs.md)).
