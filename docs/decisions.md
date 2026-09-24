# Design decisions

Record non-obvious decisions and their reasons so they don't get undone. Newest at the
bottom. Format: **Decision** — reason. (Date, session)

## Session 1 — project kickoff (2026-09-24)

1. **C# / .NET 10 (LTS)** — current long-term-support release; GBX.NET is a .NET library,
   so map I/O is native with no interop.
2. **GBX.NET for map I/O** — the maintained, most complete Gbx library; we don't write our
   own Gbx parser.
3. **Three projects: Core library, CLI, Tests** — Core holds all logic so a future MCP
   server (AI mode) can reuse it without touching the CLI.
4. **A declarative JSON track spec is the single central representation** —
   `generator → spec → validator → builder → .Gbx`. The random generator and a future AI
   agent both produce specs, so the validator and builder are shared and AI mode needs
   no new core. Specs are also human-readable, diffable and easy to test.
5. **The generator never builds maps directly** — guarantees every built map went through
   the validator.
6. **All validation lives in code and is deterministic** — drivability must be guaranteed,
   not hoped for; deterministic checks make results reproducible and testable.
7. **Validator output is structured JSON** (piece index, check id, what failed, by how
   much) — an AI agent must be able to fix errors from the output alone.
8. **Physics = pure functions over a data table** — measured calibration data (e.g. from
   TMInterface) can replace estimates without code changes; pure functions are easy to test.
9. **Start with conservative physics estimates + generous safety margins** — a slightly
   boring but drivable track is better than an undrivable one.
10. **Block catalog is JSON data, not code** — block facts come from the user/verified
    sources and change independently of logic; adding environments is a data task.
11. **Environment is a data dimension from day one** — only Stadium in milestone 1, but
    other TMUF environments are a bonus goal, so no logic may assume Stadium.
12. **Prefab parameters are discrete choices** — in block mode, radii/lengths only exist as
    specific block variants, so parameters select from valid options.
13. **Reproducible seeds** — same seed + params + generator version → identical spec and map.
14. **Claude never invents block names, sizes or behavior** — its TMNF knowledge is
    unreliable; wrong data would produce broken maps that only fail in-game.
15. **Map I/O is de-risked first (Phase 1 round trip)** before spec/catalog work — if
    writing TMNF maps doesn't work as expected, everything else is moot.
16. **Spec format and catalog schema are written as docs and reviewed before code** — they
    are the contracts everything else depends on; changing them later is expensive.
17. **Non-goals: TM2020, GUI/website, ML** — keeps scope within budget.

## Session 2 — answers to kickoff questions (2026-09-24)

18. **.NET SDK is installed by a SessionStart hook in the repo** (not the cloud
    environment's setup script) — it is versioned with the code, reviewable in PRs, and
    works for any fresh session; it skips the install when `dotnet` already exists.
19. **Block data: game files first, pygbx only for cross-checking** — the game's own
    BlockInfo (via GBX.NET.PAK) is authoritative and has connectors (clips); pygbx data
    is TM2-derived, has no connectors and is GPL-3 (copying it would affect our license).
20. **Start with basic road only, flat at base height** — user wants the simplest thing
    working first; other surfaces, elevation and pillars come later.
21. **Checkpoints are ordinary optional blocks** — the game has no spacing rules; the
    only constraint is that the player must pass all of them, so they just need to be
    on the driven path.
22. **Target track length = estimated driving time** — user's preference. It needs the
    physics model, so until Phase 7 the generator uses piece count as a stand-in.
23. **Target game: TMNF 2.11.25** (latest version).
24. **Dirt track type = share of dirt blocks (≈40%+ of the track)** — user's definition;
    it is a composition rule, so it belongs in the track-type data (Phase 8), with the
    threshold as a data value, not code.
25. **User provides TMNF game files for block-data extraction** — Claude may receive the
    Stadium pak (or extracted BlockInfo files) for task 3.2. Game files are copyrighted:
    keep them out of git (`gamefiles/` is gitignored); only our extracted JSON is committed.

## Session 3 — tasks 0.1–0.3 (2026-09-24)

26. **.NET SDK comes from Ubuntu's `dotnet-sdk-10.0` apt package, not `dotnet-install.sh`**
    — the cloud container's network policy blocks `builds.dotnet.microsoft.com` (where
    `dotnet-install.sh` downloads from), while the Ubuntu archive is reachable and ships
    .NET 10 for 24.04. The hook only runs in cloud sessions (`CLAUDE_CODE_REMOTE=true`)
    so it never touches a developer's own machine.
