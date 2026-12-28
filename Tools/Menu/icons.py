"""Draws the white icons on the menu's tiles, and cuts photos of the game to fit the two big tiles.

    python icons.py ../../Assets/Volleyball/Resources/Menu [play.jpg career.jpg]
"""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

S = 1024        # drawn big, saved at 256


def person(d, x, top, size, on=255):
    """Head and shoulders. The size is how wide the shoulders are."""
    r = size * 0.24
    d.ellipse([x - r, top, x + r, top + 2 * r], fill=on)
    y = top + 2.35 * r
    d.rounded_rectangle([x - size / 2, y, x + size / 2, y + size * 1.1], size * 0.42, fill=on)
    d.rectangle([x - size, y + size * 0.62, x + size, y + size * 1.3], fill=0)


def ball(d, x, y, r):
    d.ellipse([x - r, y - r, x + r, y + r], fill=255)
    w = int(r * 0.13)
    for k in range(3):
        a = k * 2 * math.pi / 3 - math.pi / 2
        # Curved seams from the middle to the edge.
        points = [(x + math.cos(a + t * 0.9) * r * t, y + math.sin(a + t * 0.9) * r * t) for t in [i / 30 for i in range(32)]]
        d.line(points, fill=0, width=w, joint='curve')
        points = [(x + math.cos(a + 0.95 + t * 0.75) * r * (0.35 + 0.7 * t), y + math.sin(a + 0.95 + t * 0.75) * r * (0.35 + 0.7 * t)) for t in [i / 30 for i in range(31)]]
        d.line(points, fill=0, width=w, joint='curve')


def solo(d):
    person(d, 400, 150, 520)
    d.ellipse([560, 500, 960, 900], fill=0)
    ball(d, 760, 700, 165)


def team(d):
    person(d, 690, 190, 440)
    d.rounded_rectangle([90, 400, 560, 1000], 200, fill=0)
    d.ellipse([200, 170, 510, 480], fill=0)
    person(d, 355, 220, 470)


def versus(d):
    person(d, 230, 270, 360)
    person(d, 794, 270, 360)
    for y in range(150, 860, 110):
        d.rounded_rectangle([490, y, 534, y + 66], 20, fill=255)


def pad(d):
    d.rounded_rectangle([110, 300, 914, 650], 170, fill=255)
    d.polygon([(130, 470), (90, 760), (170, 830), (260, 790), (380, 620)], fill=255)
    d.polygon([(894, 470), (934, 760), (854, 830), (764, 790), (644, 620)], fill=255)
    d.rounded_rectangle([225, 440, 395, 490], 14, fill=0)
    d.rounded_rectangle([285, 380, 335, 550], 14, fill=0)
    for x, y in ((715, 395), (715, 535), (645, 465), (785, 465)):
        d.ellipse([x - 34, y - 34, x + 34, y + 34], fill=0)


def gear(d):
    for k in range(8):
        a = k * math.pi / 4
        c, s = math.cos(a), math.sin(a)
        d.polygon([(512 + c * r - s * w, 512 + s * r + c * w) for r, w in ((250, -95), (425, -62), (425, 62), (250, 95))], fill=255)
    d.ellipse([202, 202, 822, 822], fill=255)
    d.ellipse([382, 382, 642, 642], fill=0)


def phone(d):
    d.rounded_rectangle([300, 90, 724, 934], 80, fill=255)
    d.rounded_rectangle([345, 190, 679, 800], 20, fill=0)
    d.ellipse([478, 830, 546, 898], fill=0)
    d.rounded_rectangle([440, 125, 584, 150], 12, fill=0)


def sound(d):
    d.polygon([(130, 390), (290, 390), (500, 200), (500, 824), (290, 634), (130, 634)], fill=255)
    for r in (150, 280, 410):
        d.arc([540 - r, 512 - r, 540 + r, 512 + r], -48, 48, fill=255, width=62)


def screen(d):
    for x, y, a, b in ((140, 220, 1, 1), (884, 220, -1, 1), (140, 804, 1, -1), (884, 804, -1, -1)):
        d.line([(x + a * 200, y), (x, y), (x, y + b * 180)], fill=255, width=78, joint='curve')
        for px, py in ((x, y), (x + a * 200, y), (x, y + b * 180)):
            d.ellipse([px - 38, py - 38, px + 38, py + 38], fill=255)


def player(d):
    person(d, 512, 110, 640)


def photo(source, target):
    """Cuts a picture to the tile, rounds its corners and darkens the bottom for the name."""
    wide, high = 960, 660
    image = Image.open(source).convert('RGB')
    scale = max(wide / image.width, high / image.height)
    image = image.resize((round(image.width * scale), round(image.height * scale)), Image.LANCZOS)
    x, y = (image.width - wide) // 2, (image.height - high) // 2
    image = image.crop((x, y, x + wide, y + high))
    fade = Image.linear_gradient('L').resize((wide, high)).point(lambda v: int(max(0, v - 95) / 160 * 225))
    image = Image.composite(Image.new('RGB', image.size, (7, 24, 43)), image, fade)
    round_ = Image.new('L', (wide * 2, high * 2))
    ImageDraw.Draw(round_).rounded_rectangle([0, 0, wide * 2 - 1, high * 2 - 1], 72, fill=255)
    image.putalpha(round_.resize((wide, high), Image.LANCZOS))
    image.save(target)


if __name__ == '__main__':
    folder = Path(sys.argv[1])
    folder.mkdir(parents=True, exist_ok=True)
    for draw in (solo, team, versus, pad, gear, phone, sound, screen, player):
        mask = Image.new('L', (S, S))
        draw(ImageDraw.Draw(mask))
        mask = mask.resize((256, 256), Image.LANCZOS)
        icon = Image.new('RGBA', (256, 256), (255, 255, 255, 0))
        icon.putalpha(mask)
        icon.save(folder / f'{draw.__name__}.png')
    # Goes from solid to clear, for the dark side of a page.
    fade = Image.new('RGBA', (256, 4), (255, 255, 255, 0))
    fade.putalpha(Image.frombytes('L', (256, 4), bytes(round(255 * (1 - t * t * (3 - 2 * t))) for t in (x / 255 for x in range(256))) * 4))
    fade.save(folder / 'fade.png')
    for name, source in zip(('play', 'career'), sys.argv[2:]):
        photo(source, folder / f'{name}.png')
