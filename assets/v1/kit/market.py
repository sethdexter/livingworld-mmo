"""Market stalls and what goods are kept in, by hand and a little crooked (30 Dec 2026).
usage: market.py <build_kit.py> <out_dir> [kit.json, to be brought up to date]      (fences.py beside this file)      writes five stalls, barrel, crate, sack, basket, chest, scales, trough and bucket
Same places and sizes as the pieces they take the place of; a stall is 2.6 m wide with its counter at 0.93 m and its front on +Z. Metres, Y up."""
import sys, os, ast, json, math, base64
import numpy as np
SRC, OUT = sys.argv[1], sys.argv[2]; os.makedirs(OUT, exist_ok=True)
def take(path, want):
    t = ast.parse(open(path).read()); t.body = [n for n in t.body if getattr(n, 'name', None) in want or isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') in want or isinstance(n, ast.Import)]; exec(compile(t, path, 'exec'), globals())
take(SRC, {'Mesh', 'limb', 'MATS', 'TWO_SIDED'}); take(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fences.py'), {'post', 'board'}); SUB = 50.0
WOOD, BARK, IRON = 'planks', 'bark', 'wrought'; R = lambda k: np.random.default_rng(k)
TWO_SIDED |= {'tarred', 'sacking'}
P = lambda r, a, y, sz=1.0, x=0.0, z=0.0: (x + r * math.cos(a), y, z + r * sz * math.sin(a))

def ring(m, r0, r1, y0, y1, mat, n, sz=1.0, out=True, x=0.0, z=0.0, wob=None):
    """A band round the middle, facing out or in."""
    for k in range(n):
        a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; w = (lambda q: 1) if wob is None else wob; c = (x, (y0 + y1) / 2, z); q = [P(r0 * w(a), a, y0, sz, x, z), P(r0 * w(b), b, y0, sz, x, z), P(r1 * w(b), b, y1, sz, x, z), P(r1 * w(a), a, y1, sz, x, z)]
        s = MATS[mat][1]; u0, u1 = r0 * a / s, r0 * b / s; uv = [(u0, -y0 / s), (u1, -y0 / s), (u1, -y1 / s), (u0, -y1 / s)]
        if out: m.poly(q, mat, c, uv)
        else: mid = np.mean(q, 0); m.poly(q, mat, mid + (mid - np.array(c)), uv)
def hoop(m, r, y, h, mat, n, t=.014):
    ring(m, r, r, y, y + h, mat, n); ring(m, r - t * 2, r, y + h + .001, y + h, mat, n); ring(m, r, r - t * 2, y, y - .001, mat, n)
def cask(rng, H=.92, end=.285, belly=.36, n=12, hoops=(.05, .25, .66, .86), lid=True, water=None):
    """Staves bent round a head: no two of a width, and one or two standing proud."""
    m = Mesh(); W = rng.uniform(.8, 1.25, n); T = np.concatenate([[0], np.cumsum(W)]) / W.sum() * 2 * math.pi; r = lambda y: end + (belly - end) * (1 - (2 * y / H - 1) ** 2); Y = [0, H * .28, H * .5, H * .72, H]
    for k in range(n):
        a, b = T[k] + .02, T[k + 1] - .02; top = H + rng.uniform(-.018, .012); g = rng.uniform(-.006, .008); o = rng.uniform(0, 1); w = (b - a) * belly / 2; ys = Y[:-1] + [top]
        for y0, y1 in zip(ys, ys[1:]): m.poly([P(r(y0) + g, a, y0), P(r(y0) + g, b, y0), P(r(min(y1, H)) + g, b, y1), P(r(min(y1, H)) + g, a, y1)], WOOD, (0, (y0 + y1) / 2, 0), [(o, -y0 / 2), (o + w, -y0 / 2), (o + w, -y1 / 2), (o, -y1 / 2)])
        e = end + g; m.poly([P(e, a, top), P(e, b, top), P(e - .035, b, top - .004), P(e - .035, a, top - .004)], WOOD, (0, 0, 0)); q = [P(e - .035, a, top), P(e - .035, b, top), P(e - .035, b, H - .06), P(e - .035, a, H - .06)]; m.poly(q, WOOD, np.mean(q, 0) * (2, 1, 2))
    for h in hoops: y = h * H; hoop(m, max(r(y), r(y + .045)) + .013, y, .045, IRON, n)
    y = H - .055 if water is None else water
    if lid:
        x = -end
        while x < end - .02:      # the head, of three or four boards
            x1 = min(end, x + rng.uniform(.13, .2)); f = lambda q: math.sqrt(max(0, (end - .03) ** 2 - q * q)); d = rng.uniform(-.006, .006); a, b = max(x + .004, -end + .032), min(x1 - .004, end - .032); m.poly([(a, y + d, -f(a) - .001), (b, y + d, -f(b) - .001), (b, y + d, f(b) + .001), (a, y + d, f(a) + .001)], WOOD, (0, 0, 0), [(a / 2, -.1), (b / 2, -.1), (b / 2, .2), (a / 2, .2)]); x = x1
    else:
        for k in range(n): a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; m.poly([P(end - .02, a, y), P(end - .02, b, y), (0, y, 0)], 'water', (0, 0, 0))
    return m
def box_of_boards(rng, W=.33, H=.66, D=.33, n=3, lid=True):
    m = Mesh(); h = H / n; m.box((-W + .05, .03, -D + .05), (W - .05, H - .05, D - .05), 'dark')
    for x in (-W + .035, W - .035):
        for z in (-D + .035, D - .035): m.box((x - .035, 0, z - .035), (x + .035, H - .01 + rng.uniform(-.01, .02), z + .035), WOOD)
    for k in range(n):
        y = h * (k + .5)
        for s in (-1, 1): board(m, rng, (-W - rng.uniform(0, .015), y + rng.uniform(-.01, .01), s * (D + .004)), (W + rng.uniform(0, .015), y + rng.uniform(-.01, .01), s * (D + .004)), h - .022, .026, (0, 1, 0)); board(m, rng, (s * (W + .004), y + rng.uniform(-.01, .01), -D + .01), (s * (W + .004), y + rng.uniform(-.01, .01), D - .01), h - .022, .026, (0, 1, 0))
    if lid:
        for k in range(4): x = -W + W / 2 * (k + .5); board(m, rng, (x, H + rng.uniform(0, .012), -D - .008), (x + rng.uniform(-.01, .01), H + rng.uniform(0, .012), D + .008), W / 2 - .014, .026)
        board(m, rng, (-W + .02, H + .034, -D * .55), (W - .02, H + .034, -D * .5), .07, .022, (0, 0, 1)); board(m, rng, (-W + .02, H + .034, D * .5), (W - .02, H + .034, D * .55), .07, .022, (0, 0, 1))
    return m
def sack(rng, H=.72, R0=.285, tied=True):
    m = Mesh(); a0 = rng.uniform(0, 6); f = lambda q: 1 + .05 * math.sin(3 * q + a0) + .03 * math.sin(5 * q + a0 * 2); g = lambda q: 1 + .13 * math.sin(6 * q + a0); S = 'sacking'; pr = [(.0, .80), (.05, .97), (.22, 1.0), (.42, .95), (.60, .74), (.72, .42), (.78, .20)]
    for (y0, r0), (y1, r1) in zip(pr, pr[1:]): ring(m, r0 * R0, r1 * R0, y0 * H, y1 * H, S, 10, .84, wob=f)
    ring(m, .21 * R0 + .012, .21 * R0 + .012, .765 * H, .80 * H, 'thatch', 8, .9); ring(m, .20 * R0, .52 * R0, .79 * H, H, S, 10, .84, wob=g); ring(m, .20 * R0, .48 * R0, .79 * H, H - .01, S, 10, .84, out=False, wob=g); limb(m, [(.05, .78 * H, .04), (.10, .72 * H, .13), (.09, .60 * H, .19)], [.011, .011, .008], 'thatch', 4)
    return m
def basket(rng, r0=.19, r1=.27, H=.5, n=10):
    m = Mesh(); rad = lambda y: r0 + (r1 - r0) * math.sin(min(1, y / H * 1.1) * math.pi / 2); rows = 9
    for j in range(rows):     # withies go before one stake and behind the next
        y = H * (j + .5) / rows; pts = [P(rad(y) + .012 * (1 if (k + j) % 2 else -1), 2 * math.pi * k / n, y) for k in range(n)]; limb(m, pts + [pts[0]], [H / rows * .55] * (n + 1), 'thatch' if j % 3 else BARK, 4)
    for k in range(n): a = 2 * math.pi * k / n; limb(m, [P(rad(0) + .006, a, 0), P(rad(H * .5) + .006, a, H * .5), P(rad(H) + .01, a, H + .02)], [.012] * 3, BARK, 4)
    for k in range(n): a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; m.poly([P(r0 + .03, a, .06), P(r0 + .03, b, .06), (0, .06, 0)], 'thatch', (0, 0, 0))
    pts = [P(rad(H) + .008 * (-1) ** k, 2 * math.pi * k / n, H + .012 + .012 * (k % 2)) for k in range(n)]; limb(m, pts + [pts[0]], [.024] * (n + 1), 'thatch', 5); return m
def moved(m, f): m.deform(lambda Q: np.array([f(q) for q in Q])); return m
def shrunk(m, k): return moved(m, lambda q: np.array(q) * k)

def pack_basket():
    m = basket(R(21), .18, .25, .5); m = moved(m, lambda q: (q[0], q[1] - .25, q[2] * .95 - .27))
    for x in (-.13, .13): limb(m, [(x, .22, -.02), (x * 1.1, .05, .012), (x, -.18, -.06)], [.016, .018, .016], 'hide', 4)
    return m
def chest():
    m, r = Mesh(), R(23); W, D, H = .44, .285, .37; m.box((-W + .02, .05, -D + .02), (W - .02, H, D - .02), 'dark')
    for s in (-1, 1):
        for k in range(2): y = .06 + .155 * (k + .5); board(m, r, (-W, y, s * D), (W, y + r.uniform(-.006, .006), s * D), .148, .035, (0, 1, 0)); board(m, r, (s * W, y, -D + .015), (s * W, y, D - .015), .148, .035, (0, 1, 0))
        m.box((s * (W - .03) - .05, 0, -D - .01), (s * (W - .03) + .05, .06, D + .01), WOOD)
    N = 6; A = [math.pi * k / N for k in range(N + 1)]; L = lambda a, k=1.0: ((D + .015) * k * math.cos(a), H + .01 + .235 * k * math.sin(a))
    for a, b in zip(A, A[1:]):      # the lid, of slats bent over
        (z0, y0), (z1, y1) = L(a), L(b); o = r.uniform(0, 1); e = r.uniform(.0, .012); m.poly([(-W - e, y0, z0), (W + e, y0, z0), (W + e, y1, z1), (-W - e, y1, z1)], WOOD, (0, H, 0), [(o, 0), (o, -.45), (o + .08, -.45), (o + .08, 0)])
        for s in (-1, 1): m.poly([(s * W, y0, z0), (s * W, y1, z1), (s * W, H, 0)], WOOD, (0, H, 0))
    for x in (-.33, 0, .33):
        for a, b in zip(A, A[1:]): (z0, y0), (z1, y1) = L(a, 1.045), L(b, 1.045); m.poly([(x - .03, y0, z0), (x + .03, y0, z0), (x + .03, y1, z1), (x - .03, y1, z1)], IRON, (x, H, 0)); [m.poly([(x + g * .03, y0, z0), (x + g * .03, y1, z1), (x + g * .03, L(b)[1], L(b)[0]), (x + g * .03, L(a)[1], L(a)[0])], IRON, (x, (y0 + y1) / 2, (z0 + z1) / 2)) for g in (-1, 1)]
        for s in (-1, 1): m.box((x - .03, .05, min(s * D, s * (D + .028))), (x + .03, H, max(s * D, s * (D + .028))), IRON)
    m.box((-.06, .24, D + .02), (.06, .38, D + .045), IRON); m.box((-.022, .33, D + .03), (.022, .45, D + .058), IRON); return m
def scales():
    m, r = Mesh(), R(25); board(m, r, (-.24, .04, -.09), (.24, .04, -.09), .17, .055, (0, 0, 1)); board(m, r, (-.24, .04, .09), (.24, .04, .09), .17, .055, (0, 0, 1)); limb(m, [(0, .05, 0), (.012, .5, 0), (0, 1.02, 0)], [.045, .032, .026], BARK, 6); limb(m, [(0, 1.0, 0), (0, 1.07, 0), (0, 1.1, 0)], [.03, .035, .004], IRON, 6)
    limb(m, [(-.49, 1.0, 0), (-.25, 1.045, 0), (0, 1.03, 0), (.25, 1.015, 0), (.49, .95, 0)], [.014, .018, .026, .018, .014], IRON, 5)
    for x, y in ((-.47, 1.0), (.47, .955)):
        for k in range(3): a = 2 * math.pi * k / 3 + .5; limb(m, [(x, y, 0), P(.17, a, y - .40, 1, x)], [.005, .005], IRON, 3)
        ring(m, .11, .185, y - .45, y - .395, IRON, 9, x=x); ring(m, .105, .18, y - .445, y - .395, IRON, 9, out=False, x=x)
        for g in (1, -1): [m.poly([P(.11, 2 * math.pi * k / 9, y - .447, 1, x), P(.11, 2 * math.pi * (k + 1) / 9, y - .447, 1, x), (x, y - .447, 0)], IRON, (x, y - .447 - g, 0)) for k in range(9)]
    for x, h, w in ((.10, .09, .035), (.17, .06, .026)): limb(m, [(x, .065, .1), (x, .065 + h, .1)], [w, w * .8], IRON, 6); m.poly([P(w * .8, 2 * math.pi * k / 4, .065 + h, 1, x, .1) for k in range(4)], IRON, (x, 0, .1))
    return m
def trough():
    m, r = Mesh(), R(27); board(m, r, (-.96, .2, -.12), (.96, .2, -.12), .25, .06, (0, 0, 1)); board(m, r, (-.96, .2, .12), (.96, .2, .12), .25, .06, (0, 0, 1))
    for s in (-1, 1):
        for y, w in ((.31, .17), (.49, .17)): board(m, r, (-1.0, y, s * (.24 + (y - .31) * .25)), (1.0, y + r.uniform(-.012, .012), s * (.24 + (y - .31) * .25)), w, .05, (0, 1, .12 * s))
        for y in (.30, .47): board(m, r, (s * .9, y, -.27), (s * .9, y, .27), .17, .05, (0, 1, 0))
        limb(m, [(s * .74, .09, -.36), (s * .74, .12, 0), (s * .74, .09, .36)], [.085, .095, .085], BARK, 7); limb(m, [(s * .74, .08, -.33), (s * .75, .60, -.335)], [.04, .034], BARK, 6); limb(m, [(s * .74, .08, .33), (s * .75, .58, .335)], [.04, .034], BARK, 6)
    m.poly([(-.88, .47, -.27), (.88, .47, -.27), (.88, .47, .27), (-.88, .47, .27)], 'water', (0, 0, 0)); return m
def bucket():
    m = moved(cask(R(29), .33, .165, .17, 9, (.12, .72), lid=False, water=.26), lambda q: (q[0] * (.86 + .4 * q[1]), q[1], q[2] * (.86 + .4 * q[1])))
    limb(m, [P(.178, math.pi * 0, .30)] + [(.178 * math.cos(a), .32 + .19 * math.sin(a), .02) for a in np.linspace(.3, math.pi - .3, 5)] + [P(.178, math.pi, .30)], [.010] * 7, IRON, 4); limb(m, [(-.06, .508, .02), (.06, .508, .02)], [.02, .02], BARK, 5); return m

def stall(kind, seed):
    m, r = Mesh(), R(seed); jit = lambda k=.03: r.uniform(-k, k)
    fr = lambda x, z: 2.44 - (z + .62) / 1.24 * .42 + (.05 if kind == 'boards' else 0)
    for x in (-1.12, 1.12):
        for z in (-.62, .62): post(m, r, x, fr(x, z) + .03, .055 if z > 0 else .06, z)
        limb(m, [(x, fr(x, -.8), -.80), (x + jit(), fr(x, 0) - .01, 0), (x, fr(x, .9), .92)], [.036, .042, .034], BARK, 5)
        for z in (-.62, .62): limb(m, [(x + .01, fr(x, z) - .12, z), (x + .01, fr(x, z) + .06, z)], [.072, .070], 'thatch', 7)      # lashed with straw rope
        limb(m, [(x, .84, -.62), (x + jit(), .85, 0), (x, .84, .62)], [.045, .05, .045], BARK, 6); limb(m, [(x, .19, -.62), (x, .18, .62)], [.04, .04], BARK, 6)
    for z in (-.66, .66): limb(m, [(-1.27, fr(0, z) + .035, z), (jit(.3), fr(0, z) - .015, z), (1.27, fr(0, z) + .04, z)], [.036, .044, .034], BARK, 6)
    z = -.44                                         # the counter
    while z < .66:
        w = min(r.uniform(.17, .25), .74 - z); board(m, r, (-1.2 + jit(), .905 + jit(.006), z + w / 2), (1.2 + jit(), .905 + jit(.006), z + w / 2), w * 1.04, .05, (0, 0, 1)); z += w + .008
    for k in range(3): board(m, r, (-1.16, .24 + jit(.005), -.3 + .3 * k), (1.16, .24 + jit(.005), -.3 + .3 * k), .28, .035, (0, 0, 1))
    board(m, r, (-1.17, .765, .69), (1.17, .765 + jit(.02), .69), .20, .035, (0, 1, 0))
    # what is kept under it
    m.add(shrunk(box_of_boards(R(seed + 1), .3, .42, .26, 2), .95), 6, (-.66 + jit(), .26, .16)); m.add(shrunk(cask(R(seed + 2), .8, .285, .35, 10, (.08, .30, .62, .84)), .56), 40, (.12 + jit(.05), .26, .2)); m.add(shrunk(sack(R(seed + 3)), .66), 20 * seed, (.72 + jit(), .26, .14))
    if kind == 'boards':
        x = -1.36
        while x < 1.3: w = r.uniform(.17, .26); e = jit(.07); board(m, r, (x + w / 2, fr(0, -.88) + .075 + jit(.012), -.88 + jit(.04)), (x + w / 2 + jit(.02), fr(0, .98 + e) + .075 + jit(.012), .98 + e), w, .035); x += w + .006
        board(m, r, (-1.32, fr(0, -.55) + .115, -.55), (1.32, fr(0, -.55) + .115, -.55), .09, .03, (0, 0, 1)); board(m, r, (-1.32, fr(0, .55) + .115, .55), (1.32, fr(0, .55) + .115, .55), .09, .03, (0, 0, 1)); return m
    c = {'red': 'awning_red', 'green': 'awning_green', 'plain': 'sail', 'tarred': 'tarred'}[kind]; s = MATS[c][1]; NX, NZ = 10, 6; XS, ZS = np.linspace(-1.36, 1.36, NX + 1), np.linspace(-.84, .98, NZ + 1); J = r.normal(0, .010, (NX + 1, NZ + 1))
    def Y(i, j):                                     # cloth hangs in a belly between the poles and droops at its corners
        x, z = XS[i], ZS[j]; u = min(1, max(0, (z + .66) / 1.32)); b = math.sin(math.pi * u) * (.055 + .06 * math.cos(math.pi * x / 2.8)); d = .10 * max(0, abs(x) - 1.12) / .24; b *= 1 - min(1, abs(x) / 1.2) ** 4; return fr(0, z) + .098 - b - d + J[i, j] * (0 < j < NZ)
    V = lambda i, j: (XS[i] + .02 * math.sin(j * 1.7 + seed) * (abs(XS[i]) > 1.3), Y(i, j), ZS[j])
    for i in range(NX):
        for j in range(NZ): t = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; q = [V(*k) for k in t]; m.poly(q, c, (0, 0, 0), [(XS[a] / s, ZS[b] * 1.04 / s) for a, b in t])
    if kind in ('red', 'green'):                      # the edge is cut in tongues, each hanging as it likes
        for i in range(NX): a, b = V(i, NZ), V(i + 1, NZ); h, f = r.uniform(.13, .17), r.uniform(.0, .05); v = ZS[-1] * 1.04 / s; mx = (a[0] + b[0]) / 2; q0, q1 = (a[0] + .008, a[1] - h, a[2] + f), (b[0] - .008, b[1] - h, b[2] + f); u0, u1 = XS[i] / s, XS[i + 1] / s; m.poly([a, b, q1, q0], c, (0, a[1], 0), [(u0, v), (u1, v), (u1, v + h / s), (u0, v + h / s)]); m.poly([q0, q1, (mx, a[1] - h - .085, a[2] + f * 1.5)], c, (0, a[1], 0), [(u0, v + h / s), (u1, v + h / s), ((u0 + u1) / 2, v + (h + .085) / s)])
    else:                                             # a sheet thrown over: it hangs down one side and is held by cords
        x = 1 if kind == 'tarred' else -1; I = NX if x > 0 else 0
        for j in range(NZ): a, b = V(I, j), V(I, j + 1); ha, hb = [.62 + .16 * math.sin(k * 1.9 + seed) for k in (j, j + 1)]; m.poly([a, b, (b[0] + x * .05, b[1] - hb, b[2]), (a[0] + x * .05, a[1] - ha, a[2])], c, (0, a[1], 0), [(ZS[j] / s, 0), (ZS[j + 1] / s, 0), (ZS[j + 1] / s, hb / s), (ZS[j] / s, ha / s)])
        for i in range(NX): a, b = V(i, NZ), V(i + 1, NZ); h0, h1 = [.09 + .05 * math.sin(k * 2.3 + seed) for k in (i, i + 1)]; m.poly([a, b, (b[0], b[1] - h1, b[2] + .02), (a[0], a[1] - h0, a[2] + .02)], c, (0, a[1], 0), [(XS[i] / s, 0), (XS[i + 1] / s, 0), (XS[i + 1] / s, h1 / s), (XS[i] / s, h0 / s)])
        limb(m, [(-x * 1.33, fr(0, .95) - .02, .95), (-x * 1.16, 1.25, .66)], [.010, .010], 'thatch', 4)
    return m
def stall_rack():
    """A stepped rack for one ware, 1 m wide (the game squeezes it to the stretch it has), standing on the counter: a lipped tray and a shelf behind."""
    m, r = Mesh(), R(31)
    m.box((-.5, 0, .01), (.5, .028, .55), 'sacking'); board(m, r, (-.5, .045, .57), (.5, .045, .57), .06, .022, (0, 1, 0))
    m.box((-.5, .142, -.29), (.5, .17, .01), 'sacking'); board(m, r, (-.5, .085, .005), (.5, .085, .005), .13, .022, (0, 1, 0))
    for x in (-.49, .49): board(m, r, (x, .045, .03), (x, .045, .57), .07, .022, (0, 1, 0)); m.box((x - .012, 0, -.29), (x + .012, .17, .01), WOOD)
    return m
LIST = {'stall_rack': (stall_rack(), 'Stepped rack on a stall counter, one ware to a rack'), **{f'market_stall_{k}': (stall(k, 31 + 7 * i), t) for i, (k, t) in enumerate((('red', 'Market stall, red striped awning; counter at 0.93 m, front faces +Z'), ('green', 'Market stall, green striped awning'), ('plain', 'Market stall under old sailcloth'), ('tarred', 'Market stall under a tarred sheet'), ('boards', 'Market stall with a roof of split boards')))},
        'barrel': (cask(R(11)), 'Hooped barrel'), 'crate': (box_of_boards(R(12)), 'Boarded crate'), 'sack': (sack(R(13)), 'Sack tied at the neck'), 'pack_basket': (pack_basket(), None), 'chest_ironbound': (chest(), None), 'market_scales': (scales(), None), 'trough': (trough(), None), 'bucket_water': (bucket(), None)}
kit = json.load(open(sys.argv[3])) if len(sys.argv) > 3 else None
for n, (m, t) in LIST.items():
    m.write(f'{OUT}/prop_{n}.gltf'); V = np.concatenate([np.array(d['pos']) for d in m.prims.values()]); print(n, m.tris(), V.min(0).round(2), V.max(0).round(2))
    if kit: e = kit['props'].setdefault(n, dict(file=f'prop_{n}.gltf', description=t)); e['triangles'] = m.tris(); e['description'] = t or e['description']; n.startswith('market_stall') and kit['use_spots'].__setitem__(n, kit['use_spots']['market_stall_red'])
if kit: json.dump(kit, open(sys.argv[3], 'w'), indent=1, ensure_ascii=False)
