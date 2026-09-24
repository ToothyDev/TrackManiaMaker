# Plan

How to use this file: each session takes the **first unchecked task** whose
prerequisites are met, does it, ensures `dotnet build` + `dotnet test` pass, ticks it,
and updates this file if something was learned.

Legend: 👤 = needs the user (in-game test or domain input) · 📝 = doc for user review, no code

---

## Phase 0 — Environment & scaffold

- [ ] **0.1 .NET SDK in the cloud container.** `dotnet` is not installed (checked in
  session 1). Add a SessionStart hook (`.claude/settings.json` + `scripts/`) that installs
  the .NET 10 SDK via `dotnet-install.sh --channel 10.0` only if missing (decision 18).
  Verify `dotnet --version`. Document in CLAUDE.md.
- [ ] **0.2 Solution scaffold.** `TrackManiaMaker.sln` with `src/TrackManiaMaker.Core`
  (classlib), `src/TrackManiaMaker.Cli` (console), `tests/TrackManiaMaker.Tests` (xUnit).
  Nullable + warnings-as-errors on. One trivial passing test. Build + test green.
- [ ] **0.3 CLI skeleton.** `generate`, `validate`, `build` commands that parse args and
  print "not implemented" (use `System.CommandLine` or plain arg parsing — decide and
  record in decisions.md). Test that `--help` works.

## Phase 1 — GBX.NET round trip (de-risk map I/O first)

- [ ] **1.1 👤 Provide a reference map.** User saves a tiny TMNF Stadium map in the editor
  (e.g. start → 3 straight road blocks → finish) and commits it to `testdata/`.
  We need a real file because GBX.NET needs a base map to edit, and it gives us true block
  names/coords. *(Blocks 1.2.)*
- [ ] **1.2 Read the reference map.** Add GBX.NET 2.x (pin latest stable), load the map in a test, list blocks
  (name, coord, direction). Record the exact block names found in `docs/decisions.md`
  or as the first catalog entries (with source = "reference map").
- [ ] **1.3 Write a map.** Starting from the reference map as template, programmatically
  write a map with start + N straights + finish; read it back; assert blocks match.
  CLI: `build --demo out.Gbx`.
- [ ] **1.4 👤 In-game test.** User opens the generated map in TMNF, drives it, confirms it
  loads, is validatable (author time can be set) and looks as expected. Record result.

## Phase 2 — Track spec format (doc first)

- [ ] **2.1 📝👤 Spec format doc.** Write `docs/spec-format.md`: JSON schema of a track
  spec (metadata: environment, track type, seed, generator version; list of pieces with
  prefab id + parameters; optional explicit start position). Include 2–3 examples and how
  validation errors reference pieces. **User reviews before any code.**
- [ ] **2.2 Spec model + JSON (de)serialization.** C# types + round-trip tests. Stable
  output (same spec → byte-identical JSON).

## Phase 3 — Block catalog

- [ ] **3.1 📝👤 Catalog schema doc.** `docs/catalog-format.md`: block id, game block name,
  environment, footprint (in grid units), connectors (local position, direction, height,
  surface), variants/rotations, source/provenance field. User reviews.
- [ ] **3.2 Block data from the game files (spike).** GBX.NET.PAK can read Nadeo `.pak`
  files; TMNF's Stadium pak contains the BlockInfo files with block units (footprint)
  and clips (connectors) — the authoritative source. Find out (docs/small samples only):
  does it open TMNF paks, which key/path is needed, which BlockInfo fields GBX.NET
  exposes. Write a tiny extractor that dumps names + units + clips to JSON. If it works,
  👤 user runs it locally against their TMNF install and commits the dump to
  `data/raw/`. Record findings in decisions.md.
- [ ] **3.3 Fallback / cross-check: pygbx data.** (See "Research notes" below.) Use pygbx's
  Stadium block names + unit offsets only to cross-check 3.2 or as fallback if 3.2 fails.
- [ ] **3.4 Seed set of Stadium road blocks** from 3.2/3.3 data + reference maps: road
  straight, start, finish, checkpoint, smallest curve, slope up/down. Road only
  (decision 20). Create `data/catalog/stadium.json` with provenance per entry. 👤 user
  confirms anything that data can't tell us (e.g. which clip = drivable road end).
- [ ] **3.5 Catalog loader + schema validation.** Load catalog, reject malformed entries
  with clear errors. Tests with the seed set.
- [ ] **3.6 Builder: spec of raw blocks → .Gbx.** Place catalog blocks via GBX.NET using
  connector math (position + rotation). Test: build → read back → compare.
- [ ] **3.7 👤 In-game test** of a builder-generated track with a curve and a slope.

## Phase 4 — Validator: geometry & connectivity (one check per task)

Each check: pure function, structured JSON error (`pieceIndex`, `checkId`, `message`,
`expected`, `actual`, `delta`), unit tests for pass + fail cases.

- [ ] **4.1 Validation result model + `validate` CLI** printing JSON. No checks yet.
- [ ] **4.2 Start and finish exist** (exactly one start, ≥1 finish, start first).
- [ ] **4.3 Connector compatibility** (exit of piece *i* matches entry of *i+1*: position,
  direction, height, surface).
