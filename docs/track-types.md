# Track types

**Status: done for now (task 8.1): tech works in-game, fullspeed is "good enough for now"; used by `generate --type` (task 8.2).**

A **track type** is a driving style: tech, fullspeed, dirt, … (brief: "influences which
prefabs are chosen and how they are parameterized"). It is data, one file per
environment (`data/track-types/Stadium.json`), so a type can be tuned or added without
code changes.

## What a type controls

1. **How often each block or prefab is picked (weights).** At every step the random
   walk tries the parts that fit in a random order; a part with weight 6 tends to be
   tried twice as early as one with weight 3. Weight 0, or not listed, = never used.
   Start and finish are always used and aren't listed. The walk still backtracks when
   stuck, so a low weight means "rarely", not "only if nothing else fits".
2. **A speed range (optional),** checked on the simulated run (the same careful driver
   as `simulate`, decision 76) while the track is built:
   - `maxSpeed`: the car never goes faster than this.
   - `minSpeed`: once the car has reached this speed, it never drops below it again
     (the finish block is let off, so the track may end in a curve).

The type is recorded in the track description (`generator.options.type`), so the track
can be made again. The validator doesn't look at types: a type is a style, not a rule
about drivability.

## The Stadium types (draft)

From the user's description (plan, task 8.1). Shares are the chance that a part is the
first one tried at a step, ignoring those that don't fit.

### tech — "many tricky turns, braking, ideal-line demands, small/medium curves, lower speeds"

| Part | Weight | Share |
|---|---:|---:|
| 1 × 1 corner | 12 | 29 % |
| GT curve 2 | 10 | 24 % |
| straight | 6 | 15 % |
| checkpoint | 4 | 10 % |
| GT curve 3 | 2 | 5 % |
| each of the 7 slope blocks | 1 | 2 % each, 17 % together |
| GT curves 4, 5, loop, wallride | 0 | never |

**maxSpeed 250 km/h** — the simulated run of "TrackMaster's 014" (a real tech map from
the user's collection) peaks at 249 km/h.

Result (seeds 1–6, 30 s): 32–40 pieces, top speed 228–248 km/h, average 150–170 km/h,
mostly corners and GT2 curves.

### fullspeed — "big blocks, big maps, very high speed, many stunts, large radii"

| Part | Weight | Share |
|---|---:|---:|
| straight | 8 | 17 % |
| GT curve 4 | 8 | 17 % |
| GT curve 5 | 8 | 17 % |
| checkpoint | 4 | 9 % |
| GT curve 3 | 4 | 9 % |
| loop | 3 | 6 % |
| wallride | 3 | 6 % |
| long slope start / end | 2 each | 9 % together |
| the 5 other slope blocks | 1 each | 11 % together |
| 1 × 1 corner, GT curve 2 | 0 | never |

**minSpeed 180 km/h** — without it, fullspeed tracks were barely faster than tech ones
(average 155–227 km/h vs 150–180): big curves chained into U-turns, and loops and
wallrides, which the physics model still sees as a sharp kink (decision 79), made the
simulated driver brake hard. With it, the average is 250–290 km/h and top speed ~400.
Side effect: loops and wallrides are rare for now (their kink means braking); that
changes when physics looks inside prefabs.

"Big maps" is not part of the type: the length is `--time`, which the user picks.

### dirt — "≥ ~40 % of the track is dirt blocks" (decision 24)

**Not possible yet:** the catalog has no dirt blocks (task 9.4). When they arrive, the
type needs a new field (a minimum share of the track on a surface), because weights
alone can't guarantee a share.

## In-game test (task 8.1)

- **tech** (seed 1): works.
- **fullspeed** (seed 3): "a bit undrivable": two right curves straight into a
  left-turning wallride leave too little room to get up the quarter pipe. That is a rule
  about the wallride, not the type, so it became the prefab's `approach` rule (decision
  81): 2 straight cells before it, or a curve turning the wallride's way.
- **fullspeed** (seed 12): drivable but clunky. The wallride's own quarter-pipe run-up and
  exit are short (its fixed layout; dynamic prefabs are task 10.1), and it exited straight
  into a curve the other way. Now the same rule applies after it (`departure`, decision
  82). Retest (seed 16): "still very clunky and feels computer generated", but good
  enough for now; better wallrides need dynamic prefabs (task 10.1).
- The user isn't sure types should be a fixed set of blocks, and finds the set small
  (Phase 9 adds blocks); fine for now.

## File

`data/track-types/<Environment>.json`. The reader is strict: unknown or duplicate
fields, `null`s, weights that aren't whole numbers from 0 to 1000, a type with all
weights 0, `minSpeed` ≥ `maxSpeed`, and ids that aren't a usable block or prefab of the
environment are errors.

```json
{
  "formatVersion": 1,
  "environment": "Stadium",
  "types": {
    "tech": {
      "description": "Many tricky turns, …",
      "maxSpeed": 250,
      "weights": { "road-corner": 12, "road-curve-gt2": 10, "road-straight": 6 }
    }
  }
}
```

| Field | Meaning |
|---|---|
| `formatVersion` | 1 |
| `environment` | Must match the file name. |
| `types.<id>.description` | One line, for people. |
| `types.<id>.weights` | Block id (a block with two road ends, not start/finish) or prefab id → whole number 0–1000. |
| `types.<id>.maxSpeed` | Optional, km/h. |
| `types.<id>.minSpeed` | Optional, km/h. |

## Questions for the user

1. Do tech and fullspeed feel right in-game? Too many or too few slopes, checkpoints,
   straights?
2. Are 250 km/h (tech ceiling) and 180 km/h (fullspeed floor) good numbers?
3. Should prefab parameters also depend on the type (e.g. fullspeed only 180°
   wallrides)? The format has no way to say that yet; weights apply to a whole prefab.
