"""The silly hats that a career unlocks. They fit the head the same way as the cap in build_players.py.

Each part is a shape and a rule for its colour: red, green and blue, and a fourth number that is how glossy it is, or ACCENT where
the player's own accent colour goes.
"""
import numpy as np

from scipy.spatial import cKDTree

from build_players import around_head, cap_line, grid, noise, outwards, step, tube

ACCENT = 9.0


def plain(rgb, shine=0.12):
    return lambda p: np.tile([*rgb, shine], (len(p), 1))


def pick(rules, which):
    """A different colour for every number in `which`."""
    return np.array(rules, float)[which % len(rules)]


class Head:
    def __init__(self, body):
        self.ring, self.middle = around_head(body, cap_line, 0.3)
        skull = body.p[body.base[:, 1] > 6.9]
        self.skin = skull
        self.top, self.crown = skull[:, 1].max(), skull[skull[:, 1].argmax(), 2]
        t = np.linspace(0, 2 * np.pi, 64, endpoint=False)
        self.low = self.ring(t, 0.0)[:, 1].mean()
        self.centre = np.array([0, self.top - 0.02, self.middle])

    def above(self, x, z):
        """How high the skin is over these spots."""
        upper = self.skin[self.skin[:, 1] > self.low]
        far, near = cKDTree(upper[:, [0, 2]]).query(np.stack([x, z], 1), k=6)
        pull = 1 / (far + 0.001) ** 2
        return (upper[near, 1] * pull).sum(1) / pull.sum(1)

    def dome(self, gap=0.014, crown=0.018, sides=64, rows=17, round_=2.1):
        t = np.arange(sides) / sides * 2 * np.pi
        low, inner = self.ring(t, gap), self.ring(t, gap - 0.012)
        crown = self.top + crown
        out = [inner + [0, 0.004, 0]]
        for up in np.sin(np.linspace(0, 1, rows) * np.pi / 2):
            in_by = max(1 - up ** 2.2, 0) ** (1 / round_)
            out.append(np.stack([low[:, 0] * in_by, low[:, 1] + (crown - low[:, 1]) * up, self.middle + (low[:, 2] - self.middle) * in_by], 1))
        p = np.concatenate(out)
        return p, outwards(p, grid(rows + 1, sides, True), [0, low[:, 1].mean(), self.middle])

    def wall(self, rows, sides=64):
        """A ring around the head from (out, up) pairs. Up is from the rim."""
        t = np.arange(sides) / sides * 2 * np.pi
        p = np.concatenate([self.ring(t, out) + [0, up, 0] for out, up in rows])
        return p, grid(len(rows), sides, True)


def on(dome, turn, row, sides=64):
    """A spot on a dome: how far round from the front, and which row up from the rim."""
    return dome[(row + 1) * sides + int(round(turn / (2 * np.pi) * sides)) % sides]


def ball(centre, size, rows=9, sides=16):
    a, b = np.linspace(-np.pi / 2, np.pi / 2, rows), np.arange(sides) / sides * 2 * np.pi
    p = np.concatenate([np.stack([np.cos(k) * np.cos(b), np.full(sides, np.sin(k)), np.cos(k) * np.sin(b)], 1) for k in a]) * size
    return p + centre, outwards(p, grid(rows, sides, True), np.zeros(3))


def slab(outline, thick, across):
    """A flat shape with rounded sides. The outline is a loop of points, and across is which way it's thick."""
    outline, across = np.asarray(outline, float), np.asarray(across, float)
    middle = outline.mean(0)
    n, rings = len(outline), []
    for shrink, side in ((0.0, 1), (0.82, 1), (1.0, 0), (0.82, -1), (0.0, -1)):
        rings.append(middle + (outline - middle) * max(shrink, 1e-3) + across * side * thick * (1 if shrink < 0.5 else 0.8))
    p = np.concatenate(rings)
    return p, outwards(p, grid(5, n, True), middle)


