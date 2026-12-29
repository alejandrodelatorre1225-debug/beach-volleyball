"""Builds the player models: body shape, outfit, hair, painted texture and bone weights.

    pip install numpy scipy pillow bpy
    python build_players.py <makehuman checkout> <output folder> [player ...]

Body shapes start from the MakeHuman base mesh and shape targets, which are CC0
(https://github.com/makehumancommunity/makehuman, LICENSE.ASSETS.md). Outfits, hair and
textures are made here. Each player becomes <Id>-model.bytes and <Id>-texture.bytes (a PNG).
"""
import io, json, struct, sys
from collections import defaultdict
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage, sparse
from scipy.interpolate import LinearNDInterpolator
from scipy.spatial import cKDTree

from players import PLAYERS

BONES = ['Pelvis', 'Spine', 'Chest', 'Neck', 'Head',
         'ClavicleL', 'UpperArmL', 'ForearmL', 'HandL', 'FingersL',
         'ClavicleR', 'UpperArmR', 'ForearmR', 'HandR', 'FingersR',
         'ThighL', 'ShinL', 'FootL', 'ThighR', 'ShinR', 'FootR',
         # The top of the arm and the end of the forearm turn on their own, so arms twist like real ones. Then the fingertips.
         'ShoulderL', 'WristL', 'TipsL', 'ShoulderR', 'WristR', 'TipsR', 'ThumbL', 'ThumbR',
         # Fingers and Tips are the middle finger. The others bend at their own knuckles.
         'IndexL', 'IndexTipL', 'RingL', 'RingTipL', 'PinkyL', 'PinkyTipL', 'IndexR', 'IndexTipR', 'RingR', 'RingTipR', 'PinkyR', 'PinkyTipR',
         'EyeL', 'EyeR']
JOINTS = {'Clavicle': 'clavicle', 'UpperArm': 'upperarm01', 'Forearm': 'lowerarm01', 'Hand': 'wrist', 'Fingers': 'finger3-1',
          'Thigh': 'upperleg01', 'Shin': 'lowerleg01', 'Foot': 'foot', 'Shoulder': 'upperarm01', 'Wrist': 'lowerarm01', 'Tips': 'finger3-2', 'Thumb': 'finger1-2',
          'Index': 'finger2-1', 'IndexTip': 'finger2-2', 'Ring': 'finger4-1', 'RingTip': 'finger4-2', 'Pinky': 'finger5-1', 'PinkyTip': 'finger5-2'}
TRIANGLES = 46000
SIZE = 2048  # Width and height of the texture. See arrange_skin for what goes where.

# What faces and arms can do, as amounts of MakeHuman's expression shapes. The same order as Core/Expression.cs.
# The game mixes these while it runs.
BOTH = lambda name, amount: {name.replace('*', side): amount for side in ('left', 'right')}
MOVES = [
    {**BOTH('eye-*-closure', 1.0)},                                                                             # blink
    {**BOTH('eye-*-opened-up', 1.0), **BOTH('eyebrows-*-up', 0.35)},                                            # wide eyes
    {**BOTH('eyebrows-*-up', 0.9), **BOTH('eyebrows-*-inner-up', 0.4), **BOTH('eyebrows-*-extern-up', 0.3)},    # brows up
    {**BOTH('eyebrows-*-down', 1.0), **BOTH('eye-*-slit', 0.45), 'nose-compression': 0.6},                      # brows down
    {'mouth-corner-puller': 0.95, **BOTH('eye-*-slit', 0.5), 'mouth-upward-retraction': 0.35},                         # smile
    {'mouth-open': 1.0},                                                                                        # open mouth
    {'mouth-retraction': 0.7, 'mouth-upward-retraction': 0.75, 'mouth-parling': 0.6, **BOTH('nose-*-elevation', 0.5)},  # gritted teeth
    {'mouth-depression': 0.9, **BOTH('eyebrows-*-inner-up', 0.9)},                                              # frown
    {'l-upperarm-muscle-incr': 0.9, 'l-upperarm-shoulder-muscle-incr': 0.3},                                    # left arm flexed
    {'r-upperarm-muscle-incr': 0.9, 'r-upperarm-shoulder-muscle-incr': 0.3},
]


# ---------------------------------------------------------------- MakeHuman data

class Base:
    def __init__(self, folder):
        self.data = Path(folder) / 'makehuman' / 'data'
        points, uvs, self.groups, group = [], [], defaultdict(list), None
        for line in open(self.data / '3dobjs' / 'base.obj'):
            p = line.split()
            if not p:
                continue
            if p[0] == 'v':
                points.append([float(x) for x in p[1:4]])
            elif p[0] == 'vt':
                uvs.append([float(x) for x in p[1:3]])
            elif p[0] == 'g':
                group = p[1]
            elif p[0] == 'f':
                self.groups[group].append([[int(x) - 1 for x in c.split('/')[:2]] for c in p[1:]])
        self.points, self.uvs = np.array(points), np.array(uvs)
        self.plain = len(points)
        rig = json.load(open(self.data / 'rigs' / 'default.mhskel'))
        self.joints, self.rig = rig['joints'], rig['bones']
        self.weights = self.simple_weights()
        self.subdivide()
        self.round_fingertips()
        self.moves = np.zeros((len(self.points), len(MOVES) * 3))

    def round_fingertips(self):
        """MakeHuman's fingers end in a flat cut. This pushes the middle of each cut out into a dome."""
        skin = np.unique([c[0] for f in self.groups['body'] for c in f])
        p = self.points[skin]
        for side in 'LR':
            for finger in range(1, 6):
                start, end = (self.points[self.joints[f'finger{finger}-3.{side}____{k}']].mean(0) for k in ('head', 'tail'))
                way = (end - start) / np.linalg.norm(end - start)
                along = (p - end) @ way
                out = p - end - along[:, None] * way
                last = (along > -0.12) & (along < 0.1) & (np.linalg.norm(out, axis=1) < 0.2)
                # The joint isn't exactly in the middle of the finger.
                out = out - out[last].mean(0)
                wide = np.linalg.norm(out, axis=1)
                dome = np.sqrt(np.clip(1 - (wide / wide[last].max()) ** 2, 0, 1)) * step(-0.09, -0.01, along - along[last].max())
                self.points[skin[last]] += (dome[:, None] * 0.055 * way)[last]

    def target(self, name):
        out = np.zeros((self.plain, 3))
        for line in open(self.data / 'targets' / (name + '.target')):
            p = line.split()
            if len(p) == 4 and p[0] != '#':
                out[int(p[0])] = [float(x) for x in p[1:]]
        return self.finer @ out

    def prepare_moves(self, races, size):
        """Works out how far each point goes for each of MOVES, on a face of these races and a body of this size."""
        out = np.zeros((len(self.points), len(MOVES), 3))
        for i, move in enumerate(MOVES):
            for name, amount in move.items():
                if 'arm' in name:
                    out[:, i] += amount * self.target('armslegs/' + name)
                    continue
                for race, share in races.items():
                    out[:, i] += amount * share * self.target(f'expression/units/{race}/{name}')
        self.moves = out.reshape(len(out), -1) * size

    def subdivide(self):
        """Rounds the mesh off: every face becomes four, on a smooth surface (Catmull-Clark). The first points keep their numbers."""
        names = [(g, i) for g, faces in self.groups.items() for i in range(len(faces))]
        faces = np.array([[c[0] for c in self.groups[g][i]] for g, i in names])
        corners = np.array([[c[1] for c in self.groups[g][i]] for g, i in names])
        n, m = len(self.points), len(faces)
        a, b = faces.ravel(), np.roll(faces, -1, 1).ravel()
        edges, which = np.unique(np.sort(np.stack([a, b], 1), 1), axis=0, return_inverse=True)
        which = which.ravel()
        e, of = len(edges), np.repeat(np.arange(m), 4)
        one = np.ones
        face = sparse.csr_matrix((one(4 * m) / 4, (of, a)), shape=(m, n))
        ends = sparse.csr_matrix((one(2 * e) / 2, (np.repeat(np.arange(e), 2), edges.ravel())), shape=(e, n))
        sides = np.bincount(which, minlength=e)
        beside = sparse.diags(1 / sides) @ sparse.csr_matrix((one(4 * m), (which, of)), shape=(e, m)) @ face
        inside = (sides == 2).astype(float)
        edge = sparse.diags(1 - inside / 2) @ ends + sparse.diags(inside / 2) @ beside
        # Points in the middle of the surface, points on an open edge, and points no face uses.
        count = np.bincount(a, minlength=n)
        open_edge = np.where(sides == 1)[0]
        on_edge = np.bincount(edges[open_edge].ravel(), minlength=n)
        middle, rim = (count > 0) & (on_edge == 0), on_edge == 2
        per = lambda x: 1 / np.maximum(x, 1)
        around = sparse.diags(per(count)) @ sparse.csr_matrix((one(4 * m), (a, of)), shape=(n, m)) @ face
        touching = sparse.csr_matrix((one(2 * e), (edges.ravel(), np.repeat(np.arange(e), 2))), shape=(n, e))
        along = sparse.diags(per(np.asarray(touching.sum(1)).ravel())) @ touching @ ends
        q = per(count)
        inner = sparse.diags(q) @ around + sparse.diags(2 * q) @ along + sparse.diags(1 - 3 * q)
        rims = sparse.csr_matrix((one(2 * len(open_edge)), (edges[open_edge].ravel(), np.repeat(open_edge, 2))), shape=(n, e)) @ ends
        outer = sparse.diags(one(n) / 2) + rims / 4
        still = ~(middle | rim)
        points = sparse.diags(middle.astype(float)) @ inner + sparse.diags(rim.astype(float)) @ outer + sparse.diags(still.astype(float))
        self.finer = sparse.vstack([points, edge, face]).tocsr()
        self.points, self.weights = self.finer @ self.points, self.finer @ self.weights
        # Blend the bones over a wider area, so elbows, shoulders and knees bend in a curve. Hands and faces stay exact.
        total = n + e + m
        corner = np.stack([faces.ravel(), which + n, np.repeat(np.arange(m) + n + e, 4)], 1)
        links = np.concatenate([corner[:, [0, 1]], corner[:, [1, 2]]])
        links = np.concatenate([links, links[:, ::-1]])
        beside = sparse.csr_matrix((one(len(links)), (links[:, 0], links[:, 1])), shape=(total, total))
        beside = sparse.diags(per(np.asarray(beside.sum(1)).ravel())) @ beside
        x, y = np.abs(self.points[:, 0]), self.points[:, 1]
        soft = (step(4.5, 3.9, x) * step(6.0, 5.5, y) * step(-7.0, -6.4, y))[:, None] * (np.asarray(beside.sum(1)) > 0)
        for _ in range(14):
            self.weights = self.weights + (beside @ self.weights - self.weights) * 0.6 * soft

        # Texture positions are split along seams, so they are halved on their own.
        ua, ub = corners.ravel(), np.roll(corners, -1, 1).ravel()
        pairs, half = np.unique(np.sort(np.stack([ua, ub], 1), 1), axis=0, return_inverse=True)
        k = len(self.uvs)
        self.uvs = np.concatenate([self.uvs, self.uvs[pairs].mean(1), self.uvs[corners].mean(1)])
        which, half = which.reshape(m, 4) + n, half.reshape(m, 4) + k
        new = defaultdict(list)
        for f, (g, _) in enumerate(names):
            for i in range(4):
                j = (i + 3) % 4
                new[g].append([[faces[f, i], corners[f, i]], [which[f, i], half[f, i]], [n + e + f, k + len(pairs) + f], [which[f, j], half[f, j]]])
        self.groups = new

    def simple_weights(self):
        """Folds MakeHuman's 163 bones into the few the game animates."""
        def simple(name):
            while True:
                stem, side = (name[:-2], name[-1]) if name[-2:] in ('.L', '.R') else (name, '')
                for start, bone in [('finger1-1', 'Hand'), ('finger1', 'Thumb'), ('finger2-1', 'Index'), ('finger2', 'IndexTip'), ('finger3-1', 'Fingers'),
                                    ('finger3', 'Tips'), ('finger4-1', 'Ring'), ('finger4', 'RingTip'), ('finger5-1', 'Pinky'), ('finger5', 'PinkyTip'), ('upperarm01', 'Shoulder'), ('lowerarm02', 'Wrist'), ('metacarpal', 'Hand'),
                                    ('wrist', 'Hand'), ('lowerarm', 'Forearm'), ('upperarm', 'UpperArm'),
                                    ('shoulder', 'Clavicle'), ('clavicle', 'Clavicle'), ('foot', 'Foot'),
                                    ('lowerleg', 'Shin'), ('upperleg', 'Thigh')]:
                    if stem.startswith(start):
                        return bone + side
                fixed = {'root': 'Pelvis', 'pelvis': 'Pelvis', 'spine05': 'Pelvis', 'spine04': 'Spine',
                         'spine03': 'Spine', 'spine02': 'Chest', 'spine01': 'Chest', 'neck01': 'Neck',
                         'neck02': 'Neck', 'neck03': 'Neck', 'head': 'Head'}
                if stem in fixed:
                    return fixed[stem]
                name = self.rig[name]['parent']

        out = np.zeros((len(self.points), len(BONES)))
        for name, pairs in json.load(open(self.data / 'rigs' / 'default_weights.mhw'))['weights'].items():
            for index, weight in pairs:
                out[int(index), BONES.index(simple(name))] += weight
        return out / np.maximum(out.sum(1, keepdims=True), 1e-6)


