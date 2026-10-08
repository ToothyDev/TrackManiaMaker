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

53. **An incline mismatch is a warning, not an error** (*replaced by decision 100*; replaces the last part of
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

## Session 8 — Phase 7: physics research, real maps (2026-09-24)

Phase 7 ran in parallel with Phase 6 (decisions 61–66); Phase 7's start at 70 so the two
branches didn't collide.

70. **Physics numbers are measured from replays, not taken from the web or the game's
    tuning file** (task 7.0) —
    - *Web:* still no published TMNF car numbers. Search snippets only repeat the speed
      cap (1000 km/h); the TM wikis (tmnf.miraheze.org, trackmania.fandom.com) and
      tmnf.exchange are blocked by the cloud container's network policy.
    - *Game files:* TMNF keeps the car's physics in a tuning file (class
      `CSceneVehicleCarTuning`). GBX.NET knows only its name (it reads ManiaPlanet's
      successor, `CPlugVehicleCarPhyTuning`), so it can't be read; and its parameters
      would only help together with a full copy of the game's physics code.
    - *Replays:* a TMNF replay stores the car's position, velocity and gas/brake/steer
      input 10 times a second, plus the map it was driven on. GBX.NET reads these
      samples; they are zlib-compressed, and we plug in .NET's own zlib instead of the
      GBX.NET.ZLib package, whose zlib code (DotNetZip) is Ms-PL, which can't be mixed
      with GPL-3.0. `analyze-replay` measures gravity, flat-road acceleration and braking
      from the samples automatically. The game autosaves the player's best replay of
      every map they finish, and the user can drive test maps we make, so measured data
      is easy to get without TMInterface.
71. **First measured numbers** (from the TMNF replay "CGameCtnReplayRecord TMF 001" in
    GBX.NET's repository, `Tests/GBX.NET.Tests/Files/Gbx/CGameCtnReplayRecord/`: Stadium,
    8.73 s; used for measuring only and not committed, its license is unclear):
    - **Gravity in the air ≈ 24 m/s², 2.5 × Earth's** (`analyze-replay`: 23.8 from 33
      samples; fitting the two free falls by hand: 24.4 each).
    - **Flat-road full throttle:** 15.8 m/s² up to 50 km/h, ≈ 15.5 up to 100 km/h
      (corrected for a slight downhill), ≈ 9.5 at 150–168 km/h (in a corner), ≈ 8–9 at
      177–199 km/h (on a climb, corrected by gravity × grade). No data above 200 km/h.
    - **Blocks are 32 m wide and 8 m high:** car positions / 32 fall in the right block
      columns, and the car climbs a slope at 0.24 m per m ≈ one level (8 m) per block
      (32 m).
    - **Crests launch the car:** at ~195 km/h it flew ~43 m over two crest blocks.
    - **A 1 × 1 corner was taken at 147–168 km/h** on a ~37 m radius (sideways
      acceleration ≈ 48 m/s²), using the road before and after it.
    - A road turbo added 73 km/h in 0.4 s (for later). No braking on the ground.
72. **Real maps become test cases via `import`** (task 7.0b) — the user's collection
    (167 certified maps) shows what drivable tracks look like, so the rules must accept
    them. The importer starts at the start block and follows road ends through catalog
    blocks (same game name and variant) to a finish; everything else (scenery, pillars,
    unused road) is dropped. A road that continues with an unknown block stops the import
    with the names of the unknown blocks there. Only "TrackMaster's 014" (by tutur,
    author time 22.92 s) imports fully today; we commit its spec (our block ids and
    positions), not the map file, which is someone else's work.
73. **Tight corner = `StadiumRoadMain` variant 2** (`road-corner`, road ends on its local
    North and East sides) — seen in two maps by different authors (TrackMaster's 014, 11
    times, and the replay's map), each time joining exactly those two neighbours; the game
    data has road clips on all 4 sides of this "smart" road block (decision 50). The
    editor stored sub-variant 0 for all of them; the builder's rule gives 2 (textures only,
    open question 2). Generator version 0.3.0 (the corner changes what seeds give).

## Session 8b — Phase 7: physics table, simulation, checks (2026-09-24)

74. **Physics table = one JSON file per environment with a source on every number**
    (`data/physics/Stadium.json`, [docs/physics-format.md](physics-format.md), task 7.1)
    — every value is `{value, source, ref, note}` with source `measured`, `derived`,
    `published`, `user` or `estimate`, and each point of the acceleration curve has its
    own source (low speeds are measured, high speeds guessed). Units are fixed by the
    format (m, s, m/s², speeds in km/h), not written in the file. Best estimates go in
    the values; caution goes in explicit `margins` (curves at 90 % of the grip limit,
    minimum speeds beaten by 10 %, 8 m of road after a landing), so a measurement can
    replace a value without double-counting caution. Strict reader like the catalog's.
    Not measured yet and so estimated: braking (15 m/s²), acceleration above 200 km/h,
    gate height, bump height.
75. **The car drives a racing line, not the road's centre line** — with the centre line,
    TrackMaster's 014 (a staircase of 1 × 1 corners with checkpoints between them) came
    out at 34 s against its 22.92 s author time, because drivers cut straight through such
    zigzags. The racing line is the centre line smoothed by a moving average (± 24 m, 4
    passes, ≈ a bell curve), then kept within 16 m (half a cell) of the centre.
    Clamping between passes was tried first: it makes the line trace the road's inner
    edge with 5–20 m radii, so it is done once, at the end. A curve's speed limit is
    √(grip × radius) with the radius measured on the racing line. With the measured grip
    (48 m/s²), smoothing 24 m is the value that fits both real data points: TrackMaster's
    014 takes 25.0 s at the grip limit (9 % slower than the author) and 27.0 s with the
    90 % margin, and a lone 1 × 1 corner is taken on a 31 m radius at 140 km/h (replay:
    ~37 m, 147–168 km/h). Heights and slopes come from the centre line: between two road
    ends the road follows a cubic curve set by their heights and slopes (the real block
    shapes are unknown; e.g. the crest then peaks 2 m above its ends).
76. **A "natural" run decides physics errors: full throttle, braking only for curves,
    never for crests** (tasks 7.2–7.5) — a careful driver can always brake enough on a
    plain road, so checking "can some driver make it" would never fail. What makes
    tracks bad in practice (the "holy rollercoaster" of task 5.4) is a crest or slope
    that launches the car, at the speed it naturally has there, into a curve or over a
    gate. So the simulation brakes as late as possible for curves (backward pass from the
    curve limits), goes full throttle otherwise, and lets the car fly wherever speed² ×
    the road's downward curvature exceeds gravity. In the air the car can't brake or
    steer; it flies straight on (no air drag, the longest flight) and keeps the part of
    its velocity along the road when it lands. Errors: `physics.landing` (flies over a
    curve or lands less than 8 m before one), `physics.gate-overflight` (passes a
    checkpoint or the finish more than 6 m above the road — flying through a gate low is
    fine, as the in-game-tested slopes track does at ~285 km/h), `physics.curve-speed`
    (arrives at a curve too fast after a flight; not repeated for a curve already named by
    a landing error), `physics.min-speed` (for loops later), `physics.stuck`. Flights
    lower than 0.5 m are bumps and ignored. There are no physics warnings. The run's time
    is the estimated driving time (`validate` prints it as `estimatedSeconds`,
    `simulate` prints the whole run). The physics checks run only when the geometry
    checks found no errors.
77. **The generator checks physics while it builds, and its length is driving time**
    (task 7.6, generator version 0.4.0) — after each block it simulates the track so far
    (ending at the new block's exit) and drops the block if the run breaks a physics rule;
    flights reaching past the end aren't judged until the track grows. Blocks are added
    until the simulated run takes the wanted time (`generate --time`, default 30 s,
    replacing `--length`), then the finish. Re-simulating the whole track at each step is
    simple and exact but grows with the square of the length: ~0.3 s for a 30 s track,
    ~2 s for 60 s. Generated tracks never fly into curves any more, but they are still
    hilly (about 7 of 13 blocks are slopes); how often slopes appear is a track-type
    choice (Phase 8). Known limit: the arcs use `Math.Sin`/`Cos`, whose last digit may
    differ between CPU types, which could in theory flip a borderline decision; `Sqrt`
    and the random numbers are exact everywhere (decision 58).
78. **Calibrated with the user's replays; braking and grip are speed curves** (task 7.7)
    — the user drove "TMMaker physics test" (keyboard) and sent 486 autosaved replays
    (321 Stadium). `analyze-replay` now also takes a folder and pools all its Stadium
    replays, ignores samples after the finish (the car isn't driven then), and measures
    cornering grip (speed × how fast the direction of travel turns, full steering, flat
    road; 90th percentile). What they show:
    - **Acceleration comes in gears, it doesn't fade out:** 15.8 m/s² up to 100 km/h, 10.9
      to 200, 7.0 to 400, 5.6 to at least 700 (each the median of hundreds of samples),
      with a short pause at each shift. The guess "0 at 330 km/h" was wrong.
    - **Braking is strong and grows with speed:** 34 m/s² at 60 km/h to 54 at 300 (clean
      run), ~60 at 500 (pooled). The guess was 15.
    - **Grip grows with speed (downforce):** 55 m/s² at 110 km/h, 75 at 260, 99 at 410,
      131 at 590. So `braking` and `cornerGrip` became curves like `acceleration` (a
      format change the user left to us); a curve's speed limit solves v² = grip(v) × r.
    - Gravity stays 24 (23.9 in the new clean run); the pooled 28 includes loops and
      wallrides where the road pushes the car around.
    - **The model now matches real runs:** TrackMaster's 014 simulates at 23.7 s (the
      user drove 23.64 s, the author 22.92 s), without refitting the racing line. On the
      calibration map the car flew ~247 m off the crest at 336 km/h; the model, which
      reaches the crest at 282 km/h, flies 167 m — scaled by speed² that is ~237 m.
    The user allowed committing maps from their collection; `testdata/maps/` holds
    TrackMaster's 014 and `testdata/replays/` the user's two runs, both read by tests.
79. **Phase 6 and 7 merged: physics sees a prefab as one piece; the generator skips
    hopeless options** (generator version 0.5.0) —
    - The physics check runs on the pieces as the validator places them, so a prefab
      piece is its outside shape (decision 62's expanded blocks aren't used yet). A piece
      whose exit isn't straight ahead or a quarter turn (a loop comes out beside where it
      went in, a wallride may turn back) gets a straight line between its road ends, at
      least one cell long, and counts as a hazard like a curve: no flight may pass over
      or land right before it. Minimum speeds for loops and wallrides (Phase 6 note:
      the user needed turbo roulettes before wallrides) still need measuring.
    - With the measured, higher speeds, crests throw the car 150–250 m, and the
      generator spent most of its time trying curves and gates that such a flight would
      pass over, each costing a full simulation (up to a minute for one track). Now,
      while the car is still in the air at the end of the track so far, only plain
      straight-on pieces are tried, and a start spot gets at most 1500 simulations before
      the next spot is tried. Simulating only the last few pieces was tried too; it let
      invalid tracks through, so every step still simulates the whole track. A 30 s
      track takes about a second, a 60 s one 2–9 s.

## Session 9 — Phase 8: track types (2026-09-26)

80. **A track type = a weight per part + an optional speed range, as data; the validator
    ignores it** (tasks 8.1, 8.2, generator version 0.6.0) —
    - **Weights** (whole numbers) order the parts the walk tries at each step: a weighted
      shuffle, drawing each place among the parts left in proportion to their weight.
      Integer weights keep it the same on every machine (decision 58). The walk still
      backtracks through every part with weight > 0, so weights change what tracks look
      like without making a type fail more often. Parts not listed get weight 0: a new
      catalog block must be added to a type on purpose, not show up in fullspeed tracks by
      accident. Start and finish aren't weighed.
    - **Speed range**, checked on the simulated run after each piece, like the physics
      rules: `maxSpeed` (tech: 250 km/h, the top speed of TrackMaster's 014, a real tech
      map) and `minSpeed` (fullspeed: 180 km/h, not dropping below it once reached,
      finish block excepted). Weights alone gave fullspeed tracks that were barely
      faster than tech ones (avg 155–227 vs 150–180 km/h), because big curves chained
      into U-turns and loops/wallrides (a sharp kink to physics, decision 79) force hard
      braking. With the floor: avg 250–290 km/h; generation takes up to ~30 s for some
      seeds (more options get simulated and dropped). 180 was as fast as 220 and quicker
      to generate.
    - **Not a validator rule:** a type is a style, and a tech-looking hand-made track
      shouldn't fail validation for being "not tech". AI mode can still ask for a type
      later via the generator.
    - Without `--type` the generator does exactly what 0.5.0 did (plain shuffle, same
      random numbers), so old seeds keep their tracks; the version still goes up
      because typed tracks are new output.
    - **Dirt** can't be defined yet: no dirt blocks (task 9.4), and "≥ 40 % dirt" needs a
      share rule, which weights can't guarantee (task 8.3).
81. **Prefabs can require how they are approached; the wallride needs 2 straight cells or a
    curve its own way** (generator version 0.7.0) — in-game, fullspeed seed 3 had two right
    curves straight into a left-turning wallride: "too little space to get up", barely
    drivable. The user: a curve isn't the problem as such; a curve turning the same way as
    the wallride "gently flings you outwards" up the quarter pipe and works. So the prefab
    format got an optional `approach` (`straightCells`, `curveParam`), a change to the
    prefab format made for this finding: going back from the prefab over straight pieces
    (slopes count), enough straight cells is fine; the first curve met must turn the way the
    `curveParam` parameter says (`turn` for the wallride); a curve the other way, another
    prefab or the start first is not. Checked by the validator (`track.approach`, an
    error: the track is barely drivable) and followed by the generator. It is geometry,
    not physics: the model can't see the quarter pipe yet. **2 cells is a guess** (the
    failing track had 0); the loop has no rule (no complaint so far). The failing track is
    kept as `testdata/specs/wallride-bad-approach.spec.json`; the in-game-tested
    `wallrides-test` still passes. Tracks without wallrides are unchanged.
82. **The wallride also needs 2 straight cells or a same-way curve after it; dynamic
    prefabs are planned** (generator version 0.8.0) — the retest (seed 12, a left curve
    into a left wallride) was drivable but clunky: the layout's quarter-pipe run-up is
    short, the wall a bit clunky, and the exit has too few quarter pipes to get down
    before a fairly tight right curve. The user: it depends on the wallride, but the best
    general rule after it is "a straight or a same-way curve". So prefabs got an optional
    `departure`, the same fields as `approach` (checked as `track.departure`, the finish
    ends it). The short quarter pipes are the fixed layouts' own; the user doesn't want new
    hand-built layouts but prefabs built by the generator from configurable parts (task
    10.1). Also fixed: an approach running into the start or a prefab was let through by
    the first version of decision 81's check (a wallride right after the start).

## Session 9 — Phase 9: every drivable block (2026-09-26)

The user sent their whole collection again (167 maps, 132 Stadium; 486 replays, 321
Stadium) and asked for every drivable block in the generator.

83. **Block facts come from a survey of real maps and replays** (`survey`, task 9.1,
    `data/raw/stadium-survey.json`) — the game data (decision 49) gives cells and clips but
    not how a block is driven. A replay stores the car 10 times a second *and* the map it
    was driven on, so matching the car's cell to the block covering it (or the cell below:
    the car rides on top of platforms) shows which blocks are really driven, and where the
    car crosses from one block into the next, the interpolated crossing gives the road
    surface's height and grade at that road end. The method reproduces all 7 slope inclines
    the user confirmed (decision 52) exactly, so it is used for the new blocks. The survey
    also counts how clips face each other in maps and, for "smart" road blocks, which sides
    each variant joins: variant 1 = dead end (North), 2 = corner (N+E), 3 = straight (N+S),
    4 = T (N+E+S), 5 = crossing, the same for plain, dirt, high dirt and platform road.
    The car's position is 1.36 m above the road (TMMakerTest replay on flat ground).
84. **Banked road ends come in Left and Right clips that join each other**
    (`connectorPairs` in the catalog, a format change) — in 355 distinct maps a Left clip
    faces a Right one 1413 times and never another Left; the same for the hillside dirt
    clips. Any other type still only fits itself.
85. **The random generator picks blocks weighted by how often cars drive into them**
    (catalog/prefab field `weight`, a format change; generator 0.6.0) — with ~160 blocks a
    uniform pick makes chaotic tracks. The weight is the square root of how often cars
    entered the block in the replays (a smart road's share by how often each variant is
    placed): the mix of real maps, with a chance for rare blocks. Weight 0 = never picked
    (blocks whose behaviour isn't modelled: bumps, ramps, wavy dirt). Loop 9 and wallride 17
    derived the same way from their entry blocks. Track types (Phase 8) will scale these.
86. **The importer searches instead of walking, and follows a replay when it has one** —
    with platform cells and crossings a road can go several ways, so the greedy walk is now
    a breadth-first search (fewest pieces) and a game block may have several catalog
    entries (tried in turn). The fewest pieces is often a shortcut the author never meant
    (start → crossing → finish), so `import --replay` follows the cells the car drove
    through (`ReplayRoute`, interpolated every 4 m) and each next piece must be entered
    where the car went next (up to 12 route cells later). 13 of the 321 Stadium replays
    import fully (the rest leave the block chain: wallrides, driving on grass or dirt
    terrain, stadium tubes); TrackMaster's 014 23.7 s simulated vs 23.6 driven, Nadeo's
    StadiumA3 20.7 vs 18.9, TMN B6 16.6 vs 15.9.
87. **The Stadium catalog is generated by `scripts/stadium-catalog.py`** (135 new blocks,
    161 in all) — hand-writing 135 entries would invite typos. The script keeps the 26
    hand-confirmed entries of earlier phases unchanged, and builds the rest from the game
    data (cells, clips, placement, checkpoints) and the survey (inclines from measured
    grades, ≥ 0.15 = sloped, 0.2 for banked ends, 0.1 for platform ends; the driving
    direction of turbos; checkpoints' intended entry = the end most cars came in by;
    weights). It stops with an error when a listed road end isn't backed by data. Blocks
    with 3+ road ends that can't be driven between every pair (Y junctions, the dirt
    bridge/cross) are split into one entry per driven pair, as the survey's passes show.
    Road ends without a clip — the flat top of the platform blocks — get our own connector
    type `platform-surface`, only where cars were measured crossing at the platform height.
    Not in the catalog yet (too little or odd data): `StadiumPlatformRoad`, platform slopes
    that start a level below their block (`PlatformSlope2Straight`, `PlatformBiSlope2End`),
    ring checkpoints, stunt/ramp platform blocks, terrain (grass, dirt, water).
88. **Each connector type has its own road surface height and slope grade** (physics table
    `surfaces`, a format change) — measured above the road end cell's floor: road 0,
    banked road 4.55 (the car drives half way up the bank), dirt −1.21, high dirt 6.09,
    hillside dirt 0.25, platform 6.68 (1.32 m below the next level); sloped platform ends
    are steeper (0.44) and dirt slopes 0.31. Without this a platform-to-road transition
    looked like an 8 m climb. Acceleration and grip on platforms measured the same as on
    road; dirt data is too thin for its own numbers (open question 15).
89. **Turbos and free wheel are physics data** — a turbo makes the car accelerate at a
    measured speed curve (≈ 64 m/s² below 100 km/h, 54 to 200, 39 to 400, 32 above; engine
    included, gravity apart) for a measured time by entry speed (1.0 s from standstill to
    0.5 s above 600 km/h), from ~350 clean runs; road, platform and sloped turbos measure
    the same, the roulette ≈ 10 % stronger (it is random in the game). Free wheel (user):
    the engine is off from that block until the next checkpoint, turbos still work;
    measured coasting loss 1.5 m/s² on flat road.
90. **Banked curves use a measured top speed instead of the grip formula** — the natural
    driver braked to 74 km/h for a banked corner the user's run took at ~140 (and so got
    stuck after a free wheel). Each banked curve's `maxSpeed` is the 90th percentile of the
    top speeds of runs through it; `maxSpeed` now replaces the grip formula as the physics
    format always said (the code had only let it lower the limit).