def party(head, face):
    # On the top of the head, a little to one side.
    foot = np.array([0.006, head.top - 0.012, head.crown - 0.004])
    lean = np.array([0.10, 1.0, -0.06])
    lean /= np.linalg.norm(lean)
    high, wide = 0.180, 0.064
    path = [foot + lean * high * k for k in np.linspace(0, 1, 15)]
    p, tris = tube(path, [wide * (1 - k) + 0.002 for k in np.linspace(0, 1, 15)], 36)

    # The rim follows the head, so it sits on the hair all the way round.
    sides = len(p) // 15
    rim = p[:sides]
    drop = head.above(rim[:, 0], rim[:, 2]) + 0.004 - rim[:, 1]
    for ring in range(15):
        p[ring * sides:(ring + 1) * sides, 1] += drop * (1 - ring / 14) ** 2

    def stripes(q):
        d = q - foot
        up = d @ lean
        side = np.cross(lean, [0, 0, 1.0])
        side /= np.linalg.norm(side)
        a = np.arctan2(d @ np.cross(lean, side), d @ side) / (2 * np.pi)
        turn = (a * 2 + up / 0.04) % 1
        white = (np.abs(turn - 0.5) < 0.24) & (up < high * 0.87)
        return np.where(white[:, None], [0.95, 0.94, 0.90, 0.25], [1, 1, 1, ACCENT])
    pom, faces = ball(foot + lean * (high + 0.006), 0.014, 11, 20)
    pom += (pom - (foot + lean * (high + 0.006))) * 9 * noise(pom, 300)[:, None] * 0.012
    return [(p, outwards(p, tris, foot + lean * high * 0.4), stripes), (pom, faces, plain((0.98, 0.80, 0.16)))]


def propeller(head, face):
    dome = head.dome(0.017, 0.020, round_=2.5)
    colours = [[0.86, 0.13, 0.12, 0.14], [0.98, 0.80, 0.12, 0.14], [0.10, 0.36, 0.80, 0.14], [0.98, 0.80, 0.12, 0.14], [0.16, 0.62, 0.28, 0.14], [0.98, 0.80, 0.12, 0.14]]

    def panels(q):
        a = np.arctan2(q[:, 0], q[:, 2] - head.middle) / (2 * np.pi) + 0.5
        return pick(colours, np.floor(a * 6 + 0.5).astype(int) % 6)
    brim, tris = head.wall([(0.008, 0.004), (0.020, -0.004), (0.023, 0.004), (0.021, 0.014), (0.014, 0.016)])
    top = np.array([0, head.top + 0.014, head.middle])
    pole = tube([top, top + [0, 0.018, 0], top + [0, 0.036, 0]], [0.006, 0.004, 0.004], 10)
    hub = ball(top + [0, 0.038, 0], 0.010)
    parts = [(*dome, panels), (brim, outwards(brim, tris, [0, head.low, head.middle]), plain((0.86, 0.13, 0.12))), (*pole, plain((0.75, 0.75, 0.78), 0.6)), (*hub, plain((0.98, 0.80, 0.12), 0.4))]
    for s, colour in ((1, (0.86, 0.13, 0.12)), (-1, (0.10, 0.36, 0.80))):
        t = np.linspace(0, 2 * np.pi, 28, endpoint=False)
        along, wide = 0.052 + 0.046 * np.cos(t), 0.021 * np.sin(t) * (0.8 + 0.35 * np.cos(t))
        # The blades are twisted, one each way.
        way = np.array([np.cos(0.5), 0, np.sin(0.5)]) * s
        side = np.array([-np.sin(0.5) * 0.86, 0.5, np.cos(0.5) * 0.86]) * s
        outline = top + [0, 0.038, 0] + along[:, None] * way + wide[:, None] * side
        parts.append((*slab(outline, 0.0022, np.cross(way, side)), plain(colour, 0.45)))
    return parts


def chef(head, face):
    band, tris = head.wall([(0.010, 0.006), (0.021, -0.004), (0.024, 0.004), (0.023, 0.030), (0.021, 0.062)])
    band_ = (band, outwards(band, tris, [0, head.low, head.middle]), plain((0.96, 0.96, 0.95)))
    sides, rows = 96, []
    t = np.arange(sides) / sides * 2 * np.pi
    start = head.ring(t, 0.017)
    level = start[:, 1] + 0.058
    crown = head.top + 0.100
    for k in np.linspace(0, 1, 22):
        a = k * np.pi
        # Out over the band, up, and back in to the middle, in soft folds.
        far = (1 - k) ** 0.25 * (0.96 + 0.42 * np.sin(a) ** 0.8) if k < 1 else 0
        folds = 1 + (0.050 * np.cos(11 * t) + 0.022 * np.cos(17 * t + 1)) * np.sin(min(a * 1.2, np.pi)) ** 0.7
        up = level + (crown - level) * (1 - np.cos(a)) / 2 + 0.006 * np.sin(5 * t) * np.sin(a)
        rows.append(np.stack([start[:, 0] * far * folds, up, head.middle + (start[:, 2] - head.middle) * far * folds], 1))
    puff = np.concatenate(rows)
    return [band_, (puff, outwards(puff, grid(22, sides, True), [0, head.top + 0.03, head.middle]), plain((0.97, 0.97, 0.96)))]


