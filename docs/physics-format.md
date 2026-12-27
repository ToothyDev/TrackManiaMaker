# Physics table format

**Status: done (task 7.1; the user left the format to us). `braking` and `cornerGrip` became speed curves after calibration (decision 78). Phase 9 added `surfaces` (where the road really is per connector type, decision 88), `turbo` and block `freeWheel` (decision 89), and made a block's `maxSpeed` always replace the grip formula there (decision 90). Block `launch` came with decision 105. Jumps over gaps (lip `surfaces`, margins `landingAngle` and `jumpSpeed`) came with task 9.5, decision 124; block `ringBelow`/`ringAbove` (ring checkpoints) with task 9.17, decision 132; block `dip` (street bumps) with task 9.21, decision 133.**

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
   (decision 89) — braking doesn't cancel it, the car only slows by the braking minus
   the boost, and the driver doesn't brake before a turbo for what lies after its boost
   (decision 126); driving onto a **free-wheel** block turns the engine off — the car
   just coasts — until the next checkpoint, though turbos still work through it. They
   **don't brake for crests**: where the road bends down faster than gravity can hold
   the car on it, the car **flies**, and a block with a **launch** throws it up at
   its launch grade when it is left through its upper road end (platform to road,
   decision 105). In the air it can't brake or steer. Nor does it brake **on a stunt's wall** (loops,
   pipe loops, wallrides, decision 237): it comes out with its `wallExit` share of the speed, whatever
   follows. It may brake before the stunt, but not below the stunt's minimum entry speed.
   **Jumps over gaps** (task 9.5, decision 124): where the next piece lies straight ahead
   of an exit instead of touching it ([spec-format.md](spec-format.md#pieces)), the
   driving line has "gap" points with no road between the exit and that piece's entry.
   The car always takes off at the exit, at the exit's grade (a ramp lip's grade from
   `surfaces`, plus a block's `launch` if it has one), at full throttle: the driver
   doesn't brake before a gap for what lies beyond (as with launches, decision 108).
   A piece that ends at a gap starts no crest flight of its own (the model's rise up to
   a ramp's lip would otherwise throw the car before the lip).
4. **Rules** (the checks): a flight must not pass over a curve or a stunt or land before the car
   has settled ahead of one (`physics.landing`, decision 183: settling takes longer the more sideways and the harder the
   car touches down; the same after a ride that ends in the air, `physics.ride-landing`), must not pass a checkpoint or the finish higher than the gate
   (`physics.gate-overflight`), must not take off inside a platform area
   (`physics.area-takeoff`, decision 105; a jump taking off at an area's exit is not
   one); a jump over a gap must reach the road after the gap even with only `jumpSpeed`
   of its takeoff speed (`physics.jump-short`, which says the takeoff speed it would need), must not meet
   that road steeper than `landingAngle` (`physics.jump-landing`); any other flight (off a crest or a launch) must not land
   steeper than `flightLandingAngle` (`physics.landing-angle`, decision 216) nor hit climbing road harder than `uphillLandingSpeed`
   (`physics.uphill-landing`, decision 230): a crest is braked for, as far as the road before it allows, a launch is not (decision 108); no flight, over a gap or
   not, may go into a cell another piece fills or into an area's border wall, from its height at `jumpSpeed` of the
   takeoff speed up to `headroom` above its height at full speed (`physics.jump-blocked`, decisions 125 and 212), all reported on the takeoff piece; a ring on a
   jump (task 9.17) must be flown through its opening at the takeoff speed and at `jumpSpeed`
   of it (`physics.jump-ring`, reported on the ring piece, decision 132);
   and the landing rules (curves, landing speed, gates) judge it like any flight; the car
   must not arrive at a curve too fast to take it
   (`physics.curve-speed`), must reach a block's minimum speed (`physics.min-speed`:
   loops, wallrides) and must make every climb (`physics.stuck`; nothing behind the point it is stuck at is reported, as the
   car never gets there).
5. **Driving time.** The run's time is the track's estimated driving time (the
   generator's length, task 7.6).
6. **Roulettes.** A turbo roulette's strength follows the game's race clock, which no simulated run hits to a tenth of a
   second (decision 220). A track with a turbo that has `turboWeakest` and `turboStrongest` is therefore run three times:
   with all of them typical, at their weakest and at their strongest. No run may break a rule, so loops and jumps are
   reached at the weakest and landings and curves hold at the strongest. The speeds and the driving time are the
   typical run's. An error the typical run doesn't have says which one does (`"boost": "weakest"` or
   `"strongest"` in its `actual`).

On a plain road track a driver can always brake enough, so problems only come from
flights (and from loops and jumps that need speed). That is by design: it is
what makes a track undrivable in practice.

`simulate` marks a jump's flight with `"jump": true`. Every flight that lands gives the angle it meets the road at
(`"landingDegrees"`) and its touchdown (`"slipDegrees"`,
`"intoRoadMs"`, its speed straight into the road, `"impactMs"`, the hit along the car's up axis) and, when a curve or stunt comes too soon, the road it needs
(`"settleMetres"`).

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
| `airDrag` | 1/s | Optional. Air drag in flights: the car slows by this × its speed, against its velocity (vertically too). Stadium: 0.03 (decision 191). None = no drag. |
| `slopeGravity` | m/s² | Optional. How hard a slope pulls the car along the road (× the slope's sine), uphill and downhill. Stadium: 30, more than free fall (decision 102). |
| `slopeGrade` | m per m | How steep the road is at a sloped road end (catalog `incline` up/down). |
| `maxSpeed` | km/h | The game's speed cap. |
| `acceleration` | km/h → m/s² | Full-throttle acceleration on flat road, by speed (see below). Negative = the car slows down (air drag above its flat top speed). |
| `braking` | km/h → m/s² | Full-brake deceleration on flat road, by speed (a curve, see below). |
| `cornerGrip` | km/h → m/s² | The largest sideways acceleration in a curve, by speed (it grows with speed: downforce, until the car drifts: Stadium levels off at ~460 km/h, decision 211). A curve's speed limit v solves v² = grip(v) × radius on the racing line. |
| `lineSmoothing` | m | How much the racing line smooths the centre line (half-width of a moving average, applied 4 times). Bigger = drivers cut corners more. |
| `lineOffset` | m | The racing line never strays further than this from the road's centre line. |
| `startRun` | m | Road between where the car starts and the start block's exit. |
| `finishRun` | m | Road between the finish block's entry and the finish line. |
| `bumpHeight` | m | A "flight" that never gets higher than this above the road is only a bump and is ignored. |
| `gateHeight` | m | A car flying over a checkpoint or the finish higher than this above the road misses it. |
| `margins` | object | Safety margins (decision 9), below. |
| `blocks` | object | Optional. Extra facts per catalog block id, below. |
| `surfaces` | object | Optional. Per connector type, where the road surface really is (decision 88), below. A connector type not in the catalog is an error. |
| `materials` | object | Optional. Blocks whose road isn't asphalt (dirt), with their own acceleration and grip (decision 223), below. A block not in the catalog is an error. |
| `turbo` | object | Optional, but required if any block has a `turbo`. What a turbo does (decision 89), below. |
| `landing` | object | Optional. How cars land and settle (decision 183), below; left out, a landing needs only the margins' `landingClearance`. |

`acceleration`, `braking` and `cornerGrip` are curves: `{ "points": [ { "speed": 0, "value": 15.8, "source": ... }, ... ] }`.
Points go up in speed and start at 0; between points the value changes in a straight
line, beyond the last point it stays the same. Each point has its own source, because
low speeds are measured and high speeds are guessed.

`margins`:

| Field | Unit | Meaning |
|---|---|---|
| `curveSpeed` | factor (0–1] | Curves are taken at this share of their grip limit, or of a block's `maxSpeed` (0.9 = 90 %). Where a turbo's boost keeps the car faster than that, the curve is judged by the full limit (decision 126). |
| `minSpeed` | factor ≥ 1 | A block's minimum speed must be beaten by this factor. |
| `landingClearance` | m | Road needed between a landing and the next curve. |
| `landingAngle` | degrees | The steepest angle a jump over a gap may meet the road after it at (task 9.5). Stadium: 10, measured. |
| `jumpSpeed` | factor (0–1] | A jump over a gap must still reach the road after it at this share of its takeoff speed (0.9 = 90 %), so it doesn't only work at exactly one speed (task 9.5). Stadium: estimate. |
| `headroom` | m | Optional. This much above the car's wheels must be free on a flight: the car's height and how far real flights stray upwards (decision 212). None = 0. Stadium: 3, estimate. |
| `flightLandingAngle` | degrees | Optional. The steepest angle a flight that is not over a gap (off a crest or a launch) may meet the road at (decision 216). None = any. Stadium: 30, the user's choice from measured landings. |
| `uphillLandingSpeed` | m/s | Optional. The hardest a flight that is not over a gap may hit climbing road: the part of the car's speed straight into the road, speed × sin(landing angle) (decision 230). None = any. Stadium: 35, measured. |

`blocks` maps a catalog block id to:

| Field | Unit | Meaning |
|---|---|---|
| `minEntrySpeed` | km/h | The car must enter the block at least this fast (loops, wallrides), times the `minSpeed` margin. A prefab piece uses the value of the block its entry road end is on (a loop: its first loop half; a wallride: the road-to-platform block; decision 91). |
| `maxSpeed` | km/h | A measured top speed through the block; always replaces the grip formula there (decision 90), e.g. for a banked curve, which the grip formula badly underestimates, or a road GT curve, driven on a wider line than its centre (decision 211). The plain road beside it may be driven at least as fast. |
| `turbo` | factor | This block is a turbo: how strong, `1` = a normal turbo (the table's `turbo`, below), higher = stronger. Needs the table to have `turbo`. |
| `turboWeakest`, `turboStrongest` | factor | Both or neither, with `turbo` between them. A turbo whose strength varies from run to run: a roulette (decision 220), `1`, `1.25` (typical) and `1.5`. A track with one is run three times, see [Roulettes](#how-the-physics-model-works) (step 6). |
| `freeWheel` | m/s² | This block turns the engine off: on flat road the car just coasts, losing speed at this rate, until the next checkpoint. Turbos still work while coasting. |
| `launch` | rise per metre | Leaving this block through its upper road end (the one whose surface is higher than where the car came in) the car takes off at this grade, e.g. `platform-to-road`: the road sits a step above the platform (decision 105). Left the other way, nothing happens. |
| `ringBelow`, `ringAbove` | m | Both or neither. This block is a **ring** the car flies through (task 9.17, decision 132): the car's centre must pass at most `ringBelow` below and at most `ringAbove` above the height of the ring's road ends (its opening). Its line has no road: a jump flies from the piece before it through it to the piece after it. `checkpoint-ring`: 6.8 and 4.7, i.e. 9.2–20.7 m above the ring's own floor, 80 % of the user's 218 passes in the air. |
| `dip` | m | This block is a **bump** (task 9.21, decision 133): its road dips this deep between its road ends, one smooth dip (a cosine) deepest in the middle, on top of the heights the block would have without it. The car hops out of the dip at speed like off any crest. `road-bump`, `road-bump-slope`, `road-bump-tilt`: 1.83 (the user's bump-test replay). |
| `hump`, `humps` | m, count | A **wavy** road (decision 221): it rises this high above its road ends instead, in `humps` (default 1) equal cosine humps one after the other. Not together with `dip`. `dirt-wave1` 4.3, `dirt-wave2` 0.75 × 2, `dirt-hill-wave` 12.9 (the user's slow replay over them). |
| `wallExit` | factor (0–1] | This block is an area's **quarter pipe** (task 10.5, decision 142): round a walled turn (a wallride corner) the car keeps this share of the speed it enters the corner with; the grip formula doesn't apply there (the wall holds the car). Its `minEntrySpeed` is the least speed to enter such a corner with. `circuit-quarter-pipe`: 0.95 (the typical run, the user) and 399 km/h, both from 76 replay runs. On an area's **loop end** (its stunt `top`, task 10.7a, decision 156) the same two numbers are a lane-swap pipe loop's: from its entry pipe to leaving its exit pipe the car keeps this share, entering at least at `minEntrySpeed`; `platform-loop-end`: 0.84 and 304 km/h from 259 replay runs. On an area's gap loop exit pipe (its stunt `gap` `pipe`, task 10.7b, decision 157) they are a gap loop's, from entering the cell under the exit pipe to reaching the floor past the front pipe: `platform-quarter-pipe`: 0.80 and 352 km/h from 44 replay runs. A block's `down` (an object with the same `minEntrySpeed`, `wallExit` and `wallPath`, task 10.7c, decision 158) gives them for its gap loop **driven down**, from entering the front column's cell to reaching the floor past the loop: `platform-quarter-pipe` down: 0.86 and 434 km/h from 10 replay runs. A block's `climb` (the same three fields, task 10.7e, decision 160) gives them for a lane-swap loop **climbing 5 levels or more** (`AreaLayouts.HighLoopClimb`): `platform-loop-end` climb: 0.79 and 422 km/h from 12 replay runs. |
| `wallPath` | m | Where the car rides this block's stunt along a line that only carries it across (a lane-swap pipe loop's 2 cells, task 10.7a, decision 156), the car's real path there: the run's line (counted along its slope, task 10.7g) is stretched to this length for the time (and metres). `platform-loop-end`: 256 m for a flat lane swap (fit over 230 replay runs, up, over the top and down); `platform-quarter-pipe`: a gap loop's 2 cells, 302 m (44 replay runs); its `down`: a gap loop driven down, 289 m (10 replay runs). A `down` or `climb` without its own `wallPath` takes the block's (and its `wallClimb`): `platform-loop-end` `climb` does. |
| `wallClimb` | m per m | Needs `wallPath` (task 10.7j, decision 163): the path grows by this many metres per metre the run climbs or drops (the height between its first and last point on the stunt). `platform-loop-end`: 1.02 (a lane swap's path is 256 m + 8.2 m per level, up or down alike, 230 replay runs). |
| `wallTime` | factor (> 0) | Where the car rides this block's stunt (task 10.3b, decision 166): its time there is this many times what its speed gives when lost evenly along the ride (`wallExit`), as the car really slows at the top of a loop and gains it back coming down. Left out: 1. `road-loop-left-half` / `-right-half`: 1.07 (61 replay runs; a road loop's speed dips at its top). |
| `takeoffSpin` | rad/s (≥ 0) | How fast the car spins about its up axis taking off from this block or onto it (decision 183), instead of the table's `landing` spin: a tilted road twisting away under it. Tilt transitions 0.33, tilted road 0.86 (the worst 1-in-4 of the user's replays). |
| `exitSlip`, `exitImpact` | degrees, m/s | Both or neither. A ride on this block ends in the air (decision 183: a gap loop up, `platform-quarter-pipe`): the car comes down on the road after it this far turned against its path and this fast into the road along its up axis (6.2°, 9 m/s: p75 of 68 pipe exits), and needs road to settle as after a flight (`physics.ride-landing`). |
| `turnaroundRing` | object | On an area's quarter pipe (issue #25, decision 208): `minEntrySpeed`, `wallExit` and `wallPath` of a turnaround that drops the car onto a ramp and through a ring checkpoint, kept under the block's id + `/turnaround-ring`. `circuit-quarter-pipe`: 500 km/h (4 replay runs), 0.94 and 606 m as every turnaround. |
| `pipe` | object | On a road loop half (issue #24, decision 207): `minEntrySpeed`, `wallExit`, `wallPath` and `wallTime` of a pipe into a road loop that comes down it, kept under the block's id + `/pipe`. `road-loop-left-half` / `-right-half`: 418 km/h, 0.88, 280 m, 1.08 (4 replay runs). |
| `ontoPipe` | object | On a road loop half (issue #26, decision 210): the same fields for a road loop onto a pipe that goes up it, kept under the block's id + `/onto-pipe`. `road-loop-left-half` / `-right-half`: 425 km/h, 0.85, 282 m, 1.08 (7 of 13 replay runs). |
| `pipeRow` | object | On a road loop half (issue #68, decision 227): the same fields for a pipe row into a road loop that comes down it, kept under the block's id + `/pipe-row`. `road-loop-left-half` / `-right-half`: 418 km/h (an estimate, decision 207's), 0.96, 432 m, 1.02 (2 replay runs). |

A block id that isn't in the catalog is an error.

`surfaces` maps a connector type to where the road surface actually is there (decision
88 — the game's block shapes aren't in the catalog, so without this a road end whose
clip doesn't sit level with the cell floor, like a banked road or a platform, would
look like a small climb or drop where there isn't one):

| Field | Unit | Meaning |
|---|---|---|
| `height` | m | Where the road surface is, above the floor of the road end's cell. A type not listed here has height `0` (level with the floor, like plain road). |
| `slopeGrade` | m per m | Optional. The grade at a *sloped* road end of this type, if it isn't the table's plain `slopeGrade` (e.g. platform slopes are steeper). |

At a ramp's **lip** (task 9.5, decision 124) `height` is how high the lip sits above the
floor of the lip's cell and `slopeGrade` is the grade the car takes off at, both measured:

| Lip type | `height` (m) | `slopeGrade` |
|---|---|---|
| `ramp-lip-road` | 7.48 | 0.447 |
| `ramp-lip-road-low` | 3.73 | 0.226 |
| `ramp-lip-platform-big` | 8.97 | 0.091 |
| `ramp-lip-platform-small-1x05` | 7.15 | 0.033 |
| `ramp-lip-platform-small-1x1` | 7.26 | 0.018 |

The ring checkpoint's opening, `ring-hoop` (task 9.17), has `height` 0: its road ends sit on
the floor of the ring's third cell, 16 m above the ring's own floor, where the user's replays
pass it (median 15.8 m, decision 132).

`materials` maps a material's name to the blocks made of it and how the car drives on them (decision 223):

| Field | Unit | Meaning |
|---|---|---|
| `blocks` | — | Catalog block ids (plain strings). A block can be in one material only. |
| `acceleration` | km/h → m/s² | Full-throttle acceleration there, a curve like the table's `acceleration`. |
| `cornerGrip` | km/h → m/s² | Grip there, a curve like the table's `cornerGrip`. A block's own `maxSpeed` still wins. |
| `corneringLoss` | share → m/s² | How much of the acceleration a car at full throttle loses while cornering there, by the share of `cornerGrip` it uses (1 = the limit): on dirt it slides. Its points have `share` instead of `speed`. Not applied on blocks with a `maxSpeed` or during a boost. |

At least one of the three curves; the others, and everything else (braking, boosts, …), is the table's. Stadium has `dirt`: 0.9 of
the road's acceleration, about 0.75 of its grip, and a loss from half the grip on.

`turbo` (needed only if a block has one):

| Field | Unit | Meaning |
|---|---|---|
| `acceleration` | km/h → m/s² | Acceleration while boosted, by speed (a curve, like `acceleration`). Engine included, gravity apart. Braking during a boost subtracts `braking` from it (decision 126). |
| `seconds` | km/h → s | How long the boost lasts, by the speed the car enters the turbo with (a curve). |

A block's `turbo` value (above) scales this table's acceleration; the boost time
always comes straight from `seconds`.

`landing` (decision 183): the car keeps spinning in the air at the rate it took off with, so it touches down turned
against its path by spin × airtime (its **slip**), and hits the road with part of its path's speed into it. After touching
down it needs road to settle: the margins' `landingClearance` plus the two terms below. No curve or stunt (where a ride
starts) may come before that (`physics.landing`); a diagonal only within `landingClearance`.

| Field | Unit | Meaning |
|---|---|---|
| `roadSpin`, `curveSpin`, `diagonalSpin` | rad/s | The spin taking off from plain road, a curve or a diagonal (a block's own `takeoffSpin` wins). Measured: the worst 1-in-4 takeoffs (0.11, 0.15, 0.19). |
| `settlePerDegree` | m per degree | Road the car needs per degree of slip (7). |
| `maxSlip` | degrees | Slip beyond this needs no more road (20: settling levels off). |
| `settlePerImpact` | m per m/s | Road per m/s the car hits the road with along its own up axis (2). |
| `hitShare` | factor (0–1) | That hit as a share of the path's speed into the road: the car pitches with its path in the air (0.3). |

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
    "landingClearance": { "value": 8, "source": "estimate" },
    "landingAngle": { "value": 10, "source": "measured", "ref": "decision 124" },
    "jumpSpeed": { "value": 0.9, "source": "estimate" }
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

- **Dirt's own braking**, and dirt grip above 400 km/h: too few dirt replays, so braking is the
  road's and the grip is held level (decision 223).
- **Platform bumps** (`CircuitBumpUp`, `CircuitBumpUp2`): not in the catalog, never
  generated (user, decision 133).
- **Steering in the air** over a gap: the model assumes the car can't, so a jump only
  lands straight ahead of its takeoff (task 9.5).
- **Braking in the air** (the game allows it): ignored; the simulated
  driver is careful, not a speedrunner.
- **Drifting** as a way to drive: the model only turns wider at high speed (`cornerGrip`, decision 211). A slope
  entered while turning at 500 km/h or more loses more grip than it knows (too few replays to measure).
