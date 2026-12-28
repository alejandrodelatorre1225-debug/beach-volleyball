"""Paints leaves on see-through pictures. The game puts them on bent sheets to make plants."""
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

SHARP = 3   # drawn this much bigger, then shrunk


class Sheet:
    def __init__(self, wide, high, seed):
        self.wide, self.high = wide, high
        self.image = Image.new('RGBA', (wide * SHARP, high * SHARP))
        self.pen = ImageDraw.Draw(self.image)
        self.random = np.random.default_rng(seed)

    def blade(self, start, turn, long, wide, color, bend=0.0, shape=0.8, fold=0.16, vein=True, notch=0, ragged=0.0):
        """One leaf: light on one half, darker on the other, with a pale vein. Angles are clockwise from right, in the picture."""
        t = np.linspace(0, 1, 22)
        angle = turn + bend * t
        step = long / (len(t) - 1)
        x = start[0] + np.concatenate([[0], np.cumsum(np.cos(angle[:-1]) * step)])
        y = start[1] + np.concatenate([[0], np.cumsum(np.sin(angle[:-1]) * step)])
        half = np.sin(np.pi * t**shape) ** 0.85 * wide / 2
        half[0] = max(half[0], wide * 0.03)
        if ragged:
            half = half * (1 - ragged * self.random.random(len(t)))
        nx, ny = -np.sin(angle), np.cos(angle)
        color = np.asarray(color, float)
        ends = {}
        for side, tone in ((1, 1 + fold), (-1, 1 - fold)):
            ex, ey = x + nx * half * side, y + ny * half * side
            if notch:
                # Deep cuts toward the middle, like a monstera or a wind-torn banana leaf.
                cut = np.ones(len(t))
                cut[3:-2:notch] = 0.35
                ex, ey = x + nx * half * side * cut, y + ny * half * side * cut
            ends[side] = (ex, ey)
            points = np.r_[np.c_[x, y], np.c_[ex, ey][::-1]] * SHARP
            self.pen.polygon([tuple(p) for p in points], fill=self.ink(color * tone))
        if vein:
            self.pen.line([tuple(p * SHARP) for p in np.c_[x, y]], fill=self.ink(color * 1.28 + 14), width=max(1, int(SHARP * wide * 0.045)))
        return x, y, angle, half

    def line(self, points, width, color):
        self.pen.line([(a * SHARP, b * SHARP) for a, b in points], fill=self.ink(color), width=max(1, int(width * SHARP)), joint='curve')

    def dot(self, x, y, r, color):
        self.pen.ellipse([(x - r) * SHARP, (y - r) * SHARP, (x + r) * SHARP, (y + r) * SHARP], fill=self.ink(color))

    @staticmethod
    def ink(color):
        return tuple(int(np.clip(c, 0, 255)) for c in color) + (255,)

    def done(self):
        """Shrinks it, and spreads the leaf color into the see-through part so edges have no dark outline."""
        data = np.asarray(self.image, np.float32) / 255
        solid = data[..., 3:]
        k = SHARP
        size = (self.high, k, self.wide, k)
        alpha = solid.reshape(*size).mean((1, 3))
        color = (data[..., :3] * solid).reshape(*size, 3).mean((1, 3)) / np.maximum(alpha, 1e-4)[..., None]
        near = ndimage.distance_transform_edt(alpha < 0.3, return_distances=False, return_indices=True)
        color = np.where((alpha < 0.3)[..., None], color[near[0], near[1]], color)
        return np.concatenate([color, alpha[..., None]], -1)


def palm(wide=512, high=1024):
    """A coconut palm leaf, stem at the bottom and tip at the top."""
    s = Sheet(wide, high, 4)
    middle = wide / 2
    for layer in range(2):
        for i in range(86):
            t = i / 85
            y = high * (0.965 - 0.945 * t)
            long = wide * 0.485 * np.clip(np.sin(np.pi * (0.10 + 0.86 * t) ** 0.78), 0.12, 1) * s.random.uniform(0.9, 1.03)
            for side in (-1, 1):
                rise = 0.42 + 0.72 * t + s.random.normal() * 0.05
                turn = -rise if side > 0 else np.pi + rise
                green = np.array([70, 116, 34]) * (0.60 + 0.30 * layer) * s.random.uniform(0.85, 1.18)
                if s.random.random() < 0.10:
                    green = np.array([140, 136, 56]) * (0.75 + 0.2 * layer)
                s.blade((middle, y + layer * 5), turn, long, 12.5, green, bend=side * s.random.uniform(0.05, 0.30), shape=0.5, fold=0.20, vein=False)
    s.line([(middle, high), (middle, high * 0.02)], 5, (150, 150, 74))
    s.line([(middle, high), (middle, high * 0.5)], 9, (158, 154, 82))
    return s.done()