def shark(head, face):
    skin, belly = np.array([0.30, 0.42, 0.52, 0.32]), np.array([0.90, 0.92, 0.92, 0.32])
    dome, tris = head.dome(0.022, 0.034)
    # The snout sticks out over the forehead.
    ahead = np.clip((dome[:, 2] - head.middle) / 0.12, 0, 1)
    height = (dome[:, 1] - head.low) / (head.top - head.low)
    dome[:, 2] += ahead ** 2 * 0.045 * step(1.15, 0.2, height)
    dome[:, 1] += ahead ** 2 * 0.006

    def hide(q):
        low = step(0.030, 0.022, q[:, 1] - head.low + 0.006 * np.sin(q[:, 0] * 60))
        gill = np.zeros(len(q))
        for k in range(3):
            gill = np.maximum(gill, (np.abs(q[:, 2] - (head.middle - 0.030 - 0.017 * k) - 0.15 * (q[:, 1] - head.low - 0.06)) < 0.0022) & (np.abs(q[:, 1] - head.low - 0.062) < 0.020) & (np.abs(q[:, 0]) > 0.05))
        out = skin + (belly - skin) * low[:, None]
        return out * np.where(gill > 0, 0.35, 1)[:, None]
    parts = [(dome, tris, hide)]
    # A row of teeth along the front edge.
    points, faces = [], []
    for a in np.linspace(-1.15, 1.15, 15):
        for t in (a,):
            edge = head.ring(np.array([t - 0.070, t + 0.070, t]), 0.018)
            push = np.clip((edge[:, 2] - head.middle) / 0.12, 0, 1) ** 2
            edge[:, 2] += push * 0.045
            edge[:, 1] += push * 0.006 + 0.004
            tip = edge[2] - [0, 0.024, 0]
            back = edge[2] - [0, 0, 0.006]
            n = len(points)
            points += [edge[0], edge[1], tip, back]
            faces += [(n, n + 1, n + 2), (n, n + 2, n + 3), (n + 1, n + 3, n + 2)]
    points = np.array(points)
    q = points[np.array(faces)]
    front = np.cross(q[0, 1] - q[0, 0], q[0, 2] - q[0, 0])[2] > 0
    parts.append((points, faces if front else [f[::-1] for f in faces], plain((0.98, 0.98, 0.95), 0.5)))
    top = np.array([0, head.top + 0.018, head.middle])
    fin = [(-0.052, 0.0), (-0.050, 0.030), (-0.058, 0.066), (-0.066, 0.092), (-0.050, 0.092), (-0.020, 0.078), (0.010, 0.050), (0.034, 0.018), (0.044, -0.006), (0.0, -0.016), (-0.040, -0.016)]
    parts.append((*slab([top + [0, y, z] for z, y in fin], 0.008, [1, 0, 0]), lambda q: np.tile(skin, (len(q), 1))))
    for s in (-1, 1):
        at = on(dome, s * 0.88, 7) - [s * 0.003, 0, 0.003]
        parts.append((*ball(at, 0.017), plain((0.97, 0.97, 0.96), 0.7)))
        parts.append((*ball(at + [s * 0.0068, 0.001, 0.0092], 0.0095), plain((0.02, 0.02, 0.03), 0.85)))
    return parts