def shape(base, look):
    """Mixes MakeHuman's shape targets into one body."""
    sex = look['sex']
    points = base.points.copy()
    def mix(value, low, middle, high):
        return {low: max(0, 1 - 2 * value), high: max(0, 2 * value - 1), middle: 1 - abs(2 * value - 1)}
    muscle = mix(look['muscle'], 'minmuscle', 'averagemuscle', 'maxmuscle')
    weight = mix(look['weight'], 'minweight', 'averageweight', 'maxweight')
    tall = look.get('tall', 0)
    for race, amount in look['face'].items():
        points += amount * base.target(f'macrodetails/{race}-{sex}-young')
    for m, a in muscle.items():
        for w, b in weight.items():
            if a * b < 0.001:
                continue
            points += a * b * base.target(f'macrodetails/universal-{sex}-young-{m}-{w}')
            points += a * b * 0.7 * base.target(f'macrodetails/proportions/{sex}-young-{m}-{w}-idealproportions')
            points += a * b * tall * base.target(f'macrodetails/height/{sex}-young-{m}-{w}-maxheight')
    for name, amount in look.get('details', {}).items():
        points += amount * base.target(name)
    return points


def define_muscle(base, points, amount, size):
    """Makes the dips between muscles on the arms and legs deeper, by moving away from a smoothed copy of the body."""
    faces = np.array([[c[0] for c in f] for f in base.groups['body']])
    links = np.concatenate([faces[:, [i, (i + 1) % 4]] for i in range(4)])
    links = np.concatenate([links, links[:, ::-1]])
    m = sparse.csr_matrix((np.ones(len(links)), (links[:, 0], links[:, 1])), shape=(len(points),) * 2)
    count = np.asarray(m.sum(1)).ravel()
    m = sparse.diags(1 / np.maximum(count, 1)) @ m
    fine, broad = points, points
    for i in range(70):
        broad = broad + (m @ broad - broad) * 0.6
        if i == 3:
            fine = broad
    x, y = np.abs(base.points[:, 0]), base.points[:, 1]
    where = (step(2.0, 2.5, x) * step(4.65, 4.35, x) + step(-1.5, -2.5, y) * step(-7.2, -6.6, y)) * (count > 0)
    # Joints would look swollen, so they stay as they are.
    where = where * (1 - 0.8 * np.exp(-((x - 3.2) / 0.22) ** 2) * (y > 2))
    detail = fine - broad
    far = np.linalg.norm(detail, axis=1, keepdims=True) * size
    detail = detail * np.minimum(1, 0.009 / np.maximum(far, 1e-9))
    return points + detail * (amount * where)[:, None]


# ---------------------------------------------------------------- Mesh pieces

class Piece:
    """Triangles with a value of every kind at each point. `base` is the point on the plain base body."""
    KEYS = ['p', 'base', 'uv', 'w', 'masks', 'moves']

    def __init__(self, tris, **values):
        self.tris = np.asarray(tris, int).reshape(-1, 3)
        for k in self.KEYS:
            setattr(self, k, np.asarray(values[k], float))

    def pick(self, keep):
        tris = self.tris[keep]
        used, back = np.unique(tris, return_inverse=True)
        return Piece(back.reshape(-1, 3), **{k: getattr(self, k)[used] for k in self.KEYS})

    def clip(self, field):
        """Keeps the part where field > 0, cutting triangles on the exact line."""
        field = np.where(np.abs(field) < 1e-6, 1e-6, field)
        values = {k: list(getattr(self, k)) for k in self.KEYS}
        cuts, out = {}, []
        def cut(a, b):
            key = (min(a, b), max(a, b))
            if key not in cuts:
                a, b = key
                t = field[a] / (field[a] - field[b])
                for k in self.KEYS:
                    values[k].append(values[k][a] * (1 - t) + values[k][b] * t)
                cuts[key] = len(values['p']) - 1
            return cuts[key]
        for tri in self.tris:
            inside = [field[i] > 0 for i in tri]
            if all(inside):
                out.append(tuple(tri))
            elif any(inside):
                if sum(inside) == 1:
                    s = inside.index(True)
                    a, b, c = np.roll(tri, -s)
                    out.append((a, cut(a, b), cut(a, c)))
                else:
                    s = inside.index(False)
                    a, b, c = np.roll(tri, -s)
                    ab, ac = cut(a, b), cut(a, c)
                    out += [(ab, b, c), (ab, c, ac)]
        for k in self.KEYS:
            values[k] = np.array(values[k])
        return Piece(out, **values).pick(slice(None))

    def normals(self, p=None):
        p = self.p if p is None else p
        a, b, c = (p[self.tris[:, i]] for i in range(3))
        n = np.cross(b - a, c - a)
        out = np.zeros_like(p)
        for i in range(3):
            np.add.at(out, self.tris[:, i], n)
        # Points that were split for the texture share a normal, so no seam shows.
        _, same = np.unique(np.round(p, 5), axis=0, return_inverse=True)
        same = same.ravel()
        total = np.zeros((same.max() + 1, 3))
        np.add.at(total, same, out)
        out = total[same]
        return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)

    def smooth(self, rounds, amount=0.5, hem=True):
        n = len(self.p)
        t = self.tris
        i = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
        i = np.concatenate([i, i[:, ::-1]])
        m = sparse.csr_matrix((np.ones(len(i)), (i[:, 0], i[:, 1])), shape=(n, n))
        m.data[:] = 1
        m = sparse.diags(1 / np.maximum(np.asarray(m.sum(1)).ravel(), 1)) @ m
        # Open edges are smoothed along the edge only, which keeps hems straight.
        rim = np.array(self.rim())
        ids = np.unique(rim) if len(rim) else np.zeros(0, int)
        for _ in range(rounds):
            old = self.p
            self.p = old + (m @ old - old) * amount
            if hem:
                total, count = np.zeros_like(old), np.zeros((n, 1))
                for a, b in ((0, 1), (1, 0)):
                    np.add.at(total, rim[:, a], old[rim[:, b]])
                    np.add.at(count, rim[:, a], 1)
                self.p[ids] = old[ids] + (total[ids] / count[ids] - old[ids]) * amount

    def split(self):
        """One level of subdivision: every triangle becomes four."""
        values = {k: list(getattr(self, k)) for k in self.KEYS}
        mids, out = {}, []
        def mid(a, b):
            key = (min(a, b), max(a, b))
            if key not in mids:
                for k in self.KEYS:
                    values[k].append((values[k][a] + values[k][b]) / 2)
                mids[key] = len(values['p']) - 1
            return mids[key]
        for a, b, c in self.tris:
            ab, bc, ca = mid(a, b), mid(b, c), mid(c, a)
            out += [(a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca)]
        return Piece(out, **{k: np.array(x) for k, x in values.items()})

    def rim(self):
        count = defaultdict(int)
        for a, b, c in self.tris:
            for e in ((a, b), (b, c), (c, a)):
                count[e] += 1
        return [e for e in count if (e[1], e[0]) not in count]

    def hem(self, depth):
        """Folds the open edges inward and lines the cloth near them, so it looks thick instead of like paper."""
        rim, n, count = self.rim(), self.normals(), len(self.p)
        edge = np.unique(np.array(rim))
        far, _ = cKDTree(self.p[edge]).query(self.p)
        # Sleeves are narrow, so only their very end is lined.
        lined = self.tris[(far[self.tris] < np.where(np.abs(self.base[self.tris][:, :, 0]) > 1.9, 0.015, 0.10)).all(1)]
        inner = np.unique(np.concatenate([edge, lined.ravel()]))
        # The fold has its own copy of the edge, so the outside keeps its own shading.
        to_edge, to_inner = np.zeros(count, int), np.zeros(count, int)
        to_edge[edge] = count + np.arange(len(edge))
        to_inner[inner] = count + len(edge) + np.arange(len(inner))
        for k in self.KEYS:
            x = getattr(self, k)
            setattr(self, k, np.concatenate([x, x[edge], x[inner] - n[inner] * depth if k == 'p' else x[inner]]))
        fold = [t for a, b in rim for t in ((to_edge[b], to_edge[a], to_inner[a]), (to_edge[b], to_inner[a], to_inner[b]))]
        # The inside shares its texture with the outside. It comes first, so the outside is painted over it.
        self.tris = np.concatenate([to_inner[lined[:, ::-1]].reshape(-1, 3), np.array(fold), self.tris])


def from_group(base, points, group, masks):
    """One group of the MakeHuman mesh as triangles, split where its texture is split."""
    index, tris = {}, []
    for face in base.groups[group]:
        ids = [index.setdefault((a, t), len(index)) for a, t in face]
        tris += [(ids[0], ids[1], ids[2]), (ids[0], ids[2], ids[3])]
    v = np.array([k[0] for k in index])
    t = np.array([k[1] for k in index])
    return Piece(tris, p=points[v], base=base.points[v], uv=base.uvs[t], w=base.weights[v], masks=masks[v], moves=base.moves[v])


def welded(base, points, group, masks):
    index, tris = {}, []
    for face in base.groups[group]:
        ids = [index.setdefault(a, len(index)) for a, _ in face]
        tris += [(ids[0], ids[1], ids[2]), (ids[0], ids[2], ids[3])]
    v = np.array(list(index))
    return Piece(tris, p=points[v], base=base.points[v], uv=np.zeros((len(v), 2)), w=base.weights[v], masks=masks[v], moves=base.moves[v])


def loose(p, tris, bone, masks):
    """A solid part that rides on one bone."""
    p = np.asarray(p, float)
    w = np.zeros((len(p), len(BONES)))
    w[:, BONES.index(bone)] = 1
    return Piece(tris, p=p, base=np.zeros_like(p) - 99, uv=np.zeros((len(p), 2)), w=w, masks=np.zeros((len(p), masks)), moves=np.zeros((len(p), len(MOVES) * 3)))


def grid(rows, columns, close=False):
    tris = []
    for r in range(rows - 1):
        for c in range(columns if close else columns - 1):
            a, b = r * columns + c, r * columns + (c + 1) % columns
            d, e = a + columns, b + columns
            tris += [(a, b, e), (a, e, d)]
    return tris


def tube(path, radii, sides=10):
    path, rings = np.asarray(path, float), []
    for i, centre in enumerate(path):
        along = path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]
        along /= np.linalg.norm(along)
        x = np.cross(along, [0, 0, 1.0]) if abs(along[2]) < 0.9 else np.cross(along, [1.0, 0, 0])
        x /= np.linalg.norm(x)
        y = np.cross(along, x)
        a = np.arange(sides) / sides * 2 * np.pi
        rings.append(centre + radii[i] * (np.cos(a)[:, None] * x + np.sin(a)[:, None] * y))
    return np.concatenate(rings), grid(len(path), sides, True)


