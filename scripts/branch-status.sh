#!/usr/bin/env bash
# SessionStart hook: a cloud session clones only its own branch, so it does not see main moving on.
# Fetch main and say how far behind the branch is. Prints nothing when it is up to date.
[ "${CLAUDE_CODE_REMOTE:-}" = "true" ] || exit 0
cd "${CLAUDE_PROJECT_DIR:-.}" || exit 0
git fetch -q origin main 2>/dev/null || exit 0
behind=$(git rev-list --count HEAD..origin/main 2>/dev/null) || exit 0
if [ "$behind" -gt 0 ]; then
  echo "Branch $(git branch --show-current) is $behind commits behind origin/main: run 'git merge origin/main' before starting."
fi
