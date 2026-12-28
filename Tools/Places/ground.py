"""Paints what's underfoot: sand, footprints, water, grass, jungle floor, rock, brick and other building materials."""
import numpy as np
from scipy import ndimage

from noise import cells, grid, layered, mix, normals, perlin, shade, smooth


def blur(a, s):
    return ndimage.gaussian_filter(a, s, mode='wrap')


def sand(size=1024):
    """Three metres of fine coral sand: soft lumps, small pits and single grains, with a few bits of shell."""
    u, v = grid(size)
    random = np.random.default_rng(3)
    lumps = layered(u, v, 5, 5, 11)
    soft = layered(u, v, 16, 4, 29)
    pits = np.zeros((size, size), np.float32)
    for count, wide, deep in ((220, 9, 0.55), (900, 4.5, 0.35)):
        d, _, _ = cells(size, count, 40 + count)
        reach = wide / np.sqrt(size * size / count)
        pits -= np.exp(-(d / reach) ** 2) * deep
        pits += np.exp(-((d - reach * 1.6) / (reach * 0.6)) ** 2) * deep * 0.3
    grains = blur(random.normal(size=(size, size)).astype(np.float32), 0.7)
    grains /= grains.std()
    height = lumps * 9 + soft * 4.5 + pits * 1.3 + grains * 0.10
    light = shade(height / 9, 14) - 0.5
    tone = layered(u, v, 3, 4, 77)
    color = mix((0.80, 0.70, 0.545), (0.905, 0.825, 0.69), smooth(0.25, 0.75, tone))
    color = color * (1 + light * 0.55 + grains * 0.032)[..., None]
    # Dark mineral grains, pale coral and a few shell pieces.
    dark = random.random((size, size)) < 0.012
    color[dark] *= 0.80
    pale = random.random((size, size)) < 0.010
    color[pale] = color[pale] * 0.5 + np.array([0.98, 0.95, 0.90]) * 0.5
    d, _, which = cells(size, 130, 91)
    chip = smooth(0.032, 0.022, d * (1 + 0.5 * perlin(u, v, 90, 8)))
    tint = np.array([[0.97, 0.94, 0.88], [0.93, 0.80, 0.72], [0.62, 0.52, 0.42]])[which % 3]
    color = color + (tint - color) * (chip * 0.8)[..., None]
    height += chip * 0.7
    return np.clip(color, 0, 1), normals(height, 0.62)


