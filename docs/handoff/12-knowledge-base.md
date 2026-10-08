# Handoff: 12 Knowledge base for a smaller token budget

**Status:** ready (12.5 next) · **Task:** Phase 12 in docs/plan.md · **Generator version:** unchanged

## Goal
A session can start a typical task after reading a few k tokens instead of tens of thousands, and the
docs follow common Claude Code practice: a lean `CLAUDE.md`, on-demand skills, an index for decisions,
a plan with open work only, one handoff per open task. No generator behaviour changes.

## Read first (only these)
- docs/plan.md Phase 12
- decisions 178, 179, 181
- `CLAUDE.md` (already in context)

## State now
- 12.1 ✅ lean workflow in `CLAUDE.md`; `scripts/branch-status.sh` SessionStart hook: full history,
  fast-forward to the remote branch, report a diverged branch or one behind `main` (decision 178).
- 12.2 ✅ `docs/decisions/NNN.md` + index; finished phases in `docs/archive/plan-done.md` (decision 179).
- 12.3 ✅ skills `handoff` (template), `data-repo` and `finish-pr` (pre-merge cleanup; handoffs are
  branch-only, `main` keeps `docs/handoff/` empty); finished wallride handoffs deleted (last in git
  commit 80e2141); research scripts moved to `tools/research/`; `CLAUDE.md` rewritten around a
  "where things are" table.
- 12.4 ✅ generator and physics files split into partial classes by topic; `Lay` moved to its own
  file but not split (its local functions share its locals; optional task 12.6). Specs unchanged (decision 181).
- `finish-pr` skill now also retitles and rewrites the PR description (user, 2026-10-08).
- User (2026-10-08): full creative liberty over the docs and `CLAUDE.md`; follow Claude Code best practice.
- Session 2026-10-08 (user's token-diet ideas): `CLAUDE.md` gets a `jq -c` recipe for `simulate` (~3k → ~0.7k
  tokens on a 47-piece track) and the `scout` rule; `.claude/agents/scout.md` (Haiku, read-only; Sonnet per call
  for big reads that need understanding; thresholds ~5k / ~20k tokens read); the `data-repo` skill says to reuse
  `tools/research/dump/` + `loops/common.py`, edit scripts instead of copying, and write findings down at once.
  Already in place, no change: grep-first reads, summary-only scripts, quiet git/7z/installs.

## Findings / data
- Startup cost measured 2026-10-02 for task 10.5d (file sizes, ≈ 4 bytes/token): lean ~20k, realistic
  ~45k, everything ~75k; `decisions.md` whole ~80k (317 KB by 10-08), `plan.md` whole ~25k (95 KB).
- After 12.2: decision index 20 KB (~5k tokens), `plan.md` 11 KB (~3k).
- Large code files (KB): `Areas/AreaLayout.cs` 159, `Generation/RandomGenerator.cs` 96,
  `Catalog/CatalogJson.cs` 47, `Physics/SpeedSimulation.cs` 44, `Physics/DrivingLine.cs` 36,
  `Prefabs/PrefabJson.cs` 34, `Specs/SpecJson.cs` 31. A wallride task used ~10–15 KB of the generator.
- The user's other ideas and the verdicts: sub-agents to "soak up" tokens — mostly no (they start cold
  and re-read context, decision 178); fewer commits — the user made "Squash and merge" the only method.
- `handoff-cleared` status (decision 180) stays pending on this PR until `/finish-pr`; that is expected.

## Next steps
1. 12.5: re-measure the startup cost of a realistic task (what a session reads to begin it) and record
   before/after in a decision.
2. Before the merge: `/finish-pr` (archives Phase 12, deletes this handoff).

## Open questions for the user
- Make `handoff-cleared` a required status check for `main` (Settings → Rules → Rulesets, or Branches).
