"""Builds the parts that the "create a player" screen mixes: bodies in each outfit, hair, hats and glasses.

    python build_parts.py <makehuman checkout> <output folder> [part ...]

Bodies are one metre tall and carry shape changes (builds, heads and faces) that the game blends in.
Nothing here has a final colour. Textures hold amounts, and the game mixes in the chosen colours:
  body, skin          red: brightness, green: redness of lips and cheeks, blue: brows and lashes,
                      alpha: beard (0 to 0.5) or hair under the skin of the scalp (0.5 to 1)
  body, shirt area    red: across the body, green: up the body, blue: brightness, alpha: depth, or above 0.9 for trim
  body, shorts area   red: side stripe, green: hem, blue: brightness
  body, eyes          red: brightness, green: iris, blue: 1, alpha: how red the white is
  body, teeth, lashes red, green and blue: the colour
  hair, caps, glasses red: brightness, green: accent colour, blue: hair colour
  hats from hats.py   red, green and blue: the colour, alpha: 1 for the accent colour, or up to 0.7 for how glossy it is
"""
import io, struct, sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

import build_players as bp
import hats
from build_players import BONES, Base, blend, hairline, lay_around, noise, step

PLAIN = {'african': 1 / 3, 'asian': 1 / 3, 'caucasian': 1 / 3}
MIDDLE = dict(muscle=0.74, weight=0.45, tall=0.15, face=PLAIN)
# Each one is the middle body with something changed. The order is also in PlayerPaint.Shape: slim, strong, three faces, square and
# oval heads, a big nose, bulky, then round, long, heart and diamond heads, and two more faces.
SHAPES = [
    dict(muscle=0.30, weight=0.08, details={'torso/torso-scale-horiz-decr': 0.35, 'torso/torso-scale-depth-decr': 0.3, 'torso/torso-vshape-decr': 0.3, 'neck/neck-scale-horiz-decr': 0.4}),
    dict(muscle=1.0, weight=0.50, details={'torso/torso-vshape-incr': 0.8, 'torso/torso-muscle-pectoral-incr': 0.7, 'torso/torso-muscle-dorsi-incr': 0.8, 'neck/neck-scale-horiz-incr': 0.5}),
    dict(face={'african': 1.0}),
    dict(face={'asian': 1.0}),
    dict(face={'caucasian': 1.0}),
    dict(details={'head/head-square': 0.8, 'chin/chin-width-incr': 0.7}),
    dict(details={'head/head-oval': 0.8, 'chin/chin-width-decr': 0.6}),
    dict(details={'nose/nose-scale-vert-incr': 0.5, 'nose/nose-scale-horiz-incr': 0.6}),
    dict(muscle=0.95, weight=0.93, details={'torso/torso-scale-depth-incr': 0.5, 'torso/torso-scale-horiz-incr': 0.4, 'torso/torso-vshape-decr': 0.3, 'neck/neck-scale-horiz-incr': 0.9, 'head/head-fat-incr': 0.4}),
    dict(details={'head/head-round': 0.9, 'cheek/l-cheek-volume-incr': 0.4, 'cheek/r-cheek-volume-incr': 0.4}),
    dict(details={'head/head-rectangular': 0.9, 'chin/chin-height-incr': 0.4}),
    dict(details={'head/head-invertedtriangular': 0.9, 'chin/chin-triangle': 0.4}),
    dict(details={'head/head-diamond': 0.9, 'cheek/l-cheek-bones-incr': 0.5, 'cheek/r-cheek-bones-incr': 0.5}),
    # Faces again: sharp features, and soft ones.
    dict(details={'nose/nose-hump-incr': 0.6, 'nose/nose-scale-horiz-decr': 0.6, 'nose/nose-point-down': 0.4, 'cheek/l-cheek-bones-incr': 0.7, 'cheek/r-cheek-bones-incr': 0.7, 'mouth/mouth-scale-horiz-decr': 0.3}),
    dict(details={'nose/nose-point-up': 0.5, 'nose/nose-point-width-incr': 0.6, 'mouth/mouth-lowerlip-volume-incr': 0.6, 'mouth/mouth-upperlip-volume-incr': 0.6, 'eyes/l-eye-scale-incr': 0.4, 'eyes/r-eye-scale-incr': 0.4, 'mouth/mouth-scale-horiz-incr': 0.3}),
]
SHORTS = {'male': {'short': -3.3, 'long': -4.6}, 'female': {'short': -1.9, 'long': -4.2}}
HAIR = {'curly': {'hair': 'curly'}, 'afro': {'hair': 'afro'}, 'short': {'hair': 'short'}, 'swept': {'hair': 'swept'},
        'mohawk': {'hair': 'mohawk'}, 'ponytail': {'hair': 'tied'}, 'bun': {'hair': 'tied', 'bun': True}}
