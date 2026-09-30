# TrackManiaMaker

Procedural track generator for **TrackMania Nations Forever (TMNF)**. It stitches
preset track elements (prefabs) into valid, drivable tracks and writes real `.Gbx`
map files. Every track must pass deterministic, codified validators (geometry +
physics) before it is built.

Full brief: `docs/brief.md` · Roadmap: `docs/plan.md` · Decisions: `docs/decisions.md`
Spec format: `docs/spec-format.md` (once written) · Catalog: `data/` (once created)

The user's maps and replays (for surveys and physics measurements) are in the private
repository `ToothyDev/TrackManiaMakerData` (7z archives, see its README): attach it with
`add_repo` and clone it when a task needs them, extract into a scratch directory — never
ask the user to upload them again, and never copy them into this repository.
Extract with `7z x` (`apt-get install -y p7zip-full`); replay files there are named
`*.Replay.gbx` (lowercase), and the collection holds other environments too. The survey
(`survey`, README) rebuilds `data/raw/stadium-survey.json`; `python3 scripts/stadium-catalog.py`
then rebuilds `data/catalog/Stadium.json`. One-off measurements (decisions 88–91, 93) were done
with throw-away scripts or a small C# console project referencing `TrackManiaMaker.Core`
(`ReplayReader.Read`, `BlockShapes.Place`); the methods are in the decisions.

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
dotnet build
dotnet test
dotnet run --project src/TrackManiaMaker.Cli -- <command> [options]
```

In cloud sessions the .NET 10 SDK is installed automatically by a SessionStart hook
(`scripts/install-dotnet.sh`, apt package `dotnet-sdk-10.0`, decision 26). If `dotnet`
is still missing, run `CLAUDE_CODE_REMOTE=true scripts/install-dotnet.sh` manually.

## Workflow for every session

1. Open `docs/plan.md`, take the **first unchecked task** (skip tasks marked 👤 that
   are waiting on the user; tell the user they are pending).
2. Do only that task. Keep changes small.
3. Make sure `dotnet build` and `dotnet test` pass. "Done" = builds + all tests pass.
4. Tick the task in `docs/plan.md`. If something was learned, update the plan
   (add/split/reorder tasks, add open questions).
   If the task changes what the tool can do or how it is used, update `README.md`
   (user-facing: features + usage) in the same commit.
5. Record any non-obvious design decision in `docs/decisions.md`.
6. Commit and push. Summarize for the user in plain language (they review plans and
   results, not C# idioms), including anything they need to test in-game.
   Test maps sent to the user are always named `demo.Challenge.Gbx` (decision 54).

## Hard rules

- **Never invent TrackMania block names, sizes, or behavior.** Only use what is in the
  catalog. If something is missing, add it to "Open questions" in `docs/plan.md` and ask.
- **Don't change the spec format or the catalog schema** unless the task says so.
- **"Done" means the solution builds and all tests pass.**
- **If a task is ambiguous, stop and ask** instead of guessing.
- **Record non-obvious design decisions** and their reasons in `docs/decisions.md`
  so they don't get undone later.
- Everything must be deterministic: same seed + same inputs → identical spec and map.
  No `System.Random` without an explicit seed, no dictionary-order or time dependence.
- Validator output is structured JSON: piece index, check id, what failed, by how much.
- Environment (Stadium, …) is a data dimension. Never hardcode "Stadium" in logic.
- Budget is limited: don't read large dependency sources or big files unless needed;
  prefer focused tasks. Look up simple, googleable facts with web search instead of
  asking the user. No speculative abstractions beyond `docs/brief.md`.
- Non-goals: TM2020 (never), GUI/website, machine learning.
