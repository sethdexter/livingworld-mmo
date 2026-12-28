"""New human bodies (v4): lean proportions, sculpted heads, layered clothes with real folds.
Same node names and hip/knee heights as v3, so every clip in animations.json still plays.
make(kind, sp, Part, TINT, tile_uv) returns {node: (Part, translation, parent)}; paint(TS, load) returns the new atlas tiles."""
import os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from skimage.measure import marching_cubes
import fast_simplification

HIP, KNEE, SHO, ELB, NECK = 0.85, 0.42, (0.212, 1.415), 0.29, 1.47
STYLE = os.environ.get('STYLE', 'stocky'); STOCKY = STYLE == 'stocky'; CHUNKY = STOCKY or STYLE == 'chunky'; TRUNK, LIMB = (1.56, 1.8) if STOCKY else (1.32, 1.48) if CHUNKY else (1.17, 1.24)
HS = 2.12 if STOCKY else 1.72 if CHUNKY else 1.42   # heads a touch large so faces read from the game camera

# ---------- sculpting: signed distances, smoothly joined ----------
def ell(P, c, r):
    q = (P - np.array(c)) / np.array(r); k = np.linalg.norm(q, axis=-1); g = np.linalg.norm(q / np.array(r), axis=-1)
    return k * (k - 1) / np.maximum(g, 1e-6)
def cap(P, a, b, ra, rb=None):
    a, b = np.array(a, float), np.array(b, float); rb = ra if rb is None else rb; d = b - a
    t = np.clip(((P - a) @ d) / (d @ d), 0, 1); return np.linalg.norm(P - a - t[..., None] * d, axis=-1) - (ra + (rb - ra) * t)
def box(P, c, h, r):
    q = np.abs(P - np.array(c)) - np.array(h); return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(-1), 0) - r
def uni(a, b, k): h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1); return b + (a - b) * h - k * h * (1 - h)
def cut(a, b, k): h = np.clip(0.5 - 0.5 * (a + b) / k, 0, 1); return a + (-b - a) * h + k * h * (1 - h)
def grid(lo, hi, s): return np.stack(np.meshgrid(*[np.arange(l, h, s) for l, h in zip(lo, hi)], indexing='ij'), -1)
FACE = '/mnt/project-files/livingworld-mmo/assets/v1/textures/face_townsperson.png'
_memo = {}; DETAIL = 1.0
def sculpt(key, f, lo, hi, tris, s=0.004):
    tris = int(tris * DETAIL ** 2); key = (key, tris)
    if key not in _memo:
        P = grid(lo, hi, s); v, t, _, _ = marching_cubes(f(P), 0, spacing=(s,) * 3); v = v + np.array(lo)
        v, t = fast_simplification.simplify(v.astype('f4'), t.astype('i4'), target_count=tris, agg=4)
        n = np.zeros_like(v); fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
        for k in range(3): np.add.at(n, t[:, k], fn)
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        if np.sum(n * (v - v.mean(0))) < 0: n = -n; t = t[:, ::-1]
        # marching cubes winding against the outward normal
        fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
        if np.sum(fn * n[t[:, 0]]) < 0: t = t[:, ::-1]
        _memo[key] = (v, n, t)
    return _memo[key]

def head_f(w, old=False):
    def f(P):
        P = P.copy(); P[..., 0] = np.abs(P[..., 0])
        d = ell(P, (0, .178, -.018), (.074, .086, .097))
        d = uni(d, ell(P, (0, .115, .022), (.058 if w else .061, .092, .066)), .03)
        d = uni(d, box(P, (0, .062, .028), (.03 if w else .046, .015, .036), .018), .025)
        d = uni(d, ell(P, (0, .037 if w else .034, .07), (.015 if w else .024, .015, .017)), .02)
        d = uni(d, ell(P, (.044, .116, .054), (.019, .013, .022)), .018)
        d = uni(d, cap(P, (.01, .149, .085), (.052, .152, .062), .011 if w else .0205), .012)
        d = cut(d, ell(P, (.031, .135, .1), (.021, .0135, .026)), .012)
        d = uni(d, ell(P, (.031, .1355, .0715), (.0145, .0125, .0145)), .003)
        d = uni(d, cap(P, (0, .15, .083), (0, .1 - .006 * STOCKY, .112 + .012 * STOCKY if w else .134 + .012 * CHUNKY + .016 * STOCKY), .009 + .003 * STOCKY, .0125 + .003 * CHUNKY + .003 * STOCKY if w else .0195 + .005 * CHUNKY + .004 * STOCKY), .01)
        d = uni(d, ell(P, (.0125 if w else .016, .1, .098 if w else .106), (.0095 if w else .012, .009, .013)), .008)
        d = uni(d, ell(P, (0, .079, .086), (.021, .0085 if w else .006, .012)), .006)
        d = cut(d, cap(P, (0, .0785, .1), (.024, .077, .092), .0025), .004)
        d = uni(d, ell(P, (.079, .128, -.012), (.013, .031, .019)), .006)
        return uni(d, cap(P, (0, -.09, -.03), (0, .06, -.018), .044 if w else .055), .02)
    return f
