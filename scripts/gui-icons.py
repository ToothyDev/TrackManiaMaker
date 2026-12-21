#!/usr/bin/env python3
"""Renders the app's menu icons (src/TrackManiaMaker.Gui/Assets/Icons/*.png).

Little models of glossy plastic with a shadow on the ground to their right, in the manner of TMNF's menu icons (our
own models, nothing is taken from the game). Each model is a signed distance function; the pictures come from
ray marching it. Needs numpy and pillow.

    python3 scripts/gui-icons.py src/TrackManiaMaker.Gui/Assets/Icons [name ...]
"""
import os
import sys

import numpy as np
from PIL import Image

SIZE, SS = 128, 2
FLOOR = -1.0
LIGHT = np.array([-0.55, 0.9, 0.55])
LIGHT = LIGHT / np.linalg.norm(LIGHT)

GOLD, GREEN, CYAN, RED = (1.0, 0.64, 0.14), (0.10, 0.88, 0.06), (0.08, 0.86, 0.88), (0.96, 0.12, 0.24)
WHITE, BLACK, BLUE, SILVER = (0.95, 0.96, 0.97), (0.07, 0.08, 0.09), (0.12, 0.50, 0.95), (0.62, 0.66, 0.68)
BRONZE, AUTHOR, COIN = (0.78, 0.42, 0.18), (0.25, 0.72, 0.22), (0.98, 0.76, 0.14)


# --- shapes: points (n, 3) -> distance (n)
def box(p, center, half, r=0.05):
    q = np.abs(p - np.array(center)) - (np.array(half) - r)
    return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(axis=1), 0) - r


def ball(p, center, r):
    return np.linalg.norm(p - np.array(center), axis=1) - r


def rod(p, center, axis, r, half, round_=0.04):
    q = p - np.array(center)
    along = np.abs(q[:, axis])
    across = np.linalg.norm(np.delete(q, axis, axis=1), axis=1)
    d = np.stack([across - r + round_, along - half + round_], axis=1)
    return np.minimum(d.max(axis=1), 0) + np.linalg.norm(np.maximum(d, 0), axis=1) - round_


def polygon(p, points, half, r=0.05):
    """A flat shape in x, y, extruded along z."""
    x, y = p[:, 0], p[:, 1]
    d, inside = np.full(len(p), 1e9), np.zeros(len(p), bool)
    for (ax, ay), (bx, by) in zip(points, points[1:] + points[:1]):
        ex, ey = bx - ax, by - ay
        t = np.clip(((x - ax) * ex + (y - ay) * ey) / (ex * ex + ey * ey), 0, 1)
        d = np.minimum(d, np.hypot(x - ax - t * ex, y - ay - t * ey))
        crosses = (ay > y) != (by > y)
        with np.errstate(divide="ignore", invalid="ignore"):
            inside ^= crosses & (x < (bx - ax) * (y - ay) / (by - ay) + ax)
    d = np.stack([np.where(inside, -d, d) + r, np.abs(p[:, 2]) - half + r], axis=1)
    return np.minimum(d.max(axis=1), 0) + np.linalg.norm(np.maximum(d, 0), axis=1) - r


def sheet(u, v, across, curve, half, thick):
    """A sheet bent along a curve in the plane (u, v), as wide as `half` to both sides."""
    d = np.full(len(u), 1e9)
    for (ax, ay), (bx, by) in zip(curve, curve[1:]):
        ex, ey = bx - ax, by - ay
        t = np.clip(((u - ax) * ex + (v - ay) * ey) / (ex * ex + ey * ey), 0, 1)
        d = np.minimum(d, np.hypot(u - ax - t * ex, v - ay - t * ey))
    q = np.stack([d - thick + 0.03, np.abs(across) - half + 0.03], axis=1)
    return np.minimum(q.max(axis=1), 0) + np.linalg.norm(np.maximum(q, 0), axis=1) - 0.03


def turned(p, axis, degrees, center=(0, 0, 0)):
    a, c = np.radians(degrees), np.array(center)
    c0, s0 = np.cos(a), np.sin(a)
    i, j = [(1, 2), (2, 0), (0, 1)][axis]
    q = p - c
    out = q.copy()
    out[:, i], out[:, j] = c0 * q[:, i] + s0 * q[:, j], -s0 * q[:, i] + c0 * q[:, j]
    return out + c


