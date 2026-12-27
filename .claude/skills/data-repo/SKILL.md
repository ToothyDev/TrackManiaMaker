---
name: data-repo
description: How to get and use the user's own TrackMania maps and replays (private repo ToothyDev/TrackManiaMakerData) for surveys, catalog rebuilds and physics measurements. Use whenever a task needs real maps or replays.
---

# The user's maps and replays

The user's maps and replays (for surveys and physics measurements) are in the private
repository `ToothyDev/TrackManiaMakerData` (7z archives, see its README). Attach it with
`add_repo` and clone it when a task needs them; extract into a scratch directory. Never ask the
user to upload them again, and never copy them into this repository.

- Extract with `7z x <archive> -o<dir> | tail -n 1` (`apt-get install -y p7zip-full`).
- Replay files are named `*.Replay.gbx` (lowercase). The collection holds other environments too.
- The survey (`survey`, `docs/cli.md`) rebuilds `data/raw/stadium-survey.json`;
  `python3 scripts/stadium-catalog.py` then rebuilds `data/catalog/Stadium.json`.
- One-off measurements (decisions 88–91, 93) were done with throw-away scripts or a small C#
  console project referencing `TrackManiaMaker.Core` (`ReplayReader.Read`, `BlockShapes.Place`);
  the methods are in the decisions.
- Start from what exists: dump maps and replays to JSON with `tools/research/dump/`, `import` the
  helpers in `tools/research/loops/common.py` (`maps()`, `columns()`, `rides()`) and add new shared
  helpers there instead of re-parsing.
- Change a script instead of copying it (a parameter, an edit; no `gap2.py` beside `gap.py`). Save a
  script only when a decision will cite it as the method; run one-off questions inline.
- Research scripts over the collection print summaries (counts, medians, a handful of example
  rows, lines cut to ~150 characters), never one line per map.
- Write what a sweep or measurement found (how the maps build it, the physics numbers) into the
  handoff or a decision right away, a few lines, before moving on (decision 169 is the model), so
  later turns and sessions never need the raw data again.
