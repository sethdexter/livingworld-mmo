"""Rocks to quarry and ore seams to mine, large and small (31 Dec 2026). Chipped flat faces; rusty bands and knuckles mark ore.
usage: rocks.py <build_kit.py> <out_dir> [kit.json, to be brought up to date] [preview.jpg]      Metres, Y up, sits on y = 0, faces +Z."""
import sys, os, ast, json, math
import numpy as np
from PIL import Image
SRC, OUT = sys.argv[1], sys.argv[2]; os.makedirs(OUT, exist_ok=True)
def take(path, want):
    t = ast.parse(open(path).read()); t.body = [n for n in t.body if getattr(n, 'name', None) in want or isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') in want or isinstance(n, ast.Import)]; exec(compile(t, path, 'exec'), globals())
take(SRC, {'Mesh', 'MATS', 'TWO_SIDED', 'render', 'TEX_DIR'}); SUB = 50.0; TEX_DIR = os.path.join(os.path.dirname(os.path.abspath(SRC)), 'textures') if not os.path.isdir(globals().get('TEX_DIR', '')) else TEX_DIR

def ball(level):
    t = (1 + 5 ** .5) / 2
    V = [np.array(v, float) / np.linalg.norm(v) for v in [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]]
    F = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    for _ in range(level):
        mid, G = {}, []
        def M(a, b):
            k = (min(a, b), max(a, b))
            if k not in mid: v = V[a] + V[b]; mid[k] = len(V); V.append(v / np.linalg.norm(v))
            return mid[k]
        for a, b, c in F: x, y, z = M(a, b), M(b, c), M(c, a); G += [(a, x, z), (b, y, x), (c, z, y), (x, y, z)]
        F = G
    return np.array(V), F

def rock(m, seed, at, size, vein=0.0, cuts=9, level=2):
    """One chipped block: a ball shaved by flat cuts. vein > 0 lays that much of it in rusty bands."""
    r = np.random.default_rng(seed); V, F = ball(level); V = V * (1 + r.uniform(-.09, .09, len(V)))[:, None]
    for _ in range(cuts):
        n = r.normal(size=3); n[1] *= .5; n /= np.linalg.norm(n); d = r.uniform(.62, .86); over = V @ n - d
        V = V - np.where(over > 0, over, 0)[:, None] * n
    P = V * np.array(size) + at; P[:, 1] = np.maximum(P[:, 1], 0); c = np.array(at, float)
    way = np.array((.45, 1, .25)); way /= np.linalg.norm(way)
    for f in F:
        q = [P[i] for i in f]
        if np.linalg.norm(np.cross(q[1] - q[0], q[2] - q[0])) < 1e-5: continue
        u = V[list(f)].mean(0); band = abs(math.sin(u @ way * 5.5 + .5 * math.sin(u[0] * 4 + seed) + seed))
        m.poly(q, 'ore' if band < vein else 'cliff', c)
    if vein:      # knuckles of ore standing proud of the front
        for k in range(7):
            u = np.array((r.uniform(-.7, .7), r.uniform(-.2, .65), r.uniform(.55, .9))); s = min(size) * r.uniform(.09, .16)
            rock(m, seed * 31 + k, np.array(at) + u * np.array(size) * .9, (s, s * .8, s), 0, 5, 1) if k % 3 == 0 else nugget(m, seed * 31 + k, np.array(at) + u * np.array(size) * .9, s)

def nugget(m, seed, at, s):
    r = np.random.default_rng(seed); V, F = ball(1); P = V * (1 + r.uniform(-.25, .25, len(V)))[:, None] * s + at; P[:, 1] = np.maximum(P[:, 1], 0)
    for f in F:
        q = [P[i] for i in f]
        if np.linalg.norm(np.cross(q[1] - q[0], q[2] - q[0])) > 1e-6: m.poly(q, 'ore', at)

def rubble(m, seed, n, rx, rz, z=0.0):
    r = np.random.default_rng(seed)
    for k in range(n): s = r.uniform(.12, .34); rock(m, seed + k, (r.uniform(-rx, rx), s * .4, z + r.uniform(0, rz)), (s * 1.2, s * .8, s), 0, 6, 1)

def make(blocks, vein, seed, stones, rx, z):
    m = Mesh()
    for k, (at, size) in enumerate(blocks): rock(m, seed + k, at, size, vein, level=2 if max(size) > .9 else 1)
    rubble(m, seed + 40, stones, rx, 1.0, z); return m
# blocks: (middle, half size)
BIG = [((-2.0, 1.5, -.4), (1.8, 2.2, 1.5)), ((.4, 2.1, -.9), (2.0, 3.0, 1.6)), ((2.6, 1.3, -.2), (1.6, 1.9, 1.5)), ((-.7, .6, .9), (1.3, .9, 1.0)), ((1.5, .45, 1.2), (1.0, .7, .9))]
LEDGE = [((-1.8, .8, 0), (1.9, 1.2, 1.5)), ((.9, 1.3, -.6), (1.7, 1.9, 1.4)), ((2.9, .6, .3), (1.2, .9, 1.1)), ((-.4, .5, 1.1), (1.1, .7, .9))]
SMALL = [((0, .42, 0), (.7, .6, .6)), ((.75, .24, .3), (.42, .34, .4))]
LIST = {
    'quarry_face': (make(BIG, 0, 3, 12, 3.4, 1.4), 'Large rock face to quarry, about 8 m wide and 5 m tall'),
    'quarry_ledge': (make(LEDGE, 0, 17, 10, 3.2, 1.4), 'Large stepped rock to quarry, about 7 m wide and 3 m tall'),
    'quarry_boulder': (make(SMALL, 0, 29, 4, .9, .5), 'Small rock to break, about 1.6 m'),
    'ore_seam': (make(BIG, .44, 51, 8, 3.4, 1.4), 'Large ore seam: a rock face banded with rusty ore, about 8 m wide'),
    'ore_seam_low': (make(LEDGE, .44, 67, 6, 3.2, 1.4), 'Large low ore seam, about 7 m wide'),
    'ore_boulder': (make(SMALL, .5, 83, 3, .9, .5), 'Small ore rock to mine, about 1.6 m'),
}
kit = json.load(open(sys.argv[3])) if len(sys.argv) > 3 else None
for n, (m, t) in LIST.items():
    m.write(f'{OUT}/prop_{n}.gltf'); V = np.concatenate([np.array(d['pos']) for d in m.prims.values()]); print(n, m.tris(), V.min(0).round(1), V.max(0).round(1))
    if kit: kit['props'][n] = dict(file=f'prop_{n}.gltf', description=t, triangles=m.tris())
if kit: json.dump(kit, open(sys.argv[3], 'w'), indent=1, ensure_ascii=False)
if len(sys.argv) > 4:
    sheet = Mesh()
    for i, (n, (m, _)) in enumerate(LIST.items()): sheet.add(m, 0, ((i % 3) * 10.0, 0, (i // 3) * 9.0))
    render(sheet, sys.argv[4], size=(1800, 1100), yaw=0, pitch=28, bg=(120, 134, 120))