27. **CLI parsing uses `System.CommandLine` (stable 2.0), not hand-written parsing** — it
    is Microsoft's official library, stable since .NET 10, and gives `--help`, required
    options and clear parse errors for free. The command tree is built in
    `CliApp.BuildRootCommand()` so tests can run commands in-process.
28. **Classic `.sln` instead of the newer `.slnx`** — as named in the plan, and it opens in
    every IDE/editor version the user might use.

## Session 4 — Phase 1: map reading and writing (2026-09-24)

29. **We use GBX.NET.LZO, so the project is GPL-3.0** — TMNF map bodies are
    LZO-compressed and GBX.NET (MIT) only reads/writes them with the separate
    GBX.NET.LZO package (GPL-3.0, since the LZO library itself is GPL). The user chose this
    over writing our own LZO code (risk of subtle map corruption). GBX.NET's README states
    that using it requires licensing the project under GPL v3. Pinned: GBX.NET 2.4.5,
    GBX.NET.LZO 2.1.6, GBX.NET.Hashing 1.0.3 (MIT, CRC32 for the map checksum).
30. **Maps are written from a template map** (`data/templates/<Environment>.Challenge.Gbx`)
    — GBX.NET cannot create a TMNF map from scratch. The writer removes all template
    blocks, places ours, sets name/author, clears medal times (unvalidated), **removes the
    template's edit password** (otherwise the map can't be opened in the editor) and
    generates a deterministic map UID from a seed. Until the user's reference map arrives
    (task 1.1), the template is a TMNF 2.11.25 Stadium map from GBX.NET's own test files.
31. **Header XML is edited, not regenerated** — the map browser reads a small XML summary
    stored in the file. GBX.NET 2.4.5's `CreateHeaderXml` produces malformed XML for TMF
    (`mood="Daytype="Race"`), so we update uid/name/author/times in the template's XML
    instead. The `price` (coppers) value stays the template's until we know block prices.
32. **Stadium ground height is y = 1** — in the sample map every ground road block sits at
    y = 1 with the ground flag set (y = 0 holds only water "pool" blocks). The demo track
    uses y = 1 and `IsGround = true`.

## Session 4b — reference map and first in-game test (2026-09-24)

33. **Facts from the user's reference map** (`testdata/reference-stadium.Challenge.Gbx`,
    TMNF 2.11.25, all blocks on the ground, y = 1, ground flag set):

    | Block | Coord | Dir | Variant / sub |
    |---|---|---|---|
    | `StadiumRoadMainStartLine` | 19,1,16 | North | 0 / 0 |
    | `StadiumRoadMain` (straight) | 19,1,17 | North | 3 / 3 |
    | `StadiumRoadMain` (straight) | 19,1,18 | North | 3 / 2 |
    | `StadiumRoadMainGTCurve2` | 18,1,19 | East | 0 / 0 |
    | `StadiumRoadMainCheckpoint` | 17,1,20 | East | 0 / 0 |
    | `StadiumRoadMainFinishLine` | 16,1,20 | East | 0 / 0 |

    - **North drives towards +Z**: the start faces North and the road continues at z+1.
    - **The game uses the stored road variant** — our first demo wrote variant 0 and the
      user saw separate single pieces instead of a connected road. Straight road is
      variant 3; the demo uses sub-variant 3 (the straight right after the start). What
      the sub-variant means (3 vs 2) is still unknown.
    - `StadiumRoadMainGTCurve2` is a 2 × 2 curve; its coord (18,19) is the smallest x/z of
      its footprint (entry at 19,19 from the straight, exit at 18,20 towards −X). Footprint
      and clips must still be confirmed from BlockInfo data (task 3.2).
    - The reference map replaces the interim GBX.NET test map as Stadium template (its
      license was unclear).
34. **In-game test 1 (demo with variant-0 roads):** map is listed with the right name, has
    no password, placement and start direction are correct, map can be validated; roads
    showed as separate single pieces (fixed by decision 33).

## Session 4c — in-game test 2, README (2026-09-24)

