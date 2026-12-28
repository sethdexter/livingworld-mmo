"""Carts, wagons and coaches with turning wheels (28 Dec 2026).
usage: vehicles.py <kit.py> <out_dir>
Each vehicle is a body, a front carriage that steers (four-wheelers), and its wheels, each its own glTF, plus everything put
together as the old prop of the same name. vehicles.json says where the parts go. Metres, Y up, shafts towards +Z."""
import sys, os, ast, json, math
import numpy as np
SRC, OUT = sys.argv[1], sys.argv[2]; os.makedirs(OUT, exist_ok=True)
tree = ast.parse(open(SRC).read()); want = {'Mesh', 'prism', 'limb', 'log', '_sack', '_parcel', 'MATS', 'TWO_SIDED'}
tree.body = [n for n in tree.body if getattr(n, 'name', None) in want or isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') in want or isinstance(n, ast.Import)]
exec(compile(tree, SRC, 'exec')); SUB = 50.0; TWO_SIDED |= {'tarred'}
_s0 = _sack
def _sack(m, *a):
    t = Mesh(); _s0(t, *a); t.prims['sacking'] = t.prims.pop('linen'); m.add(t)
WOOD, DARK, IRON = 'planks', 'blackoak', 'wrought'

def beam(m, a, b, w, h, mat, w1=None, h1=None, up=(0, 1, 0)):
    """A squared timber from a to b, w across and h deep, tapering to w1 and h1."""
    a, b = np.array(a, float), np.array(b, float); d = b - a; L = np.linalg.norm(d); d /= L; s = np.cross(up, d)
    if np.linalg.norm(s) < 1e-4: s = np.cross((1, 0, 0), d)
    s /= np.linalg.norm(s); u = np.cross(d, s); w1 = w if w1 is None else w1; h1 = h if h1 is None else h1; c = (a + b) / 2
    A = [a + s * x * w / 2 + u * y * h / 2 for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; B = [b + s * x * w1 / 2 + u * y * h1 / 2 for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    k = MATS[mat][1]
    for i in range(4): j = (i + 1) % 4; q = np.linalg.norm(A[j] - A[i]) / k; o = .23 * i; m.poly([A[i], A[j], B[j], B[i]], mat, c, [(o, 0), (o + q, 0), (o + q, L / k), (o, L / k)])
    m.poly(A, mat, c); m.poly(B, mat, c)

def tube(m, rs, mat, n=12, c=(0, 0)):
    """Turned work along X: rs = (x, radius)."""
    for (x0, r0), (x1, r1) in zip(rs, rs[1:]):
        for k in range(n):
            a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; P = lambda x, r, t: (x, c[0] + r * math.cos(t), c[1] + r * math.sin(t))
            pts = [P(x0, r0, a), P(x0, r0, b), P(x1, r1, b), P(x1, r1, a)]
            if r1 < 1e-3: pts = pts[:3]
            if r0 < 1e-3: pts = [pts[0], pts[2], pts[3]]
            m.poly(pts, mat, ((x0 + x1) / 2 - (.5 if r1 > r0 else -.5) * 0 , c[0], c[1]) if abs(x1 - x0) > 1e-4 else (x0 - (1 if r1 < r0 else -1), c[0], c[1]))

def wheel(r, spokes=10, w=.085, seed=0):
    """Hub at the origin, axle along X. Rim of bent felloes, an iron tyre with nails, spokes set into a turned hub, a little out of true."""
    m = Mesh(); rng = np.random.default_rng(seed); n = 20 if r > .6 else 16; ri = r - .12
    for k in range(n):
        a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; P = lambda x, q, t: (x, q * math.cos(t), q * math.sin(t)); c = P(0, (r + ri) / 2, (a + b) / 2); L = r * (b - a)
        m.poly([P(-w / 2, ri, a), P(-w / 2, ri, b), P(w / 2, ri, b), P(w / 2, ri, a)], WOOD, c, [(0, 0), (L / 2, 0), (L / 2, w / 2), (0, w / 2)])
        for x in (-w / 2, w / 2): m.poly([P(x, ri, a), P(x, ri, b), P(x, r, b), P(x, r, a)], WOOD, c, [(k * .13, 0), (k * .13 + L / 2, 0), (k * .13 + L / 2, .06), (k * .13, .06)])
        t = r + .018; v = w / 2 - .006
        m.poly([P(-v, t, a), P(-v, t, b), P(v, t, b), P(v, t, a)], IRON, c)
        for x in (-v, v): m.poly([P(x, r - .004, a), P(x, r - .004, b), P(x, t, b), P(x, t, a)], IRON, c)
    for k in range(spokes // 2):      # iron cramps over the joints of the rim
        a = 4 * math.pi * k / spokes + .1; q = np.array([0, math.cos(a), math.sin(a)]); beam(m, q * (ri - .01) , q * (r + .01), w + .03, .045, IRON, up=(0, -q[2], q[1]))
    for k in range(spokes):
        a = 2 * math.pi * k / spokes + rng.uniform(-.025, .025); q = np.array([0, math.cos(a), math.sin(a)]); beam(m, q * .07 + (.025, 0, 0), q * (ri + .01), .055, .07, WOOD, .042, .05, up=(1, 0, 0))
    tube(m, [(-.13, .075), (-.13, .095), (-.06, .115), (.06, .125), (.13, .1), (.17, .08), (.17, 0)], WOOD, 10)
    for x in (-.085, .105): tube(m, [(x - .018, .112), (x - .018, .122), (x + .018, .122), (x + .018, .112)], IRON, 10)
    beam(m, (.185, -.05, 0), (.185, .05, 0), .022, .022, IRON)
    return m

def shafts(m, y, z0, z1, half, tip):
    """A pair of ash shafts, bowed out round the animal and up a little at the tip, with hooks for the harness."""
    for s in (-1, 1):
        P = np.array([(s * half * .82, y, z0), (s * half * .93, y + .01, z0 + (z1 - z0) * .15), (s * half * 1.02, (y + tip) / 2 - .02, z0 + (z1 - z0) * .36), (s * half * 1.04, tip - .05, z0 + (z1 - z0) * .6), (s * half * .98, tip - .02, z0 + (z1 - z0) * .8), (s * half * .86, tip + .02, z1)])
        limb(m, list(P), [.052, .051, .049, .045, .04, .032], WOOD, 7)
        for t in (.5, .86): z = z0 + (z1 - z0) * t; tube(m, [(s * half * (1.02 if t < .7 else .93) - .02, .062), (s * half * (1.02 if t < .7 else .93) + .02, .062)], IRON, 7, (tip - .05 + (t > .7) * .045, z))
def hung_lantern(m, x, y, z):
    tube_y(m, x, z, [(y + .3, .0), (y + .24, .085), (y + .22, .085)], IRON, 6); tube_y(m, x, z, [(y + .22, .06), (y + .03, .06)], 'window', 6); tube_y(m, x, z, [(y + .03, .08), (y, .08), (y, 0)], IRON, 6)
def tube_y(m, x, z, rs, mat, n=10):
    t = Mesh(); tube(t, [(-y, r) for y, r in rs], mat, n)
    e = m._p(mat)
    for mt, d in t.prims.items():
        b = len(e['pos']); e['pos'] += [np.array([p[1] + x, -p[0], p[2] + z]) for p in d['pos']]; e['nrm'] += [np.array([q[1], -q[0], q[2]]) for q in d['nrm']]; e['uv'] += d['uv']; I = d['idx']; e['idx'] += [i + b for i in I]
def barrel(m, x, y, z, r=.2, h=.5): tube_y(m, x, z, [(y, 0), (y, r * .8), (y + h * .3, r), (y + h * .7, r), (y + h, r * .8), (y + h, 0)], WOOD, 10); [tube_y(m, x, z, [(y + h * t - .02, r * q), (y + h * t + .02, r * q)], IRON, 10) for t, q in ((.12, .9), (.33, 1.03), (.67, 1.03), (.88, .9))]

def boards(m, x0, x1, y, z0, z1, n, seed=1, mat=WOOD):
    rng = np.random.default_rng(seed); e = np.linspace(x0, x1, n + 1)
    for a, b in zip(e, e[1:]): q = rng.uniform(-.008, .008); m.box((a + .006, y - .045 + q, z0 - rng.uniform(0, .04)), (b - .006, y + q, z1 + rng.uniform(0, .04)), mat)
def side(m, s, x0, x1, y0, y1, z0, z1, posts, panels=2, mat=WOOD, rail=WOOD, seed=1):
    """A leaning side: planks between upright staves, a rail along the top."""
    rng = np.random.default_rng(seed); X = lambda y: s * (x0 + (x1 - x0) * (y - y0) / (y1 - y0)); ys = np.linspace(y0, y1 - .06, panels + 1)
    for a, b in zip(ys, ys[1:]):
        q = rng.uniform(-.012, .012); beam(m, (X((a + b) / 2), (a + b) / 2 + q, z0), (X((a + b) / 2), (a + b) / 2 - q, z1), .035, b - a - .018, mat, up=(s * (x0 - x1) * -1 / (y1 - y0), 1, 0))
    for z in np.linspace(z0 + .07, z1 - .07, posts): beam(m, (X(y0 - .1) + s * .04, y0 - .1, z), (X(y1 + .05) + s * .04, y1 + .05, z), .07, .055, DARK, .055, .05, up=(0, 0, 1))
    beam(m, (X(y1), y1, z0 - .05), (X(y1), y1, z1 + .05), .075, .07, rail)
def end(m, z, xa, xb, y0, y1, panels=2, mat=WOOD, seed=3):
    ys = np.linspace(y0, y1, panels + 1); X = lambda y: xa + (xb - xa) * (y - y0) / (y1 - y0)
    for a, b in zip(ys, ys[1:]): q = X((a + b) / 2) - .02; beam(m, (-q, (a + b) / 2, z), (q, (a + b) / 2, z), .035, b - a - .015, mat)
    for x in (-.55 * xa, .55 * xa): beam(m, (x, y0 - .03, z), (x, y1 + .02, z), .06, .06, DARK, up=(0, 0, 1))
def axle(m, y, z, half): beam(m, (-half, y, z), (half, y, z), .12, .13, DARK)

def frontcarriage(r, half, y_bed, reach):
    """The part that steers, its origin on the ground under the king pin."""
    m = Mesh(); axle(m, r, 0, half); beam(m, (-half * .62, y_bed - .13, 0), (half * .62, y_bed - .13, 0), .16, .12, DARK)
    for s in (-1, 1): beam(m, (s * half * .5, r + .06, 0), (s * half * .5, y_bed - .18, 0), .12, .12, WOOD, up=(0, 0, 1)); beam(m, (s * .34, r + .02, -.4), (s * .4, r + .06, .75), .075, .085, WOOD)
    beam(m, (-.46, r + .07, .7), (.46, r + .07, .7), .09, .08, DARK); tube_y(m, 0, 0, [(y_bed - .04, .05), (r - .1, .05)], IRON, 8); shafts(m, r + .09, .62, reach, .5, 1.08)
    return m

def under(m, y, z0, z1, zr, r, half):
    for s in (-1, 1): beam(m, (s * .42, y - .1, z0), (s * .42, y - .1, z1), .1, .11, DARK)
    beam(m, (0, y - .24, zr), (0, y - .22, z1 - .5), .09, .1, WOOD); axle(m, r, zr, half)
    for s in (-1, 1): beam(m, (s * half * .55, r + .05, zr), (s * half * .55, y - .1, zr), .13, .12, WOOD, up=(0, 0, 1))
    for z in np.linspace(z0 + .25, z1 - .25, 5): beam(m, (-.8, y - .07, z), (.8, y - .07, z), .07, .05, WOOD)

def canvas(m, zs, hw, y0, rise, mat='sail', open_front=.72, open_back=.5, n=10):
    """A tilt over hoops: it sags between them, bellies out over the sides, and is drawn in at both ends round an opening."""
    rows = []; Z = []
    for i, (a, b) in enumerate(zip(zs, zs[1:])):
        for t in (0, .5): Z.append((a + (b - a) * t, 1 - .055 * (t > 0)))
    Z.append((zs[-1], 1)); Z = [(zs[0] - .1, open_back)] + [(zs[0] - .04, .86)] + Z + [(zs[-1] + .1, .92), (zs[-1] + .2, open_front)]
    for z, k in Z:
        row = []
        for j in range(n + 1):
            a = math.pi * (j / n); x = math.copysign(abs(math.cos(a)) ** .72, math.cos(a)) * hw; y = math.sin(a) ** .8 * rise
            if k < .95 and (z < zs[0] or z > zs[-1]): x *= .5 + .5 * k; y = y * (.45 + .55 * k) + .1 * (1 - k)
            else: x *= k; y *= k
            row.append(np.array([x, y0 + y - .02 * math.sin(z * 5 + j), z]))
        rows.append(row)
    k = MATS[mat][1]; u = 0
    for r0, r1 in zip(rows, rows[1:]):
        du = max(.1, abs(r1[0][2] - r0[0][2])); v = 0
        for j in range(n):
            dv = np.linalg.norm(r0[j + 1] - r0[j]); m.poly([r0[j], r0[j + 1], r1[j + 1], r1[j]], mat, (0, y0 + .1, (r0[0][2] + r1[0][2]) / 2), [(v / k, u / k), ((v + dv) / k, u / k), ((v + dv) / k, (u + du) / k), (v / k, (u + du) / k)]); v += dv
        u += du
    # smooth cloth
    d = m.prims[mat]; key = {}
    for i, p in enumerate(d['pos']): key.setdefault(tuple(np.round(p, 3)), []).append(i)
    for I in key.values():
        q = sum(d['nrm'][i] for i in I); q = q / max(np.linalg.norm(q), 1e-9)
        for i in I: d['nrm'][i] = q
    for z in zs:      # the hoops show as ribs
        pts = [(math.copysign(abs(math.cos(a)) ** .72, math.cos(a)) * (hw + .012), y0 + math.sin(a) ** .8 * (rise + .012), z) for a in np.linspace(0, math.pi, 9)]; limb(m, pts, [.022] * 9, WOOD, 4)
    for s in (-1, 1):
        for a, b in zip(zs, zs[1:]): limb(m, [(s * (hw + .01), y0 + .1, a), (s * (hw + .05), y0 - .1, (a + b) / 2), (s * (hw + .01), y0 + .1, b)], [.012] * 3, 'hide', 4)

def bench(m, z, y, half, back=0, floor=1.0, mat=WOOD):
    m.box((-half, y - .06, z - .19), (half, y, z + .19), mat)
    for s in (-1, 1): beam(m, (s * (half - .16), floor, z), (s * (half - .16), y - .05, z), .28, .06, DARK, up=(0, 0, 1))
    if back:
        for s in (-1, 1): beam(m, (s * (half - .08), y - .02, z - .17), (s * (half - .08), y + back, z - .26), .06, .05, DARK, up=(0, 0, 1))
        beam(m, (-half, y + back - .08, z - .25), (half, y + back - .08, z - .25), .035, .16, mat)

def driver(m, y_bed, z, half, seat):
    bench(m, z, seat, half, .34, y_bed); m.box((-half, y_bed - .05, z + .1), (half, y_bed, z + .62), WOOD)
    beam(m, (0, y_bed + .13, z + .74), (0, y_bed - .04, z + .6), 2 * half, .04, WOOD, up=(1, 0, 0)) if False else m.poly([(-half, y_bed, z + .6), (half, y_bed, z + .6), (half, y_bed + .3, z + .84), (-half, y_bed + .3, z + .84)], WOOD, (0, y_bed - 5, z + 5)); m.poly([(-half, y_bed, z + .62), (half, y_bed, z + .62), (half, y_bed + .3, z + .86), (-half, y_bed + .3, z + .86)], WOOD, (0, y_bed + 5, z - 5))
    beam(m, (half + .06, y_bed - .3, z + .15), (half + .1, y_bed + .75, z + .3), .035, .05, IRON, up=(0, 0, 1))      # the brake
def steps(m, z, y, half=.38):
    for i, h in enumerate((y * .3, y * .62)): q = z - .34 + i * .16; m.box((-half, h - .045, q - .13), (half, h, q + .13), WOOD)
    for s in (-1, 1): beam(m, (s * half, y * .28, z - .36), (s * half, y - .04, z - .02), .04, .04, IRON)

def cart():
    b = Mesh(); r = .68; y = .92
    for s in (-1, 1): beam(b, (s * .44, y - .1, -1.32), (s * .44, y - .1, 1.25), .09, .11, DARK)
    for z in (-1.1, -.55, 0, .55, 1.1): beam(b, (-.72, y - .06, z), (.72, y - .06, z), .07, .05, WOOD)
    axle(b, r, 0, .87); [beam(b, (s * .5, r, 0), (s * .5, y - .1, 0), .14, .16, WOOD, up=(0, 0, 1)) for s in (-1, 1)]
    boards(b, -.68, .68, y, -1.25, 1.2, 6)
    for s in (-1, 1): side(b, s, .68, .82, y, y + .5, -1.25, 1.2, 4, 2, seed=5 + s)
    end(b, 1.18, .68, .82, y, y + .46); end(b, -1.27, .68, .8, y, y + .36, seed=8)
    for s in (-1, 1): beam(b, (s * .84, y + .4, -1.29), (s * .84, y + .06, -1.34), .02, .03, IRON)
    shafts(b, y - .08, .9, 3.35, .52, 1.08); beam(b, (-.5, y - .03, 1.42), (.5, y - .03, 1.42), .07, .07, DARK)
    return dict(body=b, front=None, king=0, rear=0, wheels=[(.92, r, 0, r, 0, 0), (-.92, r, 0, r, 0, 1)], hitch=2.35, seats=[], pull=2.95)

def wagon():
    b = Mesh(); y = 1.04; rr, rf = .8, .62; under(b, y, -2.1, 2.2, -1.3, rr, 1.0); boards(b, -.78, .78, y, -2.1, 1.35, 7)
    for s in (-1, 1): side(b, s, .78, .95, y, y + .62, -2.1, 1.35, 5, 3, seed=5 + s)
    end(b, 1.36, .78, .95, y, y + .62, 3); end(b, -2.12, .78, .92, y, y + .45, 2)
    canvas(b, [-2.0, -1.2, -.4, .4, 1.2], .97, y + .62, 1.12); driver(b, y, 1.72, .72, y + .5)
    barrel(b, 1.02, y - .02, -.35, .17, .44); m_ = b; b.box((.83, y - .08, -.55), (1.22, y - .03, -.15), WOOD)
    tube_y(b, -1.06, .15, [(y + .1, .1), (y + .1, .13), (y - .16, .1), (y - .16, 0)], WOOD, 9); limb(b, [(-1.06, y + .1, .02), (-1.02, y + .42, .15), (-1.06, y + .1, .28)], [.012] * 3, IRON, 4)
    beam(b, (.86, y + .66, 1.42), (.9, y + 1.25, 1.62), .035, .035, IRON); hung_lantern(b, .9, y + .92, 1.64)
    for i, (x, z, q) in enumerate(((-.35, -1.75, 1.0), (.3, -1.7, 1.1), (-.05, -1.3, 1.15))): _sack(b, x, y, z, q)
    b.box((-.6, y, .5), (.1, y + .5, 1.2), WOOD); b.box((.15, y, .6), (.65, y + .4, 1.15), 'hide')
    return dict(body=b, front=frontcarriage(rf, .98, y, 3.1), king=1.42, rear=-1.3, wheels=[(1.05, rr, -1.3, rr, 0, 0), (-1.05, rr, -1.3, rr, 0, 1), (1.03, rf, 0, rf, 1, 0), (-1.03, rf, 0, rf, 1, 1)], hitch=2.05, seats=[('driver', .3, y + .5, 1.72)], pull=2.6)

def coach_open():
    b = Mesh(); y = 1.0; rr, rf = .82, .6; under(b, y, -2.15, 2.2, -1.35, rr, 1.08); boards(b, -.86, .86, y, -2.1, 1.35, 7)
    for s in (-1, 1):
        side(b, s, .87, .95, y, y + .4, -2.1, 1.35, 5, 1, 'teal', DARK, 5 + s)
        beam(b, (s * .98, y + .7, -2.1), (s * .98, y + .7, 1.35), .06, .06, DARK)      # a rail to hold on to
        for z in np.linspace(-2.03, 1.28, 5): beam(b, (s * .96, y + .4, z), (s * .98, y + .72, z), .05, .05, DARK, up=(0, 0, 1))
        beam(b, (s * .95, y + .62, -1.35 - .55), (s * 1.24, y + .72, -1.35 - .1), .02, .24, DARK) if False else None
    end(b, 1.36, .87, .97, y, y + .62, 2, 'teal')
    for z in (-1.6, -.5, .6): bench(b, z, 1.45, .84, .36, y); b.box((-.72, 1.45, z - .16), (.72, 1.49, z + .16), 'hide')
    driver(b, y, 1.74, .78, 1.52); steps(b, -2.1, y)
    beam(b, (.93, 1.7, 1.36), (.98, 2.3, 1.5), .035, .035, IRON); hung_lantern(b, .98, 1.97, 1.52)
    beam(b, (-.93, 1.7, 1.36), (-.96, 2.1, 1.38), .03, .03, IRON); limb(b, [(-.96, 2.08, 1.38), (-1.08, 2.14, 1.42), (-1.16, 2.02, 1.44)], [.02, .045, .06], 'leather' if 'leather' in MATS else 'hide', 6)      # the horn
    return dict(body=b, front=frontcarriage(rf, 1.0, y, 3.2), king=1.45, rear=-1.35, wheels=[(1.14, rr, -1.35, rr, 0, 0), (-1.14, rr, -1.35, rr, 0, 1), (1.05, rf, 0, rf, 1, 0), (-1.05, rf, 0, rf, 1, 1)], hitch=2.1,
                seats=[('driver', .35, 1.52, 1.74)] + [('passenger', x, 1.45, z) for z in (.6, -.5, -1.6) for x in (-.42, .42)], pull=2.65)

def coach():
    """A carriage of oak and painted boards with an arched roof: open windows with leather blinds, a door at the back, luggage above."""
    b = Mesh(); y = 1.05; rr, rf = .86, .62; z0, z1 = -1.95, 1.1; hw = .88; top = y + 1.32; under(b, y, z0 - .15, 2.2, -1.25, rr, 1.12); boards(b, -.84, .84, y, z0, z1, 7)
    zs = np.linspace(z0, z1, 5); W = lambda q: hw + .1 * math.sin(min(1, (q - y) / .7) * math.pi / 2)
    for s in (-1, 1):
        for a, c in ((y, y + .28), (y + .28, y + .56)): beam(b, (s * W((a + c) / 2), (a + c) / 2, z0), (s * W((a + c) / 2), (a + c) / 2, z1), .04, .27, 'red')
        for q, h, t in ((y + .02, .09, .09), (y + .6, .08, .1), (top - .02, .1, .1)): beam(b, (s * W(q), q, z0 - .03), (s * W(q), q, z1 + .03), t, h, DARK)
        for z in zs: beam(b, (s * W(y), y, z), (s * W(y + .6), y + .62, z), .085, .09, DARK, up=(0, 0, 1)); beam(b, (s * W(y + .6), y + .6, z), (s * W(top), top, z), .085, .08, DARK, up=(0, 0, 1))
        for a, c in zip(zs, zs[1:]):      # an arched head to each window, and a leather blind rolled part of the way down
            mid = (a + c) / 2; X = s * W(top)
            for e, f in ((a, 1), (c, -1)): b.poly([(X, top, e), (X, top, e + f * .3), (X, top - .16, e + f * .06), (X, top - .26, e)], DARK, (0, top - .1, mid)); b.poly([(X - s * .05, top, e), (X - s * .05, top, e + f * .3), (X - s * .05, top - .16, e + f * .06), (X - s * .05, top - .26, e)], DARK, (s * 9, top - .1, mid))
        for i in (0, 1, 3): a, c = zs[i], zs[i + 1]; h = (.3, .18, .24)[i % 3]; b.box((min(s * .93, s * .95), top - .04 - h, a + .05), (max(s * .93, s * .95), top - .02, c - .05), 'hide'); log2(b, s * .94, top - .05 - h, a + .05, c - .05, .035, 'hide')
    end(b, z1, W(y), W(y + .6), y, y + .64, 2, 'red')
    for s in (-1, 1): beam(b, (s * .42, y, z0), (s * .42, top, z0), .08, .08, DARK, up=(0, 0, 1)); beam(b, (s * .66, y + .32, z0), (s * .66 + s * .001, y + .32, z0 + .03), .44, .6, 'red', up=(0, 1, 0))
    d = Mesh(); d.box((0, 0, -.025), (.8, 1.2, .025), 'red'); [d.box((.02, q, .025), (.78, q + .07, .045), IRON) for q in (.15, .95)]; [d.box((x, 0, -.035), (x + .07, 1.2, .035), DARK) for x in (0, .73)]; b.add(d, 112, (.42, y + .03, z0 - .04))      # the door stands open
    # roof: a shallow arch of boards under tarred hide, with ribs, a rail and what the passengers brought
    n = 8; R = [(math.cos(math.pi * (1 - k / n)) * 1.06, top + .04 + math.sin(math.pi * k / n) ** .8 * .42) for k in range(n + 1)]
    for k in range(n):
        p, q = R[k], R[k + 1]
        for o, mt, c in ((0, 'tarred', (0, top - 1, 0)), (-.035, WOOD, (0, top + 9, 0))): b.poly([(p[0], p[1] + o, z0 - .18), (q[0], q[1] + o, z0 - .18), (q[0], q[1] + o, z1 + .3), (p[0], p[1] + o, z1 + .3)], mt, c)
    for z in (z0 - .16, zs[1], zs[2], zs[3], z1 + .28): limb(b, [(x * 1.005, h + .012, z) for x, h in R], [.032] * (n + 1), DARK, 4)
    for z in (z0 - .1, z1): b.poly([(x * .92, h - .03, z) for x, h in (R[0], R[2], R[6], R[8])], 'red', (0, top, 0)); b.poly([(x * .92, h - .03, z) for x, h in (R[2], R[3], R[5], R[6])], 'red', (0, top, 0))
    h = top + .47
    for s in (-1, 1):
        beam(b, (s * .62, h + .17, z0 + .2), (s * .62, h + .17, .75), .03, .03, IRON)
        for z in (z0 + .2, -.6, .75): beam(b, (s * .62, h - .13, z), (s * .62, h + .17, z), .028, .028, IRON, up=(0, 0, 1))
    b.box((-.5, h - .02, -1.6), (.35, h + .3, -1.05), 'hide'); [b.box((x, h - .03, -1.62), (x + .05, h + .315, -1.03), IRON) for x in (-.38, .18)]; b.box((-.15, h - .02, -.9), (.5, h + .34, -.3), WOOD); _sack(b, -.3, h - .03, -.55, .85); _parcel(b, -.1, h - .02, .15, .55, .28, .42, 'sacking'); tube_l(b, -.35, h + .1, .3, .62, .11, 'awning_red')
    for z in (.2, -1.25): bench(b, z, y + .45, .8, 0, y); b.box((-.76, y + .45, z - .17), (.76, y + .5, z + .17), 'hide')
    driver(b, y, 1.66, .74, y + .52); steps(b, z0 - .02, y)
    for s in (-1, 1): beam(b, (s * .98, top - .1, z1 + .05), (s * 1.12, top - .06, z1 + .2), .035, .035, IRON); hung_lantern(b, s * 1.12, top - .42, z1 + .22)
    return dict(body=b, front=frontcarriage(rf, 1.0, y, 3.2), king=1.45, rear=-1.25, wheels=[(1.2, rr, -1.25, rr, 0, 0), (-1.2, rr, -1.25, rr, 0, 1), (1.05, rf, 0, rf, 1, 0), (-1.05, rf, 0, rf, 1, 1)], hitch=2.1,
                seats=[('driver', .32, y + .52, 1.66)] + [('passenger', x, y + .5, z) for z in (.2, -1.25) for x in (-.4, .4)], pull=2.65)
def log2(m, x, y, z0, z1, r, mat): limb(m, [(x, y, z0), (x, y - .01, (z0 + z1) / 2), (x, y, z1)], [r] * 3, mat, 6)
def tube_l(m, x, y, z0, z1, r, mat): limb(m, [(x, y, z0), (x, y, z1)], [r, r], mat, 8)

def wonk(P, k=.018):
    x, y, z = P.T; return np.stack([x + k * np.sin(z * 1.7 + y * 2.1), y + k * .9 * np.sin(x * 2.3 + z * 1.1), z + k * .5 * np.sin(y * 2.9)], 1)
def bend(m, dz=0):      # nothing made by hand is square; flat faces keep their own light
    for d in m.prims.values(): P = np.array(d['pos'], float); P[:, 2] += dz; P = wonk(P); P[:, 2] -= dz; d['pos'] = list(P)
    return m
def turned(m, half):      # the same wheel for the other side
    return m if not half else Mesh().add(m, 180)
if __name__ == '__main__':
    out = {}
    for prop, name, make in (('cart', 'cart', cart), ('wagon_covered', 'wagon', wagon), ('coach_open', 'coach_open', coach_open), ('coach_passenger', 'coach', coach)):
        v = make(); bend(v['body']); whole = Mesh().add(v['body'])
        if v['front']: bend(v['front'], v['king']); whole.add(v['front'], 0, (0, 0, v['king']))
        v['body'].write(f'{OUT}/vehicle_{name}.gltf')
        if v['front']: v['front'].write(f'{OUT}/vehicle_{name}_front.gltf')
        W = {}
        for x, y, z, r, on, half in v['wheels']:
            f = f'vehicle_wheel_{int(r * 100)}'; w = W.setdefault(r, wheel(r, 12 if r > .7 else 10, seed=int(r * 100))); w.write(f'{OUT}/{f}.gltf'); t = Mesh().add(w); whole.add(turned(t, half), 0, (x, y, z + (v['king'] if on else 0)))
        whole.write(f'{OUT}/prop_{prop}.gltf')
        out[name] = dict(body=f'vehicle_{name}', front=f'vehicle_{name}_front' if v['front'] else None, king=v['king'], rear=v['rear'], hitch=v['hitch'], pull=v['pull'], seats=[dict(use=u, at=[x, y, z]) for u, x, y, z in v['seats']], wheels=[dict(file=f'vehicle_wheel_{int(r * 100)}', at=[x, y, z], radius=r, front=bool(on), turned=bool(h)) for x, y, z, r, on, h in v['wheels']])
        print(prop, whole.tris(), 'body', v['body'].tris())
    json.dump(out, open(f'{OUT}/vehicles.json', 'w'), indent=1)