BANDS = ['buzz', 'short', 'swept', 'tied', 'curly', 'afro', 'mohawk']
# The shirt's own measurements in metres on the 1 m body. The game needs these to place numbers and patterns.
ACROSS, LOW, TALL = 0.125, 0.50, 0.36


class Figure:
    """One body shape, one metre tall, standing at the middle of the world."""
    def __init__(self, base, sex, change, masks):
        look = dict(MIDDLE, **change, sex=sex)
        points = bp.shape(base, look)
        skin = np.unique([c[0] for f in base.groups['body'] for c in f])
        low, high = points[skin, 1].min(), points[skin, 1].max()
        self.size = 1 / (high - low)
        points = (points - [0, low, 0]) * self.size
        points[:, 2] -= points[base.joints['upperleg01.L____head']].mean(0)[2]
        points = bp.define_muscle(base, points, 1.6 if sex == 'male' else 1.1, 1.9)
        self.points = points
        joint = {k: points[v].mean(0) for k, v in base.joints.items()}
        at = lambda name: joint[name + '____head']
        middle = lambda name: (at(name + '.L') + at(name + '.R')) / 2
        bones = {'Pelvis': middle('upperleg01'), 'Spine': at('spine04'), 'Chest': at('spine02'), 'Neck': at('neck01'), 'Head': at('head')}
        for s in 'LR':
            for bone, name in bp.JOINTS.items():
                bones[bone + s] = at(f'{name}.{s}')
        for s in 'LR':
            eye = np.unique([c[0] for f in base.groups[f'helper-{s.lower()}-eye'] for c in f])
            low, high = points[eye].min(0), points[eye].max(0)
            bones['Eye' + s] = np.array([(low[0] + high[0]) / 2, (low[1] + high[1]) / 2, high[2] - (high[0] - low[0]) / 2 * 1.08])
        self.rest = np.array([bones[b] for b in BONES])
        self.body = bp.from_group(base, points, 'body', masks)
        self.normals = self.body.normals()


class Family:
    """The middle body and every shape change for one sex."""
    def __init__(self, base, sex):
        self.base, self.sex = base, sex
        lip = np.linalg.norm(base.target('mouth/mouth-lowerlip-volume-incr'), axis=1)
        top = np.linalg.norm(base.target('mouth/mouth-upperlip-volume-incr'), axis=1)
        lashes = np.unique([c[0] for s in 'lr' for k in '12' for f in base.groups[f'helper-{s}-eyelashes-{k}'] for c in f])
        d, _ = cKDTree(base.points[lashes]).query(base.points)
        self.masks = np.stack([np.maximum(lip / lip.max(), top / top.max()), np.clip(1 - d / 0.07, 0, 1)], 1)
        self.middle = Figure(base, sex, {}, self.masks)
        # The expressions need the body's size, so its skin is made again to pick them up.
        base.prepare_moves(PLAIN, self.middle.size)
        self.middle.body = bp.from_group(base, self.middle.points, 'body', self.masks)
        self.shapes = [Figure(base, sex, change, self.masks) for change in SHAPES]
        self.tree = cKDTree(self.middle.body.p)

    def changes(self, p, facing=None):
        """How each shape moves and turns these points, copied from the nearest skin."""
        distance, near = self.tree.query(p, k=8)
        pull = 1 / (distance + 0.0004) ** 2
        if facing is not None:
            # Skin that faces another way, like the other lip, doesn't count.
            pull = pull ** 2 * np.clip((self.middle.normals[near] * facing[:, None]).sum(2), 0.02, 1) ** 3
        pull /= pull.sum(1, keepdims=True)
        spread = lambda x: (x[near] * pull[:, :, None]).sum(1)
        return [(spread(s.body.p - self.middle.body.p), spread(s.normals - self.middle.normals), s.rest - self.middle.rest) for s in self.shapes]


