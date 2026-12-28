"""Paints the parts of buildings that are easier to draw than to model."""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from noise import grid, layered, mix, smooth

SHARP = 3


def shrink(image, wide, high):
    return np.asarray(image.resize((wide, high), Image.LANCZOS), np.float32) / 255


def window(wide=256, high=448):
    """A white sash window with six panes over six, and the sky in the glass."""
    w, h = wide * SHARP, high * SHARP
    image = Image.new('RGB', (w, h), (232, 230, 222))
    pen = ImageDraw.Draw(image)
    random = np.random.default_rng(3)
    edge, bar = int(w * 0.075), int(w * 0.028)
    pen.rectangle([edge * 0.4, edge * 0.4, w - edge * 0.4, h - edge * 0.4], outline=(186, 184, 176), width=SHARP * 2)
    columns, rows = 3, 4
    pw, ph = (w - 2 * edge) / columns, (h - 2 * edge) / rows
    for r in range(rows):
        for c in range(columns):
            x, y = edge + c * pw + bar / 2, edge + r * ph + bar / 2 + (bar if r == 2 else 0)
            x2, y2 = edge + (c + 1) * pw - bar / 2, edge + (r + 1) * ph - bar / 2
            for k in range(24):
                t = (r + k / 24) / rows
                sky = np.array([126, 160, 190]) * (1 - t) + np.array([40, 52, 62]) * t
                sky = sky * (0.92 + 0.12 * random.random() if k == 0 else 1)
                pen.rectangle([x, y + (y2 - y) * k / 24, x2, y + (y2 - y) * (k + 1) / 24 + 1], fill=tuple(int(v) for v in sky))
            pen.polygon([(x, y2), (x, y + (y2 - y) * 0.5), (x + (x2 - x) * 0.7, y), (x2, y)], fill=tuple(int(v) for v in np.array([150, 178, 200]) * (1.0 - 0.16 * r)))
            pen.line([(x, y), (x2, y)], fill=(70, 76, 80), width=SHARP * 2)
            pen.line([(x, y), (x, y2)], fill=(110, 114, 116), width=SHARP)
    # A blind, half down.
    pen.rectangle([0, h * 0.5 - bar, w, h * 0.5 + bar], fill=(238, 236, 228))
    pen.line([(0, h * 0.5 + bar), (w, h * 0.5 + bar)], fill=(150, 148, 142), width=SHARP * 2)
    return shrink(image, wide, high)


def door(wide=384, high=512):
    """Double doors in dark wood under a fan window, with a pale stone frame."""
    w, h = wide * SHARP, high * SHARP
    image = Image.new('RGB', (w, h), (222, 214, 196))
    pen = ImageDraw.Draw(image)
    edge, top = int(w * 0.09), int(h * 0.26)
    pen.pieslice([edge, edge, w - edge, edge + (w - 2 * edge)], 180, 360, fill=(78, 98, 114), outline=(236, 232, 220), width=SHARP * 5)
    middle = (w / 2, edge + (w - 2 * edge) / 2)
    for k in range(1, 6):
        a = np.pi + k * np.pi / 6
        pen.line([middle, (middle[0] + np.cos(a) * (w / 2 - edge), middle[1] + np.sin(a) * (w / 2 - edge))], fill=(236, 232, 220), width=SHARP * 4)
    pen.rectangle([edge, middle[1], w - edge, h], fill=(70, 38, 24))
    for side in range(2):
        x = edge + side * (w - 2 * edge) / 2
        dw, dh = (w - 2 * edge) / 2, h - middle[1]
        pen.rectangle([x, middle[1], x + dw, h], outline=(38, 20, 12), width=SHARP * 3)
        for r, (a, b) in enumerate(((0.06, 0.44), (0.50, 0.94))):
            box = [x + dw * 0.16, middle[1] + dh * a, x + dw * 0.84, middle[1] + dh * b]
            pen.rectangle(box, fill=(62, 84, 98) if r == 0 else (84, 46, 29), outline=(44, 24, 15), width=SHARP * 3)
        knob = x + dw * (0.90 if side == 0 else 0.10)
        pen.ellipse([knob - 9, middle[1] + dh * 0.5 - 14, knob + 9, middle[1] + dh * 0.5 + 14], fill=(206, 170, 84))
    return shrink(image, wide, high)