def paint(d, color):
    return d, np.broadcast_to(np.array(color), (len(d), 3))


def union(*parts):
    d, c = parts[0]
    for d2, c2 in parts[1:]:
        nearer = d2 < d
        d, c = np.where(nearer, d2, d), np.where(nearer[:, None], c2, c)
    return d, c


# --- models
def curl(bend=0.28, n=22, top=1.0, bottom=-0.94):
    """Side view of a sheet leaning back, its ends rolled: the track sheets."""
    t = np.linspace(0, 1, n)
    return [(-0.62 * np.cos(np.pi * a) * 0.55 + bend * np.sin(2 * np.pi * a), bottom + (top - bottom) * a) for a in t]


def new_track(p):
    q = turned(p, 0, -14)
    d = sheet(q[:, 2], q[:, 1], q[:, 0], [(-z, y) for z, y in curl()], 0.74, 0.17)
    return paint(d, GOLD)


def tracks(p):
    parts = []
    for i, x in enumerate((0.56, 0.02, -0.52)):
        q = turned(p, 1, 0) - np.array([x, 0, -0.30 + 0.28 * i])
        parts.append(paint(box(q, (0, -0.06, 0), (0.13, 0.80, 0.62), 0.06), GOLD))
        parts.append(paint(box(q, (0, 0.76, -0.30), (0.13, 0.16, 0.26), 0.06), GOLD))
    return union(*parts)


def settings(p):
    q = turned(p, 2, 10)
    handle = box(q, (0, -0.45, 0), (0.27, 0.58, 0.24), 0.08)
    head = rod(q, (0, 0.45, 0), 2, 0.58, 0.28, 0.08)
    jaw = box(turned(q, 2, -14, (0, 0.45, 0)), (0, 0.86, 0), (0.18, 0.46, 0.5), 0.03)
    head = np.maximum(head, -jaw)
    h = np.clip(0.5 + 0.5 * (head - handle) / 0.12, 0, 1)
    d = head + (handle - head) * h - 0.12 * h * (1 - h)
    hole = rod(q, (0, -0.76, 0), 2, 0.09, 0.5)
    return paint(np.maximum(d, -hole), CYAN)


def back(p):
    q = p + np.array([0, 0.22, 0])
    arrow = [(-1.15, 0), (-0.25, 0.72), (-0.25, 0.36), (0.95, 0.36), (0.95, -0.36), (-0.25, -0.36), (-0.25, -0.72)]
    d = polygon(q, arrow, 0.50, 0.05)
    return paint(np.maximum(d, -box(q, (1.0, 0, 0), (0.30, 0.22, 0.34), 0.02)), RED)


def flag(p):
    wave = 0.13 * np.sin(3.4 * p[:, 0] + 0.6)
    q = p.copy()
    q[:, 2] -= wave
    q[:, 1] -= 0.08 * np.sin(3.0 * p[:, 0])
    cloth = box(q, (0.14, 0.36, 0), (0.80, 0.52, 0.07), 0.04) * 0.8
    checks = (np.floor((q[:, 0] + 0.66) / 0.32) + np.floor((q[:, 1] + 0.16) / 0.26)) % 2 == 0
    color = np.where(checks[:, None], GREEN, (0.86, 1.0, 0.84))
    return union((cloth, color), paint(rod(p, (-0.72, 0, 0), 1, 0.075, 1.0), SILVER))


def disk(p):
    q = turned(p, 0, -10)
    body = polygon(q, [(-0.80, -0.86), (-0.80, 0.80), (0.56, 0.80), (0.80, 0.56), (0.80, -0.86)], 0.13, 0.04)
    shutter = box(q, (-0.08, 0.50, 0.10), (0.42, 0.30, 0.07), 0.02)
    label = box(q, (0, -0.42, 0.10), (0.56, 0.38, 0.06), 0.02)
    slot = box(q, (0.12, 0.50, 0.17), (0.10, 0.20, 0.03), 0.01)
    lines = np.abs((q[:, 1] + 0.42) % 0.22 - 0.11) < 0.025
    return union(paint(body, CYAN), paint(shutter, SILVER), paint(slot, BLACK),
                 (label, np.where(lines[:, None], (0.55, 0.6, 0.62), WHITE)))