def step(low, high, x):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def noise(p, scale, seed=0):
    """Smooth 3D noise in -1..1."""
    p = np.asarray(p) * scale + seed * 17.3
    cell = np.floor(p).astype(np.int64)
    f = p - cell
    f = f * f * (3 - 2 * f)
    out = np.zeros(len(p))
    for i in range(8):
        d = np.array([i & 1, i >> 1 & 1, i >> 2 & 1])
        c = cell + d
        h = np.sin(c[:, 0] * 127.1 + c[:, 1] * 311.7 + c[:, 2] * 74.7) * 43758.5453
        out += (h - np.floor(h)) * np.prod(np.where(d, f, 1 - f), axis=1)
    return out * 2 - 1


# ---------------------------------------------------------------- Hair and outfit

def hairline(b, low=0.0):
    """Above 0 where hair grows. Works on the base body, so it fits every head."""
    x, y, z = np.abs(b[:, 0]), b[:, 1], b[:, 2]
    line = np.interp(z, [-0.9, -0.35, -0.05, 0.12, 0.30, 0.52, 0.62, 0.85, 1.15, 1.5],
                        [6.72, 6.80, 7.00, 7.42, 7.40, 7.10, 7.45, 7.78, 7.98, 8.02])
    ear = step(0.0, 0.10, 0.36 - np.hypot((y - 7.17) * 0.95, z - 0.27)) * step(0.70, 0.76, x)
    return (y - line) + low - 3 * ear


def mouth(b):
    """Two amounts: how much of a spot is inside the mouth, and how close it is to a corner of the lips."""
    x, y, z = np.abs(b[:, 0]), b[:, 1], b[:, 2]
    here = (x < 0.36) & (y > 6.5) & (y < 6.95)
    inside = here * step(0.02, -0.02, z - (1.43 - 0.9 * np.maximum(x - 0.2, 0) + 0.5 * np.maximum(0.2 - x, 0))) * (z > 0.9)
    # Farther back it widens into a hollow that ends under the tongue.
    deep = (x < np.interp(y, [6.25, 6.3, 6.4, 6.5], [0.13, 0.28, 0.35, 0.37])) & (y > 6.25) & (y < 7.0) & (z > 0.5) & (z < 1.25)
    inside = np.maximum(inside, deep)
    corner = here * (z > 0.9) * step(1.0, 0.55, np.hypot((x - 0.225) / 0.065, (y - 6.645) / 0.028))
    return inside, corner


def cap_line(b):
    return np.interp(b[:, 2], [-0.7, 0.2, 1.2], [7.40, 7.50, 7.78])


def head_piece(body, field):
    scalp = body.pick((body.base[body.tris][:, :, 1] > 6.3).all(1))
    # Weld the texture seams so the cap of hair is one surface.
    _, first, back = np.unique(np.round(scalp.p, 5), axis=0, return_index=True, return_inverse=True)
    values = {k: getattr(scalp, k)[first] for k in Piece.KEYS}
    tris = back.ravel()[scalp.tris]
    scalp = Piece(tris[(tris[:, 0] != tris[:, 1]) & (tris[:, 1] != tris[:, 2]) & (tris[:, 0] != tris[:, 2])], **values)
    return scalp.clip(field(scalp.base))


def around_head(body, line, half):
    """Fits a smooth ring to the head at a height. Returns the points at some angles, a distance out from the skin, and the middle's z."""
    near = (body.base[:, 1] > 7.2) & (np.abs(body.base[:, 1] - line(body.base)) < half)
    ring = body.p[near]
    middle = body.p[body.base[:, 1] > 6.9][:, 2].mean()
    turn = np.arctan2(ring[:, 0], ring[:, 2] - middle)
    waves = lambda t, most: np.stack([f(k * t) for k in range(5) for f in ((np.cos, np.sin) if k else (np.cos,))][:most], 1)
    fit = lambda values, most: np.linalg.lstsq(waves(turn, most), values, rcond=None)[0]
    wide, tall = fit(np.hypot(ring[:, 0], ring[:, 2] - middle), 9), fit(ring[:, 1], 3)

    def at(t, out=0.0):
        far = waves(t, 9) @ wide + out
        return np.stack([np.sin(t) * far, waves(t, 3) @ tall, middle + np.cos(t) * far], 1)
    return at, middle


def outwards(points, tris, middle):
    """Turns every triangle so that it faces away from a point."""
    q = points[np.array(tris)]
    n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
    return [t[::-1] for t in tris] if (n * (q.mean(1) - middle)).sum() < 0 else list(tris)


def make_hair(body, look, scale):
    """Returns (kind, piece) pairs. Lengths are metres before the body is scaled to its real height."""
    style, pieces = look['hair'], []
    m = body.masks.shape[1]
    head = body.p[body.base[:, 1] > 6.9]
    centre = np.array([0, (head[:, 1].min() + head[:, 1].max()) / 2 + 0.01, head[:, 2].mean()])
    top, back = head[:, 1].max(), head[:, 2].min()
    if style != 'buzz':
        cap = head_piece(body, lambda b: np.minimum(hairline(b), cap_line(b) - b[:, 1] + 0.05) if look.get('cap') else hairline(b))
        if style == 'mohawk':
            # Only a strip down the middle. The sides are shaved.
            cap = cap.clip(0.34 - np.abs(cap.base[:, 0]))
        depth = np.clip(hairline(cap.base) / 0.55, 0, 1) ** 0.6
        if style == 'mohawk':
            depth = np.minimum(depth, np.clip((0.34 - np.abs(cap.base[:, 0])) / 0.20, 0, 1) ** 0.6)
        n = cap.normals()
        up = step(7.6, 8.3, cap.base[:, 1])
        front = step(0.3, 1.2, cap.base[:, 2]) * up
        thick = {'curly': 0.030 + 0.012 * up, 'short': 0.008 + 0.013 * up, 'swept': 0.007 + 0.020 * up + 0.014 * front,
                 'tied': 0.007 + 0.004 * up,
                 'afro': 0.066 + 0.018 * up, 'mohawk': 0.016 + 0.034 * up}[style]
        bumps = {'curly': 0.008 * noise(cap.p, 55) + 0.005 * noise(cap.p, 110, 2),
                 'short': 0.0035 * noise(cap.p * [1, .5, .5], 130) + 0.003 * noise(cap.p, 45, 1),
                 'swept': 0.005 * noise(cap.p * [1, .25, .25], 120) + 0.004 * noise(cap.p, 35, 1),
                 'tied': 0.0012 * noise(cap.p * [1, .2, .2], 160),
                 'afro': 0.007 * noise(cap.p, 60) + 0.005 * noise(cap.p, 120, 2),
                 'mohawk': 0.003 * noise(cap.p * [1, .5, 1], 150)}[style]
        # The edge of the hair goes just under the skin, so it never hovers over the head.
        cap.p = cap.p + n * ((thick + bumps) * depth * look.get('flat', 1) + 0.0015 - 0.0045 * step(0.18, 0.0, depth))[:, None]
        if style == 'swept':
            cap.p[:, 1] += 0.012 * front
            cap.p[:, 2] -= 0.010 * up * depth
        pieces.append(('hair', cap))
    if style == 'tied':
        root = np.array([0, top - 0.055, back + 0.012])
        if look.get('bun'):
            a = np.linspace(0, np.pi, 9)
            ball = [root + [0, 0.022, -0.012] + 0.036 * np.array([np.sin(i) * np.cos(j), np.cos(i), np.sin(i) * np.sin(j)])
                    for i in a for j in np.arange(14) / 14 * 2 * np.pi]
            ball = np.array(ball)
            c = root + [0, 0.022, -0.012]
            ball = c + (ball - c) * (1 + 0.13 * noise(ball, 70))[:, None]
            pieces.append(('hair', loose(ball, grid(9, 14, True), 'Head', m)))
        else:
            t = np.linspace(0, 1, 12)
            path = np.stack([0.012 * np.sin(t * 5), root[1] + 0.02 * np.sin(t * np.pi) - 0.26 * t ** 1.5,
                             root[2] - 0.075 * np.sin(np.clip(t * 1.4, 0, 1) * np.pi / 2) - 0.015 * t], 1)
            p, tris = tube(path, 0.031 * np.interp(t, [0, .12, .45, .85, 1], [.5, .9, 1, .6, .05]), 12)
            p = p + 0.0035 * noise(p * [1, .1, 1], 200)[:, None]
            pieces.append(('hair', loose(p, tris, 'Head', m)))
        ring, tris = tube([root + [0, 0.006, 0.010], root + [0, 0.012, -0.006]], [0.021, 0.021], 12)
        pieces.append(('band', loose(ring, tris, 'Head', m)))
    if look.get('headband'):
        # It sits on the skin at the forehead, and on top of the hair everywhere else. Big hair swallows it at the sides.
        rim, middle = around_head(body, lambda b: 7.80 + 0.10 * (b[:, 2] - 0.3), 0.2)
        t = np.arange(48) / 48 * 2 * np.pi
        # Angles are taken from the middle of the skull, so the ring is even all the way round.
        ring = rim(t)
        middle = (ring[:, 2].min() + ring[:, 2].max()) / 2
        line = np.interp(np.cos(t), np.cos(t[24::-1]), ring[24::-1, 1])
        under = [body.p[(body.base[:, 1] > 7.0) & (np.abs(body.base[:, 0]) < 0.78)]]
        if style in ('short', 'swept', 'tied'):
            under.append(pieces[0][1].p)

        def surface(up):
            """How far the head and hair reach at a height, all the way round."""
            reach = []
            for p in under:
                turn = np.arctan2(p[:, 0], p[:, 2] - middle)
                far = np.hypot(p[:, 0], p[:, 2] - middle)
                places = np.concatenate([np.stack([(turn + a) * 0.1, p[:, 1]], 1) for a in (-2 * np.pi, 0, 2 * np.pi)])
                reach.append(LinearNDInterpolator(places, np.tile(far, 3))(np.stack([t * 0.1, line + up], 1)))
            far = np.nanmax(reach, 0)
            # Cloth is stretched, so it bridges dips instead of following them.
            return np.maximum(far, ndimage.gaussian_filter1d(far, 2, mode='wrap'))

        rows = []
        for deep, up, at in ((-0.004, -0.0125, -0.0125), (0.0015, -0.0135, -0.0125), (0.0045, -0.010, -0.010), (0.0055, 0, 0),
                             (0.0045, 0.010, 0.010), (0.0015, 0.0135, 0.0125), (-0.004, 0.0125, 0.0125)):
            far = surface(at) + deep
            rows.append(np.stack([np.sin(t) * far, line + up, middle + np.cos(t) * far], 1))
        ring = np.concatenate(rows)
        band = loose(ring, outwards(ring, grid(7, 48, True), [0, rows[3][:, 1].mean(), middle]), 'Head', m)
        pieces.append(('band', band))
    if look.get('cap'):
        # The rim follows the head, and the crown rises from it in a round curve.
        gap = look.get('cap_gap', 0.016)
        skin, middle = around_head(body, cap_line, 0.3)
        rim = lambda t, out=0.0: skin(t, gap + out)
        t = np.arange(64) / 64 * 2 * np.pi
        low, inner = rim(t), rim(t, -0.012)
        crown = top + gap + 0.004
        rows = [inner + [0, 0.004, 0]]
        for up in np.sin(np.linspace(0, 1, 17) * np.pi / 2):
            in_by = max(1 - up ** 2.2, 0) ** (1 / 2.1)
            rows.append(np.stack([low[:, 0] * in_by, low[:, 1] + (crown - low[:, 1]) * up, middle + (low[:, 2] - middle) * in_by], 1))
        dome = np.concatenate(rows)
        tris = outwards(dome, grid(18, 64, True), [0, low[:, 1].mean(), middle])
        pieces.append(('cap', loose(dome, tris, 'Head', m)))

        face = -1 if look['cap'] == 'back' else 1
        a = np.linspace(-1.12, 1.12, 15)
        start = rim(a if face > 0 else np.pi - a, -0.004)
        reach = 0.090 * np.cos(a / 1.12 * np.pi / 2 * 0.995) ** 0.8
        rows = []
        for lift in (0.004, -0.001):
            for r in np.linspace(0, 1, 5):
                rows.append(start + np.stack([0 * a, lift + 0.004 - (0.016 * r * r + 0.018 * r * np.sin(a) ** 2) * (reach / 0.090), face * reach * r], 1))
        brim = np.concatenate(rows)
        tris = grid(5, 15)
        q = brim[np.array(tris)]
        if np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])[:, 1].sum() < 0:
            tris = [i[::-1] for i in tris]
        under = [tuple(i + 75 for i in t[::-1]) for t in tris]
        edge = []
        for c in range(14):
            edge += [(60 + c, 61 + c, 136 + c), (60 + c, 136 + c, 135 + c)]
        q = brim[np.array(edge)]
        if np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])[:, 2].sum() * face < 0:
            edge = [i[::-1] for i in edge]
        # Apart, so the underside can be in shade while the top is in the sun.
        for side in (tris, under + edge):
            used, ids = np.unique(np.array(side), return_inverse=True)
            pieces.append(('cap', loose(brim[used], ids.reshape(-1, 3), 'Head', m)))
    return pieces


