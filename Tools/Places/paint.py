"""Paints every picture the four courts use. Takes about three minutes.

    pip install numpy scipy pillow numba
    python paint.py ../../Assets/Volleyball/Resources/Places [picture ...]

Everything is drawn here, so there is nothing to credit. Names ending in _normal hold which way a surface faces.
"""
import sys

import numpy as np

import buildings
import ground
import plants
import sky
from noise import Saver, mix, normals, shade


def carved():
    color, _ = ground.rock(512, moss_amount=0.45, low=(0.33, 0.32, 0.27), high=(0.62, 0.60, 0.50))
    cut = buildings.carving(512)
    return np.clip(color * (0.55 + cut * 0.75)[..., None], 0, 1), normals(cut * 26 + color.mean(-1) * 8, 0.55)


BUSH = dict(seed=45, count=520, long=(60, 105), wide=0.62, tints=((36, 84, 26), (92, 146, 50)))
SURFACES = {
    'sand': ground.sand, 'grass': ground.grass, 'jungle_floor': ground.jungle_floor, 'rock': ground.rock,
    'mossy_rock': lambda: ground.rock(moss_amount=0.62), 'brick': ground.brick, 'pavers': ground.pavers, 'roof': ground.roof,
    'planks': ground.planks, 'thatch': ground.thatch, 'palm_bark': lambda: ground.bark(kind='palm'), 'oak_bark': ground.bark,
    'jungle_bark': lambda: ground.bark(1024, 'jungle'), 'treetops': ground.treetops, 'carved': carved,
}
PICTURES = {
    'prints': ground.footprints, 'ripples': ground.ripples, 'foam': ground.foam, 'spray': ground.spray,
    'sky_beach': sky.beach, 'sky_campus': sky.campus, 'sky_jungle': sky.jungle, 'sky_volcano': sky.volcano,
    'lava': ground.lava, 'lava_fall': ground.lava_fall,
    'palm_leaf': plants.palm, 'fern': plants.fern, 'banana': plants.banana, 'monstera': plants.monstera, 'vine': plants.vine,
    'oak_leaves': plants.cluster, 'bush': lambda: plants.cluster(**BUSH), 'hibiscus': lambda: plants.cluster(**BUSH, flowers=11),
    'jungle_leaves': lambda: plants.cluster(seed=46, count=420, long=(90, 170), wide=0.36, tints=((28, 74, 24), (86, 140, 44)), shape=0.7),
    'tuft': plants.tuft, 'dune_grass': lambda: plants.tuft(seed=55, count=90, tints=((92, 112, 50), (186, 182, 112)), wide=6.5, spread=0.8),
    'window': buildings.window, 'door': buildings.door, 'clock': buildings.clock, 'banner': buildings.banner, 'waterfall': buildings.waterfall, 'shaft': buildings.shaft,
}


def main(folder, names):
    save = Saver(folder)
    for name, make in SURFACES.items():
        if not names or name in names:
            color, facing = make()
            save(name, color)
            save(name + '_normal', facing)
    for name, make in PICTURES.items():
        if not names or name in names:
            save(name, make())


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2:])
