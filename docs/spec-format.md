# Track spec format

**Status: draft for review (task 2.1).** Nothing here is implemented yet. Once you
approve it, task 2.2 turns it into code. Questions for you are at the end.

A **track spec** is a small JSON file that describes one track: which environment it is
for, and the list of pieces from start to finish. Everything flows through it:

```
generator (random now, AI agent later) → track spec (JSON) → validator → builder → .Gbx
```

The spec says **what** is driven, in order. It does not say where each block sits on
the grid, which way it is rotated or which road variant the game stores. The validator
and builder work all of that out from the catalog (each piece's exit connector is where
the next piece's entry connector attaches). That keeps specs short, and it means a spec
can never contain two pieces that "almost" line up: pieces are attached to each other
by construction, so only real problems (a curve running off the map, the track hitting
itself, a piece that is too fast) are left for the validator to find.

## Contents

- [Top level](#top-level)
- [Pieces](#pieces)
- [Start position](#start-position)
- [Stable output](#stable-output)
- [Examples](#examples)
- [How validation errors point at pieces](#how-validation-errors-point-at-pieces)
- [Not covered (on purpose)](#not-covered-on-purpose)
- [Questions for you](#questions-for-you)

## Top level

| Field | Required | Type | Meaning |
|---|---|---|---|
| `formatVersion` | yes | integer | Version of this format. Starts at `1`. Raised only when the format changes in a way old files can't be read with. |
| `name` | no | string | Map name shown in the game. Default: chosen by the builder (e.g. from the file name). |
| `environment` | yes | string | Environment id from the catalog, e.g. `"Stadium"`. The only field that says which catalog, physics table and map template to use. |
| `trackType` | no | string | Track type id (tech, fullspeed, dirt, …, Phase 8). Only informational for the validator; the generator uses it to choose pieces. |
| `generator` | no | object | Who made the spec and how to make it again. Missing for hand-written or AI-written specs. See below. |
| `start` | no | object | Where the first piece is placed. Default: centred on the map. See [Start position](#start-position). |
| `pieces` | yes | array | The pieces in driving order, start first, finish last. At least 2. See [Pieces](#pieces). |

`generator` object:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `name` | yes | string | Which generator, e.g. `"random"`. |
| `version` | yes | string | Generator version, e.g. `"0.1.0"`. Raised whenever a change to the generator makes the same seed produce a different track. |
| `seed` | yes | integer | The seed, `0` to `2147483647`. |
| `options` | no | object | The other generator inputs (e.g. `{"length": 20}`), so the run can be repeated exactly. |

Same `generator` (name + version + seed + options) and same catalog → identical spec,
byte for byte.

**Unknown fields are errors**, not silently ignored. A typo such as `"peices"` or
`"paramz"` would otherwise produce a different track than intended without any warning,
which matters most for an AI agent writing specs.

## Pieces

A piece is one element of the track. Until prefabs exist (Phase 6), every piece is a
single catalog block. After that, a piece can also be a prefab (several blocks with
parameters). Each piece names exactly one of the two:

| Field | Required | Type | Meaning |
|---|---|---|---|
| `block` | one of `block`/`prefab` | string | Catalog block id (Phase 3). A single block used as a piece. |
| `prefab` | one of `block`/`prefab` | string | Prefab id (Phase 6). |
| `params` | no | object | Parameter name → chosen value. Values are strings or integers and must be one of the options the catalog/prefab lists (parameters are discrete, decision 12). Missing parameters use the defaults from the catalog/prefab. |

Rules:

- The first piece must be a start, the last piece a finish (task 4.2). What counts as a
  start/finish/checkpoint comes from the catalog, not from the id.
- Checkpoints are ordinary pieces anywhere in between (decision 21).
- **Which way a curve turns** (left or right) is a parameter, e.g.
  `"params": {"turn": "left"}`, not a separate piece id. The same curve block driven
  from its other end is the mirrored turn, so one catalog entry serves both. The exact
  parameter names are fixed with the catalog schema (task 3.1).
- Road variants and sub-variants (decisions 33, 35) are **not** in the spec. The builder
  picks them from the neighbours, like the editor does.

## Start position

`start` places the first piece:

| Field | Type | Meaning |
|---|---|---|
| `x`, `y`, `z` | integers | Grid cell of the first piece's block (the start line), in block units as the game stores them. |
| `direction` | `"North"`, `"East"`, `"South"` or `"West"` | Driving direction at the start, using the game's own names. North drives towards +Z (decision 33). |

All four fields are required when `start` is given.

Without `start`, the builder lays the track out from a fixed point, then shifts it so
the track's bounding box is centred on the map, with the start at the environment's
ground height (Stadium: y = 1, decision 32) and facing North. This is deterministic. The
grid-bounds check (task 4.4) then only fails if the track is too big for the map.

## Stable output

When the tool writes a spec, the same spec always gives the same bytes, so a spec can
be compared with `diff` and checked in tests:

- UTF-8 without BOM, `\n` line endings, 2-space indent, final newline.
- Fields always in the order of the tables above; `params` keys in alphabetical order.
- Optional fields that are not set are left out (never written as `null`).
- Integers only. The format has no decimal numbers.

When the tool reads a spec, field order and whitespace don't matter.

## Examples

Block and prefab ids below are **placeholders**. Real ids are chosen with the catalog
(tasks 3.1 and 3.4) and the prefab list (task 6.1).

### 1. The demo track (raw blocks, default start)

What `build --demo` makes today: start, 3 straights, finish.

```json
{
  "formatVersion": 1,
  "name": "Demo",
  "environment": "Stadium",
  "pieces": [
    { "block": "road-start" },
    { "block": "road-straight" },
    { "block": "road-straight" },
    { "block": "road-straight" },
    { "block": "road-finish" }
  ]
}
```

### 2. Your reference map (raw blocks, explicit start)

Start, 2 straights, GT curve, checkpoint, finish, placed exactly where you built it
(decision 33). After the curve the track heads towards −X; whether that is a left or a
right turn from the driver's seat is not in our data yet (question 2 below), so `"left"`
here is a guess to be confirmed.

```json
{
  "formatVersion": 1,
  "name": "TMMakerTest",
  "environment": "Stadium",
  "start": { "x": 19, "y": 1, "z": 16, "direction": "North" },
  "pieces": [
    { "block": "road-start" },
    { "block": "road-straight" },
    { "block": "road-straight" },
    { "block": "road-curve-gt2", "params": { "turn": "left" } },
    { "block": "road-checkpoint" },
    { "block": "road-finish" }
  ]
}
```

### 3. A generated track with prefabs (Phase 6 onward)

```json
{
  "formatVersion": 1,
  "environment": "Stadium",
  "trackType": "tech",
  "generator": {
    "name": "random",
    "version": "0.3.0",
    "seed": 12345,
    "options": { "length": 8 }
  },
  "pieces": [
    { "prefab": "start" },
    { "prefab": "straight", "params": { "length": 3 } },
    { "prefab": "curve", "params": { "radius": 2, "turn": "right" } },
    { "prefab": "checkpoint" },
    { "prefab": "ramp-jump", "params": { "gap": 2 } },
    { "prefab": "curve", "params": { "radius": 1, "turn": "left" } },
    { "prefab": "straight", "params": { "length": 2 } },
    { "prefab": "finish" }
  ]
}
```

## How validation errors point at pieces

Every error names the piece by its **0-based position in `pieces`** (`pieceIndex`; the
start is 0). Errors about the spec as a whole (e.g. "no finish") have
`pieceIndex: null`. For a prefab piece, `blockIndex` says which of its blocks is
affected (0-based, in the order the prefab lists them); it is left out for single-block
pieces. `path` points at the exact field (JSON Pointer), so an AI agent knows what to
change.

The full result format is task 4.1; this is what it will look like. Example for spec 3,
if the curve after the jump were too tight for the landing speed:

```json
{
  "valid": false,
  "errors": [
    {
      "pieceIndex": 5,
      "path": "/pieces/5/params/radius",
      "checkId": "physics.curve-radius",
      "message": "Curve radius 1 is too tight for the entry speed.",
      "expected": { "minRadius": 2 },
      "actual": { "radius": 1, "entrySpeedKmh": 310 },
      "delta": { "radius": -1 }
    }
  ]
}
```

and for a format error (unknown field, caught before any check runs):

```json
{
  "valid": false,
  "errors": [
    {
      "pieceIndex": 2,
      "path": "/pieces/2/parms",
      "checkId": "spec.unknown-field",
      "message": "Unknown field 'parms'. Allowed: block, prefab, params."
    }
  ]
}
```

## Not covered (on purpose)

- **Multilap tracks and branches/shortcuts.** A spec is one line from start to finish.
- **Free placement of blocks** (scenery, blocks not on the driven line).
- **Decimal positions or free angles.** Everything is on the block grid.
- **Mood, time of day, medal times, author.** Mood comes from the map template; medal
  times stay empty (the map must be validated in-game); the author is a CLI option.

## Questions for you

1. **Chained pieces instead of coordinates:** OK that the spec lists pieces in order and
   the tool computes positions, instead of listing each block's x/y/z/direction?
   (Positions can still be printed for debugging.)
2. **Left/right as a parameter** (`"turn": "left"`) rather than two different piece
   ids: OK? And in your reference map (example 2), is the GT curve a left or a right
   turn when you drive it?
3. **Default start = centred on the map, facing North** when `start` is missing: OK, or
   should the generator always write an explicit `start`?
4. **Unknown fields are errors:** OK?
5. **Map name:** should the spec have a `name` field (as above), or should the name only
   be a CLI option of `build`?