def fern(wide=512, high=1024):
    s = Sheet(wide, high, 14)
    middle = wide / 2
    for i in range(34):
        t = i / 33
        y = high * (0.95 - 0.92 * t)
        long = wide * 0.47 * np.sin(np.pi * (0.14 + 0.83 * t) ** 0.8)
        for side in (-1, 1):
            rise = 0.22 + 0.5 * t
            green = np.array([82, 132, 40]) * s.random.uniform(0.75, 1.15)
            n = max(4, int(long / 7))
            for k in range(n):
                f = k / n
                x2, y2 = middle + side * np.cos(rise) * long * f, y - np.sin(rise) * long * f + f * f * 14
                small = 24 * (1 - f) ** 0.6 * (0.5 + 0.5 * np.sin(np.pi * min(1, t + 0.25)))
                for up in (-1, 1):
                    turn = (-rise if side > 0 else np.pi + rise) + up * 1.05
                    s.blade((x2, y2), turn, small + 5, 7.5, green * (1.08 if up < 0 else 0.86), vein=False, shape=0.6, fold=0.06)
            s.line([(middle, y), (middle + side * np.cos(rise) * long, y - np.sin(rise) * long + 14)], 1.6, green * 0.7)
    s.line([(middle, high), (middle, high * 0.03)], 4, (96, 104, 44))
    return s.done()


def banana(wide=512, high=1024):
    """A broad leaf torn by the wind."""
    s = Sheet(wide, high, 24)
    middle = wide / 2
    n = 74
    for i in range(n):
        t = i / (n - 1)
        y = high * (0.93 - 0.90 * t)
        long = wide * 0.46 * np.sin(np.pi * (0.08 + 0.87 * t) ** 0.62) ** 0.7
        for side in (-1, 1):
            rise = 0.30 + 0.35 * t + 0.03 * np.sin(i * 0.9 + side)
            tear = s.random.random() < 0.13
            green = np.array([104, 158, 46]) * (0.88 + 0.10 * np.sin(i * 1.7)) * s.random.uniform(0.95, 1.05)
            w = high * 0.90 / n * (0.95 if tear else 1.5)
            a = -rise if side > 0 else np.pi + rise
            tip = (middle + np.cos(a) * long, y + np.sin(a) * long + (10 if tear else 0))
            pts = [(middle, y - w / 2), (tip[0], tip[1] - w / 2), (tip[0] + side * 3, tip[1]), (tip[0], tip[1] + w / 2), (middle, y + w / 2)]
            s.pen.polygon([(p * SHARP, q * SHARP) for p, q in pts], fill=s.ink(green * (1.07 if side > 0 else 0.93)))
            s.line([(middle, y), tip], 0.9, green * 0.82)
            if s.random.random() < 0.25:
                s.pen.polygon([(p * SHARP, q * SHARP) for p, q in [(tip[0] - side * 16, tip[1] - w / 2), (tip[0] + side, tip[1]), (tip[0] - side * 9, tip[1] + w / 2)]], fill=s.ink((150, 132, 66)))
    s.line([(middle, high), (middle, high * 0.05)], 9, (176, 196, 98))
    s.line([(middle - 2, high), (middle - 2, high * 0.05)], 3, (206, 216, 130))
    return s.done()


def monstera(size=512):
    """A big heart-shaped leaf with deep cuts, stem at the bottom."""
    s = Sheet(size, size, 34)
    middle, base = size / 2, size * 0.74
    for side in (-1, 1):
        lobes = 8
        for i in range(lobes):
            t = i / (lobes - 1)
            a = (2.35 - 2.12 * t)      # from pointing back down to nearly straight up
            long = size * 0.80 * (0.30 + 0.17 * np.sin(np.pi * (0.25 + 0.6 * t)) + 0.05 * t)
            y = base - size * 0.40 * t
            turn = -np.pi / 2 + side * a
            green = np.array([58, 112, 38]) * s.random.uniform(0.92, 1.10) * (1.08 if side > 0 else 0.90)
            s.blade((middle, y), turn, long, size * 0.125, green, bend=-side * 0.35, shape=1.25, fold=0.07)
        # The solid middle.
        pts = [(middle, base + size * 0.04), (middle + side * size * 0.17, base - size * 0.06), (middle + side * size * 0.19, base - size * 0.24), (middle + side * size * 0.10, base - size * 0.38), (middle, base - size * 0.46)]
        s.pen.polygon([(p * SHARP, q * SHARP) for p, q in pts], fill=s.ink(np.array([58, 112, 38]) * (1.06 if side > 0 else 0.90)))
        for i in range(8):
            t = i / 7
            a = -np.pi / 2 + side * (2.35 - 2.12 * t)
            y = base - size * 0.40 * t
            s.line([(middle, y), (middle + np.cos(a) * size * 0.22, y + np.sin(a) * size * 0.22)], 1.8, (128, 168, 88))
    s.line([(middle, size), (middle, size * 0.30)], 4, (150, 184, 104))
    return s.done()


