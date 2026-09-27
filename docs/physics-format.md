# Physics table format

**Status: done (task 7.1; the user left the format to us). `braking` and `cornerGrip` became speed curves after calibration (decision 78). Phase 9 added `surfaces` (where the road really is per connector type, decision 88), `turbo` and block `freeWheel` (decision 89), and made a block's `maxSpeed` always replace the grip formula there (decision 90). Block `launch` came with decision 105.**

The **physics table** holds every number the physics checks use: how fast the car
accelerates, brakes and falls, how much grip it has in curves, and a few safety
margins. It is data, one file per environment (`data/physics/Stadium.json`), so
measured numbers replace estimates **without code changes** (decision 8). Each number
says where it came from.

## Contents

- [How the physics model works](#how-the-physics-model-works)
- [File](#file)
- [Values](#values)
- [Where numbers come from](#where-numbers-come-from)
- [Example](#example)
- [Not covered (yet)](#not-covered-yet)

## How the physics model works

In short (details in decisions 74–76):

1. **Driving line.** From the catalog's block shapes: the road's centre line through
   every road end, with heights (a smooth curve between the road ends' heights and
   slopes). A road end's height isn't always its cell's floor: each connector type has
   its own surface height in the physics table (`surfaces`, decision 88), e.g. a
   banked road's surface is up on the bank, a platform's near the top of the block.
   Then the **racing line**: the centre line smoothed, the way drivers cut corners and
   drive straight through zigzags.
2. **Hazards.** A piece counts as a hazard, like a curve, when it turns a quarter
   circle, or when it comes out beside or behind where it went in (a loop, a
   wallride): no flight may pass over it or land right next to it. A diagonal piece
   that merely shifts sideways while still coming out the way it went in — moving
   forward more than it shifts sideways, as a real diagonal does — is plain road, not
   a hazard.
3. **A natural run.** The simulated driver starts standing still, keeps **full
   throttle**, and **brakes as late as possible** so that every curve is taken at its
   limit — grip × turning radius, or a block's own measured `maxSpeed` where the
   table has one (decision 90; a banked curve holds the car far better than flat grip
   would predict, so it gets its own measured limit instead). Driving onto a **turbo**
   block gives a measured boost of acceleration for a measured time, both by speed
   (decision 89); driving onto a **free-wheel** block turns the engine off — the car
   just coasts — until the next checkpoint, though turbos still work through it. They
   **don't brake for crests**: where the road bends down faster than gravity can hold
   the car on it, the car **flies**, and a block with a **launch** throws it up at
   its launch grade when it is left through its upper road end (platform to road,
   decision 105). In the air it can't brake or steer.
4. **Rules** (the checks): a flight must not pass over a curve or land right before one
   (`physics.landing`), must not pass a checkpoint or the finish higher than the gate
   (`physics.gate-overflight`), must not take off inside a platform area
   (`physics.area-takeoff`, decision 105); the car must not arrive at a curve too fast to take it
   (`physics.curve-speed`), must reach a block's minimum speed (`physics.min-speed`:
   loops, wallrides) and must make every climb (`physics.stuck`).
5. **Driving time.** The run's time is the track's estimated driving time (the
   generator's length, task 7.6).

On a plain road track a driver can always brake enough, so problems only come from
flights (and later from loops and jumps that need speed). That is by design: it is
what makes a track undrivable in practice.

## File

`data/physics/<Environment>.json`, named like the catalog. Units are fixed per field:
metres (m), seconds (s), m/s²; **speeds are km/h**, as the game shows them. The reader
is strict: unknown or duplicate fields, missing values, `null`s and impossible numbers
(e.g. negative gravity) are errors, so a typo can't silently change results.

## Values

Every value is an object `{ "value": <number>, "source": ..., "ref": ..., "note": ... }`
(see [Where numbers come from](#where-numbers-come-from)).

| Field | Unit | Meaning |
|---|---|---|
| `formatVersion` | — | `1` (a plain number, not an object). |
| `environment` | — | Environment id, must match the file name (a plain string). |
| `cellWidth` | m | Width and depth of one grid cell. Stadium: 32. |
| `cellHeight` | m | Height of one grid level. Stadium: 8. |
| `gravity` | m/s² | Gravity in the air (flights, crests); also along slopes unless `slopeGravity` is set. |
| `slopeGravity` | m/s² | Optional. How hard a slope pulls the car along the road (× the slope's sine), uphill and downhill. Stadium: 30, more than free fall (decision 102). |
| `slopeGrade` | m per m | How steep the road is at a sloped road end (catalog `incline` up/down). |
| `maxSpeed` | km/h | The game's speed cap. |
| `acceleration` | km/h → m/s² | Full-throttle acceleration on flat road, by speed (see below). Negative = the car slows down (air drag above its flat top speed). |
| `braking` | km/h → m/s² | Full-brake deceleration on flat road, by speed (a curve, see below). |
| `cornerGrip` | km/h → m/s² | The largest sideways acceleration in a curve, by speed (it grows with speed: downforce). A curve's speed limit v solves v² = grip(v) × radius on the racing line. |
| `lineSmoothing` | m | How much the racing line smooths the centre line (half-width of a moving average, applied 4 times). Bigger = drivers cut corners more. |
| `lineOffset` | m | The racing line never strays further than this from the road's centre line. |
| `startRun` | m | Road between where the car starts and the start block's exit. |
| `finishRun` | m | Road between the finish block's entry and the finish line. |
| `bumpHeight` | m | A "flight" that never gets higher than this above the road is only a bump and is ignored. |
| `gateHeight` | m | A car flying over a checkpoint or the finish higher than this above the road misses it. |
| `margins` | object | Safety margins (decision 9), below. |
| `blocks` | object | Optional. Extra facts per catalog block id, below. |
| `surfaces` | object | Optional. Per connector type, where the road surface really is (decision 88), below. A connector type not in the catalog is an error. |
| `turbo` | object | Optional, but required if any block has a `turbo`. What a turbo does (decision 89), below. |

`acceleration`, `braking` and `cornerGrip` are curves: `{ "points": [ { "speed": 0, "value": 15.8, "source": ... }, ... ] }`.
Points go up in speed and start at 0; between points the value changes in a straight
line, beyond the last point it stays the same. Each point has its own source, because
low speeds are measured and high speeds are guessed.

`margins`:

| Field | Unit | Meaning |
|---|---|---|
| `curveSpeed` | factor (0–1] | Curves are taken at this share of their grip limit, or of a block's `maxSpeed` (0.9 = 90 %). |
| `minSpeed` | factor ≥ 1 | A block's minimum speed must be beaten by this factor. |
| `landingClearance` | m | Road needed between a landing and the next curve. |

`blocks` maps a catalog block id to:

| Field | Unit | Meaning |
|---|---|---|
| `minEntrySpeed` | km/h | The car must enter the block at least this fast (loops, wallrides), times the `minSpeed` margin. A prefab piece uses the value of the block its entry road end is on (a loop: its first loop half; a wallride: the road-to-platform block; decision 91). |
| `maxSpeed` | km/h | A measured top speed through the block; always replaces the grip formula there (decision 90), e.g. for a banked curve, which the grip formula badly underestimates. |
| `turbo` | factor | This block is a turbo: how strong, `1` = a normal turbo (the table's `turbo`, below), higher = stronger (the roulette measures about `1.1`). Needs the table to have `turbo`. |
| `freeWheel` | m/s² | This block turns the engine off: on flat road the car just coasts, losing speed at this rate, until the next checkpoint. Turbos still work while coasting. |
| `launch` | rise per metre | Leaving this block through its upper road end (the one whose surface is higher than where the car came in) the car takes off at this grade, e.g. `platform-to-road`: the road sits a step above the platform (decision 105). Left the other way, nothing happens. |

A block id that isn't in the catalog is an error.

`surfaces` maps a connector type to where the road surface actually is there (decision
88 — the game's block shapes aren't in the catalog, so without this a road end whose
clip doesn't sit level with the cell floor, like a banked road or a platform, would
look like a small climb or drop where there isn't one):

| Field | Unit | Meaning |
|---|---|---|
| `height` | m | Where the road surface is, above the floor of the road end's cell. A type not listed here has height `0` (level with the floor, like plain road). |
| `slopeGrade` | m per m | Optional. The grade at a *sloped* road end of this type, if it isn't the table's plain `slopeGrade` (e.g. platform slopes are steeper). |

`turbo` (needed only if a block has one):

| Field | Unit | Meaning |
|---|---|---|
| `acceleration` | km/h → m/s² | Acceleration while boosted, by speed (a curve, like `acceleration`). Engine included, gravity apart. |
| `seconds` | km/h → s | How long the boost lasts, by the speed the car enters the turbo with (a curve). |

A block's `turbo` value (above) scales this table's acceleration; the boost time
always comes straight from `seconds`.

## Where numbers come from

`source` is one of:

| Source | Meaning |
|---|---|
| `measured` | Measured in the game, usually from a replay with `analyze-replay`; `ref` says where (a decision or file). |
| `derived` | Worked out from other facts or fitted to measured data (e.g. a map's author time). |
| `published` | From a public source. |
| `user` | From the user. |
| `estimate` | A guess. `note` says why this number. |

`ref` and `note` are optional text. Anything not sourced is an `estimate` (task 7.0).

## Example

```json
{
  "formatVersion": 1,
  "environment": "Stadium",
  "gravity": { "value": 24, "source": "measured", "ref": "decision 71" },
  "acceleration": {
    "points": [
      { "speed": 0, "value": 15.8, "source": "measured", "ref": "decision 71" },
      { "speed": 330, "value": 0, "source": "estimate", "note": "guessed top speed on flat road" }
    ]
  },
  "margins": {
    "curveSpeed": { "value": 0.9, "source": "estimate" },
    "minSpeed": { "value": 1.1, "source": "estimate" },
    "landingClearance": { "value": 8, "source": "estimate" }
  },
  "blocks": {
    "road-loop-left-half": { "minEntrySpeed": { "value": 200, "source": "measured", "ref": "..." } },
    "road-turbo": { "turbo": { "value": 1, "source": "measured", "ref": "decision 89" } },
    "road-free-wheel": { "freeWheel": { "value": 1.5, "source": "measured", "ref": "decision 89" } },
    "tilt-corner": { "maxSpeed": { "value": 299, "source": "measured", "ref": "decision 90" } }
  },
  "surfaces": {
    "StadiumRoadTiltClipLeft": { "height": { "value": 4.55, "source": "measured", "ref": "decision 88" } }
  },
  "turbo": {
    "acceleration": {
      "points": [ { "speed": 0, "value": 64, "source": "measured", "ref": "decision 89" } ]
    },
    "seconds": {
      "points": [ { "speed": 0, "value": 1.0, "source": "measured", "ref": "decision 89" } ]
    }
  }
}
```

(Shortened: a real file needs every field of the table above.)

## Not covered (yet)

- **Dirt's own acceleration and grip**: too few clean dirt replays to measure yet, so
  dirt blocks use the road numbers for now (open question 15).
- **Jumps over gaps**: the ramp blocks are in the catalog, but with weight 0 (the
  generator doesn't use them, decision 85) because specs can't have gaps yet (task 9.5);
  the flight model is the base for them.
- **Braking in the air** (the game allows it) and **drifting**: ignored; the simulated
  driver is careful, not a speedrunner.