def lumps(P, a, fx, fy, fz): return a * np.sin(P[..., 0] * fx) * np.cos(P[..., 1] * fy + P[..., 2] * fz)
def hair_f(style):
    def f(P):
        A = P.copy(); A[..., 0] = np.abs(A[..., 0]); s = np.sin((P[..., 0] * 1.0 + 0.35 * P[..., 2] + 0.02 * np.sin(P[..., 1] * 50)) * 210) * .0035
        d = ell(P, (0, .187, -.024), (.086, .092, .106))
        d = cut(d, ell(A, (0, .105, .12), (.066, .1, .1)), .012)          # leaves the face clear
        d = np.maximum(d, -(P[..., 1] - (.075 if style != 'short' else .1)) if style != 'long' else -1e3)
        if style in ('swept', 'long'):
            for x, z in ((-.05, .05), (-.02, .068), (.015, .07), (.048, .05)): d = uni(d, cap(P, (x, .262, z - .01), (x * 1.5, .235, -.1), .02, .012), .012)
        if style in ('swept',): d = uni(d, cap(A, (.05, .2, -.08), (.03, .03, -.1), .034, .012), .02)
        if style == 'long':
            d = uni(d, cap(A, (.062, .19, -.02), (.085, -.02, -.01), .026, .012), .02); d = uni(d, ell(P, (0, .07, -.085), (.075, .13, .03)), .02)
        if style == 'bun': d = uni(d, ell(P, (0, .215, -.135), (.04, .04, .036)), .01)
        if style == 'long': d = np.maximum(d, -(P[..., 1] + .05 + .012 * np.sin(P[..., 0] * 140)))
        return d + s
    return f
def beard_f(big):
    def f(P):
        A = P.copy(); A[..., 0] = np.abs(A[..., 0]); s = np.sin((P[..., 0] + .15 * P[..., 1]) * 260) * .0025
        d = cap(A, (.062, .115, .0), (.036, .05, .062), .009, .016); d = uni(d, ell(P, (0, .035, .075), (.032, .028, .028)), .02)
        d = uni(d, cap(A, (.004, .089, .1), (.026, .078, .088), .006, .004), .006)
        if big: d = uni(d, cap(P, (0, .03, .075), (0, -.055, .075), .034, .008), .02)
        return d + s
    return f

# ---------- sheets of cloth and rounded limbs ----------
def surf(p, V, tile, TINT, tile_uv, closed=True, both=False, reps=1, capt=True, capb=True, inner=None, uvw=None):
    """V[r][k]: a grid of points. Smooth normals. closed: the last column joins the first. both: gives it an inside too."""
    if DETAIL < 1 and tile == 'shade' : return p
    if DETAIL < 1 and tile != 'wool2': both = False
    V = np.asarray(V, float); R, K = V.shape[:2]; kk = K if closed else K - 1; F = np.zeros((R - 1, kk, 3)); N = np.zeros_like(V)
    for r in range(R - 1):
        for k in range(kk):
            a, b, c, d = V[r, k], V[r, (k + 1) % K], V[r + 1, (k + 1) % K], V[r + 1, k]; F[r, k] = f = np.cross(c - a, b - d) * -1
            for rr, q in ((r, k), (r, (k + 1) % K), (r + 1, (k + 1) % K), (r + 1, k)): N[rr, q] += f
    cen = V.mean(1, keepdims=True) if closed else V.mean((0, 1), keepdims=True) - np.array([0, 0, 0])
    sgn = 1.0 if np.sum(N * (V - cen)) >= 0 else -1.0
    N = sgn * N / np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-9); col = TINT.get(tile, (0, 0, 0, 1.0))
    def put(sg, off, tl):
        for r in range(R - 1):
            for k in range(kk):
                q = [(r, k), (r, (k + 1) % K), (r + 1, (k + 1) % K), (r + 1, k)]
                f0 = (k * reps / kk) % 1.0; u = (f0, min(f0 + reps / kk, 1.0)); vv = (1 - r / (R - 1), 1 - (r + 1) / (R - 1)); uv = [(u[0], vv[0]), (u[1], vv[0]), (u[1], vv[1]), (u[0], vv[1])]
                if sg * sgn > 0: q, uv = q[::-1], uv[::-1]
                b = len(p.pos); c = TINT.get(tl, (0, 0, 0, 1.0))
                for (i, j), t in zip(q, uv): p.pos.append(V[i, j] + N[i, j] * off); p.nrm.append(N[i, j] * sg); p.uv.append(tile_uv(tl, *t)); p.col.append(c)
                A, B, C, D = [np.asarray(x) for x in p.pos[-4:]]; g = np.cross(B - A, C - A)
                if np.linalg.norm(g) < 1e-12: g = np.cross(C - A, D - A)
                fl = g @ p.nrm[-1] + g @ p.nrm[-3] < 0
                p.idx += [b, b + 2, b + 1, b, b + 3, b + 2] if fl else [b, b + 1, b + 2, b, b + 2, b + 3]
    put(1, 0, tile)
    if both: put(-1, -0.012, inner or tile)
    if closed:
        mid = V.mean((0, 1))
        for ring, on in ((V[0], capb), (V[-1], capt)):
            if on: [p.quad([ring[0], ring[k], ring[k + 1]], tile, mid) for k in range(1, K - 1)]
    return p

