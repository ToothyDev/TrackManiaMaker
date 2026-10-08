#!/usr/bin/env bash
# SessionStart hook (decision 178). A cloud session may start from a shallow clone of its own branch only,
# so it can miss history, newer commits on its own remote branch, and main moving on. This script:
#  - fetches the full history (the repository is a few MB),
#  - fast-forwards the branch to its remote when it is simply behind and the working tree is clean,
#  - reports anything it could not fix (diverged branch, behind main). Prints nothing when all is current.
[ "${CLAUDE_CODE_REMOTE:-}" = "true" ] || exit 0
cd "${CLAUDE_PROJECT_DIR:-.}" || exit 0

if [ "$(git rev-parse --is-shallow-repository 2>/dev/null)" = "true" ]; then
  git fetch -q --unshallow origin 2>/dev/null
fi
git fetch -q origin 2>/dev/null || { echo "branch-status: git fetch failed; history and remote state may be stale."; exit 0; }

branch=$(git branch --show-current)
if [ -n "$branch" ] && git rev-parse -q --verify "origin/$branch" >/dev/null; then
  behind=$(git rev-list --count "HEAD..origin/$branch")
  ahead=$(git rev-list --count "origin/$branch..HEAD")
  if [ "$behind" -gt 0 ]; then
    if [ "$ahead" -eq 0 ] && [ -z "$(git status --porcelain)" ] && git merge -q --ff-only "origin/$branch" 2>/dev/null; then
      echo "branch-status: fast-forwarded $branch by $behind commits from origin/$branch."
    else
      echo "branch-status: $branch is $behind behind and $ahead ahead of origin/$branch (or has local changes). Reconcile before starting: git merge origin/$branch."
    fi
  fi
fi

if git rev-parse -q --verify origin/main >/dev/null; then
  behind_main=$(git rev-list --count HEAD..origin/main)
  if [ "$behind_main" -gt 0 ]; then
    echo "branch-status: ${branch:-HEAD} is $behind_main commits behind origin/main. Run 'git merge origin/main' before starting."
  fi
fi