def footprints(size=2048, wide=36.0):
    """
    What feet have done to the sand, over the 36 metres around the court. Red and green are which way the surface leans,
    and blue is how much light reaches it. It fades to nothing at the edges.
    """
    random = np.random.default_rng(8)
    scale = size / wide
    height = np.zeros((size, size), np.float32)
    yy, xx = np.mgrid[-26:27, -26:27].astype(np.float32) / scale

    def stamp(x, y, turn, left, deep):
        px, py = int(x * scale), int(y * scale)
        if px < 27 or py < 27 or px >= size - 27 or py >= size - 27:
            return
        fx, fy = xx - (x - px / scale), yy - (y - py / scale)
        c, s = np.cos(turn), np.sin(turn)
        along, across = fx * c + fy * s, (-fx * s + fy * c) * (1 if left else -1)
        # Heel, arch, ball and big toe, pressed in with a rim pushed up around them.
        foot = np.minimum(np.hypot((along + 0.095) / 0.052, across / 0.040), np.hypot((along - 0.055) / 0.062, (across + 0.004) / 0.052))
        foot = np.minimum(foot, np.hypot(along / 0.12, (across - 0.012) / 0.030))
        foot = np.minimum(foot, np.hypot((along - 0.13) / 0.028, (across + 0.022) / 0.026))
        press = -smooth(1.35, 0.55, foot) + 0.42 * np.exp(-((foot - 1.75) / 0.42) ** 2)
        part = height[py - 26:py + 27, px - 26:px + 27]
        part[:] = part * (1 - 0.6 * smooth(1.6, 0.9, foot)) + press * deep

    def crowd(x, y):
        """Play churns the sand most at the net and in the middle of each side."""
        x, y = abs(x - wide / 2), abs(y - wide / 2)
        inside = smooth(6.8, 3.2, x) * smooth(10.8, 6.5, y)
        return inside * (0.55 + 0.45 * np.exp(-((y - 1.2) / 1.6) ** 2) + 0.35 * np.exp(-((y - 4.6) / 2.2) ** 2)) + 0.035

    placed = 0
    while placed < 5200:
        x, y = random.random(2) * wide
        if random.random() > crowd(x, y):
            continue
        turn, stride = random.random() * 2 * np.pi, random.uniform(0.35, 0.62)
        for i in range(random.integers(2, 7)):
            side = 1 if i % 2 else -1
            stamp(x + np.cos(turn) * stride * i - np.sin(turn) * 0.09 * side, y + np.sin(turn) * stride * i + np.cos(turn) * 0.09 * side,
                  turn + 0.12 * side + random.normal() * 0.12, i % 2, random.uniform(0.55, 1.1))
            placed += 1
        # Slides and pivots.
        if random.random() < 0.10:
            px, py = int(x * scale), int(y * scale)
            r = int(random.uniform(9, 20))
            if r < px < size - r and r < py < size - r:
                y2, x2 = np.mgrid[-r:r, -r:r] / r
                turn2 = random.random() * 3.14
                a, b = x2 * np.cos(turn2) + y2 * np.sin(turn2), -x2 * np.sin(turn2) + y2 * np.cos(turn2)
                d = np.hypot(a, b * 2)
                height[py - r:py + r, px - r:px + r] += -smooth(0.9, 0.2, d) * 0.9 + 0.5 * np.exp(-((d - 1.0) / 0.2) ** 2) * smooth(1.35, 1.0, d)
    # Loose sand slides back into every print, and the whole court is a little lumpy.
    height = ndimage.gaussian_filter(height, 1.25)
    u, v = grid(size)
    height += (layered(u, v, 22, 3, 5) - 0.5) * 2.0 * ndimage.gaussian_filter(np.abs(height), 14) / 0.3
    edge = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v)) * wide
    height *= smooth(0.3, 3.5, edge)
    n = normals(height, 1.05, wrap=False)
    light = 0.5 + np.clip(shade(height, 7, wrap=False) - 0.5, -0.5, 0.35) * 0.62
    return np.stack([n[..., 0], n[..., 1], light], -1)


def ripples(size=512):
    """Small waves, as directions. Blue holds the height, for sparkle and foam."""
    u, v = grid(size)
    bend = perlin(u, v, 3, 4) * 0.10
    height = 0
    for cells_, power, seed in ((5, 1.0, 1), (9, 0.6, 2), (17, 0.33, 3), (34, 0.16, 4)):
        ridge = 1 - np.abs(perlin(u + bend, v + bend * 0.6, cells_, seed)) * 2.2
        height = height + ridge * power
    n = normals(height.astype(np.float32), 7.0 * size / 512)
    level = (height - height.min()) / (height.max() - height.min())
    return np.stack([n[..., 0], n[..., 1], level], -1)


def foam(size=512):
    """Sea foam: a lacy net of bubbles. Red is thick foam, green is the thin lace left behind, blue is slow patches."""
    u, v = grid(size)
    lace = 0
    for count, power, seed in ((60, 1.0, 5), (260, 0.7, 6), (1100, 0.4, 7)):
        bent = cells(size, count, seed)
        lace = lace + smooth(0.26, 0.02, bent[1] - bent[0]) * power
    lace = np.clip(lace / 1.35, 0, 1)
    soft = layered(u, v, 6, 5, 60)
    thick = np.clip(smooth(0.38, 0.62, soft) * 0.75 + lace * 0.45, 0, 1)
    return np.stack([thick, lace, layered(u, v, 3, 3, 71)], -1)


