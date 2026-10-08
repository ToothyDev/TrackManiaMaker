# Handoffs

Empty on `main`. A handoff lives on a PR's branch only: the first session of a multi-session PR creates
it (`handoff` skill), later sessions read it first and keep it current, and `/finish-pr` deletes it before
the merge, after its lasting facts moved into decisions, topic docs or the plan's backlog (decision 180).
