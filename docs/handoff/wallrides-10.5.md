# Handoff: wallrides after the first in-game test (task 10.5 → 10.5b)

> **Done in session 43 (task 10.5b, decision 144).** Items 1–4 below are fixed: lanes along the pipe
> rows with the corner's inside and diagonal empty, the wall as a stacked height (`"wall": 4`), no loop
> end, no 1-high, the advert wall a stunt `sign`. The user's answers: the U-turn's size felt okay; road
> wallrides for plain/tech/dirt tracks are a must in this PR (task 10.5c). New tools for the corners:
> `tools/corner-floor.py` (floor and blocks around the 82 corners with pipes on both sides),
> `tools/corner-ascii.py N` (top views of the first N corners), `tools/corner-stacks.py` (wall and
> corner stacks and heights). The rest of this file is the session-42 state, kept for reference.
>
> **Then (decision 145):** the user chose "lanes stop early": each lane ends at its last pipe, the
> whole crossing square is empty (no border; the floor runs into the air), 2-wide bands only.

**For the next session.** Session 42 built wallrides as walled turns of platform areas (task
10.5, decisions 139–142) and sent a demo map. The user tested it in-game: "this is getting
there, but still a way to go". This file holds their feedback, what it means for the code, what
to measure first, and where everything is. The follow-up task is **10.5b** in `docs/plan.md`.

## What exists now (generator 0.38.0)

- **Spec:** a turn step of a platform area may be walled:
  `{"left": 3, "wall": "platform-wall-h4", "runIn": 6, "runOut": 6}` (spec-format.md, "Areas").
- **Layout** (`AreaLayouts.Lay` → local function `Wall(WalledTurn w)`, `src/TrackManiaMaker.Core/Areas/AreaLayout.cs`):
  1. The turn's outside is filled with floor out to a **square corner**: every cell of the
     (size + outer extra) square that isn't inside the band's inner edge.
  2. The ring along both outer sides gets `circuit-quarter-pipe` (facing the floor, at the floor's
     y) with the chosen wall block stacked on it (y + 5, same direction). The rows start `runIn`
     cells back beside the straight before and run `runOut` cells on beside the straight after.
  3. The last two ring cells of each side, plus the diagonal cell, get the radius-3 corner wall
     (`platform-wall-curve3-h1/h2/h4`, chosen by the wall's height) at y + 5, with nothing below it.
  4. Two walled turns the same way with a 1–4 cell straight between them make a U-turn.
- **Catalog parts:** the platform area's `stunt` section (decision 141): pipe `circuit-quarter-pipe`;
  walls `platform-wall-h1`, `-h2`, `-pub-h2`, `-h4`; top `platform-loop-end`; corners `platform-wall-curve3-h1/-h2/-h4`.
- **Physics** (`SpeedSimulation`, `DrivingLine`; `LinePoint.Wall`, `PrefabVariant.LineWalls`):
  - no grip limit on the walled turn, or where the racing line bends into it;
  - the car keeps `wallExit` 0.95 of its speed round the corner;
  - the corner needs `minEntrySpeed` 399 km/h × 1.1.
  - Both values are on `circuit-quarter-pipe` in `data/physics/Stadium.json`.
- **Generator** (`RandomGenerator.AreaLayouts` → `PickWall`, `WalledSteps`):
  - Fullspeed weighs `circuit-quarter-pipe` 10 against the area's 30.
  - The wall is picked by how often the maps put each on the pipes: `WallWeights`, the loop end
    most often (**wrong, see below**).
  - The turn is as tight as the band allows (width + 1).
- **Demo:** `testdata/specs/wallride-demo.spec.json` (pinned by `WallrideTests.WallrideDemo_IsValid_AndBuildsItsWalls`).
  Build it with `dotnet run --project src/TrackManiaMaker.Cli -- build testdata/specs/wallride-demo.spec.json --output demo.Challenge.Gbx`.
  In driving order:
  1. a right corner with `platform-loop-end` on the pipes;
  2. a left corner with `platform-wall-h1`;
  3. a right U-turn: its first corner with `platform-wall-h4`, the second with `platform-wall-pub-h2`.

## The user's feedback (session 42, in-game test of the demo)

Screenshots: `wallride-demo-1.webp` (the first corner, from above), `wallride-demo-2.webp` (the
second corner, the thin 1-high curved band at the top), `wallride-demo-3.webp` (the U-turn).

1. **Every wallride can be bypassed on the floor.** "Where the wallrides are, you can still
   avoid them by just staying on the platform floor, that shouldn't really happen — you are
   typically forced to take the wallride." (All of them; screenshot 1 shows the big square of
   floor inside the corner.)
