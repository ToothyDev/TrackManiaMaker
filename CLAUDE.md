# TrackManiaMaker

Procedural track generator for **TrackMania Nations Forever (TMNF)**. It stitches
preset track elements (prefabs) into valid, drivable tracks and writes real `.Gbx`
map files. Every track must pass deterministic, codified validators (geometry +
physics) before it is built.

Full brief: `docs/brief.md` · Open work: `docs/plan.md` (finished: `docs/archive/`) ·
Decisions: `docs/decisions/` (index: `README.md`, one file each)
Spec format: `docs/spec-format.md` · Catalog: `data/`

The user's maps and replays (surveys, physics measurements): `docs/data-repo.md`.

## Architecture (one pipeline, everything flows through the track spec)

```
generator (random now, AI agent later) → track spec (JSON) → validator → builder (GBX.NET) → .Gbx
```

- `src/TrackManiaMaker.Core` – spec model, catalog loading, prefabs, validator, physics, generator, builder.
- `src/TrackManiaMaker.Cli` – commands `generate`, `validate`, `build`.
- `tests/TrackManiaMaker.Tests` – xUnit tests.
- `data/` – block catalog, prefab definitions, physics table (JSON), map templates
  (`data/templates/`, decision 30). Data, not code.

Language: C# / .NET 10 (LTS). Map I/O: GBX.NET (NuGet).

## Build / test

```
dotnet build -v q 2>&1 | tail -n 3
dotnet test --filter <TestClass> 2>&1 | tail -n 3     # while iterating: only the affected tests
dotnet test 2>&1 | tail -n 3                          # once, before committing (~3 min)
dotnet run --project src/TrackManiaMaker.Cli -- <command> [options]
```

In cloud sessions SessionStart hooks install the .NET 10 SDK (`scripts/install-dotnet.sh`,
decision 26; if `dotnet` is still missing, run it with `CLAUDE_CODE_REMOTE=true`) and sync git
(`scripts/branch-status.sh`): full history, fast-forward to the remote branch, report if behind `main`.

## Workflow for every session

1. Trust the `branch-status:` lines from the start hook: no line means history and branch are current;
   don't re-pull. If it reports a diverged branch or one behind `main`, merge as it says first.
   Prefer one fresh branch per task.
2. Start from the handoff in `docs/handoff/` that the user or the plan's **Next up** line names, and
   read only what it lists. Without a handoff, take the first unchecked task in `docs/plan.md`
   (skip 👤 tasks waiting on the user and tell them they are pending).
3. Do only that task. Keep changes small. Iterate with targeted tests; run the full suite once at
   the end. "Done" = builds + all tests pass.
4. Tick the task in `docs/plan.md` and update the plan if something was learned. If the task changes
   what the tool can do or how it is used, update `README.md` in the same commit.
5. Record any non-obvious design decision as `docs/decisions/NNN.md` plus its index line.
6. If work remains, write or update its handoff (findings and numbers in text, so the next session
   need not redo the research); delete handoffs that are finished or replaced.
7. Commit and push. Summarize for the user in plain language (they review plans and results, not C#
   idioms), including anything to test in-game. Test maps sent to the user are always named
   `demo.Challenge.Gbx` (decision 54).

## Reading and output (token budget)

- Decisions: read the index line, then only `docs/decisions/NNN.md` for the ones you need. Archived tasks:
  `grep -n` the id in `docs/archive/plan-done.md` and read that range. Large code files: grep the exact
  function or class and read its 50–100 lines.
- Keep command output short: `| tail -n 1` on `git pull`, `7z x` and installs; `tail` or `grep` on
  build, test and `simulate` output for the lines that matter.
- Scripts that sweep data print summaries (counts, medians, a few example rows, lines ≤ ~150 chars).
- Describe screenshots in text in the handoff; open an image only when the picture itself matters.
- Sub-agents only for a broad search or data sweep where just the summary must come back.

## Hard rules

- **Never invent TrackMania block names, sizes, or behavior.** Only use what is in the
  catalog. If something is missing, add it to "Open questions" in `docs/plan.md` and ask.
- **Don't change the spec format or the catalog schema** unless the task says so.
- **"Done" means the solution builds and all tests pass.**
- **If a task is ambiguous, stop and ask** instead of guessing.
- **Record non-obvious design decisions** and their reasons in `docs/decisions/`
  so they don't get undone later.
- Everything must be deterministic: same seed + same inputs → identical spec and map.
  No `System.Random` without an explicit seed, no dictionary-order or time dependence.
- Validator output is structured JSON: piece index, check id, what failed, by how much.
- Environment (Stadium, …) is a data dimension. Never hardcode "Stadium" in logic.
- Budget is limited: don't read large dependency sources; prefer focused tasks. Look up simple, googleable facts with web search instead of
  asking the user. No speculative abstractions beyond `docs/brief.md`.
- Non-goals: TM2020 (never), GUI/website, machine learning.