def grass(size=1024):
    """Three metres of mown lawn, drawn blade by blade."""
    from PIL import Image, ImageDraw
    random = np.random.default_rng(2)
    big = size * 2
    pad = 60
    picture = Image.new('RGB', (big, big), (44, 66, 22))
    depth = Image.new('L', (big, big), 30)
    pen, pen2 = ImageDraw.Draw(picture), ImageDraw.Draw(depth)
    u, v = grid(256)
    patch = layered(u, v, 4, 4, 15)
    for i in range(62000):
        t = i / 62000
        x, y = random.random(2) * big
        turn = random.normal(0, 0.9) - np.pi / 2
        long = random.uniform(20, 46)
        w = random.uniform(1.6, 3.4)
        bend = random.normal(0, 0.35)
        p = patch[int(y / big * 256) % 256, int(x / big * 256) % 256]
        light = 0.42 + 0.60 * t + random.normal() * 0.09
        base = np.array([88, 134, 42]) * (1 - p) + np.array([122, 156, 58]) * p
        if random.random() < 0.05:
            base = np.array([172, 160, 92])
        color = tuple(int(np.clip(c * light, 0, 255)) for c in base)
        middle = (x + np.cos(turn) * long * 0.5, y + np.sin(turn) * long * 0.5)
        tip = (middle[0] + np.cos(turn + bend) * long * 0.5, middle[1] + np.sin(turn + bend) * long * 0.5)
        nx, ny = -np.sin(turn) * w, np.cos(turn) * w
        shape = [(x - nx, y - ny), (middle[0] - nx * 0.8, middle[1] - ny * 0.8), tip, (middle[0] + nx * 0.8, middle[1] + ny * 0.8), (x + nx, y + ny)]
        level = int(60 + 190 * t)
        for ox in (0, big) if x < pad else (0, -big) if x > big - pad else (0,):
            for oy in (0, big) if y < pad else (0, -big) if y > big - pad else (0,):
                moved = [(a + ox, b + oy) for a, b in shape]
                pen.polygon(moved, fill=color)
                pen2.polygon(moved, fill=level)
    color = np.asarray(picture.resize((size, size), Image.LANCZOS), np.float32) / 255
    height = np.asarray(depth.resize((size, size), Image.LANCZOS), np.float32) / 255
    return color, normals(height, 2.2)


def jungle_floor(size=1024):
    """Dark earth with moss, twigs and layers of fallen leaves."""
    from PIL import Image, ImageDraw
    u, v = grid(size)
    random = np.random.default_rng(6)
    earth = layered(u, v, 6, 6, 3)
    color = mix((0.135, 0.095, 0.060), (0.27, 0.195, 0.125), earth)
    height = earth * 5
    moss = smooth(0.50, 0.66, layered(u, v, 4, 5, 40))
    tuft = layered(u, v, 60, 3, 41)
    color = mix(color, mix((0.13, 0.20, 0.045), (0.33, 0.43, 0.11), tuft), moss * 0.92)
    height = height + moss * (tuft * 2.5 + 1)
    layer, bumps = Image.new('RGBA', (size * 2, size * 2)), Image.new('L', (size * 2, size * 2))
    pen, pen2 = ImageDraw.Draw(layer), ImageDraw.Draw(bumps)
    tints = np.array([[132, 88, 42], [96, 60, 32], [164, 118, 54], [84, 76, 36], [72, 44, 27], [120, 112, 48], [150, 74, 34]])
    for i in range(1500):
        x, y = random.random(2) * size * 2
        turn, long = random.random() * 6.28, random.uniform(22, 62)
        wide = long * random.uniform(0.28, 0.46)
        color_ = tints[random.integers(len(tints))] * (0.45 + 0.65 * i / 1500) * random.uniform(0.8, 1.15)
        t = np.linspace(0, 1, 9)
        half = np.sin(np.pi * t**0.8) * wide / 2
        curve = np.sin(t * 3) * long * random.normal() * 0.08
        for ox in (0, -size * 2, size * 2):
            for oy in (0, -size * 2, size * 2):
                if not (-80 < x + ox < size * 2 + 80 and -80 < y + oy < size * 2 + 80):
                    continue

                def place(a, b):
                    return [(x + ox + p * np.cos(turn) - q * np.sin(turn), y + oy + p * np.sin(turn) + q * np.cos(turn)) for p, q in zip(a, b)]
                a = (t - 0.5) * long
                pen.polygon(place(np.r_[a, a[::-1]], np.r_[curve + half, (curve - half)[::-1]]), fill=tuple(int(min(c, 255)) for c in color_) + (255,))
                pen.polygon(place(np.r_[a, a[::-1]], np.r_[curve + half, curve[::-1]]), fill=tuple(int(min(c * 1.18, 255)) for c in color_) + (255,))
                pen.line(place(a, curve), fill=tuple(int(c * 0.62) for c in color_) + (255,), width=2)
                pen2.polygon(place(np.r_[a, a[::-1]], np.r_[curve + half, (curve - half)[::-1]]), fill=int(90 + 165 * i / 1500))
    leaf = np.asarray(layer.resize((size, size), Image.LANCZOS), np.float32) / 255
    above = np.asarray(bumps.resize((size, size), Image.LANCZOS), np.float32) / 255
    gap = blur((above > 0.1).astype(np.float32), 3)
    color = color * (1 - 0.35 * gap * (leaf[..., 3] < 0.5))[..., None]
    color = mix(color, leaf[..., :3], leaf[..., 3])
    return np.clip(color * (0.75 + shade(height, 10) * 0.5)[..., None], 0, 1), normals(height + above * 3.2, 0.9)


