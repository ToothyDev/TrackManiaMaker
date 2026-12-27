# Track types

**Status: eight types used by `generate --type`: tech, fullspeed and dirt (tasks 8.1–8.5), race, speed and obstacle after Nadeo's campaign tracks, amplified and chaos (issue #52, decision 233), these three with subtypes (issue #108, decision 236).**

A **track type** is a driving style: tech, fullspeed, dirt, … (brief: "influences which
prefabs are chosen and how they are parameterized"). It is data, one file per
environment (`data/track-types/Stadium.json`), so a type can be tuned or added without
code changes.

## What a type controls

1. **How often each block or prefab is picked (weights).** At every step the random
   walk tries the parts that fit in a random order; a part with weight 600 tends to be
   tried twice as early as one with weight 300. Weight 0, or not listed, = never used.
   Start and finish are always used and aren't listed. The walk still backtracks when
   stuck. Only the ratios within a type count; the Stadium types use 100 for their ordinary rare
   parts, so a part can be listed far below them (street bumps 1–5, decision 219). Even the lowest
   weight is tried once everything else fails at a step, so a part never gets rarer than that.
2. **Surface rules (optional):**
   - `minShare`: at least this share of the driven distance is on pieces with a road end
     of the listed connector types (dirt), or on the listed `parts` (block, prefab or
     area ids; fullspeed counts the wallrides and pipe loops that start and end on road). Checked once the track is a quarter of the wanted time
     long, and over the whole finished track.
   - `maxTransitions`: at most this many pieces join the listed connector types to another
     type (road ↔ platform). With `lastIntoFinish`, the last of them is followed by the
     finish right away (task 8.14: full-speed maps leave the platform by launching into the
     finish); the generator makes it once the run is nearly long enough. With `stay`, no such piece comes right
     after another: the track doesn't hop onto the platform and straight off it (decision 233).
   - `startHeight`: levels above the ground the start is placed at (default 0), or several of
     which each start spot draws one.
   - `startRoad` (decision 206): how far (m) the track drives before it heads for the surface of
     `minShare` (default 0 = straight there), or several of which each start spot draws one. Only a
     search order, and only for a type that also has `maxTransitions` on that surface. After a start
     road the growing track's `minShare` is checked from 40 % of the wanted time instead of a quarter.
   - `gaps` (task 9.5, decision 124): how many **jumps over a gap** off a plain road end
     (not a ramp) the type has per 1000 cells driven, as real maps of that style do
     (default 0 = none). After each piece the generator rolls with a chance of
     `gaps` / 1000 × the cells that piece covers; when it hits, it tries jumps first
     (the next piece or a straight area straight ahead, up to 10 cells further on, 3
     levels lower to 1 higher, on the same kind of road it left: platform to platform,
     road to road; at most 4 per step). After a ramp's lip it only tries jumps, onto any
     kind of road. The physics keeps only jumps the car makes cleanly.
     Ramps themselves come by their weight like any block; a track without a type gets
     ramps by their catalog weight but no plain-road gaps.
   - `rings` (task 9.17, decision 132): the percentage of jumps that fly through a **ring
     checkpoint** (default 0 = none). Each time the generator tries jumps, it first tries a
     ring with this chance: a ring straight ahead of the takeoff, up to 10 cells on, at a level
     where the flight passes through its opening; the landing follows as the next piece. The
     Stadium types use 10 (24 of the user's 251 replayed jumps over gaps went through a ring), fullspeed 40 (half its
     real maps have rings, decision 238), amplified and chaos 50.
   - `uTurns` (decision 238): the percentage of walled turns that are drawn as a U-turn (a smooth 180° or a turnaround)
     instead of a corner (default: half). Fewer than drawn come out, as a U-turn fits in fewer places.
   - `crossings` (issue #41, decision 225): the percentage of start spots whose track **may cross itself on one level**
     and aims to (default 0 = none): it looks for a short way back to a plain straight it has already driven (which
     becomes the crossing block), or across an earlier platform area (for a type that lays areas, only that). At most once per track. Not every try works
     out, so fewer tracks than this cross themselves.
   - `bridges` (decision 225): the percentage of start spots that aim for a **bridge**, one road over the other in the
     same way (default 0 = only by chance). A bridge block can't have a weight: it is only laid where the track
     drives both its roads.
   - A weight for a catalog **area** (`platform-area`) makes the generator lay wide areas
     (decision 94): each time, a few random layouts — a width by the area's real-map
     weights, straight on or a quarter turn about as wide as the car's speed needs — and
     the physics keeps those the car can drive. Types without it never lay areas.
3. **A speed range (optional),** checked on the simulated run (the same careful driver
   as `simulate`, decision 76) while the track is built:
   - `maxSpeed`: the car never goes faster than this.
   - `minSpeed`: once the car has reached this speed, it never drops below it again
     (the finish block is let off, so the track may end in a curve).

The type is recorded in the track description (`generator.options.type`), so the track
can be made again. The validator doesn't look at types: a type is a style, not a rule
about drivability.

## The Stadium types

The weights are in `data/track-types/Stadium.json`; this is what they aim at (tasks 8.1,
8.3, 8.4, decision 93). Only the dirt type has dirt parts (user: the other types never
contain drivable dirt), the dirt subtypes of race and speed (decision 236), and amplified and chaos, which take everything. T/Y junctions are left out of all until
dead-end branches are solved (task 9.10); the free-wheel block of tech, fullspeed, dirt and speed. A crossing block has no weight: it is only laid
where the track really crosses itself. **crossings:** tech 8, dirt 6, fullspeed 50; **bridges:** dirt 80 (decision 225). They give about what real maps
have: one-level crossings on 7 of 256 (30 s) and 10 of 256 (45 s) tech tracks and 1 and 7 of 160 dirt
tracks, 2 of 48 fullspeed tracks (45 s); bridges on 32
and 51 of 160 dirt tracks (7 of the user's 21 dirt maps have one).

### tech — "many tricky turns, braking, ideal-line demands, small/medium curves, lower speeds"

Road only (user: tech maps are road, or nearly). The weights are fitted to ten of the user's tech maps (decision 238): 1 × 1
corners first (1400), then checkpoints (850), straights (650) and GT2 curves (600), the banked road family, long slopes, the low
ramp `road-ramp-low`, turbos (flat, uphill, downhill, banked) and pillared holes; GT3 curves, long diagonals, narrow road and plain holes are rare,
street bumps rarest (`road-bump`, `road-bump-slope`, 1 each, decision 219). **gaps 2.3** (task 9.5: measured in the user's tech replays).
**startHeight** 0–12 levels, half of the tracks on the ground, so there is room to drive down. **maxSpeed 330 km/h**: the ten
maps' drives peak at 259–405 km/h, median ~330. Tracks generate in under a second.

### fullspeed — "big blocks, big maps, very high speed, many stunts, large radii"

The user's full-speed maps mostly drive on the flat platform (in 13 full-speed replays
the platform floor `circuit-base` is the most driven block, 13.5 % of the time), with
very few road ↔ platform transitions — often only after the start and before the
finish. So: platform areas (`platform-area`, 3000, see below), platform slopes, turbos and
checkpoints, the platform onramp `platform-to-road` (800), big road curves (mostly GT5), long
diagonals (3x2), road turbos, the wallrides, lane-swap loops and gap loops that start or end on road (40–300 each), now and then a road loop
(`loop`, 50), all five ramps (the platform's `circuit-ramp-big`, `circuit-ramp-small-1x05` and `circuit-ramp-small-1x1` 500–900,
`road-ramp` and `road-ramp-low` 100), hardly any banked road or GT3 and GT4 curves (decision 238), street bumps (`road-bump` 3, `road-bump-slope` 5, `road-bump-tilt` 1); no 1 × 1 corners or GT2 curves. **gaps 1.8** (task 9.5:
measured in the user's full-speed replays). **minSpeed 180 km/h**, and **maxTransitions 4** on `platform-surface` with
`lastIntoFinish` and `stay` (onto the platform and off it at most twice each; the last time off it,
`platform-to-road` launches straight into the finish, decision 108). For the first half of
the run the search tries pieces leading onto the platform first, then areas that stay on it. How much road comes
before that is drawn per start spot (`startRoad`, 0–500 m), so tracks open differently: about a third go
straight onto the platform, as in the user's replays (decision 206). A 30 s track takes about 2 s to generate, a 90 s one about 12 s
(decision 239); from 45 s on the search is careful: it plans when to leave the platform and brakes for turns (decisions 204, 205 and 228). Stunts on the areas come from
the weights of their parts (below).

**Platform areas** (task 8.5, decision 94): fullspeed lays the platform as wide areas
(`platform-area`, weight 3000) instead of single platform cells (`circuit-base` and the
border pieces are out). It starts 2–13 levels up (`startHeight`), so it can drop onto the
platform right away, and at least **65 %** of the driven distance is on the platform (`minShare` on `platform-surface` and the
bank ends; the user: "65 % platform, quarter pipes, wallrides, similar — just not too much road"). Typical result:
a short road start, 3–6 areas at 300–650 km/h with checkpoints between them, then road to the finish. Areas are ringed by circuit border walls (decisions 95, 96). **Turbos** come
as a strip across a whole area (decision 97; user: "turbos should generally just be a strip
of the same width as the area"): `circuit-turbo` 1200 against the area's 3000, so about two
areas in five have one; `platform-turbo` (a one-cell neck of the thin platform set) is out.
**Slopes** span a whole area too (decision 101; user: slopes as one-cell lines between areas
and one transition piece into a wide area are "hardly drivable"): the slope pieces'
weights (`circuit-slope-start` 300, `-straight` 700, `-end` 300: 1300 against the area's 3000) say how
often a drawn area gets a slope, up or down, 2–4 rows; they are never laid as one-cell
pieces. `platform-slope-start` and `circuit-turbo-up` (one-cell necks that only lead into
single slope pieces) are out. Three drawn slopes in four are laid **sideways** (decision 110:
a lane change over the rows beside the band, as long as the car's speed needs); the rest go
straight up or down. **Banked turns** (decisions 110 and 231): the bank's top wall
`circuit-border-slope-straight-top` 1700 against the area's 3000 says how often a drawn area turn
gets a bank; it then becomes a hairpin whose end is banked, or a 90° curve banked where it ends or starts, wide enough to drive
without braking, the line, and a turbo or checkpoint, low on the bank (decision 214).
**Stunts on areas** (Phase 10): `circuit-quarter-pipe` 2200 says how often a drawn turn is walled (a wallride; also
turnarounds and rows of pipes beside a straight), with **uTurns 80**, as half of the real wallrides turn back; `platform-loop-end` 600 how often a straight area gets a lane-swap
pipe loop and `platform-quarter-pipe` 100 a gap loop.
**Run-ups** (issue #77, decision 229): `pipe-into-loop`, `loop-onto-pipe` and `loop-onto-pipe-to-platform` (100 each) must be
entered at 460 km/h or more. Where the car leaves the platform for a road that fast, their weights against `platform-to-road`'s
800 say how often the generator lays straights and turbos (up to 420 m) and then one of them: about one 30 s track in seven has one.

### dirt — at least 50 % of the track on dirt (user, task 8.3)

All dirt, high-dirt and hillside-dirt blocks, weighted by real use; plain road only to
connect (the start and finish are road). **minShare 50 %** of the driven distance on
pieces with a dirt road end (dirt-to-road transitions count: "dirt in some way"). The
transitions to road have low weights so the track doesn't hop between dirt and road
(first try: up to 16 transitions in one track, now 4–6). **gaps 0.3** (task 9.5: measured
in the user's dirt replays; no ramps). Tracks generate in about a second.

**Physics** (issue #38, decision 223): the car speeds up less on dirt (0.9 of road) and corners slower (about 0.75 of the road's grip).

**Terrain** (issue #37, decisions 221 and 222): hills, waves, fences, checkpoints, curves and turbos stand on dirt patches and
hills, plain dirt road (also high) on the grass where it isn't part of one. A track leaves a patch on the ground through
`dirt-terrain-border`, whose weight (400) sets the mix: the higher, the more and smaller patches. Road that isn't dirt may cross a patch, as in Nadeo's
tracks, but for at most 330 m in a row (`RandomGenerator.MaxRoadOnTerrainMetres`, decision 236).

### race, speed, obstacle — after the tracks of Nadeo's TMNF campaign (issue #52, decision 233; subtypes: issue #108, decision 236)

Measured in the user's drives on 62 of the 65 campaign tracks. Nadeo's tracks of one type aren't a mix of everything the type has: each is
of one kind. So the three types come in **subtypes**; the seed picks one for the whole track, as often as Nadeo has it (number of tracks),
or it is asked for (`--type race/banked`, the second row in the app). Percent of the distance on the ground, averaged over the tracks, Nadeo →
ten generated 30 s tracks:

| race | platform | banked | hills | dirt |
|---|---|---|---|---|
| Nadeo's tracks (odds) | 9 | 6 | 3 | 8 |
| road (flat) | 22 → 35 | 33 → 34 | 55 → 66 | 29 → 41 |
| road slopes | 10 → 8 | 21 → 19 | 19 → 24 | 12 → 8 |
| banked road | 5 → 4 | 26 → 29 | 0 → 0 | 6 → 4 |
| platform and its slopes | 47 → 30 | 2 → 0 | 7 → 0 | 8 → 0 |
| dirt | 0 → 0 | 2 → 0 | 4 → 0 | 34 → 41 |
| walls and pipes | 7 → 13 | 6 → 1 | 5 → 3 | 1 → 0 |
| holes, ramps | 3 → 2 | 3 → 4 | 2 → 2 | 3 → 2 |

| speed | no-stunts | stunts | dirt |
|---|---|---|---|
| Nadeo's tracks (odds) | 3 | 2 | 3 |
| road (flat) | 27 → 38 | 21 → 31 | 11 → 40 |
| road slopes | 20 → 23 | 6 → 5 | 7 → 3 |
| platform and its slopes | 46 → 31 | 38 → 35 | 38 → 26 |
| dirt | 0 → 0 | 0 → 0 | 25 → 17 |
| walls and pipes | 0 → 0 | 26 → 24 | 7 → 0 |

| obstacle | stunts | hazards | platform |
|---|---|---|---|
| Nadeo's tracks (odds) | 4 | 2 | 2 |
| road (flat) | 24 → 31 | 33 → 31 | 9 → 17 |
| road slopes | 1 → 1 | 32 → 32 | 13 → 22 |
| platform and its slopes | 10 → 15 | 0 → 0 | 64 → 49 |
| walls and pipes | 53 → 42 | 0 → 0 | 0 → 0 |
| holes, ramps | 1 → 1 | 22 → 26 | 1 → 3 |
| holes, ramps and narrow pieces per km | 0 → 0 | 5.9 → 9.2 | 0.2 → 0.6 |

**Which track is which** (`tools/research/nadeo/mix.py … tracks`): dirt = over 10 % of the distance on it; of the others, race: platform over
10 %, else banked over 9 %, else hills; speed: walls and pipes over 10 %; obstacle: the same, else holes and ramps over 10 %. Few tracks
stand behind the smallest groups (2 or 3), so their shares are rough.

**Dirt stretches** are long, as Nadeo's (mostly 200-600 m, one to four per track): `stay` on the dirt forbids a single block of it. **speed/dirt** has
platform too, as all three of Nadeo's: that takes two shares and two limits. Race's dirt tracks go without (3 of Nadeo's 8 have some). A race track
that is mostly dirt is the dirt type: Nadeo's 4 have 81 % of the distance on it, the dirt type 84 %.

Street bumps come on obstacle/hazards only, on about one 30 s track of three, so one obstacle track in 10, as rare as Nadeo's (one, in A06).

**race** and **obstacle** have a floor of 90 km/h: without it free wheels (no engine) let the car crawl. **speed** has fullspeed's floor of 180 km/h,
but road and platform in turn where fullspeed stays on the platform. The simulated driver is careful, so generated speeds are a little low.
**gaps:** 6.3, 9.3 and 16.7, as measured. The other types have no subtypes: the user's other maps show no groups for them.

### amplified — rare blocks all the time

Weights turned round: the rarer a block in real maps, the heavier. Holes, ramps, street bumps and roulettes twice that, loops and
wallrides most of all; dirt less, being only a surface. **gaps 20**, **rings 50**, **crossings** and **bridges 50**.

### chaos — anything at any point

Every family of parts (road, slopes, banked road, dirt, holes, ramps and bumps, turbos, checkpoints) weighs the same, shared equally by its
blocks; platform and stunts too, and the links between surfaces more, so the track keeps changing surface. Jumps, rings and crossings
as amplified.

Both pass every check like any track: only the weights are wild. They are the slowest to generate when long (amplified ~40-55 s for a 60-90 s track).

## File

`data/track-types/<Environment>.json`. The reader is strict: unknown or duplicate
fields, `null`s, weights that aren't whole numbers from 0 to 10000, a type with all
weights 0, `minSpeed` ≥ `maxSpeed`, ids that aren't a usable block or prefab of the environment,
and connector types not in the catalog are errors.

```json
{
  "formatVersion": 1,
  "environment": "Stadium",
  "types": {
    "tech": {
      "description": "Many tricky turns, …",
      "maxSpeed": 330,
      "weights": { "road-corner": 1400, "road-straight": 650, "road-curve-gt2": 600 }
    }
  }
}
```

| Field | Meaning |
|---|---|
| `formatVersion` | 1 |
| `environment` | Must match the file name. |
| `types.<id>.description` | One line, for people. |
| `types.<id>.weights` | Block id (a block with two road ends, not start/finish), prefab or area id, or an area's bank top wall, quarter pipe (how often its turns are walled) loop end (how often its straight areas get a lane-swap pipe loop, task 10.7a) or gap loop exit pipe (how often they get a gap loop, task 10.7b) → whole number 0–10000. |
| `types.<id>.maxSpeed` | Optional, km/h. |
| `types.<id>.minSpeed` | Optional, km/h. |
| `types.<id>.minShare` | Optional: `connectorTypes` (catalog connector types), `percent` (above 0, at most 100), `parts` (optional: block, prefab or area ids that count too). |
| `types.<id>.maxTransitions` | Optional: `connectorTypes`, `count` (0 or more), `lastIntoFinish` and `stay` (optional, true/false; default false). |
| | `minShare` and `maxTransitions` may also be an array of such objects, one per surface (speed with platform and dirt). The search heads for the first `minShare`; the others are checked on the finished track. Only the first `maxTransitions` can have `lastIntoFinish`. |
| `types.<id>.startHeight` | Optional: levels above the ground the start is placed at, 0 or more (default 0), or an array of such numbers: one is drawn per start spot, each as likely (repeat one to make it likelier). |
| `types.<id>.startRoad` | Optional: metres driven before the track heads for the `minShare` surface, 0 or more, or an array of such numbers, drawn like `startHeight` (default 0; decision 206). |
| `types.<id>.gaps` | Optional: jumps over a gap off a plain road end per 1000 cells driven, a number from 0 to 1000 (default 0; task 9.5, decision 124). |
| `types.<id>.rings` | Optional: the percentage of jumps that fly through a ring checkpoint, 0 to 100 (default 0; task 9.17, decision 132). |
| `types.<id>.uTurns` | Optional: the percentage of walled turns drawn as a U-turn instead of a corner, 0 to 100 (left out: half; decision 238). |
| `types.<id>.crossings` | Optional: the percentage of start spots whose track may cross itself on one level, and aims to, 0 to 100 (default 0; issue #41, decision 225). |
| `types.<id>.bridges` | Optional: the percentage of start spots from which the track aims for a bridge over or under itself, 0 to 100 (default 0; decision 225). |

### Subtypes (issue #108, decision 236)

`types.<id>.subtypes` (optional) lists the kinds of track a type comes in; each track is one of them:

```json
"race": {
  "description": "…", "minSpeed": 90, "weights": { "road-straight": 380, "tilt-straight": 65, … },
  "subtypes": {
    "hills": { "odds": 3, "description": "Plain road, …", "weights": { "road-straight": 670, "tilt-straight": 0 } }
  }
}
```

| Field | Meaning |
|---|---|
| `odds` | How often the seed picks it, against the type's other subtypes: whole number 1–10000 (required). |
| `description` | One line, for people (required). |
| any other field of a type | Replaces the type's; left out = as the type. |
| `weights` | Replaces the weight of each part listed, 0 = never; the other parts keep the type's. |

`--type race` lets the seed pick, `--type race/hills` asks for one (so no type's id has a `/`). Both give the same track for a seed that picks it. The
spec's generator options say `"type": "race", "subtype": "hills"` when the seed picked it, `"type": "race/hills"` when it was asked for.

## Questions for the user

1. Do tech and fullspeed feel right in-game? Too many or too few slopes, checkpoints,
   straights?
2. Are 330 km/h (tech ceiling, decision 238) and 180 km/h (fullspeed floor) good numbers?
3. Should prefab parameters also depend on the type? The format has no way to say that yet; weights apply to
   a whole prefab.