def die(p):
    q = turned(p, 1, 0)
    d, pip = box(q, (0, -0.14, 0), (0.80, 0.80, 0.80), 0.16), np.full(len(p), 1e9)
    c = np.array([0, -0.14, 0])
    e = 0.82
    for spot in ([(0, e, 0)] + [(a, b, e) for a, b in ((-.4, -.4), (-.4, .4), (.4, -.4), (.4, .4), (0, 0))]
                 + [(e, a, a) for a in (-.4, 0, .4)] + [(-e, a, b) for a, b in ((-.4, .4), (.4, -.4))]):
        pip = np.minimum(pip, ball(q, c + np.array(spot), 0.17))
    return np.maximum(d, -pip), np.where((pip < 0.02)[:, None], WHITE, GREEN)


def cross(p):
    q = p + np.array([0, 0.02, 0])
    return paint(np.minimum(box(turned(q, 2, 45), (0, 0, 0), (0.24, 1.12, 0.24), 0.07), box(turned(q, 2, -45), (0, 0, 0), (0.24, 1.12, 0.24), 0.07)), RED)


def car(p):
    q = p
    parts = [paint(box(q, (0, -0.30, 0.1), (0.24, 0.24, 1.0), 0.14), BLUE), paint(box(q, (0, -0.62, 1.05), (0.72, 0.045, 0.16), 0.03), WHITE),
             paint(box(q, (0, 0.34, -0.95), (0.74, 0.07, 0.18), 0.03), (0.35, 0.75, 1.0)), paint(box(q, (0, 0.05, -0.92), (0.08, 0.30, 0.12), 0.03), BLACK),
             paint(box(q, (0, -0.42, -0.3), (0.50, 0.16, 0.45), 0.10), WHITE), paint(ball(q, (0, 0.03, -0.12), 0.19), GREEN),
             paint(rod(q, (0, -0.52, 0.62), 0, 0.05, 0.85), BLACK), paint(rod(q, (0, -0.48, -0.68), 0, 0.05, 0.85), BLACK)]
    for x in (-0.88, 0.88):
        parts += [paint(rod(q, (x, -0.56, 0.62), 0, 0.38, 0.22, 0.10), BLACK), paint(rod(q, (x, -0.50, -0.68), 0, 0.44, 0.26, 0.10), BLACK),
                  paint(rod(q, (x, -0.56, 0.62), 0, 0.15, 0.24), SILVER), paint(rod(q, (x, -0.50, -0.68), 0, 0.17, 0.28), SILVER)]
    return union(*parts)


def coin(color):
    def model(p):
        q = turned(p, 0, -8)
        disc = rod(q, (0, 0, 0), 2, 0.95, 0.13, 0.05)
        rim = np.maximum(rod(q, (0, 0, 0), 2, 0.95, 0.21, 0.06), -rod(q, (0, 0, 0), 2, 0.74, 0.5))
        star = [(r * np.sin(k * np.pi / 5), r * np.cos(k * np.pi / 5)) for k in range(10) for r in [0.58 if k % 2 == 0 else 0.25]]
        return paint(np.minimum(np.minimum(disc, rim), polygon(q, star, 0.20, 0.03)), color)
    return model


# name: model, turn left/right, look down, zoom, star in the corner
ICONS = {
    "new-track": (new_track, -34, 26, 1.34, True), "tracks": (tracks, 52, 24, 1.40, False), "settings": (settings, -34, 18, 1.26, False),
    "back": (back, -34, 26, 1.40, False), "send": (flag, -24, 12, 1.36, False), "save-as": (disk, -30, 20, 1.36, False),
    "again": (die, -36, 28, 1.52, False), "delete": (cross, -24, 16, 1.36, False), "car": (car, -4, 13, 1.24, False),
    "medal-author": (coin(AUTHOR), -20, 8, 1.25, False), "medal-gold": (coin(COIN), -20, 8, 1.25, False),
    "medal-silver": (coin(SILVER), -20, 8, 1.25, False), "medal-bronze": (coin(BRONZE), -20, 8, 1.25, False),
}