def rock(size=1024, moss_amount=0.0, low=(0.30, 0.285, 0.26), high=(0.60, 0.575, 0.53), moss_low=(0.10, 0.17, 0.04), moss_high=(0.34, 0.43, 0.12)):
    """Weathered rock with cracks and layers, and moss where it's wanted."""
    u, v = grid(size)
    bend = perlin(u, v, 4, 9) * 0.06
    d1, d2, which = cells(size, 34, 12)
    crack = smooth(0.10, 0.0, d2 - d1 + (layered(u, v, 16, 3, 33) - 0.5) * 0.16)
    rough = layered(u + bend, v, 5, 7, 21, gain=0.56)
    block = np.random.default_rng(4).random(34)[which]
    height = rough * 11 + block * 3.5 - crack * 3.0
    color = mix(low, high, np.clip(rough * 1.25 - 0.12, 0, 1)) * (0.88 + block * 0.22)[..., None]
    stain = layered(u, v, 3, 5, 55, cells_v=2)
    color = mix(color, color * np.array([0.86, 0.76, 0.62]), smooth(0.45, 0.7, stain) * 0.7)
    if moss_amount > 0:
        spread = layered(u, v, 5, 6, 60) + (0.5 - rough) * 0.5
        moss = smooth(0.62 - moss_amount * 0.35, 0.72 - moss_amount * 0.30, spread)
        tuft = layered(u, v, 70, 3, 61)
        color = mix(color, mix(moss_low, moss_high, tuft), moss * 0.94)
        height = height + moss * (1.3 + tuft * 2.2)
    light = shade(height / 11, 9)
    return np.clip(color * (0.62 + light * 0.76)[..., None], 0, 1), normals(height, 0.95)


def heat(t):
    """The color of lava, from cold crust at 0 to white hot at 1."""
    t = np.clip(t, 0, 1)
    return np.stack([smooth(0.02, 0.45, t), smooth(0.16, 0.92, t) * 0.78, smooth(0.70, 1.25, t) * 0.45], -1)


def lava(size=1024):
    """Nine metres of a lava lake: dark plates of crust with bright cracks between them, and open pools where it wells up."""
    u, v = grid(size)
    bend_u, bend_v = perlin(u, v, 6, 14) * 0.05, perlin(u, v, 6, 15) * 0.05
    out = np.zeros((size, size), np.float32)
    for count, reach, power, seed in ((26, 0.20, 1.0, 3), (150, 0.13, 0.62, 4), (700, 0.10, 0.34, 5)):
        near, far, _ = cells(size, count, seed)
        gap = ndimage.map_coordinates(far - near, [((1 - v + bend_v) * size) % size, ((u + bend_u) * size) % size], order=1, mode='grid-wrap')
        out = np.maximum(out, np.exp(-(gap / reach) ** 1.3) * power)
    pools = smooth(0.52, 0.74, layered(u, v, 3, 5, 70))
    crust = layered(u, v, 18, 5, 71)
    hot = np.clip(out * (0.55 + 0.7 * layered(u, v, 5, 3, 72)) + pools * (0.55 + 0.35 * layered(u, v, 12, 4, 73)), 0, 1)
    plate = mix((0.035, 0.028, 0.026), (0.13, 0.105, 0.095), crust)
    return np.clip(plate * (1 - hot)[..., None] + heat(hot), 0, 1)