def clock(size=384):
    big = size * SHARP
    image = Image.new('RGBA', (big, big))
    pen = ImageDraw.Draw(image)
    pen.ellipse([0, 0, big - 1, big - 1], fill=(70, 60, 44, 255))
    pen.ellipse([big * 0.035, big * 0.035, big * 0.965, big * 0.965], fill=(244, 240, 226, 255))
    for i in range(60):
        a = i * np.pi / 30
        inner = 0.385 if i % 5 == 0 else 0.415
        pen.line([(big * (0.5 + np.sin(a) * r), big * (0.5 - np.cos(a) * r)) for r in (inner, 0.445)], fill=(36, 34, 32, 255), width=SHARP * (6 if i % 5 == 0 else 2))
    for turn, long, thick in (((3 + 40 / 60) * np.pi / 6, 0.24, 9), (40 * np.pi / 30, 0.37, 6)):
        pen.line([(big * (0.5 - np.sin(turn) * 0.06), big * (0.5 + np.cos(turn) * 0.06)), (big * (0.5 + np.sin(turn) * long), big * (0.5 - np.cos(turn) * long))], fill=(28, 26, 26, 255), width=SHARP * thick)
    pen.ellipse([big * 0.47, big * 0.47, big * 0.53, big * 0.53], fill=(28, 26, 26, 255))
    return shrink(image, size, size)


def banner(wide=192, high=448):
    """A lamp post banner with a volleyball on it. No real college's colors or name."""
    w, h = wide * SHARP, high * SHARP
    image = Image.new('RGB', (w, h), (22, 66, 110))
    pen = ImageDraw.Draw(image)
    pen.rectangle([0, h * 0.70, w, h], fill=(238, 178, 52))
    pen.rectangle([0, h * 0.68, w, h * 0.70], fill=(246, 244, 236))
    x, y, r = w / 2, h * 0.36, w * 0.36
    pen.ellipse([x - r, y - r, x + r, y + r], fill=(248, 246, 238))
    line = dict(fill=(22, 66, 110), width=SHARP * 4)
    for k in range(3):
        a = k * 2 * np.pi / 3 - np.pi / 2
        for off in (-0.34, 0.0, 0.34):
            t = np.linspace(0, 1, 24)
            px = np.cos(a) * t + np.cos(a + np.pi / 2) * (np.sin(t * 1.9) * 0.42 + off * (0.35 + t * 0.6))
            py = np.sin(a) * t + np.sin(a + np.pi / 2) * (np.sin(t * 1.9) * 0.42 + off * (0.35 + t * 0.6))
            keep = np.hypot(px, py) < 0.99
            pen.line([(x + p * r, y + q * r) for p, q in zip(px[keep], py[keep])], **line)
    return shrink(image, wide, high)


def carving(size=512):
    """A worn stone face pattern for the jungle ruins, as extra height to press into rock: steps, squares and spirals."""
    image = Image.new('L', (size * 2, size * 2), 150)
    pen = ImageDraw.Draw(image)
    cell = size * 2 // 4
    for i in range(4):
        for j in range(4):
            x, y = i * cell, j * cell
            pen.rectangle([x + 8, y + 8, x + cell - 8, y + cell - 8], outline=60, width=12)
            if (i + j) % 2:
                for k in range(3):
                    m = 40 + k * 26
                    pen.rectangle([x + m, y + m, x + cell - m, y + cell - m], outline=70 + (k % 2) * 130, width=12)
            else:
                t = np.linspace(0.4, 13, 90)
                pen.line([(x + cell / 2 + np.cos(a) * a * cell / 38, y + cell / 2 + np.sin(a) * a * cell / 38) for a in t], fill=50, width=13)
    return np.asarray(image.filter(ImageFilter.GaussianBlur(3)).resize((size, size), Image.LANCZOS), np.float32) / 255


def waterfall(wide=256, high=1024):
    """White water in streaks, with gaps. It repeats up and down, so it can run."""
    v, u = np.mgrid[0:high, 0:wide].astype(np.float32)
    u, v = u / wide, 1 - v / high
    streak = layered(u, v, 26, 4, 5, cells_v=3)
    broad = layered(u, v, 6, 4, 6, cells_v=2)
    drops = layered(u, v, 60, 2, 7, cells_v=20)
    body = streak * 0.6 + broad * 0.4
    side = smooth(0.0, 0.20, u) * smooth(1.0, 0.80, u)
    alpha = np.clip(smooth(0.26, 0.50, body) * (0.55 + 0.45 * side) - (1 - side) * smooth(0.60, 0.40, body), 0, 1)
    color = mix((0.55, 0.70, 0.74), (0.96, 0.99, 1.0), smooth(0.35, 0.68, body + (drops - 0.5) * 0.35))
    return np.concatenate([color, alpha[..., None]], -1)


def shaft(wide=128, high=256):
    """A beam of sunlight in misty air. It fades out at every edge."""
    v, u = np.mgrid[0:high, 0:wide].astype(np.float32)
    u, v = (u + 0.5) / wide, 1 - (v + 0.5) / high
    beams = 0.45 + 0.55 * layered(u, v * 0.02, 9, 2, 12)
    alpha = beams * smooth(0.0, 0.35, u) * smooth(1.0, 0.65, u) * smooth(0.0, 0.55, v) * smooth(1.0, 0.82, v)
    return np.concatenate([np.ones((high, wide, 3), np.float32), alpha[..., None].astype(np.float32)], -1)