def make_glasses(eyes, masks):
    """Wraparound sports sunglasses."""
    centre = eyes.mean(0)
    front = centre[2] + 0.031
    a = np.linspace(-1, 1, 25)
    rows = []
    for out in (0, -0.003):
        for r in np.linspace(-1, 1, 7):
            half = 0.017 + 0.004 * np.sin(np.abs(a) * np.pi) - 0.010 * np.exp(-(a / 0.12) ** 2) * (r < 0) - 0.007 * np.abs(a) ** 5
            x = 0.069 * np.sin(a * 1.15) / np.sin(1.15)
            rows.append(np.stack([x, centre[1] + 0.003 + half * r, front + out - 0.052 * np.abs(a) ** 2.6 - 0.003 * r ** 2], 1))
    lens = grid(7, 25)
    p = np.concatenate(rows)
    lens = loose(p, lens + [tuple(i + 175 for i in t[::-1]) for t in lens], 'Head', masks)
    pieces = [('lens', lens)]
    for side in (-1, 1):
        path = [[side * 0.066, centre[1] + 0.004, front - 0.044], [side * 0.078, centre[1] + 0.006, front - 0.070],
                [side * 0.083, centre[1] + 0.006, front - 0.095], [side * 0.082, centre[1] + 0.003, front - 0.125]]
        q, tris = tube(path, [0.0045, 0.004, 0.0035, 0.003], 6)
        pieces.append(('frame', loose(q, tris, 'Head', masks)))
    return pieces


# Where each sleeve ends: a joint of the base body, the way the arm runs from there, and how far along it.
SLEEVES = {'tank': None, 'tee': ([1.68, 5.25, 0.15], [0.636, -0.772, 0.0], 1.45), 'long': ([3.13, 3.49, 0.13], [0.52, -0.46, 0.72], 1.95)}


def along_arm(b, sleeve):
    joint, way, _ = sleeve
    return (np.abs(b[:, 0]) - joint[0]) * way[0] + (b[:, 1] - joint[1]) * way[1] + (b[:, 2] - joint[2]) * way[2]


def on_arm(b):
    """Above 0 on the arms of the base body, and below 0 on the chest and hips."""
    return np.where(b[:, 1] > 1.5, np.abs(b[:, 0]) - 1.45 - 0.3 * np.maximum(0, 4.0 - b[:, 1]), -1)


def make_outfit(base, points, masks, look):
    sleeve = SLEEVES[look.get('shirt', 'tank')]
    reach = 3.2 if sleeve is None else 4.3
    tights = welded(base, points, 'helper-tights', masks)
    b = tights.base
    woman = look['sex'] == 'female'
    # Shirt: a tank top. On the base body the waist is at y = 1.5 and the shoulder joint at |x| = 1.7.
    # The arms leave the body sideways, so |x| alone gives the arm openings.
    def shirt_field(b):
        x, y, z = np.abs(b[:, 0]), b[:, 1], b[:, 2]
        arm = np.interp(y, [3.3, 3.75, 4.0, 4.5, 5.2, 5.6], [1.9, 1.55, 1.34, 1.18, 1.20, 1.24]) - x
        if sleeve is not None:
            arm = np.where(on_arm(b) > 0, sleeve[2] - along_arm(b, sleeve), 1)
        depth = 0.42 + 0.50 * step(0.0, 0.5, z)
        neck = np.hypot(x / (0.66 + 0.14 * step(5.1, 5.7, y)), np.maximum(0, 5.66 - y) / depth) - 1
        body = np.minimum(y - (0.22 if not woman else 0.40), 6.0 - y)
        if sleeve is not None:
            body = np.where((x > 1.9) & (y > 1.5), 1, body)
            depth = 0.36 + 0.24 * step(0.0, 0.5, z)
            neck = np.hypot(x / (0.66 + 0.14 * step(5.1, 5.7, y)), np.maximum(0, 5.66 - y) / depth) - 1
        return np.minimum(np.minimum(arm, neck * 0.8), body)
    body = tights.pick((np.abs(b[tights.tris][:, :, 0]) < reach).all(1))
    shirt = body.clip(shirt_field(body.base))
    close = shirt.p.copy()
    shirt.smooth(30 if not woman and sleeve is None else 8, 0.5)
    # Straps and collars lie on the shoulders.
    shirt.p += (close - shirt.p) * (0.85 * step(4.7, 5.2, shirt.base[:, 1]))[:, None]
    drop = step(3.6, 0.0, shirt.base[:, 1])
    n = shirt.normals()
    out = 0.010 + (0.016 if not woman else 0.006) * drop - 0.005 * step(4.7, 5.3, shirt.base[:, 1])
    fold = 0.0045 * noise(shirt.p * [1, .22, 1], 22, 3) * drop
    shirt.p = shirt.p + n * (out + fold)[:, None]
    shirt.hem(0.007)

    length = look.get('shorts', -3.4)
    def shorts_field(b):
        return np.minimum(0.62 - b[:, 1], b[:, 1] - length)
    legs = tights.pick((np.abs(b[tights.tris][:, :, 0]) < 3.2).all(1))
    shorts = legs.clip(shorts_field(legs.base))
    shorts.smooth(15, 0.5)
    fall = step(-0.6, length, shorts.base[:, 1])
    n = shorts.normals()
    n[:, 1] *= 1 - fall
    fold = 0.007 * noise(shorts.p * [1, .16, 1], 20, 5) * fall
    shorts.p = shorts.p + n * (0.007 + (0.022 if not woman else 0.007) * fall + fold)[:, None]
    shorts.hem(0.008)

    # Skin that the outfit hides is removed, a little inside the edges.
    def hidden(b):
        shirt_in = shirt_field(b) - 0.11
        shorts_in = np.minimum(0.60 - b[:, 1], b[:, 1] - length - 0.35)
        near = np.abs(b[:, 0]) < reach
        out = np.where(near, np.maximum(shirt_in, shorts_in), -1)
        return np.maximum(out, b[:, 1] - cap_line(b) - 0.12) if look.get('cap') else out
    return shirt, shorts, hidden


# ---------------------------------------------------------------- Texture layout and paint

def wrap(p, centre, height):
    """Position of points around a vertical axis and along it, each 0..1."""
    a = np.arctan2(p[:, 0] - centre[0], p[:, 2] - centre[1]) / (2 * np.pi) + 0.5
    return a, np.clip((p[:, 1] - height[0]) / (height[1] - height[0]), 0, 1)


def lay_around(piece, centre, box, polar=False, upright=False):
    """Gives a piece a texture area by wrapping it round an axis, splitting points on the seam."""
    p = piece.p
    if polar:
        d = p - np.array([centre[0], polar, centre[1]])
        v = np.arccos(np.clip(-d[:, 1] / np.maximum(np.linalg.norm(d, axis=1), 1e-9), -1, 1)) / np.pi
        # Straight back is 0 and never 1, or points on that line would be taken for ones already past the seam.
        a = (np.arctan2(d[:, 0], d[:, 2]) / (2 * np.pi) + 0.5) % 1
    else:
        a, v = wrap(p, centre, (p[:, 1].min(), p[:, 1].max()))
        a = (a + 0.25) % 1  # Puts the seam at the side, away from the number on the back.
    corner = a[piece.tris]
    crosses = corner.max(1) - corner.min(1) > 0.5
    corner = np.where(crosses[:, None] & (corner < 0.5), corner + 1, corner)
    late = corner >= 1
    n = len(p)
    ids = piece.tris + late * n
    twice = {k: np.concatenate([getattr(piece, k)] * 2) for k in Piece.KEYS}
    uv = np.stack([np.concatenate([a, a + 1]) / 1.5, np.concatenate([v, v])], 1)
    if upright:
        uv = uv[:, ::-1]
    x0, y0, x1, y1 = box
    twice['uv'] = uv * [x1 - x0, y1 - y0] + [x0, y0]
    return Piece(ids, **twice).pick(slice(None))


def bend(x, *places):
    """Stretches some parts of 0..1 and squeezes others. Places are pairs of from and to."""
    return np.interp(x, [a for a, _ in places], [b for _, b in places])


def arrange_skin(piece):
    """
    MakeHuman's layout gives faces and arms few pixels, so they get areas of their own.

    Top half of the texture: hands, feet, legs and body on the left, with hair where the head was. The outfit is on the right.
    Bottom half: the head on the left, with most of the room for the face. On the right are both arms, with eyes and teeth above them.
    """
    u, v = piece.uv[:, 0], piece.uv[:, 1]
    at = lambda test: test[piece.tris].all(1)
    head, one, other = at((u > 0.635) & (v > 0.143) & (v < 0.83) & (piece.base[:, 1] > 5.4)), at((u < 0.2) & (v > 0.74)), at((u > 0.56) & (v > 0.74) & (u < 0.8))
    places = [
        np.stack([u * 0.5, 0.5 + v * 0.5], 1),
        np.stack([0.5 * bend(v, (0.145, 0.004), (0.35, 0.13), (0.49, 0.5), (0.63, 0.87), (0.825, 0.996)),
                  0.5 * bend(u, (0.635, 0.996), (0.77, 0.80), (0.97, 0.05), (1.0, 0.004))], 1),
        np.stack([0.503 + 0.244 * (v - 0.74) / 0.17, 0.004 + 0.388 * (0.2 - u) / 0.2], 1),
        np.stack([0.753 + 0.244 * (v - 0.74) / 0.17, 0.004 + 0.388 * (u - 0.56) / 0.2], 1),
    ]
    kind = np.where(head, 1, np.where(one, 2, np.where(other, 3, 0)))
    ids, back = np.unique(piece.tris + kind[:, None] * len(u), return_inverse=True)
    values = {k: getattr(piece, k)[ids % len(u)] for k in Piece.KEYS}
    values['uv'] = np.concatenate(places)[ids]
    return Piece(back.reshape(-1, 3), **values)


# The strip over the arms: one eye, which both share, then teeth, tongue and lashes.
EYE_BOX, TEETH_BOX, TONGUE_BOX, LASH_SPOT = (0.503, 0.403, 0.594, 0.494), (0.603, 0.403, 0.74, 0.494), (0.75, 0.403, 0.84, 0.494), (0.92, 0.45)


