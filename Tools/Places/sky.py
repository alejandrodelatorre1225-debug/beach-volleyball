"""Paints the skies. The clouds are walked through step by step, with sunlight finding its way in, like in films."""
import numpy as np
from numba import njit, prange
from scipy import ndimage

from noise import smooth

WIDE, HIGH = 4096, 2048


def volume(size, cells, seed):
    """A block of soft noise that repeats in every direction."""
    random = np.random.default_rng(seed)
    out, total, power = np.zeros((size,) * 3, np.float32), 0, 1
    while cells < size:
        block = random.random((cells,) * 3).astype(np.float32)
        big = ndimage.zoom(np.pad(block, 3, mode='wrap'), size / cells, order=3, mode='nearest', grid_mode=True)
        cut = int(3 * size / cells)
        out += big[cut:cut + size, cut:cut + size, cut:cut + size] * power
        total, power, cells = total + power, power * 0.5, cells * 2
    out /= total
    return (out - out.mean()) / out.std()


@njit(fastmath=True)
def look(block, x, y, z):
    n = block.shape[0]
    x0, y0, z0 = np.floor(x), np.floor(y), np.floor(z)
    fx, fy, fz = x - x0, y - y0, z - z0
    a, b, c = int(x0) % n, int(y0) % n, int(z0) % n
    a1, b1, c1 = (a + 1) % n, (b + 1) % n, (c + 1) % n
    p = (block[a, b, c] * (1 - fz) + block[a, b, c1] * fz) * (1 - fy) + (block[a, b1, c] * (1 - fz) + block[a, b1, c1] * fz) * fy
    q = (block[a1, b, c] * (1 - fz) + block[a1, b, c1] * fz) * (1 - fy) + (block[a1, b1, c] * (1 - fz) + block[a1, b1, c1] * fz) * fy
    return p * (1 - fx) + q * fx


@njit(fastmath=True)
def density(broad, fine, x, y, z, low, high, cover, size):
    """How thick the cloud is at a spot, in kilometres. Flat underneath and billowing on top."""
    h = (y - low) / (high - low)
    if h <= 0 or h >= 1:
        return 0.0
    base = look(broad, x / size * 20, 3.0, z / size * 20) * 0.62 + look(broad, x / size * 46, y / size * 46, z / size * 46) * 0.5
    shape = min(h / 0.1, 1.0) * (1 - h) ** 0.55
    d = base + cover - (1 - shape) * 2.1
    if d <= -0.25:
        return 0.0
    d -= max(0.0, 1.1 - abs(look(fine, x * 22, y * 22, z * 22))) * 0.34 + max(0.0, 1.0 - abs(look(fine, x * 60, y * 60, z * 60))) * 0.16 + max(0.0, 1.0 - abs(look(fine, x * 150, y * 150, z * 150))) * 0.07
    return max(0.0, min(d * 1.5, 1.0))


@njit(parallel=True, fastmath=True)
def march(broad, fine, sun, low, high, cover, size, wide, tall, steps):
    """Returns how much of each direction is cloud, how much sun reaches it, how much sky light, and how far away it is."""
    out = np.zeros((tall, wide, 4), np.float32)
    for j in prange(tall):
        pitch = (tall - j - 0.5) / tall * np.pi / 2
        dy, flat = np.sin(pitch), np.cos(pitch)
        if dy < 0.008:
            continue
        for i in range(wide):
            turn = (0.5 - (i + 0.5) / wide) * 2 * np.pi
            dx, dz = np.cos(turn) * flat, np.sin(turn) * flat
            start, end = low / dy, high / dy
            if start > 60:
                continue
            end = min(end, start + 6)
            step = (end - start) / steps
            seen, light, sky, away = 1.0, 0.0, 0.0, 0.0
            t = start + step * ((i * 0.7548 + j * 0.5698) % 1.0)
            along = dx * sun[0] + dy * sun[1] + dz * sun[2]
            forward = 0.75 + 0.9 * max(along, 0.0) ** 6
            for _ in range(steps):
                x, y, z = dx * t, dy * t, dz * t
                d = density(broad, fine, x, y, z, low, high, cover, size)
                if d > 0.01:
                    depth = 0.0
                    s = 0.03
                    for k in range(5):
                        depth += density(broad, fine, x + sun[0] * s, y + sun[1] * s, z + sun[2] * s, low, high, cover, size) * s
                        s *= 1.75
                    through = np.exp(-depth * 11) * 0.72 + np.exp(-depth * 2.2) * 0.28
                    edge = 1 - np.exp(-d * 9)
                    here = 1 - np.exp(-d * step * 34)
                    light += seen * here * through * forward * (0.45 + 0.55 * edge)
                    h = (y - low) / (high - low)
                    sky += seen * here * (0.45 + 0.55 * h)
                    away += seen * here * t
                    seen *= 1 - here
                    if seen < 0.01:
                        break
                t += step
            cloud = 1 - seen
            if cloud > 0:
                out[j, i, 0], out[j, i, 1], out[j, i, 2], out[j, i, 3] = cloud, light / cloud, sky / cloud, away / cloud
    return out


