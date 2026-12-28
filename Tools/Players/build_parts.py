"""Builds the parts that the "create a player" screen mixes: bodies in each outfit, hair, hats and glasses.

    python build_parts.py <makehuman checkout> <output folder> [part ...]

Bodies are one metre tall and carry shape changes (slim, strong and face shapes) that the game blends in.
Nothing here has a final colour. Textures hold amounts, and the game mixes in the chosen colours:
  body, left half     red: brightness, green: redness of lips and cheeks, blue: brows and lashes,
                      alpha: beard (0 to 0.5) or hair under the skin of the scalp (0.5 to 1)
  body, shirt area    red: across the body, green: up the body, blue: brightness, alpha: depth, or above 0.9 for trim
  body, shorts area   red: side stripe, green: hem, blue: brightness
  body, eyes          red: brightness, green: iris
  hair, hats, glasses red: brightness, green: accent colour, blue: hair colour
"""
import io, struct, sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

import build_players as bp
from build_players import BONES, Base, blend, hairline, lay_around, noise, step

PLAIN = {'african': 1 / 3, 'asian': 1 / 3, 'caucasian': 1 / 3}
MIDDLE = dict(muscle=0.74, weight=0.45, tall=0.15, face=PLAIN)
# Each one is the middle body with something changed. The order is also in Core/PlayerParts.cs.
SHAPES = [
    dict(muscle=0.50, weight=0.30),
    dict(muscle=1.0, weight=0.62),
    dict(face={'african': 1.0}),
    dict(face={'asian': 1.0}),
    dict(face={'caucasian': 1.0}),
    dict(details={'head/head-square': 0.8, 'chin/chin-width-incr': 0.7}),
    dict(details={'head/head-oval': 0.8, 'chin/chin-width-decr': 0.6}),
    dict(details={'nose/nose-scale-vert-incr': 0.5, 'nose/nose-scale-horiz-incr': 0.6}),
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
        self.points = points
        joint = {k: points[v].mean(0) for k, v in base.joints.items()}
        at = lambda name: joint[name + '____head']
        middle = lambda name: (at(name + '.L') + at(name + '.R')) / 2
        bones = {'Pelvis': middle('upperleg01'), 'Spine': at('spine04'), 'Chest': at('spine02'), 'Neck': at('neck01'), 'Head': at('head')}
        for s in 'LR':
            for bone, name in bp.JOINTS.items():
                bones[bone + s] = at(f'{name}.{s}')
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


def save(family, name, folder, p, uv, w, normal, tris, picture, bumps, body=False):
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
    folder.mkdir(parents=True, exist_ok=True)
    (folder / f'{name}-model.bytes').write_bytes(data.getvalue())
    image = io.BytesIO()
    Image.fromarray(picture[::-1]).save(image, 'PNG', optimize=True)
    (folder / f'{name}-texture.bytes').write_bytes(image.getvalue())
    Image.fromarray(bumps[::-1]).save(folder / f'{name}-bumps.bytes', 'PNG', optimize=True)
    print(f'{name}: {len(p)} points, {len(tris)} triangles, model {len(data.getvalue()) // 1024} KB, texture {len(image.getvalue()) // 1024} KB', flush=True)


def lit(pieces):
    p, t, n = [], [], 0
    for _, x in pieces:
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
        sky = bp.shade_by_rays(x.p * 1.9, nn, around[0] * 1.9, around[1], 40)
        normals.append(nn)
        bp.paint_values(x, np.concatenate([x.p, x.base, sky[:, None], x.masks], 1), values, cover, part, i)
    image, high = np.zeros((height, width, 4)), np.zeros((height, width), np.float32)
    for i, (kind, _) in enumerate(final):
        here = cover & (part == i)
        if here.any():
            v = values[here].astype(float)
            image[here] = colour(kind, v[:, :3], v[:, 3:6], np.clip(v[:, 6], 0, 1), v[:, 7:])
            high[here] = bp.bump_height(kind, v[:, :3] * 1.9, v[:, 3:6], look)
    near = ndimage.distance_transform_edt(~cover, return_distances=False, return_indices=True)
    image = image[near[0], near[1]]
    bumps = bp.bump_picture(high, values[..., :3] * 1.9, part, cover)
    return (np.clip(image, 0, 1) * 255 + 0.5).astype(np.uint8), bumps, normals


def skin_amounts(p, b, light, masks, sex):
    p = p * 1.9
    x, y, z = np.abs(b[:, 0]), b[:, 1], b[:, 2]
    near = lambda cx, cy, cz, r: np.exp(-((x - cx) ** 2 + (y - cy) ** 2 + (z - cz) ** 2) / (r * r))
    bright = (1 + 0.045 * noise(p, 9) + 0.035 * noise(p, 40, 1) + 0.03 * noise(p, 220, 2)) * (0.50 + 0.50 * light ** 0.8)
    red = 0.25 * near(0.42, 6.98, 1.25, 0.24) + 0.25 * near(0, 6.98, 1.75, 0.16) + 0.35 * near(0.85, 7.17, 0.25, 0.25) + 0.25 * step(4.05, 4.6, x)
    inside, corner_of_lips = bp.mouth(b)
    lips = np.maximum(masks[:, 0], corner_of_lips)
    bright = np.maximum(bright, 0.85 * corner_of_lips) * (1 - 0.65 * inside)
    red = np.maximum(np.maximum(red, step(0.30, 0.62, lips) * 0.9), inside * 0.9)
    t = np.clip((x - 0.10) / 0.42, 0, 1)
    arch = 7.445 + 0.075 * np.sin(t * 2.2) - 0.03 * t
    thick = (0.045 if sex == 'male' else 0.030) * (1 - 0.65 * t ** 2)
    brows = step(1.25, 0.65, np.abs(y - arch) / thick) * step(0.07, 0.13, x) * step(0.55, 0.47, x) * step(0.9, 1.1, z)
    grain = np.clip(0.75 + 0.35 * noise(p * [2.2, .6, 1], 320, 4), 0, 1)
    hair = np.maximum(brows * grain * 0.9, step(0.45, 0.85, masks[:, 1]) * (0.8 if sex == 'female' else 0.5))
    top = np.interp(z, [0.3, 0.55, 0.8, 1.05, 1.3, 1.5], [7.20, 7.10, 6.84, 6.66, 6.60, 6.68])
    low = 6.14 + 0.38 * np.clip(1.15 - z, 0, 1)
    jaw = step(-0.03, 0.10, top - y) * step(-0.03, 0.12, y - low) * step(0.36, 0.48, z) * step(0.72, 0.69, x)
    lip_top = step(0.27, 0.21, x) * step(6.66, 6.70, y) * step(6.83, 6.79, y) * step(1.3, 1.4, z)
    corner = np.exp(-((x - 0.25) / 0.045) ** 2) * step(6.80, 6.74, y) * step(6.4, 6.5, y) * step(1.2, 1.3, z)
    beard = np.maximum(np.maximum(jaw, lip_top), corner) * (1 - step(0.18, 0.42, lips)) * np.clip(grain, 0.35, 1)
    scalp = step(-0.03, 0.10, hairline(b)) * step(6.4, 6.6, y) * np.clip(0.8 + 0.25 * noise(p, 420, 6), 0, 1)
    alpha = np.where(hairline(b) > -0.03, 0.5 + 0.5 * scalp, 0.49 * beard)
    alpha = np.where((y < 6.0) | ((hairline(b) > -0.03) & (scalp <= 0.01)), 0, alpha)
    return np.stack([bright * 0.8, red, hair, alpha], 1)


def build_body(family, shirt, shorts, folder):
    base, sex, middle, masks = family.base, family.sex, family.middle, family.masks
    look = dict(sex=sex, shirt=shirt, shorts=SHORTS[sex][shorts])
    # The outfit code thinks in metres at full height, so build it on a taller copy and shrink it again.
    tall = 1.9
    top, legs, hidden = bp.make_outfit(base, middle.points * tall, masks, look)
    for x in (top, legs):
        x.p = x.p / tall
    pieces = [('skin', middle.body.clip(-hidden(middle.body.base)))]
    eyes = {}
    for s in 'lr':
        eye = bp.welded(base, middle.points, f'helper-{s}-eye', masks)
        eye.w[:] = np.eye(len(BONES))[BONES.index('Head')]
        eyes['eye' + s] = eye.p.mean(0) * [1, 1, 0] + [0, 0, eye.p[:, 2].max()]
        pieces.append(('eye' + s, eye))
    pieces += [('shirt', top), ('shorts', legs)]
    around = lit(pieces)

    final = []
    for kind, x in pieces:
        if kind == 'skin':
            x.uv = x.uv * [0.5, 1]
        elif kind == 'shirt':
            sleeve = bp.SLEEVES[shirt]
            torso = x.clip(-bp.on_arm(x.base)) if sleeve else x
            final.append((kind, lay_around(torso, [0, torso.p[:, 2].mean()], (0.505, 0.55, 0.875, 0.995))))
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
                arm = lay_around(arm, [0, 0], (at, 0.55, at + 0.055, 0.995))
                arm.p[:, [0, 2]] += arm.masks[:, -2:]
                arm.masks = arm.masks[:, :-2]
                arm.p = arm.p @ turn + middle.rest[bone]
                final.append(('sleeve', arm))
            continue
        elif kind == 'shorts':
            for half, at in ((x.clip(x.p[:, 0]), 0.505), (x.clip(-x.p[:, 0]), 0.755)):
                axis = half.p[half.base[:, 1] < half.base[:, 1].min() + 0.5].mean(0)
                final.append((kind, lay_around(half, [axis[0], axis[2]], (at, 0.255, at + 0.24, 0.545))))
            continue
        else:
            q = x.p - x.p.min(0)
            x.uv = q[:, :2] / q[:, :2].max() * [0.055, 0.11] + [0.88 if kind == 'eyel' else 0.94, 0.13]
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
        c = eyes[kind]
        q = (p - c) * 1.9
        d = np.hypot(q[:, 0], q[:, 1])
        iris = step(0.0066, 0.0060, d)
        bright = blend(np.full((len(p), 1), 0.92), 0.45, iris)
        bright = blend(bright, (0.9 + 0.3 * noise(p * [1.9, 1.9, 0], 900))[:, None], step(0.0058, 0.0052, d))
        bright = blend(bright, 0.02, step(0.0027, 0.0022, d))
        glint = step(0.0013, 0.0008, np.hypot(q[:, 0] - 0.0016, q[:, 1] - 0.0022))
        bright = blend(bright, 1.0, glint)[:, 0] * np.interp(q[:, 1], [-0.006, 0.002, 0.007], [1, 0.95, 0.5])
        return np.stack([bright, iris * (1 - glint), none, one], 1)

    picture, bumps, normals = paint(final, around, bp.SIZE * 2, bp.SIZE, colour, look)
    p, uv, w, normal, tris = bp.together(final, normals, 34000)
    save(family, f'{sex}-{shirt}-{shorts}', folder, p, uv, w, normal, tris, picture, bumps, True)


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
            q, along = p * tall, [1, .3, .3] if look['hair'] not in ('curly', 'afro') else [1, 1, 1]
            strands = 1 + 0.22 * noise(q * along, 420, 3) + 0.16 * noise(q * along, 170) + 0.05 * noise(q, 60)
            if look.get('bun'):
                row = np.abs(np.sin(q[:, 0] * 330))
                strands = strands * (0.35 + 0.95 * row) * (1 + 0.3 * np.sin(q[:, 2] * 700 + np.sign(np.sin(q[:, 0] * 330))))
            return np.stack([strands * (0.45 + 0.6 * sky) * 0.65, none, one, one], 1)
        if kind in ('band', 'cap'):
            return np.stack([(0.5 + 0.5 * sky) * 0.65 * (1 + 0.04 * noise(p * tall, 400)), one, none, one], 1)
        return np.stack([one * 0.06, none, none, one], 1)

    picture, bumps, normals = paint(final, around, size, size, colour, look)
    p, uv, w, normal, tris = bp.together(final, normals, triangles)
    save(family, name, folder, p, uv, w, normal, tris, picture, bumps)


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
