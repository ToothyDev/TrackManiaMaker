# Handoff: #37 dirt terrain

**Status:** waiting on the user's in-game test of `demos/dirt-terrain` and their choice below · **Issue:** #37 · **Generator version:** 0.79.0

## Goal
Generated dirt tracks stand on valid dirt terrain: patches with borders, hills under the hill blocks, and the blocks that need it
(waves, hill wave, `StadiumRoadDirtToRoadGrass`) in use.

## Read first (only these)
- issue #37; decisions 220 (all terrain rules), 135, 189
- `tools/research/terrain/terrain.py`: `solve` (prototype to port to C#)
- `src/TrackManiaMaker.Core/Building/TrackBuilder.cs`: `ToBlocks`, `OpenEndClips`; `Validation/Checks/BoundsCheck.cs`

## State now
Research and prototype only; no program code changed. `demos/dirt-terrain`: border road, two humps, one hump, hill wave over a ridge,
up to a plateau and down, hillside, out; then slopes and hillside again on bare grass, as the generator lays them today.
Earlier, lone terrain pieces crashed the game on load (decision 136); whether whole patches load is what the demo tests.

## Next steps (once the demo loads)
1. Catalog: the terrain blocks and what each block stands on (schema change, needs the user's OK); `dirt-to-road-grass` as a block.
2. Port the solver; `ToBlocks` adds the terrain (computed from the track, so the spec format stays as is).
3. A validator check with structured errors (map edge, height, shape, overlap); dirt blocks allowed at y = h + 1.
4. Generator: reject candidates whose terrain doesn't solve; weights for waves, hill wave, border road. `StadiumDirtClip` on open ends.

## Open questions for the user
- Does the demo load, and how do the two halves compare?
- Dirt road without hills: stay on grass, or on terrain too? In the user's maps plain dirt road is mostly on grass (317 of 481), most
  other dirt blocks on dirt (fences 135 of 191, checkpoints 54 of 60).
