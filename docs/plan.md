# Plan

How to use this file: each session takes the **first unchecked task** whose
prerequisites are met, does it, ensures `dotnet build` + `dotnet test` pass, ticks it,
and updates this file if something was learned.

Legend: 👤 = needs the user (in-game test or domain input) · 📝 = doc for user review, no code

---

## Phase 0 — Environment & scaffold

- [ ] **0.1 .NET SDK in the cloud container.** `dotnet` is not installed (checked in
  session 1). Add a SessionStart hook / setup-script note that installs the .NET 10 SDK
  (e.g. `dotnet-install.sh --channel 10.0`). Verify `dotnet --version`. Document in CLAUDE.md.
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
- [ ] **1.2 Read the reference map.** Add GBX.NET, load the map in a test, list blocks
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
- [ ] **3.2 Investigate TMTrackNN / pygbx data (time-boxed, read only small files).**
  Can their block lists / block-sequence encoding seed our catalog? Write findings in
  decisions.md. Do not import anything unverified.
- [ ] **3.3 👤 Seed set of Stadium blocks.** User supplies (or confirms from 3.2) data for a
  small set: road straight, start, finish, 1 curve size, slope up/down, maybe a
  checkpoint. Create `data/catalog/stadium.json`.
- [ ] **3.4 Catalog loader + schema validation.** Load catalog, reject malformed entries
  with clear errors. Tests with the seed set.
- [ ] **3.5 Builder: spec of raw blocks → .Gbx.** Place catalog blocks via GBX.NET using
  connector math (position + rotation). Test: build → read back → compare.
- [ ] **3.6 👤 In-game test** of a builder-generated track with a curve and a slope.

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
- [ ] **4.6 Checkpoints** (if required by user's rules — see open questions).

## Phase 5 — Random generator (minimal)

- [ ] **5.1 Seeded RNG wrapper** with deterministic behavior across platforms; tests.
- [ ] **5.2 Random walk over raw catalog blocks** producing a spec that passes Phase 4
  checks (backtracking on failure). Params: environment, length, seed.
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

- [ ] **7.1 📝👤 Physics table format + initial conservative values.** `data/physics/stadium.json`:
  e.g. max speed, acceleration per surface/slope, speed loss per curve radius, gravity,
  jump model inputs, safety margins. Values from user or clearly marked "estimate".
- [ ] **7.2 Speed simulation along a spec** (pure function: speed in/out per piece).
- [ ] **7.3 Check: curve radius vs. entry speed.**
- [ ] **7.4 Check: jump distance / height / landing zone.**
- [ ] **7.5 Check: loops/wallrides minimum entry speed.**
- [ ] **7.6 Generator respects physics checks.**
- [ ] **7.7 👤 Calibration hook-up:** user supplies measured data; confirm it drops into the
  table with no code change.

## Phase 8 — Track types

- [ ] **8.1 📝👤 Track type definitions** (tech, fullspeed, dirt): prefab weights and
  parameter preferences, as data. User defines them.
- [ ] **8.2 Generator honors track type.** **Milestone B: random mode complete.**

## Later (not scheduled yet)

- AI mode: agent-facing docs for the spec + validator errors; MCP server wrapper.
- Other TMUF environments (bonus) — catalog + physics data per environment.

---

## Open questions

Domain (answers needed from the user — Claude must not guess these):

1. **Block data source.** Where do true block names, footprints, heights and connector
   info come from? Options: (a) you build reference maps in the editor and we read them
   with GBX.NET, (b) TMTrackNN/pygbx data (to be checked in 3.2), (c) you type them in.
   Which do you prefer?
2. **Grid/unit facts.** Stadium block size (horizontal/vertical units), map size, and base
   height — please confirm from a reliable source rather than trusting Claude.
3. **Game version & file target.** TMNF (ESWC vs. Forever)? Which in-game title should the
   .Gbx be saved for? Must maps be validated (author time) before they're usable?
4. **Track surfaces in scope** for Stadium: road, dirt, platform, … which ones in the
   first milestone?
5. **Track type definitions.** What exactly characterizes tech / fullspeed / dirt for you
   (prefab mix, curve sizes, speed targets)? Any other types?
6. **Prefab list details.** Which loops, wallrides, jumps, curves exist in block mode, and
   which blocks compose each? Allowed parameter values (e.g. wallride lengths)?
7. **Checkpoints.** Required? How many / spacing rules?
8. **Track length.** In blocks, pieces, or estimated driving time?
9. **Physics numbers.** Top speed, acceleration, speed loss in curves, jump behavior —
   do you have initial values, or should we start with obviously conservative
   placeholders marked as estimates?
10. **Decoration/scenery.** Tracks on flat ground only, or do we need to handle terrain,
    pillars/supports for elevated road?

Technical:

11. **.NET in the cloud.** OK to add a SessionStart hook that installs the .NET 10 SDK
    each session (costs a little time per session)? Alternatively configure it in the
    environment's setup script.
12. **GBX.NET license/version.** Confirm we pin a specific GBX.NET version (latest stable
    at time of 1.2).
