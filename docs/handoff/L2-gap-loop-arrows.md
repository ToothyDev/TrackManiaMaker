# Handoff: L2 Gap loop arrows

**Status:** survey done, waiting on the user's call · **Task:** L2 in docs/plan.md

## Goal
Gap loops get the game's arrow signs the way real maps do (`SignUp.bik` / `SignDown.bik` on a
`StadiumPlatformWallPub2`), like the lane-swap arrows of decision 164.

## Read first (only these)
- docs/plan.md task L2
- decision 164 (how a sign is a skinned `StadiumPlatformWallPub2`, how the writer stores skins)

## State now
Only the survey below. Nothing in the generator or builder changed. `tools/research/dump/Program.cs`
now also writes each block's skin (`s`); `tools/research/loops/gapsigns.py` is the sweep.

## Findings / data
Sweep over the user's maps and replays (238 lane-0 gap loops in unique maps, 81 rides). "Low" is the
column with the hole (loop end over a pipe), "high" the other one. Arrows are skinned 2-high walls.

Per loop (unique maps):
- No sign wall at all: 133 loops (41 maps); a plain advert: 6 (3 maps).
- Downloaded "up" arrows on the low column: 44 loops (15 maps); one map has up and down downloads: 4.
- Game `SignDown` on the low column: 16 loops (6 maps) (+1 with `SignUp` on the high column).
- Game `SignUp` on the low column: 10 loops (5 maps); on the high column: 6 (2 maps).
- Odd ones (≤ 2 loops each, 1–2 maps): `SignLeft`/`SignRight`/`SignWarning`/`SignWrongWay`, or both arrows.

Per ride (replays; up = car drives the low column first):
- Up, 58 rides: none 25, downloaded up 19, `SignUp` low 8 (4 maps), `SignUp` high 2, `SignDown` low 2 (2 maps), `SignLeft` 1.
- Down, 23 rides: none 16, `SignDown` low 4 (4 maps), advert 2, `SignUp` low 1, `SignWrongWay` high 1.

So both arrows sit on the **low** column: up = the entry, down = the exit (the column the car lands
beside). Most gap loops have no arrow (about 60 % of loops, 50 % of rides); when one has a game arrow
it matches the direction in 14 of 17 rides.

Where on the low column the arrow sits (examples, base = the pipe's foot): **up** = the first wall on the pipe,
under the gap road (`CircuitLoopStart` 0, `WallPub2` SignUp/dl-up 5, road 7, walls, loop end; 14 + 4 + 4 loops
like that); **down** = the first wall above the gap (pipe 0, wall 4, road 5, `WallPub2` SignDown 6, wall 8, loop end 9;
or with border walls, SignDown at 7 under the loop end at 10). The sign faces as its column.

**Demo (hand-built, session 2):** `testdata/specs/gap-loop-arrows-demo.spec.json` (valid, 13.2 s) is a gap loop up 6
then one down 6; `demos/gap-loop-arrows/demo.Challenge.Gbx` is that build with two walls swapped by hand for
skinned `StadiumPlatformWallPub2`s (a throw-away GBX.NET edit; the builder can't lay them yet): `SignUp` at
(20, 7, 11), the 2-high wall on the up loop's pipe under the gap; `SignDown` at (20, 11, 18), the wall right above the
down loop's gap. Waiting on the user's in-game look.

## Next steps
1. User decides whether to lay arrows on gap loops and which (up only, both, how often).
2. Then: where on the low column's stack the sign sits (the 10.7f stack rule may carry over).

## Open questions for the user
- Up and down arrows, or only up (the common one)? Every gap loop, or only some?