2. **First wallride (loop end on the pipes): unneeded "upper quarter pipes", and the curved
   wall is misplaced and very hard to get on.** "There are upper quarter pipes despite there
   being no need for them. Then, the actual curved wall bit you ride is misplaced and very hard
   to get on; like this, it'd likely need wall extensions upwards on the quarter pipes to work
   properly." The "upper quarter pipes" are the `platform-loop-end` pieces, which curl forward
   over the top. The car climbs the pipe into the curl, and the corner wall stands behind the
   curl at +5, so the car can't reach it (screenshot 1: the curved wall stands apart, behind the
   rows).
3. **Second wallride (1-high wall): the curved wall is way too thin.** "It can technically be
   driven but it's much too precise." (Screenshot 2.) This matches decision 66, where the user
   said a 1-high wall is "too thin to be rideable on its own; only as an extension of a wall, or
   2–3×". The maps stack `GTCurve3Wall1` up to 5 times (73 stacks of 5, 34 of 6).
4. **Third/fourth (the U-turn): "a bit of a monster, but this is the best one so far."** It has
   "a random billboard piece dropped in instead of a wall, which is odd". In real maps the advert
   walls (`WallPub2`) "are almost always indication arrows as to where to go. This is primarily
   important in double-thick quarterpipe loops where you need to know if you are going to the
   left or right." (Screenshot 3, right-hand row.)

## What that means (proposed changes, check each against the data first)

1. **Force the wallride: no floor shortcut inside the corner.**
   - The square-corner fill (layout step 1) is the main culprit. It gives the car a big flat
     room to turn in (at wallride speeds a flat turn is impossible in the model, but in the game
     a driver can brake or take a wide line on the floor).
   - Real maps make the wall the only way round. Measure how, in the maps' corner frame (the
     `corner.py` frame: floor at local x ≤ 1, z ≥ 1, corner cells (0..2, 0) and (2, 0..2)):
     - Is the floor inside the corner there at all? The first survey's floor counts were weak
       there: (1,1) 16, (0,1) 39 against 111 along the rows. So the inside is often **not
       floor**.
     - How wide is the floor band along each row, and what lies beyond it: void, a lower
       platform, a border, pillars?
     - Does the approach lane end in a wall (the car must go up), or run on?
   - Likely outcome: the floor is a narrow lane along each row (1–3 cells), and the inside of the
     corner is empty or blocked. The band must not be filled to a square; perhaps the band's
     inner part is even cut away near the corner. Also check that the car's line in the model
     then really has to be on the wall: the physics already has no grip limit there.
2. **No loop end on corners.**
   - `platform-loop-end` is the top half of a quarter-pipe loop (10.7), not a wall for corners.
   - For walled turns, use straight walls whose top meets the corner wall at the same height:
     `Wall4` with the `h4` corner, `Wall2` with `h2`, stacked `Wall1`s with stacked `h1`s.
   - Remove `platform-loop-end` from `WallWeights`, and maybe from the area's `stunt.walls`/`top`
     choice for turns. The catalog keeps it as `top`, for 10.7.
   - Measure, from the corners: which walls stand on the pipes next to a corner, and at what
     height the corner starts compared with them. The first survey found 304 of 441 corner
     stacks right at +5 and the rest higher, on straight walls. Is the corner wall's height ever
     different from the straight walls beside it?
3. **No thin corners on their own.**
   - Require at least 2 levels of wall, e.g. `h2`, `h4`, or `h1` stacked 2–5 times as the maps
     do.
   - Stacking needs the layout to lay several wall blocks per column and several corner blocks
     per corner (y + 5, y + 6, …). `AreaStunt` may need a notion of a stack height, e.g. a wall
     height 1–8 made of the parts.
   - Measure the stacks: the first survey's column stacks (see decision 142 and the session-42
     output) had `CircuitLoopStart + Wall4 + Wall2`, `Wall2 + Wall1`, `GTCurve3Wall1` ×5 and
     `GTCurve3Wall2` + `GTCurve3Wall4`.
   - The user: 1-high only as an extension or 2–3×.
