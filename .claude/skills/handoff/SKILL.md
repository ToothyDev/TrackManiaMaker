---
name: handoff
description: Write or update a handoff in docs/handoff/ so the next session can continue without redoing research. Use at the end of a session that leaves work unfinished, before a multi-session task, or when the user asks for a handoff.
---

# Writing a handoff

A handoff is the single entry point for the next session on a task: it says exactly what to read
and carries the findings in text, so nobody re-runs the research or re-opens raw data.

## Rules

- One handoff per open task: `docs/handoff/<task id>-<short-name>.md`. Update it instead of writing
  a second one; delete it when the task is done (git history keeps it). Link it from the task in
  `docs/plan.md`.
- **Read first** lists only what is needed: task ids, decision numbers, and code as
  `file: class/function` or a line range. Never "read decisions" or "read the plan".
- Put numbers in text: key measurements, medians, counts, what a replay showed. Link a raw file only
  when the next session must run something on it.
- Describe screenshots in one sentence each. Keep an image file only when the picture itself matters
  (an in-game look the user must judge), and say what it shows.
- Quote the user where their words constrain the work.
- Keep it under ~150 lines. Facts that stay true after the task (physics numbers, how real maps build
  something) belong in a decision or the topic doc, not only here.

## Template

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
<Key numbers and what screenshots/replays show, in text. Raw files only if needed.>

## Next steps
1. …

## Open questions for the user
- …
```