def render(model, yaw, pitch, zoom, star):
    n = SIZE * SS
    a, b = np.radians(yaw), np.radians(pitch)
    view = np.array([[1, 0, 0], [0, np.cos(b), np.sin(b)], [0, -np.sin(b), np.cos(b)]])  # world -> eye, looking down
    spin = np.array([[np.cos(a), 0, -np.sin(a)], [0, 1, 0], [np.sin(a), 0, np.cos(a)]])  # world -> model
    dist = lambda w: model(w @ spin.T)[0]
    gx, gy = np.meshgrid((np.arange(n) + 0.5) / n * 2 - 1, 1 - (np.arange(n) + 0.5) / n * 2)
    origin = np.stack([gx.ravel() * zoom, gy.ravel() * zoom, np.full(n * n, 4.0)], axis=1) @ view
    ray = np.array([0, 0, -1.0]) @ view

    depth, live, hit = np.zeros(n * n), np.arange(n * n), np.zeros(n * n, bool)
    for _ in range(90):
        d = dist(origin[live] + ray * depth[live, None])
        done = d < 0.002
        hit[live[done]] = True
        depth[live] += d * 0.9
        live = live[~done & (depth[live] < 8)]
        if not len(live):
            break
    out = np.zeros((n * n, 4))

    # The shadow on the ground, softer the farther from what throws it.
    miss = np.nonzero(~hit)[0]
    ground = origin[miss] + ray * ((FLOOR - origin[miss, 1]) / ray[1])[:, None]
    open_, t = np.ones(len(miss)), np.full(len(miss), 0.03)
    for _ in range(40):
        d = dist(ground + LIGHT * t[:, None])
        open_ = np.minimum(open_, np.clip(7 * d / t + 0.15, 0, 1))
        t += np.clip(d, 0.03, 0.3)
    fade = np.clip((1 - np.maximum(np.abs(gx.ravel()[miss]), np.abs(gy.ravel()[miss]))) * 5, 0, 1)
    out[miss, 3] = 0.6 * (1 - open_) * fade

    at = origin[hit] + ray * depth[hit, None]
    def normal(eps):
        g = np.stack([dist(at + e) - dist(at - e) for e in np.eye(3) * eps], axis=1)
        return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
    fine, coarse = normal(0.004), normal(0.11)
    color = model(at @ spin.T)[1]
    facing = np.clip(-(fine @ ray), 0, 1)
    diffuse = np.clip(fine @ LIGHT, 0, 1)
    half = LIGHT - ray
    half /= np.linalg.norm(half)
    shine = np.clip(coarse @ half, 0, 1) ** 26
    # Plastic lit from inside: edges glow lighter, as on the game's icons.
    edge = np.clip((1 - np.sum(fine * coarse, axis=1)) * 11, 0, 1)
    rim = (1 - facing) ** 3
    lit = color * (0.62 + 0.20 * np.clip(fine[:, 1], 0, 1) + 0.38 * diffuse)[:, None]
    pale = color * 0.55 + 0.55
    glow = np.clip(0.62 * edge + 0.45 * rim, 0, 0.85)[:, None] * (0.25 + 0.75 * color.max(axis=1, keepdims=True))
    out[hit, :3] = np.clip(lit * (1 - glow) + pale * glow + 0.42 * shine[:, None], 0, 1)
    out[hit, 3] = 1

    if star:  # a sparkle: new
        x, y = gx.ravel() - 0.60, gy.ravel() - 0.60
        r, angle = np.hypot(x, y), np.arctan2(y, x)
        s = np.clip((0.10 + 0.27 * np.abs(np.cos(angle * 2)) ** 9 + 0.13 * np.abs(np.sin(angle * 2)) ** 9 - r) * 14, 0, 1)
        out[:, :3] = out[:, :3] * (1 - s[:, None]) + np.array([1, 1, 0.72]) * s[:, None]
        out[:, 3] = np.maximum(out[:, 3], s)

    image = out.reshape(n, n, 4)
    image[..., :3] *= image[..., 3:]  # average premultiplied, so no dark fringe
    image = image.reshape(SIZE, SS, SIZE, SS, 4).mean(axis=(1, 3))
    image[..., :3] /= np.maximum(image[..., 3:], 1e-6)
    return Image.fromarray((np.clip(image, 0, 1) * 255).round().astype(np.uint8), "RGBA")


if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    for name in sys.argv[2:] or ICONS:
        render(*ICONS[name]).save(os.path.join(sys.argv[1], name + ".png"), optimize=True)