- [ ] **4.4 Grid bounds** (all blocks inside the environment's map size, from data).
- [ ] **4.5 No self-intersection** (occupied grid cells don't overlap; include clearance
  rules if the catalog defines them).
- [ ] **4.6 Checkpoints are reachable** — checkpoints are optional, ordinary blocks with
  no spacing rules; only check that each one lies on the driven path (decision 21).

## Phase 5 — Random generator (minimal)

- [ ] **5.1 Seeded RNG wrapper** with deterministic behavior across platforms; tests.
- [ ] **5.2 Random walk over raw catalog blocks** producing a spec that passes Phase 4
  checks (backtracking on failure). Params: environment, target length, seed.
  Until physics exists, length = piece count; switch to estimated driving time in 7.x
  (decision 22).
- [ ] **5.3 `generate` CLI → spec JSON; `build` CLI → .Gbx.** Test: same seed = same bytes.
- [ ] **5.4 👤 In-game test** of 3 random seeds. **Milestone A: random driveable-ish track.**

## Phase 6 — Prefabs

- [ ] **6.1 📝👤 Prefab format + initial prefab list.** Doc: how a prefab is defined in data
  (blocks relative to entry, parameters as discrete options, exit connector). User
  confirms list and block composition (see open questions).
- [ ] **6.2 Prefab loader + expansion** (prefab + params → blocks). Tests.
- [ ] **6.3 Generator uses prefabs** instead of raw blocks.
- [ ] **6.4 Add prefabs one per task**: curves (per radius), ramp/jump, wallride, loop —
  each needs 👤 block composition data and an in-game check.

## Phase 7 — Physics

- [ ] **7.0 Physics research (time-boxed).** Look for published TMNF Stadium car numbers
  (top speed by surface, acceleration curve, braking, grip/turn radius vs. speed,
  gravity/air behavior). Sources: TMInterface docs/community, TMNF-X, speedrun/TAS
  write-ups. Session 2 found nothing reliable in a quick search. Record sources in
  decisions.md; anything not sourced is marked `"estimate"`.
- [ ] **7.1 📝👤 Physics table format + initial conservative values.** `data/physics/stadium.json`:
  e.g. max speed, acceleration per surface/slope, speed loss per curve radius, gravity,
  jump model inputs, safety margins. Values from user or clearly marked "estimate".
- [ ] **7.2 Speed simulation along a spec** (pure function: speed in/out per piece).
- [ ] **7.3 Check: curve radius vs. entry speed.**
- [ ] **7.4 Check: jump distance / height / landing zone.**
- [ ] **7.5 Check: loops/wallrides minimum entry speed.**
- [ ] **7.6 Generator respects physics checks; length becomes estimated driving time.**
- [ ] **7.7 👤 Calibration hook-up:** user supplies measured data; confirm it drops into the
  table with no code change.

## Phase 8 — Track types

- [ ] **8.1 📝👤 Track type definitions as data.** Draft from the user's description, then
  user reviews: **tech** = many tricky turns, braking, ideal-line demands, small/medium
  curves, lower speeds; **fullspeed** = big blocks, big maps, very high speed, many stunts
  (wallrides, big loops, combined elements), large radii; **dirt** = to be researched.
- [ ] **8.2 Generator honors track type.** **Milestone B: random mode complete.**

## Later (not scheduled yet)

- AI mode: agent-facing docs for the spec + validator errors; MCP server wrapper.
- Other TMUF environments (bonus) — catalog + physics data per environment.

---

## Research notes

- **Grid:** Stadium block unit is 32 × 8 × 32 m (W × H × D) per community sources (e.g.
  vjeux/trackmania-tas "Tiny Blocks" notes, TM2/TM2020 context). Stadium map is commonly
  32 × 32 blocks. *Still to verify for TMNF* from the reference map in 1.2 (grid size is
  stored in the map; block coords are in units).
- **pygbx** (GPL-3.0): `stadium_blocks.py` has ~360 Stadium block names → ids;
  `stadium_block_offsets.py` has each block's unit offsets (footprint). Offsets were
  generated with a ManiaScript editor plugin, i.e. from **TM2 (ManiaPlanet) Stadium**,
  not TMNF — names mostly overlap but must be verified. **No connector/clip data.**
  GPL-3 license: don't copy the file into our repo; use it only for cross-checking
  (decision 19).
- **TMTrackNN:** encodes blocks as one-hot block id + normalized XYZ offset from the
  previous block + one-hot rotation (N/E/S/W). Its `block_utils.py` has a `CONNECT_MAP`
  (which block ids may follow which) for tech tracks — a hint, not data we rely on.
  Nothing else useful for our catalog.
- **GBX.NET:** has `GBX.NET.PAK` (MIT) for reading Nadeo `.pak` files, which contain the
  real BlockInfo (units + clips). Most promising authoritative source → task 3.2.

## Open questions

1. **(3.2)** If the pak route works, you'll need to run a small tool locally against your
   TMNF install (Claude doesn't have the game files). OK?
2. **Dirt track type:** you described tech and fullspeed; what characterizes dirt for you
   (dirt surface blocks, jumps, drifting)? Not needed until Phase 8.
3. **Elevated road / pillars:** decided to start on flat ground at base height; revisit
   when slopes/jumps arrive (decision 20).

## Answered (session 2)

- Block data source → check GBX.NET first (task 3.2), pygbx as cross-check.
- Simple facts → Claude looks them up via web search.
- Game version → TMNF, latest 2.11.25.
- Scope of surfaces → start with very basic road only.
- Checkpoints → optional ordinary blocks, no spacing rules; player must pass all to finish.
- Track length → estimated driving time (preferred).
- Physics numbers → Claude researches; best estimates if nothing is found.
- .NET install → SessionStart hook (decision 18). GBX.NET → pin latest stable.
