# Landings (decision 183)

How cars touch down and settle, from the replays' attitude fields (dump tool fields 10–19). Each script takes the dump
folder and this folder (for `landings.py`, the shared flight finder): `python3 -I <script> <dump dir> tools/research/landings`.

- `landings.py`: flights (0.3 s+ with no wheel down) and touchdown slip, hit, settling; run alone for an overview.
- `spin.py`, `spin2.py`: in-air yaw spin vs the road's turning rate; spin by what the car takes off from or onto.
- `settle2.py`: settling distance by slip and hit on plain road (writes `settle_rows.json`).
- `impact.py`: the car's real hit along its up axis vs its path's speed into the road.
- `stuntexit.py`: upright landings after leaving a pipe (gap loop exits).
- `angle.py`: how steeply cars land after flights not over a gap, and what it costs by angle (issue 42).
- `uphill.py`: landings on climbing road against level road, by angle and by speed into the road (issue 100, decision 230).
- `calib2.py`: real landings followed by a curve, diagonal or stunt: how often they come before settling, and what it costs.