35. **Straight road sub-variants follow the editor's choice** — the user rebuilt the demo
    by hand (`testdata/reference-stadium-straight.Challenge.Gbx`: start, 3 ×
    `StadiumRoadMain`, finish along +Z). The editor stored variant 3 for all straights,
    sub-variant **2** for the pieces next to the start/finish and **0** for the one between
    two roads. Our demo (sub-variant 3 everywhere) drove fine but its road textures looked
    slightly odd, so the demo now copies the editor's values and a test checks it equals
    the hand-built map. Still unexplained: the curve map has sub-variant 3 next to the
    start. Sub-variants for other neighbours (curves, checkpoints) must come from
    reference maps or BlockInfo data, not guesses.
36. **Coppers (map price) are not recalculated yet** — coppers are TMNF's in-game
    currency; a map's price is the sum of its blocks' costs and is stored in the map
    (header `Cost` + `price` in the header XML). Ours keeps the template's value (the demo
    showed 618 C from the old template while the user's own map showed 329 C). It doesn't
    affect driving or validation. We don't know per-block costs, so we don't invent them:
    they should come with the BlockInfo data (task 3.2) and the builder then sums them
    (task 3.6). Source: tmnf.miraheze.org/wiki/Coppers.
37. **LICENSE is the verbatim GPL-3.0 text** taken from Ubuntu's
    `/usr/share/common-licenses/GPL-3` (gnu.org is blocked in the cloud container).

## Session 5 — Phase 2: track spec format (2026-09-24)

38. **East = −X** — the user confirmed the reference map's GT curve is a right turn. The
    car drives North (+Z) into it and leaves towards −X, and the blocks after it are
    stored as "East", so the game's East is −X (North = +Z, decision 33).
39. **Every spec piece stores its grid position and rotation** (as the game stores the
    block) instead of being placed purely by chaining — user's choice: explicit positions
    allow elevated/floating pieces and gaps, are easy to debug and to write for an AI agent.
    The redundancy is intended: the connector check (task 4.3) verifies that consecutive
    pieces really connect. There is no separate or default start position; the first
    piece's position is the start (user: "too important" to leave to a default).
40. **Left/right is not a spec field or parameter** — with position + rotation stored, the
    turn direction already follows from placement (which end touches the previous piece),
    exactly like in the game, so a separate setting could only contradict it. A mirrored
    shape that is its own game block is a separate catalog id.
41. **Spec reading is strict; `name` is an optional spec field** — unknown/duplicate
    fields, nulls, decimals and bad directions are errors (user agreed), since silently
    ignoring a typo builds a different track than intended. The map name lives in the
    spec because the spec should describe the whole map on its own (user left it to us).
42. **Spec JSON is read and written by hand-written code on `JsonDocument` /
    `Utf8JsonWriter`, not System.Text.Json serialization** — strictness (unknown and
    duplicate fields, no decimals), error paths as JSON Pointers and the exact output
    layout (field order, sorted params, `\n`, final newline) are explicit and tested
    instead of depending on serializer settings.

## Session 6 — Phase 3: catalog format (2026-09-24)

43. **One catalog file per environment, named by the environment id**
    (`data/catalog/Stadium.json`), like the map templates — the spec's `environment`
    picks the file, and no code needs to know which environments exist.
44. **Blocks have our own ids (`road-straight`) plus the game name as a separate
    field** — user agreed: readable for people and an AI agent, and the same id can name
    the matching block in another environment.
45. **Connectors have a *type* (from a per-catalog list), not a "surface"** — the user
    explained the game has several kinds of road ends that can't be joined (yellow =
    road, blue = tilted road, red/white/black = dirt road, …), and transition blocks
    join two kinds. A type id per kind captures that; which ids exist comes from the game
    data (task 3.2). Grip per surface is physics data (task 7.1).
46. **The generator uses blocks with unconfirmed data too** — user: in-game tests are the
    only real way to find issues. `unconfirmed` stays in the catalog as information.
47. **Checkpoints connect both ways but have an intended orientation**
    (`intendedEntry`), and blocks can be limited to the ground or the air (`placement`)
    — user: checkpoints work both ways with small visual differences; the checkpoint
    without road only works on the ground, the airship only in the air, scenery goes on
    the ground. The validator enforces `placement`; `intendedEntry` only guides the
    generator.
48. **Block data is extracted by our own `extract-blocks` command using GBX.NET.PAK**
    (2.4.4, MIT; its dependencies GBX.NET.Crypto, NativeSharpLz4 and NativeSharpZlib are
    MIT too) — GBX.NET.PAK opens TMNF paks with the keys from the game's `packlist.dat`
    (`PakList`), and GBX.NET reads BlockInfo files with the facts we need: name
    (`Ident`), copper price, waypoint type (start/finish/checkpoint), ground and air
    cells (`RelativeOffset`) with their clips (connectors) and surface. BlockInfo files
    are found by the class id in the pak's file list, not by file name (file names may be
    hashed). The dump keeps everything raw (every side's clip list, clip id and clip
    file) and records failures instead of stopping, because Claude can't run it against
    the game: one run by the user must tell us as much as possible. It lives in the CLI
    so the user can run it with the tools they already have.
