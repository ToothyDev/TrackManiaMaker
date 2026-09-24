#!/usr/bin/env python3
"""Writes the `wallride` prefab into data/prefabs/Stadium.json (decision 65).

Derived from the user's hand-built wallride (testdata/reference-stadium-wallride.Challenge.Gbx),
turned so the car enters heading North. Entry half: road-to-platform piece, a row of `run`
quarter pipes on the left of the lane, and a curved wall on top of them (at the quarter
pipes' top level, y = 3). The exit half is the entry half mirrored:
- turn 180: across the line between the two lanes (x = 1.5), exactly as in the reference map;
- turn 90: across the diagonal of the first wall piece (derived, unconfirmed until tested).
Both halves mirror each other, so the prefab can be driven either way (left and right turns).
Run from the repository root: python3 scripts/wallride-prefab.py
"""
import json

PATH = "data/prefabs/Stadium.json"
CLIP = "StadiumRoadMainClip"


def block(id, x, y, z, direction):
    return {"block": id, "x": x, "y": y, "z": z, "direction": direction}


def variant(turn, height, run):
    n, wall = run, f"platform-wall-curve2-h{height}"
    blocks = [block("platform-to-road2", 2, 0, 0, "North")]
    blocks += [block("platform-quarter-pipe", 3, 0, k, "East") for k in range(n)]
    blocks.append(block(wall, 2, 3, n, "East"))
    if turn == 180:
        blocks.append(block(wall, 0, 3, n, "South"))
        blocks += [block("platform-quarter-pipe", 0, 0, k, "West") for k in reversed(range(n))]
        blocks.append(block("platform-to-road2-mirror", 1, 0, 0, "North"))
        exit_end = {"x": 1, "y": 0, "z": 0, "side": "South"}
        shift = 0
    else:
        # mirror (x, z) -> (z + 2 - n, x - 2 + n); quarter pipe at (3, k) -> (k + 2 - n, n + 1)
        blocks += [block("platform-quarter-pipe", k + 2 - n, 0, n + 1, "South") for k in reversed(range(n))]
        blocks.append(block("platform-to-road2-mirror", 2 - n, 0, n, "West"))
        exit_end = {"x": 2 - n, "y": 0, "z": n, "side": "East"}
        shift = n - 2  # normalise: smallest x = 0
    for b in blocks:
        b["x"] += shift
    exit_end["x"] += shift
    return {
        "when": {"height": height, "run": run, "turn": turn},
        "blocks": blocks,
        "connectors": [
            {"block": 0, "x": 2 + shift, "y": 0, "z": 0, "side": "South", "type": CLIP, "flow": "both"},
            dict({"block": len(blocks) - 1}, **exit_end, type=CLIP, flow="both"),
        ],
    }


prefab = {
    "id": "wallride",
    "description": "Platform wallride: off the road onto a row of quarter pipes, up onto a curved wall that "
                   "turns the car 90 or 180 degrees, down the quarter pipes on the other side and back onto "
                   "road. Driven either way, so it turns left or right.",
    "params": [
        {"name": "height", "options": [1, 2, 4], "default": 4},
        {"name": "run", "options": [2, 3, 4, 5], "default": 3},
        {"name": "turn", "options": [90, 180], "default": 180},
    ],
    "variants": [variant(t, h, r) for h in (1, 2, 4) for r in (2, 3, 4, 5) for t in (90, 180)],
    "sources": [
        {"type": "reference-map", "ref": "testdata/reference-stadium-wallride.Challenge.Gbx",
         "note": "turn 180, run 3, height 4: exactly the user's wallride"},
        {"type": "user", "ref": "wallride answers (task 6.6)",
         "note": "wall piece, number of quarter pipes and 90/180 turns vary; drive up the wall sideways"},
    ],
    "unconfirmed": ["variants"],
}

with open(PATH) as f:
    data = json.load(f)
data["prefabs"] = [p for p in data["prefabs"] if p["id"] != "wallride"] + [prefab]
with open(PATH, "w") as f:
    f.write(json.dumps(data, indent=2, ensure_ascii=False) + "\n")