def save(family, name, folder, p, uv, w, moves, normal, tris, picture, bumps, body=False):
    flip = np.array([-1, 1, 1])
    best = np.argsort(-w, 1)[:, :4]
    amount = np.take_along_axis(w, best, 1)
    amount = np.floor(amount / amount.sum(1, keepdims=True) * 255 + 0.5).astype(int)
    amount[:, 0] += 255 - amount.sum(1)
    changes = family.changes(p, normal if body else None)
    data = io.BytesIO()
    data.write(b'VBPM' + struct.pack('<iii', len(p), len(tris), len(BONES)))
    for x in (family.middle.rest * flip, p * flip, normal * flip, uv):
        data.write(x.astype('<f4').tobytes())
    data.write(best.astype(np.uint8).tobytes() + amount.astype(np.uint8).tobytes())
    data.write(tris[:, ::-1].astype('<u2').tobytes())
    data.write(struct.pack('<i', len(changes)))
    for move, turn, rest in changes:
        scale = max(np.abs(move).max() / 32767, 1e-9)
        data.write((rest * flip).astype('<f4').tobytes() + struct.pack('<f', scale))
        data.write(np.round(move * flip / scale).astype('<i2').tobytes())
        data.write(np.clip(np.round(turn * flip * 64), -127, 127).astype(np.int8).tobytes())
    if body:
        bp.write_moves(data, p, moves, normal, tris, flip)
    folder.mkdir(parents=True, exist_ok=True)
    (folder / f'{name}-model.bytes').write_bytes(data.getvalue())
    image = io.BytesIO()
    Image.fromarray(picture[::-1]).save(image, 'PNG', optimize=True)
    (folder / f'{name}-texture.bytes').write_bytes(image.getvalue())
    Image.fromarray(bumps[::-1]).save(folder / f'{name}-bumps.bytes', 'PNG', optimize=True)
    print(f'{name}: {len(p)} points, {len(tris)} triangles, model {len(data.getvalue()) // 1024} KB, texture {len(image.getvalue()) // 1024} KB', flush=True)


def lit(pieces):
    p, t, n = [], [], 0
    for kind, x in pieces:
        if kind == 'lash':
            continue
        p.append(x.p); t.append(x.tris + n); n += len(x.p)
    return np.concatenate(p), np.concatenate(t)


def paint(final, around, width, height, colour, look):
    """Fills a texture with the amounts `colour` works out for each piece, and makes the picture of its bumps."""
    masks = final[0][1].masks.shape[1]
    values = np.zeros((height, width, 7 + masks), np.float32)
    cover, part = np.zeros((height, width), bool), np.zeros((height, width), np.uint8)
    normals = []
    for i, (kind, x) in enumerate(final):
        nn = x.normals()
        # Light is measured on a body of real size, because the rays have a fixed length.
        if kind == 'lash':
            nn[:] = np.array([0, 0.5, 0.866])
        sky = bp.shade_by_rays(x.p * 1.9, nn, around[0] * 1.9, around[1], 40)
        normals.append(nn)
        if kind == 'lash':
            continue
        bp.paint_values(x, np.concatenate([x.p, x.base, sky[:, None], x.masks], 1), values, cover, part, i)
    image, high = np.zeros((height, width, 4)), np.zeros((height, width), np.float32)
    for i, (kind, _) in enumerate(final):
        here = cover & (part == i)
        if here.any():
            v = values[here].astype(float)
            image[here] = colour(kind, v[:, :3], v[:, 3:6], np.clip(v[:, 6], 0, 1), v[:, 7:])
            high[here] = bp.bump_height(kind, v[:, :3] * 1.9, v[:, 3:6], look, v[:, 7:])
    near = ndimage.distance_transform_edt(~cover, return_distances=False, return_indices=True)
    image = image[near[0], near[1]]
    bumps = bp.bump_picture(high, values[..., :3] * 1.9, part, cover)
    return (np.clip(image, 0, 1) * 255 + 0.5).astype(np.uint8), bumps, normals


