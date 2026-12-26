# Prefab format

**Status: approved (task 6.1, with the user's answers from the review, decisions 61–63).**
Implemented in task 6.2.

> Every Stadium prefab is now built by a `layout` rule (road loop, road wallrides, road pipe loops; see the
> sections below). Stunts on platform areas are not prefabs but steps of an area's path
> ([dynamic-prefabs.md](dynamic-prefabs.md), [spec-format.md](spec-format.md#areas)).

A **prefab** is a track element made of **several** catalog blocks that must sit in one
exact arrangement, which the blocks' road ends can't guarantee on their own. Examples
from the user: a loop is two halves that touch at the top with no road end there, so
they could easily be misaligned; stunt blocks (quarter pipes, wallride blocks, …) have
no road ends at all and are simply slotted together the way they fit. A prefab
captures such an arrangement once, from a map built in the game, so the generator and
an AI agent can place it as one piece.

Everything that joins through road ends stays a **plain catalog block** in specs:
start, finish, checkpoints, straights of any length, curves of every radius, slopes.
The generator already chains those itself, so wrapping them in prefabs would add
nothing (decision 61).

Parameters (decision 12) choose between a few fixed arrangements, e.g. a wallride's
length. Each choice gives one fixed list of blocks.

## Contents

- [Files](#files)
- [Top level](#top-level)
- [Prefabs](#prefabs)
- [Parameters and variants](#parameters-and-variants)
- [Blocks inside a prefab](#blocks-inside-a-prefab)
- [Road ends of a prefab](#road-ends-of-a-prefab)
- [Placing a prefab in a spec](#placing-a-prefab-in-a-spec)
- [Block by block (physics, errors, building)](#block-by-block-physics-errors-building)
- [Reading](#reading)
- [Example](#example)
- [First prefabs](#first-prefabs)
- [Not covered (on purpose)](#not-covered-on-purpose)

## Files

One file per environment next to the catalog: `data/prefabs/<Environment>.json`, so the
first one is `data/prefabs/Stadium.json`. A prefab may only use blocks from the catalog
of the same environment. The spec's `environment` picks both files.

## Top level

| Field | Required | Type | Meaning |
|---|---|---|---|
| `formatVersion` | yes | integer | Version of this format, currently `1`. |
| `environment` | yes | string | Environment id, must match the file name, e.g. `"Stadium"`. |
| `prefabs` | yes | array | The prefabs (below), in any order; ids must be unique. May be empty. |

## Prefabs

| Field | Required | Type | Meaning |
|---|---|---|---|
| `id` | yes | string | Our id, used in specs: lowercase letters, digits and `-`, e.g. `loop`. Must not be the id of a catalog block, so an id always means one thing. |
| `description` | no | string | A short note for people. |
| `weight` | no | integer ≥ 0 | How often the random generator picks this prefab, relative to the catalog's blocks and other prefabs — the same meaning as a block's `weight` (catalog format, decision 85). Default `1`. `0` = never picked. |
| `approach` | no | object | How the car must arrive (decision 81): `straightCells` (1 or more) cells of straight road right before the entry, or, if `curveParam` names a `left`/`right` parameter, a curve turning that way (straight road may lie between it and the prefab). With `tightCornersOnly: true` (not together with `curveParam`) the cells are only needed after a tight corner (a flat 90° corner inside one cell); wide and banked curves, prefabs and the start may be closer (decision 235). Checked as `track.approach`; the generator follows it. |
| `departure` | no | object | The same for the road after the exit (decision 82): `straightCells` of straight road, or a curve turning the `curveParam` way, before anything else; the finish ends it. Checked as `track.departure`. |
| `params` | no | array | The parameters (below). None = the prefab has exactly one variant. |
| `variants` | yes, unless `layout` | array | One arrangement per combination of parameter values (below). |
| `layout` | no | object | Instead of `variants` (task 10.5c, decision 151): the variants are **built by a rule in code** from the parts named here, one for every combination of the parameters' options; the prefab then has no `variants`. `kind` names the rule: `road-wallride`, `road-lane-swap-loop`, `road-gap-loop`, `road-pipe-into-loop`, `road-loop-onto-pipe`, `road-pipe-row-into-loop` or `road-loop`. `road-pipe-row-into-loop` (issue #68, decision 227): fields `pipe`, `top` (the loop end), `left` and `right` (the loop halves) and either `toRoad` and `toRoadMirror` (as `road-wallride`'s: from a road) or `landing` (the floor cell: from a platform); parameters exactly `side`; how it is laid out: [Pipe row into a road loop](#pipe-row-into-a-road-loop). `road-loop` (task 10.3, decision 165): fields `left` and `right` (the loop half of each side, one road end each); parameters exactly `side` (`left`/`right`); how it is laid out: [Road loop](#road-loop). `road-wallride`: fields `pipe` (the road-level quarter pipe), `walls` and `corners` (straight and curved walls stacked on it, as an area's stunt parts, [catalog-format.md](catalog-format.md)), `toRoad` and `toRoadMirror` (the flat road-to-platform piece with one road end that the road runs into beside the pipes: the pipes on its left looking from its road end, or on its right), optional `uturn` (true: a smooth 180°, decision 152); the corners' size is the turn's radius (2 or 3 in TMNF, all corner parts the same size); parameters exactly `turn` (`left`/`right`), `wall` (the height, at least 2), `run-in` and `run-out` (the quarter pipes before and after the corner, each at least wall + 1). How it is laid out: [Road wallride](#road-wallride). A built variant also carries a driving line (on the wall) and, where its second row is short, a `departure` of straight road (room to drift back, decision 150) unless the prefab names its own. `road-lane-swap-loop` and `road-gap-loop` (task 10.7d, decision 159): fields `pipe` (the road-level quarter pipe), `walls` (stacked on it), `top` (the loop end), `toRoad` (the flat one-cell road-to-pipe piece in front of each pipe the car drives into or out of) and, for a gap loop driven down or onto a platform, `road` (the dead-end road in its gap); optional `landing` (a gap loop up onto a platform: the floor block whose road end type the exit takes);
for a gap loop between a platform and a road (decision 161) `platform` (`entry` or `exit`), `platformPipe`, `landing` and, driven down from a platform, `ramp` (the small ramp the car takes off from); for a lane-swap loop between a platform and a road, `platform` (`entry` or `exit`: the lane on the platform), `platformPipe` (its quarter pipe) and `landing` (its floor cell); for a lane-swap loop, optionally `signs` (walls with arrow skins, task 10.7f); parameters exactly `side` (`left`/`right`) and `climb` (levels, a wall must stack to it) for a lane-swap loop, `climb` alone (not 0; negative = driven down, at least the pipe's height either way) for a gap loop. How they are laid out: [Road pipe loops](#road-pipe-loops). `road-pipe-into-loop` (issue #24, decision 207): the lane-swap loop's fields and parameters (`platform` only `entry`), plus `left` and `right`, the road loop half of each side. `road-loop-onto-pipe` (issue #26, decision 210): the same without `signs`, `platform` only `exit`. |
| `sources` | yes | array | Where the arrangement comes from, same fields as in the catalog ([Provenance](catalog-format.md#provenance)). Usually a reference map built by the user. |
| `unconfirmed` | no | array of strings | As in the catalog: informational. |

## Parameters and variants

`params` entries:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `name` | yes | string | Parameter name used in specs, lowercase letters, digits and `-`, e.g. `length`. |
| `options` | yes | array of integers or of strings | The allowed values, e.g. `[2, 4]`. Not mixed, no duplicates. |
| `weights` | no | array of positive integers | One per option (task 10.7h, decision 161): how often the generator tries each, e.g. `[3, 1]`; a variant weighs the product of its options' weights. Default: all alike. |
| `default` | yes | integer or string | Used when a spec leaves the parameter out. Must be one of `options`. |

`variants` entries:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `when` | yes if the prefab has `params` | object | Parameter name → value: which choice this variant is for. Must name every parameter. |
| `blocks` | yes | array | The blocks, in driving order (below). At least two. |
| `connectors` | yes | array | The prefab's road ends (below). |

**Every combination of options has exactly one variant**, written out in full: no
rules like "repeat this block *n* times" to learn or get wrong, and different choices
may use completely different blocks.

## Blocks inside a prefab

`blocks` entries use the same fields as spec pieces, in the prefab's own local grid
(as if the whole prefab faced **North**, like a catalog block):

| Field | Required | Type | Meaning |
|---|---|---|---|
| `block` | yes | string | Catalog block id. Prefabs are made of blocks only, not of other prefabs. |
| `x`, `y`, `z` | yes | integers | Where the block is stored, relative to the prefab (same rule as a spec piece). |
| `direction` | yes | `"North"`, `"East"`, `"South"`, `"West"` | The block's rotation inside the prefab. |

The list is in **driving order**: the block the car enters first, then the next, and
so on (for a loop: the first half, then the second half). The blocks **don't have to
be joined by road ends** — the arrangement itself is the fact, copied from a map built
in the game. Checked when the file is read:

- no two blocks share a cell;
- the local grid is **normalised like a block's**: the smallest `x` and `z` of all
  cells are `0`, and no cell is below `y = 0`, so there is only one way to write each
  prefab and its position in a spec means the same as a block's;
- start, finish and checkpoint blocks are not allowed inside a prefab (they stay single
  pieces, so the start/finish and checkpoint rules keep working piece by piece).

Each block keeps its own catalog rules, e.g. an air-only block must be in the air
where the prefab is placed (checked with the track, since it depends on the height).

## Road ends of a prefab

A prefab's `connectors` are its road ends to the rest of the track, with the same
fields as catalog connectors (position, side, type, flow, incline) plus which block
they belong to:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `block` | yes | integer | Index in `blocks` of the block this road end is on. |
| `x`, `y`, `z`, `side`, `type`, `flow`, `incline` | as in the catalog | | In the prefab's local grid. The cell must be one of that block's cells. |

- **Exactly 2 road ends**: the first is the **entry** (on the first block), the second
  the **exit** (on the last block). Together with the driving order of `blocks` that
  fixes which way the prefab is driven; unlike most blocks, a prefab is not turned
  around by entering it from the other end (a loop has a right way to drive it). If a
  prefab really can be driven both ways, both road ends get `flow` `both` and the
  blocks are driven in reverse order.
- When the block has a road end on that cell and side in the catalog, the type and
  incline must be the same and the flow one the block allows (a block's `both` end may
  be the prefab's `in` entry, not the other way round). When it has none (stunt blocks without road ends), the prefab's
  road end is the only place this fact lives, and its source is the reference map.
- Connecting a prefab to the pieces before and after it uses exactly the catalog rule
  ([How two pieces connect](catalog-format.md#how-two-pieces-connect)). So to the
  validator and the generator a prefab is one piece with cells and 2 road ends, like
  a block; the generator can't place half a loop, because half a loop isn't a piece.

## Placing a prefab in a spec

A spec piece with `prefab` stores its position and rotation with **the same rule as a
block** (catalog format, [Rotation](catalog-format.md#rotation)): turn the whole prefab
(all its cells and road ends, and every block's position and direction inside it)
right 1, 2 or 3 times for East, South, West, shift it so the smallest `x` and `z` are
`0` again, and add the piece's `x, y, z`. So `x, y, z` is the smallest-x/z corner of
the whole prefab, at the level of its local `y = 0`. `params` picks the variant.

## Block by block (physics, errors, building)

A prefab is one piece for placing and connecting, but it never hides its blocks
(decision 62). Before the checks run, the track is **expanded** into the list of every
block in driving order, each with its world position and direction and with
`pieceIndex` + `blockIndex` (its index in the prefab's `blocks`; a plain block piece
has no `blockIndex`). This one list is what:

- the builder writes to the map;
- the overlap, bounds, placement and checkpoint checks look at;
- physics walks along, block by block — e.g. the speed going into the second
  half of a loop. Extra physics facts (e.g. the minimum speed to get round a loop) are
  in the physics table's `blocks` ([physics-format.md](physics-format.md#values));
- error messages point into: `pieceIndex` names the spec piece and `blockIndex` the
  block inside it, as the spec format already describes.

## Reading

Strict, like the spec and the catalog (decision 41): unknown or duplicate fields,
missing required fields, wrong types, `null`, decimals, duplicate ids (also against the
catalog's block ids), unknown block ids, an empty `options`/`variants`/`sources` list,
fewer than 2 blocks, a `default` that isn't an option, a variant for a combination that
doesn't exist, a missing or doubled combination, overlapping blocks, a grid that isn't
normalised, a start, finish or checkpoint block, not exactly 2 road ends, a road end on a cell its
block doesn't cover or that contradicts the block's own road end, a negative `weight`, and an
`environment` that doesn't match the file name are all errors. Errors name the prefab
by `id` and the field by JSON Pointer, e.g. `/prefabs/2/variants/1/blocks/0/direction`.

The file is written by hand, so there is no writer.

## Example

**Illustration only** — the positions are made up to show the shape of the file. The
real loop comes from the user's reference map (decision 63).

```json
{
  "formatVersion": 1,
  "environment": "Stadium",
  "prefabs": [
    {
      "id": "loop",
      "description": "Road loop: two halves that touch at the top.",
      "variants": [
        {
          "blocks": [
            { "block": "loop-half-a", "x": 0, "y": 0, "z": 0, "direction": "North" },
            { "block": "loop-half-b", "x": 0, "y": 0, "z": 2, "direction": "South" }
          ],
          "connectors": [
            { "block": 0, "x": 0, "y": 0, "z": 0, "side": "South", "type": "StadiumRoadMainClip", "flow": "in" },
            { "block": 1, "x": 0, "y": 0, "z": 3, "side": "North", "type": "StadiumRoadMainClip", "flow": "out" }
          ]
        }
      ],
      "sources": [{ "type": "reference-map", "ref": "testdata/reference-stadium-loop.Challenge.Gbx" }]
    }
  ]
}
```

## First prefabs

Every arrangement comes from the user's maps and replays; nothing is guessed (hard rule).

| Prefab | What we know from the game data | Source |
|---|---|---|
| `loop` ✅ | `StadiumLoopLeft` and `StadiumLoopRight`: 31 cells each (3 wide, 11 high, 2 deep), one road end each (South on the bottom cell). | Done from the user's loop map (decision 64): parameter `side` (left/right); built by a `layout` with the line the replays drive (task 10.3, decision 165, [Road loop](#road-loop)). |
| `road-wallride`, `-r2`, `-uturn` ✅ | `StadiumPlatformLoopStart`, `StadiumPlatformToRoad2`/`Mirror`, the platform walls (catalog). | Done from the user's maps and replays (tasks 10.5c, 10.5e, decisions 151, 152), built by a `layout` (below): radius 3, radius 2, a radius-3 smooth 180°. |
| `road-lane-swap-loop` (`-from-platform`, `-to-platform`), `road-gap-loop`, `road-gap-loop-to-platform`, `-from-platform` ✅ | `StadiumPlatformLoopStart`, `StadiumPlatformLoopEnd`, `StadiumPlatformToRoad`, the platform walls, `StadiumRoadMain` (dead end). | Done from the user's maps and replays (task 10.7d, decision 159), built by a `layout` (below): the platform's pipe loops (lane-swap, gap up, gap down) from roads. |
| `pipe-into-loop`, `-from-platform` ✅ | The road pipe loops' parts and the `loop`'s halves. | Done from the user's maps and replays (issue #24, decision 207), built by a `layout` ([Road pipe loops](#road-pipe-loops)): up a pipe column, down a road loop half. |
| `loop-onto-pipe`, `-to-platform` ✅ | The same parts. | Done from the user's maps and replays (issue #26, decision 210), built by a `layout` ([Road pipe loops](#road-pipe-loops)): up a road loop half, down a pipe. |
| `pipe-row-into-loop`, `-from-platform` ✅ | The same parts, `StadiumPlatformToRoad2`/`Mirror`. | Done from the user's maps and replays (issue #68, decision 227), built by a `layout` ([Pipe row into a road loop](#pipe-row-into-a-road-loop)): up a row of pipes as in a turnaround, down a road loop half. |
| `wallride` (removed) | The four fixed layouts of decision 66. | Removed in task 10.5 (decision 142, user: "a really bad stopgap"): wallrides are now walled turns of platform areas, built by rules from the area's stunt parts (spec-format.md, "Areas"; dynamic-prefabs.md). The old prefab stays in `testdata/prefabs/` for the tests of the approach/departure rules. |
| ramp / jump | `StadiumRamp` (one road end), `StadiumRampLow`, `StadiumCircuitRampBig`, `StadiumCircuitRampSmall1x05/1x1` (no road ends). | Not prefabs: plain blocks with a lip road end, and jumps over gaps are spec-level (decision 124, [spec-format.md](spec-format.md#pieces)). |

## Road wallride

A `road-wallride` layout (task 10.5c, decision 151) lays a walled corner beside roads, as the user's
maps build them, in the prefab's grid (entered from the South into its entry cell, driving North;
a right turn's pipes on the left, a left turn is the mirror image):

- the road runs straight into the `toRoad` piece (`toRoadMirror` on a left turn), two cells long, in
  front of the first two pipes of row A; past it there is **no floor**: the car rides the pipes;
- row A: `run-in` pipes facing the lane; the curved 3 × 3 corner wall stands on the pipes' top
  (their height, 4) right after the row's last pipe, stacked to `wall` levels; row B: `run-out` pipes
  after it, facing the lane the car leaves on;
- each pipe carries a straight wall min(`wall`, j) high, j = pipes from its row's far end (the far
  pipe bare, decision 146);
- the exit piece (`toRoadMirror` on a right turn, `toRoad` on a left) lies in front of row B's last
  two pipes, its road end the prefab's exit;
- the line is the platform wallride's (decision 149): from the lane's middle (1.5 cells off the pipes'
  outer side) onto the wall, 0.04 cells off it round the corner at radius 2.96, and back; where a row
  is shorter than that move (8.5 cells before, 8.8 after) it is squeezed in, and the straight road
  after the exit (`departure`) makes up the room after the wall (decision 150). The wall stretch is
  the corner's: its lowest corner part's `minEntrySpeed` and `wallExit` in the physics table (radius 2
  and 3 are taken at different speeds, decision 152); the move to and from the lane has no grip limit;
- a smooth 180° (`uturn`): a second corner wall beside the first (its mirror image), row B's pipes
  on the U's other side running back, the car leaving on the lane beside them (2 cells from the
  entry lane, nothing between) over the exit piece in front of their last two pipes; the line one
  half circle round both corner walls;
- the shape holds the blocks and the air the car drives through (every cell under its line, up to
  the wall's top), so nothing else is placed there.

## Road pipe loops

The `road-lane-swap-loop` and `road-gap-loop` layouts (task 10.7d, decision 159) lay the platform areas'
pipe loops (decisions 156–158) as the user's maps build them from roads, in the prefab's grid (entered
from the South into its entry cell, driving North). Every pipe the car drives into or out of has the
`toRoad` piece in front of it, facing as the pipe (its road end away from it), at the pipe's foot:

- **lane-swap** (`side`, `climb`): the entry piece, then the entry pipe facing back at it with
  `climb` levels of wall (going up) and the loop end on it; one cell back in the lane to the `side`,
  the exit pipe `climb` levels up facing on, with −`climb` levels of wall (going down) and its loop
  end, then the exit piece; a lone loop end over each piece facing as the other lane's pipe, so the
  four loop ends are one roof 2 × 2. With `signs` (optional layout field, task 10.7f, decision 164), the
  entry pipe's wall has the sign at its foot, its arrow (`skins`) the `side`, where the wall is at least
  as tall as the sign (the rest stacked above). With `platform`, that lane has `platformPipe` on a `landing` floor
  cell instead, a level lower (a platform lies a level below a road at the same height; `climb` is the
  road's levels): its taller pipe keeps the roof level at `climb` 0. The line moves over one cell across the two cells (a smoothstep:
  no bend where the straight road joins) and rises or falls smoothly; the car rides the loop over
  both cells (the loop end's `minEntrySpeed`, `wallExit`, `wallPath`);
- **gap, up** (`climb` > 0): the entry piece under the exit pipe; the front pipe facing back at it,
  walls up to the gap (two levels of air at `climb` and `climb` + 1), 3 levels of wall and the loop
  end; the exit pipe at `climb` + 1 over the entry facing on, its loop end level with the front one;
  the landing piece past the front column at `climb`, the exit. The car rides the loop over the first
  two cells (the pipe's physics), rising smoothly, then drives on at the landing's level;
- **gap, up onto a platform** (`landing`, `climb` > 0): the platform areas' gap loop (decision 157) from a road:
  the entry piece under the exit pipe; the front pipe facing back at it, walls up to the `road` (a dead
  end facing back) at `climb` + 1, a level of air, walls and the loop end; the exit pipe on its own
  `road` at `climb` + 1 over the entry, facing on. The exit is the front column's far side at level
  `climb`, of the `landing`'s road end type: the floor the car lands on is the next piece;
- **gap, down** (`climb` < 0, the drop d = −`climb`): the entry piece at level d; the front column the
  pipe facing on, walls up to the `road` (a dead end facing as the pipe) at level d, two levels of air,
  a wall and the loop end; one cell on, the pipe standing at level d facing back, its loop end level with
  the front one, over the exit piece at level 0. The car drives on into the front column, then rides
  the loop to the cell past it (the pipe's `/down` physics), falling smoothly;
- **between a platform and a road** (task 10.7h, decision 161; `climb` the car's levels, a platform floor
  lying a level below a road at the same height): with `platform` `entry`, **up** the `landing` floor cell
  at level −1, the front column `platformPipe` on it facing back, walls up to the gap (two levels of air
  at `climb`), walls and the loop end; `platformPipe` standing at `climb` over the entry floor facing on,
  the exit piece past the front column at `climb`; **down** (−`climb` = d) the `ramp` at the platform's
  level d − 1 (entered from behind), the front column the pipe at level 0 facing on, walls up to the
  platform's level, two levels of air, walls and the loop end; `platformPipe` standing on the platform's
  level one cell on, the exit piece under it. With `platform` `exit`, **down**: the entry piece at level
  d, the front column `platformPipe` on a `landing` floor cell at level −1, walls up to the `road` at
  level d, two levels of air, a wall and the loop end; the pipe standing at level d one cell on, the
  `landing` floor under it (the exit). Up onto a platform is the `landing` build above.
- **pipe into a road loop** (`road-pipe-into-loop`, `side`, `climb` the car's levels; decision 207): the entry piece
  and the pipe facing back at it (with `platform` `entry`, `platformPipe` on a `landing` floor cell at level −1),
  `climb` + 3 levels of wall (at least 0; with `signs`, an arrow to the `side`) and the loop end, whose top lies 11
  levels over the road of the loop half (`left` or `right`). The half stands at `climb` right in front of the column,
  over the entry, facing back; its road end, the exit, is beside the entry piece, two lanes to the `side`. The car
  rides the whole line (the half's `pipe` physics);
- **road loop onto a pipe** (`road-loop-onto-pipe`, `side`, `climb` the car's levels; decision 210): the loop half
  (`left` or `right`) facing on at level 0, its road end the entry; right behind its open top (one cell back, two lanes
  to the `side`) a row of two pipe columns facing on, the second one lane further out, each the pipe (with `platform`
  `exit`, `platformPipe`) at `climb`, 3 − `climb` levels of wall and the loop end, whose top lies 11 levels over the
  half's road. The exit is in front of the outer pipe: the `toRoad` piece alone, or `landing` floor at `climb` − 1 in
  both lanes. The car rides the whole line (the half's `ontoPipe` physics);
- the shape holds the blocks and the air the car drives or flies through (over the pieces, the gap).

## Pipe row into a road loop

The `road-pipe-row-into-loop` layout (issue #68, decision 227), in the prefab's grid (entered from the South, driving North):

- a row of 7 quarter pipes beside the entry lane, on the other side than `side`, facing it, with the loop end right on
  each and on past them at the same height. From a road (Standortfaktor): `toRoad`/`toRoadMirror` along the first two,
  which have no loop end, and one loop end past the row. From a platform (нσяızση): 4 `landing` cells, the first pipe
  without a loop end, two past the row;
- right after them the loop half, facing on: `right` coming back on the left, `left` on the right. Its open top stands
  over the entry lane, 11 levels over its road, level with the loop ends' top; its road end is the exit, two lanes to the
  `side`, facing back, 3 levels under the car's level going in;
- the line runs out onto the row and from 3.8 cells before the half steadily back across, a radius (1.33 cells) past the
  half's edge and out. The last 8 cells before the half and the half are the ride (the half's `pipeRow` physics).

## Road loop

The `road-loop` layout (task 10.3, decision 165) lays the classic road loop as the user's loop map builds
it (decision 64), in the prefab's grid (entered from the South, driving North):

- the `side`'s half at (0, 0, 2) facing North (left) or (2, 0, 2) (right), its road end the entry; the same
  half at (2, 0, 0) facing South (left) or (0, 0, 0) (right), its road end the exit, facing North 4 cells to
  the `side` and one cell back (the entry's row continues beside the exit);
- the line is the loop seen from above, as the user's replays drive it (61 runs): from the middle of the
  entry's road end across to the exit's (a smoothstep, no bend where the straight road joins), a radius
  (1.33 cells) ahead of the road ends and then a radius behind them; the car rides the loop along all of
  it (the half's `minEntrySpeed`, `wallExit`, `wallPath`), so it never brakes for the loop as for a curve;
- the shape holds the two halves' cells.

## Not covered (on purpose)

- **Jumps over gaps** are a spec-level matter ([spec-format.md](spec-format.md#pieces)). A `layout`'s shape
  holds the air its line crosses, so nothing else is placed there.
- **Stunt blocks entered from something other than road:** a platform floor joins through the layout's `landing`
  cell and its road end ([Road pipe loops](#road-pipe-loops)).
- **Prefabs inside prefabs.**
- **Which track type uses which prefab:** without a track type the generator picks by
  `weight`; a track type ([track-types.md](track-types.md)) has its own weights instead.
