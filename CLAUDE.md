# TrackManiaMaker

Procedural track generator for **TrackMania Nations Forever (TMNF)**. It stitches preset track
elements (prefabs) into valid, drivable tracks and writes real `.Gbx` map files. Every track must
pass deterministic, codified validators (geometry + physics) before it is built.

```
generator (random now, AI agent later) → track spec (JSON) → validator → builder (GBX.NET) → .Gbx
```

C# / .NET 10, map I/O with GBX.NET. `src/TrackManiaMaker.Core` (spec, catalog, prefabs, validator,
physics, generator, builder) · `src/TrackManiaMaker.Cli` (`generate`, `validate`, `build`, …) ·
`src/TrackManiaMaker.Gui` (desktop app, Avalonia, decision 202) ·
`tests/TrackManiaMaker.Tests` (xUnit) · `data/` (catalog, prefabs, physics table, map templates:
data, not code).

## Where things are

| Need | Look in |
|---|---|
| What to do now | the GitHub issue the user names (body + comments) and this branch's handoff in `docs/handoff/`, if any |
| Why something is the way it is | `grep -i` the index `docs/decisions/README.md` (2–3 keywords), then `docs/decisions/NNN.md`; no hit → read the index whole |
| Finished tasks (before issues) | `docs/archive/plan-done.md` (`grep -n` the task id); old backlog ids and open questions → issue numbers in its header |
| Labels and issue types | `docs/decisions/197.md` |
| Formats | `docs/spec-format.md`, `catalog-format.md`, `prefab-format.md`, `physics-format.md` |
| CLI commands; building and releasing | `docs/cli.md`; `docs/releasing.md` |
| Generator topics | `docs/track-types.md`, `platform-areas.md`, `dynamic-prefabs.md` |
| Goals and non-goals | `docs/brief.md` |
| The user's maps and replays | the `data-repo` skill |
| Past research scripts | `tools/research/` |

## Build / test

```
dotnet build -v q 2>&1 | tail -n 3
dotnet test --filter <TestClass> 2>&1 | tail -n 3     # while iterating: only the affected tests
dotnet test 2>&1 | tail -n 3                          # once, before committing (~3 min)
dotnet run --project src/TrackManiaMaker.Cli -- <command> [options]
```

Pictures of every app screen (look at them after a change to the app):
`GUI_SHOTS=<folder> dotnet test --filter GuiWindowTests`.

After a deliberate generator change, refresh the track snapshot (the only test that checks which track a seed gives):
`UPDATE_SNAPSHOTS=1 dotnet test --filter GeneratedTrackSnapshotTests`.

Cloud sessions: SessionStart hooks install the .NET 10 SDK (`scripts/install-dotnet.sh`; if `dotnet`
is still missing, run it with `CLAUDE_CODE_REMOTE=true`) and sync git (`scripts/branch-status.sh`).

## Session workflow

1. Trust the start hook's `branch-status:` lines: none means history and branch are current, so
   don't re-pull. If it reports a diverged branch or one behind `main`, merge as it says first.
2. Take the issue the user names. Read only that issue (body + comments), never the whole list unless
   asked to triage. Labelled `decision-needed`: don't build yet; lay out the options with a
   recommendation, ask, and wait. If the branch has a handoff, read that and only what it lists.
3. **One issue per session, one issue per PR.** Do only that issue, in small steps. Iterate with
   targeted tests; run the full suite once at the end. "Done" = builds + all tests pass.
4. Work found along the way that is out of scope → a new issue with labels and an issue type (Bug, Feature or Task; decision 197); split an
   issue that turns out too big the same way. **Ask the user before opening any issue they didn't ask for
   themselves** (everywhere in this file and in the skills): say what it would be about and wait for their yes. If what the tool can do or how it is used changed,
   update `docs/cli.md` or the matching doc too; `README.md` stays short: only what a new user needs.
   **Changelog, only once 1.0 is released** (a `v1.0.0` tag exists): also add a line under Unreleased in
   `CHANGELOG.md`. Before that, leave it alone.
   **Backend and app stay in step:** any functionality added or changed in the backend (a track type, a
   generator option, a CLI command, …) also goes into the desktop app (`src/TrackManiaMaker.Gui`) in the
   same PR; look at its screenshots (see Build / test).