def add_face(base, points, masks):
    """Eyes, eyelashes, teeth and tongue, as (kind, piece) pairs. Also returns the middle of each eye."""
    pieces, centres = [], []
    into = lambda q, box: np.clip(q, 0, 1) * [box[2] - box[0], box[3] - box[1]] + box[:2]
    for s in 'lr':
        eye = welded(base, points, f'helper-{s}-eye', masks)
        low, high = eye.p.min(0), eye.p.max(0)
        half = (high[0] - low[0]) / 2
        centre = np.array([(low[0] + high[0]) / 2, (low[1] + high[1]) / 2, high[2] - half * 1.08])
        eye = eye.pick((eye.p[eye.tris][:, :, 2] > centre[2] - half * 0.35).any(1))
        eye.w[:] = np.eye(len(BONES))[BONES.index('Eye' + s.upper())]
        eye.moves[:] = 0
        q = (eye.p - centre) / half * [1 if s == 'l' else -1, 1, 1]
        # Seen from the front, squeezed a little toward the edge.
        r = np.maximum(np.hypot(q[:, 0], q[:, 1]), 1e-6)
        turn = np.arctan2(r, np.maximum(q[:, 2], -0.4))
        eye.uv = into(q[:, :2] / r[:, None] * (turn / 2.1)[:, None] * 0.5 + 0.5, EYE_BOX)
        eye.masks[:] = 0
        eye.masks[:, 0] = turn
        eye.base = np.concatenate([q[:, :2] / r[:, None], np.zeros((len(q), 1))], 1)
        centres.append(centre)
        pieces.append(('eye' + s, eye))
    for name, box in (('upper-teeth', (0.5, 1)), ('lower-teeth', (0, 0.5)), ('tongue', None)):
        x = welded(base, points, 'helper-' + name, masks)
        x.w[:] = np.eye(len(BONES))[BONES.index('Head')]
        low, high = x.p.min(0), x.p.max(0)
        q = (x.p - low) / (high - low)
        x.p[:, 2] -= 0.0085
        x.p[:, 1] -= 0.0045 if name == 'upper-teeth' else 0.003
        if box:
            # Wrapped round the front, so every tooth gets the same room.
            # The side toward the tongue is darker and has its own place.
            outward = x.p - [0, 0, low[2]]
            outward[:, 1] = 0
            behind = (x.normals()[x.tris] * outward[x.tris]).sum(2).mean(1) < 0
            ids, back = np.unique(x.tris + behind[:, None] * len(x.p), return_inverse=True)
            inner, ids = ids >= len(x.p), ids % len(x.p)
            x = Piece(back.reshape(-1, 3), **{k: getattr(x, k)[ids] for k in Piece.KEYS})
            q = q[ids]
            around = np.arctan2(q[:, 0] - 0.5, q[:, 2] * 1.6 + 0.05) / np.pi + 0.5
            x.uv = into(np.stack([np.where(inner, 0.72 + 0.27 * around, 0.68 * around), box[0] + 0.02 + 0.96 * q[:, 1] * (box[1] - box[0])], 1), TEETH_BOX)
            x.masks[:, 0], x.masks[:, 1] = around + inner * 2, q[:, 1] if box[0] else 1 - q[:, 1]
            pieces.append(('teeth', x))
        else:
            x.uv = into(q[:, [0, 2]], TONGUE_BOX)
            pieces.append(('tongue', x))
    for s, centre in zip('lr', centres):
        for lid, count, long in (('2', 26, 1.0), ('1', 15, 0.55)):
            strip = welded(base, points, f'helper-{s}-eyelashes-{lid}', masks)
            far = np.linalg.norm(strip.p - centre, axis=1)
            side = strip.p[:, 0] - centre[0]
            # Roots are the near edge of MakeHuman's strip of lashes and tips are the far one.
            cells = np.linspace(side.min(), side.max(), 9)
            cell = np.clip(np.digitize(side, cells) - 1, 0, 7)
            roots = [np.where(cell == c)[0][np.argmin(far[cell == c])] for c in range(8) if (cell == c).any()]
            tips = [np.where(cell == c)[0][np.argmax(far[cell == c])] for c in range(8) if (cell == c).any()]
            line = lambda ids, x: np.stack([np.interp(x, side[ids][np.argsort(side[ids])], strip.p[ids][np.argsort(side[ids])][:, k]) for k in range(3)], 1)
            t = np.linspace(cells[0] * 0.97, cells[-1] * 0.97, count) + 0.0004 * np.sin(np.arange(count) * 7.3)
            root, tip = line(roots, t), line(tips, t * 1.12)
            way = (tip - root) * long
            root = root - way * 0.05
            curl = np.array([0, 0.0016 if lid == '2' else -0.0008, 0])
            p, tris = [], []
            for i in range(count):
                wide = np.array([0.00038, 0, 0])
                n = len(p)
                p += [root[i] - wide, root[i] + wide, root[i] + way[i] * 0.6 - wide * 0.7 - curl * 0.5, root[i] + way[i] * 0.6 + wide * 0.7 - curl * 0.5, root[i] + way[i] + curl]
                for a, b, c in ((0, 1, 3), (0, 3, 2), (2, 3, 4)):
                    tris += [(n + a, n + b, n + c), (n + a, n + c, n + b)]
            x = loose(np.array(p), tris, 'Head', masks.shape[1])
            _, near = cKDTree(strip.p[roots]).query(np.repeat(root, 5, 0))
            x.moves = strip.moves[np.array(roots)[near]]
            x.uv[:] = LASH_SPOT
            pieces.append(('lash', x))
    return pieces, centres


def tuck(skin, hidden):
    """Skin that's under cloth but still there goes in a little, so it never shows through."""
    skin.p = skin.p - skin.normals() * (0.008 * step(-0.10, -0.03, hidden(skin.base)))[:, None]
    return skin


def write_moves(file, p, moves, normal, tris, flip):
    """Saves how the face and arms can move, only for the points that do."""
    # Points on a texture seam move as one, or the skin would crack open.
    _, same = np.unique(np.round(p, 5), axis=0, return_inverse=True)
    same = same.ravel()
    total = np.zeros((same.max() + 1, moves.shape[1]))
    np.add.at(total, same, moves)
    moves = (total / np.bincount(same)[:, None])[same]
    plain = Piece(tris, p=p, base=p, uv=p[:, :2], w=p, masks=p, moves=p)
    before = plain.normals()
    file.write(struct.pack('<i', len(MOVES)))
    moves = moves.reshape(len(p), -1, 3)
    for i in range(len(MOVES)):
        move = moves[:, i]
        turn = plain.normals(p + move) - before
        ids = np.where((np.abs(move).max(1) > 0.0001) | (np.abs(turn).max(1) > 0.03))[0]
        scale = max(np.abs(move).max() / 32767, 1e-9)
        file.write(struct.pack('<fi', scale, len(ids)) + ids.astype('<u2').tobytes())
        file.write(np.round(move[ids] * flip / scale).astype('<i2').tobytes())
        file.write(np.clip(np.round(turn[ids] * flip * 64), -127, 127).astype(np.int8).tobytes())


def paint_values(piece, extra, image, cover, part, number):
    """Fills the texture with interpolated values from a piece, one triangle at a time."""
    h, w = cover.shape
    uv = piece.uv * [w, h]
    for tri in piece.tris:
        a, b, c = uv[tri]
        area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(area) < 1e-9:
            continue
        x0, y0 = np.maximum(np.floor(np.minimum(np.minimum(a, b), c) - 1).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c) + 1).astype(int), [w, h])
        if x1 <= x0 or y1 <= y0:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        u = ((b[0] - xs) * (c[1] - ys) - (b[1] - ys) * (c[0] - xs)) / area
        v = ((c[0] - xs) * (a[1] - ys) - (c[1] - ys) * (a[0] - xs)) / area
        t = 1 - u - v
        inside = (u > -0.001) & (v > -0.001) & (t > -0.001)
        if not inside.any():
            continue
        e = extra[tri]
        block = u[inside, None] * e[0] + v[inside, None] * e[1] + t[inside, None] * e[2]
        yy, xx = np.nonzero(inside)
        image[yy + y0, xx + x0] = block
        cover[yy + y0, xx + x0] = True
        part[yy + y0, xx + x0] = number


def shade_by_rays(points, normals, tree_points, tris, rays=48):
    """How much open sky each point sees, from 0 to 1."""
    import bpy  # Provides mathutils.
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons(tree_points.tolist(), tris.tolist())
    k = np.arange(rays) + 0.5
    z = 1 - k / rays
    r = np.sqrt(1 - z * z)
    a = k * np.pi * (3 - 5 ** 0.5)
    local = np.stack([r * np.cos(a), r * np.sin(a), z], 1)
    out = np.empty(len(points))
    for i, (p, n) in enumerate(zip(points, normals)):
        side = np.cross(n, [0, 1, 0] if abs(n[1]) < 0.9 else [1, 0, 0])
        side /= np.linalg.norm(side)
        d = local @ np.stack([side, np.cross(n, side), n])
        start = (p + n * 0.003).tolist()
        out[i] = sum(tree.ray_cast(start, x, 0.35)[0] is None for x in d.tolist()) / rays
    return out


def rgb(text):
    """A colour as the eye sees it (sRGB), 0..1."""
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)]) / 255


def blend(colour, other, amount):
    amount = np.clip(amount, 0, 1)[:, None]
    return colour * (1 - amount) + other * amount


def strands(p, way, scale, long=0.12, seed=0):
    """Fine lines that run a certain way, from -1 to 1. Scale is lines for each metre."""
    way = way / np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
    # Squeeze space along the lines, so the noise is long that way and thin across.
    return noise(p - way * (p * way).sum(1, keepdims=True) * (1 - long), scale, seed)


def dots(p, scale, amount, seed=0):
    """Small separate spots, from 0 to 1. Amount is how many of the places have one."""
    q = np.asarray(p) * scale + seed * 11.7
    cell = np.floor(q)
    pick = lambda k: (lambda h: h - np.floor(h))(np.sin(cell @ [127.1, 311.7, 74.7] + k * 53.1) * 43758.5453)
    middle = cell + 0.3 + 0.4 * np.stack([pick(1), pick(2), pick(3)], 1)
    return step(0.32, 0.12, np.linalg.norm(q - middle, axis=1)) * (pick(4) < amount)


