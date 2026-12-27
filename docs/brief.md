# Project brief

## Goal

A procedural track generator for **TrackMania Nations Forever (TMNF)**. It stitches
preset track elements (prefabs) together semi-randomly into valid, drivable tracks
and writes real `.Gbx` map files.

Drivability is enforced by **codified, deterministic validators**: e.g. the speed at
any point of the track, the minimum curve radius that follows from that speed, jump
heights and distances, landing zones. A track that fails validation is never built.

## Modes (same core)

1. **Random mode — first milestone.** Generate a track from parameters: environment,
   track type, length, seed. The same seed and parameters always produce the same track.
2. **AI mode — later.** An AI agent writes a track spec; the validator returns precise,
   machine-readable errors; the agent iterates. Possibly exposed as an MCP server.
   Not in the first milestone, but the architecture must support it (which it does,
   because the spec + validator are the interface).

## Core design

- **Language:** C# / .NET (current LTS = .NET 10). Map I/O via **GBX.NET** (NuGet).
- **Structure:** core library, CLI, desktop app, test project.
- **Track spec (central representation):** declarative JSON; a sequence of prefab
  pieces with parameters. Pipeline:
  `generator → spec → validator → builder (GBX.NET) → .Gbx`.
  The random generator emits specs; it never builds maps directly.
- **Validator:** all checks in code.
  - Geometry/connectivity: connector compatibility, no self-intersection, grid bounds,
    start and finish exist.
  - Physics plausibility: speed, jump distances, landing zones.
  - Output: structured JSON with precise, actionable messages (piece index, what
    failed, by how much).
- **Physics:** pure functions reading a data table. Start with conservative estimates
  plus generous safety margins. Measured calibration data (e.g. gathered by the user
  with TMInterface) must slot into the table **without code changes**.
- **Block catalog:** a JSON data file, not hardcoded. Describes blocks, footprints and
  connectors (position, direction, height, surface).
- **Prefabs:** composite elements (loops, wallrides, ramps/jumps, curves) built from
  catalog blocks, with configurable parameters (e.g. wallride length, curve radius).
  In block mode radii/shapes are discrete block variants, so parameters select from
  valid options; they are not continuous.
- **CLI commands:** `generate`, `validate`, `build` (more in [`cli.md`](cli.md)).

## Terminology

- **Environment / theme:** Stadium, Desert, Snow, etc. TMNF has only Stadium. First
  milestone is Stadium only; other TMUF environments are a bonus goal after the core
  works. Environment is a dimension in the catalog/data model from the start.
- **Track type:** a driving style (tech, fullspeed, dirt, …). Influences which prefabs
  are chosen and how they are parameterized.
- **Block:** a single game block from the catalog.
- **Prefab:** a named, parameterized composite of blocks with one entry and one exit
  connector.
- **Piece:** one prefab instance in a spec (prefab id + chosen parameters).
- **Connector:** an entry/exit point of a block or prefab (position, direction, height,
  surface).

## Non-goals

- TM2020. Never.
- A website. (A desktop app was a non-goal at first; it exists since decision 202.)
- Machine learning / neural generation.
- Speculative abstractions "for later" beyond what is listed here.

## Working constraints

- Development happens in the cloud; Claude cannot run the game. The user tests
  generated maps in-game locally when needed.
- The user does not know C#; they review plans and results.
- Budget is limited (~€100 total): small, focused tasks; be token-efficient.
- Claude's knowledge of TMNF block specifics and physics is unreliable. Block data and
  physics numbers come from the user or from verifiable sources, as data.

## References (not dependencies, except GBX.NET)

- GBX.NET — https://github.com/BigBang1112/gbx-net (map I/O dependency)
- TMTrackNN — https://github.com/donadigo/TMTrackNN (TMNF neural track generation;
  check whether its block data / block-sequence encoding can seed our catalog)
- pygbx — https://github.com/donadigo/pygbx (reference only)
