---
name: finish-pr
description: Prepare the current branch's PR for merging into main - move lasting findings out of the handoff, open issues for leftover work, delete the handoff, retitle the PR. Use when the user says the PR is ready to merge, or invokes /finish-pr.
---

# Finishing a PR

Handoffs exist only on PR branches; `main` keeps `docs/handoff/` empty except its README. Before the
merge, nothing in the handoff may be lost that a later session would need.

1. Sync: `git fetch -q origin main` and merge `origin/main` if behind; resolve conflicts.
2. Read the branch's handoff(s) in `docs/handoff/`. For each fact in it, decide where it lives on:
   - a decision and its reason → `docs/decisions/NNN.md` (+ index line), if not already recorded;
   - how something works or is built (physics numbers, real-map patterns) → the topic doc or the decision
     that owns it;
   - work not done in this PR → a new issue (a few lines with the key numbers and the user's words,
     labels and issue type as in decision 197), linked from the PR;
   - progress notes, "state now", next steps already done → drop.
3. Issues: the PR's issue is closed by `Closes #N` in its description; a found issue that this PR
   doesn't close gets a comment with what was learned.
4. Delete the handoff and any images or traces only it used (`git rm`). Research scripts that a decision
   cites go to `tools/research/`.
5. `README.md` up to date with what the tool can do and how it is used.
6. `dotnet build` and the full `dotnet test` pass. Commit ("Finish PR: …") and push.
7. Rewrite the PR's title and description (GitHub tools) to match what the whole PR does now, not what
   it set out to do: read `git log --oneline origin/main..HEAD` and the diff stat. Title: short, what
   changed. Description: plain-language summary by topic, decisions added, anything to test in-game,
   `Closes #N`.
   With "Squash and merge" the title becomes the commit on `main`, so it must be right.
   If the PR is a draft, mark it ready for review (`update_pull_request` with `draft: false`).
8. Tell the user in plain language what moved where and that the PR is ready to merge (the
   `handoff-cleared` status turns green on this push).