def viking(head, face):
    steel, brass = (0.50, 0.52, 0.55), (0.78, 0.55, 0.20)
    dome, tris = head.dome(0.016, 0.034, round_=1.75)
    parts = [(dome, tris, lambda q: np.concatenate([np.array(steel) * (1 + 0.10 * noise(q, 70) + 0.06 * noise(q, 260))[:, None], np.full((len(q), 1), 0.78)], 1))]
    band, faces = head.wall([(0.006, 0.004), (0.020, -0.006), (0.0235, 0.004), (0.0235, 0.020), (0.018, 0.028), (0.010, 0.028)])
    parts.append((band, outwards(band, faces, [0, head.low, head.middle]), plain(brass, 0.8)))
    # Two brass strips cross over the top.
    for turn in (0, np.pi / 2):
        t = np.linspace(-1, 1, 41)
        rows = []
        for w, lift in ((-0.010, 0.0), (-0.009, 0.004), (0.009, 0.004), (0.010, 0.0)):
            end = head.ring(np.array([turn, turn + np.pi]), 0.016)
            up = np.sin((1 - np.abs(t)) * np.pi / 2)
            in_by = np.clip(1 - up ** 2.2, 0, 1) ** (1 / 1.75) * np.sign(t)
            side = np.where(t[:, None] >= 0, end[0], end[1])
            p = np.stack([side[:, 0] * np.abs(in_by), side[:, 1] + (head.top + 0.034 - side[:, 1]) * up, head.middle + (side[:, 2] - head.middle) * np.abs(in_by)], 1)
            n = p - [0, head.low, head.middle]
            n /= np.linalg.norm(n, axis=1, keepdims=True)
            rows.append(p + n * lift + w * np.array([np.cos(turn), 0, -np.sin(turn)]))
        strip = np.concatenate(rows)
        parts.append((strip, outwards(strip, grid(4, 41), [0, head.low, head.middle]), plain(brass, 0.8)))
    for s in (-1, 1):
        start = on(dome, s * np.pi / 2, 6) - [s * 0.004, 0, 0]
        t = np.linspace(0, 1, 18)
        path = start + np.stack([s * (0.085 * np.sin(t * 1.9)), 0.020 * t + 0.135 * t ** 1.8, 0.02 * t ** 2], 1)
        horn = tube(path, 0.027 * (1 - t) ** 0.75 + 0.0015, 18)
        dark = lambda q, start=start: np.concatenate([np.array([0.90, 0.83, 0.68]) * (1 - 0.72 * step(0.075, 0.145, q[:, 1] - start[1]) - 0.10 * (np.sin(q[:, 1] * 420) > 0.6))[:, None], np.full((len(q), 1), 0.45)], 1)
        parts.append((horn[0], outwards(horn[0], horn[1], path[4]), dark))
        parts.append((*ball(start - [s * 0.002, 0, 0], np.array([0.014, 0.034, 0.034]), 9, 20), plain(brass, 0.8)))
    return parts


def crown(head, face):
    gold = (0.93, 0.66, 0.18)
    dome, tris = head.dome(0.015, 0.024, round_=2.6)
    parts = [(dome, tris, lambda q: np.concatenate([np.array([0.55, 0.03, 0.07]) * (1 + 0.15 * noise(q, 300))[:, None], np.full((len(q), 1), 0.10)], 1))]
    sides, peaks = 96, 8
    t = np.arange(sides) / sides * 2 * np.pi
    wave = np.abs(((t / (2 * np.pi) * peaks) % 1) * 2 - 1)      # 1 at the points, 0 between them
    tall = 0.034 + 0.050 * wave ** 1.5
    rows = []
    for out, up in ((0.013, 0.0), (0.023, -0.004), (0.026, 0.003), (0.023, 0.010), (0.023, 0.55), (0.027, 1.0), (0.023, 1.0), (0.019, 0.55), (0.014, 0.02)):
        rows.append(head.ring(t, out) * [1, 0, 1] + np.array([0, 1, 0]) * (head.ring(t, 0)[:, 1] + (up if up < 0.02 else tall * up))[:, None])
    ring = np.concatenate(rows)
    half = grid(6, sides, True)
    rest = [tuple(i + 5 * sides for i in tri) for tri in grid(4, sides, True)]
    faces = outwards(ring, half, [0, head.low, head.middle])
    inside = outwards(ring, rest, [0, head.low, head.middle])
    # The top edge faces up, and the inside faces the head.
    faces += [tri[::-1] for tri in inside]
    parts.append((ring, faces, plain(gold, 0.85)))
    gems = [(0.80, 0.04, 0.08), (0.06, 0.25, 0.80), (0.05, 0.60, 0.28)]
    for k in range(peaks):
        a = (k + 0.0) / peaks * 2 * np.pi
        peak = head.ring(np.array([a]), 0.025)[0]
        parts.append((*ball(peak + [0, 0.034 + 0.050 + 0.004, 0], 0.0078, 7, 12), plain(gold, 0.85)))
        parts.append((*ball(head.ring(np.array([a]), 0.0235)[0] + [0, 0.026, 0], 0.0088, 7, 12), plain(gems[k % 3], 0.9)))
    return parts


HATS = {'party': party, 'propeller': propeller, 'chef': chef, 'shark': shark, 'viking': viking, 'crown': crown}