def skin_amounts(p, b, light, masks, sex):
    p = p * 1.9
    y = b[:, 1]
    face, body = bp.face_map(p, b, masks, dict(sex=sex)), bp.body_map(p, b)
    dots = bp.dots
    bright = 1 + 0.05 * noise(p, 9) + 0.045 * noise(p, 38, 1) + 0.03 * noise(p, 120, 2) + 0.03 * noise(p, 420, 3)
    bright *= 1 - 0.13 * face['pores'] * dots(p, 760, 0.75, 3)
    bright *= 1 - 0.10 * face['under'] - 0.05 * face['socket'] - 0.05 * body['veins']
    bright *= 1 + face['lips'] * (0.12 * noise(p * [1, .12, .12], 1100, 16) + 0.06 * noise(p, 300, 17))
    light = np.maximum(light, 0.8 * face['corner'] * (1 - face['inside']))
    bright *= 0.42 + 0.58 * np.clip(light, 0, 1) ** 0.8
    # Folds are warmer than the rest.
    red = 0.10 + 0.16 * noise(p, 22, 14) + 0.10 * noise(p, 75, 15) + 0.30 * face['red'] + 0.22 * body['hands'] + 0.22 * body['elbow'] + 0.16 * face['under'] + 0.25 * (1 - light)
    red = np.maximum(np.clip(red, 0, 0.6), 0.60 * face['lips'])
    red = np.maximum(red, 0.7 * face['rim'] * (y < 7.27))
    bright, red = bright * (1 - 0.68 * face['inside']), np.maximum(red, face['inside'])
    hair = np.maximum(face['brows'], face['lid'] * (0.85 if sex == 'female' else 0.55))
    beard = np.clip(face['beard'] * (0.35 + 0.65 * face['bristle']), 0, 1)
    scalp = face['scalp'] * np.clip(0.8 + 0.25 * noise(p, 620, 6), 0, 1)
    alpha = np.where(hairline(b) > -0.05, 0.5 + 0.5 * scalp, 0.49 * beard)
    alpha = np.where((y < 6.0) | ((hairline(b) > -0.05) & (scalp <= 0.01)), 0, alpha)
    return np.stack([bright * 0.8, red, hair, alpha], 1)


