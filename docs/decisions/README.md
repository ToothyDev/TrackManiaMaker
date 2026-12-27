# Design decisions

One file per decision (`NNN.md`, numbers never change or get reused), so a session reads this index
and then only the decisions it needs. Code, plan and handoffs cite decisions by number.

**Adding one:** take the next free number, write `NNN.md` (heading `# Decision N: <title>`, the
session line, then the decision and *why*), and add its line at the bottom here. When a decision
replaces an older one, mark the old line `— replaced by N` and say so in both files.


## Session 1 — project kickoff (2026-09-24)

- [1](001.md) C# / .NET 10 (LTS)
- [2](002.md) GBX.NET for map I/O
- [3](003.md) Three projects: Core library, CLI, Tests
- [4](004.md) A declarative JSON track spec is the single central representation
- [5](005.md) The generator never builds maps directly
- [6](006.md) All validation lives in code and is deterministic
- [7](007.md) Validator output is structured JSON
- [8](008.md) Physics = pure functions over a data table
- [9](009.md) Start with conservative physics estimates + generous safety margins
- [10](010.md) Block catalog is JSON data, not code
- [11](011.md) Environment is a data dimension from day one
- [12](012.md) Prefab parameters are discrete choices
- [13](013.md) Reproducible seeds
- [14](014.md) Claude never invents block names, sizes or behavior
- [15](015.md) Map I/O is de-risked first (Phase 1 round trip)
- [16](016.md) Spec format and catalog schema are written as docs and reviewed before code
- [17](017.md) Non-goals: TM2020, GUI/website, ML — GUI replaced by 202

## Session 2 — answers to kickoff questions (2026-09-24)

- [18](018.md) .NET SDK is installed by a SessionStart hook in the repo
- [19](019.md) Block data: game files first, pygbx only for cross-checking
- [20](020.md) Start with basic road only, flat at base height
- [21](021.md) Checkpoints are ordinary optional blocks
- [22](022.md) Target track length = estimated driving time
- [23](023.md) Target game: TMNF 2.11.25
- [24](024.md) Dirt track type = share of dirt blocks (≈40%+ of the track)
- [25](025.md) User provides TMNF game files for block-data extraction

## Session 3 — tasks 0.1–0.3 (2026-09-24)

- [26](026.md) .NET SDK comes from Ubuntu's `dotnet-sdk-10.0` apt package, not `dotnet-install.sh`
- [27](027.md) CLI parsing uses `System.CommandLine` (stable 2.0), not hand-written parsing
- [28](028.md) Classic `.sln` instead of the newer `.slnx`

## Session 4 — Phase 1: map reading and writing (2026-09-24)

- [29](029.md) We use GBX.NET.LZO, so the project is GPL-3.0
- [30](030.md) Maps are written from a template map
- [31](031.md) Header XML is edited, not regenerated
- [32](032.md) Stadium ground height is y = 1

## Session 4b — reference map and first in-game test (2026-09-24)

- [33](033.md) Facts from the user's reference map
- [34](034.md) In-game test 1 (demo with variant-0 roads):

## Session 4c — in-game test 2, README (2026-09-24)

- [35](035.md) Straight road sub-variants follow the editor's choice — replaced by 224
- [36](036.md) Coppers (map price) are not recalculated yet (replaced by 199)
- [37](037.md) LICENSE is the verbatim GPL-3.0 text

## Session 5 — Phase 2: track spec format (2026-09-24)

- [38](038.md) East = −X
- [39](039.md) Every spec piece stores its grid position and rotation
- [40](040.md) Left/right is not a spec field or parameter
- [41](041.md) Spec reading is strict; `name` is an optional spec field
- [42](042.md) Spec JSON is read and written by hand-written code on `JsonDocument` / `Utf8JsonWriter` …

## Session 6 — Phase 3: catalog format (2026-09-24)

- [43](043.md) One catalog file per environment, named by the environment id
- [44](044.md) Blocks have our own ids (`road-straight`) plus the game name as a separate field
- [45](045.md) Connectors have a *type* (from a per-catalog list), not a "surface"
- [46](046.md) The generator uses blocks with unconfirmed data too
- [47](047.md) Checkpoints connect both ways but have an intended orientation
- [48](048.md) Block data is extracted by our own `extract-blocks` command using GBX.NET.PAK
- [49](049.md) What the game's BlockInfo data says (Stadium.pak from the user's TMNF install …
- [50](050.md) First Stadium catalog (`data/catalog/Stadium.json`, task 3.4)
- [51](051.md) The builder copies positions from the spec and only fills in the rest; `build <spec>` …
- [52](052.md) Connectors have an `incline` (flat / up / down, seen driving out)

## Session 6b — slopes in-game test (2026-09-24)

- [53](053.md) An incline mismatch is a warning, not an error — **replaced by 100**
- [54](054.md) Test maps sent to the user are always named `demo.Challenge.Gbx`
- [55](055.md) Slopes test passed in-game:

## Session 6c — Phase 4: validator (2026-09-24)

