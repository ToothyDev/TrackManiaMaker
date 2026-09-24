# Raw game data

Output of `extract-blocks` (task 3.2, decision 48), run by the user against their own
TMNF install. Facts about blocks only (names, cells, connectors, prices), no game
content. The block catalog (`data/catalog/`, task 3.4) is built from this.

| File | Source |
|---|---|
| `tmnf-blocks.json` | TMNF 2.11.25 `Packs/Stadium.pak` + `packlist.dat` from the user's install, extracted in session 6. 308 blocks. |

How to read it (decision 49): each block has `groundUnits` and/or `airUnits` (cells,
offsets from the block's stored coordinate, as if it faced North). `clips.all` has one
entry per side in the order **North, East, South, West**; `{}` = no connector on that
side.