def rings(rs, n=12, sq=2.0, fold=None, seed=0.0, a0=0.0, a1=360.0, hem=None):
    n = max(6, round(n * (.5 if STOCKY else .6 if CHUNKY else .74))) if DETAIL == 1 else max(5, round(n * .6))      # plain, readable shapes
    if DETAIL < 1: fold = None
    """rs: (y, cx, cz, rx, rz). sq > 2 squares the outline. fold(t): depth of the cloth folds at height t (0 bottom, 1 top)."""
    span = a1 - a0; closed = span >= 360; th = np.radians(a0 + span * np.arange(n) / (n if closed else n - 1)); out = []
    for i, (y, cx, cz, rx, rz) in enumerate(rs):
        t = i / (len(rs) - 1); c, s = np.cos(th), np.sin(th); m = (np.abs(c) ** sq + np.abs(s) ** sq) ** (-1 / sq)
        if fold: m = m * (1 + fold(t) * np.where(np.arange(n) % 2, 1, -1) * (0.7 + 0.3 * np.sin(np.arange(n) * 2.3 + seed)))
        yy = np.full(n, float(y))
        if hem and i == 0: yy = yy + hem * np.sin(np.arange(n) * 2.7 + seed) + hem * 0.6 * np.sin(np.arange(n) * 5.1 + 1 + seed)
        out.append(np.stack([cx + rx * m * c, yy, cz + rz * m * s], -1))
    return out

