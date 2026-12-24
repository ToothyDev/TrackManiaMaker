# Handoff: #42 Landing angle for every flight

**Status:** waiting on the user's choice of limit · **Issue:** #42 · **Generator version:** unchanged

## Goal
Decide whether crest and launch flights get their own landing angle limit, looser than the 10° of jumps over gaps
(decision 124). The user asked to measure one ("Measure a looser limit"); nothing is built yet.

## Read first (only these)
- issue #42; decisions 124, 183, 108
- `src/TrackManiaMaker.Core/Physics/SpeedSimulation.cs`: the flight block around `jump-landing` and `tooFast`
- `src/TrackManiaMaker.Core/Validation/Checks/PhysicsCheck.cs`: `jump-landing` message

## Findings / data
`tools/research/landings/angle.py` over the 321 Stadium replays: 1,620 landings at 100 km/h+ not over a gap (floor upright).
Angle = the path at touchdown against the car's floor once 4 wheels are down (297 never had 4 down within 0.5 s: less exact).
- **All:** p50 6.2°, p75 13.9, p90 25.3, p95 33.3, p99 50.8.
- **Clean** (decision 124's test: ≥ 90 % speed after 0.5 s, no respawn; 1,364): p90 20.6°, p95 28.9, p99 44.8.
  **Rough** (256): p50 15.4°, p75 25.4, p90 39.4. A steep landing loses speed by geometry, which counts against "clean".
- **No cliff.** Straight landings on plain road without braking, 4 wheels down (406). "Loss" = under 0.9 × cos(angle) of the
  speed after 0.5 s, or a respawn: 4 % below 10° (n 271), 3 % at 10–20° (77), 13 % at 20–30° (31), 19 % above 30° (27).
  Bounce or slide: 21 / 19 / 32 / 19 %. Few samples: 95 % ranges above 20° are about ±15 points.
- Speed into the road (m/s) predicts trouble no better than the angle, so a limit in degrees is fine.
- The model's speed after landing (× cos) fits up to ~40°; steeper the real car keeps more.
- **Generated 30 s tracks** with a crest/launch landing above the limit (102 tracks from seeds 0–39, slow searches cut off at
  25 s; angle worked back from `impactMs` / `hitShare`, agrees with `landingDegrees` within 0.2°):

  | | tracks | >20° | >25° | >30° | >35° | >40° |
  |---|---|---|---|---|---|---|
  | tech | 26 | 24 | 21 | 16 | 10 | 7 |
  | untyped | 26 | 12 | 7 | 6 | 4 | 3 |
  | dirt | 26 | 10 | 10 | 7 | 6 | 4 |
  | fullspeed | 24 | 7 | 4 | 4 | 1 | 1 |

## Next steps (if the user takes a limit; recommended 30°, about the clean p95)
1. New physics margin beside `landingAngle` (physics format change: needs the user's OK).
2. Crest flights: brake for it, as for landings that are too fast (`tooFast`); launches can't be braked for → error.
   Not tried: measure how many seeds still find a track, and how much slower tech gets.
3. Bump the generator version, update tests and the snapshot, write the decision (move the findings there), show it in the app.

## Open questions for the user
- 30°, another limit, or none (close the issue)?
