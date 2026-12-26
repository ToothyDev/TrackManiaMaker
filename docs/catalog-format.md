# Block catalog format

**Status: approved (task 3.1, with the user's answers from the review, decisions 43–47).**
Implemented in task 3.5. Extended in Phase 9 for the full block set: connector types that
fit each other (`connectorPairs`, decision 84), block `weight` (decision 85), and blocks
without a game clip (`platform-surface`, decision 87). Task 9.5 added the ramps' lips,
road ends that lead into the air (decision 124); task 9.17 the ring checkpoint's opening (decision 132).

The **block catalog** is a JSON file per environment that lists the game blocks the
tool may use and everything the code needs to know about them: the game's block name,
which grid cells the block covers, where a car can drive in and out of it, and where
each fact came from. Specs refer to blocks by their catalog id
([spec-format.md](spec-format.md)); the validator and the builder read the catalog to
check and place them. No block facts live in code (decisions 10, 14).

## Contents

- [Files](#files)
- [Top level](#top-level)
- [Blocks](#blocks)
- [Cells and connectors](#cells-and-connectors)
- [Rotation](#rotation)
- [How two pieces connect](#how-two-pieces-connect)
- [Areas](#areas)
- [Provenance](#provenance)
- [Reading](#reading)
- [Example](#example)
- [Not covered (on purpose)](#not-covered-on-purpose)

## Files

One file per environment: `data/catalog/<Environment>.json`, named by the environment
id exactly like the map templates (`data/templates/Stadium.Challenge.Gbx`), so the
first one is `data/catalog/Stadium.json`. A spec's `environment` picks the file.

## Top level

| Field | Required | Type | Meaning |
|---|---|---|---|
| `formatVersion` | yes | integer | Version of this format, currently `1`. |
| `environment` | yes | string | Environment id, must match the file name, e.g. `"Stadium"`. |
| `grid` | yes | object | Size of the map grid and the ground level (below). |
| `connectorTypes` | yes | array of strings | The connector types blocks may use, e.g. `["road"]`. A connector with any other type is an error, so typos are caught. |
| `connectorPairs` | no | array of `[type, type]` | Connector types that fit *each other* instead of only themselves (decision 84), e.g. the game's banked road comes as a Left and a Right clip, and only a Left end meets a Right one. Each entry names two different, known connector types; a type can be in at most one pair. Default: none — every type only fits itself. |
| `openEndClip` | no | object | The game's cap on a road end that joins nothing (decision 189): `block`, the game name the builder puts in the empty cell beyond such an end (as a clip block), and `connectorTypes`, the known connector types whose open ends get it. Only ends of blocks without a variant get one. Default: none. |
| `terrain` | no | object | The ground blocks the builder lays under blocks that need them ([Terrain](#terrain), decision 221). Required when a block has a `terrain`. |
| `blocks` | yes | array | The blocks (below), in any order; ids must be unique. |
| `areas` | no | array | Kinds of open floor a spec can lay as one wide piece ([Areas](#areas), decision 94). Default: none. |

`grid` object:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `sizeX`, `sizeY`, `sizeZ` | yes | integers | Map size in cells. Stadium: 32 × 32 × 32 (the template map). The grid-bounds check (task 4.4) uses it. |
| `groundY` | yes | integer | The `y` of blocks standing on the ground. Stadium: 1 (decision 32). The builder sets the game's ground flag for blocks at this height. |

## Terrain

The ground (Stadium: dirt) the builder lays under a track, worked out from the pieces: a spec doesn't mention it (decision 221).
Heights are the `y` of the ground block: one below `groundY` for a patch at ground level, then up in steps. Neighbouring cells,
diagonal ones too, differ by at most one step.

| Field | Required | Type | Meaning |
|---|---|---|---|
| `flat`, `border`, `hill` | yes | strings | Game names: flat ground (one cell, a road stands on top of it), the border of a patch at ground level, and the flank of higher ground (fills `step` cells upwards). |
| `step` | yes | integer > 0 | Cells from one height to the next. Stadium: 2. |
| `clip`, `clipConnectorTypes` | yes | string, array | The cap on an open road end of these connector types that faces flat ground (instead of `openEndClip`; ends facing a border or a hill get none). |
| `tiles` | yes | array | The border and hill pieces, facing North: `low` = the neighbours that lie lower (`North`, `NorthEast`, … `NorthWest`; a diagonal only when both cells beside it are not lower), `variant` = the game's variant, `borderLooks` and `hillLooks` (default 1) = how many sub-variants there are, which only look different. Turned all four ways they must cover every shape. |

A block's `terrain` says what it stands on, block facing North:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `bareGround` | no | boolean | At `groundY` the block may also stand on the bare ground (grass), and does unless a neighbour needs the patch there. Only for blocks on flat ground. Default `false`. |
| `cells` | yes | array | One entry per column that needs ground: `x`, `z`, `y` (the ground block's, counted from the block's own `y`: `-1` = right under it), `surface` (`flat`, `border` or `hill`; a border only at ground level, a hill only above) and for the latter two `low`, as above. |

A block with a `terrain` may be placed at every height the ground can have, whatever its `placement`.

## Blocks

| Field | Required | Type | Meaning |
|---|---|---|---|
| `id` | yes | string | Our id, used in specs: lowercase letters, digits and `-`, e.g. `road-straight`. |
| `gameName` | yes | string | The block name as the game stores it, e.g. `StadiumRoadMain`. Copied from game data or a reference map, never made up. |
| `role` | yes | `"start"`, `"finish"`, `"checkpoint"`, `"normal"` | What the block means for a race. The start/finish check (task 4.2) and checkpoint check (task 4.6) use it. |
| `variant` | no | integer | The variant number the builder writes (straight road = 3, decision 33). Default `0`. |
| `groundLooks` | no | integer ≥ 1 | How many looks (sub-variants 0, 1, …) the block has when it stands on the ground (decision 224). They only look different; the builder picks one by cell. Off the ground it is always 0. Default `1`. |
| `directions` | no | array | The rotations the block may be placed in. Default: all four. |
| `placement` | no | `"any"`, `"ground"`, `"air"` | Where the block works: `ground` = only at `grid.groundY` (e.g. scenery), `air` = never at `groundY` (e.g. the airship). Default `"any"`. Checked by the validator. |
| `intendedEntry` | no | integer | For blocks that can be driven both ways but have an intended orientation with small visual differences (checkpoints): index in `connectors` of the connector meant as the entry. The generator places the block that way; the validator doesn't complain about the other way. |
| `cells` | yes | array | The grid cells the block covers (below). |
| `connectors` | yes | array | Where a car can drive in or out (below). May be empty for blocks without road ends (stunt blocks such as quarter pipes and walls, decision 65); those are only used inside prefabs. |
| `cost` | no | integer | Copper price of the block (decision 36). Unused: map prices come from `data/coppers/` (decision 199). |
| `skins` | no | object | The pictures this block can show, by name: the game file stored as the block's skin (task 10.7f, decision 164). Names: `left`, `right` (a stunt sign's arrows), `up` (a gap loop's arrow, task L2, decision 190). Stadium: `platform-wall-pub-h2` `left` `Skins\Any\Advertisement\SignLeft.bik`, `right` `…\SignRight.bik`, `up` `…\SignUp.bik` (the game's own animated arrows). |
| `terrain` | no | object | What the block stands on ([Terrain](#terrain)). Default: whatever is there. |
| `weight` | no | integer ≥ 0 | How often the random generator picks this block, relative to the others (decision 85). Default `1`. `0` = the generator never picks it, e.g. a block whose behaviour isn't modelled yet. |
| `description` | no | string | A short note for people, e.g. "GT curve, 2 × 2". |
| `sources` | yes | array | Where the facts come from ([Provenance](#provenance)). At least one. |
| `unconfirmed` | no | array of strings | Names of fields whose value is inferred and not yet confirmed, e.g. `["cells", "connectors"]`. Informational only: the generator uses these blocks too, since in-game tests are how issues are found (decision 46). |

## Cells and connectors

All positions inside a block are in the block's own **local grid**: as if the block
were placed facing **North**, with cell `(0, 0, 0)` being the cell the game stores as
the block's coordinate. Local positions are whole numbers of cells, like everything
else in the grid; `y` counts cell levels upward (a slope's upper end is at `y = 1`).

`cells` entries: `{ "x": 0, "y": 0, "z": 0 }` — every cell the block occupies. The
no-overlap check (task 4.5) uses them.

`connectors` entries:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `x`, `y`, `z` | yes | integers | The local cell the connector is on: one of `cells`, or the cell right beneath one of them, for a road surface that starts in the top of the cell below the block (decision 129: the thin platform slopes `platform-slope-straight`/`-end`, whose low end is 1.3 m below their own lowest cell; the game gives them no unit there). |
| `side` | yes | `"North"`, `"East"`, `"South"`, `"West"` | The side of that cell the road passes through, in local terms (North = +Z, East = −X, decisions 33, 38). |
| `type` | yes | string | One of the catalog's `connectorTypes`, e.g. `"road"`. Two connectors fit if their types are equal, or if `connectorPairs` names them as a pair (decision 84). |
| `flow` | yes | `"in"`, `"out"`, `"both"` | Which way the car may pass: a start only lets the car **out**, a finish only **in**, ordinary road either way. |
| `incline` | no | `"flat"`, `"up"`, `"down"` | How the road is tilted at this end, seen when **driving out** through it: `up` = still climbing, `down` = still descending. Default `"flat"`. Added after the review (decision 52): slope blocks use the same connector type for flat and sloped ends. |

**Connector types** are the game's kinds of road ends that can't be joined to each
other (user: e.g. a yellow one for regular road, blue for tilted road, red/white/black
for dirt road). Each kind is one id in `connectorTypes`; which ids exist is mostly
data from the game files (task 3.2, the clip name), not guessed. A block that changes
from one kind to another (e.g. road to dirt) simply has connectors of two different
types. One type is our own, not a clip name: `platform-surface`, the flat top of the
platform blocks, which the game gives no clip at all but cars do drive across — added
only where the survey (decision 83) actually measured cars crossing there (decision
87). Two more are ours: `platform-bank-left` and `platform-bank-right`, the side ends of a
**banked platform** (a platform slope driven across, rising 2 levels over the cell;
decision 99). Looking out of the block through the end, the high side is on the left or
on the right, and a left end always meets a right one (`connectorPairs`, like the banked
road's clips); the end sits on the cell below the bank's low edge. Five more are ours
(task 9.5, decision 124): the **lips** of the ramps, the road end where the car leaves a
ramp flying — `ramp-lip-road` (`road-ramp`, StadiumRamp), `ramp-lip-road-low`
(`road-ramp-low`, StadiumRampLow), and for the platform ramps, entered on the platform
(`platform-surface`) and left over the lip, `ramp-lip-platform-big`
(`circuit-ramp-big`), `ramp-lip-platform-small-1x05` and `ramp-lip-platform-small-1x1`.
A lip has `flow` `out` and `incline` `up`. A connector type **leads into the air** when an
ordinary (not start) block can be left through it but no block can be entered through a
type it fits; this is worked out from the catalog, not a field. One more is ours (task 9.17,
decision 132): `ring-hoop`, the opening of the ring checkpoint hung in the air
(`checkpoint-ring`, StadiumCheckpointRingV), two road ends (South and North, `flow` `both`) on
the ring's third cell, where the car flies through. A checkpoint whose road ends are all of a
type that only such checkpoints have is a **ring**; its type leads into the air too (worked
out, not a field), so a ring is only reached, and only left, by a jump. Surface grip for physics is a separate matter for the physics table (task 7.1),
and so is where the road surface really sits for a type whose clip doesn't sit level
with the cell floor (the physics table's `surfaces`, decision 88).

"Height" of a connector (brief: position, direction, height, surface) is its cell's
`y`. If the game data (task 3.2) shows connectors that sit between cell levels, this
format gets an extra field in a reviewed change.

## Rotation

A block placed with `direction` East, South or West is the North version turned right
1, 2 or 3 times (North → East → South → West, seen from above, since turning right
from North faces East = −X):

- Each cell `(x, z)` turned right once becomes `(−z, x)`; `y` stays.
- Each connector side turns the same way: North → East → South → West → North.
- After turning, the footprint is shifted so its smallest `x` and `z` are `0` again:
  the game stores that corner as the block's coordinate (seen for the GT curve in the
  reference map, decision 33). The game's block data agrees (decision 49), and the
  builder's read-back tests (task 3.6) check it.

So a world position = the spec piece's `x, y, z` + the turned, shifted local position.

## How two pieces connect

Piece *i* connects to piece *i + 1* (task 4.3) when an **exit** of *i* and an
**entry** of *i + 1* face each other:

- exit = a connector with `flow` `out` or `both`; entry = `in` or `both`;
- the entry's cell is the neighbour of the exit's cell on the exit's side
  (North: `z + 1`, East: `x − 1`, South: `z − 1`, West: `x + 1`), same `y`;
- the entry's side is the opposite one (the two sides touch), and the connector
  types **fit**: either they are the same type, or the catalog's `connectorPairs`
  names them as a pair (decision 84) — a banked road's Left end only meets a Right
  one, never another Left;
- the inclines must fit: driving out of the exit `up` means driving in through the
  entry `up`, i.e. the entry's own `incline` (seen driving out through it) is `down`;
  `flat` meets `flat`. A mismatch is an error (`geometry.incline`, decision 100, which
  replaced decision 53's warning): slope start/end pieces go between flat and sloped road.

For a block with two `both` connectors (e.g. a curve), the connector that touches the
previous piece is the entry and the other one the exit. That is how left and right
follow from placement (decision 40).

**Jumps** (task 9.5, decision 124): when no entry touches the exit, piece *i + 1* may
instead lie straight ahead of it, up to 32 cells on and on any level, its entry facing
back: the car flies there ([spec-format.md](spec-format.md#pieces)). The type and incline
rules above don't apply across a jump. A road end that **leads into the air** (a ramp's
lip) can only be followed by a jump, even onto the very next cell at the same level.

## Areas

An **area** is open floor the car crosses in any direction, like the Stadium platform
(task 8.5, decision 94). A spec lays it as one piece along its own driving line
([spec-format.md](spec-format.md#areas)); the catalog only says what it is made of.

| Field | Required | Type | Meaning |
|---|---|---|---|
| `id` | yes | string | Area id, used by spec pieces (`"area": "platform-area"`) and track type weights. Unique among blocks and areas. |
| `floor` | yes | string | Catalog block placed on every cell of the area. Must be one cell with flat road ends of `connectorType` only. |
| `connectorType` | yes | string | Type of the area's entry and exit road ends; any piece with such a road end joins it. |
| `clearance` | no | integer | Levels above every floor cell that must stay empty so the surface can be driven on. Default 0. Stadium: 1 (the platform's road surface is 6.7 m up its cell). |
| `border` | no | object | The border ring around the floor (task 8.6, decision 95): `straight`, `innerCorner`, `outerCorner`, each a catalog block one cell across and no taller than the floor plus `clearance`. The ring lies in the cells touching the floor: a straight piece has the floor on its North side, an inner corner on its North and West sides, an outer corner only diagonally beyond its North-East corner (each turned to fit). Optionally (task 8.10, decision 120) smoother pieces where the border turns: `diagIn` and `diagOut` (both or neither), one cell across, standing like the inner and outer corner: along a 45° stair step an inner corner is `diagIn` unless the floor goes on beyond both of its arms, an outer corner is `diagOut` when a `diagIn` stands beside it; and `curves`, a list of `{block, floor, open}`, largest first: a block standing on the floor's level, no taller than the floor plus `clearance`, with `floor` and `open` cells `{x, z}` in its own frame (facing North, like its cells); it is laid, turned any way, wherever the `floor` cells are floor at its level and the `open` cells and its own cells are not, its cells being ring cells or free cells behind the ring, and those cells get nothing else. Default: open edges. Stadium: `circuit-border-straight`, `circuit-border-corner-in`, `circuit-border-corner-out`, `circuit-border-diag-in`/`-out`, curves `circuit-border-curve-gt4`, `-gt4-out`, `-gt3`, `-gt3-out`, `-gt2`, `-gt2-out`. |
| `strips` | no | array of strings | Blocks a straight step of the area's path may lay as a strip across the whole width (decision 97), e.g. turbos. Each must be a normal one-cell block with flat road ends of `connectorType` on its South and North sides. Default: none. Stadium: `circuit-turbo`. |
| `checkpoints` | no | array of strings | Checkpoint blocks a straight step of the area's path may put on the one cell of its first row that the driving line passes, in place of the floor (task 8.7, decision 104). Each must be a checkpoint one cell across (it may be taller), with flat road ends of `connectorType` on its South and North sides. Default: none. Stadium: `platform-checkpoint`. |
| `slope` | no | object | The pieces a straight step of the area's path slopes with (task 8.8, decision 101): `start` (South road end flat, North up), `straight` (South down, North up), `end` (South down, North flat), each one cell across with those two road ends of `connectorType` (North higher than South), and `border`: `startLeft`, `startRight`, `straightLeft`, `straightRight`, `endLeft`, `endRight`, each one cell across, standing beside its slope piece on the left or right looking uphill, at its y and facing the same way; optionally `top` (task 8.9, decision 110): the wall along the high edge of a bank (slope straights driven across), one cell across, in the cell beyond the top row, standing on the slope straight's high side and facing the same way; an area can only have banked turns with it; optionally `topLeft` and `topRight` (task 8.17, decision 114, only with `top`): the corner pieces closing the top wall's left and right ends (looking uphill), one cell across, in the cell beside the wall's end, at the wall's y and facing the same way (without them those cells stay empty); optionally `steps` (task 8.19, decision 115, only with `top`, all of its fields or none): the pieces closing a step between slope rows of different lengths, each one cell across and facing uphill — `bottom` (the wall under a slope straight row's low edge where no row lies below, 1 level below it) and `diagIn`, `diagOut`, `cornerIn`, `cornerOut` each with `Left`/`Right` (the step's end, looking uphill) and `Top`/`Bottom` (Top: the longer row is below, Bottom: above), e.g. `diagInLeftBottom`: an inner piece stands in the shorter straight row's end cell at its y (`diagIn` when the other row is 1 cell longer, else `cornerIn`), an outer piece in the cell next to the longer row's end cell, at the y of that row's wall (`diagOut` with a `diagIn`, else `cornerOut`); without `steps` a sloped turn's rows still follow the curve and every row end gets its side border; optionally `curves` (task 8.20, decision 117, only with `steps`, all of its fields or none): the curved step pieces, each within 2 × 2 cells and facing uphill — `in` and `out` each with `Left`/`Right` and `Top`/`Bottom` as for `steps`, e.g. `inLeftBottom`; a sloped turn lays an inner piece where a slope straight row is 2+ cells shorter than a straight beside it and ends flush with the straight on its other side (task 9.16, decision 131: Bottom where the longer row is above, at the lower straight's y; Top where it is below, at the shorter row's y; covering the shorter row's end cell, the next cell of the longer row's wall and the flush row's end cell; never beside a slope start or end row), and an outer piece at a 1-cell step between two straights next to a step of 2+ cells on the shorter row's other side (covering the diagonal pair's two cells and the wall's corner cell; Top at the shorter row's y, Bottom 1 below it); optionally `bank` (task 8.15, decision 111): the blocks a bank carries — `straight`, the slope straight driven across (the same game block as `straight`, the same way round, its two ends on opposite sides, e.g. of types `platform-bank-left/right`), and lists `turbos` (normal blocks) and `checkpoints` (checkpoint blocks), each one cell across with two ends on opposite sides of the straight's two types; the layout turns such a block so that its ends lie where the straight's do, of the same types (the same tilt). Default: no slopes. Stadium: `circuit-slope-start`/`-straight`/`-end`, `circuit-border-slope-*` and `circuit-border-slope-straight-top`, `circuit-border-slope-diag-out-left/right-top`; steps: `circuit-border-slope-straight-bottom`, `circuit-border-slope-diag-in/out-…`, `circuit-border-slope-corner-in/out-…` (`corner-out-left-bottom` is the game's `CircuitSlopeCornerInLeftBottom`); curves: `circuit-border-slope-curve-in/out-…`; bank: `circuit-bank-straight`, `circuit-turbo-left/right`, `platform-checkpoint-left/right`. |
| `stunt` | no | object | The parts the area's stunts (wallrides, quarter pipes, …, [dynamic-prefabs.md](dynamic-prefabs.md)) are built from (task 10.2, decision 141), measured in the user's maps. None has road ends. `pipe`: the quarter pipe, one column (one cell across) filled from level 0 up, standing on the floor's level beside it with its North side facing the floor (the car climbs towards its South edge). `walls` (at least one): straight walls, one column each, stacked directly on top of a pipe (at the pipe's height above the floor) and turned the same way, their riding face on the South edge. `top` (optional): a piece stacked like a wall that curls forward over the top (the loop end of pipe loops, task 10.7a). `corners` (optional): curved walls in the wall layer (most start right on top of the pipes' height), each filling every column it covers from level 0 to the same height; a corner's radius is the size of the square its footprint covers (task 10.5f). No two walls, and no two corners of one radius, are the same height, so a wall or corner stack of a given height has one make-up (the highest part first, task 10.5b, decision 144). `signs` (optional, task 10.5b): walls stacked like the others that show a direction arrow, never laid as a plain wall (the user: in real maps advert walls are arrows showing which way to go); the arrow is the sign's `skins` entry. A lane-swap loop's entry column (the one the car drives at) has the sign at the foot of its walls, where they are at least as tall as the sign, its arrow the side the car swaps to, the rest of the walls stacked above (task 10.7f, decision 164). `gap` (optional, task 10.7b, decision 157; only with `top`): a gap loop's own parts, `pipe` the exit pipe (a column like the pipe, no road ends) and `road` the road it stands on (one cell, one road end on its North side, facing the way the pipe does; a second one, facing back, runs through the gap in the front column); `ramp` (optional, task 10.7c, decision 158): the ramp a gap loop driven down takes off from (entered on its North side at its first cell), laid on the upper floor right before the front column. `hop` (optional, issue #25, decision 208; only with `top`): what a turnaround with a ramp drops the car onto, `ramp` (a small ramp in the checkpoint's cell), `ring` (a checkpoint one cell across with its opening above its first cell) and `ringRamp` (the ramp in front of the ring); both ramps one cell across, entered on their North side. How the parts are laid out is each stunt's own rule (tasks 10.5–10.7). Stadium: `circuit-quarter-pipe` (5 high); walls `platform-wall-h1`, `-h2`, `-h4`; top `platform-loop-end`; gap `platform-quarter-pipe` (the road-level pipe, 4 high) on `road-dead-end`, ramp `circuit-ramp-small-1x1`; hop ramp `circuit-ramp-small-1x1`, ring `checkpoint-ring`, ringRamp `circuit-ramp-small-1x05`; corners `platform-wall-curve3-h1/-h2/-h4` (radius 3) and `platform-wall-curve2-h1/-h2/-h4` (radius 2, task 10.5f); signs `platform-wall-pub-h2`. |
| `widthWeights` | yes | object | Width in cells (`"1"`–`"12"`) → how often the random generator picks it, among those near the width of the area before (decision 213). Stadium: measured in the user's full-speed replays, weighted towards 2 (user, decision 232). |
| `description` | no | string | Free text. |
| `sources` | yes | array | Provenance, as for blocks. |

```json
"areas": [
  {
    "id": "platform-area", "floor": "circuit-base", "connectorType": "platform-surface",
    "clearance": 1,
    "border": {"straight": "circuit-border-straight", "innerCorner": "circuit-border-corner-in", "outerCorner": "circuit-border-corner-out"},
    "strips": ["circuit-turbo"],
    "checkpoints": ["platform-checkpoint"],
    "slope": {"start": "circuit-slope-start", "straight": "circuit-slope-straight", "end": "circuit-slope-end",
              "border": {"startLeft": "circuit-border-slope-start-left", "startRight": "circuit-border-slope-start-right", …}},
    "widthWeights": {"2": 40, "3": 28, "4": 14, "5": 8, "6": 5, "7": 3, "8": 2},
    "sources": [ … ]
  }
]
```

## Provenance

Every block lists where its facts come from, so wrong data can be traced and nothing
is invented (decision 14). `sources` entries:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `type` | yes | `"blockinfo"`, `"reference-map"`, `"user"`, `"pygbx"`, `"survey"` | Game data extracted in task 3.2, a map built in the game, the user's knowledge, the pygbx cross-check (task 3.3), or the survey of real maps and replays (task 9.1, decision 83). |
| `ref` | yes | string | Which one: a file path in the repo, e.g. `testdata/reference-stadium.Challenge.Gbx`, or a short description. |
| `note` | no | string | What exactly it confirms, e.g. "name, variant 3, position after start". |

## Reading

Reading is strict, like the spec (decision 41): unknown or duplicate fields, missing
required fields, wrong types, `null`, decimals, duplicate ids, an id with other
characters, a connector on a cell the block doesn't cover (nor the cell above it), a type not in
`connectorTypes`, a connector pair naming an unknown type, the same type twice, or a
type already in another pair, a negative `weight`, an `intendedEntry` that isn't a
connector index, an empty `cells`/`sources` list and an `environment` that
doesn't match the file name are all errors (task 3.5). An area's `stunt` part that is unknown, has road ends, isn't
one cell across (pipe, walls, top, signs) or doesn't fill its columns from level 0 up, is listed
twice, or shares its height with another wall or corner is an error too (tasks 10.2, 10.5b). Errors name the block by `id`
and the field by JSON Pointer, e.g. `/blocks/3/connectors/1/side`.

There is no C# writer: catalogs are data. Since Phase 9 the Stadium catalog
(`data/catalog/Stadium.json`) is generated by `scripts/stadium-catalog.py` from the
game data and the survey (decision 87), not written by hand block by block; re-run it
after changing either input. It keeps the earlier, hand-confirmed entries unchanged. A
ramp's lip is added there with the block's `lip` option (task 9.5).

## Example

The names, variant, cells and connectors are from the user's reference maps and the
game's block data (decisions 33, 35, 49). The real file is `data/catalog/Stadium.json`, where
the connector type is the game's clip name (decision 49) instead of `"road"`.

```json
{
  "formatVersion": 1,
  "environment": "Stadium",
  "grid": { "sizeX": 32, "sizeY": 32, "sizeZ": 32, "groundY": 1 },
  "connectorTypes": ["road"],
  "blocks": [
    {
      "id": "road-start",
      "gameName": "StadiumRoadMainStartLine",
      "role": "start",
      "cells": [{ "x": 0, "y": 0, "z": 0 }],
      "connectors": [{ "x": 0, "y": 0, "z": 0, "side": "North", "type": "road", "flow": "out" }],
      "sources": [{ "type": "reference-map", "ref": "testdata/reference-stadium.Challenge.Gbx" }]
    },
    {
      "id": "road-straight",
      "gameName": "StadiumRoadMain",
      "role": "normal",
      "variant": 3,
      "cells": [{ "x": 0, "y": 0, "z": 0 }],
      "connectors": [
        { "x": 0, "y": 0, "z": 0, "side": "South", "type": "road", "flow": "both" },
        { "x": 0, "y": 0, "z": 0, "side": "North", "type": "road", "flow": "both" }
      ],
      "sources": [{ "type": "reference-map", "ref": "testdata/reference-stadium-straight.Challenge.Gbx" }]
    },
    {
      "id": "road-curve-gt2",
      "gameName": "StadiumRoadMainGTCurve2",
      "role": "normal",
      "description": "GT curve, 2 x 2",
      "cells": [
        { "x": 0, "y": 0, "z": 0 }, { "x": 1, "y": 0, "z": 0 },
        { "x": 0, "y": 0, "z": 1 }, { "x": 1, "y": 0, "z": 1 }
      ],
      "connectors": [
        { "x": 0, "y": 0, "z": 0, "side": "East",  "type": "road", "flow": "both" },
        { "x": 1, "y": 0, "z": 1, "side": "North", "type": "road", "flow": "both" }
      ],
      "sources": [{ "type": "blockinfo", "ref": "data/raw/tmnf-blocks.json" }]
    },
    {
      "id": "road-finish",
      "gameName": "StadiumRoadMainFinishLine",
      "role": "finish",
      "cells": [{ "x": 0, "y": 0, "z": 0 }],
      "connectors": [{ "x": 0, "y": 0, "z": 0, "side": "South", "type": "road", "flow": "in" }],
      "sources": [{ "type": "reference-map", "ref": "testdata/reference-stadium.Challenge.Gbx" }]
    }
  ]
}
```

**Check against the reference map:** the GT curve is stored at `(18, 1, 19)` facing
East. Turned right once, its cells become `(0,0) (0,1) (−1,0) (−1,1)`, shifted to
`(1,0) (1,1) (0,0) (0,1)`. The East connector on local cell `(0,0)` ends up on world
cell `(19, 19)`, side South: the straight at `(19, 1, 18)` leads into it ✓. The North
connector on local cell `(1,1)` ends up on world cell `(18, 20)`, side East (−X): the
checkpoint at `(17, 1, 20)` follows ✓. Driven this way it is a right turn, as the user
confirmed (decision 38).

## Not covered (on purpose)

- **Prefabs** (several blocks with parameters) — their own format ([prefab-format.md](prefab-format.md)).
- **Physics** (speed, grip per surface) — the physics table ([physics-format.md](physics-format.md)).
- **Pillars, scenery** — the builder's job, from reference maps or game data.
- **Clearance** (empty space a block needs above it, e.g. for a jump) — added when a
  check needs it (task 4.5 or Phase 7).
- **Blocks that aren't in the catalog**: `data/catalog/Stadium.coverage.json` lists every game block missing
  from it with the reason (decision 98): scenery, supports, terrain, blocks the user left out (the thin platform
  set, platform bumps, tubes) and pending ones. The flat top of the platform blocks, which has no game clip, is in
  with its own connector type, `platform-surface` (decision 87). Scenery and terrain need rules of their own first:
  a spec is a chain of connected pieces (issues #29, #37, #40).
