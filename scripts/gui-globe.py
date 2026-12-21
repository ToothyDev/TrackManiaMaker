#!/usr/bin/env python3
"""Makes the app's globe texture (src/TrackManiaMaker.Gui/Assets/globe.png).

Coastlines: Natural Earth 1:50m land (public domain), the unzipped ne_50m_land.shp. The mountains are made-up
noise, not real heights. Equirectangular, 0-360 degrees left to right; red = the land's brightness, green = how
much of the pixel is land. Needs numpy, scipy, pillow, pyshp.

    python3 scripts/gui-globe.py ne_50m_land.shp src/TrackManiaMaker.Gui/Assets/globe.png
"""
import sys

import numpy as np
import shapefile
from PIL import Image, ImageDraw
from scipy import ndimage

W, H, SS = 2048, 1024, 2

mask = Image.new("L", (W * SS, H * SS), 0)
draw = ImageDraw.Draw(mask)
for shape in shapefile.Reader(sys.argv[1]).shapes():
    starts = list(shape.parts) + [len(shape.points)]
    for ring in (shape.points[a:b] for a, b in zip(starts, starts[1:])):
        points = [((lon + 180) / 360 * W * SS, (90 - lat) / 180 * H * SS) for lon, lat in ring]
        # Shapefile outer rings run clockwise, holes (the Caspian) the other way.
        area = sum(x1 * y2 - x2 * y1 for (x1, y1), (x2, y2) in zip(points, points[1:]))
        draw.polygon(points, fill=255 if area > 0 else 0)
land = np.asarray(mask.resize((W, H), Image.LANCZOS), dtype=float) / 255

rng = np.random.default_rng(1)
height = np.zeros((H, W))
for octave in range(7):
    noise = ndimage.gaussian_filter(rng.standard_normal((H, W)), 48 / 2**octave, mode="wrap")
    noise /= noise.std()
    height += (1 - np.abs(noise)) * 0.55**octave  # ridges, not blobs
inland = np.clip(ndimage.distance_transform_edt(land > 0.5) / 14, 0, 1)
height = height * (0.35 + 0.65 * inland) + inland * 1.5
relief = ndimage.sobel(height, axis=1, mode="wrap") + ndimage.sobel(height, axis=0, mode="nearest")
shade = np.clip(0.5 + relief * 0.16 + (height - height.mean()) * 0.05, 0.08, 1)

out = np.dstack([shade * 255, land * 255, np.zeros((H, W))]).astype(np.uint8)
Image.fromarray(out).save(sys.argv[2], optimize=True)
