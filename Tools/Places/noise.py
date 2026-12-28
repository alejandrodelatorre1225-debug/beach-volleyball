"""Noise and picture helpers shared by the painting scripts. Everything repeats at the edges unless it says otherwise."""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    a, b, t = np.asarray(a, np.float32), np.asarray(b, np.float32), np.asarray(t, np.float32)
    if t.ndim >= 2 and (a.ndim == 1 or a.ndim == 3 or b.ndim == 1 or b.ndim == 3):
        t = t[..., None]
    return a + (b - a) * t


def grid(size, wide=None):
    """u and v from 0 to 1. v goes up the picture, so the first row is the top."""
    wide = wide or size
    v, u = np.mgrid[0:size, 0:wide].astype(np.float32)
    return (u + 0.5) / wide, 1 - (v + 0.5) / size


def perlin(u, v, cells, seed, cells_v=None):
    """Smooth noise from about -0.7 to 0.7 that repeats over u and v from 0 to 1."""
    cells_v = cells_v or cells
    random = np.random.default_rng(seed)
    angle = random.random((cells_v, cells)) * 2 * np.pi
    gx, gy = np.cos(angle).astype(np.float32), np.sin(angle).astype(np.float32)
    x, y = u * cells, v * cells_v
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = x - x0, y - y0
    sx, sy = fx**3 * (fx * (fx * 6 - 15) + 10), fy**3 * (fy * (fy * 6 - 15) + 10)

    def corner(i, j):
        a, b = (y0 + j) % cells_v, (x0 + i) % cells
        return gx[a, b] * (fx - i) + gy[a, b] * (fy - j)
    top = corner(0, 0) * (1 - sx) + corner(1, 0) * sx
    return top * (1 - sy) + (corner(0, 1) * (1 - sx) + corner(1, 1) * sx) * sy


def layered(u, v, cells, layers, seed, gain=0.5, cells_v=None):
    """Several layers of noise, from broad to fine, from 0 to 1."""
    total, size, out = 0, 1, 0
    cells_v = cells_v or cells
    for i in range(layers):
        out = out + perlin(u, v, cells * 2**i, seed + i * 57, cells_v * 2**i) * size
        total += size
        size *= gain
    return np.clip(0.5 + out / total * 0.85, 0, 1)


def cells(size, count, seed, wide=None, count_x=None):
    """Distance to the nearest and second nearest of some scattered points, and which point it is."""
    wide = wide or size
    random = np.random.default_rng(seed)
    points = random.random((count, 2)) * [size, wide]
    around = np.concatenate([points + [i * size, j * wide] for i in (-1, 0, 1) for j in (-1, 0, 1)])
    from scipy.spatial import cKDTree
    tree = cKDTree(around)
    y, x = np.mgrid[0:size, 0:wide]
    near, which = tree.query(np.stack([y, x], -1).reshape(-1, 2) + 0.5, k=2, workers=-1)
    scale = np.sqrt(size * wide / count)
    return (near[:, 0].reshape(size, wide) / scale).astype(np.float32), (near[:, 1].reshape(size, wide) / scale).astype(np.float32), (which[:, 0] % count).reshape(size, wide)


def normals(height, strength, wrap=True):
    """Turns a height picture into the directions its surface faces. Green points up the picture, as Unity expects."""
    mode = 'wrap' if wrap else 'nearest'
    dx = ndimage.convolve1d(height, [0.5, 0, -0.5], 1, mode=mode)
    dy = ndimage.convolve1d(height, [0.5, 0, -0.5], 0, mode=mode)
    n = np.stack([-dx * strength, dy * strength, np.ones_like(height)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True) * 0.5 + 0.5


def shade(height, size, wrap=True):
    """Dips are darker, because less light gets into them. Around 0.5."""
    return np.clip(0.5 + (height - ndimage.gaussian_filter(height, size, mode='wrap' if wrap else 'nearest')), 0, 1)


class Saver:
    def __init__(self, folder):
        self.folder = Path(folder)
        self.folder.mkdir(parents=True, exist_ok=True)

    def __call__(self, name, picture, quality=93):
        """Pictures with transparency are PNG. The rest are JPG, which is much smaller."""
        random = np.random.default_rng(1)
        data = np.clip(picture * 255 + random.random(picture.shape), 0, 255).astype(np.uint8)
        image = Image.fromarray(data)
        if picture.shape[-1] == 4 :
            image.save(self.folder / (name + '.png'), compress_level=9)
        else:
            image.save(self.folder / (name + '.jpg'), quality=quality, subsampling=0)
        print(name, image.size, flush=True)