def make(kind, sp, Part, TINT, tile_uv):
    w = sp.get('base') == 'woman'; over = sp.get('over'); hat = sp.get('hat'); B = 1 + (sp.get('belly', 1) - 1) * 1.6; N = {}; seed = sum(map(ord, kind)) * 0.37
    S = lambda p, V, tile, **k: surf(p, V, tile, TINT, tile_uv, **k)
    def mesh(p, m, tile, uvf, sc=1.0):
        v, n, t = m; b = len(p.pos); c = TINT.get(tile, (0, 0, 0, 1.0))
        for a, q in zip(v, n): p.pos.append(np.asarray(a, float) * sc); p.nrm.append(np.asarray(q, float)); p.uv.append(tile_uv(tile, *np.clip(uvf(a), 0, 1))); p.col.append(c)
        p.idx += [b + int(i) for i in t.reshape(-1)]
    def bk(p, x, y, z, a, b): p.block((x - a, y - b, z - .012), (x + a, y + b, z + .012), 'steel')
    body = Part(); g = Part()
    # ---- torso ----
    if w:
        S(body, rings([(.94, 0, .0, .135, .11), (1.02, 0, 0, .118, .098), (1.16, 0, .012, .14, .115), (1.27, 0, .026, .158, .135), (1.37, 0, .006, .16, .105), (1.44, 0, -.008, .115, .08), (1.475, 0, -.012, .066, .06)], 14, 2.3), 'wool2')
        S(body, rings([(.09, 0, -.03, .37, .35), (.3, 0, -.025, .32, .3), (.6, 0, -.012, .245, .225), (.84, 0, 0, .178, .15), (.98, 0, 0, .13, .107)], 20, 2.0, lambda t: .075 * (1 - t) ** .8, seed, hem=.012), 'wool')
        S(body, rings([(.955, 0, 0, .142, .118), (1.02, 0, 0, .129, .108), (1.16, 0, .012, .151, .126), (1.26, 0, .026, .172, .149)], 14, 2.3), 'leather2', capt=False)      # laced bodice
        for i in range(4): body.block((-.028, 1.02 + i * .055, .098 + i * .012), (.028, 1.028 + i * .055, .128 + i * .013), 'linen')
        if sp.get('apron'): S(body, rings([(.2, 0, -.02, .345, .335), (.6, 0, -.008, .262, .245), (.84, 0, .002, .192, .168), (1.0, 0, 0, .136, .118)], 9, 2.0, lambda t: .05 * (1 - t), seed, 48, 132, hem=.012), sp['apron'], closed=False, both=True)
        if sp.get('shawl'): S(body, rings([(1.12, 0, -.01, .205, .178), (1.27, 0, .002, .222, .188), (1.39, 0, -.005, .206, .145), (1.465, 0, -.02, .1, .088), (1.5, 0, -.025, .085, .078)], 16, 2.2, lambda t: .05 * (1 - t), seed, hem=.05), 'wool2', capb=False, both=True)
    else:
        S(body, rings([(.76, 0, 0, .165, .12), (.9, 0, .004, .16, .122), (1.02, 0, .008 * B, .148 * B, .11 * B), (1.15, 0, .012 * B, .165 * B, .12 * B), (1.29, 0, .014, .206, .138), (1.385, 0, .0, .212, .118), (1.445, 0, -.01, .14, .09), (1.48, 0, -.015, .074, .068)], 16, 2.5), 'wool')
        long = over == 'robe'
        S(body, rings([(.1 if long else .66, 0, -.015, .3 if long else .235, .27 if long else .19), (.55 if long else .8, 0, -.005, .225 if long else .2, .19 if long else .155), (1.0, 0, .008 * B, .154 * B, .116 * B)], 18, 2.1, lambda t: .07 * (1 - t), seed, hem=.014), 'wool')   # skirt of the tunic
        S(body, rings([(.975, 0, .008 * B, .166 * B, .126 * B), (1.03, 0, .008 * B, .16 * B, .122 * B)], 16, 2.4), 'leather2'); bk(body, 0, 1.0, .137 * B + .004, .028, .03)
        for x, a, b in ((-.115, .035, .045), (.125, .03, .036)):   # pouches on the belt
            S(body, rings([(.985 - b * 2, x, .105 * B, a * .9, .026), (.985 - b, x, .115 * B, a, .036), (.985, x, .105 * B, a, .03)], 8, 3), 'leather2')
        if sp.get('apron'): S(body, rings([(.52, 0, 0, .25, .215), (.8, 0, 0, .222, .182), (1.0, 0, .008 * B, .176 * B, .139 * B), (1.15, 0, .012 * B, .19 * B, .142 * B), (1.3, 0, .014, .24, .165)], 9, 2.1, lambda t: .03 * (1 - t), seed, 42, 138, hem=.012), sp['apron'] if sp['apron'] != 'leather' else 'leather2', closed=False, both=True)
        if over == 'jerkin' or sp.get('mantle'):   # studded leather with a split skirt
            S(body, rings([(.96, 0, .008, .163, .124), (1.02, 0, .01, .16, .121), (1.15, 0, .012, .175, .13), (1.29, 0, .014, .217, .15), (1.38, 0, .0, .22, .127), (1.44, 0, -.008, .15, .1)], 16, 2.5), 'leather2')
            for a0, a1 in ((20, 82), (98, 160), (200, 262), (278, 340)): S(body, rings([(.7, 0, -.005, .238, .198), (.98, 0, .006, .168, .13)], 5, 2.1, None, 0, a0, a1), 'leather2', closed=False, both=True)
            for i in range(3): bk(body, 0, 1.1 + i * .09, .145 + i * .006, .035, .009)
        if over == 'tabard':
            for a0, a1 in ((52, 128), (232, 308)): S(body, rings([(.5, 0, -.01, .25, .23), (.8, 0, 0, .21, .175), (1.0, 0, .006, .18, .146), (1.15, 0, .012, .196, .156), (1.29, 0, .014, .235, .172), (1.38, 0, .004, .24, .158), (1.44, 0, -.004, .2, .135)], 9, 2.2, lambda t: .035 * (1 - t), seed, a0, a1, hem=.012), 'livery', closed=False, both=True)
        if over == 'jerkin' and hat == 'kettle': S(body, rings([(1.33, 0, 0, .222, .15), (1.42, 0, -.006, .175, .118), (1.5, 0, -.012, .078, .075)], 16, 2.3, lambda t: .02 * (1 - t), seed, hem=.02), 'mail', capb=False)
        if over == 'coat':
            S(body, rings([(.4, 0, -.03, .29, .25), (.75, 0, -.015, .235, .19), (1.0, 0, .004 * B, .172 * B, .134 * B), (1.15, 0, .008 * B, .182 * B, .137 * B), (1.3, 0, .01, .212, .15), (1.4, 0, -.002, .205, .125), (1.46, 0, -.01, .12, .1)], 19, 2.2, lambda t: .06 * (1 - t) ** 1.5, seed, 104, 436, hem=.014), 'wool2', closed=False, both=True)
            S(body, rings([(1.34, 0, -.005, .25, .185), (1.43, 0, -.015, .22, .165), (1.51, 0, -.025, .12, .125)], 16, 2.2, lambda t: .02, seed, 110, 430), 'fur', closed=False, both=True)
        if over == 'cloak' or sp.get('mantle') or over == 'robe':
            low = .34 if over == 'cloak' else .5 if sp.get('mantle') else .95
            S(body, rings([(low, 0, -.12, .31, .2), (low + (1.4 - low) * .35, 0, -.1, .29, .17), (low + (1.4 - low) * .72, 0, -.05, .25, .15), (1.38, 0, -.012, .235, .15), (1.445, 0, -.015, .17, .115), (1.5, 0, -.02, .085, .085)], 17, 2.1, lambda t: .085 * (1 - t) ** .7, seed, 165, 375, hem=.035), 'wool2', closed=False, both=True)
            S(body, rings([(1.29, 0, .0, .238, .165), (1.39, 0, -.004, .222, .145), (1.455, 0, -.01, .145, .115), (1.51, 0, -.012, .088, .09)], 18, 2.2, lambda t: .045 * (1 - t), seed, hem=.022), 'wool2', capb=False, both=True)   # shoulder cape
            bk(body, .0, 1.44, .118, .022, .022)
    if sp.get('satchel'):
        S(body, rings([(.72, -.21, -.03, .04, .1), (.8, -.215, -.03, .055, .115), (.92, -.205, -.03, .045, .11)], 8, 3.5), 'leather2')
        for a, b in (((-.2, .92, .03), (.14, 1.42, .1)), ((-.2, .92, -.08), (.14, 1.42, -.1))):
            a, b = np.array(a), np.array(b); m = (a + b) / 2 + np.array([0, 0, .085 if a[2] > 0 else -.08]); up = np.array([.016, .014, 0]); S(body, [[a - up, m - up, b - up], [a + up, m + up, b + up]], 'leather2', closed=False, both=True)
    N['body'] = (body, (0, 0, 0), None)
    # ---- head ----
    h = Part(); fu = lambda v: ((v[0] + .11) / .22, 1 - (v[1] + .02) / .3)
    mesh(h, sculpt('head' + 'fm'[not w], head_f(w), (-.11, -.09, -.13), (.11, .28, .17), 230 if STOCKY else 300 if CHUNKY else 460), 'face_f' if w else 'face_m', fu, HS)
    style = sp.get('style') or ('bun' if w and hat in ('coif', 'scarf') else 'long' if w else 'short' if hat in ('kettle', 'cap', 'coif', 'hood') else 'swept')
    hu = lambda v: (.5 + math.atan2(v[0], -v[2] + 1e-6) / (2 * math.pi), 1 - (v[1] + .06) / .36)
    if hat != 'bald': mesh(h, sculpt('hair' + style, hair_f(style), (-.13, -.09, -.19), (.13, .31, .12), 260), 'hair2', hu, HS)
    bd = sp.get('beard', None if w or sp.get('scale') else ['stub', 'short', 'big'][int(seed * 10) % 3])
    if bd in ('short', 'big') and not sp.get('mask'): mesh(h, sculpt('beard' + bd, beard_f(bd == 'big'), (-.09, -.08, -.03), (.09, .14, .13), 150), 'hair2', lambda v: (.5 + v[0] * 4, 1 - (v[1] + .08) / .22), HS)
    s = HS
    def H(rs, tile, n=14, sq=2.0, **k): S(h, rings([tuple(q * s for q in r) for r in rs], n, sq, k.pop('fold', None), seed, k.pop('a0', 0), k.pop('a1', 360), k.pop('hem', None)), tile, **k)
    if hat == 'hood':   # slices from the deep brim back to the nape, each an upturned U; the inside is dark
        V = []
        for z, hw, top, bot in ((.125, .09, .27, .0), (.105, .108, .292, -.025), (.05, .113, .305, -.04), (-.02, .113, .305, -.05), (-.09, .1, .285, -.055), (-.15, .068, .235, -.05), (-.185, .03, .16, -.045), (-.195, .001, .1, -.045)):
            row = []
            for a in np.linspace(-1, 1, 13):
                q = a * math.pi * .62; x = math.sin(q) * hw * (1.0 if abs(q) < math.pi / 2 else 1.0); y = (top - hw * 1.05) + math.cos(q) * hw * 1.05
                if abs(a) > .75: f = (abs(a) - .75) / .25; x = math.copysign(hw * (1 - .12 * f), a); y = y * (1 - f) + bot * f
                row.append((x * s, y * s + (.018 if a == 0 else 0), (z - .03 * max(0, (.17 - y)) / .2 * (z > .04)) * s))
            V.append(row)
        S(h, V, 'wool2', closed=False, both=True, inner='shade')
    if hat == 'scarf': H([(.09, 0, -.03, .088, .1), (.18, 0, -.03, .098, .112), (.25, 0, -.03, .08, .095), (.288, 0, -.035, .035, .045)], 'oat', 15, a0=140, a1=400, closed=False, both=True); H([(.235, 0, -.022, .09, .108), (.262, 0, -.026, .078, .094), (.288, 0, -.034, .036, .046)], 'oat')
    if hat == 'coif': H([(.21, 0, -.02, .092, .112), (.255, 0, -.022, .08, .096), (.288, 0, -.03, .035, .045)], 'oat', capb=False); H([(.085, 0, -.03, .088, .095), (.215, 0, -.02, .093, .113)], 'oat', 12, a0=150, a1=390, closed=False, both=True)
    if hat == 'cap': H([(.212, 0, -.012, .1, .122), (.25, 0, -.02, .096, .11), (.285, 0, -.045, .07, .085), (.298, 0, -.06, .03, .04)], 'leather2', capb=False); H([(.205, 0, .05, .085, .11), (.215, 0, .05, .085, .105)], 'leather2', 12, 2.2)
    if hat == 'beret': H([(.215, 0, -.012, .093, .115), (.24, .008, -.015, .098, .118), (.262, .035, -.025, .15, .15), (.285, .035, -.03, .12, .125), (.298, .03, -.03, .04, .05)], 'wool2', 14, capb=False); h.block((.09, .28, -.02), (.1, .42, .02), 'feather', top=(.3, .3))
    if hat in ('straw', 'broad'):
        t = 'straw' if hat == 'straw' else 'leather2'; V = []
        for r, y in ((.24, .0), (.17, .008), (.098, .022)): V.append([((r * math.cos(a)) * s, (.205 + y + (.045 * abs(math.cos(a)) ** 3 * (r / .24) ** 2 if hat == 'broad' else -.012 * (r / .24)) + .008 * math.sin(3 * a + seed)) * s, (r * 1.05 * math.sin(a) - .012) * s) for a in np.linspace(0, 2 * math.pi, 18, endpoint=False)])
        S(h, V, t, both=True, capt=False, capb=False)
        H([(.215, 0, -.014, .1, .122), (.25, 0, -.014, .097, .117), (.31, 0, -.014, .078, .1), (.325, 0, -.012, .045, .06)], t, capb=False); H([(.226, 0, -.014, .102, .124), (.246, 0, -.014, .1, .121)], 'wool2')
    if hat == 'kettle':
        H([(.2, 0, -.012, .155, .175), (.226, 0, -.012, .1, .122), (.27, 0, -.012, .092, .112), (.305, 0, -.012, .062, .078), (.325, 0, -.012, .015, .02)], 'steel', 16, capb=False, both=True, inner='shade'); H([(.222, 0, -.012, .104, .126), (.24, 0, -.012, .102, .123)], 'leather2')
        H([(-.05, 0, -.03, .105, .1), (.06, 0, -.025, .088, .1), (.19, 0, -.022, .093, .112)], 'mail', 14, a0=135, a1=405, closed=False, both=True)
    if sp.get('mask'): H([(-.03, 0, .012, .075, .075), (.05, 0, .022, .08, .098), (.1, 0, .014, .085, .122), (.122, 0, .006, .083, .118)], 'wool2', 14, fold=lambda t: .02, capt=False, capb=False, both=True)
    N['head'] = (h, (0, NECK, 0.0), 'body')
    # ---- limbs ----
    rolled = sp.get('sleeves') == 'rolled'; f = .86 if w else 1.0; plate = hat == 'kettle'; armoured = over in ('jerkin', 'tabard') or sp.get('mantle')
    for n_, sx in (('l', 1), ('r', -1)):
        a = Part(); q = 1.06 if B > 1 else 1
        L = lambda rs, k=1.0: [(y, cx * sx, cz, rx * f * k * q, rz * f * k * q) for y, cx, cz, rx, rz in rs]
        S(a, rings(L([(-ELB - .02, 0, 0, .046, .048), (-.2, 0, .002, .056, .058), (-.09, .004, 0, .064, .068), (-.02, -.002, 0, .065, .072), (.022, -.014, 0, .054, .062), (.048, -.036, 0, .028, .038)]), 10), 'wool2' if w else 'wool')
        if rolled: S(a, rings(L([(-.27, 0, 0, .06, .062), (-.235, 0, 0, .068, .07), (-.2, 0, 0, .06, .062)]), 10), 'wool')
        if armoured and not w:
            for i in range(2): S(a, rings(L([(-.115 + i * .055, .012, 0, .083 - i * .004, .09 - i * .004), (-.04 + i * .045, .006, 0, .08 - i * .006, .088 - i * .006), (.02 + i * .02, -.008, 0, .062, .074), (.052 + i * .012, -.03, 0, .03, .042), (.06 + i * .012, -.045, 0, .004, .008)]), 10), 'steel' if plate else 'leather2', capb=False, both=True)
        N['arm_' + n_] = (a, (sx * SHO[0] * (.86 if w else 1), SHO[1] - (.02 if w else 0), -.005), 'body')
        fo = Part(); t = 'skin2' if rolled else 'wool2' if w else 'wool'
        S(fo, rings(L([(-.235, 0, .004, .03, .033), (-.16, 0, .004, .043, .045), (-.06, 0, 0, .051, .053), (.0, 0, 0, .047, .049), (.035, 0, 0, .03, .034)]), 10), t)
        if not rolled and not w:
            S(fo, rings(L([(-.232, 0, .004, .043, .046), (-.215, 0, .004, .039, .042), (-.09, 0, .002, .056, .058), (-.07, 0, .002, .06, .062)]), 10), 'steel' if plate and over == 'jerkin' else 'leather2')
            for y in (-.19, -.12): S(fo, rings(L([(y - .009, 0, .003, .049 - y * -.02, .052 - y * -.02), (y + .009, 0, .003, .051 - y * -.02, .054 - y * -.02)]), 8), 'shade')
        elif w and not rolled: S(fo, rings(L([(-.23, 0, .004, .052, .054), (-.17, 0, .004, .046, .048)]), 10), 'linen')
        ht = 'leather2' if (armoured or over == 'cloak') and not w else 'skin2'     # gloves on those who fight or travel
        S(fo, rings(L([(-.325, -.002, .012, .026, .042), (-.29, 0, .006, .03, .045), (-.255, 0, .003, .028, .036), (-.225, 0, .003, .029, .033)]), 8, 2.6), ht)          # palm
        S(fo, rings(L([(-.405, -.034, .012, .012, .03), (-.385, -.022, .013, .016, .037), (-.35, -.006, .013, .02, .041), (-.315, -.001, .012, .023, .041)]), 8, 3.0), ht)   # curled fingers
        S(fo, rings(L([(-.345, -.028, .05, .012, .013), (-.31, -.016, .052, .015, .016), (-.27, -.004, .03, .017, .018)]), 6), ht)                                       # thumb
        N['forearm_' + n_] = (fo, (0, -ELB, 0), 'arm_' + n_)
        l = Part(); S(l, rings(L([(-KNEE - .02, 0, .004, .058, .062), (-.3, 0, .004, .068, .073), (-.12, .002, 0, .08, .088), (0, -.006, -.004, .084, .096), (.06, -.02, 0, .066, .08)]), 10), 'wool2')
        N['leg_' + n_] = (l, (sx * (.082 if w else .092), HIP, 0), 'body')
        sh = Part(); S(sh, rings(L([(-.3, 0, -.008, .044, .048), (-.12, 0, -.008, .06, .066), (0, 0, .004, .058, .062), (.045, 0, 0, .04, .046)]), 10), 'wool2')
        S(sh, rings(L([(-.4, 0, -.012, .052, .06), (-.3, 0, -.01, .053, .058), (-.16, 0, -.008, .068, .074), (-.085, 0, -.004, .074, .079)]), 10), 'leather2')
        S(sh, rings(L([(-.125, 0, -.006, .078, .083), (-.07, 0, -.004, .086, .09)]), 10, 2, lambda t: .02, seed), 'leather2')    # turned boot top
        for y, r in ((-.33, .06), (-.24, .066)): S(sh, rings(L([(y - .011, 0, -.01, r, r + .006), (y + .011, 0, -.01, r + .002, r + .008)]), 8), 'shade')
        if plate: S(sh, rings(L([(-.09, 0, .02, .056, .062), (-.02, 0, .026, .068, .066), (.05, 0, .02, .052, .056)]), 10), 'steel')
        ft = []
        for z, hw, hh in ((-.085, .034, .05), (-.06, .047, .075), (.0, .05, .085), (.06, .054, .062), (.12, .055, .045), (.165, .044, .034), (.185, .02, .018)):
            hw *= f * 1.04; ft.append([(sx * .008 * (z > .03) + hw * math.copysign(abs(math.cos(u)) ** .7, math.cos(u)), -.43 + (hh * max(0, math.sin(u)) ** .8), z) for u in np.linspace(-.35, math.pi + .35, 9)])
        S(sh, ft, 'leather2'); sole = [[(x * 1.06, -.432 + (.02 if y > -.425 else 0), z * 1.03) for x, y, z in r] for r in ft]; S(sh, sole, 'shade')
        N['shin_' + n_] = (sh, (0, -KNEE, 0), 'leg_' + n_)
    stout(N, 1 + (TRUNK - 1) * (.6 + .3 * STOCKY if w else 1), 1 + (LIMB - 1) * (.6 + .3 * STOCKY if w else 1))
    sc = sp.get('scale')
    if sc:
        for nm, (p, tr, par) in list(N.items()): k = sc * (1.3 if nm == 'head' else 1.0); p.pos = [v * k for v in p.pos]; N[nm] = (p, tuple(v * sc for v in tr), par)
    return N