def face_map(p, b, masks, look, tall=1.0):
    """
    Where everything on a face is, as amounts from 0 to 1. `p` is in metres and `b` is the point on the base body.
    Drawn by hand on the base body, so it fits every face shape.
    """
    x, y, z = np.abs(b[:, 0]), b[:, 1], b[:, 2]
    woman = look['sex'] == 'female'
    head = step(5.9, 6.4, y)
    def near(cx, cy, cz, r):
        return np.exp(-((x - cx) ** 2 + (y - cy) ** 2 + (z - cz) ** 2) / (r * r))
    out = {}
    inside, corner = mouth(b)
    lips = np.maximum(masks[:, 0], corner)
    out['inside'], out['corner'] = inside, corner
    out['lips'] = step(0.26, 0.60, lips)
    # Cheeks, nose, ears and chin are redder, and the forehead is yellower.
    out['red'] = 0.75 * near(0.42, 6.98, 1.25, 0.26) + 0.8 * near(0, 6.98, 1.75, 0.17) + 0.9 * near(0.85, 7.17, 0.25, 0.28) + 0.35 * near(0, 6.36, 1.4, 0.2)
    out['gold'] = step(7.4, 7.6, y) * step(0.6, 1.0, z)
    # Thin skin round the eyes, and the wet edge of the lids.
    socket = np.hypot((x - 0.31) / 0.21, (y - 7.27) / 0.15)
    under = np.hypot((x - 0.30) / 0.19, (y - 7.14) / 0.055)
    out['socket'] = step(1.25, 0.55, socket) * step(0.95, 1.1, z)
    out['under'] = step(1.2, 0.3, under) * step(1.0, 1.1, z)
    out['rim'] = step(0.90, 1.0, masks[:, 1]) * step(1.1, 1.2, z)
    # Brows are hairs that lean out, thick at the start and thin at the end.
    t = np.clip((x - 0.09) / 0.46, 0, 1)
    arch = 7.452 + 0.082 * np.sin(t * 2.15) - 0.035 * t ** 2
    thick = (0.043 if not woman else 0.030) * (1 - 0.72 * t ** 1.7) * step(-0.02, 0.10, t)
    way = np.stack([np.sign(b[:, 0]) * (0.45 + 0.75 * t), 1.0 - 1.15 * t, 0 * t], 1)
    hairs = np.clip(0.74 + 0.55 * strands(p, way, 800, 0.07, 4) + 0.30 * strands(p, way, 420, 0.08, 5), 0, 1)
    body = step(1.35, 0.35, np.abs(y - arch) / np.maximum(thick, 1e-4))
    out['brows'] = body * hairs * step(0.055, 0.12, x) * step(0.565, 0.50, x) * step(0.9, 1.1, z)
    # Lashes meet the lid in a dark line, mostly along the top.
    out['lid'] = step(0.80, 0.97, masks[:, 1]) * np.where(y > 7.27, 1.0, 0.45) * step(1.1, 1.2, z)
    # Beards: the jaw, over the lip, and joined at the corners.
    top = np.interp(z, [0.3, 0.55, 0.8, 1.05, 1.3, 1.5], [7.20, 7.10, 6.84, 6.66, 6.60, 6.68]) + 0.03 * noise(p, 90, 21)
    low = 6.14 + 0.38 * np.clip(1.15 - z, 0, 1)
    jaw = step(-0.07, 0.13, top - y) * step(-0.05, 0.16, y - low) * step(0.34, 0.50, z) * step(0.72, 0.69, x)
    over = step(0.29, 0.20, x) * step(6.655, 6.70, y) * step(6.84, 6.78, y) * step(1.3, 1.4, z) * (1 - 0.6 * step(0.035, 0.0, x))
    side = np.exp(-((x - 0.25) / 0.05) ** 2) * step(6.80, 6.74, y) * step(6.4, 6.5, y) * step(1.2, 1.3, z)
    area = np.maximum(np.maximum(jaw, over), side) * (1 - step(0.14, 0.36, lips)) * (1 - inside)
    down = np.stack([0.25 * np.sign(b[:, 0]), -np.ones(len(b)), 0.1 * np.ones(len(b))], 1)
    out['beard'] = area
    out['bristle'] = np.clip(0.55 + 0.75 * strands(p, down, 780, 0.22, 6) + 0.35 * noise(p, 300, 7), 0, 1)
    # Hair starts thin at the hairline.
    line = hairline(b)
    back = np.stack([0.3 * b[:, 0], 0.5 * np.ones(len(b)), -np.ones(len(b))], 1)
    out['scalp'] = step(-0.05, 0.16, line + 0.05 * strands(p, back, 420, 0.1, 9)) * step(6.4, 6.6, y)
    out['pores'] = head * (0.4 + 0.6 * np.maximum(near(0, 7.0, 1.6, 0.35), near(0.35, 7.0, 1.3, 0.3)))
    return out


def body_map(p, b):
    """Details of arms and hands as amounts: elbow and knuckle creases, veins and the lines of tendons."""
    x, y, z = np.abs(b[:, 0]), b[:, 1], b[:, 2]
    out = {}
    # Along the arm on the base body: the shoulder is at |x| 1.7, the elbow at 3.2 and the wrist at 4.7.
    forearm = step(2.9, 3.4, x) * step(5.3, 4.8, x)
    upper = step(1.7, 2.2, x) * step(3.3, 2.9, x)
    wander = p + 0.012 * np.stack([noise(p, 28, 31), noise(p, 28, 32), noise(p, 28, 33)], 1)
    ridge = lambda k, scale: np.exp(-(noise(wander * [1, 1, 1], scale, k) / 0.085) ** 2)
    out['veins'] = np.clip(ridge(41, 26) * step(-0.25, 0.35, noise(p, 14, 42)) * (forearm + 0.45 * upper), 0, 1)
    out['hands'] = step(4.55, 4.95, x)
    out['elbow'] = np.exp(-((x - 3.22) / 0.16) ** 2)
    return out


def paint_skin(look, p, b, light, masks):
    tone = rgb(look['skin'])
    lum = tone.mean()
    pale = np.clip((lum - 0.25) / 0.4, 0, 1)      # how much blood and veins show through
    colour = np.tile(tone, (len(p), 1))
    red = tone * (np.array([1.05, 0.74, 0.70]) * pale + np.array([1.08, 0.80, 0.74]) * (1 - pale))
    y = b[:, 1]
    face, body = face_map(p, b, masks, look), body_map(p, b)
    head = step(5.9, 6.4, y)
    # Broad and fine variation, so skin isn't one flat colour: blotches, then freckles and pores.
    colour *= (1 + 0.05 * noise(p, 9) + 0.045 * noise(p, 38, 1) + 0.03 * noise(p, 120, 2) + 0.03 * noise(p, 420, 3))[:, None]
    colour = blend(colour, red, 0.10 + 0.16 * noise(p, 22, 14) + 0.10 * noise(p, 75, 15))
    colour = blend(colour, red, 0.42 * face['red'] + 0.30 * body['hands'] + 0.30 * body['elbow'])
    colour = blend(colour, tone * [1.04, 1.0, 0.90], 0.35 * face['gold'])
    colour = blend(colour, tone * [0.88, 0.74, 0.74], 0.38 * face['under'] + 0.22 * face['socket'])
    colour = blend(colour, tone * [0.84, 0.92, 0.95], 0.35 * pale * body['veins'])
    freckles = look.get('freckles', 0)
    if freckles:
        where = np.clip(1.3 * face['red'], 0, 1) + 0.35 * step(1.7, 2.6, np.abs(b[:, 0])) + 0.2 * head
        colour = blend(colour, tone * [0.80, 0.62, 0.50], freckles * np.clip(where, 0, 1) * (dots(p, 260, 0.30, 1) + 0.7 * dots(p, 420, 0.25, 2)))
    colour *= (1 - 0.13 * face['pores'] * dots(p, 760, 0.75, 3))[:, None]

    lip_colour = tone * (np.array([0.95, 0.69, 0.68]) * pale + np.array([0.86, 0.66, 0.66]) * (1 - pale))
    if look['sex'] == 'female':
        lip_colour = lip_colour * [1.0, 0.90, 0.93]
    lines = 1 + 0.12 * noise(p * [1, .12, .12], 1100, 16) + 0.06 * noise(p, 300, 17)
    colour = blend(colour, lip_colour * lines[:, None], face['lips'] * 0.75)
    colour = blend(colour, tone * [0.30, 0.11, 0.11], face['inside'])
    colour = blend(colour, np.array([0.80, 0.50, 0.46]) * (0.55 + 0.45 * pale), 0.6 * face['rim'] * (y < 7.27))
    light = np.maximum(light, 0.8 * face['corner'] * (1 - face['inside']))

    hair = rgb(look['hair_colour'])
    colour = blend(colour, hair * 0.75, face['brows'] * look.get('brow', 0.92))
    colour = blend(colour, hair * 0.35, face['lid'] * (0.80 if look['sex'] == 'female' else 0.5))
    beard = look.get('beard', 0)
    if look['sex'] == 'male':
        # Even a clean shave leaves a shadow.
        colour = blend(colour, blend(colour, np.array([0.30, 0.32, 0.36]), np.ones(len(p)) * 0.5), 0.16 * pale * face['beard'])
        colour = blend(colour, hair * 0.6, 0.35 * face['beard'] * dots(p, 900, 0.55, 8))
    if beard:
        colour = blend(colour, hair * (0.70 + 0.35 * face['bristle'])[:, None], face['beard'] * np.clip(beard * (0.30 + 0.95 * face['bristle']), 0, 0.97))
    under = {'buzz': 0.80}.get(look['hair'], 0.9)
    colour = blend(colour, hair * 0.9, face['scalp'] * under * np.clip(0.8 + 0.25 * noise(p, 620, 6), 0, 1))
    # Sand on the feet, and soft shading where the body folds.
    colour = blend(colour, rgb('#d9bd8f'), 0.35 * step(-7.7, -8.1, y) * (0.6 + 0.4 * noise(p, 60, 8)))
    # Light that reaches a fold has bounced off skin, so it's warm there instead of grey.
    dark = 1 - (0.42 + 0.58 * np.clip(light, 0, 1) ** 0.8)
    return colour * (1 - dark[:, None] * [0.82, 1.03, 1.08])


def number_stamp(text, size=220):
    image = Image.new('L', (size, size), 0)
    font = ImageFont.load_default(size=int(size * 0.92))
    ImageDraw.Draw(image).text((size / 2, size / 2), text, 255, font=font, anchor='mm', stroke_width=4)
    return np.asarray(image) / 255


def paint_cloth(kind, look, p, b, light):
    """Cloth is stored as instructions, not colours: red is team colour, green is trim, blue is brightness.
    The game mixes in the team's colours when it loads the player."""
    x, y, z = p.T
    team, trim = np.ones(len(p)), np.zeros(len(p))
    weave = 1 + 0.03 * noise(p, 500) + 0.03 * noise(p, 60, 2)
    if kind == 'shirt':
        # Dark panels under the arms.
        side = step(0.30, 0.22, np.abs(b[:, 2] - 0.35)) * step(4.0, 3.4, b[:, 1])
        stamp = number_stamp(str(look['number']))
        for facing, width, centre in ((1, 0.15, 3.35), (-1, 0.21, 3.35)):
            middle = p[np.argmin(np.abs(b[:, 1] - centre) + np.abs(b[:, 0])), 1]
            u, v = x / width * facing + 0.5, (y - middle) / width + 0.5
            on = (b[:, 2] - 0.25) * facing > 0
            i = np.clip(((1 - v) * 219).astype(int), 0, 219)
            j = np.clip((u * 219).astype(int), 0, 219)
            trim = np.maximum(trim, stamp[i, j] * on * (u > 0) * (u < 1) * (v > 0) * (v < 1))
        team = (team - trim) * (1 - 0.75 * side)
    else:
        team[:] = 0
        length = look.get('shorts', -3.4)
        stripe = step(0.036, 0.030, np.abs(z + 0.005)) * step(1.0, 1.05, np.abs(b[:, 0]))
        hem = step(length + 0.24, length + 0.20, b[:, 1])
        team = np.maximum(stripe, hem)
    shade = (0.45 + 0.55 * light ** 0.9) * weave
    return np.stack([team, trim, np.clip(shade, 0, 1)], 1)


def hair_lines(look, p, b):
    """Strands of hair, from about -1 to 1. They run back over the top and down the sides."""
    if look['hair'] in ('curly', 'afro'):
        return noise(p, 420, 3) + noise(p, 170)
    if b[0, 0] < -90:
        return strands(p, np.tile([0.0, -1, -0.1], (len(p), 1)), 650, 0.08, 3) + 0.6 * strands(p, np.tile([0.0, -1, -0.1], (len(p), 1)), 260, 0.1)
    up = step(7.3, 8.2, b[:, 1])
    way = np.stack([0.25 * b[:, 0], -0.75 * (1 - up), -0.35 - up], 1)
    return strands(p, way, 650, 0.08, 3) + 0.6 * strands(p, way, 260, 0.1)


def eye_parts(q, turn):
    """The eyeball as brightness, how much is iris, how much is pupil and how red the white is. `turn` is the angle from the pupil."""
    a = np.arctan2(q[:, 1], q[:, 0])
    way = np.stack([np.cos(a), np.sin(a), 0 * a], 1)
    iris = step(0.500, 0.455, turn)
    pupil = step(0.185, 0.160, turn)
    # Fibres run out from the pupil, darker at the outside edge and lighter near the middle.
    fibres = 1 + 0.42 * noise(way * 13 + turn[:, None] * [0, 0, 2.0], 1.0, 2) + 0.25 * noise(way * 30 + turn[:, None] * [0, 0, 4.0], 1.0, 3)
    ring = 1 - 0.68 * step(0.37, 0.47, turn)
    inner = 1 + 0.55 * step(0.32, 0.20, turn)
    # The upper lid shades the top of the eye.
    height = np.sin(turn) * np.sin(a)
    shade = np.interp(height, [-0.7, -0.1, 0.25, 0.5], [0.94, 1, 0.80, 0.42])
    vein = np.exp(-(noise(np.concatenate([way[:, :2] * 5, turn[:, None] * 2.2], 1), 1.0, 7) / 0.06) ** 2) * step(0.62, 1.0, turn)
    red = np.clip(0.55 * step(0.72, 1.25, turn) + 0.30 * vein, 0, 1)
    return np.clip(fibres * ring * inner, 0.12, 2), iris, pupil, red, shade


