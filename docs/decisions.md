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