- [56](056.md) Validation result = errors + warnings; `validate` always answers in JSON
- [57](057.md) Exactly one finish, and it is the last piece

## Session 6d — Phase 5: random generator (2026-09-24)

- [58](058.md) Our own random number generator (xoshiro256
- [59](059.md) Random walk with backtracking; the generator only makes tracks the validator accepts …

## Session 6e — random tracks in-game test (2026-09-24)

- [60](060.md) Checkpoints must be driven the intended way: the generator enforces it, the validator …

## Session 7 — Phase 6: prefab format (2026-09-24)

- [61](061.md) Prefabs are only for arrangements that road ends can't guarantee
- [62](062.md) A prefab never hides its blocks
- [63](063.md) Prefab arrangements come from reference maps built by the user

## Session 7b — loop prefab (2026-09-24)

- [64](064.md) One `loop` prefab with a `side` parameter (left/right)

## Session 7c — wallride prefab (2026-09-24)

- [65](065.md) Catalog blocks may have no road ends; the wallride is one prefab derived from the user's …

## Session 7d — wallride test (2026-09-24)

- [66](066.md) The wallride prefab is the user's four fixed layouts, copied exactly; no derived variants

## Session 8 — Phase 7: physics research, real maps (2026-09-24)

*Phase 7 ran in parallel with Phase 6 (decisions 61–66); Phase 7's start at 70 so the two branches didn't collide.*

- [70](070.md) Physics numbers are measured from replays, not taken from the web or the game's tuning …
- [71](071.md) First measured numbers
- [72](072.md) Real maps become test cases via `import`
- [73](073.md) Tight corner = `StadiumRoadMain` variant 2

## Session 8b — Phase 7: physics table, simulation, checks (2026-09-24)

- [74](074.md) Physics table = one JSON file per environment with a source on every number
- [75](075.md) The car drives a racing line, not the road's centre line
- [76](076.md) A "natural" run decides physics errors: full throttle, braking only for curves, never for …
- [77](077.md) The generator checks physics while it builds, and its length is driving time
- [78](078.md) Calibrated with the user's replays; braking and grip are speed curves
- [79](079.md) Phase 6 and 7 merged: physics sees a prefab as one piece; the generator skips hopeless …

## Session 9 — Phase 8: track types (2026-09-26)

- [80](080.md) A track type = a weight per part + an optional speed range, as data; the validator …
- [81](081.md) Prefabs can require how they are approached; the wallride needs 2 straight cells or a …
- [82](082.md) The wallride also needs 2 straight cells or a same-way curve after it; dynamic prefabs …

## Session 9 — Phase 9: every drivable block (2026-09-26)

*The user sent their whole collection again (167 maps, 132 Stadium; 486 replays, 321 Stadium) and asked for every drivable block in the generator.*

- [83](083.md) Block facts come from a survey of real maps and replays
- [84](084.md) Banked road ends come in Left and Right clips that join each other
- [85](085.md) The random generator picks blocks weighted by how often cars drive into them
- [86](086.md) The importer searches instead of walking, and follows a replay when it has one
- [87](087.md) The Stadium catalog is generated by `scripts/stadium-catalog.py`
- [88](088.md) Each connector type has its own road surface height and slope grade
- [89](089.md) Turbos and free wheel are physics data (roulette strength replaced by 220)
- [90](090.md) Banked curves use a measured top speed instead of the grip formula
- [91](091.md) Loops and wallrides have a measured minimum entry speed; a prefab uses its entry block's
- [92](092.md) Phase 8 (track types) and Phase 9 (weights) merged: one weighted shuffle; a track type's …
- [93](093.md) Track types get surface rules; tech is road, fullspeed platform-first, dirt ≥ 50 % dirt

## Session 10 — task 8.5: platform areas (2026-09-26)

- [94](094.md) The platform is laid as wide areas: a spec piece kind `area` with its own driving line

## Session 11 — task 8.6: border walls (2026-09-26)

- [95](095.md) Platform areas are ringed by the circuit border pieces, both sides, not at the ends
- [96](096.md) Area borders are chosen for the whole track at once
- [97](097.md) Turbos on the platform are strips across a whole area
- [98](098.md) Block coverage is data: `data/catalog/Stadium.coverage.json`
- [99](099.md) Slanted and banked platform blocks
- [100](100.md) An incline mismatch is an error

## Session 13 — task 8.8: sloped platform areas (2026-09-27)

- [101](101.md) Platform slopes span the whole area, flat to flat, with sloped border walls

## Session 14 — task 7.8: climbing slopes (2026-09-27)

- [102](102.md) Slopes pull the car along the road with 30 m/s², not free-fall gravity
- [103](103.md) Area floor must not run into a slope's side wall: `geometry.open-edge` is an error

## Session 16 — task 8.7: checkpoints inside platform areas (2026-09-27)

- [104](104.md) A platform checkpoint replaces the one area floor cell the driving line passes

## Session 17 — tasks 8.12 and 8.13: take-offs the physics didn't flag (2026-09-27)

- [105](105.md) No take-off inside a platform area (`physics.area-takeoff`), and `platform-to-road` …
- [106](106.md) Generation speed: same tracks, fullspeed 3–6× faster; fullspeed seeds fail on the share …
- [107](107.md) Fullspeed search: onto the platform first, then stay on it (search order only)
- [108](108.md) A launch is taken at full speed and must land with room; crest flights are braked for …

## Session 20 — tasks 7.9 and 8.9 (2026-09-27)

- [109](109.md) Plain road bending into a banked corner takes the corner's measured top speed
- [110](110.md) Banks are banked turns (a hairpin's end); slopes can be laid sideways; the physics reads …

## Session 21 — task 8.15 (2026-09-28)

- [111](111.md) A bank carries a banked turbo or checkpoint on the line's cell at the turn's end
- [112](112.md) Measured: how real maps lay turbos on the platform and on banks

## Session 22 — task 8.16 (2026-09-28)

- [113](113.md) A turn may slope: fast descents go down while turning, crossing the slope end almost …

## Session 23 — task 8.17 (2026-09-28)

- [114](114.md) A bank's top wall ends in the slope's diagonal corner pieces

## Session 24 — task 8.19 (2026-09-28)

- [115](115.md) A sloped turn's rows follow the curve; the steps between rows are closed with the pieces …

## Session 25 — task 8.19, finished (2026-09-28)

- [116](116.md) Where a sloped turn's start or end row meets a step, real maps' pieces or shape; the top … — top row run-back **replaced by 198**
- [117](117.md) Curved slope step pieces: catalogued; only the inner Bottom one is laid, where real maps …

## Session 26 — task 8.22 (2026-09-28)

- [118](118.md) A sloped turn's bottom row (the slope start) reaches as far back as the row above it, the …
- [119](119.md) The curved slope step piece is not laid over a slope start: the square pieces instead, as …

## Session 27 — task 8.10 (2026-09-28)

- [120](120.md) Smoother flat border walls: diagonal pieces along 45° stair steps, GT curve pieces …

## Session 28 — task 8.21 (2026-09-28)

- [121](121.md) Sloped turns: the car starts the turn a quarter cell from the slope's top edge; the …

## Session 29 — task 8.18 (2026-09-28)

- [122](122.md) Flat turbos: a single cell on the line, two cells or the whole width, 1–5 rows, weighed …

## Session 30 — task 8.24 (2026-09-29)

- [123](123.md) Banked turbos: one row or all rows across, 1–6 cells along the line's row, weighed by the …

## Session 31 — task 9.5 (2026-09-29)

- [124](124.md) Jumps over gaps: a gap is where the next piece lies, ramps have a lip into the air, and …
- [125](125.md) A jump's flight sees the area border walls, and an area's end row a car jumps through …
- [126](126.md) Braking doesn't cancel a turbo's boost; the two add up, and the driver doesn't brake …

## Session 34 — task 9.10 (2026-09-29)

- [127](127.md) T and Y junctions are never generated (catalog weight 0) until the generator can use more …

## Session 35 — PR scope trimmed (2026-09-29)

- [128](128.md) The rest of the 8.x/9.x PR is 9.13, 9.16, 9.17, then 9.14 last; everything else moved out

## Session 36 — task 9.13: the rest of the platform blocks (2026-09-29)

- [129](129.md) The last platform pieces: thin slopes as track pieces, walls and quarter pipes as …
- [130](130.md) The thin platform set is knowingly left out of generation

## Session 37 — task 9.16: the curved slope step pieces (2026-09-29)

- [131](131.md) Curved slope step pieces: inner ones between three straights (the flush row stretched to …

## Session 38 — task 9.17: ring checkpoints; bumps measured (2026-09-29)

- [132](132.md) The vertical ring checkpoint is a piece on a jump's flight: jumped to and jumped from …

## Session 39 — task 9.21: street bumps (2026-09-30)

- [133](133.md) Street bumps dip: a cosine dip 1.83 m deep across the block, from the physics table; the …

## Session 40 — the blocks not yet generated; task 9.22: banked roulettes (2026-09-30)

- [134](134.md) The banked roulettes are generated like the banked turbos, at weight 1
- [135](135.md) The other not-yet-generated blocks go to Later; the dirt terrain pieces to "Dirt track …
- [136](136.md) Every block of the game data is either generated or knowingly not
- [137](137.md) Every block is accounted for in the data, not by a separate "deferred" status
- [138](138.md) Faster generation and tests, the same tracks

## Session 42 — task 10.1: dynamic prefabs, draft (2026-09-30)

- [139](139.md) Phase 10 is one PR, one kind of stunt element per session, after a survey of every kind
- [140](140.md) The user's review of the dynamic-prefabs doc

## Session 42b — task 10.2: stunt parts in the catalog (2026-09-30)

- [141](141.md) The platform area's stunt parts, and which way they face, come from the user's maps and …

## Session 42c — task 10.5: wall bays (wallrides) (2026-09-30)

- [142](142.md) A wallride is a walled turn of a platform area, built as the user's maps build it; the …
- [143](143.md) In-game test of the wallride demo: forced, no loop-end or 1-high corners, advert walls …

## Session 43 — task 10.5b: wallrides after the first in-game test (2026-09-30)

- [144](144.md) Walled turns are forced, stacked to a height, and use plain walls only
- [145](145.md) PROVISIONAL — at a walled turn the lanes stop before the corner square; walled turns need …

## Session 44 — task 10.5d: wallrides after the second in-game test (2026-10-02)

- [146](146.md) Walls step down away from the corner; corners are 2–4 high
- [147](147.md) A U-turn is a smooth 180°: two corner walls side by side, no wall between

## Session 45 — task 10.5d: a wallride can't be driven round (2026-10-05)

- [148](148.md) No floor, border piece or quarter pipe joins a wallride's entry and exit

## Session 46 — task 10.5d step 3: the line rides the wall (2026-10-05)

- [149](149.md) A walled turn's line is the car's measured path on the wall

## Session 47 — task 10.5d step 4: room after a wallride (2026-10-05)

- [150](150.md) A wallride needs room after its curved wall: the line must run straight 8.8 cells there

## Session 48 — task 10.5c: road wallrides (2026-10-05)

- [151](151.md) A road wallride is a prefab built by a layout rule: road → flat road-to-platform piece → …
- [152](152.md) Road wallrides come in both radii TMNF has (2 and 3), as a smooth 180° too, and as often …

## Session 49 — task 10.5f: radius-2 platform wallrides (2026-10-05)

- [153](153.md) A platform walled corner may use the radius-2 corner wall (`"radius": 2`); the smooth …
- [154](154.md) A smooth 180° may be radius 2: two 1-cell lanes that touch, laid at the maps' rarity
- [155](155.md) Quarter pipes along a straight: a row of the area's pipes beside a flat straight step, in …

## Session 51 — task 10.7a: lane-swap pipe loops (2026-10-06)

- [156](156.md) Pipe loops are three variants; the first, the lane-swap loop, is a 2-cell straight step …

## Session 52 — task 10.7b: gap loops up (2026-10-06)

- [157](157.md) A gap loop up is a 2-cell straight step of a 1-wide area: the front pipe's column has a …

## Session 53 — task 10.7c: gap loops driven down (2026-10-06)

- [158](158.md) A gap loop driven down is built as the user's maps build it from a platform floor: a …

## Session 54 — task 10.7d: road pipe loops (2026-10-06)

- [159](159.md) Road pipe loops are prefabs built by layout rules: every pipe the car drives into or out …

## Session 55 — task 10.7e: the 2-wide gap loops are high-climbing lane-swap loops (2026-10-06)

- [160](160.md) The "gap loops 2 wide with a lane change" are lane-swap loops whose climb column holds …

## Session 55b — task 10.7h: every pipe-loop variant, weighted by the replays (2026-10-06)

- [161](161.md) Every pipe-loop variant the user's replays have is generated, as often as the replays …

## Session 56 — task 10.7g: loop times on climbs (2026-10-06)

- [162](162.md) A pipe loop's measured path (`wallPath`) is spread over its run's sloped length, the …

## Session 56b — task 10.7j: lane-swap loop paths by climb (2026-10-06)

- [163](163.md) A lane-swap loop's path is 256 m plus 1.02 m per metre it climbs or drops (8.2 m per …

## Session 56c — task 10.7f: arrow signs in lane-swap loops (2026-10-06)

- [164](164.md) A lane-swap loop's entry column (the one the car drives at) has the area's stunt sign at …

## Session 57 — task 10.3: loops are generated again (2026-10-07)

- [165](165.md) A road loop is ridden over the top, not driven as a flat curve: the `loop` prefab is …

## Session 57b — task 10.3b: loop time (2026-10-07)

- [166](166.md) A ride's time can be scaled by a measured `wallTime` factor; the road loop's is 1.07
- [167](167.md) Plain tracks weigh the road loop 14 (was 9), so they get about as many loops as road …

## Session 57c — tasks 10.4 and 10.8 removed (2026-10-07)

- [168](168.md) No tube pieces and no separate stunt-combo task: 10.4 and 10.8 are removed

## Session 58 — task 10.10: turnarounds (2026-10-07)

- [169](169.md) A turnaround is an area turn on a 1-wide band, laid as the user's maps build it: a row of …
- [170](170.md) A turnaround's checkpoint goes where the user's maps put it, and the catch may be 1 or 2 …
- [171](171.md) The signs shutting a 2-wide turnaround's lane in carry an arrow to the row's side …
- [172](172.md) A 2-wide catch's checkpoint lies 3 cells back from the catch (the signs beside it); the …
- [173](173.md) Camera switching: a first-person clip through every stunt, a reset clip after it, placed …
- [174](174.md) First person from the stunt's first row of quarter pipes, as the user's maps lay it
- [175](175.md) First person from 2 cells of run-up; resets one cell wide on the line past the stunt …
- [176](176.md) Every stunt kind gets first person; a pipe row beside a straight is no stunt

## Session 60 — task 10.9: stunt kinds in real maps we don't generate (2026-10-08)

- [177](177.md) The kinds still missing, found in the replays; a 1:1 copy map for the user to judge

## Session of 2026-10-08 — knowledge-base restructure

- [178](178.md) Session workflow for a smaller token budget
- [179](179.md) One file per decision with an index; plan.md holds only open work (plan.md replaced by issues, 197)
- [180](180.md) Skills for on-demand procedures, one handoff per open task, CLAUDE.md as a map
- [181](181.md) Large code files split into partial classes by topic; `Lay` stays one method
- [182](182.md) Startup cost re-measured after the restructure: ~74k → ~18k tokens for a wallride-style task

## Session 61 — jumps landing into loops (2026-10-08)

- [183](183.md) A landing needs road to settle, more the more sideways and hard the car touches down (`landing`, `takeoffSpin`); curves and stunts must wait

## Session 62 — settling road in the generator (2026-10-08)

- [184](184.md) The generator stays blind to settling road: pruning and "curves last" measured, neither faster (search runs out of placements, not simulations)

## Session 63 — task 11.4: fullspeed generation speed (2026-10-08)

- [185](185.md) Fullspeed generation: where the time goes; the physics line is reused exactly (no output change), areas laid out only where their footprint fits (−35 %, generator 0.63.0)

## Session 64 — task 11.5: incremental speed simulation (2026-10-08)

- [186](186.md) The speed simulation reuses the last run on its thread exactly (limits, both passes, per-piece checks; no output change): fullspeed −19 %, tech/dirt −25 %

## Session 65 — task 11.6: give up on hopeless start spots sooner (2026-10-11)

- [187](187.md) Start spots: a smaller placement budget, a cap per branch or giving up on slow early progress are not faster at equal track statistics (fullspeed seeds 0–47); see 188 for what was
- [188](188.md) Start spots fail at the map's edge (road slopes facing it); a room check ahead from the catalog's parts and U-turns drawn where room is short: fullspeed 22.6 → 14.5 s per track, all of seeds 0–47 found; turnarounds 0.09 → 0.56 per track (generator 0.64.0)

## Session 66 — L3: open road ends (2026-10-11)

- [189](189.md) An open road end gets the editor's clip block (`StadiumGrassClip`, clip flag, sub-variant 63, North) in the empty cell beyond it; catalog `openEndClip` names it and the types; smart roads, plain dirt road excluded (L24)

## Session 66b — L2: gap loop arrows (2026-10-11)

- [190](190.md) A gap loop driven up shows the up arrow at the foot of its front wall where a 2-high sign fits, 8 in 9 there (half of all); no down arrow

## Session 66c — L11: air resistance in flights (2026-10-11)

- [191](191.md) Flights have air drag (0.03 × speed, measured) and gravity 25: long flights were 8–11 % long; platform-to-road launch 0.06; jumps must still land 5 % slower (generator 0.66.0)

## Session 67 — tests that survive generator changes (2026-10-11)

- [192](192.md) Generator tests name no seed: search seeds for a track with the feature (`GeneratedTracks.Find`), boost rare ones with test-only weights, rules on the first seeds that give a track, hand-made specs for what can't be boosted; one snapshot (`UPDATE_SNAPSHOTS=1`) checks which track a seed gives

## Session 68 — medal times (2026-10-12)

- [193](193.md) Medal times: `build` writes the simulated time as author time, gold/silver/bronze as the TMNF editor's default (× 1.06 / 1.2 / 1.5, cut to the second + 1 s), as 80% of the user's maps have them

## Session 69 — map thumbnail (2026-10-12)

- [194](194.md) Map thumbnail: `build` draws the track from above (driving line, speed colours, shadow by height, height strip, label TM MAKER / author time / type / seed), stored flipped top to bottom as TMNF keeps it; SkiaSharp (ImageSharp 4 needs a licence key, 3.1 has advisories), font Audiowide (OFL, user's pick of 9)
- [195](195.md) Thumbnail draws every block: cells coloured by kind from the game data, road blocks as a curve between their joining ends, higher lighter with a shadow, the speed line thin on top

## Session 70 — redundancy cleanup (2026-10-13)

- [196](196.md) One `JsonFormat` helper for every JSON reader (strict and plain rules, messages kept) and writer, `DataFormatException` base; shared `Placement.Step`/`Facing`, `GridCell.At`/distances, `CatalogJson.EnvironmentFile`; refactors proven bit-identical over generated tracks, prefab builds, catalog/spec errors and area layouts

## Session 71 — plan to issues (2026-10-15)

- [197](197.md) Open work lives in GitHub issues, not `docs/plan.md` (removed); one issue per session and PR, `Closes #N`; one issue type each (Bug, Feature or Task; replaced the labels `bug`, `feature`, `enhancement`), labels for area, state and kind of task (lists in the decision); old L-ids and open-question numbers map to issues in `docs/archive/plan-done.md`

## Session 72 — issue #32: sloped turn's top row (2026-10-16)

- [198](198.md) A sloped turn's top row starts 3 cells before the line reaches it, its end closed by its own side border beside a square flat inner corner (the user's edited map); the rows lie a cell beyond the band (size ≥ rows + 2 + inside); replays: 0–1 row cells behind the drop 16 of 26; a track off the platform may not finish except straight off a transition (generator 0.67.0)

## Session 73 — issue #47: copper price of a map (2026-10-16)

- [199](199.md) A map's copper price is estimated as base ~308 + a fitted price per block name (`data/coppers/<env>.json`, ~3.5 % median error on unseen maps); the game's formula is unknown and not a sum of block prices (copies of one map with identical blocks differ by a few coppers)

## Session 74 — generation speed (2026-11-10)

- [200](200.md) Generation speed: start spots searched side by side (own random streams per spot, lowest spot wins: same track on any number of cores), 400 simulations × 200 spots, no tiered PGO, cheaper jump listing, area layouts and physics line: fullspeed 9.9 → 3.6 s per track at equal track statistics (generator 0.68.0); a dead-end cap per piece is 4× cheaper but halves walled turns (not adopted)

## Session 75 — generation speed, long tracks too (2026-12-21)

- [201](201.md) Generation speed, byte-identical tracks: areas laid out only when reached and only if their reach fits (`AreaLayouts.Reach`), hopeless candidates dropped before simulating (still counted), reused lines, precompiled build: fullspeed 3.7 → 1.2 s, other types 1.5–1.9× faster, the same at 45–120 s

## Session 76 — the app (2026-12-21)

- [202](202.md) A portable desktop app (Avalonia, `src/TrackManiaMaker.Gui`) that looks like TMNF's menus, own art only, lettering measured from the game; one small folder (trimmed exe with `data/` inside, native libraries, settings and tracks beside it); no opening of files; any length, words as seeds; map building shared with the CLI in Core (`DataFolder`, `TrackMap`); SkiaSharp 4 under Avalonia checked

## Session 77 — issue #57: CI and releases (2026-12-21)

- [203](203.md) GitHub Actions: tests on pull requests and main (Linux and Windows); releases only by hand, one archive per platform (win-x64, linux-x64) with app and command line sharing one folder, text from `CHANGELOG.md`'s Unreleased items (filled in only once 1.0 is out); the changelog's new section comes as a branch because main only takes pull requests

## Issue #54 — every seed generates a track (2026-12-21)

- [204](204.md) Every seed gives a track: seeds fail by length, not by seed (each start spot an independent try); after the 200 quick spots, 600 patient ones cut the track back at a dead end and go on (tracks found before unchanged); fullspeed from ~75 s still failed → 205
- [205](205.md) Long fullspeed tracks (to 120 s): runs stranded themselves off the platform (transitions used, share running out) and got too fast to turn, the map was > 90 % free; patient spots plan when to leave the platform, size flat turns for 250 km/h (the driver brakes) and draw areas 4 times: p per spot 0 → ~0.5 at 120 s, average speed as at 30 s

## Issue #44 — fullspeed openings (2026-12-22)

- [206](206.md) Fullspeed tracks opened alike because the search always went onto the platform first (107): each start spot now draws how much road comes first (`startRoad`, 0–500 m) and its start height (2–13), from the user's real maps; a third go straight on, same speed, all of seeds 0–47 found

## Issue #24 — pipe down into a road loop (2026-12-22)

- [207](207.md) A pipe into a road loop is the road loop with its climbing half replaced by a pipe column hit head-on (loop end's top always 11 levels over the loop half's road); prefabs `pipe-into-loop`, `-from-platform`; the turnaround-row build is a task of its own

## Issue #25 — pipe U-turn onto a ramp (2026-12-22)

- [208](208.md) The combo is a turnaround with a ramp on its lane back (46 of 181 driven): turnaround step `ramp`, the small ramp in the checkpoint's own cell or before a ring checkpoint in a hole of the floor (`checkpoint-ring`, entry 500 km/h); one generated turnaround in 4

## Issue #27 — flat ring checkpoint, not planned (2026-12-22)

- [209](209.md) The tube-road ring checkpoint (`StadiumCheckpointRingHRoad`) is left out for now: it lies flat and is dropped or climbed through, too hard to make work (the user); how the real maps use it, for a later try

## Issue #26 — road loop onto a pipe (2026-12-22)

- [210](210.md) A road loop onto a pipe is decision 207's build driven the other way, with a row of two pipes and the exit in the outer one (typical drift), 1 to 3 levels up; prefabs `loop-onto-pipe`, `-to-platform` (entry 467 km/h, weights 30 and 50 as few plain tracks are that fast)

## Issue #35 — fast curves: racing line and drift (2026-12-22)

- [211](211.md) Road GT curves 2–5 get a measured `maxSpeed` (242–478 km/h; the racing line is wider than their centre line); from 500 km/h the car drifts, so `cornerGrip` levels off at ~108 (bigger floor turns); a measured curve speed only ever raises the limit of the road beside it

## Issue #74 — jump into a crossing platform (2026-12-22)

- [212](212.md) Every flight (crest flights too) must keep clear of other pieces and border walls (`physics.jump-blocked`), from its height at 95 % speed to 3 m `headroom` above it; `platform-to-road` launches at 0.075, not 0.06 (measured heights); `pipe-into-loop` rarer for it (generator 0.74.0)

## Issue #31 — smooth area widths (2026-12-24)

- [213](213.md) An area's width is drawn within 1 cell of the area before it (or back up to the usual 3); no stunt right after an area wider than 4, unless the car must turn back at the map's edge; the first area draws freely (generator 0.75.0)

## Issue #33 — lower banked hairpins (2026-12-24)

- [214](214.md) Banked hairpins sized for the speed the car reaches in them (entry + 100 km/h, no braking, patient spots too), floor centred on the line, a bank's turbo or checkpoint always on the 1st slope straight; measured on 112 real banks and 29 clean passes (generator 0.76.0)

## Issue #81 — tapered banks (2026-12-24)

- [215](215.md) A bank's slope straight rows are only as long as the band in them (fill 0.76 of the rectangle, real banks 0.75); steps closed with the diagonal pair and the top wall between, also at 2+ cells, unlike sloped turns (115); the slope start stays as long as the floor below it (generator 0.77.0)

## Issue #42 — landing angle for every flight (2026-12-25)

- [216](216.md) A crest or launch may meet the road at 30° at most (`flightLandingAngle`, `physics.landing-angle`; gaps keep 10°): p95 of the clean landings; crests are braked for, launches refused (generator 0.78.0)

## Issue #86 — the same track on every system (2026-12-25)

- [217](217.md) `PortableMath` instead of the system's sine, cosine, arctangent, logarithm and power in `Core`: Windows and Linux differ in the last digit, which gave another track for the same seed (generator 0.78.0)

## Issue #87 — versions in the app and the command line (2026-12-25)

- [218](218.md) Program and generator version shown: window title and bottom right corner, `--version` in the command line; a build that isn't a release is `0.0.0-dev`

## Issue #34 — finer track type weights (2026-12-25)

- [219](219.md) Track type weights ×100 (old 1 = 100, at most 10000); street bumps in tech (1 each) and fullspeed (1–5) at about the replays' rate; in tech a bump can't get rarer by weight alone, the walk takes it where all else fails (generator 0.79.0)

## Issue #36 — the turbo roulette's strength range (2026-12-25)

- [220](220.md) A roulette's boost follows the race clock (1 s cycle, 1–1.9 × a turbo): tracks with one are run three times, at 1.25 (typical, sets speeds and time), 1 and 1.5, and must pass all three (generator 0.80.0)

## Issue #37 — dirt terrain (2026-12-25)

- [221](221.md) How dirt terrain is built (`StadiumDirt`, `StadiumDirtBorder`, `StadiumDirtHill`): tile variant from the 8 neighbours, one step (2) per cell, which terrain each dirt and hill block stands on, entry only by `StadiumRoadDirtToRoadGrass`; laying it under finished tracks fits 5 of 48
- [222](222.md) Dirt terrain is worked out from the track (spec unchanged): catalog `terrain`, which dirt blocks may stand on bare grass, `TerrainSolver` shared by builder, validator (`terrain.*`) and generator, wavy road `hump` physics, hills block flights (generator 0.81.0)

## Issue #38 — dirt surface physics (2026-12-25)

- [223](223.md) Dirt gets its own acceleration (0.9 of road) and grip (~0.75), and loses acceleration while cornering (it slides), physics table `materials` by block; replays record the material under each wheel (block names mislead); braking stays the road's (generator 0.82.0)

## Issue #46 — road sub-variants (2026-12-25)

- [224](224.md) A straight road's sub-variant is a random look, not a rule about its neighbours: 0–3 on the ground, always 0 off it; catalog `groundLooks`, the builder picks by cell

## Issue #41 — the track crosses itself (2026-12-25)

- [225](225.md) A crossing is two pieces on the same cells (same crossing block twice, a bridge's two roads, two straight area stretches at a right angle), no spec field; a level one needs a checkpoint between the visits; the generator turns an old straight into the X and aims for crossings by the type's `crossings` and `bridges` shares, as rare as in real maps; a bridge only where both its roads are driven (generator 0.85.0)

## Issue #78 — hops off banked road (2026-12-26)

- [226](226.md) No `launch` for the tilt transitions: the real hop off the bank is ~0.2 m high and lands ~20 m past the block (measured); the model's crest already flies from ~400 km/h; hops under `bumpHeight` still brake and steer

## Issue #65 — wonky long fullspeed tracks (2026-12-26)

- [228](228.md) Long fullspeed tracks: patient spots draw flat turns for the entry speed first, then 100 km/h less, then 250 km/h as a way out (hard braking about halved, walled turns doubled); no hard braking at all → no tracks; ramps on the platform tried, not adopted (generator 0.87.0)

## Issue #68 — turnaround row into a road loop (2026-12-26)

- [227](227.md) A pipe row into a road loop is a prefab of its own (`pipe-row-into-loop`, `-from-platform`), not an ending of the area's turnaround (its exit is a road): the turnaround's row, then a loop half whose open top is over the entry lane; always 3 levels down, back 2 lanes beside; entry speed is decision 207's, an estimate (generator 0.86.0)

## Issue #77 — run-up to a pipe into a road loop (2026-12-26)

- [229](229.md) Fullspeed takes a run-up (straights and turbos, up to 420 m) where it leaves the platform fast enough for `pipe-into-loop`, `loop-onto-pipe` or `-to-platform`, now weighed 100 each in it; untyped tracks unchanged (only 4 of 40 reach 467 km/h) (generator 0.88.0)

## Issue #100 — hard landings on uphill road (2026-12-26)

- [230](230.md) A flight not over a gap may hit climbing road at 35 m/s at most, straight into the road (`uphillLandingSpeed`, `physics.uphill-landing`): harder ones throw the car up, the angle alone doesn't tell, level road is harmless; the model's speed loss stays (generator 0.89.0)

## Issue #83 — banked curves (2026-12-26)

- [231](231.md) A banked turn is a hairpin or a 90° banked curve: `runOut` = the line comes back down off the bank onto the floor beside its foot, `runIn` = the bank along the way in; measured on 25 real passes of 60-155°; top wall 1700 in fullspeed (generator 0.90.0)

## Issue #79 — narrower floors (2026-12-26)

- [232](232.md) Platform floors are usually 2 cells wide, not 3 (`widthWeights`; real floors are mostly 1-2); no weight for 1; decision 213's rules follow the usual width: no stunt right after an area wider than 3 (generator 0.91.0)

## Issue #52 — more track types (2026-12-26)

- [233](233.md) Types race, speed and obstacle copy the block mix of Nadeo's campaign tracks (62 of 65 measured in the user's replays), without their dirt (the user, for now); amplified turns real use round, chaos evens it; `maxTransitions.stay` forbids hopping onto the platform and straight off; dirt already matches Nadeo's (the older types' tracks don't change)
- [234](234.md) Three sloped blocks were flat at an end in the catalog (`road-hole-slope`, `road-diag-4x3-slope-mirror`, `road-turbo-roulette-down`): the survey's "no slope data" read as flat; a block's shape comes from cars driving over it, not from its neighbours in real maps, which have rough joins (generator 0.92.0)

## Issue #109 — stunts right after a tight corner (2026-12-26)

- [235](235.md) A corner right before or after a stunt keeps its grip limit: the simulation had switched it off within 96 m of a road stunt's wall (one-cell corner at 420 km/h); no fixed distance rule needed (generator 0.93.0)

## Issue #108 — track subtypes (2026-12-26)

- [236](236.md) Race, speed and obstacle have subtypes in Nadeo's proportions (race: platform, banked, hills, dirt; speed: no-stunts, stunts, dirt; obstacle: stunts, hazards, platform); the seed picks one per track or the player does (`race/banked`); dirt is back in race and speed; `minShare` and `maxTransitions` may be lists; at most 330 m of road in a row on a dirt patch (Nadeo: 71 of 73 stretches)

## Issue #112 — braking inside loops (2026-12-26)

- [237](237.md) The car never brakes on a stunt's wall (0 of 830 loop rides, 2 of 467 walled turns in the replays do): it keeps its `wallExit` share, and slows down before the stunt (not below its minimum entry speed) or after it (generator 0.95.0)

## Issue #50 — systematic differences to real maps (2026-12-26)

- [238](238.md) Tech and fullspeed weighted after the user's real maps again (167 fullspeed, 10 tech): fullspeed gets twice the stunts, turbos and checkpoints, U-turn wallrides (type field `uTurns`), stunts from the road, hardly any banked road or GT3/GT4; tech up to 330 km/h, more checkpoints and downhill; not built: tubes, ramps into pipes, thin platform; average speed still below real (generator 0.96.0)

## Issue #53 — overarching speed improvements (2026-12-27)

- [239](239.md) Generation speed: eight search lines side by side, the winner decided by counted work (same track on any machine), three quick spots per line before cutting back (keeps short tracks varied), careful from 45 s on; only what changed is simulated and placed again; faster loading and thumbnail; `tools/bench/bench.py` compares builds (generator 0.97.0; supersedes the search order of 200, 204 and 205)

## Issue #104 — update notification (2026-12-27)

- [240](240.md) A newer release is told of, never installed: the app asks GitHub at every start and shows a note on the main menu (Download, Later), the command line adds two lines on the error output, only in a terminal; one setting turns both off; pre-releases only for who runs one; `0.0.0-dev` never asks

## Preparing 1.0 (2026-12-27)

- [241](241.md) Updating = unpacking over the old version: the archive's folder is always `TrackManiaMaker`, user files (`settings.json`, `Tracks`) are never in it; `THIRD-PARTY-NOTICES.txt` and `licenses/`; exit code 2 for every wrong usage; generator version 1.0.0 without a change to the tracks
- [242](242.md) No other authors' maps in the repository: "TrackMaster's 014" (map, replay, spec) removed, not purged from the history; tests use the user's own calibration replay and reference map