def paint_eye(look, q, turn):
    bright, iris, pupil, red, shade = eye_parts(q, turn)
    colour = blend(np.tile(rgb('#e6e0d8'), (len(q), 1)), rgb('#c98a7c'), red)
    colour = blend(colour, rgb(look['eyes']) * bright[:, None], iris)
    return blend(colour, np.full(3, 0.015), pupil) * shade[:, None]


def paint_tooth(around, up):
    """Around goes from ear to ear over the front, plus 2 on the inside. Up goes from the tip to the gum."""
    inner = around > 1.5
    around = around - 2 * inner
    n = around * 15
    gap = np.exp(-((n - np.round(n)) / 0.055) ** 2)
    white = np.tile(rgb('#e3dac8'), (len(around), 1)) * (1 - 0.35 * gap)[:, None] * np.where(inner, 0.5, 1)[:, None]
    # Up is 1 at the gum.
    gum = step(0.62, 0.70, up)
    dark = np.interp(np.abs(around - 0.5), [0.1, 0.42], [1, 0.35])
    return blend(white, rgb('#a85a55'), gum) * dark[:, None]


# ---------------------------------------------------------------- Small bumps

def bump_height(kind, p, b, look, masks=None):
    """How far each spot sticks out, in metres: creases in cloth, strands of hair and the grain of skin."""
    if kind in ('shirt', 'sleeve'):
        # Creases pull from the shoulders and gather at the waist.
        loose = 0.35 + 0.65 * step(4.6, 1.2, b[:, 1])
        return (0.0040 * noise(p * [1, .45, 1] + 0.05 * noise(p, 9, 4)[:, None], 34, 7) * loose + 0.0018 * noise(p * [1, .6, 1], 80, 8) * loose
                + 0.00012 * noise(p, 900, 9))
    if kind == 'shorts':
        return 0.0045 * noise(p * [1, .35, 1] + 0.04 * noise(p, 10, 4)[:, None], 34, 10) + 0.0016 * noise(p * [1, .5, 1], 85, 11)
    if kind == 'hair':
        if look.get('hair') in ('curly', 'afro'):
            return 0.0022 * noise(p, 260, 3) + 0.0012 * noise(p, 520, 4)
        return 0.0011 * hair_lines(look, p, b)
    if kind == 'skin':
        rough = 0.00012 * noise(p, 520, 12) + 0.00020 * noise(p, 170, 13)
        face, body = face_map(p, b, masks, look), body_map(p, b)
        rough = rough - 0.00016 * face['pores'] * dots(p, 760, 0.75, 3) + 0.00022 * face['lips'] * noise(p * [1, .12, .12], 1100, 16)
        rough = rough + 0.00035 * face['brows'] + 0.00030 * face['beard'] * face['bristle'] * (look.get('beard', 0) + 0.15)
        # Lines on the forehead and beside the eyes.
        x, y, z = np.abs(b[:, 0]), b[:, 1], b[:, 2]
        lines = np.sin(y * 62 + 1.5 * noise(p, 45, 18)) * step(7.52, 7.6, y) * step(7.95, 7.85, y) * step(0.55, 0.35, x) * step(0.9, 1.1, z)
        crow = np.sin((y - 7.27) * 95 / np.maximum(x - 0.42, 0.03) * 0.09) * np.exp(-((x - 0.60) / 0.06) ** 2 - ((y - 7.27) / 0.12) ** 2) * step(0.7, 0.9, z)
        rough = rough + 0.00010 * lines + 0.00010 * crow
        # Veins stand out on the forearms, and the skin folds at the elbows.
        return rough + 0.0011 * body['veins'] + 0.0005 * body['elbow'] * noise(p * [2.5, 1, 1], 150, 19)
    if kind == 'cap':
        # Six panels sewn together.
        q = p[:, [0, 2]] - (p[:, [0, 2]].min(0) + p[:, [0, 2]].max(0)) / 2
        seam = np.min([np.abs(q[:, 0] * np.cos(a) + q[:, 1] * np.sin(a)) for a in np.arange(3) * np.pi / 3], 0)
        return 0.0002 * noise(p, 500, 14) - 0.0016 * np.exp(-(seam / 0.004) ** 2)
    if kind == 'band':
        return 0.0003 * noise(p, 500, 14)
    return np.zeros(len(p))


