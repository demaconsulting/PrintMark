"""Writes the abstract sample images (plain 8-bit RGB, non-interlaced PNG). Needs Pillow. Original, generated artwork."""
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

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


def font(size, bold=False):
    """Finds a common sans-serif font on Windows, Linux or macOS; falls back to Pillow's built-in one."""
    names = ["arialbd.ttf", "DejaVuSans-Bold.ttf", "LiberationSans-Bold.ttf"] if bold else \
        ["arial.ttf", "DejaVuSans.ttf", "LiberationSans-Regular.ttf"]
    for name in names:
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default(size)


def centered(d, x, y, text, fnt, fill):
    d.text((x - d.textlength(text, font=fnt) / 2, y), text, font=fnt, fill=fill)


def build_chart(path):
    """A horizontal bar chart of the (invented) build time per stage, drawn at 2x and reduced for smooth edges."""
    k = 2
    w, h = 800 * k, 330 * k
    img = Image.new("RGB", (w, h), (255, 255, 255))
    d = ImageDraw.Draw(img)
    stages = [("Prepare machine", 6), ("Compile main image", 21), ("Compile bootloader", 8), ("Link and checksum", 5),
              ("Sign images", 4), ("Package archive", 3)]
    left, right, top, bottom = 275 * k, 750 * k, 52 * k, 280 * k
    scale = (right - left) / 25
    d.text((20 * k, 10 * k), "Build time per stage (minutes)", font=font(27 * k, True), fill=(29, 53, 87))
    for i in range(0, 26, 5):
        x = left + i * scale
        d.line([(x, top), (x, bottom)], fill=(222, 226, 232), width=k)
        centered(d, x, bottom + 8 * k, str(i), font(20 * k), (90, 98, 110))
    step = (bottom - top) / len(stages)
    for n, (label, minutes) in enumerate(stages):
        y = top + n * step
        bar = (left, y + step * 0.2, left + minutes * scale, y + step * 0.8)
        d.rectangle(bar, fill=lerp((29, 53, 87), (69, 123, 157), n / (len(stages) - 1)))
        d.text((left - 12 * k - d.textlength(label, font=font(22 * k)), y + step * 0.5 - 14 * k), label,
               font=font(22 * k), fill=(40, 40, 40))
        d.text((bar[2] + 8 * k, y + step * 0.5 - 14 * k), str(minutes), font=font(22 * k, True), fill=(29, 53, 87))
    d.line([(left, top), (left, bottom)], fill=(90, 98, 110), width=2 * k)
    save(img.resize((w // k, h // k), Image.LANCZOS), path)

def grind_guide(path):
    """Three cups of ground coffee, coarse to fine, drawn as dots of decreasing size."""
    k = 2
    w, h = 1200 * k, 420 * k
    img = Image.new("RGB", (w, h), (250, 246, 240))
    d = ImageDraw.Draw(img)
    rnd = random.Random(5)
    panels = [("Too coarse", 15, (176, 118, 70)), ("Just right", 8, (112, 70, 40)), ("Too fine", 3, (70, 42, 24))]
    pw = w / 3
    for n, (label, radius, color) in enumerate(panels):
        cx, cy, rad = pw * n + pw / 2, 190 * k, 135 * k
        d.ellipse([cx - rad - 6 * k, cy - rad - 6 * k, cx + rad + 6 * k, cy + rad + 6 * k], fill=(222, 212, 198))
        d.ellipse([cx - rad, cy - rad, cx + rad, cy + rad], fill=lerp(color, (250, 246, 240), 0.15))
        r = radius * k
        for _ in range(int(2.2 * rad * rad / (r * r)) + 40):
            a, dist = rnd.uniform(0, math.tau), rad * math.sqrt(rnd.random()) * 0.97
            x, y = cx + dist * math.cos(a), cy + dist * math.sin(a)
            shade = lerp(color, (30, 18, 10), rnd.uniform(0, 0.5))
            d.ellipse([x - r, y - r, x + r, y + r], fill=shade)
        centered(d, cx, 345 * k, label, font(26 * k, True), (60, 40, 30))
    save(img.resize((w // k, h // k), Image.LANCZOS), path)


def shot_timing(path):
    """A line chart of the espresso flow over time (invented numbers) with the target window shaded."""
    k = 2
    w, h = 800 * k, 360 * k
    img = Image.new("RGB", (w, h), (255, 255, 255))
    d = ImageDraw.Draw(img, "RGBA")
    left, right, top, bottom = 85 * k, 775 * k, 56 * k, 305 * k
    d.text((20 * k, 10 * k), "Output volume during a shot (ml)", font=font(27 * k, True), fill=(28, 28, 28))
    x_of = lambda s: left + (right - left) * s / 40
    y_of = lambda v: bottom - (bottom - top) * v / 50
    d.rectangle([x_of(25), top, x_of(30), bottom], fill=(217, 72, 15, 45))
    for s in range(0, 41, 10):
        d.line([(x_of(s), top), (x_of(s), bottom)], fill=(225, 225, 225), width=k)
        centered(d, x_of(s), bottom + 8 * k, f"{s} s", font(20 * k), (90, 90, 90))
    for v in range(0, 51, 10):
        d.line([(left, y_of(v)), (right, y_of(v))], fill=(225, 225, 225), width=k)
        d.text((left - 10 * k - d.textlength(str(v), font=font(20 * k)), y_of(v) - 12 * k), str(v), font=font(20 * k),
               fill=(90, 90, 90))
    curves = [(lambda s: 36 * (1 - math.exp(-s / 9.5)), (217, 72, 15)), (lambda s: 49 * (1 - math.exp(-s / 5.0)), (60, 60, 60))]
    for fn, color in curves:
        d.line([(x_of(s / 4), y_of(fn(s / 4))) for s in range(0, 161)], fill=color, width=3 * k, joint="curve")
    d.text((x_of(25.4), y_of(5)), "Target 25-30 s", font=font(22 * k, True), fill=(160, 50, 10))
    d.text((x_of(5), y_of(45)), "Too fast", font=font(22 * k, True), fill=(60, 60, 60))
    d.text((x_of(14), y_of(24)), "Good shot", font=font(22 * k, True), fill=(217, 72, 15))
    save(img.resize((w // k, h // k), Image.LANCZOS), path)

build_chart(os.path.join(root, "technical-build-notes", "images", "build-times.png"))
grind_guide(os.path.join(root, "manual-badge", "images", "grind-guide.png"))
shot_timing(os.path.join(root, "manual-badge", "images", "shot-timing.png"))
