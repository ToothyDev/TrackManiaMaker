# Equivalence checks from the cleanup agents

These are scratch tools the area agents wrote to prove that a refactor changes no output. They compare
old against new over many inputs, which is much more than the snapshot test covers. They are saved here
because the session's scratchpad is lost when it ends. Paths inside them are hardcoded to the old session's
`/tmp/claude-0/...` scratchpad and `.claude/worktrees/agent-*` folders, so fix those before running. Delete
this folder with the handoff (`/finish-pr`).

| Folder | What it does |
|---|---|
| `catalog-specs/Program.cs` + `harness.csproj` | Differential harness: mutates the catalog and spec JSON about 200k ways and compares each read error (check id, path, message) between a baseline build and the new one. Loads the two builds by reflection. |
| `catalog-specs/catalog-round1.patch` | The catalog-specs agent's prepared first CatalogJson round. Compare it with the `-wip-catalog-specs` tip before finishing that branch. |
| `prefabs/Program.cs` + `dump.csproj` | Dumps about 60k prefab layout builds, error strings included, to a text file. Build it once on the base and once on the branch, then `diff`. |
| `generation/regress.sh <bindir> <out>` | Runs the CLI `generate` over about 70 type/seed/time combinations and records md5 hashes. Run it on base and branch builds, then `diff`. |
| `areas/instrument.py <repo>` | Adds a LAY_LOG digest around `AreaLayouts.Lay`/`Place` in a copy of the repo (never in the real tree). Compare the logs from base and branch over the full test run. |