def build_body(family, shirt, shorts, folder):
    base, sex, middle, masks = family.base, family.sex, family.middle, family.masks
    look = dict(sex=sex, shirt=shirt, shorts=SHORTS[sex][shorts])
    # The outfit code thinks in metres at full height, so build it on a taller copy and shrink it again.
    tall = 1.9
    top, legs, hidden = bp.make_outfit(base, middle.points * tall, masks, look)
    for x in (top, legs):
        x.p = x.p / tall
    skin = middle.body.clip(-hidden(middle.body.base))
    skin.p = skin.p * tall
    skin = bp.tuck(skin, hidden)
    skin.p = skin.p / tall
    pieces = [('skin', skin)]
    pieces += bp.add_face(base, middle.points * tall, masks)[0]
    for kind, x in pieces[1:]:
        x.p = x.p / tall
    pieces += [('shirt', top), ('shorts', legs)]
    around = lit(pieces)

    final = []
    for kind, x in pieces:
        if kind == 'skin':
            x = bp.arrange_skin(x)
        elif kind == 'shirt':
            sleeve = bp.SLEEVES[shirt]
            torso = x.clip(-bp.on_arm(x.base)) if sleeve else x
            final.append((kind, lay_around(torso, [0, torso.p[:, 2].mean()], (0.505, 0.775, 0.875, 0.9975))))
            for side, at in ((1, 0.88), (-1, 0.94)) if sleeve else ():
                arm = x.clip(np.where(x.base[:, 0] * side > 0, bp.on_arm(x.base), -1))
                # Turn the sleeve upright to wrap its texture around it.
                bone = BONES.index('UpperArm' + ('L' if side > 0 else 'R'))
                y = middle.rest[bone] - middle.rest[bone + 1]
                y /= np.linalg.norm(y)
                z = np.array([0, 0, 1]) - y * y[2]; z /= np.linalg.norm(z)
                turn = np.stack([np.cross(y, z), y, z])
                arm.p = (arm.p - middle.rest[bone]) @ turn.T
                # The arm is a little bent, so wrap around its middle at every height.
                y = arm.p[:, 1]
                steps = np.linspace(y.min(), y.max(), 24)
                bend = np.stack([np.interp(y, steps, [(lambda q: (q.min() + q.max()) / 2)(arm.p[np.argsort(np.abs(y - s))[:60], i]) for s in steps]) for i in (0, 2)], 1)
                arm.p[:, [0, 2]] -= bend
                arm.masks = np.concatenate([arm.masks, bend], 1)
                arm = lay_around(arm, [0, 0], (at, 0.775, at + 0.055, 0.9975))
                arm.p[:, [0, 2]] += arm.masks[:, -2:]
                arm.masks = arm.masks[:, :-2]
                arm.p = arm.p @ turn + middle.rest[bone]
                final.append(('sleeve', arm))
            continue
        elif kind == 'shorts':
            for half, at in ((x.clip(x.p[:, 0]), 0.505), (x.clip(-x.p[:, 0]), 0.755)):
                axis = half.p[half.base[:, 1] < half.base[:, 1].min() + 0.5].mean(0)
                final.append((kind, lay_around(half, [axis[0], axis[2]], (at, 0.6275, at + 0.24, 0.7725))))
            continue
        final.append((kind, x))

    def colour(kind, p, b, sky, m):
        one, none = np.ones(len(p)), np.zeros(len(p))
        shade = np.clip((0.45 + 0.55 * sky ** 0.9) * (1 + 0.03 * noise(p * 1.9, 500) + 0.03 * noise(p * 1.9, 60, 2)), 0, 1)
        if kind == 'skin':
            return skin_amounts(p, b, sky, m, sex)
        if kind in ('shirt', 'sleeve'):
            depth = np.clip((b[:, 2] + 1.0) / 3.2, 0, 1) * 0.85
            sleeve = bp.SLEEVES[shirt]
            edge = (bp.along_arm(b, sleeve) > sleeve[2] - 0.32) & (np.abs(b[:, 0]) > 1.9) if sleeve else none > 0
            return np.stack([np.clip(p[:, 0] / ACROSS / 2 + 0.5, 0, 1) if kind == 'shirt' else one * (p[:, 0].mean() > 0),
                             np.clip((p[:, 1] - LOW) / TALL, 0, 1), shade, np.where(edge, 1.0, depth)], 1)
        if kind == 'shorts':
            outside = np.abs(b[:, 0]) - np.interp(b[:, 1], [-8, -3.7, 0], [2.2, 1.6, 1.0])
            stripe = step(0.013, 0.011, np.abs(p[:, 2] + 0.003)) * step(0, 0.05, outside)
            length = look['shorts']
            return np.stack([stripe, step(length + 0.24, length + 0.20, b[:, 1]), shade, one], 1)
        if kind == 'teeth':
            return np.concatenate([bp.paint_tooth(m[:, 0], m[:, 1]), 0.1 * one[:, None]], 1)
        if kind == 'tongue':
            return np.concatenate([np.tile(bp.rgb('#a4524e'), (len(p), 1)) * (0.5 + 0.5 * sky)[:, None], 0.1 * one[:, None]], 1)
        bright, iris, pupil, red, dim = bp.eye_parts(b, m[:, 0])
        # Halfway bright is the eye's own colour.
        shown = np.where(iris > 0.5, bright * 0.5, 0.91) * (1 - 0.97 * pupil) * dim
        return np.stack([np.clip(shown, 0, 1), iris, one, red], 1)

    picture, bumps, normals = paint(final, around, bp.SIZE, bp.SIZE, colour, look)
    spot = [int(bp.LASH_SPOT[1] * bp.SIZE), int(bp.LASH_SPOT[0] * bp.SIZE)]
    picture[spot[0] - 24:spot[0] + 24, spot[1] - 24:spot[1] + 24] = [14, 11, 10, 25]
    p, uv, w, moves, normal, tris = bp.together(final, normals, 40000)
    save(family, f'{sex}-{shirt}-{shorts}', folder, p, uv, w, moves, normal, tris, picture, bumps, True)