49. **What the game's BlockInfo data says (Stadium.pak from the user's TMNF install,
    `data/raw/tmnf-blocks.json`)** — 308 blocks, read with no errors.
    - Each cell ("unit") has an offset from the block's stored coordinate and a list of
      4 clip slots in the order **North, East, South, West** in the block's own
      (North-facing) frame. Confirmed with both reference maps: the start's only road
      clip is North, the finish's South, the checkpoint's North + South, and
      `StadiumRoadMainGTCurve2` has cells (0,0,0), (1,0,0), (0,0,1), (1,0,1) with road
      clips East on (0,0,0) and North on (1,0,1). That is exactly the rotation and
      anchor rule in the catalog format, so it is no longer an assumption.
    - Clip slots hold a clip file, e.g. `StadiumRoadMainClip`. The road-end kinds the
      user described are these clip names: `StadiumRoadMainClip` (regular road),
      `StadiumRoadTiltClipLeft/Right` (tilted), `StadiumRoadDirtClip`,
      `StadiumRoadDirtHighClip`, `StadiumRoadDirtHillTiltClipLeft/Right`,
      `StadiumTubeRoadClip`. So a catalog connector type = the clip name.
    - Blocks have a list of ground cells and a list of air cells. Blocks with only ground
      cells (castles, trees, `StadiumGrassCheckpoint`) are ground-only, blocks with only
      air cells (`StadiumAirship`) air-only — matching what the user said. That is
      where `placement` comes from.
    - Waypoint types give start (`StadiumRoadMainStartLine`), finish
      (`StadiumRoadMainFinishLine`), a start/finish line and 15 checkpoints.
    - The copper price in the files is 100 for nearly every block, which doesn't match
      the prices the game shows (open question 5), so it isn't used yet.
    - The dump has no variant data, so sub-variants stay open (open question 2).
50. **First Stadium catalog (`data/catalog/Stadium.json`, task 3.4)** — only blocks whose
    shape is in the game data *and* whose use we know: start, finish, checkpoint, straight,
    GT curve 2, and (marked unconfirmed) slope base and slope straight.
    - **Straight road = `StadiumRoadMain` with variant 3.** In the game data this block
      has road clips on all 4 sides: it is the editor's "smart" road that becomes a
      straight, corner or crossing depending on its neighbours, which the variant number
      stores. We only know the straight's variant (decision 33), so the catalog exposes
      just that, with North/South connectors. Other variants need reference maps.
    - Connector type = clip name (`StadiumRoadMainClip`, decision 49).
    - Start, finish and checkpoint include their upper cell (the gate), so the overlap
      check (task 4.5) sees it.
    - Checkpoint `intendedEntry` = South, unconfirmed (open question 6).
    - Ids are the same as the placeholders in the reference spec, so specs don't change.
51. **The builder copies positions from the spec and only fills in the rest; `build
    <spec>` works before the validator exists** — pieces already carry the game's
    coordinate and rotation (decision 39), so the builder looks up game name and variant,
    sets the ground flag when `y` = the catalog's `groundY`, and picks sub-variants. It
    doesn't check that pieces connect (task 4.3). Until Phase 4, `build <spec>` builds any
    readable spec so the user can test hand-written and test specs in-game; once the
    validator exists, `build` must run it first and refuse invalid specs (decision 5).
    - **Sub-variant rule (a heuristic, open question 2):** blocks with a variant get
      sub-variant 0 when the same block is before and after them in the spec, else 2;
      other blocks 0. It reproduces the user's hand-built straight exactly and the curve
      map except for the straight right after the start (editor: 3). Sub-variants only
      change textures slightly (decision 35).
    - **Map UID** = a hash (FNV-1a) of the spec's stable JSON, so the same spec gives the
      same map and different specs don't share a UID.