4. **Advert walls (`WallPub2`) are direction signs, not a random wall.**
   - Take `platform-wall-pub-h2` out of the random wall choice.
   - Its real use, arrows showing which way to go in double-thick quarter-pipe loops, belongs to
     10.7 (pipe to pipe). Measure there: where `WallPub2` stands, and which way it faces relative
     to the car's turn.
   - Note: the game's `WallPub2` shows an arrow (or advert) texture. Which texture it shows is
     maybe the block's variant; check what the maps store.
5. **Keep what the user liked.** The U-turn (two corners with `Wall4`) is "the best so far".

Open from session 42 (still to decide with the user):

- **Size:** real U-turns at 600 km/h are ~9 cells across; ours are 6–8 (width + 1 turns). The
  user called the U-turn "a bit of a monster" but the best; ask whether the size felt right.
- **Height:** the car's climb up the wall isn't modelled. The line stays flat, and the timing uses
  the floor's arc.
- **Road tracks:** untyped, tech and dirt tracks have no areas, so they have had no wallrides since
  the old prefab went. A road wallride would use the road-level `platform-quarter-pipe` set
  (decision 141). The user hasn't answered this yet.

## Suggested order for the next session (10.5b)

1. Re-extract the data and re-run the dump (below).
2. Measure items 1–3 above in the corners of the user's maps: the floor around them, and the
   walls and stacks beside them.
3. Change the layout:
   - no square fill, the floor as the maps have it;
   - walls stacked to at least 2 levels, the corner stack matching the walls.
4. Change the generator's wall choice (no loop end, no advert wall; stacks).
5. Keep the physics, unless the new shape changes the line.
6. Update the demo (`wallride-demo.spec.json`, the chain tool below) and send
   `demo.Challenge.Gbx` for the next in-game test.
7. Record the decisions (the next free number after 142) and update spec-format.md,
   catalog-format.md (`stunt` section) and README.

## How to measure again (the session-42 tools, in `tools/`)

The user's maps and replays are in the private repository `ToothyDev/TrackManiaMakerData`
(CLAUDE.md): attach it with `add_repo`, clone it, then
`7z x Challenges.7z` and `7z x Autosaves.7z.001` into a scratch directory
(`apt-get install -y p7zip-full`).

- `tools/dump/` — a C# console project referencing `TrackManiaMaker.Core` (absolute path to the
  repo in the csproj; not part of the solution). `dotnet run -c Release -- <extracted dir> <out dir>`
  writes one JSON per Stadium map and replay:
  - the blocks, each with its world cells (`c`, from `BlockShapes.Place`);
  - for replays, the samples `[t, x, y, z, vx, vy, vz, gas, brake, steer]`.

  About 2 minutes; 453 files (358 different maps: deduplicate by name + block count).
- `tools/ride.py` — wall episodes (the car inside a stunt block's cells) with entry/exit speed,
  climb, turn and duration; writes `eps.json`.
- `tools/corner.py` — every bottom `GTCurve3Wall*` next to circuit quarter pipes, turned into the
  corner's own frame (North-facing cells (0,0),(1,0),(2,0),(2,1),(2,2)). It counts the pipes
  around (position, facing) and the floor cells. **Extend this one for items 1–3.**
- `tools/cornerdrive2.py` — the replay runs round such corners (needs `eps.json`): approach and
  exit heading and position in the corner frame, speeds, peak height.
- `tools/kinds2.py` — the survey of every kind of stunt element (the table in dynamic-prefabs.md).
- `tools/chain/` — builds a demo spec from pieces without positions. It places each piece where
  the previous one's exit is, then validates and prints each piece's speeds:
  `dotnet run -c Release -- in.json out.json`, where `in.json` is a spec whose first piece has a
  position and the rest have any. That's how `wallride-demo.spec.json` was made; the map is 32 × 32,
  so plan the path so it doesn't cross itself.

Python paths are relative (`json/*.json`, `eps.json`); run them in the directory holding the dump.