def build_part(family, name, look, kinds, folder, triangles, size=512):
    """Hair, a hat or glasses. Drawn on its own, over any body."""
    middle, tall = family.middle, 1.9
    body = bp.from_group(family.base, middle.points * tall, 'body', family.masks)
    if look.get('glasses'):
        eyes = [bp.welded(family.base, middle.points * tall, f'helper-{s}-eye', family.masks).p for s in 'lr']
        pieces = bp.make_glasses(np.array([e.mean(0) * [1, 1, 0] + [0, 0, e[:, 2].max()] for e in eyes]), family.masks.shape[1])
    else:
        pieces = [x for x in bp.make_hair(body, look, 1) if x[0] in kinds]
    skull = body.pick((body.base[body.tris][:, :, 1] > 6).all(1))
    around = lit([('skin', skull)] + pieces)
    around = around[0] / tall, around[1]
    head = middle.rest[BONES.index('Head')]
    final = []
    for i, (kind, x) in enumerate(pieces):
        x.p = x.p / tall
        box = (0.01, 0.01 + 0.33 * min(i, 2), 0.99, 0.31 + 0.33 * min(i, 2)) if len(pieces) > 1 else (0.01, 0.01, 0.99, 0.99)
        if kind in ('lens', 'frame'):
            x.uv = np.tile([0.25 if kind == 'lens' else 0.75, 0.5], (len(x.p), 1)) + (x.p[:, :2] - x.p[:, :2].mean(0)) * 0.5
        elif kind == 'hair' and x.base[0, 0] < -90:
            x = lay_around(x, x.p[:, [0, 2]].mean(0), box)
        elif kind == 'band':
            x = lay_around(x, [0, head[2] + 0.01], box)
        else:
            x = lay_around(x, [0, head[2] + 0.01], box, polar=x.p[:, 1].mean())
        final.append((kind, x))

    def colour(kind, p, b, sky, m):
        one, none = np.ones(len(p)), np.zeros(len(p))
        if kind == 'hair':
            q = p * tall
            strands = 1 + 0.20 * bp.hair_lines(look, q, b) + 0.05 * noise(q, 60)
            if look.get('bun'):
                row = np.abs(np.sin(q[:, 0] * 330))
                strands = strands * (0.35 + 0.95 * row) * (1 + 0.3 * np.sin(q[:, 2] * 700 + np.sign(np.sin(q[:, 0] * 330))))
            return np.stack([strands * (0.45 + 0.6 * sky) * 0.65, none, one, one], 1)
        if kind in ('band', 'cap'):
            return np.stack([(0.5 + 0.5 * sky) * 0.65 * (1 + 0.04 * noise(p * tall, 400)), one, none, one], 1)
        return np.stack([one * 0.06, none, none, one], 1)

    picture, bumps, normals = paint(final, around, size, size, colour, look)
    p, uv, w, moves, normal, tris = bp.together(final, normals, triangles)
    save(family, name, folder, p, uv, w, moves, normal, tris, picture, bumps)


