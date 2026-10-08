# Dynamic prefabs (task 10.1)

**Status: approved by the user (session 42).** Nothing here is built yet. The answers are in decision 140, and the tasks in
`docs/plan.md` (10.2, 10.5–10.9).

## The problem

Today a prefab is a fixed list of blocks copied from a map built in the game (decision 63).
The wallride has exactly four layouts (`angle` 90/180 × `turn` left/right, decision 66). All
of them go from road to road, with short quarter-pipe run-ups, radius-2 curved walls and
walls 1–4 high. This causes four problems:

1. **The run-up and exit are too short**, and making them longer takes a new hand-built map.
2. **They can't be used on the platform.** Full-speed tracks can only turn on the platform
   with ever wider area turns (at 700+ km/h a quarter turn needs ~9 cells, decision 108).
   Real full-speed maps turn around, and drain speed, on walls.
3. **The physics drives a wallride as a flat curve.** Your replay of the 8.18 demo showed
   the car turning 270–315° (counter-turn, a U-turn up the wall, a turn back) and climbing
   ~40 m. The model had it at 90° and 120 m.
4. **No top entry speed.** Both wallrides in `launch-finish-test` were impossible at 340 /
   308 km/h.

## Which elements real maps use (all kinds)

User (session 42): there are many kinds of prefab, not only wallrides. One example is
quarter-pipe "loops" with a gap the car jumps across, built in many ways: switching pipes
mid-loop, gaining or losing a level, and so on. So Phase 10 first maps every common kind,
then adds **one kind per session** as its own task, all in this PR.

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

| Kind | Elements | Maps | Turn (median) | Level change | Entry km/h (p10 / median) | Exit ÷ entry | Generated today? |
|---|---|---|---|---|---|---|---|
| **Wall U-turn** (wallride, one wall contact, 120°+) | 334 | 148 | 193° | 54 % | 481 / 578 | 0.92 | fixed road layouts only |
| **Wall 90° turn** | 72 | 47 | 109° | 47 % | 150 / 543 | 0.95 | fixed road layouts only |
| **Along a quarter pipe** (banked edge, < 60°)¹ | 472 | 171 | 6° | 48 % | 228 / 498 | 0.95 | no |
| **Pipe to pipe** across floor or air (the quarter-pipe "loop" with a gap) | 276 | 136 | 133° | 55–66 % | 301–409 / 566–571 | 0.90–0.91 | no |
| **Pipe to pipe through a ring** | 53 | 33 | 141° | 60 % | 494 / 595 | 0.96 | no |
| **Pipe to pipe through a tube** | 24 | 21 | 154° | 83 % | 343 / 607 | 0.85 | no |
| Pipe + ramp / tube / ring (in any order) | ~250 | ~100 | 29–180° | 53–90 % | | 0.91–0.98 | no |
| **Road loop** | 51 | 44 | 5° | 2 % | 394 / 509 | 0.92 | yes (prefab, rare, 10.3) |
| **Road loop into a quarter pipe** | 35 | 30 | 32° | 74 % | 441 / 524 | 0.86 | no |
| **Tube** | 424 | 121 | 6° | 20 % | 101 / 308 | 1.02 | no (10.4, removed: decision 168) |
| Ramp / jump | 349 | 144 | 1° | 31 % | 227 / 469 | 1.01 | yes (blocks, decision 124) |
| Hole / bump | 197 | 82 | 5° | 26 % | 131 / 284 | 1.03 | yes (blocks) |
| Ring checkpoint | 137 | 71 | 1° | 44 % | 192 / 410 | 1.00 | yes (decision 132) |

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
+4 over the platform ones), the same way your hand-fixed layouts do. The radius-2 walls our
prefab uses are rare in the ones people drive (~5 %).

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
  "too fast" problem is the small radius-2 layout. Slow wallrides (under 350 km/h, like our
  road prefab) lose 25–40 %, as in your replay (312 → ~190).

## Proposal

### A. The shared framework: parts as data, one layout rule per kind, measured physics

Platform areas are already "dynamic prefabs". The spec says "3 wide, straight 4, left 9,
banked" and code lays the blocks from rules and catalog data (decisions 94–123). Every
new kind works the same way:

