"""Stone walls, towers, gatehouse, stair and ruin, made by Codex to a brief (31 Dec 2026).
usage: castle.py <build_kit.py> <out_dir> <kit.json, brought up to date> <preview.jpg>      Metres, Y up, outer face +Z."""
import ast
import json
import math
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image

src, out, manifest, preview = map(Path, sys.argv[1:])


def take(path, want):
    tree = ast.parse(path.read_text(encoding='utf-8'))
    tree.body = [n for n in tree.body if isinstance(n, ast.Import)
                 or getattr(n, 'name', None) in want
                 or isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') in want]
    exec(compile(tree, str(path), 'exec'), globals())


take(src, {'Mesh', 'MATS', 'TWO_SIDED', 'render', 'prism'})
SUB = 50.0
TEX_DIR = src.parent / 'textures'
rng = np.random.default_rng(31)
uniform = rng.uniform


def stone(m, back, front, both=True):
    """Keep the beds touching. Chip each exposed face back to an uneven bevel."""
    back, front = np.array(back), np.array(front)
    centre = (back + front).mean(0) / 2
    uv = rng.random(2)

    def face(points):
        m.poly(points, 'cliff', centre)
        d = m.prims['cliff']
        d['uv'][-4:] = np.array(d['uv'][-4:]) + uv

    def join(a, b):
        for i in range(4):
            face([a[i-1], a[i], b[i], b[i-1]])

    def bevel(q, other):
        edges = np.roll(q, -1, axis=0) - q
        lengths = np.linalg.norm(edges, axis=1, keepdims=True)
        cuts = edges * np.minimum(.22, uniform(.022, .058, (4, 1)) / lengths)
        depth = q - other
        proud = uniform(.045, .08) if rng.random() < .09 else uniform(.018, .042)
        lip = q + cuts - np.roll(cuts, 1, axis=0) + depth * proud / np.linalg.norm(depth, axis=1, keepdims=True)
        join(q, lip)
        face(lip)

    join(back, front)
    bevel(front, back)
    if both:
        bevel(back, front)
    else:
        face(back)


def slab(m, outline, z0, z1):
    stone(m, [(x, y, z0) for x, y in outline], [(x, y, z1) for x, y in outline])


def course(m, x0, x1, y0, y1, depth=.41, z=0, count=None):
    n = count or max(1, round((x1-x0) / uniform(.58, .87)))
    xs = np.linspace(x0, x1, n+1)
    xs[1:-1] += uniform(-.11, .11, n-1)
    for a, b in zip(xs, xs[1:]):
        slab(m, [(a, y0), (b, y0), (b, y1), (a, y1)], z-depth, z+depth)


def battlements(m, width, y):
    for x in np.arange(-width/2, width/2):
        course(m, x+.19, x+.81, y, y+.44, .13, .28, 1)
        course(m, x+.15, x+.85, y+.44, y+.6, .15, .28, 1)


def wall(high=False):
    m = Mesh()
    h = 9 if high else 3.6
    levels = np.linspace(0, h-.24, 23 if high else 10)
    levels[1:-1] += uniform(-.05, .05, len(levels)-2)
    for i, (a, b) in enumerate(zip(levels, levels[1:])):
        if high and 14 <= i < 17:
            course(m, -1, -.09, a, b)
            course(m, .09, 1, a, b)
        else:
            course(m, -1, 1, a, b, [.64, .58, .51][i] if high and i < 3 else .41)
    course(m, -1, 1, h-.24, h, .44)
    battlements(m, 2, h)
    m.deform(lambda p: lean(p, h))
    if not high:
        m.deform(lambda p: p.clip([-1, 0, -.45], [1, 4.2, .45]))
    return m


def lean(p, h):
    p[:, 2] += .045 * np.sin(math.pi * p[:, 1] / h)
    return p


def ring(r, y, angles):
    return [(r*math.sin(a), y, r*math.cos(a)) for a in angles]


def roof(m, r, y):
    for a in np.arange(8) * math.pi/4:
        (x, _, z), = ring(r-.36, y, [a])
        m.box((x-.09, y, z-.09), (x+.09, y+1.28, z+.09), 'blackoak')
    y += 1.25
    angles = np.linspace(0, math.tau, 17)
    eave = ring(r+.31, y, angles)
    for a, b in zip(eave, eave[1:]):
        m.poly([a, b, (0, y, 0)], 'blackoak', (0, y+1, 0))
    for i in range(3):
        radius = (r+.31) * (3-i)/3
        base = ring(radius, y, angles)
        if i:
            for j in range(16):
                m.poly([top[j], top[j+1], base[j+1], base[j]], 'slate', (0, y+1, 0))
        tip = radius-(r+.31)/3-.065 if i < 2 else .12
        top = ring(tip, y+r*.46, angles)
        for j in range(16):
            u = j/4
            m.poly([base[j], base[j+1], top[j+1], top[j]], 'slate', (0, y, 0),
                   [(u, .5), (u+.25, .5), (u+.25, 0), (u, 0)])
        y += r*.46
    prism(m, 0, 0, .12, y, y+.34, 'wrought', n=16, r1=.025)


def tower(r, h, rows):
    m = Mesh()
    levels = np.linspace(0, h, rows+1)
    levels[1:-1] += uniform(-.055, .055, rows-1)
    for i, (a, b) in enumerate(zip(levels, levels[1:])):
        slit = i % 8 in (5, 6)
        radius = r + (.1 if i in (0, rows-1) else 0)
        for quadrant in range(4):
            start = quadrant * math.pi/2
            gap = .09/r if slit else 0
            angles = np.linspace(start+gap, start+math.pi/2-gap, 4)
            angles[1:3] += uniform(-.08, .08, 2)
            if not slit and i % 2:
                angles += math.pi/12
            for left, right in zip(angles, angles[1:]):
                def wedge(rad):
                    return ring(rad, a, [left, right]) + ring(rad, b, [right, left])
                stone(m, wedge(r-.56), wedge(radius-.045), False)
    # Close the shaft underfoot and at the parapet.
    for y in (0, h-.15):
        prism(m, 0, 0, r-.38, y, y+.15, 'cliff', 16)
        rim = ring(r-.38, y, np.linspace(0, math.tau, 17))
        for a, b in zip(rim, rim[1:]):
            m.poly([a, b, (0, y, 0)], 'cliff', (0, y+1, 0))
    for a in np.arange(8)*math.pi/4:
        merlon = Mesh()
        course(merlon, -.32, .32, h, h+uniform(.53, .62), .17, r-.15, 1)
        m.add(merlon, math.degrees(a))
    roof(m, r, h)
    return m.deform(lambda p: lean(p, h))


def gate():
    m = Mesh()
    for side in (-1, 1):
        for i in range(6):
            course(m, side*2.25-.75, side*2.25+.75, i*.37, (i+1)*.37, .61)
        for i in range(5):
            course(m, side*2.47-.53, side*2.47+.53, 2.22+i*.388, 2.22+(i+1)*.388, .61)
        for i in range(10):
            w = .43 if i < 2 or i == 9 else .36
            course(m, side*2.43-w, side*2.43+w, i*.42, (i+1)*.42, .31, .69, 1)
    # Radial voussoirs reach the square corners at 45 and 135 degrees.
    arch = []
    for t in np.linspace(0, math.pi, 17):
        x, y = math.cos(t), math.sin(t)
        s = 1.94/max(abs(x), y)
        arch.append(((1.5*x, 2.22+1.5*y), (s*x, 2.22+s*y)))
    for (a, b), (c, d) in zip(arch, arch[1:]):
        slab(m, [a, b, d, c], -.66, .69)
    course(m, -3, 3, 4.16, 4.4, .67)
    battlements(m, 6, 4.4)
    return m


def stair():
    m = Mesh()
    for i in range(18):
        course(m, -2.7+i*.3, 2.7, i*.2, (i+1)*.2, .56)
    return m.deform(lambda p: p.clip([-2.7, 0, -.6], [2.7, 3.6, .6]))


def ruin():
    m = Mesh()
    for i, end in enumerate([1, 1, .81, .38, .12, -.32]):
        course(m, -1, end, i*.35, (i+1)*.35)
    for x, z, angle in [(.42, .81, 28), (-.55, .72, -16), (.63, -.78, 56), (.9, .46, -32)]:
        fallen = Mesh()
        course(fallen, -.3, .3, 0, uniform(.23, .39), .16, count=1)
        m.add(fallen, angle, (x, 0, z))
    return m


pieces = {
    'castle_wall': (wall(), '2 m castle wall, walk at 3.6 m, merlons to 4.2 m'),
    'castle_wall_high': (wall(True), '2 m wall with plinth and arrow slit, walk at 9 m'),
    'castle_tower': (tower(1.5, 5.2, 12), 'Round 3 m tower, parapet at 5.2 m, slate roof'),
    'castle_keep_tower': (tower(2, 11, 21), 'Round 4 m keep tower, parapet at 11 m, slate roof'),
    'castle_gate': (gate(), '5 m gatehouse, 3 m clear arch, no doors'),
    'castle_stair': (stair(), '1.2 m wide stair rising 3.6 m along +X over 5.4 m'),
    'castle_ruin': (ruin(), 'Broken 2 m castle wall with fallen stones'),
}

kit = json.loads(manifest.read_text(encoding='utf-8'))
(out / 'textures').mkdir(parents=True, exist_ok=True)
for mat in set().union(*(m.prims for m, _ in pieces.values())):
    texture = MATS[mat][0]
    shutil.copyfile(TEX_DIR / texture, out / 'textures' / texture)

sheet = Mesh()
positions = [(-7, 7), (-3.7, 7), (.4, 7), (5.7, 7), (-5, 0), (1.7, 0), (6.7, 0)]
for (name, (m, description)), (x, y) in zip(pieces.items(), positions):
    filename = f'prop_{name}.gltf'
    assert m.tris() < 6000, name
    m.write(out / filename)
    kit['props'][name] = dict(file=filename, description=description, triangles=m.tris())
    print(name, m.tris())
    sheet.add(m, 18, (x, y, 0))

render(sheet, preview, size=(1600, 2000), yaw=0, pitch=19, bg=(120, 134, 120))
manifest.write_text(json.dumps(kit, indent=1, ensure_ascii=False), encoding='utf-8')
