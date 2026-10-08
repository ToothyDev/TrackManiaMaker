# Handoff: cut the tokens a session reads before it can work

**Status:** in progress (session of 2026-10-08; the PR backlog is clear). This is a docs/structure pass
and changes no generator behaviour.

## Why

A token-usage test (session of 2026-10-02) measured what a session would read to start task 10.5d
(wallrides). It measured file sizes only (≈ 4 bytes per token):

| Read before working | Tokens (est.) |
|---|---|
| Lean (handoff, task, 4 decisions, generator excerpts) | ~20k |
| Realistic (plus tests, physics excerpts, tools, 5 screenshots) | ~45k |
| Everything relevant read in full | ~75k |
| Opening `decisions.md` whole (~200 KB) | ~50k on its own |
| Opening `plan.md` whole (~95 KB) | ~25k on its own |

One decision costs ~350–600 tokens and one plan step ~250–450, so 1–2 decisions plus 3–4 plan steps cost
about 2–3k tokens, *if* the session can find them without opening the whole file. Most of the waste is in
finding things, not in reading what is needed.

## What to do (in this order)

1. **Archive finished work.**
   - Move ticked phases out of `docs/plan.md` into `docs/plan-archive.md` (on main: 90 ticked tasks
     against 4 open).
   - Move superseded or old decisions to `docs/decisions-archive.md`, and keep the main file to the
     decisions that still constrain current work. Keep the numbering, so references stay valid.
2. **Add a decision index.** Put one line per decision (`142 – <title> – active/superseded by N`) at the
   top of `decisions.md` or in its own `decisions-index.md`. Indexing all ~145 decisions costs ~2k tokens.
3. **Give decisions searchable headings.** Today they are numbered list items (`142. **…**`), which takes
   several greps to find. Use headings like `## 142. Title` so one `grep -n` or one anchor finds each.
4. **Give handoffs a fixed format** (see the template below) and make the handoff the single entry
   point: it names exactly what to read. When a newer handoff replaces an older one, delete or merge
   the old one. For example, `wallrides-10.5.md` sat next to `wallrides-10.5d.md` and overlapped it.
5. **Summarise heavy material inside the handoff.**
   - Screenshots cost ~1.5k tokens each; one sentence about what each shows usually replaces them. Keep
     the image files only for when the picture itself matters.
   - Replay traces (e.g. 23 KB): put their key numbers in the handoff.
6. **Split big code files by topic.** `RandomGenerator.cs` is ~72–76 KB, so a wallride task reads all of
   it to use 10–15 KB. Use partial classes, e.g. `RandomGenerator.Wallrides.cs`. Do the same for
   `SpeedSimulation.cs` (~41 KB) and `DrivingLine.cs` (~35 KB) if they divide cleanly. This is a pure
   move with no behaviour change; tests must stay green.
7. **Rework the plan / phase / task structure.** `plan.md` mixes roadmap, task text, history and open
   questions. Proposals to weigh:
   - `plan.md` holds only the current phase and its open tasks, each a few lines that link to a handoff
     or decisions instead of carrying the full story.
   - Finished phases go to the archive (point 1). Open questions get their own short section or file.
   - Use one task-id scheme (today `10.5`, `10.5b`, `10.5c`, `10.5d`, `10.3 (was 9.11)` …) and avoid
     renumbering, so references stay stable.
8. **Improve `CLAUDE.md`.** It is loaded in every session, so every line costs every time. Things to
   review:
   - Point the session workflow at "read the handoff first, and only what it lists", not "open
     `docs/plan.md`".
   - Add a rule to use `grep -n` / line ranges for `decisions.md` and `plan.md`, never whole-file reads.
   - Add a rule that every finished session updates or writes a handoff in the fixed format.
   - Trim or move details that only some tasks need (data repo extraction steps, one-off measurement
     methods) into the docs they belong to, leaving a one-line pointer.
9. **Session habits.** Use one task per session. Long sessions resend the whole conversation every turn;
   caching makes it cheaper but it still counts.

10. **User's additions (2026-10-08), with the verdict on each.**
    - *Defined workflow / best practices* (iterate fast, full test suite last): **yes**, part of point 8.
      While iterating run only the affected tests (`dotnet test --filter <Class>`); the full suite
      (~3 min, 680+ tests) runs once before the commit.
    - *Read code narrowly* (grep the exact function, read its 50–100 lines): **yes**, a `CLAUDE.md` rule.
    - *Research scripts print summaries* (counts, medians, a few example rows, lines cut to ~150 chars):
      **yes**, a `CLAUDE.md` rule.
    - *Quiet commands* (`| tail -n 1` on `git pull`, `7z x`, build and test output; only the needed part
      of `simulate`): **yes**, a `CLAUDE.md` rule.
    - *Short findings notes in the repo* (build pattern, physics numbers, written early): **yes**, but as
      the handoff's "Findings / data" section rather than a new kind of file. Decision 169 already does
      some of this. Long-lived facts (physics numbers) go into the doc they belong to.
    - *Cheaper sub-agents to soak up tokens*: **mostly no.** A sub-agent starts cold and re-reads what
      the main session already knows, so it usually costs more in total. Use one only for a broad search
      or a large data sweep where just the summary has to come back. Not a default.
    - *Fewer commits before merge*: **settings change, user side.** Commits cost almost no tokens. To get
      one commit per PR on `main`, merge PRs with GitHub's "Squash and merge" (it can be made the only
      allowed method in the repository settings). Sessions keep committing normally.
    - *Branches seem behind / history cut off in cloud sessions*: **fixed by a hook.** A cloud session may
      start from a shallow clone of its own branch only: it misses older history, pushes to its own remote
      branch made after the clone, and `main` moving on. `scripts/branch-status.sh` (SessionStart)
      unshallows, fast-forwards to the remote branch when safe, and reports a diverged branch or one behind
      `main`. `CLAUDE.md` says to trust it rather than re-pull.

## Order (decided 2026-10-08)

Cheapest wins first, so every later session already benefits:

1. ✅ (decision 178) **`CLAUDE.md` + session habits** (points 8, 9, 10): handoff-first workflow, narrow reads, quiet
   commands, summary-only scripts, targeted tests while iterating, the "behind main" hook.
2. ✅ (decision 179, one file per decision instead of headings) **Archive + index + headings** for `plan.md` and `decisions.md` (points 1–3, 7). Biggest saving.
3. **Handoff format and cleanup** (points 4, 5): fold old handoffs, describe screenshots in text.
4. **Split large code files** (point 6): pure moves, tests stay green.
5. **Re-measure** the startup cost and record the before/after in a decision.

## Proposed fixed handoff format

```markdown
# Handoff: <task id> <short title>

**Status:** ready / waiting on <what> · **Task:** <id> in docs/plan.md · **Generator version:** <x>

## Goal
<2–4 sentences: what "done" looks like.>

## Read first (only these)
- docs/plan.md task <id>
- decisions <n>, <m>
- <file>: <class/function names, or line range>

## State now
<What already works and what is provisional. User quotes that constrain the work.>

## Findings / data
<Key numbers and what the screenshots show, in text. Link raw files only if needed.>

## Next steps
1. …

## Open questions for the user
- …
```

## Done when

- `plan.md` and `decisions.md` each read in a few k tokens for the current work, with archives beside
  them.
- Decisions have an index and searchable headings.
- `CLAUDE.md` describes the handoff-first workflow, and handoffs follow the template.
- Large generator/physics files are split by topic.
- `dotnet build` and `dotnet test` still pass.
- Re-measure the 10.5d-style startup cost (or whatever task is current) and record the before/after in
  `docs/decisions.md`.