1. **Parts are data.** A new `stunt` section in the catalog area lists the blocks by role
   (catalog-format.md, "Areas"; done in task 10.2, decision 141):
   - the quarter pipe: `circuit-quarter-pipe`, 5 high, standing on the floor's level with
     its North side facing the floor;
   - the straight walls stacked directly on top of it, turned the same way
     (`platform-wall-h1/h2/h4`, `platform-wall-pub-h2`);
   - the top piece, stacked like a wall, that curls forward over the top
     (`platform-loop-end`, the most common piece on a quarter pipe: the top half of the
     quarter-pipe "loops" of kind 3);
   - the curved corner walls, by height (`platform-wall-curve3-h1/h2/h4`).

   The platform quarter pipe (`platform-quarter-pipe`, 4 high) is not one of the area's
   parts. In the user's maps it stands beside roads and road-to-platform ramps, at road
   level, never beside the circuit floor. So it only matters for stunts on road (later, if
   a kind needs it). Every kind shares these parts. A kind that needs more (a ring, a tube,
   a loop half) names catalog blocks the same way.
2. **One layout rule per kind, in code** (one small module each, like slopes and banks),
   turning a few parameters into blocks. The alternative, a general rule language in the
   data files, would be a speculative abstraction, so this proposal doesn't do it. Where a
   kind has nothing to vary (the road loop's two halves), it stays a fixed prefab
   (prefab-format.md).
3. **In the spec, a stunt is a step on an area's path** (next to `straight`, `left` /
   `right`, `slope`, `bank`). It is laid from the band the car is on, and the area goes on
   after it. This covers "from the platform, up the wall and back onto the platform",
   which is not a transition piece. A road track gets onto the platform first
   (`platform-to-road2`, as the fixed wallrides do today). This is a spec format change,
   one step type per kind, each reviewed with its task.
4. **Physics per kind is a measured table model**, like banked curves (decision 90), not a
   simulation of riding a wall. For each kind: path length and time from its shape, exit
   speed = entry × a measured factor, a minimum entry speed (as in decision 91) and a
   maximum one only where the data shows one, and the height gained or lost.
5. **The validator and the generator** use the same layout module. Each kind gets its
   checks (overlap, footprint in bounds, straight run-in and run-out lanes, entry speed),
   and the generator picks kinds by track type weights, as with blocks and areas.
6. **Arrangements come from the user's maps and replays** (decision 63, answered by the user
   in session 42). How a kind is built is mostly the same everywhere and depends somewhat on
   the speed, so each kind's task measures it in the user's collection: how the blocks sit
   (corners, gaps, how a wall joins a pipe) and, from the replays, how it is driven (line,
   height, speed) at each speed. No hand-built reference maps are needed. The task asks
   the user only if the collection really disagrees with itself.

### B. The kinds, one task each

In order of how common they are, and how much they give fullspeed tracks:

| # | Kind | Step sketch (parameters) | Notes |
|---|---|---|---|
| 1 | **Wall bay (wallride U-turn / 90°)** | `{"wallride": "left", "angle": 180, "width": 8, "depth": 6, "height": 4, "runIn": 3, "runOut": 3}` | First. Details in C. Also brings back a wallride test and judging a turbo into a wallride (decision 126). |
| 2 | **Along a quarter pipe** (banked edge) | `{"straight": n, "pipe": "left", "height": h}`: a quarter-pipe row (walls on top optional) beside the band | The car rides up the edge on a turn. The simplest kind, and the most common element. |
| 3 | **Pipe to pipe** (the quarter-pipe "loop") | `{"pipeJump": "left", "gap": g, "over": "floor" \| "air" \| "ring", "levels": ±k, "switch": true/false}` | Up one pipe, across a gap of g cells, onto another pipe, usually turning 130–150°. Variants you named: switching pipes mid-loop (`switch`), gaining or losing a level (`levels`), a ring or tube in the gap. Measure the flight (gap widths, air time, landing) first. |
| 4 | **Road loop run-up** (10.3) | the loop prefab as today, plus a planned run-up (turbos, downhill) | Loops need ~306 km/h. Maybe also a loop into a quarter pipe (35 elements). |
| 5 | **Tubes** (10.4, removed: decision 168) | tube road pieces as blocks or a small kind of their own | 424 elements, mostly slow (median 308 km/h), little turning. |
| 6 | **Pipe + tube / ramp / ring combos** | from the maps, only if the kinds above don't already cover them | ~250 elements, very varied. Decided after 1–3. |

Task 10.2 ("prefabs from your maps") becomes this list: each row is filled from your
maps.

### C. Kind 1 in detail: the wall bay

**Shape.** The floor widens into a rectangle, and its far side and two corners carry the
wall. Real maps build straight rows with curved walls at the corners, never a wall that
bends all the way round.

```
      ╭──wall──wall──wall──╮      wall layer (+5): straight walls, curved corners
      │ qp    qp    qp  qp │      quarter-pipe row along the edge (qp)
      qp                  qp
      qp     floor        qp      the car enters in one lane, rides up and across the
      qp                  qp      far wall, comes down and leaves in the other lane
       ↑ in          out ↓
```