def stout(N, trunk, limb):
    """Halfway between the first squat figures and life: thicker in the trunk and the limbs, no taller."""
    for nm, (p, t, par) in list(N.items()):
        k = trunk if nm == 'body' else limb if nm[:-2] in ('arm', 'forearm', 'leg', 'shin') else None
        if p is not None and k:
            hem = lambda y: max(.9 - (.9 - y) * 1.22, min(y, .1)) if STOCKY and nm == 'body' and y < .9 else y      # longer coats make shorter legs
            low = lambda y: 1 + .16 * STOCKY if nm[:4] == 'shin' and y < -.33 or nm[:7] == 'forearm' and y < -.23 else 1      # big feet and hands
            p.pos = [np.array([v[0] * k * low(v[1]), hem(v[1]), v[2] * k * low(v[1])]) for v in p.pos]
        if nm == 'head' and STOCKY and p is not None: p.pos = [np.array([v[0] * 1.08, v[1] * .9 - .055, v[2] * 1.02]) for v in p.pos]      # a short neck and a broad head
        if nm[:-2] in ('arm', 'leg'): N[nm] = (p, (t[0] * (trunk if nm[:3] == 'leg' else trunk * 1.0), t[1], t[2]), par)
    return N
# ---------- painted tiles ----------
def paint(TS, load):
    rng = np.random.default_rng(4)
    def noise(n, blur): a = np.asarray(Image.fromarray((rng.random((n, n)) * 255).astype('u1')).resize((TS, TS), Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur))).astype('f4'); return (a - a.mean()) / (a.std() + 1e-6)
    Y, X = np.mgrid[0:TS, 0:TS] / TS; im = lambda a: Image.fromarray(np.clip(a, 0, 255).astype('u1')); g3 = lambda a, c=(1, 1, 1): np.stack([a * k for k in c], 2); T = {}
    weave = np.sin(X * TS * 1.55) * np.sin(Y * TS * 1.55)
    def wool(m): return m * (1.08 - .42 * Y ** 2.2) + 9 * noise(6, 6) + 5 * noise(60, 1) + 4 * weave + 7 * np.sin(X * 2 * math.pi * 6 + noise(4, 20) * .8) * Y
    T['wool'] = im(g3(wool(196))); T['wool2'] = im(g3(wool(140)))
    lt = np.asarray(load('leather_worn.png')).astype('f4'); L = lt.mean(2, keepdims=True); L = (L - L.mean()) / L.std()
    edge = np.exp(-((Y - .04) / .035) ** 2) + np.exp(-((Y - .96) / .035) ** 2)
    T['leather2'] = im((np.array([58, 40, 29]) + L * 5) * (1.12 - .45 * Y[..., None]) + edge[..., None] * 16 + 5 * noise(12, 4)[..., None])
    st = 70 + 16 * np.sin(Y * 5 + .6) + 10 * noise(5, 14) + 5 * np.asarray(Image.fromarray((rng.random((TS, 6)) * 255).astype('u1')).resize((TS, TS), Image.BICUBIC)).astype('f4') / 60; T['steel'] = im(g3(st, (.93, .97, 1.03)) - np.maximum(noise(20, 3) - 1.3, 0)[..., None] * np.array([10, 30, 42]))
    ring = np.sin(X * 2 * math.pi * 22 + (np.floor(Y * 22) % 2) * math.pi) * np.cos(Y * 2 * math.pi * 22); T['mail'] = im(g3(62 + 32 * ring + 8 * noise(6, 8), (.94, .97, 1.04)))
    strand = np.sin(X * 2 * math.pi * 24 + 1.5 * np.sin(Y * 5) + noise(8, 8) * .9); T['hair2'] = im(np.array([62, 43, 30]) * (1.15 - .4 * Y)[..., None] + (strand * 11 + 5 * noise(40, 1))[..., None] * np.array([1, .8, .6]))
    T['shade'] = im(np.array([30, 24, 21]) + 3 * noise(10, 4)[..., None])
    sk = np.array([198., 132., 94.] if CHUNKY else [186., 130., 98.]); T['skin2'] = im(sk * (1.03 - .14 * Y)[..., None] + 4 * noise(8, 6)[..., None])
    for w in (0, 1):
        Q = 4; S = TS * Q; px = lambda x, y: ((x + .11) / .22 * S * .88 + S * .06, (1 - (y + .02) / .3) * S * .88 + S * .06)   # tile_uv keeps a 6% margin
        px = lambda x, y: ((x + .11) / .22 * S, (1 - (y + .02) / .3) * S)
        base = Image.new('RGB', (S, S), tuple(int(v) for v in sk * (1.05 if w else .98)))
        def soft(shapes, col, blur, al):
            nonlocal base
            m = Image.new('L', (S, S), 0); d = ImageDraw.Draw(m)
            for kind, p, wd in shapes:
                for sx in (1, -1):
                    q = [px(sx * x, y) for x, y in p]
                    if kind == 'e': (x0, y0), (x1, y1) = q; d.ellipse((min(x0, x1), min(y0, y1), max(x0, x1), max(y0, y1)), fill=int(255 * al))
                    elif kind == 'l': d.line(q, fill=int(255 * al), width=int(wd * S / .22), joint='curve')
                    else: d.polygon(q, fill=int(255 * al))
            base = Image.composite(Image.new('RGB', (S, S), col), base, m.filter(ImageFilter.GaussianBlur(blur * S)))
        soft([('e', [(.012, .118), (.052, .155)], 0)], (92, 56, 46), .014, .85)                                       # sockets
        soft([('p', [(.047, .102), (.064, .108), (.05, .055), (.034, .068)], 0)], (128, 82, 62), .014, .35 if w else .8)    # hollow cheeks
        soft([('e', [(.03, .1), (.058, .12)], 0), ('e', [(-.013, .098), (.013, .118)], 0)], (196, 112, 90), .015, .45)   # colour in cheeks and nose
        soft([('p', [(0, .2), (.05, .2), (.05, .17), (0, .165)], 0)], (188, 142, 114), .03, .4)
        soft([('p', [(-.05, .025), (.05, .025), (.07, -.03), (-.07, -.03)], 0)], (110, 74, 58), .018, .75)              # under the jaw
        if not w: soft([('p', [(0, .092), (.03, .088), (.055, .1), (.05, .05), (.02, .02), (0, .02)], 0)], (98, 78, 68), .013, .5)   # stubble
        soft([('l', [(.014, .106), (.024, .096), (.03, .082)], .0032)], (100, 62, 50), .003, .4 if w else .8)
        if not w: soft([('l', [(.006, .15), (.007, .163)], .002), ('l', [(0, .176), (.03, .179)], .0022), ('l', [(0, .188), (.026, .19)], .002), ('l', [(.049, .135), (.058, .13)], .0018), ('l', [(.024, .126), (.036, .1235)], .002)], (112, 72, 56), .002, .7)
        soft([('e', [(.0205, .1305), (.0425, .1385)], 0)], (158, 148, 134), .0015, 1)                                   # eyes
        soft([('e', [(.0265, .1295), (.0368, .1392)], 0)], (66, 76, 74) if not w else (74, 60, 40), .001, 1); soft([('e', [(.0285, .1315), (.0345, .1375)], 0)], (14, 12, 12), .0008, 1)
        soft([('l', [(.017, .133), (.024, .1378), (.033, .1392), (.041, .1375), (.047, .1335)], .0062 if w else .0036)], (42, 26, 22), .0012, 1)
        soft([('l', [(.02, .13), (.031, .1275), (.043, .131)], .002)], (120, 72, 60), .0018, .8)
        soft([('l', [(.011, .1465 if w else .1435), (.03, .154), (.053, .151)], .0045 if w else .0085)], (54, 37, 28), .002, .95)     # brows
        soft([('e', [(.004, .0965), (.012, .1015)], 0)], (74, 40, 34), .002, .9)
        soft([('p', [(0, .087), (.008, .0885), (.024, .078), (.012, .07), (0, .0685)], 0)], (158, 78, 70) if w else (150, 92, 78), .003, .85)
        soft([('l', [(0, .0785), (.012, .0795), (.025, .0775)], .0022)], (70, 34, 32), .0014, .95)
        if STOCKY:      # the weathered face of the first figures, fitted to this head's eyes and mouth
            f = Image.open(FACE).convert('RGB').resize((int(S * .655), int(S * .43)), Image.LANCZOS); fa = np.asarray(f).astype('f4'); fa = fa * (sk * 1.02) / fa.mean((0, 1)); m = Image.new('L', f.size, 0)
            ImageDraw.Draw(m).ellipse((f.width * .06, f.height * .06, f.width * .94, f.height * .97), fill=int(255 * (.5 if w else .92))); base.paste(im(fa), (int(S * .1725), int(S * .35)), m.filter(ImageFilter.GaussianBlur(.022 * S)))
        a = np.asarray(base.resize((TS, TS), Image.LANCZOS)).astype('f4') + 3 * noise(30, 1)[..., None]; T['face_f' if w else 'face_m'] = im(a)
    return T