def paint(sun, zenith, middle, horizon, glow, cover=0.0, low=0.9, high=2.1, size=9.0, seed=5, lit=(1.0, 0.965, 0.90), shadow=(0.60, 0.69, 0.82), steps=170, wisps=0.35, haze=16.0):
    """A whole wrap-around sky, with the first row straight up. Everything below the horizon is the horizon's color."""
    sun = np.array(sun, np.float64)
    sun /= np.linalg.norm(sun)
    row = (0.5 - (np.arange(HIGH) + 0.5) / HIGH) * np.pi
    turn = (0.5 - (np.arange(WIDE) + 0.5) / WIDE) * 2 * np.pi
    up = np.sin(row)[:, None].astype(np.float32)
    flat = np.cos(row)[:, None]
    direction = np.stack(np.broadcast_arrays(np.cos(turn) * flat, up, np.sin(turn) * flat), -1).astype(np.float32)
    toward = np.clip(direction @ sun.astype(np.float32), 0, 1)

    zenith, middle, horizon, glow = (np.array(c, np.float32) for c in (zenith, middle, horizon, glow))
    e = np.clip(up, 0, 1)
    color = horizon + (middle - horizon) * (1 - np.exp(-e * 7.5))[..., None]
    color = color + (zenith - color) * (smooth(0.12, 0.95, e) ** 0.8)[..., None]
    color = np.broadcast_to(color, direction.shape).copy()
    color += glow * (toward**5 * 0.10 + toward**40 * 0.18 + toward**600 * 0.8)[..., None]

    broad, fine = volume(64, 4, seed), volume(64, 4, seed + 9)
    # High, thin clouds first.
    if wisps > 0:
        s = 1.0 / np.clip(up + 0.1, 0.05, None)
        x, z = direction[..., 0] * s, direction[..., 2] * s
        flat_noise = lambda a, b, k: ndimage.map_coordinates(broad[k], [(a * 64) % 64, (b * 64) % 64], order=1, mode='grid-wrap')
        thin = flat_noise(x * 0.10 + flat_noise(x * 0.05, z * 0.05, 9) * 0.03, z * 0.32, 20) + flat_noise(x * 0.35, z * 1.4, 40) * 0.5
        thin = smooth(0.2, 2.2, thin) * smooth(0.05, 0.35, up) * wisps
        color += (np.array([1, 1, 1], np.float32) - color) * thin[..., None]

    half = march(broad, fine, sun, low, high, cover, size, WIDE, HIGH // 2, steps)
    big = np.stack([ndimage.gaussian_filter(half[..., k], 0.6, mode=('nearest', 'wrap')) for k in range(4)], -1)
    cloud, light, sky, away = (big[..., k] for k in range(4))
    lit, shadow = np.array(lit, np.float32), np.array(shadow, np.float32)
    shaded = shadow * (0.72 + 0.42 * sky)[..., None] + lit * np.clip(light * 1.2, 0, 1.4)[..., None]
    shaded = shaded / (1 + np.clip(shaded - 0.8, 0, None) * 0.75)
    upper = color[:HIGH // 2]
    far = (1 - np.exp(-np.clip(away, 0, None) / haze))[..., None]
    shaded = shaded + (upper - shaded) * far
    color[:HIGH // 2] = upper + (shaded - upper) * (cloud * smooth(0.005, 0.05, up[:HIGH // 2]))[..., None]
    return np.clip(color, 0, 1)


def beach():
    return paint((0.42, 0.66, -0.40), (0.05, 0.26, 0.66), (0.24, 0.58, 0.90), (0.70, 0.88, 0.96), (1.0, 0.90, 0.70), cover=-0.06, low=0.8, high=2.3, size=8.0, seed=5)


def campus():
    """A mild autumn afternoon with small, scattered clouds."""
    return paint((0.62, 0.58, -0.46), (0.10, 0.30, 0.64), (0.36, 0.62, 0.88), (0.84, 0.90, 0.93), (1.0, 0.86, 0.62), cover=-0.22, low=1.0, high=1.9, size=7.0, seed=21, wisps=0.5, haze=20.0)


def volcano():
    """Evening over the crater, with ash clouds lit from below."""
    return paint((0.22, 0.86, -0.40), (0.13, 0.10, 0.20), (0.42, 0.20, 0.22), (0.80, 0.38, 0.20), (1.0, 0.62, 0.32), cover=0.42, low=0.6, high=2.4, size=8.0, seed=47,
                 lit=(1.0, 0.60, 0.40), shadow=(0.30, 0.18, 0.20), wisps=0.0, haze=10.0)


def jungle():
    """Bright, humid air with tall clouds building up over the hills."""
    return paint((0.30, 0.80, -0.36), (0.20, 0.44, 0.66), (0.52, 0.74, 0.84), (0.86, 0.93, 0.88), (1.0, 0.95, 0.76), cover=0.30, low=0.7, high=2.6, size=9.0, seed=33, wisps=0.2, haze=9.0)
