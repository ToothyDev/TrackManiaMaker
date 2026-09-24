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
