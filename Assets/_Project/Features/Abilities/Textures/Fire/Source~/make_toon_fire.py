"""Draws the floor fire's sheets from Kenney's Particle Pack (CC0, see ../LICENSE-Kenney.txt): run `python make_toon_fire.py` here
(numpy + Pillow). It writes, one folder up:

- Fire Toon.png: 8 x 8 frames of one flame (flame_05, widened) with two smaller side tongues leaning out (the same shape, one
  mirrored), each swaying on its own whole-loop cycle. Alpha is the flame's shape; the grey value is its heat, 0 at the edge rising to 1 in the hot middle near the base.
  The Toon Fire shader cuts the heat into flat bands (rim, body, heart), so the sheet carries no colour.
- Fire Glow.png: circle_05's soft disc in white, for the light a fire throws on the floor (added light, tinted per fire).

Every frame stays inside the circle that fits its cell and draws across no more than 0.72 of it (FlameLook's Fire Frame Width).
"""
import math
import os

import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.dirname(HERE)
TILES = 8
CELL = 128
WORK = 256  # each frame is drawn at twice its size, then halved, for clean edges


def silhouette(name):
    im = Image.open(os.path.join(HERE, name)).convert("RGBA")
    a = im.getchannel("A")
    return a.crop(a.getbbox())


MAIN = silhouette("flame_05.png")


def tongue(shape, height, centre_x, base_y, sway, phase, t, mirror=False, fat=1.0, lean=0.0):
    """One tongue drawn into a WORK x WORK float alpha: height and base in cell shares, its tip swaying by `sway` of the cell and
    leaning `lean` of the cell sideways at the tip; `fat` widens it."""
    w, h = shape.size
    ph = max(4, int(height * WORK))
    pw = max(2, int(ph * w / h * fat))
    s = shape.resize((pw, ph), Image.LANCZOS)
    if mirror:
        s = s.transpose(Image.FLIP_LEFT_RIGHT)
    src = np.asarray(s, dtype=np.float32) / 255.0
    out = np.zeros((WORK, WORK), dtype=np.float32)
    top = int(base_y * WORK) - ph
    for row in range(ph):
        y = top + row
        if y < 0 or y >= WORK:
            continue
        up = 1.0 - row / ph  # 0 at the base, 1 at the tip
        dx = sway * WORK * math.sin(2 * math.pi * (t + phase) + up * 2.2) * up ** 1.6 + lean * WORK * up ** 1.4
        left = int(round(centre_x * WORK - pw / 2 + dx))
        a, b = max(0, left), min(WORK, left + pw)
        if a < b:
            out[y, a:b] = np.maximum(out[y, a:b], src[row, a - left:b - left])
    return out


def heat_of(alpha, base_y):
    blur_px = WORK * 0.14
    blurred = np.asarray(Image.fromarray((alpha * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur_px)), dtype=np.float32) / 255.0
    heat = blurred * alpha
    rows = np.linspace(0.0, 1.0, WORK, dtype=np.float32)[:, None]
    bias = np.clip(0.55 + 0.45 * (rows / base_y), 0.55, 1.0)  # hotter toward the base
    heat = heat * bias
    peak = heat.max()
    return (heat / peak) ** 1.8 if peak > 0 else heat


def frame(i):
    t = i / (TILES * TILES)
    base = 0.93
    main_h = 0.84 * (1.0 + 0.07 * math.sin(2 * math.pi * 2 * t))
    left_h = 0.54 * (1.0 + 0.12 * math.sin(2 * math.pi * 3 * t + 1.3))
    right_h = 0.5 * (1.0 + 0.12 * math.sin(2 * math.pi * 2 * t + 2.6))
    main = tongue(MAIN, main_h, 0.5, base, 0.04, 0.0, t, fat=2.3)
    left = tongue(MAIN, left_h, 0.33, base - 0.02, 0.035, 0.33, 2 * t, mirror=True, fat=1.9, lean=-0.07)
    right = tongue(MAIN, right_h, 0.67, base - 0.03, 0.035, 0.71, 3 * t, fat=1.9, lean=0.07)
    alpha = np.maximum(main, np.maximum(left, right))
    heat = np.maximum(heat_of(main, base), np.maximum(heat_of(left, base) * 0.8, heat_of(right, base) * 0.8)) * (alpha > 0.02)
    # Keep every pixel inside the circle that fits the cell.
    yy, xx = np.mgrid[0:WORK, 0:WORK]
    inside = (((xx + 0.5) / WORK - 0.5) ** 2 + ((yy + 0.5) / WORK - 0.5) ** 2) <= 0.49 ** 2
    alpha = alpha * inside
    heat = heat * inside
    rgba = np.zeros((WORK, WORK, 4), dtype=np.uint8)
    g = (np.clip(heat, 0, 1) * 255).astype(np.uint8)
    rgba[..., 0] = g
    rgba[..., 1] = g
    rgba[..., 2] = g
    rgba[..., 3] = (np.clip(alpha, 0, 1) * 255).astype(np.uint8)
    return Image.fromarray(rgba, "RGBA").resize((CELL, CELL), Image.LANCZOS)


def main():
    sheet = Image.new("RGBA", (CELL * TILES, CELL * TILES), (0, 0, 0, 0))
    for i in range(TILES * TILES):
        sheet.paste(frame(i), ((i % TILES) * CELL, (i // TILES) * CELL))
    sheet.save(os.path.join(OUT, "Fire Toon.png"))

    disc = Image.open(os.path.join(HERE, "circle_05.png")).convert("RGBA")
    a = disc.getchannel("A")
    white = Image.new("RGBA", disc.size, (255, 255, 255, 0))
    white.putalpha(a)
    white.resize((256, 256), Image.LANCZOS).save(os.path.join(OUT, "Fire Glow.png"))


if __name__ == "__main__":
    main()
