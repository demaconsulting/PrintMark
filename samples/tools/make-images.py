"""Writes the abstract sample images (plain 8-bit RGB, non-interlaced PNG). Needs Pillow. Original, generated artwork."""
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def lerp(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def sky(w, h, top, mid, low):
    img = Image.new("RGB", (w, h))
    d = ImageDraw.Draw(img)
    for y in range(h):
        t = y / (h - 1)
        d.line([(0, y), (w, y)], fill=lerp(top, mid, t / 0.6) if t < 0.6 else lerp(mid, low, (t - 0.6) / 0.4))
    return img


def glow(img, cx, cy, radius, color):
    mask = Image.radial_gradient("L").resize((radius * 2, radius * 2))
    mask = ImageChops.invert(mask).point(lambda v: int(255 * (max(0, v - 76) / 179) ** 2))
    img.paste(Image.new("RGB", (radius * 2, radius * 2), color), (cx - radius, cy - radius), mask)


def ridge(img, base, amp, color, seed, steps=6):
    w, h = img.size
    rnd = random.Random(seed)
    parts = [(rnd.uniform(0.004, 0.012) * (i + 1) * 1.7, rnd.uniform(0, math.tau), 1 / (i + 1) ** 1.2) for i in range(steps)]
    d = ImageDraw.Draw(img)
    for x in range(w):
        v = sum(a * math.sin(x * f + p) for f, p, a in parts)
        d.line([(x, int(base - amp * v)), (x, h)], fill=color)


def mountains(path, w, h, palette, seed):
    top, mid, low, sun, ridges = palette
    img = sky(w, h, top, mid, low)
    glow(img, int(w * 0.62), int(h * 0.55), int(w * 0.55), sun)
    for i, color in enumerate(ridges):
        ridge(img, h * (0.50 + 0.1 * i), h * 0.07, color, seed + i * 17)
    save(img.filter(ImageFilter.GaussianBlur(0.6)), path)


def waves(path, w, h, colors, seed):
    img = sky(w, h, colors[0], colors[1], colors[2])
    d = ImageDraw.Draw(img, "RGBA")
    rnd = random.Random(seed)
    for i in range(9):
        a = rnd.uniform(0.02, 0.05) * h
        f = rnd.uniform(0.004, 0.012)
        p = rnd.uniform(0, math.tau)
        base = h * (0.2 + 0.07 * i)
        pts = [(x, base + a * math.sin(x * f + p) * 3) for x in range(0, w + 8, 8)]
        d.polygon(pts + [(w, h), (0, h)], fill=colors[3] + (28,))
    save(img.filter(ImageFilter.GaussianBlur(1.2)), path)


def save(img, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.convert("RGB").save(path, "PNG", optimize=True)
    print(path, os.path.getsize(path))


mountains(os.path.join(root, "splash-cover", "images", "cover.png"), 850, 1100,
          ((14, 24, 52), (120, 70, 90), (240, 150, 80), (255, 190, 110),
           [(70, 60, 95), (48, 42, 74), (30, 28, 52), (16, 16, 32)]), 11)
for n, cols in enumerate([((20, 70, 90), (40, 130, 140), (150, 210, 190), (255, 255, 255)),
                          ((60, 40, 100), (130, 70, 150), (230, 150, 170), (255, 255, 255)),
                          ((30, 60, 40), (80, 130, 70), (210, 220, 130), (255, 255, 255))], 1):
    waves(os.path.join(root, "book-chapters", "images", f"hero-{n}.png"), 1000, 440, cols, n * 7)
