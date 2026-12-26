# Track spec format

**Status: approved (task 2.1, with the user's answers from the review), implemented in
task 2.2** (`src/TrackManiaMaker.Core/Specs/`).

A **track spec** is a small JSON file that describes one track: which environment it is
for, and every piece from start to finish with its position on the grid. Everything
flows through it:

```
generator (random now, AI agent later) → track spec (JSON) → validator → builder → .Gbx
```

Each piece is saved **with its coordinates and rotation**, the same way the game stores
a block. That keeps the spec explicit: elevated or floating pieces are just a higher
`y`, and a gap is expressed by where the next piece is (a jump, task 9.5, see
[Pieces](#pieces)). The validator checks that consecutive pieces really connect (task 4.3). The spec does **not** hold road
variants/sub-variants: the builder picks those from the neighbours, like the editor does
(decisions 33, 35).

## Contents

- [Top level](#top-level)
- [Pieces](#pieces)
- [Areas](#areas)
- [Reading and writing](#reading-and-writing)
- [Examples](#examples)
- [How errors point at pieces](#how-errors-point-at-pieces)
- [Not covered (on purpose)](#not-covered-on-purpose)

## Top level

| Field | Required | Type | Meaning |
|---|---|---|---|
| `formatVersion` | yes | integer | Version of this format, currently `1`. Raised only when the format changes in a way old files can't be read with. |
| `name` | no | string | Map name shown in the game. When missing, the builder derives one (e.g. from the file name). |
| `environment` | yes | string | Environment id, e.g. `"Stadium"`. Picks the catalog, physics table and map template. |
| `trackType` | no | string | Track type id (tech, fullspeed, dirt, …; Phase 8). |
| `generator` | no | object | Who made the spec and how to make it again. Missing for hand-written or AI-written specs. |
| `pieces` | yes | array | The pieces in driving order: start first, finish last. |

`generator` object:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `name` | yes | string | Which generator, e.g. `"random"`. |
| `version` | yes | string | Generator version. Raised whenever a change makes the same seed produce a different track. |
| `seed` | yes | integer | `0` to `2147483647`. |
| `options` | no | object | The other generator inputs (e.g. `{"length": 20}`), so the run can be repeated exactly; the random generator also notes here the `subtype` the seed picked ([track-types.md](track-types.md#subtypes-issue-108-decision-236)). Values: strings or integers. |

Same generator name, version, seed and options + same catalog → identical spec, byte
for byte (decision 13).

## Pieces

| Field | Required | Type | Meaning |
|---|---|---|---|
| `block` | one of `block`/`prefab`/`area` | string | Catalog block id (Phase 3): a single block used as a piece. |
| `prefab` | one of `block`/`prefab`/`area` | string | Prefab id (Phase 6): several blocks with parameters. |
| `area` | one of `block`/`prefab`/`area` | string | Catalog area id (task 8.5): wide open floor laid along a driving line ([Areas](#areas)). Only an area piece has `width`, `shift` and `path`, and it has no `params`. |
| `x`, `y`, `z` | yes | integers | Grid position in block units, exactly as the game stores it. For a block that covers several cells it is the cell the game stores (in the reference map: the smallest x/z of the footprint, decision 33). A prefab is placed by the same rule, treated as one big block: the smallest x/z corner of all its cells ([prefab-format.md](prefab-format.md#placing-a-prefab-in-a-spec)). |
| `direction` | yes | `"North"`, `"East"`, `"South"`, `"West"` | Rotation as the game stores it. North = +Z, East = −X (decisions 33, 38). |
| `params` | no | object | Parameter name → value (string or integer), one of the options the catalog/prefab lists (decision 12). Missing parameters use the defaults. |

Rules:

- The first piece's position is the start of the track. There is no separate start
  field, and there is no "default placement": every spec says exactly where it is.
- The first piece must be a start, the last a finish; checkpoints are ordinary pieces in
  between (decision 21). The validator checks this (task 4.2), not the reader.
- **Left or right** is not a field or parameter. It follows from the piece's rotation
  and from which end touches the previous piece, as in the game. A mirrored shape that is
  its own game block is simply a different block id.
- **Jumps over gaps** (task 9.5, decision 124) have no field either: a gap is simply
  where the next piece is. A piece that doesn't touch the previous piece's exit but lies
  **straight ahead** of it — on the same line in the driving direction, 0–32 cells
  beyond the cell right after the exit, on any level, its entry facing back at the exit —
  is *jumped to*: the car flies from the exit to it. "0 cells" (the very next cell) only
  counts as a jump when the level differs, or when the exit is a ramp's lip (a road end
  that leads into the air, [catalog-format.md](catalog-format.md#how-two-pieces-connect)).
  A piece off to the side is not a jump (the car can't steer in the air): that stays a
  `geometry.connector` error. The joint checks for road type and slope
  (`geometry.connector-type`, `geometry.incline`) don't apply across a jump; the physics
  judges it instead (does the car get there, does it land cleanly;
  [physics-format.md](physics-format.md#how-the-physics-model-works)). Jumps only exist
  when the validator has a physics table (the CLI always has one); without one a gap is a
  `geometry.connector` error.
- **Crossings** (issue #41, decision 225) have no field either: the track crosses itself where two pieces share
  cells in one of these ways. Anything else that shares cells is a `geometry.overlap` error.
  - *A road crossing driven twice:* the same crossing block (`road-crossing`, `dirt-crossing`,
    `dirt-high-crossing`) listed twice at the same position, once per visit, the two visits at a right angle.
  - *A bridge driven over and under:* `dirt-high-bridge-high` and `dirt-high-bridge-low` at the same position and
    direction: the same game block, once along its upper and once along its lower road.
  - *Two wide areas on one level at a right angle:* they may share the plain floor and border beside a **straight**
    stretch of each line, not turns, slopes, turbos or checkpoints. The floor is laid once and the border
    goes around both.

  The builder writes a shared block once. On one level the player can turn off at the crossing, so with no
  checkpoint piece between the two visits the validator warns (`track.crossing-shortcut`); not at a bridge.
  It also warns about a bridge with only one of its roads driven (`track.half-bridge`): the other road is cut off at both ends.
- **Ring checkpoints** (task 9.17, decision 132): a ring hung in the air (`checkpoint-ring`) is a
  checkpoint piece between a jump's takeoff and its landing. Its road ends lead into the air, so
  it is jumped to (straight ahead of the takeoff, as above) and jumped from (the landing straight
  ahead of it). The car flies through it in one flight from the takeoff to the landing; the
  physics checks that it passes through the ring's opening (`physics.jump-ring`).

## Areas

An **area piece** (task 8.5, decision 94) is open floor, e.g. the Stadium platform, laid
as one wide piece. Full-speed maps drive on platform areas 2–4 cells wide and cross them
in wide curves ([platform-areas.md](platform-areas.md)); a chain of single cells can only
turn inside one cell.

| Field | Required | Type | Meaning |
|---|---|---|---|
| `area` | yes | string | Catalog area id, e.g. `"platform-area"`. |
| `width` | yes | integer | Cells across the driving line, 1–12. |
| `shift` | no | integer | Moves the band sideways by whole cells, positive = to the left of the line. Default 0. |
| `path` | yes | array | The driving line from the entry: steps `{"straight": n}` (n cells on), `{"left": n}` / `{"right": n}` (a quarter turn the size of an n × n GT curve: radius n − ½ cells). A straight step may add `"floor": "<block id>"`, one of the catalog area's `strips`: its cells, the band's whole width, are that block instead of the area's floor, turned to the driving direction, and the car gets the block's effect where the line reaches it, e.g. `{"straight": 1, "floor": "circuit-turbo"}` = a turbo strip (decision 97). Such a floor may add `"across": n` (1 to the band's width; default the whole width, task 8.18, decision 122): only n cells of each row are that block, the one the driving line runs through and n − 1 next to it, spread as evenly as the band allows (an odd one on the side with more of the band, the left if equal), e.g. `{"straight": 2, "floor": "circuit-turbo", "across": 1}` = a single turbo cell on the line, two rows deep. Each row the line enters starts the block's effect again. A straight step of at least 2 cells may instead add `"slope": "up"` or `"down"` (decision 101): its rows climb or fall across the band's whole width with the catalog area's `slope` pieces, flat to flat: slope start, n − 2 slope straights, slope end (downhill the same pieces turned round, in reverse order); with the Stadium pieces n rows climb 2 × (n − 1) levels, e.g. `{"straight": 3, "slope": "up"}` = 4 levels up. A straight step may instead add `"checkpoint": "<block id>"`, one of the catalog area's `checkpoints` (task 8.7, decision 104): that block replaces the floor on the one cell of the step's first row that the driving line passes, turned to the driving direction; the rest of the row stays floor. The car must pass it like a checkpoint piece, e.g. `{"straight": 1, "checkpoint": "platform-checkpoint"}`. A straight step may lay its `slope` **sideways** instead (task 8.9, decision 110): `"side": "left"` or `"right"` and `"rows": r` (2–6): beside the band (after a shoulder of one more flat cell) lie r slope rows along the whole step, rising away from it (`up`) or falling away (`down`): slope start, r − 2 straights, slope end, then another shoulder and a band as wide as this one, 2 × (r − 1) levels higher or lower; the line changes lanes over them (a half cosine over the step) to that band's middle, and the area goes on from there, e.g. `{"straight": 14, "slope": "down", "side": "right", "rows": 2}`. A turn may add `"bank": r` (2–6): at the turn's end, the r rows up to the band's outer edge (on the turn's outside) are a **bank**: a slope start as wide as the flat floor next to it reaches (so a hairpin's whole end) and slope straights rising outwards, each only as wide as the band in it (decision 215), with the top wall beyond; the line crosses them as it turns, e.g. `{"left": 9, "bank": 3}, {"left": 9}` = a banked hairpin. A single banked turn is a **banked curve** (issue #83, decision 231) with one of two runs of its own (at least r + 1 cells): `"runOut": n` = over the n cells after the turn the line comes back down off the bank (a half cosine, r + 1 cells over to the turn's inside), onto the floor beside the bank's foot, where the path goes on; `"runIn": n` = the same the other way round: the bank lies where the turn starts, the line moving up onto it (r + 1 cells to the turn's outside) over n cells before the turn. The run belongs to the turn's step, unlike a walled turn's; one whose bend is no tighter than a turn of size s has n ≥ π √((r + 1)(s − ½) / 2), e.g. `{"left": 9, "bank": 3, "runOut": 13}`. A banked turn may also name a `"floor"` from the catalog area's slope `bank` `turbos`, or a `"checkpoint"` from its `checkpoints` (task 8.15, decision 111), not both: that block replaces the slope straight the line runs along just past the turn's end (the line's own row, which must be a slope straight row of the bank), at its y, turned so that it tilts like the bank and the line enters it through an end it may (a checkpoint's intended one); a block that tilts the wrong way is refused, naming the one that fits (Stadium: a left turn's bank rises to the car's right → `circuit-turbo-left`, `platform-checkpoint-left`; a right turn's → the `-right` ones). A turbo boosts where the line reaches its cell; the car must pass a checkpoint like any other, e.g. `{"left": 9, "bank": 3, "checkpoint": "platform-checkpoint-left"}, {"left": 9}`. A banked turbo may add `"along": k` (1–6) and `"across": n` (1 to the bank's slope straights, r − 1; both default 1 on a bank, task 8.24, decision 123): k cells of the line's row, centred on the turn's end (an odd one after it), and n rows across the bank at each of them, the line's row and n − 1 next to it spread as evenly as the straights allow (an odd one on the side with more); every cell must be a slope straight of the bank, and those in the line's row must lie on the line (a turbo too long for the line's stay in its row is refused). Each cell the line enters starts the turbo again, e.g. `{"left": 9, "bank": 3, "floor": "circuit-turbo-left", "along": 3}` = three banked turbos along the row, `"across": 2` on the same bank = both its slope straights. The area's entry and exit may not lie on a bank. A turn may instead **slope** (task 8.16, decision 113): `"slope": "down"` or `"up"` with `"rows": r` (2–6): going down, r slope rows run along the heading the turn starts with, from where it starts, one cell beyond the band on the turn's inside (decision 198; slope end at the top, r − 2 straights, slope start), falling away from the band, and beyond them the floor is 2 × (r − 1) levels lower; the line crosses them as it turns (the slope end almost along it, the way fast runs go down in the user's maps) and goes on at the lower level. Going up is the same turn driven the other way: the rows run along the heading the turn ends with, back from its end, and the area goes on 2 × (r − 1) levels higher. Each row reaches as far as the band does on it or beside it, starting at the earliest 3 cells before the line reaches the top row (decision 198): until then the band stops short of the rows, and where a descent starts the floor before the turn ends beside the top row's end in a square flat inner corner, the row's own side border closing the row; the other row ends get the slope's side borders or step pieces. The turn must be at least r + 2 + (extra cells on its inside) in size, and has no bank, floor or checkpoint of its own, e.g. `{"right": 22, "slope": "down", "rows": 3}`. A turn may instead be **walled** (a wallride, task 10.5, decisions 142 and 144): `"wall": h`, the wall's height in levels (at least 2: a 1-high wall is too thin to ride), which the catalog area's stunt `walls` and `corners` must each stack to (the highest part first, e.g. 6 = a 4-high and a 2-high wall); optional `"runIn": a` and `"runOut": b` (0 or more, default 0). The ring along the two outer sides of the turn's square (as wide as its size plus the band's extra cells on the outside) holds the area's quarter pipe (facing the floor, at its level) with a wall stacked on it, starting `a` cells back beside the straight step before the turn and running on `b` cells beside the straight step after it (those steps must be flat straights at least that long); at the corner the curved corner wall, stacked as high, stands at the pipes' height over the last two ring cells of each side and the diagonal cell between them, with nothing below it. The band must be **2 cells wide** (decision 145; the corner floor below is provisional and may still change with the user's in-game tests). The floor is a **lane along each row of pipes**: the lane beside the first row ends a cell before its last pipe, the lane beside the second row starts a cell after the corner wall, and the square where they would cross, the cells between the lanes' ends and the turn's inside cell between them are empty (no floor, no border: the floor runs into the air, as in many real maps), so neither the floors nor a border piece join the lanes and the car can't turn on the floor: it must ride the wall (task 10.5d, decision 148). A walled turn has no bank, slope, floor or checkpoint of its own. On the wall there is no grip limit, and the car keeps the quarter pipe's measured `wallExit` share of its speed (physics-format.md), entering at least at its `minEntrySpeed`. Each row of pipes **steps down** away from the corner (task 10.5d, decision 146): the pipe j cells from the row's far end carries a wall min(h, j) high, so the far pipe is bare, and the row needs at least h + 1 pipes (the walls must stack to every height up to h); the row the pipes beside the turn's square start depends on the band's extra cells. A walled corner may add `"radius": r` (task 10.5f, decision 153; default 3): its curved corner wall goes round an r × r square, stacked from the catalog area's stunt `corners` of that radius (Stadium: 3 or 2); a radius-2 wall stands over the last ring cell of each side and the diagonal cell, so each row of pipes runs one cell closer to the corner, facing air there (the lanes stop where they do at radius 3, else they would touch). Its wall physics are the pipe's at radius 3 and its lowest corner part's at any other radius (Stadium radius 2: `platform-wall-curve2-h1`, entered from 292 km/h, keeping 0.94), e.g. `{"left": 3, "wall": 4, "runIn": 6, "runOut": 6, "radius": 2}`. Two walled turns the same way with a straight between them that the first one's `runOut` fills share one row (a walled U-turn joined by a wall), which stays full height. A walled turn may add `"uturn": true` (task 10.5d, decision 147): a **smooth 180°** wallride, its size then 3 (the corner walls'). The line comes back on a lane right beside the one it went in on, heading the other way; both lanes' outsides are lined with pipes, from `a` cells back beside the entry lane and `b` beside the exit lane (each at least h + 1, stepping down away from the U); past the lanes' end two corner walls stand side by side at the pipes' height (no wall between), and the 2 × 4 cells inside them are empty. The band's second cell must lie on the side the U turns to: the lanes' inner cells are border walls back to back for as long as the lanes run side by side (and one row on, where one lane ends before the other), so each lane's floor is the one cell beside its pipes, which the line runs on (decision 148). The car rides the walls all the way round, e.g. `{"straight": 6}, {"left": 3, "wall": 4, "runIn": 6, "runOut": 6, "uturn": true}, {"straight": 6}`. A smooth 180° may be `"radius": 2` (task 10.5g, decision 154): its size is then 2 and its band **1 cell wide**: the two 1-cell lanes run side by side and touch (no border walls between them, the one exception to the rule below, as in the user's maps), the two radius-2 corner walls stand side by side past their end over 2 × 4 cells, the cells between them (one row) empty, e.g. `{"right": 2, "wall": 4, "runIn": 6, "runOut": 6, "uturn": true, "radius": 2}` on a 1-wide area. Its exit lane lies right beside the entry lane, so the path must turn away from it before the area ends. **No walled turn (but a radius-2 smooth 180°) can be driven round**: the floor before it and the floor after it must not join through the area's floor, its border pieces (which cars ride up) or its quarter pipes, side by side or only at a cell corner; two border pieces back to back don't join (decision 148). **A walled turn needs room after it** (task 10.5d step 4, decision 150): the car leaves the wall heading into the turn's inside, so the line must run straight for at least 8.8 cells after the curved wall (its end at the corner square's edge; a smooth 180°'s at the lanes' end) before the area ends or turns again, e.g. a straight step of 7–8 cells after a corner of size 3 on a 2-wide band (by the band's side), 9 after a smooth 180° (a walled U-turn joined by a wall keeps to the wall between its corners). A flat straight step (no slope) may add **a row of quarter pipes** beside it (task 10.6, decision 155): `"pipe": "left"` or `"right"`, and optionally `"wall": h` (1 or more, which the catalog area's stunt `walls` must stack to; default none). Beside every cell of the step, on that side of the band, the area's quarter pipe stands in the border's place, at the floor's level and facing the band's edge cell, with the wall stacked on it; the border closes round the row's ends. The driving line stays on the band (the car may brush the pipes, keeping its speed, as in the user's maps), and the cells must be free (not the area's own floor, slopes or another stunt), e.g. `{"straight": 6, "pipe": "left"}`, `{"straight": 4, "pipe": "right", "wall": 4}`. A plain straight step of exactly 2 cells (no floor, slope, checkpoint, pipe or wall of its own) may be a **lane-swap pipe loop** (task 10.7a, decision 156) on a **1-wide band**: `"loop": "left"` or `"right"`, the lane the car comes out on, and optionally `"climb": k` (levels, negative = down; a wall the catalog area's stunt `walls` stack to). As the user's maps build it: the entry lane's floor in the step's first row, the area's quarter pipe in its second row facing back at it, with the area's stunt `top` (the loop end) stacked on it; the exit pipe in the next lane beside the first row, facing on, with its loop end, the exit lane's floor beside the second row; and a lone loop end over each lane's floor beside the other lane's pipe, facing as that pipe, so the four loop ends make one 2 × 2 roof at one height. A climb is a wall stacked under the entry pipe's loop end (up: the exit pipe and lane stand k levels higher) or under the exit pipe's (down), the roof level. The car goes up the entry pipe, over the top and down the exit pipe: the line moves over to the next lane across the two cells, and the car has the loop end's physics there (as a wall's, `physics-format.md`: at least its `minEntrySpeed`, keeping its `wallExit` share, its `wallPath` counting for the time), e.g. `{"straight": 2, "loop": "right"}`, `{"straight": 2, "loop": "left", "climb": 2}`. Climbing 5 levels or more (task 10.7e, decision 160) the car has the loop end's `climb` physics instead. A plain straight step of exactly 2 cells may instead be a **gap loop** (task 10.7b, decision 157) on a **1-wide band**: `"loop": "gap"` and `"climb": k` (levels up, at least the area's pipe height: k − 4 with the Stadium pieces is the wall under the gap, which the catalog area's stunt `walls` must stack to; negative: driven down, task 10.7c). The car comes out in the same lane. As the user's maps build it: the entry floor in the step's first row; in its second row the front column: the area's quarter pipe facing back at the floor, walls stacked on it up to level k + 1 (the floor after the loop, k, plus one: a road's level over the platform's), there the stunt `gap` `road` facing back (the gap the car comes out through), one level of air, then walls up to the loop end (`top`) on top; over the entry floor the stunt `gap` `pipe` (the exit pipe) on another such road at k + 1, both facing on, its loop end level with the front one. The floor goes on k levels higher from the cell past the front column, so a straight step must follow. The car goes up the front pipe, over the top, down the exit pipe and out through the gap: the line runs straight on across the two cells, rising, and the car has the exit pipe's physics there (as a lane-swap loop's the loop end's), e.g. `{"straight": 2, "loop": "gap", "climb": 6}`. A gap loop driven up may add `"arrow": true` (task L2, decision 190): the lowest piece of the wall on its front pipe is the catalog area's stunt sign with its `up` skin (the game's up arrow), the rest of the wall stacked above, as the user's maps build it; the wall must be tall enough for the sign (Stadium: climbing 6 or more), e.g. `{"straight": 2, "loop": "gap", "climb": 6, "arrow": true}`. With a negative climb, −k (k ≥ the area's pipe height − 1: 4 with the Stadium pieces), the gap loop is **driven down** (task 10.7c, decision 158), as the user's maps build it from a platform floor (no roads): the stunt `gap` `ramp` replaces the upper floor's cell right before the step (turned so the car enters it on its North side; that cell must be plain floor, so a straight step must come before it); the front column in the step's first row: the area's quarter pipe at the lower floor's level facing on, walls on it up to the upper floor's level (k − 4 high with the Stadium pieces, their top flush with that floor), two levels of air (the gap), walls up to the loop end, which stands a pipe's height over the upper floor; in the second row the area's quarter pipe standing at the upper floor's level, facing back at the front column, with its loop end level with the front one; under it the lower floor, which goes on from there k levels lower (a straight step after it). The car takes off from the ramp through the gap over the wall's top, goes up the second pipe, over the top and down the front pipe, coming out under the second pipe; the line runs straight on across the two cells, falling, and the car has the stunt `gap` `pipe`'s `down` physics there, e.g. `{"straight": 2, "loop": "gap", "climb": -5}`. A turn of size 1 on a **1-wide band** may be a **turnaround** (task 10.10, decisions 169 and 170): `"turnaround": n`, the quarter pipes in its row (at least 5), optionally `"catch": 1` or `2` (default 2) and `"checkpoint"` (one of the catalog area's `checkpoints`). The line comes back on the lane right beside the one it went in on, on the turn's side. As the user's maps build it: a row of the area's quarter pipes with the stunt `top` (loop end) right on each (the far one bare), past the lanes' end the catch, the same columns facing back, and a lone loop end in the corner between them facing as the catch. With a 2-wide catch the row stands beside the lane in (a flat straight of at least n cells before the step) and the catch across both lanes; its checkpoint lies 3 cells back in the lane back (that straight at least 3 long; decision 172) with the area's sign twice back to back on the lane in beside it and one cell nearer the catch, shutting that lane, both with the arrow skin pointing to the side the row stands on from the lane in (to the turnaround going in, to the checkpoint coming back). With a 1-wide catch the row stands beside the lane back (a flat straight of at least n cells after the step) and the catch across that lane only; its checkpoint lies at the catch's foot. `"ramp": true` (issue #25, decision 208) drops the car onto a small ramp (the catalog area's stunt `hop`): with an ordinary checkpoint the ramp stands in the checkpoint's own cell (without one, in its place); with `"checkpoint"` the `hop` `ring` (Stadium: `checkpoint-ring`) the ring stands in the lane back in place of the floor, one level below it, 2 cells back from a 1-wide catch and 3 from a 2-wide one, and the `ringRamp` one cell nearer the catch: the car hops over the hole through the ring (its own `turnaroundRing` physics; the ring may not stand on the ground level). A 2-wide catch then needs at least 5 cells after it. The car rides up the row, round the catch and back (the area's quarter pipe's `turnaround` physics), e.g. `{"straight": 14}, {"left": 1, "turnaround": 8, "checkpoint": "platform-checkpoint"}, {"straight": 10}`. The two lanes touch, so the path must turn away from the lane in before the area ends. |
| `x`, `y`, `z`, `direction` | yes | | Placed like a prefab: the area is laid out entered from the South into its first cell, driving North, then turned by `direction` and moved so the smallest x/z of all its cells is at `x`/`z`; `y` is the level of the floor at the entry (after a slope the floor is higher or lower). |

How the floor is laid: the line starts in the middle of the entry cell's South side. Every
cell the band around the line touches is floor: `width` cells across on a straight, the
extra cells split between both sides, the odd one on the inside of the first turn (on the
right when there is no turn); `shift` moves them. A turn of size n ends in the middle of
a cell side again, where the next piece joins through the area's exit (type of the
catalog area, flat, entry and exit one way only). The cells above the floor (the area's
`clearance`) belong to the piece too, so nothing is built on the driving surface.
If the catalog area has a `border` (task 8.6, decision 95), a ring of border pieces lies in
the cells touching the floor, facing it: a straight piece beside a side, an inner corner
where the floor touches two sides, an outer corner where it only touches diagonally. A cell
the floor surrounds on three sides or two opposite ones becomes floor. The row behind the
entry and the row beyond the exit stay open, where the neighbouring pieces join. The ring
and its clearance belong to the piece (so `x`/`z` is the smallest x/z including the ring),
derived like the floor and not listed in the spec. Beside the rows of a slope the ring is
the catalog area's sloped border pieces instead (the left and right piece for each slope
piece, looking uphill, at the slope piece's level and facing the same way); the flat ring
before and after lies at the level of the floor it touches. The rows of a sideways slope or
a bank get the same pieces at both their ends (never beside flat floor: the shoulders and
the bank's width see to that). A bank's row that ends before the row below it is closed with the
catalog area's diagonal step pieces instead, the slope `top` wall between them (decision 215). Beyond
a bank's top row comes the `top` wall (2 levels above the slope straight, facing the same way),
its two ends closed by the `topLeft` and `topRight` corners (decision 114).

The validator reports `spec.unknown-area`, and `spec.invalid-area` (at `width`, `shift`
or `path`) for a walled turn whose band isn't 2 wide, whose wall is under 2 high or can't be stacked, whose floor, corner or run doesn't fit, whose straight after it is too short for the car to drift back into its lane, or that can be driven round on the floor (a smooth 180° whose band's second cell lies on the wrong side, a path that comes back beside or over its own lane), for a row of quarter pipes on a step that isn't a flat straight, whose wall can't be stacked or whose cells aren't free, for a lane-swap loop that isn't a plain straight step of 2 cells on a 1-wide band, whose climb can't be stacked or whose pipes or lanes aren't free, for a gap loop that isn't a plain straight step of 2 cells on a 1-wide band, neither climbs nor drops, whose walls can't be stacked, whose cells aren't free or that has no floor right past it (driven down, no plain floor right before it for its ramp, or no ramp in the catalog), for a turn tighter than the band inside it (size ≥ extra cells on its inside + 2),
a shift that moves the band off the line, or a path that runs back into its own entry or
exit. The physics drives the area along its line, flat, or over the slope rows it crosses:
across a row as across a slope block driven straight (decision 101), stretched by the angle
the line crosses it at (decision 110).

```json
{ "area": "platform-area", "x": 21, "y": 2, "z": 9, "direction": "West",
  "width": 3, "shift": 1, "path": [{"straight": 2}, {"left": 9}, {"straight": 1}] }
```

## Reading and writing

Reading is strict, because a mistake silently producing a different track is worse
than an error (especially for an AI agent writing specs):

- Unknown fields, duplicate fields, missing required fields, wrong types, not
  exactly one of `block`/`prefab`/`area`, empty ids, a `formatVersion` other than `1`, a direction
  that isn't one of the four names, decimal numbers and `null` values are all errors.
- Field order and whitespace don't matter.

Writing is stable, so the same spec always gives the same bytes:

- UTF-8 without BOM, `\n` line endings, 2-space indent, final newline.
- Fields in the order of the tables above; `params`/`options` keys in alphabetical
  order. Optional fields that are not set are left out (never `null`).

## Examples

The block and prefab ids are real; the positions in example 3 are illustrative. The examples are shown compact;
written files put every field on its own line.

### 1. The demo track (what `build --demo` makes)

```json
{
  "formatVersion": 1,
  "name": "Demo",
  "environment": "Stadium",
  "pieces": [
    { "block": "road-start",    "x": 16, "y": 1, "z": 13, "direction": "North" },
    { "block": "road-straight", "x": 16, "y": 1, "z": 14, "direction": "North" },
    { "block": "road-straight", "x": 16, "y": 1, "z": 15, "direction": "North" },
    { "block": "road-straight", "x": 16, "y": 1, "z": 16, "direction": "North" },
    { "block": "road-finish",   "x": 16, "y": 1, "z": 17, "direction": "North" }
  ]
}
```

### 2. The user's reference map

Start, 2 straights, GT curve (a right turn), checkpoint, finish — the exact positions
and rotations stored in `testdata/reference-stadium.Challenge.Gbx` (decision 33).

```json
{
  "formatVersion": 1,
  "name": "TMMakerTest",
  "environment": "Stadium",
  "pieces": [
    { "block": "road-start",      "x": 19, "y": 1, "z": 16, "direction": "North" },
    { "block": "road-straight",   "x": 19, "y": 1, "z": 17, "direction": "North" },
    { "block": "road-straight",   "x": 19, "y": 1, "z": 18, "direction": "North" },
    { "block": "road-curve-gt2",  "x": 18, "y": 1, "z": 19, "direction": "East" },
    { "block": "road-checkpoint", "x": 17, "y": 1, "z": 20, "direction": "East" },
    { "block": "road-finish",     "x": 16, "y": 1, "z": 20, "direction": "East" }
  ]
}
```

### 3. A track with a prefab (Phase 6 onward, positions illustrative)

Single blocks and prefabs mix freely; a prefab is only used for multi-block
arrangements such as a loop (decision 61).

```json
{
  "formatVersion": 1,
  "environment": "Stadium",
  "generator": { "name": "random", "version": "0.3.0", "seed": 12345, "options": { "length": 5 } },
  "pieces": [
    { "block": "road-start",      "x": 10, "y": 1, "z": 4, "direction": "North" },
    { "block": "road-straight",   "x": 10, "y": 1, "z": 5, "direction": "North" },
    { "prefab": "loop",           "x": 9,  "y": 1, "z": 6, "direction": "North" },
    { "block": "road-checkpoint", "x": 10, "y": 1, "z": 10, "direction": "North" },
    { "block": "road-finish",     "x": 10, "y": 1, "z": 11, "direction": "North" }
  ]
}
```

## How errors point at pieces

Every error names the piece by its **0-based position in `pieces`** (`pieceIndex`; the
start is 0) and the exact field as a JSON Pointer (`path`), so an AI agent knows what
to change. Errors about the spec as a whole have no `pieceIndex`. For a prefab piece,
`blockIndex` says which of its blocks is affected (0-based, prefab order).

Reading errors (task 2.2) have `checkId`, `path`, `pieceIndex` and `message`, e.g.
`spec.unknown-field` at `/pieces/2/parms`; `validate` reports them in the same JSON as
the checks. The validation result (task 4.1) adds `expected`/`actual`/`delta` where
useful, and a list of `warnings` (lower driving quality, the track is still built,
decision 53):

```json
{
  "valid": false,
  "errors": [
    {
      "pieceIndex": 4,
      "path": "/pieces/4",
      "checkId": "geometry.connector",
      "message": "Piece 4 does not start where piece 3 ends.",
      "expected": { "x": 16, "y": 1, "z": 20 },
      "actual": { "x": 17, "y": 1, "z": 20 },
      "delta": { "x": 1 }
    }
  ],
  "warnings": []
}
```

A jump over a gap that fails is reported on the piece the car takes off from (task 9.5,
decision 124): `physics.jump-short` (the car doesn't reach the road after the gap with
margin, or at all; the message says the takeoff speed it would need),
`physics.jump-landing` (it meets the road after the gap too steeply) or
`physics.jump-blocked` (it flies into a cell another piece fills, or into an area's border
wall; where the car jumps into or out of an area, the end-row cell it crosses and its two
neighbours get no border pieces, decision 125; reported for every flight, not only over
gaps, decision 212). A ring checkpoint the flight misses is
`physics.jump-ring`, on the ring's piece (task 9.17, decision 132): the message says how far
above or below its opening the car passes, or that it falls down before the ring.

## Not covered (on purpose)

- **Multilap tracks and branches/shortcuts.** A spec is one line from start to finish.
- **Scenery** (blocks that are not part of the driven line).
- **Road variants, pillars/supports under elevated pieces** — the builder's job.
- **Mood, medal times, author.** Mood comes from the map template. Medal times are not in the spec:
  `build` writes the simulated time as the author time and the other medals behind it (decision 193; no physics
  table, no medals). The author is the tool's name.