def build_hat(family, name, make, folder, size=1024):
    """A hat with colours of its own. Every part of it gets a square of the picture."""
    middle, tall = family.middle, 1.9
    body = bp.welded(family.base, middle.points * tall, 'body', family.masks)
    skull = body.pick((body.base[body.tris][:, :, 1] > 6).all(1))
    parts = make(hats.Head(body), 1)
    pieces = [(f'hat{i}', bp.loose(p, tris, 'Head', family.masks.shape[1])) for i, (p, tris, _) in enumerate(parts)]
    around = lit([('skin', skull)] + pieces)
    around = around[0] / tall, around[1]
    # The biggest part gets the top half. The others share the rest.
    big = max(range(len(pieces)), key=lambda i: np.ptp(pieces[i][1].p, 0).prod())
    others = [i for i in range(len(pieces)) if i != big]
    across = int(np.ceil(np.sqrt(len(others) * 2))) if others else 1
    down = int(np.ceil(len(others) / across)) if others else 1
    final = []
    for i, (kind, x) in enumerate(pieces):
        x.p = x.p / tall
        if i == big:
            box = (0.01, 0.51, 0.99, 0.99)
        else:
            k = others.index(i)
            wide, high = 1 / across, 0.5 / down
            box = (k % across * wide + 0.008, k // across * high + 0.008, (k % across + 1) * wide - 0.008, (k // across + 1) * high - 0.008)
        centre = (x.p.min(0) + x.p.max(0)) / 2
        size3 = np.ptp(x.p, 0)
        if size3.min() < 0.25 * np.median(size3):
            # Flat, like a fin. Both sides share the same area.
            wide = [k for k in range(3) if k != size3.argmin()]
            q = (x.p[:, wide] - x.p[:, wide].min(0)) / size3[wide]
            x.uv = np.array(box[:2]) + (0.1 + 0.8 * q) * (np.array(box[2:]) - box[:2])
            final.append((kind, x))
            continue
        tall_part = np.ptp(x.p[:, 1]) > 1.2 * np.ptp(x.p[:, [0, 2]], 0).max()
        final.append((kind, lay_around(x, centre[[0, 2]], box, polar=False if tall_part else centre[1])))

    def colour(kind, p, b, sky, m):
        c = np.asarray(parts[int(kind[3:])][2](p * tall), float)
        accent = c[:, 3] >= 1
        light = 0.45 + 0.55 * sky
        return np.stack([c[:, 0] * light, c[:, 1] * light, c[:, 2] * light, np.where(accent, 1, c[:, 3] * 0.7)], 1)

    picture, bumps, normals = paint(final, around, size, size, colour, {})
    offset, tris = 0, []
    for _, x in final:
        tris.append(x.tris + offset)
        offset += len(x.p)
    get = lambda k: np.concatenate([getattr(x, k) for _, x in final])
    save(family, name, folder, get('p'), get('uv'), get('w'), get('moves'), np.concatenate(normals), np.concatenate(tris), picture, bumps)


def everything(family, folder, wanted):
    sex = family.sex
    want = lambda name: not wanted or any(name.startswith(x) for x in wanted)
    for shirt in bp.SLEEVES:
        for shorts in SHORTS[sex]:
            if want(f'{sex}-{shirt}-{shorts}'):
                build_body(family, shirt, shorts, folder)
    for name, look in HAIR.items():
        look = dict(look, sex=sex)
        if want(f'{sex}-hair-{name}'):
            build_part(family, f'{sex}-hair-{name}', look, ('hair',), folder, 6000)
        # Under a cap, only the hair that shows below it.
        if want(f'{sex}-under-{name}') and name not in ('afro', 'mohawk'):
            build_part(family, f'{sex}-under-{name}', dict(look, cap='front', flat=0.3 if name == 'curly' else 0.5), ('hair',), folder, 3500)
    for style in BANDS:
        if want(f'{sex}-band-{style}'):
            build_part(family, f'{sex}-band-{style}', dict(sex=sex, hair=style, headband=True), ('band',), folder, 0, 64)
    for way in ('front', 'back'):
        if want(f'{sex}-cap-{way}'):
            build_part(family, f'{sex}-cap-{way}', dict(sex=sex, hair='buzz', cap=way, cap_gap=0.014), ('cap',), folder, 0, 256)
    for name, make in hats.HATS.items():
        if want(f'{sex}-hat-{name}'):
            build_hat(family, f'{sex}-hat-{name}', make, folder)
    if want(f'{sex}-glasses'):
        build_part(family, f'{sex}-glasses', dict(sex=sex, glasses=True), (), folder, 0, 32)


def digits(target):
    """The numbers for the shirts: ten pictures of 48 by 64, one under the other. Halfway bright is their dark edge."""
    from PIL import Image, ImageDraw, ImageFilter, ImageFont
    font = ImageFont.truetype('LiberationSans-Bold.ttf', 320)
    page = []
    for n in '0123456789':
        big = Image.new('L', (400, 500))
        ImageDraw.Draw(big).text((200, 250), n, font=font, fill=255, anchor='mm')
        picture = Image.new('L', (480, 640))
        wide = 230 if n == '1' else 330
        picture.paste(big.crop(big.getbbox()).resize((wide, 550), Image.LANCZOS), (240 - wide // 2, 45))
        small = picture.resize((240, 320), Image.LANCZOS)
        edge = small.filter(ImageFilter.MaxFilter(23)).filter(ImageFilter.GaussianBlur(2))
        both = np.maximum(np.asarray(edge) * 0.5, np.asarray(small))
        page.append(np.asarray(Image.fromarray(both.astype(np.uint8)).resize((48, 64), Image.LANCZOS)))
    (target / 'digits.bytes').write_bytes(np.concatenate(page).tobytes())


if __name__ == '__main__':
    data, target, names = Base(sys.argv[1]), Path(sys.argv[2]), sys.argv[3:]
    if not names or 'digits' in names:
        digits(target)
    for sex in ('male', 'female'):
        if not names or any(n.startswith(sex) for n in names):
            everything(Family(data, sex), target, names)