52. **Connectors have an `incline` (flat / up / down, seen driving out)** — a change to
    the reviewed catalog format, made after the user described the 7 slope blocks in the
    editor: flat and sloped road ends use the same clip (`StadiumRoadMainClip`), so the
    connector type can't tell them apart, and joining a sloped end to a flat one is
    "bumpy, but it does work". The field is optional (default flat), so existing entries
    didn't change. The validator (task 4.3) will treat a mismatch as an error (decision 9).
    Matching of the user's descriptions (in UI order) to game blocks, by the shape in the
    game data: #1 steep S = `SlopeBase2` (climbs 2 levels), #2 half-height S =
    `SlopeBase` (1 level), #3 straight slope = `SlopeStraight`, #4 long, flat → sloped =
    `BiSlopeStart` (2 blocks long), #5 long, sloped → flat = `BiSlopeEnd` (air only), #6
    crest = `SlopeUTop` (air only, both ends at one height), #7 valley = `SlopeUBottom`
    (dips a level below its ends). Slope variants are assumed 0 like all other non-road
    blocks (marked unconfirmed until the in-game test).

## Session 6b — slopes in-game test (2026-09-24)

53. **An incline mismatch is a warning, not an error** (replaces the last part of
    decision 52) — user: joining e.g. a u valley right after the long slope start makes
    the ride worse but connects fine, and some real maps do it on purpose. The validator
    reports it as a driving-quality warning; generators may still prefer matching
    inclines.
54. **Test maps sent to the user are always named `demo.Challenge.Gbx`** — user's
    request, so each new test map replaces the previous one in their tracks folder.
55. **Slopes test passed in-game:** every slope block behaves as described, joints are
    smooth, and road floating without pillars is fine. Slope variant 0 is confirmed.

## Session 6c — Phase 4: validator (2026-09-24)