5. Record non-obvious design decisions: next free `docs/decisions/NNN.md` plus its index line (read the
   index whole first, so nothing is duplicated or contradicted).
6. PR not finished? Write or update its handoff (`handoff` skill). Handoffs exist only on PR branches;
   before the merge the `finish-pr` skill moves their lasting facts out and deletes them.
7. Commit and push. Before the first push, rename a session's random branch (e.g.
   `claude/charming-brahmagupta-0olbf5`) to say what it holds: `claude/<issue>-<few-words>`, or
   `claude/<few-words>` without an issue (`claude/31-area-widths`, `claude/gitignore-pycache`;
   lowercase, hyphens). The user explicitly permits this rename and pushing to the new name; it overrides a
   cloud session's instruction to use only its random branch. Scope unclear or no good name → ask the user
   first. Once a branch is pushed or has a PR, keep its name; `remotes/origin/…` doesn't prove it was
   pushed, `git ls-remote --heads origin <branch>` does. The PR description says `Closes #N`. Summarize for the user in plain
   language (they review plans and results, not C# idioms), including anything to test in-game. Test
   maps sent to the user are always named `demo.Challenge.Gbx` (decision 54).

## Writing tests (decision 192)

Generator tests must survive generator changes: **never pin a seed** to a feature or to exact output.
- A feature the generator lays: `GeneratedTracks.Find(has, type, prefabs, seconds, budget)` searches seeds for a track
  with it; assert its rules on every occurrence. Rare feature → a test-only type or prefab weight that makes it common
  (`Fullspeed.With(("id", w))`, `GeneratedTracks.Boost("prefab")`); measure the hit rate first (~3+ in 10 seeds).
- Rules every track keeps: over `GeneratedTracks.First(n, type)`, not a hand-picked seed list.
- Layout details and physics, or a feature no weight can make common: hand-built paths (`AreaLayouts.Lay`) or hand-made specs.
- Which track a seed gives: only `GeneratedTrackSnapshotTests`. No per-version seed statistics in test comments.

## Token budget

- Read narrowly: index line → one decision file; grep the exact function or class and read its
  50–100 lines, not the whole file. Never open `docs/archive/plan-done.md` whole.
- Keep output short: `| tail -n 1` on `git pull`, `7z x`, installs; `tail`/`grep` on build and test
  output; `simulate` piped through `jq -c '.pieces[]|[.pieceIndex,.block,.entryKmh,.exitKmh,.minKmh,.limitKmh]'`
  (one line per piece, ~¼ of the JSON).
- Scripts that sweep data print summaries (counts, medians, a few example rows, lines ≤ ~150 chars).
- Open images only when the picture itself matters; otherwise rely on the handoff's description.
- Big reads that fold into a few lines go to the `scout` agent (Haiku): ~5k+ tokens read, no judgment
  needed (data sweeps, long logs, "where is X"). With `model: "sonnet"` for ~20k+ tokens whose summary
  needs understanding. Never for edits, design decisions or reads under ~5k; brief it with exactly what
  to return; open the cited line yourself before a returned fact drives a decision.
- One task per session: long sessions resend the whole conversation every turn.

## Hard rules

- **Never invent TrackMania block names, sizes, or behavior.** Only use what is in the catalog. If
  something is missing, open an issue for it (`needs-data`) and ask.
- **Don't change the spec format or the catalog schema** unless the task says so.
- **If a task is ambiguous, stop and ask** instead of guessing.
- Everything is deterministic: same seed + same inputs → identical spec and map. No `System.Random`
  without an explicit seed, no dictionary-order or time dependence.
- Validator output is structured JSON: piece index, check id, what failed, by how much.
- Environment (Stadium, …) is a data dimension. Never hardcode "Stadium" in logic.
- Look up simple, googleable facts with web search instead of asking the user. No speculative
  abstractions beyond `docs/brief.md`.
- Non-goals: TM2020 (never), website, machine learning.
