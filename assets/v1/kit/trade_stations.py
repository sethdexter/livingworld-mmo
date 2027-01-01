"""Make trade stations with the kit mesh writer.

Usage `python trade_stations.py <output kit directory>`.
The output kit.json must already exist.
"""
import ast
import base64
import json
import math
import os
from pathlib import Path
import shutil
import sys

import numpy as np

SRC = Path(__file__).resolve().parent
OUT = Path(sys.argv[1]).resolve()
source = SRC / 'build_kit.py'
tree = ast.parse(source.read_text(encoding='utf-8'))
names = {'Mesh', 'MATS', 'TWO_SIDED', 'prism', 'limb', 'tbl'}
tree.body = [n for n in tree.body if getattr(n, 'name', None) in names or
             isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') in names]
exec(compile(tree, str(source), 'exec'))
SUB = 50.0
MATS['wax'] = ('chandler_beeswax.png', .55, 0)
MATS['tallow'] = ('chandler_tallow.png', .55, 0)
TWO_SIDED.update(('wax', 'tallow'))


class TradeMesh(Mesh):
    def box(self, lo, hi, mat):
        start = len(self.prims.get(mat, {}).get('pos', []))
        super().box(lo, hi, mat)
        if mat not in ('planks', 'blackoak'):
            return
        part = self.prims[mat]
        long = int(np.argmax(np.subtract(hi, lo)))
        tile = MATS[mat][1]
        for i in range(start, len(part['pos'])):
            p, n = part['pos'][i], part['nrm'][i]
            normal = int(np.argmax(np.abs(n)))
            if normal == long:
                a, b = [k for k in range(3) if k != long]
                part['uv'][i] = (p[a] / tile, p[b] / tile)
            else:
                across = next(k for k in range(3) if k not in (long, normal))
                part['uv'][i] = (p[across] / tile, -p[long] / tile)


def potter_kiln():
    m = TradeMesh()
    m.box((-.85, 0, -.7), (.85, .22, .7), 'stone')
    m.box((-.8, .22, -.7), (-.48, .7, .65), 'brick')
    m.box((.48, .22, -.7), (.8, .7, .65), 'brick')
    m.box((-.48, .22, -.7), (.48, .7, -.4), 'brick')
    m.box((-.47, .24, -.38), (.47, .27, .55), 'window')
    prism(m, 0, -.03, .78, .7, .98, 'brick', 10, .63)
    prism(m, 0, -.03, .63, .98, 1.2, 'brick', 10, .32)
    m.box((-.19, 1.12, -.58), (.19, 1.85, -.22), 'brick')
    m.box((-.23, 1.8, -.62), (.23, 1.9, -.18), 'stone')
    return m


def potter_wheel():
    m = TradeMesh()
    m.box((-.42, 0, -.42), (.42, .1, .42), 'planks')
    prism(m, 0, 0, .34, .12, .2, 'blackoak', 10)
    prism(m, 0, 0, .06, .2, .76, 'wrought', 7)
    prism(m, 0, 0, .27, .72, .79, 'planks', 10)
    prism(m, 0, 0, .105, .79, .97, 'brick', 8, .14)
    return m


def millstones():
    m = TradeMesh()
    m.box((-.8, 0, -.8), (.8, .24, .8), 'blackoak')
    m.box((-.72, .24, -.72), (.72, .48, .72), 'planks')
    prism(m, 0, 0, .66, .48, .68, 'stone', 12)
    prism(m, 0, 0, .64, .69, .93, 'rock', 12, .59)
    prism(m, 0, 0, .12, .93, .945, 'dark', 8)
    for x in (-.52, .52):
        m.box((x-.045, .46, -.63), (x+.045, 1.58, -.53), 'planks')
    m.box((-.55, 1.22, -.63), (.55, 1.31, -.53), 'planks')
    prism(m, 0, -.38, .12, 1.02, 1.38, 'planks', 4, .38)
    return m


def cobbler_bench():
    m = TradeMesh()
    tbl(m, -.75, .75, -.38, .38, .78)
    m.box((-.7, .22, -.28), (.7, .28, .28), 'planks')
    for x in (-.4, .02):
        m.box((x-.1, .78, -.18), (x+.1, .8, .2), 'hide')
        m.box((x-.075, .8, -.12), (x+.075, .93, .04), 'planks')
        m.box((x-.07, .8, .02), (x+.07, .87, .17), 'planks')
    limb(m, [(.35, .81, -.13), (.56, .82, .13)], [.02, .013], 'planks', 5)
    return m


def joiner_bench():
    m = TradeMesh()
    tbl(m, -1, 1, -.43, .43, .87, .11)
    m.box((-.9, .22, -.3), (.9, .3, .3), 'planks')
    m.box((-.91, .63, .4), (-.55, .88, .56), 'blackoak')
    limb(m, [(-.73, .72, .48), (-.73, .72, .72)], [.025, .025], 'wrought', 6)
    limb(m, [(-.73, .57, .72), (-.73, .87, .72)], [.024, .024], 'planks', 6)
    m.box((-.38, .87, -.26), (.65, .92, .1), 'planks')
    m.box((.14, .92, -.2), (.4, .99, -.06), 'blackoak')
    return m


def chandler_station():
    m = TradeMesh()
    tbl(m, -.88, .88, -.43, .43, .82)
    for x in (-.8, .8):
        m.box((x-.035, .82, -.4), (x+.035, 1.55, -.33), 'planks')
    m.box((-.86, 1.48, -.42), (.86, 1.57, -.31), 'planks')
    for i in range(5):
        x = -.55 + i * .27
        limb(m, [(x, 1.49, -.36), (x, 1.26, -.36)], [.007, .007], 'thatch', 4)
        prism(m, x, -.36, .025, .99, 1.26, 'wax', 7, .021)
    prism(m, -.49, .04, .19, .82, 1.08, 'wrought', 9)
    prism(m, -.49, .04, .17, 1.08, 1.085, 'wax', 9)
    m.box((-.14, .82, -.18), (.72, .88, .29), 'blackoak')
    for x in (.0, .2, .4, .6):
        prism(m, x, .06, .055, .88, 1.02, 'lead', 7)
        prism(m, x, .06, .03, 1.02, 1.023, 'dark', 7)
    return m


def nail_pile():
    m = TradeMesh()
    rng = np.random.default_rng(42)
    for i in range(36):
        a = rng.uniform(0, 2 * math.pi)
        radius = math.sqrt(rng.random())
        x, z = .115 * radius * math.cos(a), .08 * radius * math.sin(a)
        y = .009 + .038 * (1 - radius) + rng.uniform(0, .012)
        angle = rng.uniform(0, 2 * math.pi)
        dx, dz = math.cos(angle), math.sin(angle)
        length = rng.uniform(.065, .095)
        tip = (x - dx * length / 2, y, z - dz * length / 2)
        head = (x + dx * length / 2, y + .002, z + dz * length / 2)
        neck = (head[0] - dx * .004, head[1], head[2] - dz * .004)
        limb(m, [tip, neck], [.001, .005], 'wrought', 4)
        limb(m, [neck, head], [.012, .011], 'iron', 4)
        axis = np.array(head) - neck
        axis /= np.linalg.norm(axis)
        side = np.cross(axis, (.3, .2, .93))
        side /= np.linalg.norm(side)
        up = np.cross(axis, side)
        m.poly([np.array(head) + .011 * (side * math.cos(k * math.pi / 2) +
                up * math.sin(k * math.pi / 2)) for k in range(4)], 'iron', neck)
    return m


STATIONS = {
    'potter_kiln': (potter_kiln, 'Brick pottery kiln', 1.5),
    'potter_wheel': (potter_wheel, 'Foot driven potter wheel', .85),
    'millstones': (millstones, 'Millstones and grain hopper', 1.05),
    'cobbler_bench': (cobbler_bench, 'Cobbler bench with wooden shoe lasts', .85),
    'joiner_bench': (joiner_bench, 'Joiner bench with vise and plank', .95),
    'chandler_station': (chandler_station, 'Chandler bench with moulds, kettle and hanging candles', .95),
}
DECOR = {'nail_pile': (nail_pile, 'A loose pile of hand forged square iron nails')}


def insert_section(text, section, entries):
    marker = '"' + section + '": {'
    start = text.index(marker) + len(marker)
    newline = '\r\n' if '\r\n' in text else '\n'
    additions = ''.join(newline + '  ' + json.dumps(k) + ': ' +
                        json.dumps(v, ensure_ascii=False) + ',' for k, v in entries.items())
    return text[:start] + additions + text[start:]


if __name__ == '__main__':
    path = OUT / 'kit.json'
    text = path.read_bytes().decode('utf-8')
    kit = json.loads(text)
    props, spots, materials = {}, {}, {}
    for name, (make, desc, distance) in STATIONS.items():
        mesh = make()
        assert mesh.tris() > 0
        file = 'prop_' + name + '.gltf'
        mesh.write(str(OUT / file))
        props[name] = dict(file=file, description=desc, triangles=mesh.tris())
        spots[name] = [dict(use='work', clip='knead', pos=[0, 0, distance], face=180)]
    for name, (make, desc) in DECOR.items():
        mesh = make()
        assert mesh.tris() > 0
        file = 'prop_' + name + '.gltf'
        mesh.write(str(OUT / file))
        props[name] = dict(file=file, description=desc, triangles=mesh.tris())
    for name in ('wax', 'tallow'):
        materials[name] = dict(texture='textures/' + MATS[name][0], metres_per_tile=MATS[name][1])
    for section, entries in (('materials', materials), ('props', props), ('use_spots', spots)):
        missing = {k: v for k, v in entries.items() if k not in kit[section]}
        text = insert_section(text, section, missing)
    path.write_bytes(text.encode('utf-8'))
    for name in ('chandler_beeswax.png', 'chandler_tallow.png'):
        if (SRC / 'textures' / name).resolve() != (OUT / 'textures' / name).resolve():
            shutil.copy2(SRC / 'textures' / name, OUT / 'textures' / name)
