# Prefab format

**Status: draft for review (task 6.1).** Implemented in task 6.2.

A **prefab** is a named track element made of one or more catalog blocks, e.g. "a
straight of 3 road blocks" or "a GT curve of radius 4". It has **parameters** with a
few allowed values (decision 12), and each choice of values gives one fixed list of
blocks. Specs use prefabs as pieces (`"prefab": "curve", "params": { "radius": 4 }`);
the random generator (task 6.3) builds tracks from prefabs instead of single blocks.

The main idea: **a prefab behaves exactly like one big block.** It has cells (all the
cells of its blocks) and road ends (connectors), it is turned and positioned with the
same rules as a block, and it connects to the pieces before and after it the same
way. So the validator, the generator and an AI agent only need to know one set of
rules. Only the builder (and the error messages) look inside a prefab.

## Contents

- [Files](#files)
- [Top level](#top-level)
- [Prefabs](#prefabs)
- [Parameters and variants](#parameters-and-variants)
- [Blocks inside a prefab](#blocks-inside-a-prefab)
- [What the prefab looks like from outside](#what-the-prefab-looks-like-from-outside)
- [Placing a prefab in a spec](#placing-a-prefab-in-a-spec)
- [Reading](#reading)
- [Example](#example)
- [Initial prefab list](#initial-prefab-list)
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
| `prefabs` | yes | array | The prefabs (below), in any order; ids must be unique. |

## Prefabs

| Field | Required | Type | Meaning |
|---|---|---|---|
| `id` | yes | string | Our id, used in specs: lowercase letters, digits and `-`, e.g. `curve`. Must not be the id of a catalog block, so an id always means one thing. |
| `description` | no | string | A short note for people. |
| `params` | no | array | The parameters (below). None = the prefab has exactly one variant. |
| `variants` | yes | array | One block list per combination of parameter values (below). |

## Parameters and variants

`params` entries:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `name` | yes | string | Parameter name used in specs, lowercase letters, digits and `-`, e.g. `radius`. |
| `options` | yes | array of integers or of strings | The allowed values, e.g. `[2, 3, 4, 5]`. Not mixed, no duplicates. |
| `default` | yes | integer or string | Used when a spec leaves the parameter out. Must be one of `options`. |

`variants` entries:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `when` | yes if the prefab has `params` | object | Parameter name → value: which choice this variant is for. Must name every parameter. |
| `blocks` | yes | array | The blocks, in driving order (below). At least one. |

**Every combination of options has exactly one variant.** This is written out in full
on purpose: no rules like "repeat this block *n* times" to learn or get wrong, and a
variant can use completely different blocks (a radius-4 curve is a different game
block than a radius-2 one, not a bigger copy). The price is some repetition in the
file (a straight with lengths 1–4 lists 4 variants). If a prefab later gets several
parameters with many options each, a shorter form can be added in a reviewed change.

## Blocks inside a prefab

`blocks` entries use the same fields as spec pieces, in the prefab's own local grid
(as if the whole prefab faced **North**, like a catalog block):

| Field | Required | Type | Meaning |
|---|---|---|---|
| `block` | yes | string | Catalog block id. Prefabs are made of blocks only, not of other prefabs. |
| `x`, `y`, `z` | yes | integers | Where the block is stored, relative to the prefab (same rule as a spec piece). |
| `direction` | yes | `"North"`, `"East"`, `"South"`, `"West"` | The block's rotation inside the prefab. |

Rules, checked when the file is read:

- **The blocks form a chain in list order:** block *i* connects to block *i + 1*
  exactly like two spec pieces do ([catalog format](catalog-format.md#how-two-pieces-connect)),
  with matching inclines (a prefab never has a rough joint inside it).
- **No two blocks share a cell**, and every block fits its `placement`: a prefab with an
  air-only block can only be placed where that block is in the air (checked with the
  track, since it depends on the height).
- **The local grid is normalised like a block's:** the smallest `x` and `z` of all its
  cells are `0`, and no cell is below `y = 0`. So there is only one way to write each
  prefab, and its position in a spec means the same thing as a block's.
- A start block can only be the first block of a prefab and a finish only the last,
  and a prefab can't contain both.

## What the prefab looks like from outside

From these rules follow the prefab's own **cells** and **connectors**, which the rest of
the tool uses exactly like a block's:

- **Cells:** all cells of all its blocks.
- **Connectors (road ends):** the connectors of the first block that are *not* used to
  join the second block, and the connectors of the last block that are *not* used to
  join the one before it. For a one-block prefab that is simply the block's
  connectors. A prefab must end up with 2 connectors (1 for a start or finish prefab).
- **Driving direction:** like a block, a prefab whose ends are both `both` can be
  driven either way, and which end touches the previous piece decides it. So one
  `curve` prefab gives left and right turns (decision 40), and a slope prefab goes up
  or down.
- **Role:** a prefab containing a start is a start, one containing a finish is a
  finish, one containing checkpoints counts as passing each of them.
- **Intended orientation:** a checkpoint inside a prefab keeps its `intendedEntry`
  (decision 60): the generator only places the prefab so that every such block is
  entered the intended way, and the validator warns about each one driven backwards.

## Placing a prefab in a spec

A spec piece with `prefab` stores its position and rotation with **the same rule as a
block** (catalog format, [Rotation](catalog-format.md#rotation)): turn the whole prefab
(all its cells, and every block's position and direction inside it) right 1, 2 or 3
times for East, South, West, shift it so the smallest `x` and `z` are `0` again, and
add the piece's `x, y, z`. So `x, y, z` is the smallest-x/z corner of the whole prefab,
at the level of its local `y = 0`.

The builder does that for every block inside and writes each one to the map as the game
stores it. Errors inside a prefab name the piece (`pieceIndex`) and the block in prefab
order (`blockIndex`), as the spec format already describes.

A spec can still use single catalog blocks (`"block": ...`) next to prefabs, e.g. when
written by hand or by an AI agent.

## Reading

Strict, like the spec and the catalog (decision 41): unknown or duplicate fields,
missing required fields, wrong types, `null`, decimals, duplicate ids (also against the
catalog's block ids), unknown block ids, an empty `options`/`variants`/`blocks` list, a
`default` that isn't an option, a variant for a combination that doesn't exist, a
missing or doubled combination, a chain that doesn't connect, overlapping blocks, a
grid that isn't normalised, a wrong number of ends and an `environment` that doesn't
match the file name are all errors. Errors name the prefab by `id` and the field by
JSON Pointer, e.g. `/prefabs/2/variants/1/blocks/0/direction`.

The file is written by hand, so there is no writer.

## Example

Real block ids from `data/catalog/Stadium.json`:

```json
{
  "formatVersion": 1,
  "environment": "Stadium",
  "prefabs": [
    {
      "id": "checkpoint",
      "variants": [
        { "blocks": [{ "block": "road-checkpoint", "x": 0, "y": 0, "z": 0, "direction": "North" }] }
      ]
    },
    {
      "id": "straight",
      "description": "Straight road, 1 to 3 blocks long.",
      "params": [{ "name": "length", "options": [1, 2, 3], "default": 2 }],
      "variants": [
        { "when": { "length": 1 }, "blocks": [
          { "block": "road-straight", "x": 0, "y": 0, "z": 0, "direction": "North" }
        ] },
        { "when": { "length": 2 }, "blocks": [
          { "block": "road-straight", "x": 0, "y": 0, "z": 0, "direction": "North" },
          { "block": "road-straight", "x": 0, "y": 0, "z": 1, "direction": "North" }
        ] },
        { "when": { "length": 3 }, "blocks": [
          { "block": "road-straight", "x": 0, "y": 0, "z": 0, "direction": "North" },
          { "block": "road-straight", "x": 0, "y": 0, "z": 1, "direction": "North" },
          { "block": "road-straight", "x": 0, "y": 0, "z": 2, "direction": "North" }
        ] }
      ]
    },
    {
      "id": "climb",
      "description": "Long slope start, then long slope end: climbs 2 levels over 4 blocks, flat at both ends.",
      "variants": [
        { "blocks": [
          { "block": "road-slope-long-start", "x": 0, "y": 0, "z": 0, "direction": "North" },
          { "block": "road-slope-long-end",   "x": 0, "y": 1, "z": 2, "direction": "North" }
        ] }
      ]
    }
  ]
}
```

**Check of `climb`:** the long start covers `(0,0,0)–(0,1,1)` and leaves through its
North end on cell `(0,1,1)`, sloped `up`. The long end stored at `(0,1,2)` has its
South entry on cell `(0,1,2)` (local `(0,0,0)` + `(0,1,2)`), the neighbour on the North
side, same level, and its incline `down` (seen driving out backwards) matches `up` ✓.
Its flat North end is on `(0,2,3)`. Outside, `climb` has 2 ends: South on `(0,0,0)`,
flat, and North on `(0,2,3)`, flat. The long end is air-only, and it is 1 level above
the prefab's base, so a `climb` placed on the ground is fine.

Placed in a spec facing East at `(10, 1, 5)`: the `straight` of length 3 turned right
once covers local `(0,0) (−1,0) (−2,0)`, shifted to `(2,0) (1,0) (0,0)`, so its blocks
are stored at `(12,1,5)`, `(11,1,5)`, `(10,1,5)`, all facing East, driven towards −X.

## Initial prefab list

**A. From blocks already in the catalog and tested in-game** (task 6.2/6.3; the
generator can use these right away):

| Prefab | Parameters | Blocks |
|---|---|---|
| `start` | — | `road-start` |
| `finish` | — | `road-finish` |
| `checkpoint` | — | `road-checkpoint` |
| `straight` | `length` 1–4 (default 2) | 1–4 × `road-straight` |
| `curve` | `radius` 2 (only option for now; 3–5 added in 6.4) | `road-curve-gt2` |
| `slope` | `kind` `gentle` / `steep` (default `gentle`) | `road-slope-base` (1 level) / `road-slope-base2` (2 levels) |
| `climb` | `length` 0–2 (default 0) | `road-slope-long-start`, *length* × `road-slope-straight`, `road-slope-long-end`: climbs 2 + *length* levels |
| `hill` | — | `road-slope-long-start`, `road-slope-crest`, `road-slope-long-start` turned around: up 1 level and back down, 5 blocks long |

`slope` and `climb` go up or down depending on which end is entered; `hill` is the same
both ways.

All of these have **flat** ends, so any of them can follow any other. The catch: the
generator today also makes combinations like "long slope start straight into a crest",
which only work with sloped ends. With flat-ended prefabs those only happen inside a
prefab (like `hill`). `road-slope-valley` has no prefab for now: a dip built from the
blocks we have needs the air-only long slope end on both sides, i.e. it only works
high up. Specs can still use these blocks directly.

**B. Candidates for task 6.4** — the blocks exist in the game data
(`data/raw/tmnf-blocks.json`), but how they are used must come from you (hard rule: no
invented block behavior), each with an in-game check:

| Prefab | Candidate game blocks | What the game data shows |
|---|---|---|
| `curve` radius 3, 4, 5 | `StadiumRoadMainGTCurve3`, `…GTCurve4`, `…GTCurve5` | Same kind of data as GT curve 2: fit in a 3×3, 4×4, 5×5 square (8, 11, 14 cells, the inner corner left out), road ends East on the first cell and North on the opposite corner. Looks safe; needs an in-game check. |
| ramp / jump | `StadiumRamp`, `StadiumRampLow`, `StadiumCircuitRampBig`, `StadiumCircuitRampSmall1x05`, `StadiumCircuitRampSmall1x1` | `StadiumRamp` has one road end (North). The Circuit ramps have **no road ends at all**, so they are placed differently (platform blocks). |
| wallride | `StadiumPlatformWall1/2/4`, `StadiumPlatformGTCurve2/3Wall1/2/4` | No road ends, air only. |
| loop | `StadiumLoopLeft`, `StadiumLoopRight`, `StadiumCircuitLoopStart`, `StadiumPlatformLoopStart/End` | `StadiumLoopLeft` is 31 cells with **one** road end (South), so the way out is unclear. The others have no road ends. |

## Not covered (on purpose)

- **Gaps (jumps):** the chain rule means every block touches the next. A jump has
  empty air between the ramp and the landing, and that air must stay free. That needs
  an extra rule (e.g. "these blocks are joined by a jump, keep these cells empty"),
  added in a reviewed change together with the first jump prefab (6.4), once we know
  which blocks make a ramp and a landing.
- **Blocks without road ends** (platform ramps, walls, loops, see list B): same — they
  need their own connection rule, added when the first such prefab comes.
- **Prefabs inside prefabs.** Not needed for the list above.
- **Physics** (entry speed a loop needs, jump distance): the physics table and checks
  (Phase 7). A prefab may get physics fields then.
- **Weights / which track type uses which prefab:** track types (Phase 8).