def cluster(size=1024, seed=44, count=900, long=(44, 78), wide=0.50, tints=((52, 88, 26), (112, 152, 50)), twig=(70, 56, 40), reach=0.47, flowers=0, flower=(236, 70, 80), shape=0.85):
    """A clump of twigs full of leaves, for tree crowns and bushes. Leaves at the back are darker."""
    s = Sheet(size, size, seed)
    low, high = (np.array(c, float) for c in tints)
    stems = []
    for i in range(26):
        a, r = s.random.random() * 6.28, size * reach * s.random.uniform(0.45, 0.92)
        end = (size / 2 + np.cos(a) * r, size / 2 + np.sin(a) * r)
        mid = (size / 2 + np.cos(a + 0.3) * r * 0.5, size / 2 + np.sin(a + 0.3) * r * 0.5)
        stems.append(((size / 2, size / 2), mid, end))
        s.line([(size / 2, size / 2), mid, end], 4, twig)
    for i in range(count):
        depth = i / count
        a, b, c = stems[s.random.integers(len(stems))]
        t = s.random.random() ** 0.7
        x = (1 - t) ** 2 * a[0] + 2 * t * (1 - t) * b[0] + t * t * c[0] + s.random.normal() * size * 0.045
        y = (1 - t) ** 2 * a[1] + 2 * t * (1 - t) * b[1] + t * t * c[1] + s.random.normal() * size * 0.045
        out = np.arctan2(y - size / 2, x - size / 2) + s.random.normal() * 0.85
        n = s.random.uniform(*long)
        far = np.hypot(x + np.cos(out) * n - size / 2, y + np.sin(out) * n - size / 2)
        if far > size * 0.49:
            continue
        color = (low + (high - low) * np.clip(depth * 0.75 + s.random.normal() * 0.18, 0, 1)) * (0.42 + 0.66 * depth)
        s.blade((x, y), out, n, n * wide, color, bend=s.random.normal() * 0.4, shape=shape, fold=0.12)
    for i in range(flowers):
        a, r = s.random.random() * 6.28, size * 0.42 * np.sqrt(s.random.random())
        x, y = size / 2 + np.cos(a) * r, size / 2 + np.sin(a) * r
        big = s.random.uniform(30, 44)
        for k in range(5):
            q = k * 6.283 / 5 + a
            s.blade((x, y), q, big, big * 0.95, np.array(flower) * s.random.uniform(0.86, 1.08), shape=1.5, fold=0.07, vein=False)
        s.dot(x, y, big * 0.20, (250, 214, 92))
    return s.done()


def tuft(size=512, seed=54, count=120, tints=((58, 92, 26), (136, 164, 66)), wide=9.0, spread=0.55):
    """Grass growing up from the bottom edge."""
    s = Sheet(size, size, seed)
    low, high = (np.array(c, float) for c in tints)
    for i in range(count):
        x = size * (0.5 + s.random.normal() * 0.13)
        lean = (x / size - 0.5) * 1.6 + s.random.normal() * spread * 0.4
        depth = i / count
        color = (low + (high - low) * s.random.random()) * (0.5 + 0.55 * depth)
        long = size * s.random.uniform(0.45, 0.93) * (1 - 0.25 * abs(lean))
        s.blade((x, size + 4), -np.pi / 2 + lean * 0.5, long, wide, color, bend=lean * 0.9, shape=0.45, fold=0.12, vein=False)
    return s.done()


def vine(wide=256, high=1024):
    """Hanging vines with small leaves. It repeats up and down."""
    s = Sheet(wide, high, 64)
    for k in range(4):
        x0 = wide * (0.2 + 0.2 * k)
        path = [(x0 + np.sin(t * 6.283 * (1 + k % 2) + k) * wide * 0.05, t * high) for t in np.linspace(0, 1, 40)]
        s.line(path, 3.4, (74, 64, 40))
        for i in range(46):
            t = i / 46
            x = x0 + np.sin(t * 6.283 * (1 + k % 2) + k) * wide * 0.05
            side = 1 if i % 2 else -1
            green = np.array([72, 120, 38]) * s.random.uniform(0.6, 1.2)
            for wrap in (0, -high, high):
                s.blade((x, t * high + wrap), np.pi / 2 - side * s.random.uniform(0.5, 1.2), s.random.uniform(20, 34), 15, green, shape=0.9, vein=False)
    return s.done()
