"""The fences somebody can build round a yard, by hand and a little crooked (30 Dec 2026).
usage: fences.py <build_kit.py> <out_dir>      writes fence_plank, prop_fence_rail, prop_fence_wattle, prop_fence_gate and palisade_log
Each is 2 m along X on the edge of a cell, as the pieces they take the place of were. Metres, Y up."""
import sys, os, ast, json, math, base64
import numpy as np
SRC, OUT = sys.argv[1], sys.argv[2]; os.makedirs(OUT, exist_ok=True)
tree = ast.parse(open(SRC).read()); want = {'Mesh', 'limb', 'MATS', 'TWO_SIDED'}
tree.body = [n for n in tree.body if getattr(n, 'name', None) in want or isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') in want or isinstance(n, ast.Import)]
exec(compile(tree, SRC, 'exec')); SUB = 50.0
WOOD, BARK = 'planks', 'bark'

def post(m, rng, x, h, r, z=0.0):
    """A round post with its bark on, axed to a blunt point."""
    b = rng.uniform(-.03, .03); limb(m, [(x, -.25, z), (x + b, h * .5, z + b * .5), (x + b * .4, h - r * 1.1, z)], [r * 1.1, r, r * .95], BARK, 7)
    t = (x + b * .4 + r * .2, h, z)
    for k in range(7):
        a, c = 2 * math.pi * k / 7, 2 * math.pi * (k + 1) / 7; P = lambda q: (x + b * .4 + r * .97 * math.cos(q), h - r * 1.15, z + r * .97 * math.sin(q))
        m.poly([P(a), P(c), t], WOOD, (x, h - r * 1.6, z))

def board(m, rng, a, b, w, d, across=(1, 0, 0), top=0.0):
    """A split board from a to b, w wide along `across` and d thick, a little uneven; `top` cuts the far end slantwise or to a point."""
    a, b, s = np.array(a, float), np.array(b, float), np.array(across, float); l = (b - a) / np.linalg.norm(b - a); n = np.cross(s, l); n /= np.linalg.norm(n); s = np.cross(l, n)
    w0, w1 = w * rng.uniform(.9, 1.06), w * rng.uniform(.86, 1.0); o = rng.uniform(0, 1); L = np.linalg.norm(b - a) / 2
    F = [a - s * w0 / 2, a + s * w0 / 2, b + s * w1 / 2 - l * max(0, top), *([b] if top > 0 else []), b - s * w1 / 2 - l * (max(0, top) + max(0, -top))]
    U = [(o, 0), (o + w0 / 2, 0), (o + w1 / 2, -L), *([(o + w0 / 4, -L)] if top > 0 else []), (o, -L)]; c = (a + b) / 2
    for g in (-1, 1):
        q = [p + n * g * d / 2 for p in F]; m.poly([q[0], q[1], q[2], q[-1]], WOOD, c, [U[0], U[1], U[2], U[-1]])
        if top > 0: m.poly([q[2], q[3], q[4]], WOOD, c, [U[2], U[3], U[4]])
    for i in range(1 if a[1] < .2 else 0, len(F)): j = (i + 1) % len(F); m.poly([F[i] - n * d / 2, F[j] - n * d / 2, F[j] + n * d / 2, F[i] + n * d / 2], WOOD, c, [(o, 0), (o, -.3), (o + d, -.3), (o + d, 0)])

def plank():
    m, r = Mesh(), np.random.default_rng(3)
    for x in (-.88, .12): post(m, r, x, 1.22, .075, -.09)
    for y in (.32, .86): limb(m, [(-1.02, y + .02, -.02), (-.3, y - .02, -.015), (.4, y + .025, -.02), (1.02, y + .02, -.02)], [.045, .05, .047, .045], WOOD, 5)
    x = -.99
    while x < .93:
        w = min(r.uniform(.15, .235), .995 - x); h = r.uniform(1.02, 1.27); t = r.uniform(-.03, .03); board(m, r, (x + w / 2, .05 + r.uniform(0, .05), .045), (x + w / 2 + t, h, .045 + r.uniform(-.012, .02)), w, .038, top=r.choice([.09, .07, -.05, .1])); x += w + r.uniform(.012, .035)
    return m
def rail():
    m, r = Mesh(), np.random.default_rng(5)
    for x, h in ((-.86, 1.24), (.16, 1.16)): post(m, r, x, h, .09)
    for y, z, s in ((.36, .075, .05), (.70, -.075, -.06), (1.0, .075, .04)): limb(m, [(-1.04, y + s, z), (-.45, y + .02, z), (.3, y - .02, z), (1.04, y + s, z)], [.042, .06, .056, .045], WOOD, 5)
    limb(m, [(-.98, .12, .15), (-.1, .62, .12), (.62, 1.12, .13)], [.045, .042, .03], WOOD, 5)
    return m
def wattle():
    m, r = Mesh(), np.random.default_rng(7); X = np.linspace(-.9, .9, 6)
    for x in X: h = r.uniform(1.12, 1.36); t = r.uniform(-.05, .05); limb(m, [(x, -.2, 0), (x + t * .4, .6, 0), (x + t, h, 0)], [.036, .032, .02], BARK, 6)
    y, j = .07, 0
    while y < 1.02:      # withies go before one rod and behind the next, and the next withy the other way about
        P = [(-1.0, y + r.normal() * .006, 0)] + [(x, y + r.normal() * .012, .05 * (1 if (i + j) % 2 else -1)) for i, x in enumerate(X)] + [(1.0, y + r.normal() * .006, 0)]; k = r.uniform(.030, .040); limb(m, P, [k] * len(P), WOOD if j % 4 == 1 else BARK, 4); y += k * 2.0; j += 1
    for _ in range(3): x = r.uniform(-.7, .5); limb(m, [(x, 1.0, .03), (x + .22, 1.10, .05), (x + .34, 1.24, .02)], [.014, .011, .004], BARK, 4)
    return m
def gate():
    m, r = Mesh(), np.random.default_rng(9); post(m, r, -.94, 1.55, .10); post(m, r, .94, 1.42, .09)
    for y in (.26, .52, .78, 1.08): board(m, r, (-.83, y, 0), (.83, y + r.uniform(-.015, .015), 0), .105, .045, (0, 1, 0))
    for x, h in ((-.78, 1.24), (.77, 1.16)): board(m, r, (x, .18, 0), (x, h, 0), .09, .085)
    for z in (-.045, .045): board(m, r, (-.74, .26, z), (.72, 1.08, z), .085, .035, (-.5, .87, 0))
    for y in (.30, 1.06): m.box((-.93, y - .025, -.055), (-.50, y + .025, .055), 'wrought')
    limb(m, [(.70, .98, .03), (.80, 1.02, .10), (.98, .98, .10)], [.018] * 3, 'wrought', 5)
    return m
def palisade():
    m, r = Mesh(), np.random.default_rng(11)
    for i in range(5):
        x, h, R, b = -.8 + i * .4, r.uniform(3.35, 3.8), r.uniform(.195, .215), r.uniform(-.04, .04); z = r.uniform(-.03, .03); limb(m, [(x, -.3, z), (x + b, 1.6, z), (x + b * .4, h, z)], [R * 1.03, R, R * .95], BARK, 7)
        for k in range(7):
            a, c = 2 * math.pi * k / 7, 2 * math.pi * (k + 1) / 7; P = lambda q: (x + b * .4 + R * .97 * math.cos(q), h - .03, z + R * .97 * math.sin(q)); m.poly([P(a), P(c), (x + b * .4 + .04, h + .55, z)], WOOD, (x, h - .4, z))
    for y in (1.0, 2.45): limb(m, [(-1.02, y, -.25), (0, y + .04, -.26), (1.02, y, -.25)], [.07, .08, .07], WOOD, 6)
    return m
for name, make in (('fence_plank', plank), ('prop_fence_rail', rail), ('prop_fence_wattle', wattle), ('prop_fence_gate', gate), ('palisade_log', palisade)): m = make(); m.write(f'{OUT}/{name}.gltf'); print(name, m.tris())