| Parameter | Meaning | Chosen by the generator from |
|---|---|---|
| `wallride` | the direction the car turns | the track |
| `angle` | 90 or 180 (270 later) | the track |
| `width`, `depth` | the bay's size in cells, which fixes the turn's radius | the speed (~9 cells across at 500–700 km/h) |
| `height` | wall levels on top of the quarter pipes (0, 1, 2, 4, 4 + 2) | the speed (climb 35–60 m) |
| `runIn`, `runOut` | quarter-pipe cells along the side before and after the corners | random within limits (the longer run-ups you asked for) |

**Physics:** exit = entry × the **typical** (median) factor, about 0.93 at 400+ km/h, and
the below-400 figures for slow entries (table 2). User (session 42): the speed lost depends
on how the car is driven, and bad driving shouldn't be the baseline. The same goes for every
kind. About 3 s in the bay. The straight `runIn` / `runOut`
lanes replace the wallride's `approach` / `departure` guess of 2 cells (decisions 81, 82).

**Generator:** in fullspeed, when a turn on the platform would need a very wide area (or
the car should lose speed), it can lay a wall bay instead.

**Road wallride (`wallride` prefab):** removed and remade from the same parts (user, session
42: "a really bad stopgap"): road → a platform-to-road piece → a short platform area with a
wall bay → back to road. Its four fixed layouts, their reference-map tests and the
`approach` / `departure` rules made for them (decisions 66, 81, 82) go with it.

## Proposed tasks (all in this PR, one per session)

In file order in `docs/plan.md`. Task numbers already in use keep their meaning (10.3 loops,
10.4 tubes).

- **10.1** this doc (your review).
- **10.2** the catalog `stunt` section (parts, both quarter-pipe sets), its reader and
  checks. No generation yet. (Was "prefabs from your maps": each later task now fills its
  kind from your maps.)
- **10.5** ✅ wall bay (kind 1, decision 142: built as a walled turn of an area, a 90° L-corner as in real maps, two of them a U-turn; the in-game test found fixes, **10.5b**, decision 143, `handoff/wallrides-10.5.md` (removed; git commit 80e2141)): the corners from your maps or a reference map, layout,
  builder, validator, physics, generator, in-game test (`demo.Challenge.Gbx`). May take
  two sessions (layout + build / physics + generator).
- **10.6** along a quarter pipe (kind 2).
- **10.7** pipe loops (kind 3; the user, session 51: three major variants, decision 156): **10.7a** lane-swap loops
  (2 wide, the car swaps lanes mid-loop), **10.7b** gap loops up (the front pipe and walls with a one-level gap over a
  road, the loop's other three quarters; the car comes back through the gap higher up, decision 157), **10.7c** the same
  driven down (done, decision 158: from a platform floor over a small ramp through an air gap, no roads), **10.7d** the pipe loops from roads, **10.7e** gap loops 2 wide with a lane change (rarer).
- **10.3** loops again: the run-up, and maybe loop → quarter pipe (kind 4).
- ~~**10.4** tubes (kind 5)~~ and ~~**10.8** combos (kind 6)~~: removed (user, session 57, decision 168): the tube
  pieces aren't drivable, basically decoration; combos are left to the user's check of every kind (10.9).
- **10.9 👤** the user checks every kind at the end for any that are missing (user,
  session 42: "wallrides alone make up a huge chunk").

## Review (user, session 42)

1. **Steps or pieces? A, steps** (user: "sounds better"). How a stunt appears in a track spec:
   - **A, a step on an area's path (proposed):**
     `"path": [{"straight": 3}, {"wallride": "left", "angle": 180, "width": 8, "height": 4}, {"straight": 5}]`.
     The stunt is part of the area, and the floor goes on after it. It shares the area's
     floor, width and border, and the join is automatic. The generator already grows areas
     step by step. The cost: the area code, already the biggest part, grows further.
   - **B, a piece of its own** (like a block or prefab): the area ends where the stunt
     begins, the stunt has its own floor, entry and exit, and a new area or road follows.
     Each kind is self-contained. But each kind needs its own floor and edge handling
     where it meets an area, and joining wide floor to wide floor through a separate
     piece is new (areas join other pieces through a one-cell road end today). What the
     driver sees as one stretch of platform becomes up to three pieces.

   Road tracks get stunts either way (road → platform-to-road → short area → back to road).
2. **Kinds:** fine. Wallrides are a large share on their own. The user checks every kind
   at the end for missing ones (task 10.9).
3. **Arrangements:** from the replay and map data, speed-dependent, physics included
   (A.6). No reference maps.
4. **Road wallride:** remove and remake it (C).
5. **Speed loss:** the typical (median) run, not the worst (C).