56. **Validation result = errors + warnings; `validate` always answers in JSON** —
    errors block building, warnings (e.g. an incline mismatch, decision 53) don't. A
    spec that can't be read or names an unknown environment/block is reported as a
    validation error in the same JSON instead of a plain message, so an AI agent gets
    one format for every problem. Only a broken catalog or an unreadable file (not the
    spec's fault) is a plain error (exit code 3). `build` now runs the validator first
    and refuses invalid specs (exit code 4), closing the gap left in decision 51.
57. **Exactly one finish, and it is the last piece** — the plan said "≥ 1 finish", but a
    spec is one line from start to finish (docs/spec-format.md), and a finish block
    earlier in that line would end the race there, leaving the rest of the track
    undriven. So a finish anywhere but last is an error (`track.finish-early`).

## Session 6d — Phase 5: random generator (2026-09-24)

58. **Our own random number generator (xoshiro256**, seeded with SplitMix64), not
    `System.Random`** — .NET documents that a seeded `Random` may give different numbers
    in other .NET versions, which would silently change every seed's track. xoshiro256**
    is a small, well-known public-domain algorithm with only integer math, so it is the
    same everywhere; a test pins its first outputs. Integers in a range use rejection
    sampling (no modulo bias).
59. **Random walk with backtracking; the generator only makes tracks the validator
    accepts without warnings** — each step lists every way to attach every middle block
    (normal or checkpoint) to the current road end, in random order (blocks shuffled,
    then their placements), and takes the first that fits the map, the ground/air rule
    and free cells, with matching connector type **and incline** (so no rough joints,
    decision 53). Stuck → undo and try the next option; a start spot gets a budget of
    20 000 placements, then the next random start spot is tried (50 spots). Length =
    number of pieces including start and finish. The finished spec is run through the
    full validator as a safety net; a rejection would be a generator bug. Map name
    "Random <seed>". Generator version 0.1.0.

## Session 6e — random tracks in-game test (2026-09-24)

60. **Checkpoints must be driven the intended way: the generator enforces it, the
    validator warns** — in the first random tracks, the one checkpoint entered from its
    local South end looked right and all four entered from the North end looked
    backwards (they still worked). That confirms `intendedEntry` = South (open question
    6) and shows a hint isn't enough: the generator now only enters a block with an
    `intendedEntry` through that connector (version 0.2.0, since seeds change), and the
    validator reports a backwards one as warning `track.orientation` (a warning, not an
    error, because the map still works; decision 53's reasoning).

## Session 7 — Phase 6: prefab format (2026-09-24)

61. **Prefabs are only for arrangements that road ends can't guarantee** — user: start,
    finish and checkpoints are single blocks and shouldn't be prefabs; prefabs are for
    things like a loop (2 halves touching at the top with no road end there) and
    wallrides (quarter pipe + wallride blocks, slotted together without road ends). So
    everything that joins through road ends (straights of any length, curves, slopes)
    stays a plain catalog block that the generator chains itself; a prefab is a
    multi-block arrangement copied from a map built in the game. Consequences: blocks
    inside a prefab don't have to join by road ends, and the prefab declares its own 2
    road ends (entry, exit) instead of deriving them. A prefab has a fixed driving
    direction (a loop has a right way round) unless both its ends are `both`.
    Checkpoints stay single pieces too, so the checkpoint rules keep working per piece.
62. **A prefab never hides its blocks** — user: physics must be able to look at every
    block. A prefab is one piece for placing and connecting (so the generator can't
    place half a loop), but the track is expanded into one list of blocks in driving
    order, with piece and block index, before the checks, physics and builder use it.
63. **Prefab arrangements come from reference maps built by the user** — stunt blocks
    follow rules only the user knows, and misaligned loop halves would only show
    in-game; so each prefab's block positions are read from a hand-built map, never
    worked out by Claude. The prefab file starts empty.

## Session 7b — loop prefab (2026-09-24)

64. **One `loop` prefab with a `side` parameter (left/right)** — from the user's loop map
    (`testdata/reference-stadium-loops.Challenge.Gbx`): a loop is two `StadiumLoopLeft`
    (or two `StadiumLoopRight`) blocks, the second turned around, each with one road end.
    Entered from the South, it comes out facing North, 4 cells to the left (+X) or right
    (−X) and 2 cells back. Unlike a curve, a loop can't be turned into the other side by
    entering it from its other end (it has a right way round), so the side is a
    parameter. The halves are catalog blocks (`road-loop-left-half`, …) so the prefab
    can use them, but the generator never places a block with a single road end on its
    own (it could never leave it).

## Session 7c — wallride prefab (2026-09-24)

65. **Catalog blocks may have no road ends; the wallride is one prefab derived from the
    user's example** — stunt blocks (quarter pipes, walls) have no road ends, so the
    catalog now allows an empty `connectors` list (a reviewed format change the prefab
    doc announced). The generator never places a block with fewer than 2 road ends on
    its own; such blocks are only used inside prefabs.
    The user's wallride (`testdata/reference-stadium-wallride.Challenge.Gbx`) is a U-turn:
    road → `StadiumPlatformToRoad2` → a row of platform quarter pipes on the left of the
    lane → 2 curved walls (`StadiumPlatformGTCurve2Wall4`) on top of the quarter pipes,
    at their top level → quarter pipes on the other side → `…ToRoad2Mirror` → road, next
    to the entry lane. The user asked not to copy it 1:1 but to vary the wall piece, the
    number of quarter pipes and the turn (90° or 180°; 270° is rare). So the `wallride`
    prefab has `height` (1/2/4: the curved walls with the same footprint), `run` (2–5
    quarter pipes) and `turn` (90/180), written out by `scripts/wallride-prefab.py`.
    Its exit half is the entry half mirrored: for 180° across the middle between the two
    lanes (reproduces the user's map exactly, a test checks it), for 90° across the
    diagonal of the first wall piece (derived by Claude, marked unconfirmed). Because the
    halves mirror each other, driving the prefab the other way is the mirrored wallride
    (matches the user's first map, where `…Mirror` had the quarter pipes on the right),
    so both ends are `both` and one prefab gives left and right turns.

## Session 7d — wallride test (2026-09-24)

66. **The wallride prefab is the user's four fixed layouts, copied exactly; no derived
    variants** (replaces the parameters and the mirroring of decision 65) — in-game, the
    generated wallrides were too slow (expected, no physics yet) and their exits (wall →
    quarter pipes) were misaligned; the user fixed the map by hand
    (`testdata/reference-stadium-wallrides-fixed.Challenge.Gbx`): straight walls
    (`StadiumPlatformWall2/4`) on top of the quarter pipes next to the curved walls, one
    U-turn's curved walls raised by a level, and the 1-high curved wall stacked 3 times
    (user: "too thin to be rideable on its own; only as an extension of a wall, or 2–3×").
    Those fixes follow no rule Claude can verify, and the user wants little effort spent
    on prefabs ("a side quest"). So `wallride` has `angle` (90/180) × `turn`
    (left/right) = exactly the 4 fixed layouts, each driven one way (entry `in`, exit
    `out`), as tested. A test checks every layout against the map block by block.
    More layouts only come from more hand-built maps. The map's turbo roulettes before
    the wallrides are speed, i.e. physics (Phase 7).
