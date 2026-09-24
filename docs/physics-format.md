# Physics table format

**Status: done (task 7.1; the user left the format to us). `braking` and `cornerGrip` became speed curves after calibration (decision 78).**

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
   slopes). Then the **racing line**: the centre line smoothed, the way drivers cut
   corners and drive straight through zigzags.
2. **A natural run.** The simulated driver starts standing still, keeps **full
   throttle**, and **brakes as late as possible** so that every curve is taken at its
   limit (grip × turning radius). They **don't brake for crests**: where the road bends
   down faster than gravity can hold the car on it, the car **flies**. In the air it
   can't brake or steer.
3. **Rules** (the checks): a flight must not pass over a curve or land right before one
   (`physics.landing`), must not pass a checkpoint or the finish higher than the gate
   (`physics.gate-overflight`); the car must not arrive at a curve too fast to take it
   (`physics.curve-speed`), must reach a block's minimum speed (`physics.min-speed`,
   for loops later) and must make every climb (`physics.stuck`).
4. **Driving time.** The run's time is the track's estimated driving time (the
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
| `gravity` | m/s² | Gravity, in the air and pulling along slopes. |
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

`acceleration`, `braking` and `cornerGrip` are curves: `{ "points": [ { "speed": 0, "value": 15.8, "source": ... }, ... ] }`.
Points go up in speed and start at 0; between points the value changes in a straight
line, beyond the last point it stays the same. Each point has its own source, because
low speeds are measured and high speeds are guessed.

`margins`:

| Field | Unit | Meaning |
|---|---|---|
| `curveSpeed` | factor (0–1] | Curves are taken at this share of their grip limit (0.9 = 90 %). |
| `minSpeed` | factor ≥ 1 | A block's minimum speed must be beaten by this factor. |
| `landingClearance` | m | Road needed between a landing and the next curve. |

`blocks` maps a catalog block id to:

| Field | Unit | Meaning |
|---|---|---|
| `minEntrySpeed` | km/h | The car must enter the block at least this fast (loops, wallrides). |
| `maxSpeed` | km/h | A measured top speed through the block; replaces the grip formula there. |

A block id that isn't in the catalog is an error.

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
    "road-loop-left-half": { "minEntrySpeed": { "value": 200, "source": "measured", "ref": "..." } }
  }
}
```

(Shortened: a real file needs every field of the table above.)

## Not covered (yet)

- **Surfaces** (dirt, grass): road only for now; per-surface grip and acceleration come
  with dirt blocks.
- **Turbo, jumps over gaps, loops, wallrides**: no such blocks in the catalog yet. The
  flight model is the base for jumps; `minEntrySpeed` is ready for loops.
- **Braking in the air** (the game allows it) and **drifting**: ignored; the simulated
  driver is careful, not a speedrunner.