91. **Loops and wallrides have a measured minimum entry speed; a prefab uses its entry
    block's** (task 9.8, generator 0.7.0) — in the Phase 9 test map the car got stuck on
    a wallride entered slowly and missed a loop after braking for a turn, because the
    physics had no minimum speed for them. Measured over the 321 Stadium replays: every
    time the car entered a loop half (`StadiumLoopLeft/Right`) through its road end, and
    every time it entered `StadiumPlatformToRoad2(Mirror)` through its road end; "made it"
    = reached the top of the loop (8+ cells up), or climbed at least 24 m on a platform
    wall block (as high as our wallride prefab's walls) within 5 s. Value = the slowest
    run that made it: loop 312 km/h (79 runs; next 317, then 383), wallride 275 km/h
    (runs that climbed ≥ 24 m; one run at 240 only climbed 17 m). Nobody tried slower, so
    the real minimums may be lower — the safe side. **Loop replaced by the user's own
    test: 278 km/h** is the bare minimum ("barely stick to it", on a good line, which a
    track can't always guarantee). The table's 10 % `minSpeed` margin stays on top
    (loop 306, wallride 302 km/h) and covers the line. The value sits on catalog blocks (the table only
    knows catalog ids), and a prefab piece takes it from the block its entry road end is
    on (`PrefabVariant.ConnectorBlocks`), so a loop is judged on its first half. Safe for
    `platform-to-road2(-mirror)`: with one road end they are never a piece on their own.
    Consequence: far fewer tracks get a loop or wallride, since the car rarely reaches
    300+ km/h on a random track. After the merge with Phase 8 (decision 92), at 60 s:
    wallrides in 2 of 15 plain seeds and 4 of 10 fullspeed seeds, **loops in none**
    (task 9.11). The in-game test of `min-speed-test` (seed 27, two wallrides): "nothing
    I couldn't take for speed reasons".
92. **Phase 8 (track types) and Phase 9 (weights) merged: one weighted shuffle; a track
    type's weights replace the blocks' own** (generator 0.9.0) — both branches added a
    "how often is a part picked" rule: Phase 9 a `weight` per block/prefab from real-map
    usage (decision 85), Phase 8 a weight per part in each track type (decision 80). Now
    without `--type` the parts' own weights are used; with a type, only the type's (a part
    it doesn't list is never picked, as decision 80 wants). Weight 0 = never picked either
    way. Both used the same idea (draw each place among the parts left in proportion to
    weight, integers only), so decision 80's `WeightedShuffle` is kept for both; this
    changes the untyped tracks of the same seed (0.7.0 → 0.9.0), which the version marks.
    Decision 80's "without `--type` the generator does exactly what 0.5.0 did" no longer
    holds. The generator also keeps Phase 9's choice of the exit really used (multi-exit
    pieces) and Phase 8's track-type speed range. The track types only list the older
    plain-road blocks, so typed tracks don't use the Phase 9 blocks yet (task 8.4).
    Decisions of the Phase 9 branch were renumbered from 80–88 to 83–91 (Phase 8's 80–82
    were merged first); open questions 14/15 of Phase 9 became 15/16.
93. **Track types get surface rules; tech is road, fullspeed platform-first, dirt ≥ 50 %
    dirt** (tasks 8.3, 8.4) — the user: dirt tracks are at least 50 % dirt "in some way",
    no other type has drivable dirt; tech maps are road (nearly) only; full-speed maps
    drive mostly on the flat platform with very few road ↔ platform transitions.
    - Two optional type fields, both by catalog connector types (no surface is hardcoded):
      `minShare` (share of the *driven distance*, from the simulated run, on pieces with a
      road end of those types; a transition counts, being dirt "in some way") and
      `maxTransitions` (pieces that join those types to another type). `minShare` is
      checked as the track grows once it is a quarter of the wanted time long (checking
      from the first piece blocked a platform track, which must climb first) and on the
      finished track; `maxTransitions` before each piece is simulated (cheap).
    - Weights: dirt = the dirt blocks' real-use weights, transitions lowered (with their
      real weights the tracks hopped dirt ↔ road up to 16 times). Tech = the road family
      incl. diagonals and banked road. Fullspeed from what the user's 13 full-speed
      replays drive on (time per block): platform floor first (13.5 %), then platform
      slopes/turbos/checkpoints, big road curves; `maxTransitions` 2 on
      `platform-surface`. Junctions/crossings stay out of every type (task 9.10).
    - **No platform share for fullspeed:** "≥ 50 % platform" made every seed fail, even
      without the speed floor. The generator lays a one-cell chain: on the platform a
      turn is a 90° corner inside one cell, while in the game the platform is open ground
      you cross in wide curves (user). That needs wide platform areas (task 8.5).
      Without the share rule, fullspeed tracks touch the platform only briefly.

## Session 10 — task 8.5: platform areas (2026-09-26)

94. **The platform is laid as wide areas: a spec piece kind `area` with its own driving
    line** (task 8.5) — the user's 174 full-speed replays (> 50 % on platform blocks,
    median 425–605 km/h) drive on platform 2–4 cells wide (median 3) and turn as tightly
    as the grip curve allows (so no new physics numbers); a turn is a curved band, not a
    filled rectangle ([platform-areas.md](platform-areas.md)).
    - **Spec** (user: OK "if it lets the generator easily make tracks that are almost
      entirely platform and quarter pipes"): `area`, `width`, optional `shift`, `path` of
      `straight n` / `left n` / `right n` steps; a turn of size n has radius n − ½ cells, like
      the game's GT curves, so it ends in the middle of a cell side and any piece can join.
      The floor cells are *derived* from width + path (not listed in the spec): a spec can't
      hold cells and a line that disagree. Placed like a prefab (entered from the South,
      turned, smallest x/z at the stored position). Internally an area resolves to a prefab
      variant (shape + floor blocks + line), so connection, overlap, bounds, expansion and
      building work unchanged; the physics drives its line (flat) instead of a cell-to-cell line.
    - **Catalog `areas`**: the floor block, connector type, clearance and width weights are
      data (no "Stadium"/"circuit-base" in code). Clearance 1 for the platform: its road
      surface is 6.7 m up the cell, so a block in the cell above would sit on it (inferred,
      not tested in-game).
    - **Width**: weighted towards 3 with wider sections allowed (user): 2:20, 3:40, 4:16,
      5:10, 6:6, 7:3, 8:2. The odd extra cell goes to the inside of the first turn; `shift`
      exists because platforms often start along a map edge where a centred band doesn't fit.
    - **Line**: the validator judges the planned line only; drivers can cut across the width
      ("drivers will be smarter than the CPU anyway", user).
    - **Edges stay open** (no border walls): full-speed floors are raised in the replays
      (90 % of floor blocks not on the ground) and the user wants them in the air; walls
      are task 8.6.
    - **Generator** (0.10.0): only a type that weighs an area lays one. Each pick draws 6
      random layouts (width by weight; straight 2–6 cells, or a quarter turn — sometimes
      two — sized to the car's exit speed + 60 km/h without braking, plus 0–3 cells, with 0–2
      straight cells around it), each centred and pushed fully to either side. A straight
      area may follow a flight (the drop onto the platform).
    - **Fullspeed type**: `platform-area` 30 replaces `circuit-base` and the border pieces;
      `startHeight` 2 (new type field: start in the air, so the platform comes right after
      the start — from the ground the road had to climb first and the platform came last);
      `minShare` 65 % on `platform-surface` plus the `wallride` prefab (new `parts` field;
      user: "65 % platform, quarter pipes, wallrides, similar — just not too much road").
    - **Cost**: a fullspeed 30 s track takes 5–60 s to generate and 1 of 8 seeds found none
      (seed 2). A look-ahead that forbade leaving the platform while the share couldn't be
      reached any more made every seed fail (too pessimistic) and was dropped. Speed is
      task 11.1; tests generate each fullspeed seed once per run and use seeds 0, 1, 3.

## Session 11 — task 8.6: border walls (2026-09-26)

95. **Platform areas are ringed by the circuit border pieces, both sides, not at the ends**
    (task 8.6; user: "walls on either side, except when transitioning into a quarter pipe
    on that side etc"). First try: `StadiumPlatformWallBorder` (the most placed wall block in
    the user's maps). The user's in-game check: wrong kind of wall. They placed every
    border piece they meant beside the map (`StadiumCircuitBorder` Straight, CornerIn,
    CornerOut, DiagIn/Out, GTCurve2–4 In/Out).
    - **Where the pieces go** (measured in the user's maps, 3 × 3 neighbourhood in the
      piece's North frame): a `CircuitBorderStraight` has plain floor on its North side,
      void on its South, border pieces left and right. A `CornerIn` has the floor on its
      North and West sides. A `CornerOut` has border pieces North and East, and the floor
      only diagonally beyond its North-East corner. So the border is a **ring of cells
      outside the floor**, not the floor's own edge cells. Replays agree: flat-floor
      samples inside a straight piece lie almost only in its North fifth, and cars ride
      5–8 m up the rest (a banked wall two levels tall: the floor level plus the one
      above, which fits the area's clearance of 1). Replacing edge floor cells would have
      taken most of an edge cell away from the driving line, e.g. on 2-wide areas.
    - **Rule**: every cell touching the floor (sides or corners) gets the piece that fits:
      straight (floor on one side), inner corner (on two neighbouring sides), outer corner
      (only diagonally). Pieces face the floor. A cell the floor surrounds on three sides
      or two opposite ones (a one-cell notch) becomes floor, so every ring cell fits a
      piece. The row behind the entry and the row beyond the exit stay open, corners
      included, because the neighbouring pieces join there. The next piece may be another
      area with a wider row. Any future side connection (a quarter pipe off the edge,
      10.1) must leave its cells out the same way.
    - **Not used yet**: diagonal (DiagIn/Out) and GT curve borders, which would give smoother
      walls on turns than the stair steps of corners; `StadiumPlatformWallBorder`, which
      is dropped from the catalog.
    - **Data, not code**: the catalog area names its `border` pieces (new optional field
      `{straight, innerCorner, outerCorner}`; each one cell across, no taller than floor +
      clearance). `circuit-border-corner-out` is new in the catalog with weight 0 and no road
      ends (too few crossings measured). The ring is derived from the area like the floor,
      not listed in the spec. The spec format is unchanged, but the area's stored x/z is
      still the smallest x/z of *all* its cells, which now include the ring, so older area
      specs shift by one cell. Generator 0.11.0; `platform-area-test` regenerated
      (fullspeed seed 7: five areas).
    - **Cost**: the ring makes each area 2 cells wider, so fewer layouts fit. Fullspeed
      30 s: seeds 2, 3 and 6 of 0–8 find no track (before: only seed 2). Generation takes
      about 15–75 s (before 5–60 s). The fullspeed tests now use seeds 0, 1, 4. → 11.1.
    - **Physics unchanged**: the checked line stays on the floor. Where two areas of
      different widths meet, the wider row's overhang stays open (known limit).

96. **Area borders are chosen for the whole track at once** (task 8.6, user's in-game check of
    decision 95: "when the width of the sections change, there are areas left without any
    walls"). Each area still reserves the ring beside its sides (its shape), but the builder
    picks the pieces from the floor of *all* areas together (`AreaBorders.Place`), and also
    closes the rows beyond each area's two ends wherever those cells are free (not covered by
    any piece, the level above too, inside the map). So a 4-wide area going on into a 2-wide
    one gets its overhang closed, and the ring cells beside the narrower area's first row
    become inner corners. A notch the seam makes (floor on three sides or two opposite ones)
    becomes floor. The ring is decoration: the validator doesn't check it (the reserved ring
    is in the shapes; the end cells are only used when free), and the spec doesn't list it.

97. **Turbos on the platform are strips across a whole area** (user, in-game check: "a 4 wide
    area that goes into a 1 wide turbo and right back onto a 3 wide area … turbos should
    generally just be a strip of the same width as the area"). An area path's straight step
    may name a `floor` block (spec: `{"straight": 1, "floor": "circuit-turbo"}`): every cell
    of those rows, the band's full width, is that block, turned to the driving direction.
    - **Catalog**: the area lists its `strips` (one-cell normal blocks with flat road ends of the
      area's type on South and North). Stadium: `circuit-turbo` only; `platform-turbo` is the
      thin platform set and would look out of place in a `circuit-base` floor.
    - **Physics**: the area's variant carries `LineEffects` (index of the line point where the
      strip starts, block id); the driving line tags that point (`LinePoint.Effect`) and the
      simulation starts the block's turbo there, as it does on entering a turbo piece.
    - **Generator** (0.12.0): a type that lays an area no longer picks its strip blocks as
      one-cell pieces. Each drawn layout gets a strip with the chance strip weight ÷ area
      weight: in a straight area anywhere, after the turns otherwise (not right before one,
      cf. 9.9). Fullspeed: `circuit-turbo` 10 (was 3, one-cell), so about one area in three;
      `platform-turbo` 2 removed.
    - **Seeds**: fullspeed tests use 1, 12, 13 (quick; 2–7 and 14 find no 30 s track, 0 and 11
      pass the 65 % rule mostly through road wallrides). `platform-area-test` = fullspeed
      seed 1 (four areas, widths 2 → 3 → 6 → 2, a turbo strip in the 6-wide one).
    - **Not yet**: platform checkpoints and slopes are still one-cell pieces between areas
      (necks); checkpoints on the racing line inside areas are the next step (user's idea).

98. **Block coverage is data: `data/catalog/Stadium.coverage.json`** (task 9.14, user: "all
    blocks found in my map data must be either added or reasonably excluded (e.g.
    decoration)"). Every Stadium block the survey found in the user's maps is in the catalog,
    `excluded` with a reason, or `pending` with the task that adds it; a test fails on a block
    that is none of these, or two. Reasons: `decoration` (fabric, inflatables, sculptures,
    control towers/cameras/lights, airship, dirt dead-end props), `support` (circuit and tube
    pillars, vertical tubes), `terrain` (dirt/grass/water/pool ground and its clips/borders,
    the grass checkpoint and dirt-to-grass road: driving on terrain isn't modelled),
    `multilap` (the start-finish block; the tool makes point-to-point tracks). Each entry says
    how often the block is placed and driven in the user's data. Everything platform/circuit
    that is drivable is pending (9.13; ramps, bumps and ring checkpoints 9.5; tubes 9.15), not
    excluded: the user wants them added. A separate file keeps the catalog format unchanged.

99. **Slanted and banked platform blocks** (task 9.13, part 1; user, session 12: "the tilted
    and up/down varieties really shouldn't be any different to their regular versions apart
    from being slanted"; "banked needing new connection logic is fine").
    - **Up/down**: `circuit-turbo-down`, `platform-turbo-up/down`, `platform-checkpoint-up/down`
      have the road ends of the platform slope (`platform-surface`, 2 levels in one cell).
      `platform-turbo-up` is survey-backed like the rest; the others have too few measured
      crossings (0–11 per end), so they rest on the user's word (source `user`, decision 99)
      and name their inclines. `platform-checkpoint-up` was never driven in the replays: its
      way round (low South, entered there) is `platform-turbo-up`'s — confirmed in-game by
      the user.
    - **Banked platform** = a platform slope driven across (the survey: side-by-side
      `CircuitSlopeStraight` are crossed sideways 1589 times, and every banked turbo and
      checkpoint sits between such slopes). New connector types `platform-bank-left/right`
      (the high side left/right looking out through the end), paired so left meets right.
      The script derives the type from the block's high side (`bank` + `high` options) and
      checks it against the user's maps: every joint of known bank ends in the survey is left
      to right (0 of 1589 the other way). Entries: `circuit-bank-straight` (the slope, East/West
      ends), `circuit-turbo-left/right`, `platform-turbo-left/right`,
      `platform-checkpoint-left/right`, and four `circuit-slope-turn-low/high-west/east`
      (driven up or down the slope, then turning onto the bank: 74–176 passes each). A block
      used several ways gets its weight from the survey's passes between those ends only.
    - **Physics**: bank surface height 14.25 m above the bottom cell's floor (the bank runs
      6.68 → 22.68 m; mean of the measured side-end heights, 634 crossings); driving along a
      bank is flat. Turbos: strength 1 as all others (decision 89). The one-cell slope turns
      are modelled as 1 × 1 corners (slow, the safe side).
    - **Fullspeed** counts bank ends as platform (`minShare`, `maxTransitions`) but doesn't
      weigh the new blocks yet: laid one cell wide they would be necks like the slopes the
      user saw in the area demo (task 8.8 sloped/banked areas first).
    - **Generator 0.13.0**: a finish that makes the whole run shorter than the wanted time
      (it changes the racing line before it) is refused; the next finish is tried.
    - **In-game test** (user, `banked-platform-test`): the bank tilts the right way and the
      checkpoints (incl. `platform-checkpoint-up`) are the right way round. But flat platform
      straight onto the foot of a slope (or off its top onto flat) without
      `circuit-slope-start`/`-end` between is "quite bumpy and a no go". The generator never
      makes such joints (it matches inclines, decision 53); the hand-made test map now has the
      slope start/end pieces, and its test demands no incline warnings.

100. **An incline mismatch is an error** (replaces decision 53; user, session 12, after a
    hand-made test map joined flat platform straight onto a slope: "quite bumpy and a no
    go … the algorithm lacks the smartness of a human map maker, just forbid rough joins
    without transitions"). `geometry.incline` is now an error: a sloped road end must meet
    one sloped the same way, flat must meet flat; the slope start/end (transition) pieces go
    between. The generator already only made matching joints, so generated tracks don't
    change; all test tracks passed unchanged.


## Session 13 — task 8.8: sloped platform areas (2026-09-27)

101. **Platform slopes span the whole area, flat to flat, with sloped border walls** (task 8.8;
    user, in-game test of the area demo: slopes laid as one-cell lines between areas, no
    walls beside them; "the transitions (slope start/end) must span the whole area width
    too"; one transition piece into a wide area is "hardly drivable").
    - **Measured** in the user's maps (358 Stadium maps from `ToothyDev/TrackManiaMakerData`,
      3 × 3 neighbourhood of every block in its own frame): `CircuitSlopeStart`, `Straight`
      and `End` stand side by side at the same y, facing the same way (2005, 3448 and 890
      times), and in a row uphill start → straights (each 2 levels higher) → end.
      `CircuitBorderSlope{Start,Straight,End}{Left,Right}` stand beside the matching slope
      piece, at its y and facing the same way, Left on the left looking uphill (182/180,
      176/186, 63/72 times); the flat `CircuitBorderStraight` goes on behind the start
      border and beyond the end border (one level up). `CircuitBorderSlopeStraightTop/Bottom`
      line the high and low edge of a slope driven across (a bank) → task 8.9.
    - **Spec**: an area path's straight step of n ≥ 2 cells may say `"slope": "up"` or
      `"down"`: its rows are slope start, n − 2 slope straights, slope end across the band's
      whole width (downhill the same pieces turned round, in reverse order), so an area is
      always flat where it joins other pieces and every transition is as wide as the area.
      Stadium: n rows climb 2 × (n − 1) levels. A step has a strip floor or a slope, not both.
      The area's `y` stays the entry's level; after a slope the floor is higher or lower.
    - **Catalog**: area field `slope` names the start/straight/end pieces (checked: one cell
      across, South and North road ends of the area's type with the right inclines, North
      higher) and the six border pieces. The six `circuit-border-slope-*` blocks are new
      (weight 0, no road ends: decoration; removed from the coverage file's pending list).
    - **Layout**: slope rows and their borders are blocks of the area itself (always its
      own, like the ring beside its sides); the flat ring and the end rows lie at the level
      of the floor they touch; a slope's start and end rows count as flat floor at the level
      of their flat side, so the ring corners around them fit. Clearance above every slope
      and border cell.
    - **Physics**: the area's line carries knots (line point, level, incline) at every row
      boundary; heights follow a cubic between knots with the surface's slope grade at sloped
      ends, the same model as single slope blocks (decision 88).
    - **Generator 0.14.0**: a type that lays an area never picks the area's slope pieces as
      one-cell pieces (like strips, decision 97). A drawn layout gets a slope as often as the
      type weighs the three slope pieces against the area (fullspeed: 3 + 5 + 3 = 11 against
      30), up or down at random, 2–4 rows (2–6 levels): anywhere in a straight area, after
      the turns otherwise. Fullspeed drops `platform-slope-start` and `circuit-turbo-up`: as
      one-cell pieces they could only lead into single slope pieces.
    - **Seeds**: fullspeed 30 s, seeds 0–15: 10 find a track (4 with slopes), 0, 3, 5, 10, 13, 15
      don't; quick ones (7–20 s) are 2, 4, 6, 11. Tests use 2, 4, 6 and 11 (it has a slope).
    - **Banked areas** (a row of sideways slopes, decision 99) are split off as task 8.9: it
      needs its own measurements (how banks are entered from flat floor).

## Session 14 — task 7.8: climbing slopes (2026-09-27)

102. **Slopes pull the car along the road with 30 m/s², not free-fall gravity** (task 7.8;
    physics table field `slopeGravity`, optional, falls back to `gravity`). The user's
    in-game test of `sloped-area-test`: 143 → 105 km/h up a 2-wide platform slope of 10
    levels; the simulator (pull 24 × sine) said 138 → 169 km/h — full-throttle engine
    acceleration (10.9 m/s² at 100–200 km/h) beat 24 × sin(atan 0.5) = 10.7.
    - **Measured** from 486 replays (`ToothyDev/TrackManiaMakerData`, Stadium runs only):
      samples with full gas, no brake, no steering, on the ground (vertical acceleration
      fits the speed change along the slope, not a fall), on straight slope blocks; the
      pull = (flat acceleration at that speed − measured acceleration) / sine. Median 29.9
      over 712 samples; per block and direction 28.5–31.0 (road `SlopeStraight` up 30.1,
      down 28.5; `CircuitSlopeStraight` up 31.0; `PlatformSlope2Straight` up 29.6,
      down 29.3). The same filter on flat road gives 0 ± 0.1 against the acceleration
      table, so the extra pull is not an engine error. Up and down agree, so it acts like
      stronger gravity along the road.
    - **Check on whole climbs** (plain slope blocks, full gas, from 2 samples before the
      climb to 1 after): the model's speed at the top vs the real one, median error
      24: +4.7 km/h, 30: +1.2 km/h (86 road climbs); platform climbs (8): −0.1 km/h.
    - **Free-fall gravity stays 24** for flights and crests (the in-air measurements and
      the in-game flight tests back it).
    - The demo slope now simulates 138 → 114 km/h (lowest point) and 127 km/h after the
      flat top row. The in-game 105 is still lower: it may be steering on the 2-wide
      area, not full gas, or an extra loss at the concave bottom transition that the
      replays don't show clearly (samples there mix ground and air). A replay of that
      exact run would settle it.
    - **Consequences**: fullspeed tracks with climbs are slower, so fewer seeds find a 30 s
      track and generation takes longer (seeds 0–23: 12 find one within 5 min; test seeds
      now 0, 5 and 9, which has a sloped area; 8 is quick but too little of it is area). Untyped wallride test seed 10 → 4.
      `platform-area-test`'s first area comes right after a climb of 10 levels: 127 km/h
      now (the test's bound 150 → 120).

103. **Area floor must not run into a slope's side wall: `geometry.open-edge` is an error**
    (task 8.11; user's in-game test of `sloped-area-test`: at the joint into the first
    downward slope a wall was missing and you could drive off). Cause: the 2-wide area joined
    the 3-wide slope one cell off to the side (shift 1), so its outer floor cell ran straight
    into the end of the slope's border wall (`CircuitBorderSlopeEndLeft`), whose wall only
    lines its own slope row; behind it is nothing. The flat border ring can't close that cell:
    the slope wall already stands there (it is part of its area's shape).
    - **Rule**: no area floor block (flat floor or strip) on any of the four sides of a slope
      border block, at a level the wall covers (`AreaBorders.FloorBesideSlopeWalls`). Inside
      one area it can't happen (the rows before and after a slope are as wide as it), so it
      is always a seam between two pieces. Reported once per pair, on the later piece.
    - **Chosen over** building something there (no piece fits: the cell is the slope's wall)
      and over forcing a flat row between every slope and its area's ends (would have changed
      every sloped layout, the demo and the generator's seeds for all sloped tracks); the rule
      only rejects the broken joints.
    - **Generator 0.15.0** checks the same rule while placing (`Walk.OpenEdge`), so it never
      lays such a joint (it would otherwise hand the validator an invalid track).
    - **Seeds**: rejecting those joints changes some fullspeed draws. Fullspeed test seeds
      0, 5, 9 → 0, 9, 14 (of 0–15: 14, 9, 0 quickest at 43–63 s; 1, 5, 11 find no 30 s track
      within 5 minutes; 9 still has a sloped area).
    - **Demo fixed**: `sloped-area-test` piece 4 without the shift (x 15 → 14): the slope now
      lines up with the 2-wide area on the left, its extra cell on the right, where the ring's
      inner corner closes the step.

## Session 16 — task 8.7: checkpoints inside platform areas (2026-09-27)

104. **A platform checkpoint replaces the one area floor cell the driving line passes**
    (task 8.7; user: checkpoints should "basically just replace a regular platform piece and
    be in the ideal driving line"; before, `platform-checkpoint` was a one-cell neck between
    two areas, like the turbos before decision 97).
    - **Spec**: an area path step `{"straight": n, "checkpoint": "<block>"}` puts the gate on
      the step's first row, on the line's own cell; the rest of the row (and the step) stays
      floor. Not on a turn, not together with a strip floor or a slope.
    - **Why the line's own cell**: on a straight step the area's line runs down the middle
      of that cell, and the racing line never strays more than `lineOffset` (half a cell)
      from it, so in the model the car always passes through the gate cell. No new check.
    - **Catalog**: area field `checkpoints` (list), Stadium `platform-checkpoint` (the only
      flat platform checkpoint). A list, not one block, so a banked area (task 8.9) can list
      the banked gates (`platform-checkpoint-left/right`) later. The survey backs the
      neighbours: cars drove from `StadiumPlatformCheckpoint` straight into
      `StadiumCircuitBase` and back (its most driven neighbours on both road ends), and
      almost never across its sides.
    - **Shape**: the gate is 3 levels tall, so its cell's column in the area's shape goes up
      to the gate's top (more than the floor's clearance of 1).
    - **Physics**: the driving line keeps a list of gates (`DrivingLine.Gates`): checkpoint
      and finish pieces as before, plus an area's gate = the line's points in its cell. A
      flight over one is `physics.gate-overflight` on the area piece; passing it turns the
      engine back on after a free wheel, as a checkpoint piece does.
    - **Checks**: `track.checkpoint-unreachable` covers areas with a checkpoint; a gate cell
      counts as area floor for the open-edge rule (decision 103).
    - **Generator 0.16.0**: types that lay an area no longer place its checkpoints as one-cell
      pieces. A drawn layout gets a gate with the chance checkpoint weight ÷ area weight
      (fullspeed 4 ÷ 30): anywhere in a straight area, after the turns otherwise (like
      strips). An area with a gate isn't "plain straight road" (nothing is placed while the
      car is still in the air before it).
    - **Seeds**: the new draws make fullspeed generation quicker on the whole: of seeds
      0–15, 1, 2, 0, 5 find a 30 s track in 15–27 s; 3, 4, 6, 9, 13, 14 find none. Test seeds
      0, 9, 14 → **1, 2** (the only quick ones driving ≥ 30 % of the distance on areas;
      1 has two checkpoints inside areas); the sloped-area test uses seed 0.
    - **Demo**: `testdata/specs/area-checkpoint-test.spec.json` = `sloped-area-test` with its
      two checkpoint pieces moved into the areas before them (same cells, same 31.85 s).

## Session 17 — tasks 8.12 and 8.13: take-offs the physics didn't flag (2026-09-27)

105. **No take-off inside a platform area (`physics.area-takeoff`), and `platform-to-road`
    launches the car (block physics `launch`)** (tasks 8.12, 8.13; user's in-game tests of
    `sloped-area-test` — "driving straight onto the downward slope the car flies a long
    way" — and `area-checkpoint-test` — "`platform-to-road` always launches you").
    Measured with a throw-away C# program over the user's 486 replays (every pass over
    `StadiumCircuitSlopeEnd` and `StadiumPlatformToRoadMain`: speed and heading on entry,
    free fall = vertical acceleration below −15 m/s² for 2+ samples, flight length and height).
    - **8.12, what the replays show**: real full-speed maps go down a slope end mostly
      *sideways* (239 of 332 passes cross it 30–150° off its axis, at 400–600 km/h): along
      such a path the crest is bent far less (curvature × cos² of the angle), and the car
      hardly lifts (hops of 0.1–0.7 m). Taken straight on at 270–350 km/h it flies 94–141 m,
      3–11 m high (even on Nadeo's StadiumA1). So the user's observation holds.
    - **The model already saw the flight** (156 m, 21 m high at 359 km/h in the demo), but
      no rule judged a flight that lands on plain road. **New rule**: any flight (higher than
      the bump height) that takes off on an area piece is an error, `physics.area-takeoff`.
      Areas are the full-speed floor; the car stays on it in real maps. It also covers the
      crest at the top of a fast climb (real: a third of fast climbs hop 30 m there).
    - **Consequence**: straight down slopes in areas pass only when the car is slow at the
      top (the model's crest takes off from about 130 km/h), so full-speed tracks lay
      practically no down slopes until descending sideways exists. That part of 8.12 (a
      layout that takes the slope across while turning) is the banked/sideways layout of
      task 8.9, so it moved there.
    - **8.13, what the replays show**: from platform to road (the road end is 1.3 m above
      the platform surface) nearly every run at 250 km/h or more flies (the runs that don't
      end at the finish line right after the block); flight length grows with speed²:
      ~20 m at 200 km/h, ~50 m at 400, ~130 m at 550, 0.5–3 m high. Fitting
      length = 2 v² × grade / gravity per flight gives a **launch grade of 0.057** (median of
      91 flights; quartiles 0.034–0.068). Road to platform flies too, but short (12–36 m,
      a small drop; user: "typically not impactful"): no launch that way.
    - **Model**: physics block field `launch` (rise per metre). Leaving such a block through
      its upper road end (surface higher than where the car came in, `DrivingLine.LeavesHigher`)
      the car takes off at the road's grade + the launch grade, from the joint; the flight
      belongs to the launching block. Inside that block no crest flight is started: the
      model's smooth rise to the road (a cubic, steepest mid-block) would otherwise throw the
      car from mid-block at very high speed and skip the measured launch; left the other way
      (road to platform) the block's crest works as before. The existing rules then judge it: a curve or gate right
      after the block counts (the flight starts at that piece's entry). No rule of its own:
      real maps use the launch at speed all the time.
    - **Demos**: all three area demos (`platform-area-test`, `sloped-area-test`,
      `area-checkpoint-test`) end with `platform-to-road` into a GT curve at 340 km/h: the
      car now hops 43 m (0.6 m high) over the curve's start, `physics.landing`. The two
      sloped ones also get `physics.area-takeoff` on the down slope. They stay as they are
      (in-game-tested records); tests now expect exactly these errors.
    - **Generator 0.17.0**: it rejects both through the physics while placing, so the same
      seed can give a different track.
    - **Seeds**: fullspeed gets much harder: of seeds 0–11 (8 not tried) only 2 (15 s),
      5 (2 min, 20 % on areas) and 6 (6.5 min) find a 30 s track, the rest give up after
      ~6 min. Fullspeed tests now use seed 2 only; no quick seed has a sloped area, so the
      "seed 0 has a sloped area" check is gone (sloped layouts are tested on hand-made specs).
      11.1 (generation speed) moves first (user).
    - **Demo**: `testdata/specs/launch-test.spec.json` = fullspeed seed 2 (30.7 s): it
      leaves the platform at 464 km/h over `platform-to-road`, the model's launch flies
      79 m and lands on the road before a diagonal and a GT5 curve.
106. **Generation speed: same tracks, fullspeed 3–6× faster; fullspeed seeds fail on the
    share rule** (task 11.1, session 18). Measured with stopwatches in the generator (a sampling
    profiler over-reported GC), fullspeed seed 5 took 46.7 s: laying out candidate areas
    31 s (43,906 layouts, 0.7 ms each), physics 10 s (18k simulations), the rest < 1 s.
    - **Areas are only laid out where one can attach.** Each time the walk looks for the next
      piece it draws 6 area layouts × 3 shifts, even when the track ends on road where no area
      fits: 98 % of the layouts never became a candidate. Now the layouts are still *drawn*
      (the same random numbers, so the same tracks) but only laid out when a road end takes
      the area's connector type flat. Layouts are also cached per generation run (key: area,
      width, shift, path steps; the walk redraws the same shapes often).
    - **`AreaLayouts.Lay` itself** ~1.9× faster: the band marking skips samples that fall in
      the cell just marked, the border ring is built with loops instead of LINQ.
    - **Physics**: the grip formula (an iteration) is solved once per radius instead of per
      line point, block physics looked up once per piece, `PhysicsCurve.At` reads arrays
      (the record's equality is kept as before: by its points).
    - **No output change, no version bump**: every change is exact. Checked: 43,906 real
      layouts give identical results (hashed shape, blocks, line, ring); generated specs are
      byte-identical to the old code's (fullspeed, tech, dirt and untyped seeds). Seed 5
      46.7 → 8.5 s, seeds 6 / 8 150 / 132 → 26 s, seed 0 (finds none) 141 → 25 s; tech,
      dirt and untyped were already quick (0.6 → 0.5 s).
      What's left per simulation (building the racing line and the speed passes, ~0.2 µs
      per line point each) has no single hot spot; making it incremental (only the new
      piece) would change the numbers slightly and so the tracks — not done.
    - **Why fullspeed seeds fail** (seeds 0, 9, 13, counted per rejected candidate): ~90 %
      of rejections are the `minShare` rule (65 % on platform/wallride, checked once the run
      is a quarter of the wanted time). About half: the track hasn't reached the platform by
      7.5 s — the walk often opens with a big road curve (GT5 is 223 m) and at 7.5 s is
      mostly road; the depth-first search then spends its whole budget re-trying the last
      pieces before 7.5 s while the mistake was the first one or two. The other half: it
      left the platform (often straight away: on and off by two `platform-to-road`, both
      transitions used) and the road after it dilutes the share. Other rules are minor
      (min-speed ~6 %, the type's speed floor ~2 %, landing and curve speed under 1 % each).
      Giving each start spot fewer simulations and trying more spots (100 × 750 or
      300 × 250 instead of 1500 × 50) changes nothing: 6 of seeds 0–23 find a track either
      way. Raising that needs the search to aim for the platform (or a different share
      check), which changes which tracks come out → task 11.2, the user decides.
107. **Fullspeed search: onto the platform first, then stay on it (search order only)**
    (task 11.2, session 18; the user left the choice to Claude). While the run is shorter
    than half the wanted time, a type with a `minShare` on a surface it may only go onto and
    off a few times (`maxTransitions` on the same connector types: one stint must carry the
    share) tries some parts first: before the track reaches that surface, the parts that
    lead onto it; while on it, those that stay on it (every road end counted: areas). The
    rest follow in their usual weighted random order, so the search can still use anything;
    no rule changed, every track passes the same validator and the same 65 % share.
    Generator 0.18.0 (fullspeed seeds give other tracks; dirt, tech and untyped are
    byte-identical: dirt has no `maxTransitions`, and it already finds a track for every seed).
    - Measured on fullspeed seeds 0–23 (other options tried the same way):

      | Variant | Found | Notes |
      |---|---|---|
      | none (0.17.0) | 6 | road before the platform 1.6–7.1 s |
      | onto + stay, first half | **13** | chosen |
      | stay only | 7 | |
      | onto + stay, first third / 75 % | 10 / 10 | |
      | + a random road run of 0–4 s (0–2 s) first | 8 (8) | keeps varied road starts |

    - Track statistics, before → after (means; found tracks): platform/wallride share 68 → 69 %,
      distance on areas 42 → 50 %, areas per track 3.7 → 4.2, turns in areas 2.0 → 2.8,
      average speed 314 → 318 km/h, top speed 542 → 561 km/h, different pieces used
      11.8 → 12.6, stunts (loops/wallrides) 4.2 → 2.8, pieces 26.5 → 24.2.
    - **Trade-off:** the platform now always starts right after the start block (1.6 s of
      road; before 1.6–7.1 s, mean 5.4 s). Keeping a random road run first cost almost half
      the found tracks; the type description asks for a short road start anyway. If varied
      road starts matter more, that is the knob (a random lead before the preference).
    - Cost per found track (sum of the 24 seeds' times / tracks found): 95 s → 37 s. A seed
      that finds none still gives up after ~25 s. Fullspeed tests use seed 23 now (6 s,
      a checkpoint inside an area; seed 2's new track has one, takes 18 s).
108. **A launch is taken at full speed and must land with room; crest flights are braked
    for before takeoff; diagonals count like curves for landings; fullspeed leaves the
    platform last by launching into the finish** (task 8.14, session 19; user's replay of
    `launch-test`: braked hard before `platform-to-road`, landed in the 4x3 diagonal and hit
    its wall; in-game test of `platform-first-test`: "launched into orbit").
    - **What the replays show** (throw-away C# probe + Python over the user's 486 replays,
      as in decision 105): of 102 `platform-to-road` exits at 300 km/h or more, **none**
      braked in the 2 s before it, and none braked in the 2 s after landing; a third
      (32) go straight into the finish (fly into it or reach it within 0.2 s), most others
      land on straight road. In the air, holding throttle loses only 2.7–4 m/s² (horizontal),
      releasing it 27–38 m/s², braking ~31 m/s² — air control exists, but full-speed
      drivers keep the throttle (3,872 samples with gas vs. 94 without), so the model flies
      at full throttle and doesn't use it. Diagonals on the ground: 4x3 p90 top speed 480,
      p90 minimum 464 km/h; the model's own limit at a 4x3's bend is ~413 km/h (its
      entry bend reaching into the block before), close enough — the 268/288 km/h seen in
      the demos was the GT curve right after the diagonal, so **no diagonal change**.
    - **Why the model got it wrong**: it braked 650 → 465 km/h on the platform before the
      launch for the diagonal and curve behind it (assuming it could brake on the road
      under the flight), so the model's flight was short and landed "safely"; no real
      driver brakes there. And nothing judged a landing inside a diagonal, or a landing
      with too little road left to brake.
    - **Model changes** (`SpeedSimulation`):
      1. **No braking before or in a launching block** for what lies beyond it: the backward
         pass stops at the block (the next piece's bend smooths back into the block too,
         but the car is in the air there). If the car turns out too slow to fly there, the
         run is redone with normal braking (a slow `platform-to-road` is plain road).
      2. **Crest flights** (not launches) that reach road too fast: the run is redone with
         the driver unable to brake over the flight and the landing clearance, so they brake
         before the crest (up to 8 rounds). Launches don't get this (rule 1).
      3. **New rule `physics.landing-speed`**: a flight must not pass over road faster than
         it can be driven (no steering in the air), nor, after landing, reach road within
         the landing clearance faster than it can be driven or have too little road from
         there to brake down to what follows. The worst place is reported.
      4. **Diagonals count like curves** for `physics.landing` (a new per-piece flag,
         `DrivingLine.Shifts`: plain road that shifts sideways): no flying over one, no
         landing within the clearance before one — the user's wall hit.
    - **Tried and dropped**: letting the road just before a banked corner use the corner's
      measured top speed (the smoothed line starts the corner's bend early, giving 154 km/h
      on the slope before `tilt-corner-down-right` whose own limit is 375): right in
      principle, but it changes every banked corner (min-speed-test 60.4 → 55.7 s, a new
      flight) — its own task, **7.9**.
    - **Generator 0.19.0, fullspeed**: taken at full speed, most launches mid-track now fail;
      with the old type (maxTransitions 2) only 5 of seeds 0–23 found a track, all spending
      most of it on road. Following the user (full-speed maps end with platform-to-road
      into the finish): track type field **`maxTransitions.lastIntoFinish`** — the last
      allowed transition is followed by the finish right away; the generator makes it only
      once the run is within 1 s of the wanted time, and once the run is long enough while
      still on the platform it offers only transitions, then the finish. With `count` 2
      (platform all the way) no 30 s track was found: after 16–23 s the car is at
      700–800 km/h, a quarter turn needs ~9 cells, and the map runs out (the search also
      filled gigabytes of cached area layouts). **Fullspeed now has `count` 4** (onto the
      platform, off, on again, off into the finish), close to real maps (4–7 platform
      stretches per full-speed run in the replays). The user: draining speed on the platform
      (wallrides, quarter pipes, tight turnarounds) belongs to the prefab rework, task 10.1.
    - **Result** (seeds 0–23): 12 find a track (0.18.0: 13), cost per found track 79 s
      (0.18.0: 37 s), failing seeds give up after 45–80 s. All end with `platform-to-road` →
      finish at 410–780 km/h; mid-track launches land on straight road; areas are 53–89 %
      of the distance (mean ~75 %; 0.18.0: 50 %); top speeds 420–780 km/h. Tech, dirt and
      untyped still find a track for seeds 0–7.
    - **Demos**: `launch-test` and `platform-first-test` now fail at their launch
      (`physics.landing`, taken at 610 / 650 km/h); the three older area demos get one
      more `physics.landing` behind their failing launch. `min-speed-test` (in-game fine)
      stays valid: the driver brakes before its slope-end crest (60.4 → 63.0 s). New demo
      `launch-finish-test` = fullspeed seed 18 (30.8 s). Tests use seed 18 (and 9 for an
      area checkpoint); the wallride test moved from untyped seed 4 to 7.
    - **In-game (user, `launch-finish-test`)**: "it actually works" — the launch at ~400 km/h
      carries the car in one jump over the slopes, landing clean right on the turbo ("works
      super well"). Its replay: two jumps 0.4 s apart, as in the model — the hop off
      `platform-to-road` at 403 km/h (~75 m; model 49 m) lands at the foot of the slope up,
      whose crest then throws the car ~185 m onto the turbo (model 211 m); the
      launch into the finish feels good, if a bit dragged out. Both wallrides are impossible
      at the speed the car reaches them (340 / 308 km/h): a wallride needs a top entry speed
      too — prefab work, task 10.1.

## Session 20 — tasks 7.9 and 8.9 (2026-09-27)

109. **Plain road bending into a banked corner takes the corner's measured top speed** (task
    7.9; user, session 20: "should also be checked"). The racing line is smoothed, so a curve's
    bend starts on the piece before it; for banked corners (measured `maxSpeed`, decision 90)
    that piece got the flat grip formula instead: 141 / 155 km/h before the tilt corners of
    `min-speed-test` whose own limits are 305 / 375.
    - **Replays** (the user's 321 Stadium replays, every ground pass through a banked road
      corner or curve at > 150 km/h): the lowest speed on the block before is the corner's
      own lowest speed, median difference −13 to +4 km/h per type (12 types, 215 passes);
      9 of them braked there. So the flat formula was wrong there.
    - **Rule**: a point on a piece that is not a curve itself, where the racing line bends,
      takes the limit of the nearest curve point within the smoothing's reach
      (`lineSmoothing` × passes = 96 m) if that curve has a measured top speed; otherwise the
      grip formula as before (a flat curve's approach is flat road).
    - **Follow-on fix**: the driver who can't brake over a crest flight (decision 108) now
      also allows for the speed the drop adds (v² − 2 g × drop per point, backwards): with the
      faster approach, `min-speed-test`'s crest at piece 21 landed at 389 km/h before a corner
      of 375 and no amount of braking in the model fixed it. Conservative (the landing loss
      isn't counted).
    - **Consequences**: `min-speed-test` 63.0 → 56.3 s and one new error, a flight off the tilt
      transition at piece 72 (331 km/h, 127 m) over the GT5 behind it: tilt transitions throw
      most fast cars in the replays (2+ airborne samples in 60–70 % of passes at 250+ km/h),
      so it stays as a recorded model finding (the user drove it slower). Generator 0.20.0:
      tracks with banked corners change (the untyped wallride test moved to seed 2);
      fullspeed seeds have none and are unchanged.
110. **Banks are banked turns (a hairpin's end); slopes can be laid sideways; the physics
    reads slopes crossed at an angle** (task 8.9, session 20; user: transitions are "typically
    taken sideways to avoid big flights, and their length / gradualness depends on the speed",
    banks "are, but not always, driven sideways", driving up almost straight must stay possible).
    - **Measured** (throw-away C# dump of the user's 358 Stadium maps and 321 Stadium replays,
      Python per question; the data repo attached as in earlier sessions): platform slope fields
      (`CircuitSlopeStart/Straight/End` side by side, turbos and checkpoints on the bank counted
      in) are mostly crossed at 60–120° off their rise, i.e. sideways. A **bank** (138 fields at
      least 3 wide: a slope start row, then 1–4 straight rows) lies with its start row on flat
      floor (428 of the start rows' low sides), `CircuitBorderSlopeStraightTop` beyond its top row
      (431 cells, 2 levels above the slope straight, facing the same way), the slope's own side
      borders at the rows' ends (or open), the two cells beside the top wall's ends mostly empty;
      a start border's low end always meets a flat border piece (236 of 851), never floor. In
      full-speed runs the car enters a bank from its low side and leaves it there; **145 of 183
      fast passes turn on it** (median 36°, 90th percentile 85°, 150–440 m, the bank on the
      turn's outside); the 38 straight ones are short touches (median 45 m). So a bank is a
      banked turn, not a ride up and back.
    - **First try, dropped**: a bank beside a straight step, the line changing lanes up onto it
      and back. With the flat grip the lane change needs 25+ cells at full speed; no generated
      track got one, and real maps don't do it.
    - **Spec** (the spec format grows, as in 8.8): a turn step may say `"bank": r` (2–6): at the
      turn's end, the r rows up to the band's outer edge on its outside become a slope start
      and slope straights rising outwards, as wide as the flat floor next to them (and the row
      below) reaches — at a hairpin (two quarter turns the same way) the whole end — with the
      top wall beyond and the side borders at the rows' ends. The line is unchanged (the turn);
      it rides up the rows and back as it turns. The flat floor may not run into a side border,
      and the area's entry and exit may not lie on the bank.
      A straight step may lay its slope sideways: `"slope": "up"|"down", "side": "left"|"right",
      "rows": r`: after a one-cell shoulder the r rows run along the whole step, then another
      shoulder and a band as wide at the new level (2 × (r − 1) levels); the line changes lanes
      as a half cosine over the step. The shoulders exist because flat floor must not meet a
      slope side border (real maps: a flat border there; `geometry.open-edge`, decision 103).
    - **Catalog**: the slope's `border` gets an optional `top` (`circuit-border-slope-straight-top`,
      new, weight 0, off the coverage file's pending list). A type weighs it to say how often an
      area's turn is banked.
    - **Physics**: an area with banks or sideways slopes gives its line per point the row it
      is on (levels and slopes at its two edges, where the point lies across it, how fast the
      line moves across it). Height and grade come from the same cubic across a row as a slope
      block driven straight (decision 101), the grade times that rate; the road's curvature is
      the row's own times the rate² (a slope end crossed at 30° from along bends 4× less),
      and **0 on a slope straight** (a plane: the cubic's small bulge there, ±0.011/m straight
      on, would read as a crest for a fast car riding a bank; straight-on slopes keep the old
      knots). The curve of the line itself isn't counted as a crest (it is on a plane).
    - **Generator 0.21.0**: a drawn area turn is banked as often as the type weighs the top wall
      against the area (fullspeed 8 against 30), always as a hairpin (the second quarter turn the
      same way), (width − 1) / 2 + 2–3 rows so the line reaches into the slope straights. A drawn
      slope is laid sideways 3 times in 4 (2–3 rows, to either side), as long as a lane change
      the car takes without braking plus 0–5 cells; otherwise straight up or down as before.
    - **Result** (fullspeed seeds 0–23, 30 s, 3 at a time): 12 find a track (0.19.0: 12),
      6 of them with a banked hairpin (3–6 rows, at 200–610 km/h), none with a sideways slope
      (too long at full speed); cost per found track 179 s (0.19.0: 79 s), failing seeds give
      up after 90–150 s (layouts with hairpins are bigger to lay out and place). Tests use
      seed 11 (13 s: a banked hairpin and a checkpoint inside an area).
    - **What the model says about sideways descents**: crossing the slope end is still a crest.
      At ~290 km/h a 2-level sideways descent needs ~20 cells (12 cells: an 80 m, 3 m high hop);
      at full speed it would need 25+ cells, so full-speed tracks still hardly go down. Real maps
      descend while turning (the car already at the field's edge); the rectangle-of-rows model
      could do that for S-bends too (a later task).
    - **Not done**: banked turbos and checkpoints on a bank (`circuit-turbo-left/right`,
      `platform-checkpoint-left/right`), the slope's diagonal/corner borders real banks also use,
      `CircuitBorderSlopeStraightBottom`.
    - **Demo** `testdata/specs/banked-area-test.spec.json` (hand-made, 17.6 s): a sideways descent
      of 2 levels over 18 cells (138 → 402 km/h), a banked hairpin (3 rows) at 400–520 km/h,
      a launch into the finish.


## Session 21 — task 8.15 (2026-09-28)

111. **A bank carries a banked turbo or checkpoint on the line's cell at the turn's end** (task
    8.15; decision 104 put flat checkpoints on the line's floor cell, decision 110 made banks).
    - **Where**: the slope straight the line runs along just past the banked turn's end (the
      line's own row, u = 0 in the bank's frame, the cell after the turn's end). There the line
      runs along the row's middle (a hairpin's apex), so the racing line (never more than half a
      cell off the area's line) goes through the cell, driven along the bank as the blocks are
      (in the survey every banked turbo and checkpoint sits between side-by-side slopes, driven
      across them, decision 99). That row must be a slope straight (the banked blocks have the
      straight's shape; a slope start row is refused: "more rows reach further in").
      One cell, not a strip across the bank (the task's wording, like decision 104; decision 97's
      strips are flat turbos across the band).
    - **Spec**: a banked turn's `"floor"` (a bank turbo) or `"checkpoint"` (a bank checkpoint),
      not both. Reusing the two existing fields keeps the format small; on a turn without a bank
      both are still refused.
    - **Catalog**: the area slope's new optional `bank` group: `straight` = `circuit-bank-straight`
      (the slope straight driven across, same game block and orientation as the slope's
      `straight`, with its two bank ends), `turbos` = `circuit-turbo-left/right`, `checkpoints` =
      `platform-checkpoint-left/right`. The layout turns a banked block so that its two ends lie
      where the bank straight's lie with the same connector types (`platform-bank-left/right`,
      decision 99: the same tilt), the car entering through an end it may (a turbo's `in` end, a
      checkpoint's intended entry). No left/right rule in code: it follows from the catalog's
      connectors. Result (tested): a left hairpin's bank rises to the car's right → the `-left`
      blocks; a right hairpin → the `-right` ones. The other block is refused, naming the one that fits.
    - **Physics**: a turbo's effect where the line reaches its cell, a checkpoint's gate = the
      line's points in its cell (as decision 104). The banked blocks' surface is the slope
      straight's (the row's `LineRow` is unchanged).
    - **Generator 0.22.0**: a banked hairpin gets a banked turbo or checkpoint (only those that
      tilt the right way for the turn) as often as the type weighs them against the bank's top
      wall. Fullspeed: `circuit-turbo-left/right` 1, `platform-checkpoint-left/right` 1 against the
      top wall's 8 → a quarter of banked hairpins (one turbo and one checkpoint fit each turn).
      The survey backs the order of magnitude: 194 banked turbo and 107 banked checkpoint cells
      against 1154 top wall cells in the user's maps (26 %). The blocks are also taken off the
      one-cell pieces (like the area's other strips and checkpoints).
    - **Seeds** (fullspeed, 30 s, seeds 0–6 scanned, 3 at a time, then stopped): 0, 3, 4 find a
      track (34–283 s), 1, 2, 5, 6 give up after 280–360 s; seed 3 has a banked hairpin (no
      banked block on it: a quarter of banks get one), seed 0 a checkpoint inside an area. Tests
      use seed 3 (was 11, which no longer finds a track with the new draws) and 0 for the area
      checkpoint.
    - **Demo** `testdata/specs/bank-gate-test.spec.json` (hand-made, 18.8 s): one platform area,
      a left banked hairpin with `platform-checkpoint-left`, then a right banked hairpin with
      `circuit-turbo-right` (the turbo saves 0.19 s in the model), a launch into the finish.

112. **Measured: how real maps lay turbos on the platform and on banks** (user, session 21: "a
    single turbo or a strip across the bank? Real full-speed maps have a mix of both"; also check
    the flat areas' always-full-width strips of decision 97). Only measured and recorded here;
    the generator is unchanged (→ task 8.18).
    - **Method** (throw-away C# dump of the user's 359 Stadium maps, from map files and replays,
      each map once; Python): turbo cells joined into patches (edge neighbours; on a bank across
      the rows means one cell uphill and 2 levels up). A patch's *across* = cells across the
      driving direction, *along* = cells along it, *width* = the widest run of surface through it
      across (flat: `CircuitBase`, `CircuitTurbo`, `PlatformCheckpoint`; bank: slope straights and
      the banked turbos/checkpoints). "Fast" = a replay of the map with a median ≥ 250 km/h
      (128 maps). Surfaces 1 cell wide (necks, 423 patches in fast maps) have no choice and are left out.
    - **Flat, fast maps, surfaces ≥ 2 wide: 548 patches.** Full width 175 (32 %), **one cell across
      271 (49 %)**, partial 102 (19 %). By width: 2 wide 114 single / 118 full; 3 wide 89 single,
      32 two, 41 full; wider mostly single. Along the driving direction: 1 row 300 (55 %), 2–5 rows
      231, 6–9 rows 17. Maps mix: only 17 of 128 use full-width strips only, 28 single cells only.
      So decision 97's always-full-width, one-row strip is **not** what real maps do: it is one of
      three patterns (the user's hunch: a mix).
    - **Replays** (the user's fast runs over those patches): full-width strips are driven over in
      171 of 172 passes, partial ones 95 of 99, single cells only 149 of 254 (59 %) — the rest pass
      beside them. A single turbo is a target the driver has to aim for.
    - **Banks: only 30 patches on banks ≥ 2 rows (21 fast maps)**, plus 33 on 1-row banks. One cell
      across 20, all rows 9, partial 1; along the bank row 1 cell 14, 2–6 cells 16. Banked turbos
      sit on the bank's first (98 of 149 cells) or second (39) straight row from the bottom — where
      the 8.15 layout puts them. Replays: all-rows patches driven over 9 of 9, single-row ones only
      6 of 19. So 8.15's single cell is the most common real pattern, but a row of 2–6 along the
      bank is about as common, and all rows across happens too.


## Session 22 — task 8.16 (2026-09-28)

113. **A turn may slope: fast descents go down while turning, crossing the slope end almost along
    it** (task 8.16; decision 110 found a sideways descent on a straight step needs 20+ cells at
    speed; the user, session 21: the sideways descent of `banked-area-test` was "way too big" and
    the area "way too wide").
    - **Measured** (throw-away C# dump of the user's Stadium maps and replays, as in decision 112,
      Python per question): 177 complete slope fields (a slope start row, straights, a slope end
      row, side by side, flat to flat) in the maps, 127 of them 2 rows (2 levels), up to 10 rows;
      64 are not rectangles (staircase edges along the car's curve, closed with the slope's
      diagonal borders, which aren't in the catalog). Fast downhill passes (≥ 400 km/h) over them:
      16 cross the slope end (the crest going down) **sideways, 1–21° off along it, median 12°**,
      turning downhill with a radius of 15–110 cells (median ~41) while on the field, and stay on
      the floor (400–640 km/h); 7 cross it straight on, all of them jumps. Where the approach runs
      on beside the slope end row, the row's end there is closed by a flat border (an inner corner)
      at the upper level, not by the slope's side border.
    - **Why a turn**: a quarter turn starting along the rows moves sideways by R(1 − cos φ), so it
      crosses a row edge w cells beside its start at φ = acos(1 − w / R): 12° at w = ½, R ≈ 21 —
      what the fast runs do, inside a turn the track needs anyway. With the measured gravity
      (24 m/s², decision 71) a slope end crossed at 12° lifts the car only at roughly 650+ km/h
      (its curvature, ~0.5 grade over a cell, times sin² 12°).
    - **Spec** (the spec format grows, as in 8.8/8.9): a turn step may say `"slope": "down"|"up"`
      with `"rows": r` (2–6). Going down, the rows run along the heading the turn starts with, from
      its start, right beside the band's inside edge (the line's column + extra cells on the
      inside + 1), slope end first, falling away from the band; beyond them the floor is
      2 × (r − 1) levels lower. The band's cells take the level of their side of the rows. Going up
      is the same turn driven backwards (rows along the end heading, back from the end). The rows
      are a rectangle from the turn's start to as far as the band reaches on them or in the columns
      beside them, so no floor runs into their far side borders; the top row's near end gets a flat
      border ring cell at the upper level (as the user's maps close it; the ring takes that level
      even though the cell also touches the lower rows), the other row ends the slope's side
      borders. The turn needs size ≥ r + 1 + extra inside cells (the line crosses every row).
      No bank, floor or checkpoint on the same step.
    - **Not done**: staircase rows along the curve (need the slope's diagonal border pieces, like
      task 8.17's corners); the rectangle leaves unused slope cells where the turn starts.
    - **Physics**: unchanged: the line's `LineRows` over the rows (decision 110), so the crest is
      read at the angle the line crosses it. The demo shows the angle matters: the same turn with
      the band centred (its rows one cell further in, the slope end crossed at ~22° instead of
      ~12°) throws the car off.
    - **Generator 0.23.0**: in an area that turns, a drawn slope makes the first turn a sloped turn
      3 times in 4 (not a banked one; 2–3 rows; the turn at least width + rows), else a straight
      slope after the turns; sideways slopes only in straight areas now. Up and down are drawn
      alike; climbing turns at full speed mostly launch the car off the top row (the physics then
      refuses them).
      The turn is sized for the crest as well as the grip: the smallest size whose slope end,
      half a cell beside the line (the band shifted to the outside), is crossed at the arrival
      speed + 60 km/h without lifting the car (curvature = the surface's slope grade over a cell,
      times sin² of the crossing angle, against gravity, with the curve-speed margin): about
      size 14 at 520 km/h, 21 at 660. Fullspeed seeds 0–11 (30 s, 3 at a time): 6 find a track in
      4–66 s (0.22.0: 3 of 7 scanned, 34–283 s); seed 4 has an uphill sloped turn (size 8, 3
      rows); no descent came out, as the sizes needed at 400+ km/h rarely fit on the map. Tests
      use seed 0 (20 s: a banked hairpin and a checkpoint inside an area; was 3 and 0) and seed 4.
    - **Demo** `testdata/specs/sloped-turn-test.spec.json` (hand-made): two turbos, a right turn of
      size 22 going down 3 rows (4 levels) at 400+ km/h, a launch into the finish.


## Session 23 — task 8.17 (2026-09-28)

114. **A bank's top wall ends in the slope's diagonal corner pieces** (task 8.17; user, session 21
    in-game test of `banked-area-test`: "the banked turn is missing corner wall pieces").
    Decision 110 left the two cells beside the top wall's ends empty: over all banks in the
    user's maps those cells were mostly empty, but most of those banks aren't the shape the
    layout lays.
    - **Measured** (the user's 358 Stadium maps, throw-away C# dump + Python, as in decision 112):
      of the top wall's run ends (334), those whose top row is a slope straight ending in the
      slope's own side border (`CircuitBorderSlopeStraightLeft/Right`, the layout's rectangle):
      24. Beside the wall's end: `CircuitBorderSlopeDiagOut{Left,Right}Top` 17 (in 12 maps),
      `CircuitBorderSlopeCornerOut{Left,Right}Top` 6, nothing 1; always at the wall's y and facing
      the same way, `Left` at the left end looking uphill (the same side as the `…Left` side
      border below it). The other run ends belong to banks shaped differently (rows that go on
      past the wall, diagonal/staircase edges: 8.19's `DiagIn` and `CornerIn` pieces).
    - **Rule**: the diagonal piece (the most common) closes each end. `CornerOut` (square) would
      also fit; not used.
    - **Catalog**: the slope's `border` gets optional `topLeft`/`topRight`
      (`circuit-border-slope-diag-out-left-top`/`-right-top`, new, weight 0, off the coverage
      file's pending list); only with `top`. Without them the cells stay empty as before.
    - Decoration only: the line, the physics and the generator's draws are unchanged (seeds and
      specs as before); a bank whose corner cell holds another slope's piece is refused.
    - **Demo**: `testdata/specs/bank-gate-test.spec.json` rebuilt (two banked hairpins, four corners).



## Session 24 — task 8.19 (2026-09-28)

115. **A sloped turn's rows follow the curve; the steps between rows are closed with the pieces
    real maps use** (task 8.19; decision 113 laid the rows as one rectangle, leaving unused slope
    cells where the turn starts; the user, session 22: the turn looks large, the start of the
    slope should end in the diagonal downward piece; session 24: add all wall pieces).
    - **Measured** (the user's 358 Stadium maps, throw-away C# dump + Python, as in decision 112;
      each piece's 3 × 3 neighbourhood in the slope's own frame, uphill = the way the slope pieces
      face, Left/Right looking uphill). Slope rows of different lengths are common (79 of 244
      complete slope fields, flat to flat; 140 rectangles, 25 with holes); a slope start or end row is usually stepped by several
      cells, and the cell beyond the shorter one then holds its own side border or stays empty. The
      diagonal and square pieces only stand at the ends of slope **straight** rows (DiagIn beside a
      straight at its y 95 of 121 times; beside a start or end row almost never):
      - the shorter straight row's end cell: `DiagIn` when the neighbouring row is 1 cell longer,
        `CornerIn` when 2+; `Bottom` when the longer row is above (uphill), `Top` when below; at the
        row's y;
      - the longer row's open edge over the gap, whatever the row: `StraightBottom` 1 level below
        it (445 placements, mostly under straights, also under slope end rows); above it the top wall
        (`StraightTop`, on its high side: 2 above a straight, 1 above a slope start; decision 110);
      - the cell next to the longer row's end cell: `DiagOut` (pairs with DiagIn) or `CornerOut`
        (closes the wall), at the wall's y (Bottom: 1 below the longer row; Top: its high side,
        like the top wall; DiagOut Top = decision 114's corner piece).
      - The game has no `CircuitBorderSlopeCornerOutLeftBottom`; `CircuitSlopeCornerInLeftBottom`
        (no "Border" in the name, 76 placements) stands exactly there: beside StraightBottom, a
        slope straight diagonally up and in, 1 above; the three other CornerOut pieces show the same
        pattern mirrored. Used as that piece.
    - **Catalog**: the slope's `border` gets optional `steps` (all 17 or none: `bottom` and
      `diagIn/diagOut/cornerIn/cornerOut` × `Left/Right` × `Top/Bottom`; needs `top`). 15 new
      blocks (weight 0, decoration); off the coverage file's pending list (54 → 39).
    - **Layout**: each row of a sloped turn reaches as far along as the band does in it; the top
      row also as far as the floor beside it, the bottom row as far as the floor below it (no floor
      runs into their ends), and every row at least as far back as the one below it and as far on
      as the one above (so where the turn starts the upper rows are longer — Bottom pieces — and
      where it ends the lower ones — Top pieces). The top row's end where the turn starts keeps
      decision 113's flat border at the upper level. Every cell next to a row is a piece or marked
      empty (the flat border ring would otherwise take it).
    - **In-game test (user, session 24) and correction**: the first version left the open edges of
      slope end and start rows empty ("the slope immediately has no wall and drops into nowhere").
      That rule came from counting all maps: many of the user's maps have no border walls at all,
      so "nothing" dominated. Counted again over walled slope fields only, the walls also run under a
      slope end row and over a slope start row; now every open edge gets its wall (a check over the
      built demo: no slope cell side left facing an empty cell).
    - **The top row's end where the turn starts** keeps decision 113's flat border (the user would
      like the slope's own side border there, "the same piece sloping downwards"). The layout's
      band runs on beside that cell, and a side border only closes the row's end: the validator
      refuses it (the car could drive off behind the wall). In the user's walled maps the floor
      beside a slope end row ends where the row ends, with the row's own side border (`EndLeft/Right`)
      and a flat border above it; the one walled field whose floor runs on past the row's end has a
      flat border there. Open: see the plan (8.19 note).
    - **Not done**: `CircuitBorderSlopeGTCurve2…` (→ 8.20), tighter turns (→ 8.21); banks, straight
      and sideways slopes stay rectangles (their rows are as long as the floor beside them).
    - **Generator 0.24.0**: the draws are unchanged, but the smaller footprints change which
      placements fit, so seeds give other tracks. Fullspeed seeds 0–11 (30 s, 3 at a time): 7 find
      a track in 5–123 s (0.23.0: 6). After the wall fix (in-game test 1): seeds 0, 5, 6, 9, 10, 13,
      16 find one (0–17 scanned), only 16 with a sloped turn; tests use 9 (5 s, a banked hairpin),
      0 (a checkpoint inside an area) and 16 (a sloped turn).
    - **Demo** `testdata/specs/stepped-slope-test.spec.json` (hand-made): `sloped-turn-test` with
      5 rows (6 levels down): square corners, bottom and top walls, a diagonal pair. A second,
      left-hand turn in the same map (to show the mirrored pieces) doesn't fit: at 360–470 km/h
      the second crest needs a turn bigger than the map leaves.


## Session 25 — task 8.19, finished (2026-09-28)

116. **Where a sloped turn's start or end row meets a step, real maps' pieces or shape; the top row
    runs back beside the floor before the turn** (task 8.19; the user's in-game test 2 of
    `stepped-slope-test`: gaps where a slope row starts from flat or ends at a step; the user,
    session 25: "do what's done most frequently" in real maps).
    - **Measured** (the user's 358 Stadium maps, throw-away C# dump + Python as in decision 112;
      only slope row ends with a slope border within 2 cells, i.e. walled fields — the lesson of
      decision 115):
      - a **slope start row shorter than the slope straight above it** (90 row ends): its end cell
        holds the upper row's bottom wall `StraightBottom` at the start row's y 16 times (+2 with the
        start row's side border too), the side border alone 3, nothing 9, the rest scattered. So the
        upper row's bottom wall runs on over the start row's end cell; decision 115 put the start
        row's side border there, which left the upper row's low edge open (the gap). Past the last
        bottom wall, where the upper row ends: `DiagOut…Bottom` 5, `CornerOut` 2 → the diagonal one.
      - a **slope end row shorter than the straight below it**: never among the 56 walled top rows
        with floor beside their end (correction, session 25: over all walled top rows 32 of 170,
        against 138 of the same length; those 32 are mostly differently shaped fields — a row
        carrying on as a straight, merged fields — none a clean turn's end). The top row is now always at least as long as the row below it at the
        turn's end (both end in their side borders); decision 115 left it shorter there (the gap).
      - **the top row's end where the turn starts** (the user's open question): of the walled slope
        end rows with floor beside them, the floor ends where the row ends 162 times (the row's own
        side border the most common piece there, 63) and runs on past it 62 times (then a flat border
        13, the side border 10). So the top row runs back beside the floor before the turn as far as
        that floor goes (in the demos: to the area's start), and its side border closes it; the
        flat border of decision 113 stays only where something is in the way.
    - **Layout**: the top row's extension needs the floor beside it at the upper level and free
      cells for the row and the row below it (the step pieces under it); the extended row's end cell
      lies behind the area's entry row, so an area with a sloped turn starting at its entry is one
      cell longer and its spec position moves by one (the demos' areas: z 3 → 2).
    - **Generator 0.25.0**: the draws are unchanged, the footprints differ; fullspeed seeds 9, 0 and
      16 still give the tests' tracks (16's climbing turn: rows 8/4/3 cells, no open neighbour).
    - **Demos** `sloped-turn-test` and `stepped-slope-test` moved (area z 2); `stepped-slope-test`
      is the in-game check: a gap check over the built map finds no slope cell without a
      neighbour.

117. **Curved slope step pieces: catalogued; only the inner Bottom one is laid, where real maps
    prefer it** (task 8.20; the user, session 24: the 8.x/9.x PR adds all wall pieces).
    - **Measured** (walled maps, as decision 116; each `CircuitBorderSlopeGTCurve2…` placement's
      cells from the game's block data, in the frame of the slope rows around it; all face uphill
      like the slope). Each covers three cells of a 2 × 2 square:
      - `In…Bottom` (39 + 38 placements): where a slope straight row is 2+ cells shorter than the
        row above and ends flush with the row below: the row's end cell, the next cell of the
        upper row's bottom wall and the lower row's end cell, anchored 2 levels below the row (53 of
        53 measurable). The square pieces in the same place (`CornerIn…Bottom` with the row below
        flush): 32. → laid.
      - `In…Top` (4 + 9): the same step with the longer row below; square pieces there 21. → not laid.
      - `Out…Top` (21 + 20) / `Out…Bottom` (5 + 5): the top (bottom) row's end where the next row
        is one cell longer, in place of the diagonal pair and the wall's corner; the diagonal pair
        there: 154 / 126. → not laid.
    - **Catalog**: the slope border's optional `curves` (all 8 or none, needs `steps`), pieces up to
      2 × 2 cells; the 8 blocks weight 0, off the coverage file's pending list (39 → 31).
    - **Layout**: in a sloped turn, where the turn starts (the upper rows longer), a straight row
      2+ cells shorter than the row above and flush with the row below gets the curved piece
      instead of its square inner corner, the first bottom-wall cell and the lower row's side
      border. Only tight descents have such rows (size 4–6, 3 rows: 10 of 1456 layouts tried);
      at the speeds a track reaches there the physics refuses them (the car takes off over the
      crest at 220–290 km/h at full throttle, even after a climb), so no valid track shows it yet
      and there is no in-game demo (the builder refuses tracks that fail validation); a unit test
      covers it. Tighter sloped turns (task 8.21) may make room for it.


## Session 26 — task 8.22 (2026-09-28)

118. **A sloped turn's bottom row (the slope start) reaches as far back as the row above it, the
    floor below it as far** (task 8.22; the user's in-game test of `stepped-slope-test`, clarified in
    session 26 with the map itself: the gap was at the lower level, where the slope start row ended
    at the south end of the map, not at the top row's far end as the plan had guessed).
    - **The gap**: where the turn starts, the slope start row was shorter than the straight above it.
      Decision 116 ran that straight's bottom wall (`StraightBottom`) on past the start row's end,
      closed by a diagonal outer corner, with the lower floor's flat border corners beside it. The
      slope start's own side (its ramp rising from the floor) faced that wall cell with nothing
      closing it. The game has no piece that is a slope start end and a bottom-wall corner in one
      (the user).
    - **Measured** (the user's maps, 133 distinct Stadium maps from `Challenges.7z` and the replays
      in `Autosaves.7z`, throw-away C# dump + Python as in decision 112; walled start rows, i.e. a
      slope border within 2 cells). At a slope start row's end, the straight above it is **flush
      192 times, longer 59**; the longer cases are mostly stunt maps with other blocks filling the
      corner (loops, tubes, platforms), and only 5 have the floor running on in front, as ours did.
      With a flush row the floor in front mostly ends with the row too (70, against 34 running on,
      88 without floor in front, e.g. on the ground).
    - **Rule**: at the turn's start the bottom row reaches at least as far back as the row above it
      and ends in its own side border (`StartLeft/Right`); the floor below it (the lower level, the
      line of cells in front of the row) runs from the row's end until it meets the band's floor, so
      no slope start cell faces a border ring piece or empty space. If that floor would run into
      something else, the layout is refused. For 2-row turns (slope end + slope start) the top row
      runs back beside the upper floor only as far as the floor in front of the start row can follow
      (decision 116). The same as decision 116's rule for the top row at the turn's end, mirrored.
      The `StraightBottom`-over-the-start-row case of decision 116 is gone.
    - **Side effect**: a straight 2+ cells shorter than the row above and now flush with the slope
      start below got decision 117's curved inner piece (`GTCurve2InLeftBottom`); the in-game test
      showed it clashes with the slope start → decision 119.
    - **Generator 0.26.0**: the draws are unchanged, sloped turns' footprints differ. Fullspeed seeds
      0–23 (30 s): 10 find a track (0, 4, 6, 9, 10, 14, 16, 17, 20, 22); tests now use 9 (a banked
      hairpin, as before), 10 (a checkpoint inside an area; was 0) and 20 (a climbing sloped turn,
      2 rows; was 16, which no longer has one).
    - **Demo** `testdata/specs/stepped-slope-test.spec.json`, unchanged spec, rebuilt: the slope start
      row starts 2 cells earlier (south), in its side border, with floor in front of it; the curved
      piece beside it. A gap check over the built map finds no drivable slope cell without a neighbour.

119. **The curved slope step piece is not laid over a slope start: the square pieces instead, as the
    user fixed it** (task 8.22, in-game test 2 of `stepped-slope-test`, session 26: "the tilted turn
    piece used now also conflicts with the slope-to-flat pieces"; the user sent the map fixed by hand).
    - **The user's fix** (a diff of their map against ours, 3 blocks): instead of
      `GTCurve2InLeftBottom` (covering the straight's end cell, the next cell under the row above and
      the slope start's end cell), the square inner corner `CornerInLeftBottom` in the straight's
      end cell, the row above's bottom wall `StraightBottom` in the next cell, and the slope start's
      own side border `StartLeft` in its end cell. The rebuilt demo is identical to the user's map.
    - **Rule**: the curved piece only where the row below the shorter straight is a straight too.
      Real maps agree: 27 of 31 curved placements sit over slope straights, 4 over a slope start.
    - **Consequence**: no layout lays it any more. The only rows that fit it were in 3-row tight
      turns, always over the slope start; 2,820 layouts with 4–6 rows (sizes up to 30, both turn
      ways, up and down, widths 1–4, all shifts) have none. So its layout code is removed; the 8
      curved pieces stay in the catalog (decision 117). The user wants them used: task 9.16 looks
      again near the end of the 8.x/9.x PR (after 8.21's tighter sloped turns).
    - **Generator 0.27.0** (tight 3-row turns get other pieces); the test seeds are unchanged.

## Session 27 — task 8.10 (2026-09-28)

120. **Smoother flat border walls: diagonal pieces along 45° stair steps, GT curve pieces wherever
    the floor has their shape** (task 8.10; user, session 13: "smoother is always better"; session
    27: "take a look at all the different pieces for non-straight edges … see if you can make them
    all appear somehow"). Measured in the user's 358 Stadium maps (data repo, throw-away probe
    dumping every block; each piece's neighbourhood in its own frame, floor = platform floor blocks).
    - **DiagIn / DiagOut** stand like CornerIn / CornerOut (floor North and West, 2821 placements;
      floor beyond the North-East corner, 1405 of 4432) and go together: a 45° wall is a row of
      DiagIn cells with DiagOut cells behind it, exactly where our ring had its stair steps
      (inner corner + outer corner). Inner corners: where the floor goes on beyond neither arm
      (the wall turns again right beside it) DiagIn 831 vs CornerIn 279; beyond one arm 861 vs
      818; beyond both (a square notch) CornerIn 238 vs 90. Outer corners beside a DiagIn:
      DiagOut 409 vs 290 (between two), 405 vs 253 (DiagIn and straight); beside a CornerIn
      CornerOut 298 vs 70; at a plain rectangle corner a tie (34 vs 26), so CornerOut stays.
      **Rule**: an inner corner is diagonal unless the floor goes on beyond both arms; an outer
      corner is diagonal when a diagonal inner piece stands beside it.
    - **GT curves** (`CircuitBorderGTCurve2–4 In/Out`, 2 × 2 to 4 × 4 cells, 3 to 9 of them): each
      has a clear floor shape around it (cells floor in ≥ 60 % of its placements, open in ≤ 10 %).
      In curves round a square inner corner of the floor (the 4 × 4 one with a floor cell filling
      the corner); Out curves round an outer corner cut by stair steps (1 cell; 3 cells
      diagonally; 1, 2, 1 cells), with straight walls on both arms. Where the shape is there, real
      maps use the curve most: 2In 227 of 742 matches (the bigger 3In 101 more), 3In 74 of 215,
      4In 153 of 166, 2Out 24 of 95 (diagonal pair 11), 3Out 7 of 38 (diagonal 3), 4Out 46 of 64.
      **Rule**: largest first, a curve wherever its shape fits; its cells are ring cells or free
      cells behind the ring (checked like the ends, decision 96); what it covers gets nothing else.
    - **Where they appear** in our layouts (1500 random widths, turns, shifts): the diagonal pair
      on almost every turn; 2In, 4In, 2Out, 3Out and 4Out on turns of size ~3–10 (e.g. width 3,
      straight 3, left 3: 4In inside, 2Out outside); 3In only at seams (an area 8 wide going on
      into one 2 wide: 3 cells of overhang each side); 2In at seams with 2 cells of overhang.
      CornerIn is now rare (square notches no curve fits), CornerOut stays at rectangle corners.
    - **Data, not code**: the catalog area's `border` has optional `diagIn`/`diagOut` (a pair) and
      `curves`, each `{block, floor, open}` in the piece's own frame. The 4 outer pieces are new in
      the catalog (weight 0, no road ends), off the coverage file's pending list (31 → 27).
    - **A curved piece's stored position is its smallest x/z**, which need not be one of its cells
      (the 2 × 2 In curve's empty corner); another block may be stored at the same position. Real
      maps do this (e.g. `CircuitBase` in the 4In's filled corner, 67 times); tests now check that no
      two blocks share a cell instead of a position.
    - **Script sync**: `scripts/stadium-catalog.py` now also writes the curved slope step pieces of
      decision 117 (they had been added to the catalog by hand; regenerating dropped them).
    - Decoration only: the validator, the spec and the generator are unchanged (same tracks).


## Session 28 — task 8.21 (2026-09-28)

121. **Sloped turns: the car starts the turn a quarter cell from the slope's top edge; the generator
    sizes the turn exactly as the physics judges it** (task 8.21; the user, session 22: "I can turn
    much tighter in-game" than `sloped-turn-test`'s size 22).
    - **Measured** (321 Stadium replays of the data repo, throw-away probe; the replay samples carry
      per-wheel ground contact, `CSceneVehicleCar.Sample.*OnGround`, so airtime is read directly):
      downhill crossings of `CircuitSlopeEnd` at 350+ km/h, all 4 wheels down before. Whether the car
      lifts depends on its speed **across** the edge, v · sin(angle): up to ~28 m/s it stays down
      (sometimes on 2 wheels), from ~31 m/s it flies 0.3–0.9 s, mixed between. Tight fast descents
      turn with a radius of 14–29 cells at 450–570 km/h and cross the edge 0–0.7 cells beside where
      their circle would run along it (≈ 0.5 typical; within 0.2 in a third of the tight ones). The
      slope end's real profile (grounded cars' heights across the block) bends about as evenly as
      the model's row (decision 101), so the row model stays.
    - **The physics already matched**: the demo resized (straights around the turn adjusted, same
      exit) was valid down to size 19 at ~452 km/h and refused at 18, where the model's car crossed
      at ~29.8 m/s — the replays' limit. The line started the turn half a cell from the edge (the
      middle of the band's cell next to it).
    - **Change 1, the line**: the driver starts the turn next to the edge, as the tightest real runs
      do and as the user drives: the sloped turn's crossing is read for a car starting it
      `AreaLayouts.SlopedTurnEdgeGap` = ¼ cell from the top edge, whatever cells the band has on its
      inside. The demo is now valid down to size 16 (refused at 15); an eighth of a cell would give
      14 — not taken, only the closest real runs go there.
    - **Change 2, the generator** (`CrestFit`): it used a simplified crest (grade over a cell, the
      top edge only, speed ÷ 0.9) and proposed turns the validator always refused (size 12 at
      450 km/h), which is why descents rarely came out. It now reads the slope end row as the
      physics does (`DrivingLine.RowProfile`, the Hermite row, curvature × sin² of the angle the
      turn has reached, at 17 points across the row, against gravity) for a car starting a quarter
      cell away: sizes 7 @300, 12 @400, 15 @450, 18 @500, 22 @550, 26 @600, 30 @650 km/h (arrival
      speed + the usual 60 km/h headroom).
    - **Generator 0.28.0**: fullspeed seeds 0–20 (30 s, 3 at a time): 8 find a track (2, 4, 8, 10,
      13, 15, 16, 19; 0.27.0: 7 of 18); sloped turns in 2, 15, 19 (all climbing, size 6–9); no
      descent yet at fullspeed arrival speeds. Tests use 4 (29 s: a banked hairpin), 16 (5 s: a
      checkpoint inside an area), 19 (36 s: a sloped turn); the test run takes ~1 min (was ~5).
    - **Demo** `sloped-turn-test`: the turn is now size 16 (was 22; the straights around it 7 cells
      so the exit stays). A test checks that size 15 takes off.
    - **The outside of a sloped turn** (user, session 28: the far-out corner could converge towards
      the slope's start): already so — the band follows the curve and its border steps along it
      (decision 120's diagonal and GT curve pieces); tighter turns shrink it further.


## Session 29 — task 8.18 (2026-09-28)

122. **Flat turbos: a single cell on the line, two cells or the whole width, 1–5 rows, weighed by
    how real maps lay them where the line keeps to its lane** (task 8.18; decision 112 measured the
    three patterns; user, session 29: "see if there's any rule to their occurrence … chosen by fit,
    not just randomly").
    - **Measured** (the user's 358 Stadium maps and 321 replays, throw-away C# dump + Python as in
      decision 112; 578 flat patches on surfaces ≥ 2 wide in fast maps). For each patch: the band
      width through it, where it sits across it, the replay passes' speed, heading, lateral position
      and turns before/after, and the room along the surface.
    - **Rules found** (what decides the pattern):
      1. **How far the line sweeps across the surface over the patch.** Sweeping < ½ cell (the
         line keeps its lane): 2 wide 55 % single / 44 % full; 3+ wide 70 % single, 20 % partial,
         9 % full. Sweeping ≥ 2 cells: 2 wide 83 % full; 3+ wide 44 % full. Heading angle over
         single cells 4–6°, partial 11–15°, full 11–29°. Full strips are laid where the line cuts
         across the surface; a single cell where the line runs along a lane.
      2. **A 2-wide surface whose line runs on the seam between its cells: full width** (75 %; a
         single cell could not lie under the car).
      3. **A single cell sits on the line**, which runs wide there: on the outside of the next turn
         2 to 1 (85 vs 43 passes). Passes over 1-row single cells hit them 96 of 118 times.
      4. **Not rules** (checked, no effect): speed, how sharp the turns before/after are, which side
         of the next turn the car is on (for the pattern), the room along the surface (for the
         rows, only weakly: long straights get 1 row somewhat more often). **Per-map style**: maps
         repeat a pattern more than chance (364 vs ≤ 341 of 508 when shuffled), but of 87 maps with
         3+ patches only 9 use single cells only and 4 full strips only; too weak to model.
    - **What the generator uses**: our line keeps to its lane on every straight step (lane changes
      happen only on sideways slopes, which carry no strip) and runs through a cell's middle, never
      on a seam, so rules 1 and 2 give the in-lane weights, by band width: 2 wide single 50 / full
      31; 3 wide single 54 / two 10 / full 8; 4+ wide single 21 / two 12 / full 2 (partial patches
      are 2 cells across in 19 of 23). Rows along, by pattern (1, 2, 3, 4, 5; 6+ left out): single
      129, 52, 47, 32, 14; two 67, 9, 11, 8, 5; full 119, 25, 19, 9, 9. Rule 3 holds by
      construction: a single cell is always the line's own. Constants in `RandomGenerator`
      (`StripShapes`, `*StripRows`), like the other measured layout numbers (generator 0.29.0).
    - **Spec**: a straight step's `floor` may add `"across": n` (1 to the band's width; default the
      whole width): the line's cell and n − 1 next to it, spread evenly, an odd one on the side with
      more of the band (the left if equal). A strip of several rows is several rows of the block.
    - **Physics**: every row of a strip the line enters starts the turbo again (was: once for the
      step), as a turbo piece after another turbo piece does.
    - **Seeds** (generator 0.29.0, fullspeed 30 s, seeds 0–25): 0, 5, 12, 13, 15, 16, 17, 20, 25 find
      a track. Tests use 15 (quick; single, 2-row single and full-width turbos), 20 (a banked
      hairpin and a checkpoint inside an area), 25 (a sloped turn).
    - **Demo** `turbo-shapes-test` = fullspeed seed 15.
    - **Banks** (decision 112's single cell / 2–6 along / all rows) are left to task 8.24: a
      separate code path (decision 111) and only 30 real patches.


## Session 30 — task 8.24 (2026-09-29)

123. **Banked turbos: one row or all rows across, 1–6 cells along the line's row, weighed by the
    bank's slope straights** (task 8.24; decision 112 measured the three patterns, decision 111
    laid one cell; the task: "check first whether the line's sweep across the rows explains it").
    - **Measured** (the user's maps and replays, extracted as in decision 122; a throw-away C# dump
      of 386 map versions and 321 replays, Python). Banked turbo cells (`CircuitTurboLeft/Right`;
      uphill = the block's facing turned one step clockwise for Left, anticlockwise for Right,
      checked against the slope straights and top walls around them) joined into patches along
      the row and across it (one cell uphill = 2 levels up): 88 patches, **78 after dropping map
      versions saved twice**; 34 on banks of 2+ slope straights. 1-row banks (44) have no choice
      across and only count for the cells along.
    - **The sweep does not explain it** (the other way round from the flat): the replays' passes
      over all-rows patches run almost along the row (median 4°, sweep across ~0.6 cells, 11 of
      12 driven over); single cells and rows along are hit less (4 of 8, 2 of 11: they lie in a
      row the driver isn't in). The number of rows does, as the width does on the flat:
      **2 slope straights: one row 11, all rows 10; 3 or more: one row 10, all rows 2** (partial 1).
    - **Along the row** (cells in driving direction): one row across, all banks: 1 × 37, 2 × 11,
      3 × 10, 4 × 2, 5 × 1, 6 × 2 (7: 2, left out); all rows: 1 × 6, 2 × 2, 3 × 1, 4 × 2, 5 × 1.
    - **Spec**: a banked turbo may add `"along": k` (1–6) and `"across": n` (1 to the bank's slope
      straights; both default 1, so older specs keep their single cell). The cells along are
      centred on the turn's end (the odd one after it), the rows across spread around the line's
      row (the flat `across` rule). Every cell must be a slope straight of the bank; those in the
      line's row must lie on the line (the layout refuses "the line leaves the bank's row"). Only
      turbos: a bank checkpoint stays one cell.
    - **Physics**: every cell the line enters starts the turbo again (as flat strip rows, decision 122).
    - **Generator 0.30.0**: when a banked hairpin gets a turbo (decision 111's weights), its shape
      is drawn from the counts above (`BankTurboShapes`, `*BankAlong`). If the line leaves its row
      before the last cell along, the generator shortens the turbo one cell at a time until the
      area lays (a hairpin of size 9 keeps the line in its row over about 5 cells).
    - **Seeds** (generator 0.30.0, fullspeed 30 s, seeds 0–30): 0, 2, 3, 6, 7, 9, 12, 13, 14, 15,
      18, 21, 22, 27, 28, 29, 30 find a track (17 of 31; 0.29.0: 9 of 26). Tests use 28 (17 s: single
      and full-width turbos, a checkpoint inside an area, a banked hairpin) and 6 (35 s: 2-row
      turbos, a banked turbo, a sloped turn). No seed drew a longer or wider banked turbo (a banked
      hairpin gets a turbo a quarter of the time, and then mostly one cell).
    - **Demo** `bank-turbo-shapes-test` (hand-made from decision 111's `bank-gate-test`, 17.3 s):
      the first hairpin's bank a turbo 3 cells along the line's row, the second's across both
      slope straights.


## Session 31 — task 9.5 (2026-09-29)

124. **Jumps over gaps: a gap is where the next piece lies, ramps have a lip into the air, and the
    physics wants the landing reached with margin and met at 10° or less; the generator lays them
    as rarely as real maps** (task 9.5; user, session 31: "no jump prefabs yet … just the possibility
    for the generator to allow such scenarios, along with the required blocks … but it should also
    be able to happen without jump pieces … make sure that you actually land somewhat cleanly and
    not 'lands at all, good enough' … keep their appearances roughly to how often they appear on
    the real maps, maybe even scoped to the track type").
    - **Measured** (data repo attached and extracted as in decision 122; a throw-away C# dump of the
      321 Stadium replays' samples and map blocks, Python): a flight = 3+ samples of free fall
      (vertical acceleration ≤ −15 m/s², as `analyze-replay`); **4,429 flights, 202 over a gap**
      (some sample in the air over a map column with no block at or below the car).
      - **Ramp takeoffs** (the car's climb per metre at the first sample in the air, median):
        `StadiumRamp` 0.447 (49 flights), `StadiumRampLow` 0.226 (59), `StadiumCircuitRampBig`
        0.091 (58), `StadiumCircuitRampSmall1x05` 0.033 (43), `StadiumCircuitRampSmall1x1` 0.018
        (29). Lip heights from the survey (where cars cross the lip side): 7.48, 3.73 m above the
        cell floor; the platform ramps 2.3, 0.5, 0.6 m above the platform.
      - **Clean landings**: of 3,344 flights of 0.4 s or more, 2,996 keep ≥ 90 % of their speed
        half a second after landing without a respawn ("clean"). The angle they meet the road at
        (the path's descent less the road's): clean p90 **10.6°**, p95 15.6°; the other 338: p75
        11.7°, p90 23.7°, p95 33.4°. Over gaps: clean (182) p90 **9.9°**, p95 12.7°. So a jump
        over a gap may land at **10° at most** (physics margin `landingAngle`, measured): about
        the user's own 90th percentile — the user asked for clean landings, and the replays are
        the user's (keyboard) driving.
      - **How often** (per 1000 cells driven, the run's cell changes): fast runs (median ≥ 250 km/h)
        255 runs, 50,023 cells, 125 jumps over gaps (37 off ramps) = 2.5, plain edges **1.8**;
        others 39 runs, 7,797 cells, 29 (11 ramps) = 3.7, plain **2.3**; dirt (≥ 30 % on dirt) 27
        runs, 3,195 cells, 2 (1 ramp), plain **0.3**. About one jump every 2–3 runs: rare.
      - **Model check**: the most common clean pattern, a low ramp onto road one level up at
        ~360 km/h (replays: 132–171 m, 9.7–10.4°), simulates at 155 m and 9.7°.
    - **Spec: no new field.** Decision 39 (explicit positions "allow … gaps"): a
      piece whose entry faces a piece's exit straight ahead (same line, 0–32 cells on, any level)
      without touching it is jumped to (`TrackPath.JumpsTo`); 0 cells on only on another level or
      from a lip. A sideways offset stays a `geometry.connector` error (no steering in the air), and
      so does any gap when the validator has no physics table (nothing could judge it). An explicit
      marker was considered: it would only repeat what the positions say, and a mistaken position
      still gets an error (the physics' `jump-short` names where the pieces would have joined).
    - **Catalog: a lip is a road end into the air.** Each ramp gets its lip as a road end (flow
      `out`, incline `up`) of our own connector type per ramp (`ramp-lip-*`), whose `surfaces` in
      the physics table hold the lip's height and takeoff grade. A type that an ordinary block can be
      left through but no block entered through (`BlockCatalog.IntoAir`, derived, no schema field)
      can only be followed by a jump. The three platform ramps join the catalog (entered on the
      platform, lip the other side); ramp weights from the survey's passes. Ring checkpoints and
      bumps, also listed under 9.5, move to **task 9.17** (not jumps; user: jump prefabs later).
    - **Physics**: between the exit and a jumped-to entry the driving line has gap points (no road;
      heights straight from one to the other, only for the backward pass). The car always takes off
      at the exit at the exit's grade (+ a block's `launch`), at full throttle: no braking before it
      for what lies beyond (as launches, decision 108). New errors, on the takeoff piece:
      `physics.jump-short` (the road after the gap isn't reached at `jumpSpeed` = 90 % of the takeoff
      speed — an estimate, so a jump doesn't only work at one exact speed; the message gives the speed
      needed), `physics.jump-landing` (steeper than `landingAngle`), `physics.jump-blocked` (the car
      flies into a cell another piece fills; the car's bottom only). A jump off an area's exit is no
      `area-takeoff`. The flight rules (curves, landing speed, gates) judge the rest. The landing
      angle is judged for flights over gaps only; crest flights keep their rules (in-game-tested
      demos). A piece that ends at a jump starts no crest flight of its own: the model's smooth rise
      up to a lip bends over at its end and threw the car off the big platform ramp before its lip.
    - **Generator 0.31.0**: a track type's `gaps` (plain-edge jumps per 1000 cells, the numbers
      above: fullspeed 1.8, tech 2.3, dirt 0.3) is the chance, per cell the last piece covers, that
      the next step tries jumps first; after a lip only jumps are tried. A jump candidate is a
      straight-on piece or straight area (or the finish) 0–10 cells ahead, 3 levels lower to 1
      higher, of the same road kind as the takeoff unless it is a lip (real gaps go platform to
      platform or road to road, and a road landing would spend one of fullspeed's few surface
      changes), kept when a quick estimate (the car's speed there) reaches it with margin and lands
      within 2° of the limit; at most 4 per step are simulated. Ramps weigh 1 in fullspeed (all
      five) and tech (the road ones); untyped tracks get ramps by their catalog weight, no
      plain-edge jumps.
    - **Search cost**: the first version (no cap, no area landings) found a fullspeed track for 3
      of 16 seeds; switching jumps off in the type brought 8 of 8 of the old successful seeds back,
      and drawing the gap chance without acting on it 2 of 3, so it was the jumps, not the random
      numbers. With the final generator 11 of seeds 0–17 find a 30 s track (0, 2, 4, 5, 8, 9, 11, 12,
      13, 15, 17; 10–160 s each, three at a time; 0.30.0: 17 of 31), 6 of them with a ramp jump;
      tech, dirt and untyped still take about a second. Tests use fullspeed seeds 11 (10 s: single
      and full-width turbos, a small platform ramp jump) and 2 (the demo: a checkpoint inside an
      area, a banked hairpin, a sloped turn, two ramp jumps).
      Wallrides still come as often (untyped 25 s: 6 of 50 seeds); tests moved to seeds 60–79 (25 s) and 6 (60 s).
    - **How rare**: in 32 tech tracks 3 jumps (all low ramps, 190–250 km/h, 60 m, 5–9°), 12 dirt
      tracks none, 12 untyped 4 (ramps). No plain-edge jump got through the physics in these samples:
      off flat road the car only lands flat enough when it is fast and the drop small, as in the replays.
    - **Demo** `jump-test` (fullspeed seed 2, 30.5 s): the big platform ramp at 444 km/h over a
      platform-to-road onto the road (125 m, 6°), and later a low road ramp at 421 km/h onto a
      platform area (179 m, 6°). In-game (user): smooth, jump 1 flawless, but **jump 2 flies into
      the area's border wall** (not in the pieces' cells, so `jump-blocked` doesn't see it); task
      9.5 stays open for a proper flight-path check.

125. **A jump's flight sees the area border walls, and an area's end row a car jumps through stays
    open** (task 9.5, the user's in-game test of `jump-test`: the low road ramp's jump flew straight
    into the landing area's border wall; with that wall deleted it worked).
    - **Cause**: the wall was the row the builder closes in front of an area's entry when no piece
      joins there (decision 96: "wherever those cells are free"). A jump landing joins nothing, so the
      row across the landing's front was walled off. `physics.jump-blocked` looked only at the
      pieces' own cells; the end rows aren't part of any piece (only the side ring is, in the
      area's shape), so the check couldn't see it.
    - **Where the walls come from** (user asked why they aren't part of generation): which cells
      *can* hold a wall is fixed by the spec — the side ring is reserved in the area's shape, so the
      generator already keeps other pieces out of it; the end rows depend on what joins there. Which
      border *piece* (straight, corner, curve) goes in a cell is picked by the builder from all areas'
      floor together (decision 96). That split stays: everything is a pure function of the spec, so
      generator, validator and builder compute the same walls from the same rule
      (`AreaBorders.WallCells`, `AreaBorders.Jumped`) instead of the generator storing them.
    - **Rule 1 (builder)**: where the car jumps into or out of an area (a jump link of `TrackPath`),
      the end-row cell straight ahead of that road end and its two neighbours in the row get no
      border pieces; the rest of the row stays walled. Jumps always fly straight (`TrackPath.JumpsTo`:
      no sideways offset, no steering in the air), so the car crosses that one cell; the neighbours
      give it room to be a little off the line (user, session 32, after the first version opened the
      whole row — about 150 m of wall on a 4-wide area — and a second only the one cell).
    - **Rule 2 (physics)**: a jump must not fly into any cell a border wall can stand in — every
      area's ring and its end rows but for those openings, from the floor's level up through the area's
      clearance (the border pieces' height, decision 95) — anywhere on its flight, over the gap and
      over the pieces on either side (other pieces' cells are still checked over the gap only). An
      end-row cell counts only where the builder walls it: inside the map and free of pieces up
      through the clearance (`AreaBorders.EndFree`, shared with the builder). A first try that
      counted filled end cells too flagged flights over the road joining an area and changed
      generated tracks (fullspeed seed 2 lost its jumps); with the builder's rule seed 2 gives the
      same track as before (generator version unchanged). Reported as `physics.jump-blocked` with
      `borderWall: true` and the area piece. The generator checks the same while it lays jumps; the
      last piece's exit row counts as walled but for its exit's target cell, where the next piece goes.
    - **Car height: not added.** Walls fill whole 8 m cells from the floor up through the clearance,
      and the check tests the cell at the car's position; a separate car height (not in the physics
      table, never measured) would only matter for a car skimming a wall's top edge. Revisit if an
      in-game test shows a clipped wall top.
    - `jump-test` is unchanged as a spec; built again, its landing area's entry row is open.
126. **Braking doesn't cancel a turbo's boost; the two add up, and the driver doesn't brake
    before a turbo for what lies after it** (task 9.9) — in `min-speed-test` the user hit the
    wall in the 1 × 1 corner right after a turbo even while braking; the model braked on the
    turbo from 190 to 143 km/h (it replaced the boost by braking). Measured in the user's turbo
    test replay (`TMMakerTest`, 0.1 s samples; 1 km/h per step ≈ 2.8 m/s²):
    - full gas on a turbo at 145–210 km/h: +55–64 m/s² (the table's `turbo.acceleration`);
      no gas (idle): +39–41; so the boost stays on without the throttle.
    - **full brake on a turbo at 285–245 km/h: −18 m/s²**; braking there without a turbo is
      −54 (the table), a boost alone +39. So braking and boost simply add up: 39 − 54 = −15.
      The user's earlier replay (Random 27, not in the repo): full brake on a turbo at 185
      km/h sped the car up to 201 over 0.8 s (≈ +5.6 m/s²); the rule gives 54 − 45 = +9.
      Both times the rule brakes ~3–4 m/s² less than the car does — the safe side (the car
      arrives faster at what follows). No fudge factor added for two data points.
    - Braking after the finish line is much weaker (~25 m/s² at 280 km/h, both in this replay and
      in `physics-test`): the game's after-finish state, not the car. Not used.
    - **Rule**: while boosted, the car's acceleration is the boost (as before); where it
      brakes, it slows by `braking − boost` (never faster). The backward pass (where to start
      braking) still assumes plain braking: the driver doesn't brake before a turbo for what
      lies after its boost, as with launches (task 8.14). A try that let the driver foresee the
      boost made it crawl into the turbo in `min-speed-test` (it braked to a stop on the hill
      before it and got stuck) — no real driver does that, and a turbo that must be entered at
      walking pace is a bad track anyway. So a turbo right before a turn that needs braking now
      fails with `physics.curve-speed` at the turn (`min-speed-test`: 193 km/h into a corner
      good for 115).
    - **Where a boost keeps the car faster than the driver aimed for, the curve-speed margin is
      used up**: the curve is judged by its limit itself (grip or measured `maxSpeed`), not the
      90 % the driver aims at. The margin is the driver's aim, not the car's limit. Without this,
      tracks the user drove fine failed: `jump-test` (turbo → GT5 curve, 445 km/h against 407
      with the margin, 452 without; in the user's replay that curve was taken flat out) and
      `banked-platform-test` (181 against 163 / 181). The corner after the turbo in
      `min-speed-test` still fails by far (193 against 115), and so does the roulette → corner at
      piece 58 (211 against 166). Applies from the boosted point on while the car stays above the
      speed the driver would brake to; everywhere else the margin stays.
    - **Prefabs (loop, wallride) aren't judged there at all**: their limit comes from treating the
      whole prefab as one flat curve (decision 79), which the user's replays show is wrong for the
      wallride (a U-turn up a wall, task 10.1). Judging it made fullspeed seed 2 reject two turbos
      into a wallride (383 against 361 km/h) and lose `jump-test`; the generator's search then went
      elsewhere and found no 30 s track. With the exemption every one of seed 2's 17 470 simulated
      steps decides as before. User (session 33): the wallride model is invalid for now; the test
      that seed 6 still places a wallride was removed, to come back with the prefab rework (10.1).
      Flag passed per piece from `TrackPhysics` (a prefab variant without its own line; areas have one).

## Session 34 — task 9.10 (2026-09-29)

127. **T and Y junctions are never generated (catalog weight 0) until the generator can use more
    than one of their branches** (task 9.10) — laid as a plain road piece, a junction leaves a
    branch leading nowhere, and the driver can't tell which way the track goes (`min-speed-test`:
    Y at piece 7, T at 41, 45, 53). User (session 34): stop generating them, either kind, until
    real junction support exists. Set to 0: `road-junction-t`, `dirt-junction-t`,
    `dirt-high-junction-t` and all eight `road-y-*` entries. The blocks stay in the catalog
    (hand-written specs and the builder can still use them). User, same session: crossings taken
    straight confuse just as much → also 0: `road-crossing`, `dirt-crossing`,
    `dirt-high-crossing`, and the one-level `dirt-high-cross-high`/`-low` (also removed from the
    dirt type's weights, which listed them). Real crossings (the track crossing itself) are 9.12.
    The bridges (`dirt-high-bridge-*`: one road over the other, no way to turn off) stay.

## Session 35 — PR scope trimmed (2026-09-29)

128. **The rest of the 8.x/9.x PR is 9.13, 9.16, 9.17, then 9.14 last; everything else moved out**
    (user, session 35). A fresh sweep (seeds 1–20, 60 s, untyped and tech) still gave no loop
    (one wallride, untyped seed 20; tech is capped at 250 km/h and has no loop weight). Loops
    (was 9.11) → 10.3 and Stadium tubes (was 9.15) → 10.4, both with the prefab rework (Phase 10);
    X crossings (was 9.12) and the landing angle for every flight (was 9.18) → Later. Old numbers
    in earlier decisions keep their meaning via the "was" notes in the plan.
    The tube blocks' `task` in `Stadium.coverage.json` is now `10.4`; they stay pending past the
    8.x/9.x PR, so 9.14's "pending is empty" needs a rule for deferred blocks (ask the user at 9.14).

## Session 36 — task 9.13: the rest of the platform blocks (2026-09-29)

129. **The last platform pieces: thin slopes as track pieces, walls and quarter pipes as prefab-only
    blocks; the hole and the road-to-quarter-pipe piece stay out** (task 9.13).
    - **Thin platform slopes** `platform-slope-straight` (`PlatformSlope2Straight`, 2 levels) and
      `platform-slope-end` (`PlatformBiSlope2End`, 1 level): the circuit set's slope straight and end
      one level lower. Their low end lies 1.31 m below the block's own lowest floor, i.e. at the
      platform height of the cell beneath (survey: −1.31 m, 108 crossings; −0.56 m, 20), which the game
      gives no unit. **Format change**: a connector may be on the cell right beneath one of the
      block's cells (`catalog-format.md`); the cell itself is not claimed (the game doesn't either).
      The script normalises measured ends there only for these two blocks (`BELOW`). Weights from the
      survey (21, 10) like every other block; `thin-slope-test` climbs and descends 6 levels with them.
    - **Stunt pieces and walls** (`circuit-quarter-pipe` = `CircuitLoopStart`, `platform-loop-end`,
      `platform-wall-h1`, `-pub-h2`, `-border`, `platform-wall-curve3-h1/h2/h4`): no road ends
      (decision 65, like `platform-quarter-pipe` and the other walls); cars ride on them, which the
      physics can't model (10.1). Weight 0 (user, after the demo: "should not be randomly generated,
      they will all be part of the later prefabs work"); without road ends they never could be anyway.
      `PlatformWallBorder` is catalogued as a wall, still not the ring around areas (decision 95).
    - **Not added** (user, session 36, after a check map): `StadiumCircuitHole` (a platform piece with a
      square hole in the middle: "destructive if placed randomly") is excluded with the new reason
      `user`; `StadiumPlatformToRoad` (road to the foot of a quarter pipe) is pending for 10.1: "best
      used in prefabs only". `StadiumPlatformRoad` → 10.4 (tubes), as the plan already said.
    - **Generator bug found by the new seeds** (seed 76, 25 s untyped: "Generator bug: produced a
      track the validator rejects"): two pieces can touch through several pairs of road ends (the wide
      platform border curves). The generator placed piece 41 through one pair, the validator follows
      the first exit that touches (`TrackPath.Follow`), another pair, so it simulated a different line
      and found a curve too fast. The generator now only keeps a placement whose joint is the one the
      validator follows (`TrackPath.Joint`). **Generator 0.32.0.**

130. **The thin platform set is knowingly left out of generation** (user, session 36, after the survey
    of thick vs thin in the 358 Stadium maps, session 36). The thin pieces
    (`StadiumPlatformRoad`, `PlatformTurbo` flat/up/down/left/right, `PlatformBiSlope2Start`,
    `PlatformSlope2Straight`, `PlatformBiSlope2End`) drive exactly like the thick (circuit) set, which
    the areas, banks, slopes and walls already use; the survey found no rule for when real maps use
    them beyond "one set per platform" and "thick only on the ground" — a style choice. User: "it really
    doesn't matter to the driver what block type it is … I don't see anything new we can achieve".
    - Catalogued thin pieces get weight 0 (script list `THIN`); they stay in the catalog for
      hand-written specs (`thin-slope-test`). `StadiumPlatformRoad` is not added: excluded in
      `Stadium.coverage.json` with reason `user` (was pending for 10.4 with the tubes).
    - **Kept**: the platform checkpoints (`PlatformCheckpoint*`, the only platform checkpoints there
      are, used on thick areas too) and `platform-to-road` (`PlatformToRoadMain`, the ramp between
      road and platform the generator uses).
    - Proposed task 9.20 (thin platform areas) dropped. Don't re-add the thin set without a reason the
      driver would notice.


## Session 37 — task 9.16: the curved slope step pieces (2026-09-29)

131. **Curved slope step pieces: inner ones between three straights (the flush row stretched to make
    room), outer ones at a 1-cell step beside a walled one** (task 9.16; the user, session 26: "those blocks clearly can be used somewhere"; session 37
    chose which pieces and approved the layout change; in-game check of a showroom map: "every
    occurrence used them as intended").
    - **Measured again** (the user's 359 Stadium maps, maps + replays' maps, deduplicated; throw-away
      C# probe: every `CircuitBorderSlopeGTCurve2…` placement's neighbourhood in its own frame). The
      three rows around an inner piece are always straights (circuit `SlopeStraight` or the thin
      `PlatformSlope2Straight`): Bottom 77 placements, the longer row above a straight, never a slope
      end; Top 13, the longer row below a straight, never a slope start. Heights: Bottom at the flush
      (lower) straight's y, Top at the shorter straight's y (the flush row above it 2 higher).
    - **Why no layout had them**: at the turn's start the rows step evenly as the band crosses them,
      so a straight 2+ shorter than the straight above is never flush with the straight below (0 of
      14,700 layouts; the row below is 1–3 cells shorter); at its end the only fitting steps (372
      layouts) had the slope start as the longer row.
    - **Layout change** (user's choice, session 37): where the turn starts, a straight 2+ cells
      shorter than the straight above it gets the straight below it stretched back flush, if those
      cells are free; where the turn ends, mirrored: the straight above a straight 2+ cells shorter
      than the straight below runs on flush with it (with the top row, which is never shorter than the
      row below it), if free. Then one curved piece replaces the square inner corner, the first wall
      cell and the flush row's side border; the wall runs on from the third cell.
    - **Result** (16,800 sloped-turn layouts, sizes 3–30, 2–6 rows, widths 1–4, all shifts, both
      ways): still 14,700 laid (none lost); Bottom pieces in 2,340 each side, Top in 288 (sizes 20+).
      Only turns of 5+ rows can have them (three straights).
    - **Outer pieces** (the user, after the inner pieces were committed: leaving them out was a
      wording mix-up; in-game check of a second showroom map: correct). Measured: `Out…Top` (41) sits
      at a 1-cell step between two straights (the longer row below), the cell above the shorter row's
      end a top wall's corner: the wall along the step above runs 2+ cells (13 of 21 `OutLeftTop`,
      StraightTop beside it) or that step is 1 cell with a square inner corner (7, a staircase);
      `Out…Bottom` (10) the same mirrored. Laid for the walled case only: one piece covers the
      diagonal pair's two cells and the wall's corner cell (the same three cells, so footprints and
      generated specs don't change); Top at the shorter row's y, Bottom 1 below it (as measured).
      Result: 540 layouts each side with a Top piece, 120 with a Bottom piece (rarer: the stretched
      flush rows usually take its spot). **Not laid: the staircase** — a run of 1-cell steps closed with
      square inner corners and outer curves. Our layouts have such runs very often (6,168 1-cell steps
      below another 1-cell step), and the user's maps close them with the diagonal pairs about 20 times
      as often (~154 against 7), so laying curves there would change the look of most sloped turns
      against what real maps do.
    - **Generator 0.33.0** (footprints of 5+-row sloped turns differ); the test seeds are unchanged.
    - Demos: showroom maps built without validation, not kept, a floating billboard above each curved
      piece: two size-20, 5-row descents (inner pieces; the unit test
      `Down_FiveRows_CurvedPiecesBetweenThreeStraights` is its right-hand turn), then four 5-row
      descents of size 15 and 14 (outer pieces; `Down_FiveRows_CurvedOuterPieces`).

## Session 38 — task 9.17: ring checkpoints; bumps measured (2026-09-29)

132. **The vertical ring checkpoint is a piece on a jump's flight: jumped to and jumped from, its
    opening checked by the physics; the generator puts one on 10 % of its jumps. The tube-road ring
    goes to the prefabs; the bumps get their own task** (task 9.17; user, session 38: the horizontal
    ring "too complicated to put into the generator, maybe part of prefabs"; the vertical one "can
    be used for jumps, along the calculated jump path"; the plan below approved as proposed).
    - **Measured** (data repo, maps + replays' maps, 358 Stadium maps; throw-away C# dump, Python):
      `StadiumCheckpointRingV` placed 634 times in 139 maps; the replays pass 370 of them, 218 times in
      the air and 154 on a road. The ring is 4 cells tall; the car crosses it along its direction
      (North/South ring: along z, 367 of 372 passes) through its third cell: in the air 5.6–24.7 m above
      the ring's floor (p2–p98), p5 7.6, p10 9.2, median 15.8, p90 20.7, p95 22.5; on a road 2 levels
      above the ring's y, 16–17 m up. Rings sit near the top of the flight (median 1.1 m below the
      apex), a median 59 m after the takeoff and 106 m before the landing. Of 251 flights over gaps
      (as decision 124 counts them), 24 went through a ring (9.6 %); most ring flights (149 + 20) are
      off quarter pipes and loops over platform, which the generator can't make yet (prefabs, 10.1).
    - **Catalog** (`checkpoint-ring`, weight 0): its road ends are the opening, South and North on
      the third cell, of our own type `ring-hoop`. A checkpoint whose road ends are all of a type
      only such checkpoints have is a ring (`BlockCatalog.IsRing`, derived, no schema field), and
      that type leads into the air (`IntoAir`), so a ring is only jumped to and jumped from, never
      driven onto. No spec field either: a ring piece lies between the takeoff and the landing, each
      straight ahead of the one before (decision 124's rule).
    - **Physics**: `ring-hoop` surface height 0 (the opening's road ends at 16 m above the ring's
      floor, the median pass); block `ringBelow` 6.8 / `ringAbove` 4.7 (the car's centre 9.2–20.7 m
      above the floor: the passes' p10–p90, so the model's own error — no air drag, decision 124's
      +12–16 % — has room inside the real opening). The ring's line points are gap points, so the
      car flies from the takeoff through the ring to the landing in one flight (one takeoff, the
      landing rules as before). The flight must be inside the opening at every point of the ring at
      the takeoff speed and at `jumpSpeed` (90 %) of it: `physics.jump-ring`, on the ring's piece,
      with how far above (+) or below (−) the opening it passes. Right after a ring there are no gap
      points where there is no gap (a ring against the landing road: the zero-length gap point sat on
      the landing's cell edge and read as flying into it).
    - **Ground level**: the ring is air-only (no ground units), and decision 47 keeps air-only blocks
      off the ground level (y 1); real maps have 31 rings at y 1, which the rule doesn't allow. Kept:
      a jump from the ground flies too low for a ring anyway (the opening starts 9 m above the ring's
      floor, 2 levels up). So only jumps from 2+ levels up can get a ring.
    - **Generator 0.34.0**: track types' `rings` = the percentage of jumps that try a ring first
      (Stadium: 10 for all three types, from the 24/251). When jumps are tried and the roll hits,
      rings straight ahead of the takeoff (0–10 cells, 3 levels lower to 4 higher) whose opening the
      quick estimate passes at both speeds come first (at most 4 simulated), then the ordinary jumps;
      after a ring only jumps follow, estimated from the takeoff before the ring. Rolls and ring
      shuffles use their own random stream (seed + a constant), and a ring attempt that leads to no
      track is undone completely (the search's budgets and its random numbers go back to where they
      were), so a track without a ring is exactly the one 0.33.0 made. The first version let failed
      ring attempts use up the search budget: fullspeed seed 2 (a test seed) then found no track.
    - **How rare**: jumps themselves are rare in generated tracks (decision 124), and tech and dirt
      tracks drive on the ground, where no ring fits; so rings mostly come on fullspeed's raised
      jumps. With every jump trying a ring (`rings` 100) and tech's gap chance raised to 40 per 1000
      cells, 3 levels up: 4 of 40 seeds jumped, 1 of the 4 jumps through a ring (the others found
      no ring the flight passes and the landing after it). The unit test uses that setting (tech
      seed 18). At the real setting (10 %) fullspeed seeds 0–17 give 8 tracks, none with a ring:
      in practice a ring is a rare sight in generated tracks. Demo `ring-test` = `jump-test` with a ring on each jump (x 12 y 3 z 1 facing
      West, x 22 y 4 z 12 facing North): valid, same flights as before.
    - **Tube-road ring** (`StadiumCheckpointRingHRoad`): pending with the tubes (10.4), prefabs only.
    - **Bumps** (measured for task 9.21; the user, session 38, asked for all findings to be kept).
      - **Real maps** (358 maps, maps + replays' maps): street bumps `Bump1` 17 placements,
        `Bump1Slope` 21, `Bump1Tilt` 5 (25 maps), 16 passes in 13 of the 321 replays; `Bump1` sits one
        level below the road it joins (its road ends are on its upper cell, as catalogued); `Bump1Slope`
        is followed by flat road one level up 4 times and by `RoadMainSlopeUTop` 4 times; `Bump1Tilt`
        sits between `HoleTilt` and `TiltCornerUp` pieces. Airtime after a street bump in the replays
        0–1.5 s (`Bump1` at 510 km/h: 1.5 s, up to 24 m; at 231–433 km/h 0–0.7 s). Platform
        `CircuitBumpUp` 273 and `CircuitBumpUp2` 93 placements in 58 maps, set into the platform floor
        (side neighbours: `CircuitBase` 313 of ~900; `BumpUp` at the floor's level, `BumpUp2` at the
        floor's level or, in about half the placements, 1–2 levels above it); only 17 passes in 11
        replays, mostly one map ("The Great Space Coaster", hops of 1–2.6 m at ~290 km/h, crossed at
        angles); crossed straight on at 435–711 km/h `BumpUp2` showed no rise at the driven line.
      - **The user's bump test** (`testdata/specs/bump-test.spec.json`: the road part; the platform
        bumps were swapped into the platform area's floor by hand: at x 21, y 3: `CircuitBumpUp`
        facing South at z 17 and North at z 14, `East` at x 22 z 17; `CircuitBumpUp2` South at z 10 and
        North at z 6; two raised `BumpUp2` copies at x 20 y 4, which the user found wrongly placed:
        flush is right). The user drove it slowly (replay `Bump test`, 64 s, a session upload; not in
        the data repo). The car's centre rides 1.34–1.36 m above the road or platform surface. Car
        height against the flat road, by metres along the block in driving direction:
        - `Bump1` (both ways, 17–63 km/h): 4 m −0.38, 8 −1.16, 13 −1.71, 18 −1.79, 23 −1.30,
          27 −0.57, 33 0.00: one smooth dip **1.83 m** deep (lowest 15.53 vs 17.36), deepest mid-cell,
          the same both ways.
        - `Bump1Tilt` (37–63 km/h, banked road): 5 −0.54, 10 −1.29, 15 −1.59, 20 −1.46, 24 −0.85,
          29 −0.03: the same dip, ~1.6–1.8 m (the car also drifts across the bank).
        - `Bump1Slope` (52–73 km/h, climbing one level): 0 +0.18, 5 +0.66, 10 +1.02, 15 +1.89,
          19 +3.16, 24 +4.99, 29 +7.18: a slope start whose first ~10 m stay nearly flat. User:
          "assume it's also the same as the other street bumps, just sloped appropriately".
        - `CircuitBumpUp` (both ways, 29–106 km/h): 3 +0.26, 7 +0.91, 12 +1.65–1.71, 16–17
          +1.96–2.02, 20–22 +1.58–1.72, 24–27 +0.60–1.02, 30–33 +0.01–0.12: a round hump **~2.0 m**
          high across the whole cell, the same both ways. At 70–100 km/h on the way down the car
          already left it (a hop).
        - `CircuitBumpUp2` (35–159 km/h, 2 cells along the driving direction): flat for the first
          ~15 m, then 21–22 +0.38–0.42, 25–28 +1.00–1.17, 30–34 +1.35–1.37, 39 +0.79–0.84, 43–45
          +0.13–0.32, flat from ~48 m: a hump **~1.37 m** high and ~30 m long, centred on the edge
          between its two cells. At ~100–160 km/h the car hopped off it.
        - User: the street bumps are "the exact same apart from their tilt / banking … the same dip
          across the entire street level"; the platform bumps are "like smoothed semispheres",
          "weird round bumps", maybe trickier to model.
      - **Plan (9.21)**: each bump as a height profile along its block in the physics table (depth
        or height and length), so the existing crest flights judge the hops (a 2 m cosine hump over
        32 m throws the car from ~90 km/h, as the replay hopped at 100); street bumps as road pieces,
        platform bumps as area floor strips; as often as real maps use them (user: "keep their
        occurrences similar to how they occur in real maps"). User: rings first, then bumps.

## Session 39 — task 9.21: street bumps (2026-09-30)

133. **Street bumps dip: a cosine dip 1.83 m deep across the block, from the physics table; the
    crest flights judge the hop. Platform bumps are never generated** (task 9.21; user, session 39:
    street bumps are "straightforward to add and model"; platform bumps "may appear somewhat often
    in real maps, but they are typically only used as decoration or 'do not drive here' blocks, so
    let's specifically not let the generator generate those").
    - **Physics**: block field `dip` (m, a format addition): the road of the block dips this deep
      between its road ends, `dip/2 × (1 − cos 2πs/L)` on top of the heights the block would have
      without it (grade and curvature too), so the line bends down into the dip, up through it and
      back to flat at the exit: a crest the car flies off at speed, like any other (no new rule).
      `road-bump`, `road-bump-slope`, `road-bump-tilt`: 1.83. The flat one measured (decision 132:
      the cosine matches the replay within 0.25 m at every measured point); the tilted one measured
      ~1.6–1.8 (the car drifting across the bank), 1.83 by the user's "the exact same apart from their
      tilt"; the sloped one 1.83 by the user's "the same, just sloped".
    - **The sloped bump is a slope straight, sloped at both ends** ("mid climb"; user, session 39,
      after a first version kept the survey's flat low end, i.e. a slope start). The survey measured
      its grades a few metres into the block, where the dip bends them: −0.08 at the low end, 0.42 at
      the high end = the slope's 0.25 ∓ the dip's ~0.18. The catalog script now takes the user's
      incline (`inclines` option) there. With the flat low end the replay had seemed to fit a ~0.9 m
      dip; as a slope straight minus 1.83 m it fits within ~0.25 m (below).
    - **Checked against the user's replays** (session 39, a new test map: start, bump, straights,
      banked bump between tilt transitions, slope start → sloped bump → slope straight → crest →
      finish; `analyze-replay` + `import --replay` + a scratch probe laying the model's line):
      - Slow run (22.2 s, 40–70 km/h over the bumps): car centre (1.36 m above the road) minus the
        model's road: flat bump −0.25…0 m, banked bump within ±0.2 m of the ~−0.5 m the car rides
        across the bank on every banked piece, sloped bump within ~0.25 m. The shape is right.
      - Fast run (9.6 s): flat bump at 100–119 km/h: a 0.4 m hop, the model none (under
        `bumpHeight` 0.5); banked at ~180 km/h: ~0.55 m hop just past the exit, the model 18 m and
        0.5 m; sloped at ~200 km/h: ~35 m and 1.35 m high after the exit, the model 33 m and 0.9 m.
        Both fly over the first half of the dip (the replay +0.3–0.8 m above the road there). No
        bigger discrepancy.
    - **What the model does with it** (`bump-test`, valid): at 190 km/h the car flies over the dip's
      first half (lands inside it) and hops out of it (~33 m, ~0.6 s, 0.9 m high); at ~220 km/h ~46 m
      and 1.5 m. The replays (decision 132): 0–0.7 s airtime at 231–433 km/h, 1.5 s at 510, so the
      model hops about as far or further (strict). Each bump costs the model's car 5–20 km/h (no
      engine in the air, the landing keeps only the velocity along the road); `bump-test` 22.6 → 24.9 s.
      `bump-test.spec.json` (session 38's map) had the sloped bump after flat road; its climb is now
      slope start → sloped bump → slope end, everything after one level higher.
    - **Generation**: catalog weights from the survey as every block's (decision 85: √ of cars
      driving in): `road-bump` 2, `road-bump-slope` 3, `road-bump-tilt` 1 (plain road 42). Untyped
      seeds 0–15 (30 s): 4 tracks with one bump each. Real maps: 43 street bumps in 358 maps, 16
      passes in 321 replays (~1 in 20), so untyped is already on the generous side (the √ rule
      favours rare blocks by design). **Not in the track types**: tech listing all three at 1 (its
      rarest pieces' weight) gave 0–5 bumps per 30 s track (seeds 0–15, 12 of 16 with bumps, ~2 on
      average), ~40× the real rate; the types' integer weights can't go lower without scaling
      every weight of the type. Left for when the type weights are reworked (user, session 27:
      sorted out after the 8.x/9.x PR). Generator 0.35.0 (new weights: other untyped tracks for the same
      seed), 0.36.0 (the sloped bump fits mid-slope instead of after flat road).
    - **Platform bumps** (`StadiumCircuitBumpUp`, `-2`): moved from pending to excluded (reason `user`)
      in `Stadium.coverage.json`, not catalogued. The measured humps stay in decision 132.

## Session 40 — the blocks not yet generated; task 9.22: banked roulettes (2026-09-30)

134. **The banked roulettes are generated like the banked turbos, at weight 1** (task 9.22; user,
    session 40, after a showroom map of the blocks the generator doesn't use yet: "definitely want
    those to be possible. They work the same as the regular roulette turbos apart from being
    banked"). `StadiumRoadMainTurboRouletteLeft`/`Right` are in the game data but in none of the
    user's 358 maps (the survey has nothing on them).
    - **Shape**: the game data gives them exactly the cells and clips of `StadiumRoadMainTurboLeft`/
      `Right`. The driving direction (the arrow) is taken from those banked turbos' survey data:
      new catalog-script option `directionFrom` (South in, North out, as the banked turbos).
    - **Physics**: turbo 1.1, an estimate "as the flat roulette" (decision 89).
    - **Weight**: the user: "copy how often flat roulette turbos appear compared to flat regular
      turbos". The flat weights are 5 and 34 (~1/7; placed 57 vs 1812 times), which on the banked
      turbos' 3 and 4 gives 0.4 and 0.6; catalog weights are whole numbers and 0 means never, so
      both get 1, the least that is ever picked (about twice the flat ratio). Not in any track
      type (like the banked turbos). Generator 0.37.0 (new weights: other untyped tracks for the
      same seed).
    - Roulette strength: in the game a roulette boosts at 100, 150 or 200 % (user); the model uses
      one median (1.1, measured). Under Later, not the 8.x/9.x PR.

135. **The other not-yet-generated blocks go to Later; the dirt terrain pieces to "Dirt track
    generation"** (user, session 40, on the showroom map and their replay of it,
    `testdata/replays/unused-blocks.Replay.Gbx`, 24.64 s, slow):
    - `StadiumRoadMainStartFinishLine` (multilap): "might be possible later" → Later.
    - `StadiumGrassCheckpoint`: "might be rough to do. Later, if ever" → Later.
    - **Wavy dirt** (`StadiumRoadDirtWave_x1`, `_x2`, `StadiumRoadDirtHillWave`) and
      `StadiumRoadDirtToRoadGrass`: the user has no issue adding them, but they only work on **dirt
      terrain**. Placed on bare grass (the showroom map) they clip into the ground and can't be
      deleted in the editor; the user rebuilt them in a dirt area: a patch of `StadiumDirt` (y 0)
      ringed by `StadiumDirtBorder` pieces (many variants and sub-variants), a 2-cell-wide ridge of
      `StadiumDirtHill` (y 2) under the hill wave, fenced dirt road
      (`StadiumRoadDirtFenceStraight`/`Corner`) on the dirt, and `StadiumRoadDirtToRoadGrass` where
      the road enters and leaves the patch (the right way round in the showroom map). The generator
      lays no terrain, so this needs terrain generation; the user (same session) wants dirt track
      generation looked at as a whole later ("lots of icky rules, like that one bridge piece having
      to go over a very particular type of hill"). Measured in the replay (car centre, 1.36 m above
      the road; slow, 30–60 km/h): the dirt area's road lies ~2.2 m below the grass road (car 7.45 m
      vs 9.4 m), the drop taken in the `StadiumRoadDirtToRoad` cell next to the patch;
      `Wave_x1`: one hump ~4.3 m high, peak mid-cell; `Wave_x2`: two humps ~0.8 m high at ~0.28 and
      ~0.72 of the cell; `HillWave` (2 cells): one hump ~12.9 m high, peak at the middle of its two
      cells. They stay in the catalog at weight 0.

136. **Every block of the game data is either generated or knowingly not** (user, session 40, after
    three rounds of scratch showroom maps built from raw blocks): (1) the blocks neither generated
    nor excluded/deferred (decisions 134, 135); (2) every block deliberately not generated (weight 0
    or none, excluded by the user, pending), decoration aside: "looks very much how I expected it
    to"; (3) everything else the generator never places, split until each map loaded: decoration
    (64, incl. a "void" block that is just a hole in the ground) all rightly not generated; the
    extra road shapes (variants 1–5) of the tube roads, `StadiumPlatformRoad` and the tube ring
    checkpoint load fine; supports rightly not generated; the smart road shapes never used
    (variants 0 and 1: road onto grass, grass → road → grass) need grass-driven routes → Later;
    the pylon and clip pieces show nothing in-game.
    - **Terrain pieces placed alone crash the game on load** (dirt, dirt border/clip/hill, grass,
      grass clip, pool, water, water clip at the heights of the user's dirt map, each without
      neighbouring terrain). The user: "probably just broken terrain, ignore it". Terrain needs
      whole, consistent patches (Later, "Dirt track generation"); never write terrain blocks alone.

137. **Every block is accounted for in the data, not by a separate "deferred" status** (task 9.14;
    user, session 40: "I'm not sure we need an explicit test for that. As long as every block is
    noted as added / not added and with a reason, that's fine for me").
    - `Stadium.coverage.json` now covers every block of the game data (`tmnf-blocks.json`, 308), not
      only the survey's: 12 blocks in none of the user's maps got entries — reason `no-model` (new)
      for `PylonStadium` and the 10 road/terrain clip pieces (no model of their own, show nothing
      when placed), `decoration` for `StadiumFabricStraight1x1Air`.
    - New list `unusedVariants` in the coverage file: smart road variants the catalog leaves out,
      with a note. Variants 0 (no road ends) and 1 (one) of `StadiumRoadMain`, `StadiumRoadDirt`,
      `StadiumRoadDirtHigh`: for grass-driven routes, Later (decision 136). The test checks that
      every variant 0–5 of each catalogued smart road block is catalogued or listed there.
    - Catalogued blocks the generator never picks on its own say why in their description: the
      catalog script appends "Not generated: …" for junctions/crossings (decision 127), the thin
      platform set (decision 130) and the wavy dirt (dirt terrain, decision 135; the "bumps not
      modelled yet" wording was out of date); the wallride and loop prefab parts (hand-kept
      entries) say "Only placed as part of the … prefab". The test checks every weight-0 block
      except the ones the generator places another way (start, finish, area borders, ring
      checkpoints).
    - Pending entries keep their task (tubes 10.4, `PlatformToRoad` 10.1); Later topics are named in
      the notes (multilap, grass checkpoint, dirt terrain). No test forbids pending entries.

138. **Faster generation and tests, the same tracks** (task 11.3; user, session 41: "speed
    improvements at every point … generation quality or test quality shouldn't be negatively affected").
    Every change keeps the generator's output byte-identical (no version bump); checked on 16
    specs (all types, 30 and 60 s) against the ones before, and a fingerprint of 3,790 area layouts.
    - **Core is optimized in Debug builds** (`<Optimize>true</Optimize>` in its csproj): `dotnet test`
      builds Debug, and unoptimized code made the suite over twice as slow. Cost: fewer locals
      visible when stepping through Core in a debugger; nobody does that here.
    - **A jump only lays out area layouts it can land on** (straight, no checkpoint): the others
      are still drawn (same random numbers), not laid out; the walk dropped them after laying them out.
    - **Layouts are laid out side by side** (`LayAll`): `Lay` uses no random numbers, so an area
      pick draws all its layouts first, lays out the new ones in parallel, then puts them into the
      cache in order, the first of equal ones kept, just as one after the other. Output doesn't
      depend on the number of cores.
    - **Candidates' cells are worked out when read** (`Placement.PlaceLazily`, each shape's turned
      minimum cached per walk): most candidates are never kept, and an area's shape has thousands of cells.
    - **Plain-loop fixes, no behaviour change**: `Lay`'s lists sized up front and its shape built
      without LINQ; the band sweep marks each cell once (both coordinates only grow or only shrink
      along a sweep, so the next cell is predicted and checked with the same arithmetic); the
      physics' centre line sized up front and reused per thread (it was a large object each
      simulation, and the GC then ran full collections); `SurfaceAt` binary search (S never
      decreases); launches looked up once per piece, not per point.
    - **Tests**: `RandomGeneratorTests` generates each (seed, time) once (three tests checked the same
      ten tracks); its determinism test keeps two fresh runs. `TrackTypeTests.SameSeedAndType_SameSpec`
      compared a cached track with itself; it now compares against a fresh run.
    - Tried and dropped: GC settings (server GC, bigger gen0 or large-object threshold: no gain
      after the fixes), reusing `Lay`'s point lists per thread (less garbage, no faster: the full
      collections come from the growing layout cache), generating the test's fullspeed seeds in the
      background (slower: oversubscribed cores). Not done because it would change tracks: laying
      out an area's layouts lazily (the shuffle needs their count), incremental physics (the
      backward braking pass reaches the whole track).

## Session 42 — task 10.1: dynamic prefabs, draft (2026-09-30)

139. **Phase 10 is one PR, one kind of stunt element per session, after a survey of every
    kind** (user, session 42: besides wallrides there are quarter-pipe "loops" with gaps in "a
    huge variety of ways", switching pipes, gaining or losing a level; "map all the kinds of
    commonly occurring prefabs … one prefab per session"). The survey of the user's 453
    Stadium maps and replays (throw-away dump + Python, method in
    [dynamic-prefabs.md](dynamic-prefabs.md)) tags each replay sample by what the car is on
    (quarter pipe / wall, loop, tube, ramp, hole, ring, air) and groups elements between
    plain driving. Quarter pipes are the backbone (~1,300 elements in ~200 maps: wall
    U-turns, rides along a pipe, pipe to pipe over a gap / ring / tube). Full-speed wallrides
    are big (a U-turn ~9 cells across at 500–700 km/h, 9–11 levels high) and keep speed
    (exit ÷ entry median 0.93, p10 0.80), with no top entry speed up to 1,000 km/h; the
    fixed radius-2 road layouts are the slow exception. The framework proposed there (parts
    as catalog data, one layout rule per kind in code, stunts as area path steps, measured
    table physics) and the new tasks (10.2, 10.5–10.8) wait for the user's review; nothing is
    built yet.
140. **The user's review of the dynamic-prefabs doc** (task 10.1, session 42) —
    - **Arrangements and driving come from the replay data, not reference maps:** "how they
      are built (i.e. wallrides) is mostly the same, and depends on speed too a bit"; each
      kind's task measures how it is built and driven per speed in the user's collection
      (decision 63 still holds: facts from the user's maps, not worked out by Claude).
    - **Physics uses the typical (median) speed loss**, not the 10th percentile: "how much
      speed you lose depends on how you drive it, and bad driving should not be the
      baseline." A deliberate exception to the safe-side margins elsewhere (e.g. decision 91).
    - **The fixed `wallride` prefab is removed and remade** from the new parts ("a really bad
      stopgap"), with its layouts, tests and the approach/departure rules made for it.
    - **Kinds:** the survey's list is enough to start; the user checks every kind at the end
      (task 10.9).
    - **Stunts are steps on a platform area's path** (option A, "sounds better"), not pieces
      of their own: they share the area's floor, width and border, and join without new
      rules; road tracks reach them through a platform-to-road piece and a short area.

## Session 42b — task 10.2: stunt parts in the catalog (2026-09-30)

141. **The platform area's stunt parts, and which way they face, come from the user's maps and
    replays** (task 10.2) — measured over the 358 Stadium maps and 321 replays with the throw-away
    dump of 10.1:
    - **Only the circuit quarter pipe belongs to the area.** `CircuitLoopStart` has `CircuitBase` at its
      own y in front (4,882 of its quarter pipes). `PlatformLoopStart` stands beside roads,
      `PlatformToRoad(2)` ramps or open ground instead: a road-level part. It is left out of the area's
      parts (the doc's "both quarter-pipe sets" was wrong), and it stays in the catalog for road stunts.
    - **Facing:** in the replays the car in a quarter pipe's cell moves to the cell's South edge as it
      climbs (block's own frame; median −0.24 / −0.39 / −0.45 cell at levels 2 / 3 / 4). So the ramp
      faces North, the floor side, and the walls on top are ridden on their South edge (−0.45 at
      every level). `PlatformLoopEnd` runs the other way: South edge low down, the front (+0.19) at its
      top level. It curls over, so it is the `top` piece, not a wall.
    - **Stacking:** walls and the loop end stand directly on the pipe, at its height (+5; +4 on the
      4-high platform pipe), turned the same way (`LoopEnd` 2,294, `Wall4` 1,159, `Wall1` / `Wall2` /
      `WallPub2` 627–663 times; other offsets under 100). So the wall level is not a field: it is the
      pipe's height. GTCurve3 corners mostly start at that level too: of 441 corner stacks (the lowest curved wall)
      beside a `CircuitLoopStart`, 304 stand right at its top (+5); the rest stand higher, on straight
      walls. How corners are placed is the wall bay's layout (10.5), measured there.
    - **Not in the data yet:** how corners are turned and joined to the pipe rows is the wall bay's
      own layout (10.5), measured there. `WallPub2` is listed as a 2-high wall beside `Wall2` (the same
      shape, an advert face); the layout may pick either.

## Session 42c — task 10.5: wall bays (wallrides) (2026-09-30)

142. **A wallride is a walled turn of a platform area, built as the user's maps build it; the fixed
    wallride prefab is removed** (task 10.5, generator 0.38.0). Measured over the user's 358 Stadium
    maps and 321 replays (the throw-away dump of 10.1):
    - **Shape:** of 654 wall U-turns, most go round an **L-corner** (two quarter-pipe rows at 90°, the
      curved wall between them; ~340), ~100 round a three-sided bay (two corners). In all 342 corners
      with circuit quarter pipes on both sides, in the corner's own frame the rows stop two cells
      before the corner square, and the radius-3 curved wall (`GTCurve3Wall*`, 5 cells of 3 × 3) covers
      those cells of both rows and the diagonal cell, at the pipes' height (+5), nothing below it; the
      floor fills the corner. So a walled turn = the turn's outside filled out to a square corner, pipe
      rows in the ring along its two outer sides (facing the floor, the wall on top), the corner wall of
      the same height at the corner. `runIn` / `runOut`: the rows run on beside the straights before and
      after (the car hugs the wall 8–14 cells before the corner, 0.2–2.8 cells from the pipes).
    - **How it is driven** (76 replay runs round such corners): a 90° corner, taken at 400–750 km/h in
      about 3.3 s (the wall run included), peaking 47–50 m up whatever the wall's height (just onto the
      wall layer above the 5-level pipe; so the wall height is a look, not a physics input). Exit ÷ entry
      p10 / median / p90: 0.90 / 0.95 / 0.99 (0.93 at 700+). Slowest entry that made it: 399 km/h (next 448).
      No top entry speed: the full-speed wallrides of these maps are taken at up to 1,000 km/h; the old
      fixed layouts' problem was their radius-2 walls, which real full-speed maps hardly use.
    - **Physics** (a table model, as for banked curves, decision 90): on the walled turn's line points,
      and where the racing line bends into it and out of it on the same piece, there is no grip limit (the
      wall holds the car); round the corner the car keeps `wallExit` = 0.95 of its speed (the median: the
      user, "bad driving should not be the baseline"), losing it evenly in v²; it must enter at
      `minEntrySpeed` 399 × the 1.1 margin. Both sit on `circuit-quarter-pipe` in the physics table. The
      car's climb up the wall isn't modelled (the line stays flat): the timing uses the floor's quarter
      arc, a little short of the real path. (The line now rides the wall: decision 149.)
    - **Generator:** fullspeed weighs `circuit-quarter-pipe` 10 against the area's 30: a third of the
      turning layouts drawn are walled, when the car is fast enough (439 km/h), also where a flat turn
      would be too wide to lay at all. Half are a corner, half a U-turn of two corners with 1–4 cells of
      wall between; runs of 3–8 cells; the turn as tight as the band allows (width + 1); the wall by how
      often the maps stand each on the pipes (loop end 2,294, Wall4 1,159, Wall1 663, WallPub2 660,
      Wall2 627). No other type draws any random number for it, so their tracks are unchanged.
    - **The fixed wallride prefab is removed** from `data/prefabs` (user: "a really bad stopgap") and
      from fullspeed's weights and `minShare` parts (walled turns count as area). The approach/departure
      rules made for it stay as a prefab feature (a loop's run-up, 10.3, may want them); the old prefab
      is kept in `testdata/prefabs/` for their tests and the older test specs that hold it.
143. **In-game test of the wallride demo: forced, no loop-end or 1-high corners, advert walls are signs**
    (user, session 42; the fixes are task 10.5b, details in `docs/handoff/wallrides-10.5.md`) —
    - a wallride must not be avoidable on the floor ("you are typically forced to take the wallride");
      the square-corner fill of decision 142 lets the car turn flat;
    - `platform-loop-end` on the pipes ("upper quarter pipes") is wrong for corners: the car can't get
      from its curl onto the corner wall ("misplaced and very hard to get on"), which needs straight
      walls reaching up to it. The loop end belongs to quarter-pipe loops (10.7);
    - a 1-high corner wall alone is "much too precise" (as in decision 66: only as an extension or 2–3×);
    - `WallPub2` is not a random wall: in real maps the advert walls are almost always arrows showing
      where to go, mainly in double-thick quarter-pipe loops (left or right?), so 10.7;
    - the U-turn with 4-high walls was "the best one so far".

## Session 43 — task 10.5b: wallrides after the first in-game test (2026-09-30)

144. **Walled turns are forced, stacked to a height, and use plain walls only** (task 10.5b, generator
    0.39.0; the fixes for the in-game test of decision 143). Measured again over the user's 358 Stadium
    maps, in the 82 `GTCurve3Wall*` corners with circuit quarter pipes on both sides, in the corner's
    own frame:
    - **Floor:** a lane along each pipe row, 1–2 cells wide (the cell next to the row is occupied in
      97 %, the next one in 87 %, often a border, then 45 %); the corner's inside is empty, and where
      the two lanes would cross, the cell next to the corner (74 %) and the one diagonally inside it
      (69 %) are empty, the two beside them floor (~70 %): the lanes touch only at cell corners. So
      the layout no longer fills the turn's square: the straight before runs on as a lane to the
      corner, the straight after starts back from it, both as wide as the band; in their crossing
      square the diagonal from the turn's inside to the corner is left empty (no floor, and no border
      piece, else the border's notch rule would fill it again), and so is the turn's inside (its line
      points lay no band). With a 2-wide band that is exactly the measured shape. The car can't turn
      on the floor; it must ride the wall. The racing line and physics are unchanged (the line still
      runs the floor's quarter arc, now over the void: the car is on the wall there).
    - **Walls:** 62 of the 82 corners are 4 high (2: 2, 3: 7, 5: 6, 6: 4, 8: 1), stacked from the
      1/2/4-high pieces highest first (Wall4 + Wall2, Wall2 + Wall1, GTCurve3Wall4 + GTCurve3Wall2);
      the straight walls beside a corner are as high as it in 70; none of the pipes next to a corner
      carries the loop end. So the spec's `wall` is now the wall's **height in levels** (was a block
      id), at least 2 (a 1-high corner is too thin to ride, decisions 66 and 143); the layout stacks
      the area's walls and corners to it, highest first, which is why no two walls or corners of an
      area may be the same height. Fullspeed picks the height by the counts above.
    - **The loop end is no wall:** `platform-loop-end` stays the area's `top` for quarter-pipe loops
      (10.7), but a walled turn can't use it (its curl kept the car off the corner wall).
    - **The advert wall is a sign:** `platform-wall-pub-h2` moves from the area's stunt `walls` to a
      new `signs` list (catalog schema, task 10.5b): in real maps it is an arrow showing which way to
      go, mostly in double-thick quarter-pipe loops (10.7), not a plain wall.
    - **User (session 43):** the U-turn's size "felt okay" (kept as tight as the band allows); plain,
      tech and dirt tracks must get wallrides again in this phase (task 10.5c, with the road-level
      `platform-quarter-pipe` set), this task staying on platform wallrides.
145. **PROVISIONAL — at a walled turn the lanes stop before the corner square; walled turns need a 2-wide band** (user,
    session 43, generator 0.40.0; "option 2 … I'll have to verify if that's what's truly best later, but
    the way it is now isn't great") — decision 144's floor (the lanes running on to the corner, only the
    crossing's diagonal empty) is the most common real shape, but in-game it still reads as floor to
    turn on. The user, from downloaded maps: "many just have no floor at all past the last quarter pipe,
    and basically let the last platform piece run into air with no wall". So the lane beside the first
    pipe row ends at its last pipe, the lane beside the second row starts after the corner wall, and the
    whole square where they would cross is empty, without border pieces. That leaves no gap in the wall
    only for a 2-wide band (wider, a lane would end short of its pipes; a 1-wide band's straight before
    reaches beside the corner wall), so a walled turn needs a band 2 cells wide (the maps' lanes at
    corners: 1–2 cells), and the generator lays walled layouts 2 wide. The user may still change the
    shape after the next in-game test.
    - **This is temporary, not settled.** The corner floor is being worked out step by step with the user
      (user, session 43: "this is a process and not a get-it-right-instantly kinda thing"). It stays up to
      the user's judgement and further elaboration: don't treat this rule (nor the 2-wide band it forces)
      as fixed, don't build further features on the assumption that it stays, and ask the user before
      changing the corner floor again or declaring it final.

## Session 44 — task 10.5d: wallrides after the second in-game test (2026-10-02)

146. **Walls step down away from the corner; corners are 2–4 high** (task 10.5d, generator 0.41.0; the
    user on demo 2: "much too high" for the 6-high corner, and walls "should 'go down' as the run-out /
    run-in progresses away from the actual wallride"). Measured in the 82 corners with pipes on both
    sides (`docs/handoff/tools/wall-taper.py`): the 0–2 pipes next to the corner are mostly as high as
    it, then the wall drops one level per pipe to a bare pipe (`4 4 4 4 3 2 1 0`), rows 6–11 pipes long.
    So the pipe j cells from a row's far end carries a wall min(h, j) high, and a row needs h + 1 pipes
    (validated). The corner itself stays at h ≥ 2 (decision 143). A row shared by two walled turns (a
    U-turn joined by a straight wall) stays full height. In the replay the car used only 1–1.5 levels of
    wall at 520–575 km/h, so the generator picks corners 2, 3 or 4 high (by the maps' counts, 4 mostly),
    no longer 5, 6 or 8 (the spec still allows them), and sizes each free row to 2–6 full-height pipes
    before the taper. The user (demo 1 of this session): "Wall tapering looks really good! That demo is
    actually properly drivable now".
147. **A U-turn is a smooth 180°: two corner walls side by side, no wall between** (task 10.5d; user:
    the joined U-turn is "still just a huge monstrosity", cut out the middle; after demo 2: "drop the old
    U-turn, use only the smooth 180°, this is better"). Of 104 pairs of corner walls forming a U in the
    user's maps, 70 touch (`bays.py`). The band model can't bring two quarter turns that close (a 2-wide
    band needs turns of size 2+, so the corners end up 6+ cells apart), so it is its own option of a
    walled turn, `"uturn": true` (spec format changed for it), size 3 (the corner walls'). The line comes
    back on a lane right beside the entry lane: it shifts 2·(band cells on the turn's side) + 1 cells, so
    the exit lane's band lies exactly beside the entry lane's whatever the band's offset, together the 4
    cells inside the U. Both lanes stop at the U's end (as at corners, decision 145, provisional), the
    2 × 4 cells inside the two corner walls are empty, and the line runs a half ellipse reaching 2.5 cells
    past the lanes' end (the car on the walls; a stand-in until the wall path is modelled, 10.5d step 3).
    The whole half turn is on the wall (no grip limit, the pipe's `wallExit`). The generator lays it for
    half its walled layouts instead of the joined U-turn, which it no longer lays (the spec still reads it).

## Session 45 — task 10.5d: a wallride can't be driven round (2026-10-05)

148. **No floor, border piece or quarter pipe joins a wallride's entry and exit** (task 10.5d, generator
    0.42.0; user: "the wallride shouldn't be circumventable, i.e. there shouldn't be any platform area
    connecting the exit and entry platforms … keep in mind that wall pieces also offer (very slim)
    drivable area … I know there are also cases where the ground IS connected, but I want it not to be
    since it's a prefab anyway"). In demo 2's layout the lanes of a corner touched at a cell corner and
    the border ring put one piece (an inner corner) against both lanes; the smooth 180°'s lanes lay
    side by side, 4 cells of floor.
    - **The user's maps** (`docs/handoff/tools/conn.py`, `ucon.py`, run on the extracted maps): of 78
      corners with both lanes, the floors join somewhere in the 19 × 18 cells round the corner in 42
      (often far round, through other parts of the map), touch only at a cell corner in 23, and are apart
      in 13. The separate ones stop one lane (or both) short with its own border, so no border piece
      touches both floors (e.g. a lane ending 2 cells before the corner, the other running on to it). Of
      the 17 smooth 180°s with pipes on both sides, the clearest pattern (5, and 3 more with border walls
      between the lanes) is floor, border, border, floor between the pipes (`P#||#P`): each lane's inner
      cell a border wall, two back to back; the rest vary (one lane only, roads, open floor).
    - **The rule** (checked for every walled turn, `DrivenRound` in `AreaLayout.cs`): from the floor
      before the turn (the line's last floor cell before it), the floor after it (the first after it)
      must not be reachable through the area's floor and slopes, its border ring (the border pieces are
      banked walls the car rides 5–8 m up, decision 95) and its quarter-pipe columns, cells joining side
      by side or at a corner. Only two border pieces next to each other don't join: back to back they are
      two walls (the maps' 180°s). The corner walls themselves are the ride.
    - **Corners**: each lane stops one cell earlier than in decision 145 (the first lane a row before its
      last pipe, the second a column after the corner wall's), and the turn's inside cell between the two
      lane ends is empty too, so the lanes' border pieces only meet back to back. The pipes beside the two
      new empty cells face air. The turn's start and end points are no longer banded (their band slanted
      into the turn's inside).
    - **Smooth 180°**: the band's second cell must lie on the side the U turns to; the lanes' inner cells
      become border walls back to back for as long as both lanes run side by side, and one row on where
      one ends first, so each lane's floor is the cell beside its pipes and the line runs on it (on the
      other side the line would run on the borders, refused). The generator already tries both band
      offsets, so it finds the one that fits.
    - Decision 145 (the corner floor) stays provisional; this only makes sure no floor joins the lanes.

## Session 46 — task 10.5d step 3: the line rides the wall (2026-10-05)

149. **A walled turn's line is the car's measured path on the wall** (task 10.5d step 3, generator 0.43.0).
    Measured in the user's replays (`docs/handoff/tools/wallpath.py` + `wallpath-stats.py`, on `eps.json`
    from `ride.py`): the 79 runs round radius-3 corner walls of decision 142, 31 of them cleanly from one
    row of pipes round to the other. In the corner's frame, with s = cells along the wall's face (0 where the
    curved wall starts) and the car's distance off the face:
    - far before the corner the drivers keep ~1.4 cells off the face (the middle of the floor cell beside
      the pipe), start up the pipe at s ≈ −5.5 (off 0.9), are on the wall (off 0.05) from s ≈ −1.5, ride the
      curve **0.04 cells (~1.3 m) off the face, at radius 2.96 about the corner square's inner corner**,
      peak at 47 m (p10–p90 42–53) half way round, leave the wall ~2 cells after the curve, are off the pipe
      ~5.5 cells after it and back at ~1.3 cells ~9 cells after it;
    - from 9 cells before the curve to 10 after it the path is 23.4 cells horizontally (median), 23.7 with
      the climb (+1.4 %), in 4.9 s. The old line (the floor's quarter arc about the turn's inside) was 20.9
      cells there, ~13 % short.
    - **The model** (`RideLine` in `AreaLayout.cs`): the band and floor are still laid from the floor's line;
      the line the physics drives leaves it: the wall's face runs along the pipes' outer side and round the
      curved wall (a corner: one quarter about the corner square's inner corner; a smooth 180°: two quarters
      about the middle of the U's end, the 3 × 3 corner walls side by side, with 2 × `out` cells of wall
      between them if the band is wider on the outside). The car is `WallHug` 0.04 cells off it from
      `WallOn` 1.5 cells before the curve to `WallOff` 1.8 cells after it, and moves over from its lane
      (`out` + 1.5 cells off the face) and back with a smooth step (no slope or curvature at its ends) over
      `WallBlend` 7 cells. With the line in the lane beside the pipes (1.5 off) that is the replays' path:
      24.1 cells over the same stretch (+1.4 % on their 3D path). Where the area ends closer than that, the
      moves are squeezed to fit (the line must meet the next piece's on the lane); step 4 (the exit drift)
      may change that.
    - **Physics:** the walled turn (no grip limit, `wallExit` kept evenly in v², the 439 km/h entry check) is
      where the car is over the pipes or the wall (less than a cell off the face): from where it starts up
      the pipe to where it is off it, as in the replays. The move from the lane and back is the turn's
      **ride** (`LineRides`): no grip limit there either, but the engine pulls as on the floor. The car
      drifts across there at full speed in the replays; the curve formula would have braked it to ~300 km/h
      for the move's bend. Two walled turns whose moves overlap (a U-turn of two corners joined by a wall)
      are one wallride (the car never leaves the wall).
    - The climb (+1.4 %) isn't added: the line stays flat. The smooth 180° had no clean runs in the replays;
      its path is the corners' path on its two quarters. **Checked afterwards** on the user's run of the demo's
      180° (session 46, 471 km/h in; "a rough baseline, not a perfect run"): round both quarters 2.96 cells from
      the U's centre throughout (the model exactly), on the wall from ~1.5 cells before the curve to ~1.3 after,
      peak 58.9 m (slower than the corners' runs: higher), 393 km/h at the top and 441 back on the floor (0.94 of
      the entry; `wallExit` 0.95). After the wall the car drifts diagonally across (~17°: off the face 0.5 at
      3 cells after the curve, 1.0 at 4.4, 1.5 at 6.4) and runs on across the lane. The model squeezed its return
      into the 5 cells before the area ended, a sharp S back to the lane: the exit drift and the room it needs
      are step 4.
    - **Effect:** the wallride demo's estimate goes from 14.9 s to 18.6 s (the user's run, with the collapsed
      U-turn, took 22.5 s): the car mounts the pipes earlier, so it accelerates less before each wall, and rides
      further round. The built map is unchanged. Fullspeed 0.43.0, seeds 0–39: 26 find a 30 s track (0.42.0:
      17), all with walled turns, 12 with a smooth 180°; fullspeed test seeds now **2 and 29**.

## Session 47 — task 10.5d step 4: room after a wallride (2026-10-05)

150. **A wallride needs room after its curved wall: the line must run straight 8.8 cells there** (task 10.5d
    step 4, generator 0.44.0).
    - **Measured:** the user's run of the demo's smooth 180° (session 47 upload, "only look at the 180°, …
      a rough baseline"; the same run decision 149 checked): the car leaves the wall ~1.3 cells after the
      curve heading 16.3° into the U's inside, steering neutral, and keeps that heading (−163.7° from 20.6 to
      21.6 s) across the 5 cells left to the finish, 0.75 cells over in 2.5 cells. It doesn't straighten up by
      itself. The 31 clean corner runs of decision 149 are back in their lane ~9 cells after the curve (the
      driver steers it back). Demo 2's "basically impossible" second-to-third wallride was the same drift
      with the next area's pipes 2 cells on.
    - **Rule** (`RideLine` in `AreaLayout.cs`): after a walled turn's curved wall (a corner: the corner square's
      edge; a smooth 180°: the lanes' end) the line must be straight for at least `WallOff + WallBlend` = 8.8
      cells (the modelled move off the wall and back into the lane, which matches the replays' ~9) before the area
      ends or turns, else `spec.invalid-area`. The move back is no longer squeezed into what is left. So a
      next wall, turn or area comes no sooner than that on either side. Not checked: the first corner of a walled
      U-turn joined by a wall (the car stays on the wall). The move onto the wall before it is still squeezed
      where the area starts close to it (no report of trouble there; the car can come over on the piece before).
    - **Why straight, not carried on:** carrying the drift into the next piece's line would make every piece
      after an area depend on it; room inside the area is what the user suggested ("give a walled turn room
      after it") and what real maps do (the drivers have the lane to straighten up).
    - **Join between areas** (demo 2's 1-cell lane offset): the model's line is continuous across a join and
      always on floor in both areas; with the car back on the line by the area's end the offset only narrows
      the lane, so no extra check.
    - **Generator:** the straight after a walled turn is at least 9 cells (`AreaLayouts.WalledRoom`, ≥ 8.8 for
      both corners and smooth 180°s). Fullspeed 0.44.0, seeds 0–39: 23 find a 30 s track (0.43.0: 26), 21 with
      walled turns, 6 with a smooth 180°. No two seeds have every feature the tests check: fullspeed test
      seeds now **28** (banked hairpin, two corners, a smooth 180°) **and 30** (single, full-width and deep
      turbos, a sloped turn, two corners, a smooth 180°); the checkpoints-inside-areas test uses seed **11**.
    - **Demo** (`testdata/specs/wallride-demo.spec.json`, map `demos/drift-room/demo.Challenge.Gbx`): the old
      route no longer fits on the map with the longer straights, and a corner straight after a smooth 180°
      always runs into the U's own entry lane (its outside walls face it), so the 180° comes last: a 14-cell
      run-up north, a 4-high right corner, west over a turbo, a 3-high right corner, south into the smooth
      180° (left) and back north to the finish; 9+ straight cells after each wall; valid, estimated 22.2 s.
    - **Checked afterwards** on the user's clean run of this demo (session 47, 22.94 s; "a human run, … just to
      cross-check any major inconsistencies"): the model estimates 22.2 s (−3 %). Speeds where the areas end: 495
      km/h (model 490), 546 (544), 557 at the finish (544). On the walls the car keeps 0.89–0.91 of its entry speed at
      the lowest (443 of 492, 506 of 557, 506 of 566) and is back to 0.97 on landing, as decision 142's runs. After
      each wall it lands heading 16–19° into the turn's inside and is straight again within ~3–5 cells, inside the
      9 cells of room. Peaks 64, 59 and 72 m (the 180° highest, as in decision 149's check). No change needed.
      User: "Looks good"; the 3-high corner "a lil slim but definitely doable"; the corner floor stays as it is.

## Session 48 — task 10.5c: road wallrides (2026-10-05)

151. **A road wallride is a prefab built by a layout rule: road → flat road-to-platform piece → road-level
    quarter pipes with no floor → radius-3 corner wall on the pipes' top → second row → road-to-platform piece →
    road** (task 10.5c, generator 0.45.0; user: "these wallrides … follow the same physics pattern as platform
    wallrides. The main difference is that they use a different quarter pipe, and attach to the sideways
    road-to-platform block"; the piece "isn't a ramp, it's a flat piece of road that transitions between them").
    Measured over the user's 358 Stadium maps and 321 replays, Nadeo's campaign maps among them (they come with
    the replays; dump with road-end sides, `docs/handoff/tools/dump/`, scripts `docs/handoff/tools/road-*.py`):
    - **Rows** (`road-rows.py`): 1,974 rows of `StadiumPlatformLoopStart`, 465 of them (159 maps) with
      `StadiumPlatformToRoad2`/`Mirror` in front. Of the 196 rows with that piece at one end and a curved wall at
      the other, 178 have it in front of the row's **two far pipes** (18 one), and in front of the other pipes
      **nothing**: no floor at all (decision 145's "floor running into the air", here the rule). Straight road runs
      on in line with the piece. Rows 5–9 pipes (6–7 most).
    - **Which piece** (`road-toroad-side.py`, road-end sides from the game data): `PlatformToRoad2` has the pipes on
      its left looking from its road end (161 vs 75), the mirror on its right (167 vs 77), as the catalog says; so a
      right turn goes in over `-2` and out over the mirror, a left turn the other way.
    - **Corner** (`road-corner.py`, `road-taper.py`): 185 `GTCurve3Wall*` and 83 `GTCurve2Wall*` corners stand on
      these pipes at their top (+4), in the corner's frame exactly as on circuit pipes (rows ending beside the curved
      wall's two ends, decision 142). Most corners have pipes on one side only (88 / 100 / 14 both); the second side
      varies (air, other stunts). The walls step down away from the corner as on the platform (`4 4 4 3 2 1`, decision
      146); corners mostly 4 high.
    - **Driving** (`road-drive.py`, `road-path.py`): 41 runs round radius-3 corners on these pipes (90° turns, 34
      maps): entry 374 km/h the slowest (Nadeo's D02-Race; next 435), median 552; out ÷ in p10 / median / p90 0.90 /
      0.98 / 1.02; peak ~46 m. The path is decision 149's: up the pipe from the lane, 0.04 cells off the wall at radius
      2.96 round the corner, back after it, drifting into the turn's inside. Radius-2 corners (8 runs) are slower
      only in Nadeo's maps (292, 311 km/h); left for later.
    - **The rule** (`RoadWallrides` in code; prefab-format.md, "Road wallride"): the prefab `road-wallride` has a
      `layout` (prefab format changed: kind `road-wallride`, the parts from the catalog) instead of variants; every
      combination of `turn` (left/right), `wall` (2–4), `run-in` and `run-out` (5–9 pipes) is built when the prefabs
      load (150 variants), so the validator, builder and generator use it like any prefab. The line is the platform
      wallride's (decision 149, the same constants), from and back to the lane's middle (1.5 cells off the pipes'
      outer side, the middle of the road-to-platform piece and the road): squeezed into a row shorter than the move,
      with straight road after the exit (`departure`, ⌈8.8 − run-out⌉ cells) for the room of decision 150. The shape
      also holds the air under the line up to the wall's top. A prefab's line is in its own grid and is placed with
      the piece (`PrefabVariant.Placed`).
    - **Physics:** `platform-quarter-pipe` gets `minEntrySpeed` 374 (× 1.1 = 411 km/h) and `wallExit` 0.98 from those
      runs (the user: same pattern as the platform; typical driving as baseline, decision 140).
    - **Generator:** weight 17 (the old fixed wallride's). Plain 60 s tracks lay one where the car is fast enough: 3
      of seeds 0–79 (5, 33, 39), since road tracks seldom reach 411 km/h (5 of 20 do at all). Tech tracks (capped at
      250 km/h) never can; the dirt type doesn't list it. No U-turns or radius-2 corners yet.
    - **Demo** (`testdata/specs/road-wallride-demo.spec.json`, `demos/road-wallride/demo.Challenge.Gbx`): a straight
      run-up with three turbos, a 4-high right wallride (7 / 6 pipes), three straights, a 3-high left one (6 / 6),
      three straights, finish; valid, ~485 and ~510 km/h into the walls, estimated 15.2 s.

152. **Road wallrides come in both radii TMNF has (2 and 3), as a smooth 180° too, and as often as the user's maps
    have them** (task 10.5e, generator 0.46.0; the user, session 48: radius 2 "works great"; "wallrides should be able
    to come in all possible radii (probably depends on the speed which one is best)"; U-turns: "really rare, but if
    it does exist in real maps, yes"; how often: "roughly as often as they appear in real maps").
    - **Radii:** the game has curved platform walls of radius 2 and 3 only (`StadiumPlatformGTCurve2/3Wall1/2/4`).
      Radius-2 corners stand on the road-level pipes like radius-3 ones, one cell tighter (rows ending beside the
      curved wall's two ends); 66 of the 229 road wallride corners in the user's maps. The car rides them 1.96 cells
      about the corner's centre in 30 replay runs (0.04 off the wall, as radius 3). The layout takes its radius from its
      corner parts; the prefab `road-wallride-r2` names the radius-2 ones.
    - **Physics by radius:** a road wallride's wall physics are its corner's, keyed by the lowest corner part (the
      radius-3 numbers move from `platform-quarter-pipe` to `platform-wall-curve3-h1`); radius 2: `minEntrySpeed` 292
      (Nadeo's C13-Race; next 311, then 407), `wallExit` 0.94 (median of 30 runs, 90° and 180°). So the speed picks
      the radius: from ~321 km/h radius 2 fits, from ~411 both.
    - **Smooth 180°** (`road-wallride-uturn`, layout `"uturn": true`): of the few road U-turns in the user's maps
      (`docs/handoff/tools/road-uturns.py`), the clear ones are two radius-3 corner walls side by side (FSR Prism,
      Nightmare Hawk), the lanes 2 cells apart with nothing between; the radius-2 pairs are one map's cluster (Wings of
      Speed), so radius 3 only. The second corner wall is the first's mirror image beside it; the car rides one half
      circle (2.96 cells about the middle of the U's end, as the platform's smooth 180°, decision 149) and comes back
      on the lane beside row B, leaving over the exit piece in front of its last two pipes. Physics as radius 3 (the
      46 road 180° runs: 416 km/h the slowest, 0.97 kept).
    - **How often:** the user's maps have 229 road wallride corners in 111 of 358 maps; the replays pass one every
      ~3.7 minutes of driving (85 runs in 313 min). Weight barely changes how often the generator lays them (the speed
      does: plain tracks seldom reach 411 km/h); radius 2 opens them to road speeds. Weights radius 3 34, radius 2 16,
      U-turn 3: 21 road wallrides in 80 plain 60 s tracks (seeds 0–79; 11 radius 3, 8 radius 2, 2 U-turns), one every
      ~3.8 minutes.
    - **Demos:** `demos/road-wallride-r2/` (a radius-2 corner at ~305 km/h, then one at ~430; spec beside it) and
      `demos/road-wallride-uturn/` (`testdata/specs/road-wallride-uturn-demo.spec.json`: a left smooth 180°, then a
      right radius-2 corner).

## Session 49 — task 10.5f: radius-2 platform wallrides (2026-10-05)

153. **A platform walled corner may use the radius-2 corner wall (`"radius": 2`); the smooth 180° stays radius 3**
    (task 10.5f, generator 0.47.0; the user, session 48: "add a 2-radius platform wallride", wallrides "in all possible
    radii, probably depends on the speed which one is best"). Measured over the user's maps and replays (dump of
    `docs/handoff/tools/dump/`; scripts `docs/handoff/tools/circ-r2-*.py`, `circ-corner-heights.py`):
    - **How common:** corner walls standing on circuit quarter pipes: 357 radius 3 in 158 maps, 139 radius 2 in 58. Their
      heights (radius 2): 1: 41, 2: 9, 3: 18, 4: 31, more: 32. The rows of pipes end right beside the curved wall's two
      ends, as at radius 3 (decision 142) and on road pipes (decision 152), one cell closer to the corner.
    - **Driving:** 31 clean replay runs round radius-2 corner walls on circuit pipes (peak under 100 m; 22 maps): entry
      slowest 306 km/h, next 374, 444; median 536; kept out ÷ in median 0.965 (p10 0.89, p90 1.02; 90° runs 0.93, n = 6).
      As the road's radius-2 numbers (292 / 0.94, decision 152), so a radius-2 platform corner's wall physics are its
      lowest corner part's (`platform-wall-curve2-h1`, unchanged; its notes say so), radius 3 keeps the pipe's (399 / 0.95).
      `AreaLayouts.WallPhysicsBlock` names the block for a radius.
    - **Layout:** the corner wall is the area's stunt corners of that radius (catalog: the platform area's `corners` now
      lists the radius-2 parts too; the rule "no two corners the same height" holds per radius, `AreaStunt.Radius` = the
      footprint's size). Its L covers the last ring cell of each side and the diagonal; the rows run on to beside it. The
      lanes stop **where they do at radius 3** (decisions 145, 148): one cell further, the two lanes' ends touch at a cell
      corner and the turn could be driven round. So the two pipes nearest the corner on each side face air. The car rides
      the wall at radius 1.96 about the corner square's inner corner (decision 149's model with the turn's radius; the road
      replays measured 1.96).
    - **Generator:** fullspeed picks the radius among those the car is fast enough for (radius 2 from ~321 km/h, 3 from
      ~439), weighted 357 : 139, then the height by that radius's counts (radius 2: 2: 9, 3: 18, 4: 31). A radius-2 wall
      is always a corner. The extra draw changes every fullspeed track. Fullspeed 0.47.0, 41 of seeds 0–47 tried: 30 find
      a 30 s track (0.44.0: 23 of 40), all with walled turns; 39 of their 59 walled corners are radius 2 (in 24 tracks),
      more than the 139 : 357 weight, since the car is often between ~321 and ~439 km/h where only radius 2 fits (before,
      no walled turn there); 7 tracks have a smooth 180°. Fullspeed test seeds now **44** (single and deeper turbos, two
      radius-2 corners, a smooth 180°) **and 47** (single, full-width and deeper turbos, a banked hairpin, a sloped turn, a
      corner); the checkpoints-inside-areas test uses seed **12**.
    - **Smooth 180° (open, task 10.5g):** of the "U pairs" of radius-2 walls, only 9 are real smooth 180°s on circuit pipes
      (4 maps; radius 3: 16 in 15). Two radius-2 walls side by side leave 2 cells between the pipe rows: two 1-cell lanes
      that touch (CCP#21) or two border pieces back to back (Sinn – Wah), both against decision 148 or the lane model. The
      user asked to copy the real maps; the choice between the two is theirs (they chose the first: decision 154).
    - **Catalog script:** `scripts/stadium-catalog.py` had fallen behind the catalog (decision 144's signs list, the advert
      wall's description and source were edited in the JSON only); it now rebuilds the committed catalog exactly, plus the
      radius-2 corners.
    - **Demo:** `testdata/specs/wallride-r2-demo.spec.json` (`demos/wallride-r2/`): the wallride demo (decision 150) with
      `"radius": 2` on its two corners; valid, estimated 22.3 s.
154. **A smooth 180° may be radius 2: two 1-cell lanes that touch, laid at the maps' rarity** (task 10.5g, generator 0.48.0;
    the user, on decision 153's two real layouts: "do build them but with the appropriate rarity factor … touching floor
    tiles are okay, since taking a 180 via a wallride is much faster than doing it on the ground anyway").
    - **Layout** (CCP#21's): `"uturn": true, "radius": 2`, size 2 (the corner walls'), on a **1-wide band**: the line comes
      back on the lane right beside its entry lane, the two lanes touching; pipes on both outsides as for radius 3; the two
      radius-2 corner walls side by side past the lanes' end (2 rows × 4 columns), the row of 2 cells inside them empty.
      No border walls between the lanes, and the "can't be driven round" check (decision 148) skips this turn only. The
      floor's line reaches size − ½ cells past the lanes (radius 3: 2.5, as before); the car rides the half circle at 1.96
      cells about the U's middle, with the radius-2 corner's physics (decision 153).
    - **Rarity:** smooth 180°s on circuit pipes in the user's maps: 16 radius 3, 9 radius 2. The generator now draws "corner
      or smooth 180°" first (half each, as before), then the radius among those the car is fast enough for: corners 357 : 139
      (decision 153), smooth 180°s 16 : 9. A radius-2 smooth 180° makes its area 1 cell wide.
    - **Exit:** the exit lane lies right beside the entry lane, so a path must turn away before the area ends (the next piece
      would hit the entry lane's border); the demo turns right after the 9-cell straight. The generator does the same: after
      the 9+ cells of room a flat turn away from the entry lane (sized for the car's speed, as its other area turns), and a
      run-up long enough that the exit and that turn stay beside it (they would otherwise reach back onto the piece before
      the area). It lays one only where the car can take that flat turn. Such areas are long (often 20+ cells), so many
      don't fit on the map: radius-2 smooth 180°s come out rarer than the 16 : 9 weight (fitting the user's "rare").
    - **Generator 0.48.0, seeds 0–95:** 64 find a 30 s track, 60 with walled turns: 94 corners (55 radius 2), 19 smooth 180°s
      (5 radius 2, in seeds 6, 48, 69, 80). Fullspeed test seeds now **6** (full-width and deeper turbos, a radius-2 corner,
      a radius-2 smooth 180° with its turn away) **and 68** (single, full-width and deeper turbos, a banked hairpin, a sloped
      turn, a corner); the checkpoints-inside-areas test uses seed **82**.
    - **Demo:** `testdata/specs/wallride-r2-uturn-demo.spec.json` (`demos/wallride-r2-uturn/`): three turbos, a 19-cell run-up,
      a left radius-2 smooth 180° 4 high, 9 straight, a right turn, finish; valid, estimated 15.1 s.

155. **Quarter pipes along a straight: a row of the area's pipes beside a flat straight step, in the border's place; the
    line and the speed are left alone** (task 10.6, generator 0.49.0).
    - **What real maps do** (throw-away survey of the user's 358 Stadium maps and 321 replays, as in task 10.1: pipe rows
      grouped by level, facing and adjacency; replay samples inside pipe or wall cells joined into rides): of the 472
      rides 10.1 counted as "along a quarter pipe" (turn < 60°), **~365 are not along a pipe at all**: the car drives
      head-on (median 80° to the row) into a quarter pipe with the loop end on it, climbs ~62 m, goes over the top and
      down another pipe facing the other way onto a level 1–6 levels away, still heading the same way (so the turn read
      small). Those are pipe loops (new task 10.7b, now 10.7, decision 156; the user: a pipe loop is "a quarter pipe loop that changes a level"). **Only ~75 rides in 60 maps
      really run along a row**: the car comes in at ~13° to it (median; p75 30°), at 335–620 km/h (median ~490), rides
      the pipe's lower part for ~1.3 s and 1–5 cells (climbing 0–27 m; some ride up a loop end on it to ~61 m), turns
      10–50° (median 28°) and **keeps its speed** (exit ÷ entry 0.9–1.1, median 1.0). The rows sit beside the floor at a
      bend's outside (the floor beside them runs into curved border pieces), or beside road-to-platform pieces on roads.
    - **The rows** (circuit pipes, not at a corner wall, no loop end on them: 489 rows in 158 maps): 1–8 pipes (median 2,
      p75 6), the floor beside all of them in half; on top bare 100, a 4-high wall 24 (the rest border walls, signs and
      decoration, not the area's walls).
    - **Spec:** `"pipe": "left"|"right"` on a flat straight step (no slope, sideways or not), optional `"wall": h` (any
      height the area's walls stack to). One pipe per cell of the step, in the column just past the band's edge, at the
      floor's level, facing it (the walled turns' `Pipe`, now shared); the cells must be free. The border treats them as
      stunt cells (none there, closing round the row's ends). A step, not a separate piece, as for walled turns (review
      of 10.1).
    - **Physics: none.** The line stays on the band. The replays keep the speed (median 1.0) and the line along the
      floor is what the car would take anyway; modelling the brush (a few degrees of extra turn) would only matter for
      turns too tight for the floor, which walled turns cover. So a row is safe to add anywhere it fits.
    - **Generator:** for an area without a walled turn, a fifth as often as the type weighs the area's pipe against the
      area (fullspeed 10 : 30 → 1 in 15; no random number drawn otherwise, so the other types are unchanged), one
      row: on a plain straight step next to a turn on the floor (not banked, sloped or walled), on the turn's outside, or
      in a straight area on any plain straight step and either side; the wall 0 or 4 high, 100 : 24.
    - **Rarity** (the user: "if it's much more often, it should be toned down"): at the walled turns' rate fullspeed laid
      111 rows to 116 walled turns in 58 tracks; the user's maps have ~56 circuit rows of 2+ pipes with floor beside
      all of them to ~311 walled corners, and their replays ride along a row ~75 times to ~406 wallrides: ~0.18 each.
      So rows are drawn 5 times rarer (`PipeRowRarity`).
    - **Generator 0.49.0, seeds 0–95:** 61 find a 30 s track (64 before), with 22 rows (2 with a wall) to 130 walled
      turns. Fullspeed test seeds now **14** (single, full-width and deeper turbos, a radius-2 corner, a radius-2 smooth
      180° with its turn away, a checkpoint in an area, a row) **and 23** (two banked hairpins, a sloped turn, a corner,
      two rows); the checkpoints-inside-areas test uses 14, the bank test now accepts several banked hairpins.
    - **Demo:** `testdata/specs/pipe-row-demo.spec.json` (`demos/pipe-row/`): three turbos, 8 bare pipes on the
      outside of the straight before a right turn of size 7, 6 with a 4-high wall on the outside after it; valid,
      ~570 km/h, estimated 11.2 s.

## Session 51 — task 10.7a: lane-swap pipe loops (2026-10-06)

156. **Pipe loops are three variants; the first, the lane-swap loop, is a 2-cell straight step of a 1-wide area, built
    and driven as the user's maps** (task 10.7a, generator 0.50.0; the user, session 51: the old "pipe to pipe" and
    "pipe loops" tasks "are kind of the same thing, but not": same-level loops 2 wide where the car swaps lanes mid-loop;
    a single-wide pipe hit head-on, a gap above it, the other three quarters completing the loop and the car coming back
    through the gap higher up; the same driven in reverse; the gap loop also 2 wide, rarer). Measured over the user's
    358 Stadium maps and 321 replays (dump of `docs/handoff/tools/dump/`, scripts `docs/handoff/tools/loops/`):
    - **Finding them:** a column is a stack of stunt parts in one cell (pipe, walls, loop end). Every pair of loop-end
      columns facing each other one cell apart (lateral offset 0–3) that a replay ride touches both of is a loop. The
      pipe's floor side (measured from the `CircuitBase` beside 1,400–1,600 pipes per direction): North → +Z, East → −X,
      South → −Z, West → +X, as the catalog's facing. Rides through a loop end: 259 lane-swap loops (123 maps), 56 gap
      loops up and 18 down 1 wide (41 / 14 maps), ~19 up and ~5 down 2 wide. The variants match the user's account.
    - **Lane-swap template** (`tmpl.py`): 255 of 256 have a 2 × 2 roof of four loop ends at one height: the entry
      pipe (+ loop end) in the entry lane's second row facing back, the exit pipe (+ loop end) one cell back in the next
      lane facing on, a lone loop end over each lane's floor beside the other lane's pipe, facing as that pipe. Lanes:
      before the loop the entry lane is floor (~70 of 123) and the next lane mostly nothing or a border; after it the
      same mirrored (`around.py`): 1-cell lanes. So the step needs a 1-wide band and is exactly 2 cells.
    - **Levels:** the roof is always level; the exit floor differs by the walls stacked under one loop end
      (`PlatformLoopStart`, the 4-high road-level pipe, stands one level higher than `CircuitLoopStart` for the same
      floor: `0C 5E | 1po 5Eo` is a same-level loop). Exit − entry level over 256: 0: 67, +1 22, +2 67, +3 8, +4 31,
      +5 3, +6 3, −1 7, −2 24, −3 3, −4 5, −5 4, −6 6. The spec's `"climb"` is that wall (under the entry pipe's loop end
      going up, the exit pipe's going down); the generator draws it by these counts.
    - **Driving** (`drive.py`, `steppath.py`): 259 runs, entry slowest 304 km/h (''FSE – Momentum,
      it made it), next 336, 339, median 553; kept out ÷ in median 0.84 (p10 0.80, p90 0.91); the ride ~1.6 s, peak ~67 m
      over the entry. Over the step's two cells (entry lane cell to exit lane cell) the car drives 272 m (median of 204
      runs, p10 256, p90 293; 2.1 s), while the area's line crosses them in ~66 m.
    - **Physics:** the loop is ridden like a walled turn's wall (`LineWalls`), with the area's stunt `top`
      (`platform-loop-end`) as the block: `minEntrySpeed` 304 (× 1.1 = 334 km/h), `wallExit` 0.84, and a new physics
      field `wallPath` 272 m: each line step on that stunt counts wallPath ÷ the run's line length longer for the time and
      metres (else every loop came out ~1.5 s short; the user compares estimates in-game, decision 150). A climb is taken
      smoothly across the step (no crest flight on a wall or loop point: the simulation now skips the crest check there).
    - **Layout** (`AreaLayouts`, `"loop": "left"|"right"`): the line moves over one lane as a half cosine across the
      step; the two lanes' cells are the floor at their levels, the pipes stunt columns (no border), the lone loop ends'
      air up to the roof's top part of the shape. Two loops may follow each other.
    - **Generator:** a straight area (no walled turn, no floor turn) of a type that weighs the area's loop end becomes a
      1-wide lane with a loop (1–4 straights, the loop, 1–4 straights), as often as that weight against the area's,
      where the car enters fast enough; no strip, slope, checkpoint or pipe row in it. Fullspeed weighs it 4 (at 10
      seeds 0–95 laid 138 loops to 83 walled turns; the user's maps ~0.6 loops per wallride: 259 rides to ~406, 256
      loops to ~520 corner walls). Drops are rarer than in the maps: most fullspeed areas lie 2 levels above the ground.
      At weight 4, seeds 0–95: 89 find a 30 s track (61 at 0.49.0: a loop's 2 s fill time cheaply), 81 loops in 66 tracks
      to 117 walled turns (0.69 per walled turn), climbs 0: 23, +2: 31, +4: 10, drops 6. Fullspeed test seeds now **1, 72
      and 87** (each with a loop that climbs; 1 also a radius-2 corner and a checkpoint in an area, 72 a banked hairpin and
      a sloped turn, 87 full-width turbos; all a row of pipes); the radius-2 smooth 180° check uses seed **25**.
    - **Demo:** `testdata/specs/pipe-loop-demo.spec.json` (`demos/pipe-loop/`): three single turbos on a 1-wide area,
      a loop to the right at the same level, five straights, a loop to the left climbing 2 (a 2-high wall under its
      entry loop end), four straights, finish; valid, estimated 13.3 s.

## Session 52 — task 10.7b: gap loops up (2026-10-06)

157. **A gap loop up is a 2-cell straight step of a 1-wide area: the front pipe's column has a one-level gap over a
    dead-end road, the exit pipe stands one cell back over the entry floor on another, as the user's maps build it**
    (task 10.7b, generator 0.51.0). Measured over the user's maps and replays with the 10.7a scripts plus `gapcols.py`,
    `gapsig.py`, `gapclass.py`, `gaparound.py` and `gapdrive.py` (`docs/handoff/tools/loops/`):
    - **The build** (gap loops up 1 wide, 53 structures in 42 maps): the front column is not "a bare pipe, a gap, a lone
      loop end" as the stunt-parts-only count (`tmpl.py`) suggested: the levels between are walls (`PlatformWall…`, or
      1-high `PlatformWallBorder`s) except where a **dead-end road** (`RoadMain` variant 1, facing as the front pipe, 41
      of 41) runs through it; that opening (often with one empty level over the road) is the gap. One cell back over the
      entry floor the exit pipe is the **road-level `PlatformLoopStart`** standing on its own dead-end road (facing as the
      pipe: 42 of 42), the two roads' ends facing each other; both loop ends at one height, the exit pipe's road level + 4.
      The floor the car lands on starts right past the front column, one level below the road (the platform sits a level
      under a road), nothing beside the columns at the upper level. With a circuit front pipe and platform floors both
      sides (27 of the 53): climb 5 (one level of wall or border under the road) 11, 6 (a 2-high wall) 15, 8 1, 14 1;
      over the road one empty level then a 2-high wall (7) or a 3-high wall (7) or borders. Laid: the circuit pipe, walls
      (the area's, highest first) up to the road at climb + 1, the road, one level of air, a 2-high wall, the loop end.
    - **Catalog:** `road-dead-end` (the smart road's variant 1, one road end North; the survey: joined North in 1190 of
      1676 placements), weight 0, removed from `unusedVariants`; the platform area's stunt gets `gap`: `pipe`
      `platform-quarter-pipe`, `road` `road-dead-end`. The catalog script's road weights still share among variants 2–5,
      so no other weight changed.
    - **Spec:** `{"straight": 2, "loop": "gap", "climb": k}` (`loop` is now `left`, `right` or `gap`), k ≥ 5 with the
      Stadium pieces (the wall under the road must stack); a straight step must follow (the landing). Driven down (10.7c)
      is refused for now.
    - **Driving** (`gapdrive.py`, 44 runs in 33 maps, from entering the cell under the exit pipe to reaching the landing
      cell): entry slowest 352 km/h (The Great Space Coaster; next 378, 401, then 455), median 572; kept 0.80 (p10 0.76,
      p90 0.84); path 302 m (p10 291, p90 311), 2.3 s; the car peaks ~110 m above the entry floor.
    - **Physics:** as a lane-swap loop's (decision 156), keyed by the gap loop's own part, the exit pipe
      `platform-quarter-pipe` (no other use of its physics: the road wallride's are its corner's): `minEntrySpeed` 352
      (× 1.1 = 387 km/h), `wallExit` 0.80, `wallPath` 302 m. The line runs straight on across the two cells, rising
      smoothly (no crest flight on the loop).
    - **Borders:** the cells beside the front pipe border the entry floor at its level (they also touch the landing's
      corner); the landing's own border starts past the front column (the user's maps: nothing beside the columns at the
      upper level, floor or border at the lower).
    - **Generator:** the lane-swap loop is drawn as before (the user: it is at the right frequency); only in a straight
      area that gets none, a gap loop: the type's weight of the exit pipe against `GapLoopRarity` (3) × the area's, where
      the car is fast enough, its climb by the counts above (5 11, 6 15, 8 1). Fullspeed weighs the exit pipe 1. The
      rarity is needed because the search keeps gap loops readily (2.3 s each of the wanted time): drawn ~0.22 per lane-
      swap loop (rarity 1) they came out 0.59 per lane-swap loop and pushed lane-swap loops down to 0.56 per walled turn
      (seeds 0–95). At rarity 3: 82 tracks of 96 (89 at 0.50.0), 69 lane-swap loops to 113 walled turns (0.61; 0.69 at
      0.50.0, the user's maps ~0.6), 13 gap loops (0.19 per lane-swap loop; the user's replays 56 : 259 = 0.22).
      Fullspeed test seeds now **48, 28 and 38** (48 a radius-2 corner, a checkpoint in an area, a sloped turn, a lane-swap
      and a gap loop; 28 a banked hairpin, a sloped turn and a climbing lane-swap loop; 38 single, full-width and deeper
      turbos and a climbing lane-swap loop; all a walled turn and a row of pipes); the radius-2 smooth 180° and a second
      gap loop: seed **51**.
    - **Demo:** `testdata/specs/gap-loop-demo.spec.json` (`demos/gap-loop/`): three single turbos on a 1-wide area, a gap
      loop climbing 6, a turbo, a gap loop climbing 5, finish; valid, estimated 14.7 s. The user, in-game: "works fine,
      REALLY smoothly even (a bit close for comfort even maybe)".

## Session 53 — task 10.7c: gap loops driven down (2026-10-06)

158. **A gap loop driven down is built as the user's maps build it from a platform floor: a small ramp, an air gap over
    the front column's walls, a circuit pipe standing on the upper floor; no roads** (task 10.7c, generator 0.52.0).
    Measured over the user's maps and replays with the 10.7b scripts plus `gaptrace.py` (the car's path and the blocks
    in the front column's frame) and `gapdrive2.py` (`gapdrive.py` for either way; `docs/handoff/tools/loops/`):
    - **The ride** (`gaptrace.py down 0`): the car comes on the upper floor, passes the front column at that height, hits
      the pipe standing one cell on head-on, goes up it, over the top and down the front column's face, and comes out
      under that pipe at the lower floor, heading on. Of the 24 rides `rides2.py` calls down (1 wide), 10 (8 maps) come
      through the front column first; the other 14 reach the high pipe some other way (a jump, another lane), left out.
    - **First try, wrong:** the 10.7b build mirrored (a dead-end road in the gap, the road-level pipe on a road). The
      user, in-game: "I just fly under the road (which shouldn't be there at all)". The real builds with roads in the gap
      (Route ×2, Moon, 4our, [GR] Night Hawk) are all **entered from a road** (a platform-to-road piece before the
      column), so the car is on a road surface there; that belongs to road pipe loops (task 10.7d).
    - **The build from a platform floor** (FunSpeed ×2, Wilde, ShOCK; all circuit floors): `CircuitRampSmall1x1` on the
      upper floor right before the front column, turned to be entered from behind (4 of 4); the front column: the pipe at
      the lower floor's level facing on (circuit in 3, platform in 1), walls up to the upper floor's level (their top flush
      with it: FunSpeed 2 high for a drop of 6, Wilde a border for 5, ShOCK none for 4), **two levels of air** (FunSpeed,
      ShOCK; Wilde one, then a third wall level), a 2-high wall, the loop end a circuit pipe's height (5) over the upper
      floor; one cell on, a **circuit pipe standing at the upper floor's level** (no support), facing back, with its loop
      end level with the front one; under it the lower floor. Laid exactly so, with the area's pipe and walls; the border
      beside the front column at the lower level. The catalog's stunt `gap` gets `ramp` (`circuit-ramp-small-1x1`).
    - **Drops** (car levels from entering the front column to the floor past the loop, all 10 runs): 4 3, 5 5, 6 2; the
      loop's top lies 5 levels over the upper floor in every build, so the drop is the wall under the gap (k − 4).
    - **Driving** (`gapdrive2.py down`, 10 runs): entry slowest 434 km/h (ORANGE SPEED; next 463, 466, 488), median 537;
      kept 0.86 (p10 0.83, p90 0.93); path 289 m (p10 287, p90 312), ~2.3 s; the car peaks ~61 m over the entry (up:
      110 m). All 10 runs are used (the loop is the same height over the upper floor whatever the approach): the 4 from a
      platform floor alone are fewer and faster (557–668 km/h), not a measured minimum.
    - **Physics:** the build has no part of its own, so its numbers are the exit pipe's (`platform-quarter-pipe`) new
      `down` values in the physics table (a nested object with the same wall fields; kept under the id + `/down`):
      `minEntrySpeed` 434 (× 1.1 = 477 km/h), `wallExit` 0.86, `wallPath` 289 m.
    - **Generator:** the area draw now knows the level it is entered at. A gap loop is driven down only where a drop
      fits (the lower floor at least a level above the ground) and the car is fast enough; there the gap loop isn't made
      3 times rarer (`GapDownRarity` 1) and is driven down 3 times in 4 (few fullspeed areas lie that high: 22 % 4+ levels
      up). Fitted to the replays' 10 down : 44 up (the user: occur about as often as in real maps): seeds 0–95 give 91
      tracks, 2 gap loops down to 10 up (0.20), 74 lane-swap loops to 124 walled turns (0.60; maps ~0.6). With the plain
      10 : 54 draw none came out (the few candidates ran off the map's edge).
      Fullspeed test seeds now **9, 25 and 16** (9 a radius-2 corner and checkpoints in an area, single and deeper
      turbos; 25 full-width turbos; 16 a banked hairpin; all a walled turn, a row and a lane-swap loop); gap loops up
      **48** (also a sloped turn) and **63**; gap loops down **2** and **5**; the radius-2 smooth 180° **32**.
    - **Demo:** `testdata/specs/gap-loop-down-demo.spec.json` (`demos/gap-loop-down/`): five single turbos on a 1-wide area
      starting 12 levels up, a gap loop dropping 6, two turbos, a gap loop dropping 5, finish; valid, estimated 13.1 s.
    - **Plan:** the user asked for road versions of the three pipe loops next: new task 10.7d; gap loops 2 wide with a
      lane change moved to 10.7e.

## Session 54 — task 10.7d: road pipe loops (2026-10-06)

159. **Road pipe loops are prefabs built by layout rules: every pipe the car drives into or out of has the one-cell
    road-to-pipe piece (`StadiumPlatformToRoad`) in front of it, facing as the pipe; the rest is the platform build with
    road-level pipes, and the physics are the platform loops'** (task 10.7d, generator 0.53.0; the user, session 53: "add
    these 3 pipe loop variants as road versions as well, copying as much as possible from the platform variants").
    Measured over the user's maps and replays with the 10.7 scripts plus `surf.py` (the surface under the car before
    and after each ride), `roadset.py` (which rides are built from roads at both ends), `swap.py`, `lanes.py`,
    `gaplanes.py`, `gaplook.py` (`docs/handoff/tools/loops/`):
    - **Lane-swap loops from roads** (41 rides in 29 maps, Nadeo's C04-Race, B13-Obstacle, C06-Speed, D04-Race among
      them): road, then `StadiumPlatformToRoad` facing as the road-level pipe (`StadiumPlatformLoopStart`) right after it
      (its road end away from the pipe: the game data has its road end on its North side), the pipe with walls and the
      loop end; the exit pipe one cell back in the next lane, the same piece past it, then road; the 2 × 2 roof of loop
      ends as on the platform (decision 156). Climbs (exit pipe − entry pipe): 0: 11, +1: 4, +2: 14, +3: 2, +4: 4, −1: 2,
      −2: 2, −4: 1, −8: 1; the prefab offers −2, 0, 1, 2, 4 (35 of the 41), drawn evenly. Driving (`drive.py`,
      `steppath.py` on the 41): entry slowest 304 km/h (''FSE – Momentum: the platform loops' slowest run was this road
      loop), median 476; kept 0.86 (p10 0.81, p90 0.92); 270 m over the two cells (platform: 304, 0.84, 272 m). So the
      road loop rides the platform's numbers (`platform-loop-end`).
    - **Gap loops up from roads at both ends** (4 rides: E01-Obstacle, ORANGE SPEED, Toast Brot, Cold As ICE; StadiumC5
      and D08-Speed the same build, their landing not seen): the road-to-pipe piece under the exit pipe; the front column
      the road-level pipe facing back at it, walls up to a gap of **two levels of air with no road in it**, 3 levels of
      wall over it, the loop end; the exit pipe stands in the air over the entry, its foot a level over the landing (the
      road-to-pipe piece past the front column, facing on, then road). Climbs (landing − entry) 5, 5, 6, 6. Driving: entry
      487–621 km/h, kept 0.80, 314 m: no slower runs than the platform's, so its numbers (`platform-quarter-pipe`, 352
      km/h, 0.80, 302 m). The more common road build (9 rides in 9 maps) enters from a road and lands on a platform floor
      with a dead-end road through the gap (the 10.7b build with a road-level front pipe): see below.
    - **Gap loops driven down from roads** (5 rides: Moon Light, Route, 4our with a dead-end road in the gap; ORANGE
      SPEED, Fruity Blue without): the road-to-pipe piece on the upper level (road end back up the road), the front column's
      dead-end road at the upper level on the walls of the front pipe (facing on; Route's `RoadMain` variant 1 facing as the
      pipe, the others variant 0), **two levels of air**, a 1-high wall, the loop end; one cell on, the road-level pipe
      standing at the upper level facing back (on nothing: a border or decoration under it at most), over the road-to-pipe
      piece on the lower level facing on. Drops 4, 4, 5, 5, 5. Driving (`gapdrive2.py down`): 434 km/h the slowest (ORANGE
      SPEED, as the platform's), kept 0.92, 288 m: the platform's `/down` numbers (477 km/h with the margin, 0.86, 289 m).
      [GR] Night Hawk (named in the plan) lands on a `StadiumPlatformRoad` a level lower: left out.
    - **Catalog:** `road-to-pipe` (`StadiumPlatformToRoad` variant 0, its road end North; the survey: 3626 placements in
      264 maps, mostly driven into `StadiumPlatformLoopStart`), weight 0 (prefabs only, as the user wanted in session 36);
      the id `platform-to-road` was taken by `StadiumPlatformToRoadMain`.
    - **Prefabs** (prefab-format.md, "Road pipe loops"): `road-lane-swap-loop` (layout kind of the same name: `side`,
      `climb`) and `road-gap-loop` (`climb`: 5, 6, −4, −5), parts the platform walls, `platform-quarter-pipe`,
      `platform-loop-end`, `road-to-pipe`, `road-dead-end`. Their line: the lane swap's move into the next lane is a
      smoothstep (no bend at the ends: the straight road before and after is another piece, decision below); the gap
      loops' line runs straight, the ride over the loop's two cells, the landing (up) or the approach (down) cell flat.
    - **Simulation:** a walled turn's bend held the car only on its own piece (`nearWall`); a road loop's wall run starts
      at its prefab's entry, and the racing line's smoothing bends the road piece before it, so the car braked from 435 to
      395 km/h there for a bend that isn't driven. A wall run that starts at its piece's entry (or ends at its exit) now
      holds the car within the smoothing's reach on the previous (next) piece too. No platform area or road wallride has
      such a run (their walls start inside the piece), so nothing else changed (all fullspeed tests pass unchanged).
    - **Generator:** plain (untyped) tracks weigh the lane-swap loop 9 and the gap loop 2; the speed decides where they
      fit. Seeds 0–159 at 60 s: 15 lane-swap and 3 gap loops (one driven down) to 41 road wallrides (as before: 21 per 80
      seeds); the replays have 41 lane-swap and 9 gap loop rides from roads to ~85 road wallride runs. Weight 10 gave 36
      loops to 37 wallrides, 8 gave 14 to 40: noisy, 9 nearest. No smooth 180° road wallride came out in seeds 0–319
      (2 in 0–79 before; 2 of 229 corners in real maps): task 10.7g checks it. Fullspeed and tech don't weigh them.
      Test seeds: road wallrides 54 (radius 3 and 2) and 28 (four radius 3); road loops 26 (two lane swaps climbing 4), 98
      (a radius-2 road wallride and a lane swap), 117 (gap up 6), 102 (gap down 4).
    - **Gap loops up from a road onto a platform** (after the in-game test; the user: add it now if it isn't much work):
      the 9 rides (9 maps: Iron Monkey, Underground Racer, A nice Xmas, …) are the platform areas' build (decision 157)
      with the road-level pipe in front and the road-to-pipe piece before it: walls up to the dead-end road in the gap
      (facing back) a level over the landing floor, one level of air (some maps wall it), walls up to the loop end; the
      exit pipe on its own dead-end road over the entry, facing on. Landing 4 levels up 5 times, 5 twice, 7 twice. Platform
      floors are ordinary track pieces in plain tracks (`circuit-base`, turbos, checkpoints, `platform-to-road`), so the
      prefab `road-gap-loop-to-platform` (layout `road-gap-loop` with `landing`: `circuit-base`, whose road end type the
      exit takes; `climb` 4, 5) ends at the front column's far side at the landing's level and the floor is the next
      piece. Its line is the two loop cells, ridden with the platform gap loop's physics (the runs: 374 km/h the slowest).
      At weight 2 it came out once in seeds 0–159 (a platform piece must follow), at 6: 6 times, so 6.
    - **Lane-swap loops between a platform and a road** (after the second in-game test; the user: add them if they exist,
      `swapmix.py`): 52 rides from a platform onto a road, 30 back. In all 52 (29 of the 30; [GR] Night Hawk's the other)
      the platform's lane has the **circuit quarter pipe** (`StadiumCircuitLoopStart`, 5 high) on its circuit floor, the
      road's lane the road-level pipe with the road-to-pipe piece, the roof of loop ends as always. The platform floor lies
      a level below a road at the same height, so with the circuit pipe one level taller the roof is level without walls
      when the two are at the same height (19 of the 52, 9 of the 30). Climb (the road's levels over the platform's, the
      other way round for road → platform): from a platform 0: 19, +2: 14, +1: 7, +4: 6, −2: 5; onto a platform 0: 9,
      −2: 7, +2: 4, +1: 3. Prefabs `road-lane-swap-loop-from-platform` (climb −2, 0, 1, 2, 4) and `-to-platform` (−2,
      0, 1, 2): the lane-swap layout with `platform` (`entry` or `exit`), `platformPipe` (`circuit-quarter-pipe`) and
      `landing` (`circuit-base`, laid as the platform lane's floor cell in the prefab, its road end type the connector's).
      Physics the loop end's, as every lane-swap loop.
    - **Frequency after it** (lane swaps 9 each, gap 2, gap onto a platform 6): seeds 0–159 lay lane-swap loops 17 on roads,
      22 from a platform, 15 onto one; gap loops 5 on roads, 8 onto a platform; 34 road wallrides (replays: 41, 52, 30, 9, 9
      to ~85); 2 smooth 180° road wallrides in seeds 0–319 with the gap loop onto a platform alone (real maps: 2 of 229
      corners); no gap loop driven down in seeds 0–319 (it needs 477 km/h). Test seeds: road wallrides 43 (radius 3 and 2)
      and 116 (a smooth 180°); road loops 47, 53, 7, 50, 59. These replace the seeds named under "Generator" above.
    - **Found:** a loop's `wallPath` is spread over the flat length of its line but counted along the sloped length, so
      gap loops (5–8 levels over 2 cells) come out ~0.5 s slower than the replays (3.4 s for the road gap loop up's three
      cells against ~2.8): platform and road alike. Left for task 10.7g (it changes fullspeed tracks).
    - **Demo:** `testdata/specs/road-pipe-loop-demo.spec.json` (`demos/road-pipe-loop/`): three road turbos, a lane-swap
      loop to the right climbing 2 (entered at 462 km/h), a turbo, a gap loop up 5 (474), two turbos, a gap loop driven
      down 5 (511), finish; valid, estimated 16.7 s.

## Session 55 — task 10.7e: the 2-wide gap loops are high-climbing lane-swap loops (2026-10-06)

160. **The "gap loops 2 wide with a lane change" are lane-swap loops whose climb column holds wall borders and air
    instead of walls; they are folded into lane-swap loops, which may now climb up to 9, and from 5 levels up ride their
    own measured physics** (task 10.7e, generator 0.54.0; the user chose this over a separate build). Measured with the
    10.7 scripts plus `gap2.py` (both lanes, every block, the car's trail in the low column's frame) and `swapclimb.py`
    (every 2-wide loop ride, its climb from the car's level on the floor cells before and after, `docs/handoff/tools/loops/`):
    - **The build:** of the rides `rides2.py` called gap loops with a lateral offset of 1 (19 up, 17 down), every one is a
      lane swap: up the entry lane's pipe, over the 2 × 2 roof of loop ends, down the next lane's pipe one cell back, on in
      that lane. The scripts called them gaps only because the stunt-part columns don't count `PlatformWallBorder` (1 high)
      or air between the pipe and its loop end. About half climb −2 … +2 (as the lane swaps built since 10.7a/d); the rest
      climb 5, 6, 7 or 9 (8 rides) or drop 3–9 (5). The climb column: borders mostly (5, 7 or 9 stacked), sometimes a
      2-high sign wall or an empty level between; the exit lane's lone loop end stands on a wall over the car's passage.
      The generator keeps stacking the area's walls (1/2/4 high), as for every lane-swap climb.
    - **Climbs:** the 26 rides' own climbs (unique per map: −9 1, −6 1, −5 1, −3 1, −2 1, −1 8, +1 4, +2 2, +4 1, +5 2,
      +7 1, +9 2) are added to the 256 of decision 156 (`LoopClimbs`): −9 and +7, +9 are new.
    - **Driving** over all 230 2-wide loop rides with both floor cells seen (120 maps): climbing up to 4, the slowest entry
      304 km/h (as decision 156), kept 0.84; **climbing 5 or more** (12 rides, 12 maps, climbs 5–9): slowest 422 km/h
      ([GR] UniRally; next 494, 541, 556; median 578), kept 0.79 (p10 0.73, p90 0.81), path 312 m (p10 289, p90 323;
      2.3 s). Dropping 3 or more (21 rides) the car keeps 0.87 and enters from 359 km/h: a drop is a level loop for the
      car (the roof as high over the entry), so drops keep the loop end's own numbers.
    - **Physics:** the loop end's new `climb` values (as a gap loop's `down`, kept under the id + `/climb`):
      `platform-loop-end` climb `minEntrySpeed` 422 (× 1.1 = 464 km/h), `wallExit` 0.79, `wallPath` 312 m, used from a
      climb of 5 (`AreaLayouts.HighLoopClimb`; road lane-swap prefabs too, though theirs climb at most 4). The generator
      draws a lane swap's climb only among those the car is fast enough for.
    - **Generator:** fullspeed seeds 0–99 give 91 tracks with 73 lane-swap loops (climbs 0: 18, +2: 26, +4: 16, +5: 2,
      +7: 1, +9: 2, the rest small; 0.53.0 at seeds 0–95: 74), 16 gap loops up and 2 down. Fullspeed test seeds now **16,
      25 and 12** (16 a radius-2 corner and checkpoints in an area; 25 a banked hairpin; 12 single, full-width and deeper
      turbos; all a walled turn, a row and a lane-swap loop); gap loops up **48** and **14**, down **22** and **27**; a
      sloped turn **49**; the radius-2 smooth 180° **28**; lane swaps climbing 7 and 9 **17** and **88**.
    - **Road and platform variants compared** (the user, after this task): see plan task 10.7h.

## Session 55b — task 10.7h: every pipe-loop variant, weighted by the replays (2026-10-06)

161. **Every pipe-loop variant the user's replays have is generated, as often as the replays have it; climbs not seen
    get a small share; lane swaps climbing high are drawn a third as often** (task 10.7h, generator 0.55.0; the user,
    session 55: "make them all appear, with the ones appearing most often in real maps also being generated most often,
    and with the other ones generated increasingly less frequently"). Measured with `variants.py` (every ride through a
    loop: lane swap = lateral 1, gap loop = lateral 0; the surface under the car before and after it, outside the loop's
    own cells; the climb the car's level change) and `gap2.py` with a surface filter (`docs/handoff/tools/loops/`):
    - **A trap fixed:** reading the surface right after a gap loop up hits the dead-end road in its gap, so the platform
      gap loops (decision 157) first read as "platform → road" (12 rides). The loop's own cells are now skipped.
    - **Counts (rides):** lane swaps platform → platform −8 3, −7 1, −6 5, −5 7, −4 5, −3 3, −2 12, −1 5, 0 10, +1 6,
      +2 30, +3 1, +4 11, +5 1, +6 2, +7 1, +9 2, +10 1 (−17 1); road → road −9 1, −8 1, −6 1, −4 1, −3 2, −2 3, −1 5,
      0 17, +1 4, +2 18, +3 4, +4 8, +5 1; platform → road −6 2, −5 2, −4 2, −3 2, −2 4, −1 6, 0 20, +1 11, +2 13, +3 2,
      +4 7, +5 3, +6 2, +7 1, +8 1; road → platform −6 1, −2 6, −1 3, 0 11, +1 5, +2 5, +3 1, +4 3, +5 1. Gap loops up
      platform +5 14, +6 15, +7 1, +8 2 (+14 1); road +5 2, +6 1, +7 3; road → platform (the car a level over the prefab's
      climb) 8 at 4, 2 at 5; platform → road 1 (+5). Down platform −4 1, −5 4, −6 2, −7 1 (−3, −2: another build); road
      −4 2, −5 3 (−3 2: another build); platform → road −6 2; road → platform −5 1 (Route; [GR] Night Hawk lands on a
      `StadiumPlatformRoad`, left out). The platform weights now come from these replay rides too (decision 156 counted
      map structures: 0 67, +2 67 there; 10 and 30 rides here).
    - **Weights:** 2 × rides, 1 for a climb not seen, in a range: lane swaps −10 to +10, gap loops up to +8 and down to −7
      (lone extremes, −17 and +14, left out); a build's own minimum stays (a gap loop's pipe height). Platform: the
      generator's `LoopClimbs`, `GapClimbs`, `GapDrops`. Road: prefab parameters get optional `weights` (one positive
      integer per option, prefab-format.md); the generator tries a weighted prefab's variants in an order weighted by the
      product of their options' weights (others as before, shuffled alike).
    - **New builds** (layout `road-gap-loop` with `platform`, decision 159's builds with one end on a platform; the climb
      the car's levels, a platform floor lying a level below a road at the same height):
      `road-gap-loop-from-platform` (weight 2): up — the circuit pipe on the platform floor, walls to a two-level gap at
      the road's level, walls and the loop end, a circuit pipe standing at the road's level over the entry floor, the
      road-to-pipe piece past the column (XS); down — the platform build of decision 158 with a road-level front pipe:
      the small ramp, walls up to the platform's level, two levels of air, a 2-high wall and the loop end, the circuit pipe
      standing on the platform's level, the road-to-pipe piece under it (FunSpeed, Sun Goes Down). `road-gap-loop-to-
      platform` drives down too: the road build with the platform's circuit pipe in front and a platform floor under the
      second pipe (Route). Physics the gap loops' (up `platform-quarter-pipe`, down its `/down`).
    - **High climbs:** at their weights the search kept lane swaps climbing 5+ readily (they fill ~2.3 s): 14 of 76 in
      fullspeed seeds 0–99 against ~6 % in the replays. `HighClimbRarity` 3 divides their share: 4 of 69 (6 %).
    - **Frequency:** plain tracks at weight 9 for the lane-swap prefabs laid 77 lane swaps to 40 road wallrides (more
      climb options fit more often); at 7: seeds 0–159 lay 17 lane swaps on roads, 26 from a platform, 15 onto one, 3 gap
      loops on roads, 3 from a platform, 2 onto one, to 44 road wallrides (1.3 lane swaps per wallride; replays 1.45).
      Fullspeed seeds 0–99: 91 tracks, 69 lane swaps (climbs −4 1, −2 3, −1 5, 0 4, +1 6, +2 34, +4 12, +5 1, +7 2,
      +10 1), 17 gap loops up, 1 down.
    - **Test seeds:** fullspeed **25, 46, 29**; gap loops up 33, 9, down 80; sloped turn 10; radius-2 smooth 180° 30;
      high lane swaps 0 (+7) and 60 (+10). Plain: road wallrides 85, 60; road loops 37, 50, 45, 154, 151.
    - **Demo:** `testdata/specs/pipe-loop-variants-demo.spec.json` (`demos/pipe-loop-variants/`): road turbos, a road
      lane swap to the left climbing 7 and a road gap loop up 8 (neither seen in the replays), a curve, a gap loop driven
      down 5 onto a platform, two platform turbos, a gap loop up 5 from the platform onto a road, a curve, onto the platform
      again, a gap loop driven down 6 from it onto a road, finish; valid, estimated 30.8 s.
    - **In-game test** (the user's replay, 27.64 s, no respawn; the estimate 30.85 s): entered (real / simulated km/h)
      the lane swap +7 at 505 / 492, the road gap loop up 8 at 522 / 513, the gap loop down onto a platform at 475 / 468,
      up from it at 509 / 484, down from a platform at 585 / 535: all well over the minimums, so the run confirms they
      can be driven but measures no new minimum. Kept: lane swap +7 0.79 (its `climb` physics 0.79), gap up 8 0.76 (the
      gap loop's 0.80), down from a platform 0.86 (0.86). Each loop took 0.3–0.6 s less than simulated (2.8 against 3.4 s,
      3.1 / 3.7, 2.7 / 3.0, 2.8 / 3.3, 2.3 / 2.8): the climb counted along the sloped line on top of `wallPath`, task
      10.7g; the rest of the gap the run's higher speeds. One human run (the user: "I had to do some magic to not hit
      the wall in one spot"), so a rough reading, not a measurement; the candidates: the GT3 curve one straight after the
      road gap loop up 8 (out at ~400 km/h, full steer, gas lifted through the curve) or the lane swap +7's exit (the car
      landing a quarter cell from the road's edge, drifting back over five pieces). The replay settles it: the run's only
      lift off the gas (no brake at all) is 11.8–12.3 s, into that GT3 curve, full steer, 381 down to 304 km/h. The
      simulation passed it (braking to 249 km/h on the one straight); the car, just out of the loop, needs more room
      (the user: quality-of-life work for later, not now).

## Session 56 — task 10.7g: loop times on climbs (2026-10-06)

162. **A pipe loop's measured path (`wallPath`) is spread over its run's sloped length, the length the simulation counts
    its steps along, so a climbing loop takes `wallPath` in all instead of `wallPath` × its slope** (task 10.7g,
    generator 0.56.0). Before, the stretch was `wallPath` ÷ the run's flat length, multiplied onto each sloped step: a gap
    loop (5–8 levels over 2 cells) came out ~0.5 s too slow, a lane swap climbing 2 ~0.1 s. Flat loops are unchanged.
    - **Against the user's replay** of the variants demo (decision 161; driven 27.64 s): the estimate is now 27.42 s (was
      30.85). Per loop (old / new estimate / driven, s): lane swap +7 3.36 / 2.56 / 2.8, road gap up 8 3.71 / 2.63 / 3.1,
      gap down 5 onto a platform 3.01 / 2.51 / 2.7, gap up 5 from a platform 3.30 / 2.79 / 2.8, gap down 6 from a
      platform 2.76 / 2.22 / 2.3. The climbs of 5–6 now match; the highest (+7, +8) come out 0.2–0.5 s fast, as if their
      real path were longer than the `wallPath` measured at lower climbs. One human run with a save, so not acted on: the
      loop timing demo below is for a clean reading.
    - **Loop timing demo:** `testdata/specs/loop-timing-demo.spec.json` (`demos/loop-timing/`): one straight road, north
      over the whole 32-cell map: three turbos, a flat lane-swap loop (the control: no slope, untouched by this fix),
      two turbos, a lane swap climbing 4, two turbos, a gap loop up 6, a turbo, a gap loop driven down 6, finish; valid,
      estimated 17.37 s. Simulated (entry km/h, seconds through the prefab, clock at entry): lane swap 0 435, 2.46 s,
      4.09 s; lane swap +4 491, 2.18 s, 7.60 s; gap up 6 530, 2.55 s, 11.02 s; gap down 6 492, 2.44 s, 14.33 s.
    - **Fullspeed seeds 0–99 (30 s):** 92 tracks (8 found none); lane swaps 73 (−4 1, −2 3, −1 4, 0 4, +1 7, +2 39, +3 1,
      +4 12, +7 1, +9 1), gap loops up 18 (+5 10, +6 7, +8 1), none down (seed 153 has one). **Test seeds:** fullspeed
      **25, 1, 29**; gap loops up 33, 9, down 153; sloped turn 62; radius-2 smooth 180° 30; high lane swaps 0 (+7) and
      60 (+9). Plain seeds unchanged.
    - **The user's replay of the loop timing demo** (17.57 s clean, no respawn; estimate 17.37, the old code 18.89). Each
      loop timed between its cells' boundaries (each crossed once) and its real path the car's speed integrated over that
      time (the straights between come out at exactly 128 and 96 m, 4 and 3 cells). Per loop (driven / new / old
      estimate s; real / simulated path m; entry driven / simulated km/h): lane swap 0 2.31 / 2.46 / 2.46, 255 / 273,
      444 / 435; lane swap +4 2.31 / 2.18 / 2.42, 287 / 273, 522 / 491; gap up 6 2.69 / 2.55 / 3.19, 342 / 334, 548 / 530;
      gap down 6 2.72 / 2.44 / 3.07, 333 / 322, 486 / 492. The gap loops' paths now match within 3 %. **A lane swap's path
      grows ~8 m per level it climbs** (255 m flat, 287 m at +4), which fits both earlier measurements: the loop end's 272 m
      (rides mostly climbing 2: 255 + 16) and the high swaps' `climb` 312 m (around +7: 255 + 56). So one `wallPath` per
      lane swap is 17 m long for a flat one and 15 m short at +4: task 10.7j. Also seen: the flat swap kept 91 % of its
      speed (405 of 444 km/h; `wallExit` 0.84), and the car reached the loops 10–30 km/h faster than simulated.

## Session 56b — task 10.7j: lane-swap loop paths by climb (2026-10-06)

163. **A lane-swap loop's path is 256 m plus 1.02 m per metre it climbs or drops (8.2 m per level), up and down alike:
    the physics table's new block field `wallClimb` (m per m, needs `wallPath`) grows a block's `wallPath` by the run's
    height change; `platform-loop-end` gets `wallPath` 256 and `wallClimb` 1.02, and its `climb` variant drops its own
    312 m, taking the block's path and growth** (task 10.7j, generator 0.57.0; the user approved the schema change).
    A `down` or `climb` without its own `wallPath` now takes the block's `wallPath` and `wallClimb`.
    - **Measured** with the 10.7 scripts on the user's 321 Stadium replays (dump, `rides2.py`, `swapclimb.py`: the path
      as the 10 Hz polyline from the entry lane's floor cell to past the exit lane's), 230 lane-swap rides on 120 maps,
      climbs −9 to +9. Median path by climb: −6 309, −5 299, −4 287, −3 282, −2 273, −1 265, 0 257, +1 263, +2 273, +3 284,
      +4 288, +5 292, +6 308, +7 321; least squares over all rides 256.1 + 8.18 m per level of |climb| (up alone 256.4
      + 8.03, down alone 256.6 + 8.21); 80 % of rides within 9 m of the fit. A level is 8 m high, so the car's path grows by
      about the height it climbs or drops. Both earlier medians fit it: 272 m (decision 156, mostly climbing 2) and 312 m
      (decision 160, climbs 5–9). The script method reads the user's demo run 12 m longer than its speed integrated (267
      against 255 m flat, 300 against 287 at +4: it runs one sample past the cells), but the fit matches the integrated
      run (256, 289), so the table keeps the fit.
    - **Result:** the loop timing demo's two lane swaps simulate at 2.31 s each, as driven (2.31, 2.31; before 2.46 and
      2.18), total 17.36 s (driven 17.57). Gap loops unchanged (their paths already within 3 %, decision 162). Test seeds
      unchanged (all still have what they're picked for under 0.57.0).

## Session 56c — task 10.7f: arrow signs in lane-swap loops (2026-10-06)

164. **A lane-swap loop's entry column (the one the car drives at) has the area's stunt sign at the foot of its walls, its
    arrow the side the car swaps to, where the walls are at least 2 high; the arrow is the sign block's skin, one of the
    game's own animated arrows** (task 10.7f; the user, session 56: "replace the wall piece (where present) with a sign
    … pointing left or right for lane swaps … only one sign per loop … the lowest possible wall piece"). Catalog blocks
    get `skins` (name → the game file stored with the block; names `left`, `right`), the road lane-swap layout an optional
    `signs`; prefab, expanded and map blocks carry an optional skin, and the map writer stores it as the editor does
    (read from the user's maps: block flag 0x8000, author "Nadeo", a skin node with only chunk 002: no text, the file,
    an empty parent). A sign is functionally its same-size wall (the user), so physics and validation are unchanged.
    The spec is unchanged (only the built map), so the generator stays at 0.57.0.
    - **Measured** over the user's 132 saved Stadium maps and 321 replays (with skins read by a throw-away GBX.NET
      script, the 10.7 scripts' loop structures, and the replays' lane-swap rides for the driving direction):
      every one of the 11,429 `StadiumPlatformWallPub2` blocks is skinned (variant always 0). The game's own
      `Skins\Any\Advertisement\SignRight.bik` (523) and `SignLeft.bik` (335) are the arrows; the rest are adverts or
      downloaded skins. In lane-swap rides the sign stands on the **entry** column (97 rides with one there, 19 on the
      exit), facing as the pipe (direction never decides the arrow); swapping right `SignRight` (27 rides), left
      `SignLeft` (15), never the other way. Its stack: the sign at the foot, the rest stacked above (climb 3 sign + 1,
      4 sign + 2 (8 of 9 with a sign; plain: one 4-high wall), 8 sign + 4 + 1 + 1, 9 sign + 4 + 2 + 1); a 1-high
      wall never carries one; flat swaps have no walls. Swaps dropping (their walls under the exit pipe's loop end, a
      column the car doesn't drive at) carry no arrows in the data, so they keep plain walls.
    - **Gap loops, not done (the user: focus on the lane swaps):** built-in `SignUp.bik` on a gap loop up's entry
      column in 8 rides (4 maps), downloaded "up" skins in 12 more maps; `SignDown.bik` on a gap loop down's exit column
      in 3 rides (3 maps). Left in the plan's "Later".
    - **Checked:** the built signs' arrows agree with the replays' convention of left and right (the side the exit lane
      lies on, seen driving into the entry pipe) for the road prefab and the area layout.
    - **Demos:** `testdata/specs/loop-sign-demo.spec.json` (`demos/loop-signs/`): one straight road with lane swaps right
      climbing 2 (a sign alone), left climbing 4 (sign + 2-high wall), right climbing 6 (sign + 4-high wall), left dropping
      2 (no sign), valid, 17.0 s; `testdata/specs/loop-signs-fullspeed-demo.spec.json` (`demos/loop-signs-fullspeed/`):
      fullspeed seed 29, two area lane swaps to the left (climbing 4 and 2), each with a left arrow.

## Session 57 — task 10.3: loops are generated again (2026-10-07)

165. **A road loop is ridden over the top, not driven as a flat curve: the `loop` prefab is built by a `road-loop` layout
    whose line is the loop seen from above, all of it a wall run on the loop half, with the replays' `wallExit` and
    `wallPath`** (task 10.3, generator 0.58.0). The user (session 57): recheck seeds first, the generator changed a lot.
    - **Why no loops:** speed was no longer the reason: 35 of 40 plain 60 s tracks reach 306+ km/h on road (fastest
      504). A fixed-variant prefab has no line, so the physics joined its road ends with a flat line (decision 79): for
      the loop, 4 cells sideways and back, a tight bend it braked to ~40–190 km/h for (338 km/h before a loop, 53 into
      it), and the loop then failed its own minimum (306). In seeds 0–39 the generator simulated 111 loops; 1 passed.
    - **Measured** on the user's 321 Stadium replays (dump tool, throw-away `loopruns.py`): every run into a
      `StadiumLoopLeft/Right` road end out of the other half's, top reached; times and speeds interpolated where the
      10 Hz samples cross the road-end cells' boundaries. 63 runs on 49 maps, 61 through a standard loop (exit 4 cells to
      the side, one back). Entry 312–670 km/h (median 530; the slowest 312, as decision 91). **Kept** median 0.89 of
      the entry speed (p10 0.86, p90 0.99), by entry: below 400 km/h ~1.0 (5 runs), 400–500 0.95, 500–600 0.89, above
      0.86. **Path** median 293 m (p10 291, p90 296; same at every speed), 2.27 s median. **Seen from above** the car
      drifts steadily across to the exit lane while it runs up to 1.33 cells ahead of the road ends and then 1.33 behind
      them (a 1.33-cell radius about the road ends' row), ending at the exit's boundary heading on.
    - **Model:** the halves as before (same blocks and road ends; the reference map test passes). The line from the
      entry road end's middle to the exit's: across at a smoothstep (no bend at the joins; the replays drift at a
      constant rate, but the straight road before and after is another piece), forward z = radius × sin(2π t); inside
      the halves' cells all along. The whole line is a wall run on the loop half: no grip limit, entered at its
      `minEntrySpeed` (278 × 1.1, as before), `wallExit` 0.89 and `wallPath` 293 on both halves (the median, as the
      other stunts: typical driving is the baseline). The piece's own entry check is skipped where its wall run already
      checks the same block (one error per loop, not two).
    - **Fixed on the way:** a wall run started only where the point before had no wall, so a stunt's ride right after
      another's (seed 1: a lane-swap pipe loop straight into a road loop) was taken as part of the first's: the second
      skipped its entry check, kept no speed loss and its path (179 m at 289 km/h, valid). A run now starts afresh on
      each piece.
    - **Generator** (0.58.0, the same seed can now give another track): plain seeds 0–199 at 60 s all find a track; 33
      loops in 29 tracks (20 lane-swap loops on roads, 28 from a platform, 23 onto one, 11 gap loops, 58 road
      wallrides); the user's replays ride loops about as often as road wallrides (79 to ~85), so the loop's weight (9) may
      want raising: task 10.3a asks the user. Fullspeed (weight 3) seeds 0–159 at 30 s: 15 loops in 9 of 147 tracks.
      No run-up rule or loop track type needed. Generation time about the same (one at a time, 0.57.0 → 0.58.0): plain
      seeds 0–29 at 60 s 158 → 150 s in all, fullspeed 0–14 at 30 s 304 → 317 s (seeds move both ways, the tracks
      differ; fullspeed 9, which finds none, 37 → 60 s).
    - **Test seeds:** fullspeed **25, 1, 130** (29 lost its row and lane swap); gap loops up 23, 70; high lane swaps 0 (+7),
      137 (+9); road loops plain 0 (one), 16 (three), fullspeed 45; road pipe loops plain 137 and 22 (for 37 and 154).
    - **Demo:** `testdata/specs/road-loop-demo.spec.json` (`demos/road-loop/`): start, three turbos, a loop to the left
      (in 462, out 411 km/h, 2.42 s), a turbo, a loop to the right (497 → 442, 2.25 s), finish; valid, 11.7 s. Without its
      turbos both loops fail their minimum (258 and 286 km/h).
    - **In-game test** (the user's replay, 12.26 s, no respawn; estimate 11.7 s; "fit enough"): both loops as modelled in
      speed and path (left 455 → 415 km/h, 294 m; right 488 → 440, 295 m) but 0.28 and 0.27 s slower (2.70 / 2.52 s
      against 2.42 / 2.25): the car dips to ~350–385 km/h at the top and gains it back coming down, where the model loses
      the speed evenly. Over the 61 replay runs a loop takes 1.07 × the model's time (p10 1.05, p90 1.10; 1.10 below
      450 km/h entry, 1.06 above 550). Left for task 10.3b.

## Session 57b — task 10.3b: loop time (2026-10-07)

166. **A ride's time can be scaled by a measured `wallTime` factor; the road loop's is 1.07** (task 10.3b, generator
    0.59.0; the user chose this simple fix over modelling the speed dip, and approved the new physics field). A ride
    loses its speed evenly along its path (`wallExit`, in v²), but in a road loop the car slows at the top and gains it
    back coming down, so it is slower in the middle than that: the user's demo run took 0.28 and 0.27 s longer per loop
    than simulated, and over the 61 replay runs a loop takes 1.07 × the even-loss time (p10 1.05, p90 1.10; 1.10 below
    450 km/h entry, 1.06 above 550; the median, as typical driving is the baseline). New optional block field
    `wallTime` (factor, positive; left out = 1): each step of a wall run on that block takes this many times longer
    (the run's time only, not its speeds or metres). `road-loop-left-half` / `-right-half`: 1.07.
    - **Demo:** loops 2.59 and 2.41 s (were 2.42 and 2.25; driven 2.70 and 2.52), the track 12.0 s (was 11.7; driven
      12.26: the user entered both loops a little slower than simulated).

167. **Plain tracks weigh the road loop 14 (was 9), so they get about as many loops as road wallrides, as the user's
    replays ride them** (task 10.3a, generator 0.60.0; the user: "about as often as in the real maps", "we don't have to
    be hyper-accurate"). The replays: 80 loop rides (entered through a road end, top reached) on 63 maps to ~85 road
    wallride runs (decisions 91, 159); 29 loops in 17 of the 132 maps. Plain seeds 0–199 at 60 s, loops / road wallrides
    / road pipe loops by the loop's weight: 9 31 / 58 / 84, 13 37 / 47 / 80, **14 40 / 47 / 84**, 15 69 / 45 / 77, 16
    62 / 56 / 64, 20 76 / 35 / 63. Noisy (each weight reshuffles every track: 15 gave more than 16); 14 the nearest to
    80 : 85 without overshooting. Fullspeed keeps its type's weight (3). **Test seeds** (plain): road loops 1 (one),
    106 (three); road pipe loops 121, 53, 95, 46, 79; road wallrides 101, 178.

## Session 57c — tasks 10.4 and 10.8 removed (2026-10-07)

168. **No tube pieces and no separate stunt-combo task: 10.4 and 10.8 are removed** (the user, session 57, after the
    check map `demos/tube-blocks/demo.Challenge.Gbx`: every tube block raised 5 levels as the user's maps place them,
    in their usual variants). The user: the tube blocks "aren't even drivable (except the horizontal checkpoint), the
    others are basically just decoration"; the combos are caught by the user's check of every kind (10.9). The seven
    tube pieces (`StadiumTube`, `StadiumTubeRoad`, `-Up`, `-Down`, `-Cross`, `-LightSystem`, `-SoundSystem`) move from
    pending to excluded in `Stadium.coverage.json`, reason `user`. The tube-road ring checkpoint
    (`StadiumCheckpointRingHRoad`, drivable) stays pending, now under 10.9. The earlier notes that point tubes to
    10.4 (plan, decisions 128–132, 137) are history.

## Session 58 — task 10.10: turnarounds (2026-10-07)

169. **A turnaround is an area turn on a 1-wide band, laid as the user's maps build it: a row of circuit quarter pipes with
    the loop end right on each beside the entry lane, a 2-wide catch of the same columns across the lanes' end facing back,
    a lone loop end in the corner; the car comes back on the lane right beside the one it came in on** (task 10.10, in
    progress; the user, session 58: a row of 2-stacked quarter pipes driven up, at its end a 1–2 wide stack of quarter
    pipes 90° offset that returns the car the way it came, usually a checkpoint right after it). Measured over the user's
    maps and replays (dump of `docs/handoff/tools/dump/`; throw-away scripts like `docs/handoff/tools/loops/`): a replay
    ride through a pipe column (pipe + loop end) at a row's end and the column one cell on and one across facing back
    along the row, the car's heading reversed: **37 rides in 29 maps**, nearly all on platform floors (circuit base).
    - **The build:** row columns `CircuitLoopStart` + `PlatformLoopEnd` straight on it (24 of 37; a wall between in 8,
      platform pipes in 5), rows of 5–11 pipes (median 8), the far one often bare; the catch the same columns at the row's
      level (19 of 37; ±1 level 11), 2 wide 13 times, 1 wide 17, 3+ 7; in the corner cell between row and catch a lone
      loop end at the loop ends' height in ~10, facing as the catch (20 of 32 corner loop ends) or as the row (12).
      Checkpoints: at the catch's foot or one cell back in the lane (~9, all 1-wide catches), on the second lane 1–6 cells back from
      the catch with 2-wide ones (8), none near in 5.
    - **The ride:** the car comes along the lane, leaves it ~8 cells before the catch and is over the row ~4 cells later,
      climbs it to the loop ends' top (8.8 levels over the floor) by the row's end, goes up the catch and comes down onto
      the lane heading back, ~1 cell further out than it came in. Before it, the car usually comes in at a slant, often
      straight off another wall U-turn; after it, it goes back along the lane and away (a drop, a jump, another U-turn).
    - **Spec:** `{"left": 1, "turnaround": n}` (or `right`: the side the car comes back on), n the row's pipes (at least
      5), on a 1-wide band; a flat straight of at least n cells before it (the row stands beside it, on the other side)
      and a flat straight after it (the lane back, which may start with the checkpoint). The two lanes touch (as the
      radius-2 smooth 180°'s, decision 154), so it is not checked for being driven round.
    - **Physics** (`circuit-quarter-pipe` `turnaround`, suffix `/turnaround`): from 7 cells before the catch going in to 7
      cells before it coming back, 38 runs: slowest entry 400 km/h (SPEEEED; next 483, 491; median 590), kept 0.94 (p10
      0.89, p90 1.08: some lanes back run downhill), path 606 m (p10 590, p90 649; 3.9 s). The car's line leaves the lane
      8.5 cells before the end, is over the row 4 cells later, swings 0.95 cells into the catch and comes down onto the
      exit lane's middle; that span is ridden (no grip limit), the 7.5 cells each way the wall physics.
    - **Demo:** `testdata/specs/turnaround-demo.spec.json` (`demos/turnaround/`): three turbos on a 1-wide area, a straight
      of 14 beside a row of 8, the turnaround to the left (entered at ~486 km/h), a checkpoint at the catch's foot, 9
      straights back, a right turn away from the entry lane, finish; valid, estimated 14.8 s.

170. **A turnaround's checkpoint goes where the user's maps put it, and the catch may be 1 or 2 wide; with a 2-wide catch two
    signs shut the lane in beside the checkpoint** (task 10.10; the user's in-game test of the first demo: "works", but on a
    blind run they came back down the nearer lane and missed the checkpoint at the catch's foot; "copy" the maps' pattern;
    1-wide catches too, "more variety is always nice"; their run 13.55 s against 14.8 estimated, cutting the last corner).
    Over the 35 driven turnarounds with a 1- or 2-wide catch, where the car comes back and the checkpoint lies:
    - **1-wide catch** (21 runs): the car comes back in the lane beside the row (0.8–1.3 cells from the row's middle in 18),
      having come in from further out (1–4 cells, slanting in). The checkpoint at the catch's foot or 1–2 cells back in
      that lane (14). So the row stands beside the lane back and the catch spans it only; the lane in is the outer one; the
      checkpoint at the foot (a gate the car can't miss: it lands in it). The car's line leaves the lane in 12.5 cells before
      the end and is over the row 7.5 cells later.
    - **2-wide catch** (14 runs): the car comes back 1.4–2 cells out (the outer lane). The checkpoint in the outer lane 4–6
      cells back (−5 relative to the row's end in 5, Lost on Street, A nice Xmas ×2, Happy Birthday Tiger; −4, −6, −2, −3
      in others), and in 6 maps the inner lane beside it **shut by two `PlatformWallPub2` back to back** standing on the floor
      (the one nearer the catch facing it, the other facing away; often on a 1-high border, sometimes a `CircuitRampSmall1x1`
      in the checkpoint cell). Laid so: the checkpoint 6 cells back from the catch in the lane back, the area's sign
      (`platform-wall-pub-h2`) on the lane in's floor in the checkpoint's row facing away from the catch and one row nearer
      facing it. The border and the ramp are left out.
    - **Spec:** a turnaround step may add `"catch": 1|2` (default 2) and `"checkpoint"`, laid as above (a 2-wide catch's needs
      a straight of at least 6 after it, a 1-wide catch's row a straight of at least n after it).
    - **Demo** (replaces the first): a 2-wide turnaround to the left with its checkpoint and signs (entered ~490 km/h), two
      right turns, three turbos, a 1-wide turnaround to the right with its checkpoint (~600 km/h), a left turn away, finish;
      valid, estimated 25.1 s.

171. **The signs shutting a 2-wide turnaround's lane in carry an arrow to the row's side; turnarounds come both ways** (task
    10.10; the user's test of the second demo: checkpoints, signs and the 1-wide catch work and "drive better", though they
    take some of the pipe run-up; both demo turnarounds had the row on the car's right). Both signs get the area sign's
    `right` skin (`SignRight`) when the row stands on the car's right going in, `left` when on its left: the car going in
    sees the arrow towards the turnaround, the car coming back (from the other side) towards the checkpoint. "Which side"
    in the user's words is the row's side going in; in the spec it follows from the turn and the catch: a 2-wide catch
    `left` / 1-wide `right` = row on the right, a 2-wide `right` / 1-wide `left` = row on the left. The checkpoint stays 6
    cells back (the user: fair if the maps do it so, decision 170). **Demos:** `turnaround-demo` (row on the right, both
    catches) and `turnaround-left-demo` (`demos/turnaround-left/`, the same track mirrored: row on the left), each valid,
    estimated 25.1 s.

172. **A 2-wide catch's checkpoint lies 3 cells back from the catch (the signs beside it); the generator lays turnarounds in
    fullspeed areas, which end with the lane back** (task 10.10, generator 0.61.0; the user, after the third test: move the
    checkpoint and its signs 3 cells towards the catch, "just feels more natural" (the maps' 6 took much of the pipe run-up);
    then tests, and a generated track to see them in action).
    - **Checkpoint:** `TurnaroundGate` 3 (was 6): the checkpoint 3 cells back in the lane back, the signs on the lane in in
      its row and one nearer the catch; the lane back needs at least 3 cells.
    - **Generator:** a third of the U-turns a type's walled-turn draw makes (half its walled turns) is a turnaround
      (`TurnaroundRarity` 3; the replays: 37 driven turnarounds to ~70 touching pairs of corner walls), where the car is fast
      enough for it (400 km/h + 10 %): its row by the maps' counts (5–11), its catch 1 or 2 wide alike, always its
      checkpoint (the type's checkpoint block), the side at random, on a 1-wide area: the lane in long enough for the row and
      the car's move onto it (9 cells, 13 for a 1-wide catch) and 2 longer than the lane back; the lane back the checkpoint
      and 1–4 more (2-wide) or the row and 1–3 more (1-wide). Nothing is added after it (turbos, slopes, checkpoints).
    - **The area ends with the lane back** (first try: a turn on the floor away from the lane in, as the radius-2 smooth
      180°; at full speed that turn is 10–15 cells, the area then too big to fit: 0 turnarounds in 44 tracks). The next piece
      starts beside the lane in, so the cells beside the lane in on the lane back's side, past its end, stay open (no border,
      the floor running into air): with the border there the next piece had to turn on its first cell (239 viable
      turnarounds in 48 seeds, none kept). The track then leads away (in the generated tracks: off the platform, a ramp and
      a jump, the finish), as the user's maps (a drop, a jump, another wall).
    - **Frequency:** fullspeed seeds 0–47 (30 s, 45 tracks): 8 turnarounds (4 with a 1-wide catch), 4 smooth 180°s, 46 walled
      corners, 30 lane-swap and 9 gap loops; most turnarounds near the end of the track (the free room the search finds last).
    - **More seeds** (0–252): 39 turnarounds in ~190 tracks (about one in five); gap loops driven down only from seed 234
      (234, 248, 257), no lane swap climbing exactly 9 up to 199 (32 climbs 7, 114 climbs 10).
    - **Test seeds** (generator 0.61.0, every fullspeed track changed): main 0, 54, 57 (0 single, full-width and deeper
      turbos, a banked hairpin, a radius-2 corner, a checkpoint in an area; 54 a turnaround); gap loops up 3 and 40, down
      234; radius-2 smooth 180° 7; high-climbing lane swaps 32 (7) and 114 (10, the test now names 10); road loop 10;
      sloped turn 35; turnarounds 54 and 21.
    - **Generated demo:** fullspeed seed 21 (`testdata/specs/turnaround-generated-demo.spec.json`, `demos/turnaround-generated/`):
      a 1-wide turnaround with a row of 8 mid-track, then off the platform onto banked road; valid, estimated 30.3 s.

173. **Camera switching: a first-person clip through every stunt, a reset clip after it, placed at build time from the
    stunt's own blocks and the driving line** (task 10.11; the user: first person before stunts and back after, "make sure
    they can't be missed", a whole row of quarter pipes, not only the line).
    - **What the user's maps do** (132 Stadium maps read, 114 with in-game clips): the most common clips are an empty one
      (212, the reset) and a game camera set to `Internal` (the in-car view) 3 s long (94; also 99 min, 300 s, 10 s), its
      track set to keep playing (so the camera stays after the 3 s, until another clip), named "CamChange"/"CamReset" in
      the FSE maps. No ghost: the in-game clips need none. Triggers are block cells (32 × 8 × 32 m), mostly on the cell
      above the pipes, turbos and checkpoints (where the car is), many cells each (up to 167): the run-up and the whole
      pipe rows; the reset cells where the car leaves them. Built as they are stored there: clip chunks 004, 005, 007,
      track 001, 004, camera 003, trigger values −1, −1, −1, 0, no condition.
    - **Where:** a stunt is a prefab piece (loops, road wallrides, road pipe loops: the whole piece), or on an area's line
      a walled turn, smooth 180°, turnaround or pipe loop (its walls and rides) or any point beside the area's stunt parts
      (pipes, walls, corners, signs, loop tops, gap parts; a pipe row beside a straight too). First person: the line's
      cells from 2 cells before the stunt to its end, with the cells beside them and one level up, plus a prefab's whole space (its blocks and the air between them, where the car
      rides the walls) and every stunt part next to the stunt's line and every part touching those (the whole row, its stacked walls), one level up too. Reset:
      the line's cells 1.5 cells past its end, with the cells beside them, never a first-person cell. Cells the line passes
      outside a stunt never switch to first person. Stunts less than 6 cells apart are one (no flicker between a loop and
      the next).
    - **Why from the build and not stored in the prefab files** (the user asked whether the prefabs could carry them): the
      first-person cells already come from each prefab's own blocks when it is built; only "before" and "after" lie outside
      the prefab (the previous or next piece, or on along an area's lane), which only the driving line knows, and the
      area stunts are laid out by code anyway. Hand-written triggers in `data/prefabs/` would need a format change and a
      list per variant.
    - **No spec change, no generator change:** the same specs, the same tracks; `build` adds the clips when the
      environment has a physics table (the line needs it).

174. **First person from the stunt's first row of quarter pipes, as the user's maps lay it** (task 10.11, replaces
    decision 173's "cover the whole stunt"; the user, after the first test: a strip at the entrance is plenty, "see how the
    maps do it and copy that"; you only respawn at the last checkpoint, or start over).
    - **The maps** (103 maps with a first-person or reset clip, 2,736 first-person cells): 1,765 lie on or in a quarter pipe
      (most one level above it, where the car drives), ~400 in the air, ~360 on the run-up (platform, road, turbos,
      checkpoints). The cells come in lines 1 wide and 1 high, 1–9 long (662 groups: 196 single cells, most of the rest
      2–12). Of 362 rows of 3+ quarter pipes with first-person cells, 155 are covered whole and 108 more than half; 162
      more rows have only reset cells (the rows the car comes back over). Reset cells: mostly the floor after the stunt
      (567 on platform, 125 on road) and the exit pipes (436).
    - **So:** CamChange = one level above every quarter pipe of the first row the line meets in each stunt (within 2 cells
      beside it: a walled turn's lane runs 2 cells from its row), the whole row (the pipes joined side by side at its
      level): the run-in row of a walled turn, a road wallride or a turnaround, a pipe loop's entry pipe. A stunt without
      quarter pipes (the road loop) gets the line's cells from 1 cell before it to 1 cell in, those beside them and one
      level up. Every stunt gets its own (also inside a joined stretch); CamReset as before (the line's cells 1.5 cells past
      a stretch), at least one cell away from any first-person cell. Quarter pipes are the catalog areas' stunt pipes
      (circuit and platform quarter pipe; the road prefabs use the platform one).

175. **First person from 2 cells of run-up; resets one cell wide on the line past the stunt, never in a loop's column**
    (task 10.11; the user's second test: the pipe loops and road wallrides switched "a little late", and a reset cut into a
    pipe loop, the car hitting it mid-loop; "just look at the way real maps place em").
    - **The maps** (cells within 8 of a quarter pipe): first-person cells on the pipes 2,148, 1 cell from them 366, 2 cells 128,
      3+ 83 (a run-up of 1–2 cells), one level above the pipe 1,810 or at its level 359; reset cells on a pipe 1,102 (the exit
      pipe), 1 cell from one 984, at the pipe's level 731 or one above 1,023: at the car's level as it leaves, not higher.
    - **So:** besides the entry row (decision 174), the line's cells from `LeadCells` (2) before each stunt to its start and
      one level up, one cell wide (no cells beside them, as the maps' 1-wide lines). The reset: the line's cells 1.5 cells
      past a stretch and one level up, one cell wide, never in the column of a stunt part (area stunt blocks) or prefab
      (its whole shape) from a level below it to a level above it, nor next to a first-person cell; where that leaves none,
      a cell further on, up to `MaxTailCells` (6). The lane-swap loop's descent passes over the cell beside its entry pipe,
      where the line runs on after the exit pipe: the reset had stood there.

176. **Every stunt kind gets first person; a pipe row beside a straight is no stunt** (task 10.11, the user: "we did catch
    all prefabs?", and on pipe rows: "those specifically should not get first-person because you'll only ride them when at
    the apex of a curve").
    - **Check:** the triggers placed on every valid test spec, each stunt piece needing first-person cells in it: the 10
      prefabs (loop, road wallrides radius 3 / 2 / smooth 180°, road lane-swap and gap loops and their platform variants)
      and the areas' walled turns (radius 3 and 2), smooth 180°s, turnarounds, lane-swap loops and gap loops up and down:
      all covered.
    - **Stunts are only what the line marks:** a prefab, a wall or loop (`Wall`), the ride over to it (`Ride`). Decision
      173 also counted any line point beside an area's stunt parts, which made a pipe row beside a straight (task 10.6) a
      stunt; dropped. The entry row is still the first row of quarter pipes the stunt meets (`PipeReach`), the whole row;
      the demos are unchanged.

## Session 60 — task 10.9: stunt kinds in real maps we don't generate (2026-10-08)

177. **The kinds still missing, found in the replays; a 1:1 copy map for the user to judge** (task 10.9, the user: "check
    for prefab stunts that exist in my real maps but we didn't add yet … build a map where you 1:1 copy paste them").
    Method (`docs/handoff/tools/stunt-check/`): the 321 Stadium replays cut into elements as in decision 139 (3,207),
    each with the blocks the car is in or on, in order; a kind is a pair of stunt blocks right after each other. Counted
    by map (several replays of one map count once). Not yet generated, most common first:
    - **Ring checkpoint in a wallride** (`CheckpointRingV` between quarter pipes / walls, mostly at the apex of a radius-3
      corner): 70 rides, 39 maps; any pipe stunt with a ring in it 68 maps.
    - **Pipe stunt then a ramp** (a quarter pipe, loop end or wall straight onto a circuit ramp): 88 rides, 62 maps; the
      typical one a U-turn over a loop end dropping onto a small ramp, often then through a ring.
    - **Ramp jump into a pipe**: 68 rides, 51 maps.
    - **Tube in a pipe stunt** (a tube piece the car flies through between pipes, mostly `TubeRoadUp` in a climbing pipe
      loop): 53 rides, 38 maps; any pipe stunt touching a tube 101 maps. Tubes as pieces were dropped (decision 168);
      this is the combo.
    - **Road loop up onto a pipe** (the loop's exit runs up a loop end and down a quarter pipe, ~3 levels up): 27 rides,
      24 maps. **Pipe down into a road loop** (the reverse): 12 rides, 10 maps.
    - Rarer: the tube-road ring (`StadiumCheckpointRingHRoad`) 4 maps; loop + ring 3; loop + ramp 5.
    The demo `demos/stunt-check/demo.Challenge.Gbx` copies one typical ride of each of the six kinds 1:1: only the blocks
    the car is in or on from 1 s before to 1 s after, plus the rest of each pipe / wall column it rides, moved whole cells
    sideways with 3+ empty cells between, heights kept (185 blocks; `topview.png`, drawn North up and East (−X) right,
    shows where each is). A first version took every block near the path (1,007): too full, the user said. For viewing in the editor: no start or finish. Pure pipe stunts
    (wallrides, pipe loops, turnarounds) were taken as covered; finer variants inside them were not looked for.

178. **Session workflow for a smaller token budget** (token-reduction handoff, step 1, session of 2026-10-08). `CLAUDE.md`
    now starts sessions from a handoff, forbids whole-file reads of `plan.md` / `decisions.md`, asks for quiet command
    output and summary-only research scripts, and runs targeted tests while iterating with the full suite once at the end.
    The data-repo details moved to `docs/data-repo.md`, since only some tasks need them and `CLAUDE.md` is paid for every
    session. A second SessionStart hook (`scripts/branch-status.sh`) syncs git: a cloud session may start from a shallow clone
    of its own branch only, so it missed history, newer pushes to its own remote branch, and `main` moving on, and the user
    kept having to say "pull and make sure". The hook unshallows (the repository is ~3 MB), fast-forwards to the remote
    branch when that is safe (clean tree, nothing local ahead), and reports a diverged branch or one behind `main` instead
    of merging: a merge can conflict and needs a session to resolve it. Sub-agents are
    not used to "soak up" tokens by default: they start cold and re-read context, which usually costs more in total; only a
    broad search or a data sweep whose summary alone must come back is worth one. One commit per PR on `main` is a GitHub
    setting (squash merge), not a session rule.