def lava_fall(wide=512, high=1024):
    """Lava running down a wall in bright streaks with islands of crust. It repeats up and down."""
    v, u = np.mgrid[0:high, 0:wide].astype(np.float32)
    u, v = u / wide, 1 - v / high
    bend = perlin(u, v, 4, 5, cells_v=3) * 0.06
    streak = layered(u + bend, v, 18, 4, 21, cells_v=2)
    broad = layered(u + bend, v, 5, 4, 22, cells_v=3)
    side = smooth(0.0, 0.22, u) * smooth(1.0, 0.78, u)
    hot = np.clip((streak * 0.6 + broad * 0.55 - 0.28) * 1.75 * (0.35 + 0.65 * side), 0, 1)
    crust = layered(u, v, 30, 3, 23, cells_v=30)
    return np.clip(mix((0.04, 0.03, 0.028), (0.14, 0.10, 0.09), crust) * (1 - hot)[..., None] + heat(hot), 0, 1)


def brick(size=1024, across=8, down=24, low=(0.42, 0.155, 0.105), high=(0.62, 0.275, 0.19), mortar=(0.66, 0.62, 0.56)):
    """Red brick in running bond, 1.8 metres of it each way."""
    u, v = grid(size)
    random = np.random.default_rng(5)
    row = np.floor(v * down).astype(int)
    x = u * across + (row % 2) * 0.5
    column = np.floor(x).astype(int) % across
    wobble = (layered(u, v, 40, 3, 5) - 0.5)
    fx, fy = np.abs(x - np.floor(x) - 0.5) * 2, np.abs(v * down - row - 0.5) * 2
    side = np.minimum((1 - fx) * size / across / 2, (1 - fy) * size / down / 2) + wobble * 4
    body = smooth(1.8, 4.6, side)
    tone = random.random((down, across))[row, column]
    odd = random.random((down, across))[row, column]
    grain = layered(u, v, 48, 4, 8)
    color = mix(low, high, np.clip(tone * 0.75 + grain * 0.4 - 0.05, 0, 1))
    color = np.where((odd > 0.90)[..., None], color * np.array([0.62, 0.60, 0.66]), color)
    pits = smooth(0.62, 0.75, layered(u, v, 90, 2, 19))
    height = body * 3.2 + (grain - 0.5) * 1.3 - pits * 0.5 + tone * 0.7
    base = np.array(mortar) * (0.80 + 0.3 * layered(u, v, 120, 2, 14))[..., None]
    color = mix(base, color * (1 - pits * 0.18)[..., None], body)
    return np.clip(color * (0.70 + shade(height / 4, 5) * 0.6)[..., None], 0, 1), normals(height, 0.8)