def bump_picture(height, place, part, cover):
    """Turns heights into the directions a game's normal map holds, at half size. Rows go up."""
    out = np.zeros(height.shape + (3,), np.float32)
    out[..., 2] = 1
    for axis, channel in ((1, 0), (0, 1)):
        ahead, behind = np.roll(height, -1, axis), np.roll(height, 1, axis)
        far = np.linalg.norm(np.roll(place, -1, axis) - np.roll(place, 1, axis), axis=2)
        same = cover & np.roll(cover, -1, axis) & np.roll(cover, 1, axis) & (np.roll(part, -1, axis) == part) & (np.roll(part, 1, axis) == part)
        # A jump across the body means the two spots aren't really neighbours.
        ok = same & (far > 1e-6) & (far < 0.03)
        out[..., channel] = np.where(ok, -np.clip((ahead - behind) / np.maximum(far, 1e-6), -1.2, 1.2), 0)
    h, w = height.shape
    out = out.reshape(h // 2, 2, w // 2, 2, 3).mean((1, 3))
    out /= np.linalg.norm(out, axis=2, keepdims=True)
    return ((out * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)


SHINE = {'teeth': 0.75, 'tongue': 0.6, 'lash': 0.1, 'skin': 0.40, 'shirt': 0.16, 'sleeve': 0.16, 'shorts': 0.20, 'hair': 0.42, 'eyel': 0.92, 'eyer': 0.92, 'band': 0.10, 'cap': 0.14, 'lens': 0.9, 'frame': 0.7}


# ---------------------------------------------------------------- Putting a player together

FACE, SCALP, HAND, ARM, REST = 0.15, 0.16, 0.13, 0.30, 0.5


def lighten(p, uv, w, moves, normals, most, tris, target):
    """Reduces the triangle count with Blender, keeping texture seams and weights. `most` limits how easily each point may go."""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh = bpy.data.meshes.new('m')
    # Points split for the texture are joined here, or thin cracks open along the seams.
    _, first, back = np.unique(np.round(p, 6), axis=0, return_index=True, return_inverse=True)
    joined = back.ravel()[tris]
    solid = (joined[:, 0] != joined[:, 1]) & (joined[:, 1] != joined[:, 2]) & (joined[:, 2] != joined[:, 0])
    joined, tris = joined[solid], tris[solid]
    mesh.from_pydata(p[first].tolist(), [], joined.tolist())
    layer = mesh.uv_layers.new(name='uv')
    layer.data.foreach_set('uv', uv[tris.ravel()].astype(np.float32).ravel())
    ob = bpy.data.objects.new('m', mesh)
    bpy.context.collection.objects.link(ob)
    # Points that may go, from 0 to 1. At 1 Blender stops caring about the shape, so nothing gets near that. Heads and hands keep the most.
    group = ob.vertex_groups.new(name='go')
    share = lambda *names: w[:, [BONES.index(n) for n in names]].sum(1)
    head = share('Head')
    front = (p[:, 2] > np.quantile(p[:, 2][head > 0.5], 0.45)) if (head > 0.5).any() else head > 1
    arm = share(*(b + s for b in ('Clavicle', 'Shoulder', 'UpperArm', 'Forearm', 'Wrist', 'Hand', 'Fingers', 'Thumb') for s in 'LR'))
    hand = share(*(b + s for b in ('Hand', 'Fingers', 'Thumb') for s in 'LR'))
    go = np.where(head > 0.5, np.where(front, FACE, SCALP), np.where(hand > 0.4, HAND, np.where(arm > 0.4, ARM, REST)))[first]
    # The shirt holds the number, so its texture mustn't slip.
    go = np.where((uv[first][:, 0] > 0.5) & (uv[first][:, 1] > 0.775), go * 0.7, go)
    # Texture seams hold their shape, and at 0 nothing goes at all.
    go = np.minimum(go, most[first])
    go[np.bincount(back.ravel()) > 1] = 0
    for i, amount in enumerate(go):
        group.add([i], float(amount), 'REPLACE')
    modifier = ob.modifiers.new('d', 'DECIMATE')
    modifier.ratio = min(1, target / len(tris))
    modifier.vertex_group = 'go'
    modifier.use_collapse_triangulate = True
    done = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    done.calc_loop_triangles()
    q = np.array([v.co for v in done.vertices])
    uvs = np.array([d.uv for d in done.uv_layers[0].data])
    loops = np.array([t.loops for t in done.loop_triangles])
    ids = np.array([l.vertex_index for l in done.loops])
    corners = np.concatenate([ids[loops.ravel()][:, None].astype(float), np.round(uvs[loops.ravel()], 5)], 1)
    unique, back = np.unique(corners, axis=0, return_inverse=True)
    points = q[unique[:, 0].astype(int)]
    # Match on place and texture position together, so a sleeve never borrows from the arm under it.
    tree = cKDTree(np.concatenate([p, uv * 0.6], 1))
    far, near = tree.query(np.concatenate([points, unique[:, 1:] * 0.6], 1), k=12)
    # The inside of the cloth is right behind the outside, so only match points that face the same way.
    out = back.ravel().reshape(-1, 3)
    a, b, c = (points[out[:, i]] for i in range(3))
    turn = np.cross(b - a, c - a)
    facing = np.stack([np.bincount(out.ravel(), np.repeat(turn[:, i], 3), len(points)) for i in range(3)], 1)
    facing /= np.maximum(np.linalg.norm(facing, axis=1, keepdims=True), 1e-12)
    wrong = (normals[near] * facing[:, None]).sum(2) < 0.1
    pick = np.argmin(far + wrong * 10 + near * 1e-9, 1)
    near = near[np.arange(len(near)), pick]
    # Smiles and blinks need to be exact, so they're mixed from the closest few points on the same side.
    close, few = tree.query(np.concatenate([points, unique[:, 1:] * 0.6], 1), k=4)
    pull = 1 / (close + 1e-5) ** 2 * np.clip((normals[few] * facing[:, None]).sum(2), 0.01, 1)
    pull /= pull.sum(1, keepdims=True)
    return points, unique[:, 1:], w[near], (moves[few] * pull[:, :, None]).sum(1), normals[near], out


SIMPLE = ('cap', 'band', 'lens', 'frame', 'lash')


def together(final, normals, target):
    """Joins the pieces. Hats and glasses are simple already, so only the rest is reduced."""
    def join(some):
        offset, tris = 0, []
        for (_, x), _ in some:
            tris.append(x.tris + offset)
            offset += len(x.p)
        get = lambda k: np.concatenate([getattr(x, k) for (_, x), _ in some])
        return get('p'), get('uv'), get('w'), get('moves'), np.concatenate([n for _, n in some]), np.concatenate(tris)
    simple = [x for x in zip(final, normals) if x[0][0] in SIMPLE]
    rich = [x for x in zip(final, normals) if x[0][0] not in SIMPLE]
    out = []
    if rich:
        p, uv, w, moves, n, tris = join(rich)
        # Ears, eyelids, mouths and fingertips are small but full of curves.
        base = np.concatenate([x.base for (_, x), _ in rich])
        fine = (np.abs(base[:, 0]) > 0.70) & (np.abs(base[:, 0]) < 0.95) & (base[:, 1] > 6.75) & (base[:, 1] < 7.6) & (base[:, 2] < 0.70) & (base[:, 2] > 0.2)
        fine |= (np.abs(base[:, 0]) < 0.4) & (base[:, 1] > 6.5) & (base[:, 1] < 6.95) & (base[:, 2] > 1.38)
        fine |= (np.abs(base[:, 0]) > 0.14) & (np.abs(base[:, 0]) < 0.52) & (np.abs(base[:, 1] - 7.27) < 0.12) & (base[:, 2] > 1.15)
        tips = np.array([[3.92, 2.0, 2.88], [4.53, 1.59, 3.19], [4.78, 1.3, 3.01], [4.92, 1.22, 2.72], [4.86, 1.29, 2.35]])
        tip = cKDTree(tips).query(np.concatenate([np.abs(base[:, :1]), base[:, 1:]], 1))[0]
        fine |= tip < 0.09
        fine &= np.concatenate([np.full(len(x.p), kind == 'skin') for (kind, x), _ in rich])
        # Eyes are nearly flat to a machine, but a missing point smears the iris.
        fine |= np.concatenate([np.full(len(x.p), kind.startswith('eye')) for (kind, x), _ in rich])
        out.append(lighten(p, uv, w, moves, n, np.where(fine, 0, np.where(tip < 0.18, 0.08, 1)), tris, target))
    if simple:
        out.append(join(simple))
    if len(out) == 1:
        return out[0]
    return (*(np.concatenate(x) for x in list(zip(*out))[:5]), np.concatenate([out[0][5], out[1][5] + len(out[0][0])]))


def build(base, look, folder):
    lip = np.linalg.norm(base.target('mouth/mouth-lowerlip-volume-incr'), axis=1)
    top = np.linalg.norm(base.target('mouth/mouth-upperlip-volume-incr'), axis=1)
    lash = np.zeros(len(base.points))
    lashes = np.unique([c[0] for s in 'lr' for k in '12' for f in base.groups[f'helper-{s}-eyelashes-{k}'] for c in f])
    d, _ = cKDTree(base.points[lashes]).query(base.points)
    lash = np.clip(1 - d / 0.07, 0, 1)
    masks = np.stack([np.maximum(lip / lip.max(), top / top.max()), lash], 1)

    points = shape(base, look)
    skin_v = np.unique([c[0] for f in base.groups['body'] for c in f])
    low, high = points[skin_v, 1].min(), points[skin_v, 1].max()
    # Work in metres, feet on the ground, at the player's real height.
    size = look['height'] / (high - low)
    points = (points - [0, low, 0]) * size
    joint = {k: points[v].mean(0) for k, v in base.joints.items()}
    points[:, 2] -= joint['upperleg01.L____head'][2]
    joint = {k: points[v].mean(0) for k, v in base.joints.items()}
    points = define_muscle(base, points, look.get('defined', 1.7 if look['sex'] == 'male' else 1.1), 1)
    base.prepare_moves(look['face'], size)

    body = from_group(base, points, 'body', masks)
    pieces = [('skin', body)]
    parts, eyes = add_face(base, points, masks)
    pieces += parts
    shirt, shorts, hidden = make_outfit(base, points, masks, look)
    pieces += [('shirt', shirt), ('shorts', shorts)]
    pieces += make_hair(body, look, size)
    if look.get('glasses'):
        pieces += make_glasses(np.array(eyes), masks.shape[1])
    # Everything that never moves apart is lit together.
    pieces[0] = ('skin', tuck(body.clip(-hidden(body.base)), hidden))

    all_p, all_t, n = [], [], 0
    for kind, x in pieces:
        if kind == 'lash':
            continue
        all_p.append(x.p)
        all_t.append(x.tris + n)
        n += len(x.p)
    all_p, all_t = np.concatenate(all_p), np.concatenate(all_t)

    # Texture areas. The outfit's have to match OutfitLeft and OutfitBottom in Core/PlayerModel.cs.
    head_middle = [0, joint['head____head'][2] + 0.02]
    final = []
    for i, (kind, x) in enumerate(pieces):
        loose_part = x.base[0, 0] < -90
        if kind == 'skin':
            x = arrange_skin(x)
        elif kind == 'shirt':
            x = lay_around(x, [0, x.p[:, 2].mean()], (0.505, 0.775, 0.995, 0.9975))
        elif kind == 'shorts':
            left = x.clip(x.p[:, 0]); right = x.clip(-x.p[:, 0])
            for half, at in ((left, 0.505), (right, 0.755)):
                axis = half.p[half.base[:, 1] < half.base[:, 1].min() + 0.5].mean(0)
                final.append((kind, lay_around(half, [axis[0], axis[2]], (at, 0.6275, at + 0.24, 0.7725))))
            continue
        elif kind == 'hair' and loose_part:
            x = lay_around(x, x.p[:, [0, 2]].mean(0), (0.505, 0.505, 0.745, 0.62))
        elif kind == 'hair':
            # Where MakeHuman's layout had the head.
            x = lay_around(x, head_middle, (0.325, 0.58, 0.497, 0.905), polar=x.p[:, 1].mean(), upright=True)
        elif kind == 'cap':
            # The crown comes first, then the top and the underside of the brim. Each has its own area, or their shade would mix.
            box = [(0.755, 0.505, 0.87, 0.56), (0.875, 0.505, 0.99, 0.53), (0.875, 0.535, 0.99, 0.56)][sum(k == 'cap' for k, _ in final)]
            x = lay_around(x, head_middle, box, polar=x.p[:, 1].mean() - 0.03)
        elif kind == 'band':
            x = lay_around(x, head_middle, (0.755 + 0.06 * loose_part, 0.565, 0.80 + 0.06 * loose_part, 0.62))
        elif kind in ('lens', 'frame'):
            x.uv = np.tile([{'lens': 0.8755, 'frame': 0.8765}[kind], 0.60], (len(x.p), 1))
        final.append((kind, x))

    width = SIZE
    values = np.zeros((SIZE, width, 3 + 3 + 1 + masks.shape[1]), np.float32)
    cover = np.zeros((SIZE, width), bool)
    part = np.zeros((SIZE, width), np.uint8)
    kinds, normals, light = [], [], []
    for i, (kind, x) in enumerate(final):
        nn = x.normals()
        if kind == 'lash':
            nn[:] = np.array([0, 0.5, 0.866])
        sky = shade_by_rays(x.p, nn, all_p, all_t, 40)
        normals.append(nn)
        if kind not in ('lens', 'frame', 'lash'):
            paint_values(x, np.concatenate([x.p, x.base, sky[:, None], x.masks], 1), values, cover, part, i)
        kinds.append(kind)
    image, height = np.zeros((SIZE, width, 4)), np.zeros((SIZE, width), np.float32)
    for i, kind in enumerate(kinds):
        here = cover & (part == i)
        if not here.any():
            continue
        v = values[here].astype(float)
        p, b, sky, m = v[:, :3], v[:, 3:6], np.clip(v[:, 6], 0, 1), v[:, 7:]
        if kind == 'skin':
            c = paint_skin(look, p, b, sky, m)
        elif kind in ('shirt', 'shorts'):
            c = paint_cloth(kind, look, p, b, sky)
        elif kind == 'hair':
            tone = rgb(look['hair_colour'])
            rough = 0.30 if tone.mean() < 0.3 else 0.16
            strand = 1 + rough * hair_lines(look, p, b) + 0.06 * noise(p, 60)
            c = np.tile(tone, (len(p), 1))
            if look.get('bun'):
                # Braided rows running back to the bun, with skin between them.
                row = np.abs(np.sin(p[:, 0] * 330))
                strand = strand * (0.6 + 0.9 * row) * (1 + 0.35 * np.sin(p[:, 2] * 700 + np.sign(np.sin(p[:, 0] * 330))))
                c = blend(c, rgb(look['skin']) * 0.8, step(0.24, 0.08, row) * (b[:, 0] > -90))
            c = c * (strand * (0.45 + 0.6 * sky))[:, None]
        elif kind.startswith('eye'):
            c = paint_eye(look, b, m[:, 0])
        elif kind == 'teeth':
            c = paint_tooth(m[:, 0], m[:, 1])
        elif kind == 'tongue':
            c = np.tile(rgb('#a4524e'), (len(p), 1)) * (0.5 + 0.5 * sky)[:, None]
        else:
            c = rgb(look.get('accent', '#f4f4f0')) * (0.5 + 0.5 * sky)[:, None]
        shine = np.full(len(p), SHINE[kind])
        if kind == 'skin':
            # Damp lips, an oily nose and forehead, and rough soles.
            shine = shine + 0.18 * step(0.3, 0.6, m[:, 0]) + 0.10 * step(1.25, 1.55, b[:, 2]) * step(6.4, 6.8, b[:, 1]) + 0.05 * noise(p, 60, 5)
            shine = np.where(step(0.0, 0.10, hairline(b)) * step(6.4, 6.6, b[:, 1]) > 0.5, 0.25, shine)
            # The sky isn't mirrored inside a mouth. The shader looks for 0.
            shine = np.where(mouth(b)[0] > 0.5, 0, shine)
        image[here] = np.concatenate([c, shine[:, None]], 1)
        height[here] = bump_height(kind, p, b, look, m)
    # Stretch colours past the edges of each area, so no background leaks in from far away.
    near = ndimage.distance_transform_edt(~cover, return_distances=False, return_indices=True)
    image = image[near[0], near[1]]
    lens, lash = int(0.60 * SIZE), (int(LASH_SPOT[1] * SIZE), int(LASH_SPOT[0] * width))
    image[lash[0] - 24:lash[0] + 24, lash[1] - 24:lash[1] + 24] = [*rgb(look['hair_colour']) * 0.3, SHINE['lash']]
    image[lens - 7:lens + 7, int(0.8745 * width):int(0.8775 * width)] = [*rgb('#14181d'), SHINE['lens']]
    bumps = Image.fromarray(bump_picture(height, values[..., :3], part, cover)[::-1])
    picture = Image.fromarray((np.clip(image[::-1], 0, 1) * 255 + 0.5).astype(np.uint8))

    before = sum(len(x.tris) for _, x in final)
    p, uv, w, moves, normal, tris = together(final, normals, TRIANGLES)

    def at(name):
        return joint[name + '____head']
    def middle(name):
        return (at(name + '.L') + at(name + '.R')) / 2
    bones = {'Pelvis': middle('upperleg01'), 'Spine': at('spine04'), 'Chest': at('spine02'), 'Neck': at('neck01'), 'Head': at('head')}
    for s in 'LR':
        for bone, name in JOINTS.items():
            bones[bone + s] = at(f'{name}.{s}')
    bones['EyeL'], bones['EyeR'] = eyes
    rest = np.array([bones[b] for b in BONES])

    # MakeHuman's left is +x. The game's left is -x, so mirror, which also turns the triangles round.
    flip = np.array([-1, 1, 1])
    plain, turned = p, tris
    p, normal, rest, tris = p * flip, normal * flip, rest * flip, tris[:, ::-1]
    best = np.argsort(-w, 1)[:, :4]
    amount = np.take_along_axis(w, best, 1)
    amount = np.floor(amount / amount.sum(1, keepdims=True) * 255 + 0.5).astype(int)
    amount[:, 0] += 255 - amount.sum(1)
    folder.mkdir(parents=True, exist_ok=True)
    with open(folder / f"{look['id']}-model.bytes", 'wb') as f:
        f.write(b'VBPM' + struct.pack('<iii', len(p), len(tris), len(BONES)))
        for x in (rest, p, normal, uv):
            f.write(x.astype('<f4').tobytes())
        f.write(best.astype(np.uint8).tobytes() + amount.astype(np.uint8).tobytes())
        f.write(tris.astype('<u2').tobytes())
        f.write(struct.pack('<i', 0))       # no body shapes to choose from
        write_moves(f, plain, moves, normal, turned, flip)
    data = io.BytesIO()
    picture.save(data, 'PNG')
    (folder / f"{look['id']}-texture.bytes").write_bytes(data.getvalue())
    bumps.save(folder / f"{look['id']}-bumps.bytes", 'PNG')
    print(f"{look['id']}: {len(p)} points, {len(tris)} triangles (from {before}), texture {len(data.getvalue()) // 1024} KB")


if __name__ == '__main__':
    data = Base(sys.argv[1])
    wanted = sys.argv[3:]
    for player in PLAYERS:
        if not wanted or player['id'] in wanted:
            build(data, player, Path(sys.argv[2]))