def pavers(size=1024, count=4, tone=(0.70, 0.665, 0.60)):
    """Pale stone slabs for paths, two metres of them each way."""
    u, v = grid(size)
    random = np.random.default_rng(15)
    row = np.floor(v * count).astype(int)
    x = u * count / 2 * 1.0 + (row % 2) * 0.5
    column = np.floor(x).astype(int) % (count // 2)
    fx, fy = np.abs(x - np.floor(x) - 0.5) * 2, np.abs(v * count - row - 0.5) * 2
    side = np.minimum((1 - fx) * size / count, (1 - fy) * size / count / 2)
    body = smooth(1.5, 5, side + (layered(u, v, 50, 2, 6) - 0.5) * 3)
    grain = layered(u, v, 30, 5, 28)
    speck = random.random((size, size))
    shade_ = random.random((count, count))[row, column]
    color = np.array(tone) * (0.84 + shade_ * 0.16 + (grain - 0.5) * 0.28 + (speck - 0.5) * 0.06)[..., None]
    color = mix(np.array(tone) * 0.52, color, body)
    height = body * 2.5 + grain * 1.2
    return np.clip(color, 0, 1), normals(height, 0.7)


def roof(size=512, rows=10, across=10):
    """Slate tiles, 2.5 metres of them each way."""
    u, v = grid(size)
    random = np.random.default_rng(25)
    row = np.floor(v * rows).astype(int)
    x = u * across + (row % 2) * 0.5
    column = np.floor(x).astype(int) % across
    fy = v * rows - row
    fx = np.abs(x - np.floor(x) - 0.5) * 2
    tone = random.random((rows, across))[row, column]
    grain = layered(u, v, 30, 4, 3)
    color = mix((0.20, 0.215, 0.245), (0.36, 0.37, 0.40), np.clip(tone * 0.7 + grain * 0.35, 0, 1))
    gap = smooth(0.90, 0.98, fx)
    lip = smooth(0.10, 0.0, fy)
    color = color * (1 - 0.55 * np.maximum(gap, lip))[..., None]
    height = (1 - fy) * 5 + tone * 1.2 + grain - gap * 3
    return np.clip(color, 0, 1), normals(height, 0.8)


def planks(size=512, count=6, low=(0.36, 0.26, 0.17), high=(0.62, 0.48, 0.33)):
    """Weathered boards running up the picture."""
    u, v = grid(size)
    random = np.random.default_rng(35)
    board = np.floor(u * count).astype(int)
    fx = np.abs(u * count - board - 0.5) * 2
    shift = random.random(count)[board]
    grain = layered((u + shift) % 1, (v + shift) % 1, 40, 4, 17, cells_v=3)
    fine = layered((u + shift) % 1, v, 120, 2, 18, cells_v=5)
    tone = random.random(count)[board]
    color = mix(low, high, np.clip(grain * 0.7 + fine * 0.3 + tone * 0.35 - 0.2, 0, 1))
    gap = smooth(0.92, 0.98, fx)
    color = color * (1 - gap * 0.75)[..., None]
    return np.clip(color, 0, 1), normals(grain * 2 + fine * 1.2 - gap * 5, 0.8)


def thatch(size=512):
    """Dry palm leaves on a roof, hanging down in courses."""
    u, v = grid(size)
    course = v * 5
    fy = course - np.floor(course)
    strands = layered(u + perlin(u, v, 6, 3) * 0.02, v, 90, 3, 12, cells_v=6)
    broad = layered(u, v, 10, 3, 13, cells_v=4)
    color = mix((0.33, 0.235, 0.125), (0.76, 0.62, 0.40), np.clip(strands * 1.2 - 0.25 + broad * 0.25, 0, 1))
    ragged = fy + (layered(u, v, 60, 2, 14, cells_v=5) - 0.5) * 0.35
    color = color * (0.45 + 0.60 * smooth(-0.05, 0.42, ragged))[..., None]
    return np.clip(color, 0, 1), normals(strands * 4 + (1 - fy) * 3, 0.8)


def bark(size=512, kind='oak'):
    """Tree trunks. The picture goes once around the tree."""
    u, v = grid(size)
    if kind == 'palm':
        # Old leaf scars make rings.
        bend = perlin(u, v, 3, 5) * 0.03
        ring = (v + bend) * 14
        f = ring - np.floor(ring)
        fibre = layered(u, v, 60, 3, 7, cells_v=10)
        blotch = layered(u, v, 4, 4, 9)
        color = mix((0.40, 0.335, 0.265), (0.70, 0.63, 0.54), np.clip(fibre * 0.6 + blotch * 0.5, 0, 1))
        edge = np.exp(-((f - 0.08) / 0.07) ** 2)
        color = color * (1 - 0.5 * edge)[..., None]
        height = smooth(0, 0.9, f) * 3.2 + fibre * 1.4 - edge * 2
        return np.clip(color, 0, 1), normals(height, 0.9)
    if kind == 'oak':
        ridge = 1 - np.abs(perlin(u + perlin(u, v, 5, 2) * 0.05, v, 14, 6, cells_v=5)) * 2.6
        fine = layered(u, v, 36, 4, 8, cells_v=14)
        height = ridge * 4 + fine * 3
        color = mix((0.155, 0.12, 0.09), (0.46, 0.39, 0.315), np.clip(ridge * 0.6 + fine * 0.5 - 0.1, 0, 1))
        return np.clip(color, 0, 1), normals(height, 1.1)
    # Smooth grey jungle bark with moss and lichen.
    fine = layered(u, v, 12, 5, 8, cells_v=26)
    streak = layered(u, v, 26, 4, 18, cells_v=4)
    color = mix((0.25, 0.215, 0.17), (0.52, 0.475, 0.40), np.clip(fine * 0.5 + streak * 0.6 - 0.05, 0, 1))
    moss = smooth(0.46, 0.64, layered(u, v, 4, 5, 31, cells_v=5))
    tuft = layered(u, v, 60, 3, 32)
    color = mix(color, mix((0.11, 0.175, 0.04), (0.36, 0.44, 0.13), tuft), moss * 0.85)
    lichen = smooth(0.70, 0.76, layered(u, v, 14, 3, 36))
    color = mix(color, (0.62, 0.66, 0.56), lichen * 0.6)
    return np.clip(color, 0, 1), normals(fine * 3 + streak * 2 + moss * (1 + tuft * 2), 0.9)


def treetops(size=1024, low=(0.045, 0.115, 0.03), high=(0.30, 0.44, 0.12), count=520):
    """A forest seen from far away, for hills and islands."""
    u, v = grid(size)
    d, d2, which = cells(size, count, 44)
    # Ragged edges, so the crowns don't look like tiles.
    push = lambda seed: (perlin(u, v, 28, seed) * 16 + perlin(u, v, 70, seed + 1) * 8)
    y, x = np.mgrid[0:size, 0:size]
    y, x = (y + push(3)).astype(int) % size, (x + push(5)).astype(int) % size
    d, d2, which = d[y, x], d2[y, x], which[y, x]
    random = np.random.default_rng(9)
    tone, kind = random.random(count)[which], random.random(count)[which]
    leaf = layered(u, v, 80, 3, 45)
    dome = np.clip(1 - d * 1.15, 0, 1) ** 0.6
    height = dome * 14 + leaf * 4
    light = np.clip(dome * 0.75 + (leaf - 0.5) * 0.55 + (tone - 0.5) * 0.35, 0, 1)
    color = mix(low, high, light)
    color = np.where((kind > 0.86)[..., None], color * np.array([1.35, 1.12, 0.7]), color)
    color = color * (0.66 + 0.38 * smooth(0, 0.30, d2 - d))[..., None]
    return np.clip(color, 0, 1), normals(height, 0.55)


def spray(size=1024, seed=71):
    """Four clouds of thrown sand in a square: streaks of grains flying outwards, thick in the middle."""
    rng = np.random.default_rng(seed)
    half = size // 2
    y, x = (np.mgrid[0:half, 0:half] + 0.5) / half * 2 - 1
    far, turn = np.hypot(x, y), np.arctan2(y, x)
    out = np.zeros((size, size, 4), np.float32)
    for cell in range(4):
        # Fingers of sand reach further out in some directions than in others.
        reach = 0.62 + sum(rng.uniform(0.03, 0.11) / k ** 0.5 * np.sin(k * turn + rng.uniform(0, 6.3)) for k in range(2, 10))
        body = np.clip(1 - far / np.maximum(reach, 0.3), 0, 1)
        lumps = sum(blur(rng.standard_normal((half, half)), s) * s * w for s, w in ((26, 1.6), (11, 1.2), (5, 0.8)))
        thick = np.clip(body * 1.5 + body ** 0.5 * lumps * 0.42, 0, 1)
        # Grains and small clumps, more of them where the sand is thick.
        grains, light = np.zeros((half, half), np.float32), np.full((half, half), 0.9, np.float32)
        chance = np.clip(thick + 0.22 * np.clip(1 - far / 0.92, 0, 1), 0, 1)
        count = 0
        while count < 2600:
            px, py = rng.uniform(10, half - 10, 2)
            if rng.random() > chance[int(py), int(px)] ** 1.2: continue
            count += 1
            r = min(rng.lognormal(0.75, 0.45), 6.5)
            x0, y0, k = int(px), int(py), 8
            gy, gx = np.mgrid[max(y0 - k, 0):min(y0 + k, half), max(x0 - k, 0):min(x0 + k, half)]
            a = rng.uniform(0, 3.14)
            u, v = (gx - px) * np.cos(a) + (gy - py) * np.sin(a), (gy - py) * np.cos(a) - (gx - px) * np.sin(a)
            dot = np.clip(r - np.hypot(u, v * rng.uniform(1, 1.8)) + 0.5, 0, 1)
            part = np.s_[gy[0, 0]:gy[-1, 0] + 1, gx[0, 0]:gx[0, -1] + 1]
            light[part] = light[part] * (1 - dot) + rng.uniform(0.62, 1.0) * dot
            grains[part] = np.maximum(grains[part], dot)
        haze = blur(thick, 5) ** 1.3 * 0.62
        alpha = 1 - (1 - haze) * (1 - grains * 0.92)
        alpha *= np.clip((1 - np.maximum(abs(x), abs(y))) * 12, 0, 1)
        # The low side of the cloud is in its own shade.
        shade = light * (1.0 - 0.16 * np.clip(thick, 0, 1) * (0.5 + 0.5 * y))
        r, c = cell // 2 * half, cell % 2 * half
        out[r:r + half, c:c + half] = np.dstack([shade] * 3 + [alpha])
    return out
