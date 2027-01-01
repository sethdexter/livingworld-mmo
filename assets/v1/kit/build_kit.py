"""Builds the modular building kit as glTF files, wonky example houses and preview renders.
usage: kit.py <textures_dir> <out_dir>
Units are metres, Y up. Grid: 2 m cells, 3 m storeys, walls 0.2 m thick.
Pieces are authored straight and on the grid so they snap. Each building then gets a smooth "wonk"
(see wonk()) applied to every vertex in building space, so pieces stay joined but no house is square.
"""
import sys, os, json, base64, math, shutil
import numpy as np
from PIL import Image

TEX_DIR, OUT = sys.argv[1], sys.argv[2]
CELL, STOREY, THICK, ROOF_RISE = 2.0, 3.0, 0.2, 2.6
SUB = 0.5  # faces are cut into squares about this size so they can bend
MATS = {  # name: (texture file, metres per tile, emissive)
    'timber': ('wall_timber_plaster_dirty.png', 4.0, 0),
    'stone': ('wall_stone.png', 3.0, 0),
    'slate': ('roof_slate_charcoal.png', 3.0, 0),
    'planks': ('wood_planks.png', 2.0, 0),
    'window': ('window_leaded.png', 1.0, 0.6),
    'thatch': ('roof_thatch_weathered.png', 3.0, 0),
    'brick': ('wall_brick_red.png', 2.4, 0),
    'awning_red': ('cloth_awning_red_faded.png', 2.0, 0),
    'awning_green': ('cloth_awning_green_faded.png', 2.0, 0),
    'hide': ('cloth_hide_tent.png', 3.0, 0),
    'linen': ('cloth_linen_dirty.png', 2.0, 0),
    'sail': ('cloth_sail_stained.png', 4.0, 0),
    'bone': ('bone_stained.png', 2.0, 0),
    'dark': ('shadow_dark.png', 2.0, 0),
    'cobbles': ('ground_cobbles.png', 3.0, 0),
    'iron': ('ground_scree.png', 1.5, 0),
    'leaves': ('ground_grass.png', 2.0, 0),
    'rock': ('ground_scree.png', 3.0, 0),
    'bark': ('bark_gnarled.png', 2.0, 0),
    'foliage': ('foliage_dark.png', 3.0, 0),
    'snow': ('ground_snow_patchy.png', 3.0, 0),
    'heather': ('ground_heather_moor.png', 2.5, 0),
    'cliff': ('cliff_rock.png', 4.0, 0),
    'ore': ('rock_ore_vein.png', 2.0, 0),
    'wheat': ('crop_wheat.png', 3.0, 0),
    'cabbage': ('crop_cabbage_rows.png', 3.0, 0),
    'toadstool': ('toadstool_cap.png', 1.5, 0),
    'marsh': ('ground_marsh.png', 3.0, 0),
    'soil': ('ground_ploughed_field.png', 3.0, 0),
    'earth': ('ground_mud_road.png', 3.0, 0),
    'water': ('water_dark.png', 4.0, 0),
    'dung': ('dung_straw.png', 2.0, 0),
    'ham': ('meat_roast.png', 1.0, 0),
    'crust': ('bread_crust.png', 0.6, 0),
    'plaster': ('wall_plaster_cream_cracked.png', 4.0, 0),
    'flame': ('flame_painted.png', 1.0, 1.0),
    'blackoak': ('wood_black_oak.png', 2.0, 0),
    'teal': ('wood_paint_teal.png', 2.0, 0),
    'red': ('wood_paint_red.png', 2.0, 0),
    'bluegrey': ('wood_paint_bluegrey.png', 2.0, 0),
    'lead': ('metal_lead.png', 1.5, 0),
    'flag': ('ground_flagstones_wet.png', 3.0, 0),
    'wrought': ('metal_iron_dark.png', 1.5, 0),
    'tarred': ('cloth_tarred.png', 3.0, 0),
    'sacking': ('cloth_sack.png', 1.5, 0),
}
TWO_SIDED = {'window', 'awning_red', 'awning_green', 'hide', 'sail', 'lead'
}


class Mesh:
    def __init__(self):
        self.prims = {}  # mat -> dict(pos, nrm, uv, idx)

    def _p(self, mat):
        return self.prims.setdefault(mat, dict(pos=[], nrm=[], uv=[], idx=[]))

    def poly(self, pts, mat, center, uvs=None):
        """Convex polygon (3 or 4 points). Winding is fixed so the normal points away from center."""
        pts = [np.asarray(p, float) for p in pts]
        n = np.cross(pts[1] - pts[0], pts[2] - pts[0]); n /= np.linalg.norm(n)
        if center is not None and np.dot(n, np.mean(pts, 0) - np.asarray(center, float)) < 0:
            pts = pts[::-1]; n = -n
            if uvs is not None: uvs = uvs[::-1]
        if uvs is None:
            m = MATS[mat][1]; a = np.abs(n)
            if a[1] >= a[0] and a[1] >= a[2]: uvs = [(p[0] / m, p[2] / m) for p in pts]
            elif a[0] >= a[2]: uvs = [(p[2] / m, -p[1] / m) for p in pts]
            else: uvs = [(p[0] / m, -p[1] / m) for p in pts]
        uvs = [np.asarray(u, float) for u in uvs]
        d = self._p(mat)
        if len(pts) == 4:
            nu = max(1, math.ceil(max(np.linalg.norm(pts[1] - pts[0]), np.linalg.norm(pts[2] - pts[3])) / SUB - 1e-6))
            nv = max(1, math.ceil(max(np.linalg.norm(pts[3] - pts[0]), np.linalg.norm(pts[2] - pts[1])) / SUB - 1e-6))
            b = len(d['pos'])
            for j in range(nv + 1):
                for i in range(nu + 1):
                    s, t = i / nu, j / nv
                    w = ((1 - s) * (1 - t), s * (1 - t), s * t, (1 - s) * t)
                    d['pos'].append(sum(wk * p for wk, p in zip(w, pts))); d['uv'].append(sum(wk * u for wk, u in zip(w, uvs))); d['nrm'].append(n)
            for j in range(nv):
                for i in range(nu):
                    a0 = b + j * (nu + 1) + i; a1 = a0 + 1; a3 = a0 + nu + 1; a2 = a3 + 1
                    d['idx'] += [a0, a1, a2, a0, a2, a3]
        else:
            def tri(p, u, depth):
                if depth == 0 or max(np.linalg.norm(p[i] - p[(i + 1) % 3]) for i in range(3)) <= SUB * 1.5:
                    b = len(d['pos'])
                    for pk, uk in zip(p, u): d['pos'].append(pk); d['uv'].append(uk); d['nrm'].append(n)
                    d['idx'] += [b, b + 1, b + 2]; return
                mp = [(p[i] + p[(i + 1) % 3]) / 2 for i in range(3)]; mu = [(u[i] + u[(i + 1) % 3]) / 2 for i in range(3)]
                tri([p[0], mp[0], mp[2]], [u[0], mu[0], mu[2]], depth - 1); tri([mp[0], p[1], mp[1]], [mu[0], u[1], mu[1]], depth - 1)
                tri([mp[2], mp[1], p[2]], [mu[2], mu[1], u[2]], depth - 1); tri(mp, mu, depth - 1)
            tri(pts, uvs, 3)

    def box(self, lo, hi, mat):
        (x0, y0, z0), (x1, y1, z1) = lo, hi
        c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
        for f in ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)],
                  [(x1, y0, z0), (x1, y0, z1), (x1, y1, z1), (x1, y1, z0)], [(x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0)],
                  [(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)]):
            self.poly(f, mat, c)

    def add(self, other, rot_deg=0, offset=(0, 0, 0)):
        t = math.radians(rot_deg); c, s = math.cos(t), math.sin(t)
        R = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
        for mat, d in other.prims.items():
            e = self._p(mat); b = len(e['pos'])
            e['pos'] += [R @ p + np.asarray(offset, float) for p in d['pos']]
            e['nrm'] += [R @ n for n in d['nrm']]
            e['uv'] += d['uv']; e['idx'] += [i + b for i in d['idx']]
        return self

    def deform(self, fn):
        """Moves every vertex with fn (N x 3 array in, N x 3 out) and rebuilds the normals."""
        for d in self.prims.values():
            P = fn(np.array(d['pos'], float)); I = np.array(d['idx']).reshape(-1, 3)
            fnorm = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
            N = np.zeros_like(P)
            for k in range(3): np.add.at(N, I[:, k], fnorm)
            N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
            d['pos'] = list(P); d['nrm'] = list(N)
        return self

    def write(self, path):
        buf = b''; views = []; accs = []; prims = []; mats = []; texs = []; imgs = []
        def acc(arr, ctype, typ, target, minmax=False):
            nonlocal buf
            raw = arr.tobytes(); off = len(buf); buf += raw + b'\0' * (-len(raw) % 4)
            views.append(dict(buffer=0, byteOffset=off, byteLength=len(raw), target=target))
            a = dict(bufferView=len(views) - 1, componentType=ctype, count=len(arr), type=typ)
            if minmax: a['min'] = arr.min(0).tolist(); a['max'] = arr.max(0).tolist()
            accs.append(a); return len(accs) - 1
        for mat, d in self.prims.items():
            file, _, emis = MATS[mat]
            imgs.append(dict(uri='textures/' + file)); texs.append(dict(source=len(imgs) - 1, sampler=0))
            m = dict(name=mat, pbrMetallicRoughness=dict(baseColorTexture=dict(index=len(texs) - 1), metallicFactor=0.0, roughnessFactor=1.0),
                     doubleSided=(mat in TWO_SIDED))
            if emis: m['emissiveTexture'] = dict(index=len(texs) - 1); m['emissiveFactor'] = [emis] * 3
            mats.append(m)
            big = len(d['pos']) >= 65536
            prims.append(dict(attributes=dict(POSITION=acc(np.array(d['pos'], 'f4'), 5126, 'VEC3', 34962, True),
                                              NORMAL=acc(np.array(d['nrm'], 'f4'), 5126, 'VEC3', 34962),
                                              TEXCOORD_0=acc(np.array(d['uv'], 'f4'), 5126, 'VEC2', 34962)),
                              indices=acc(np.array(d['idx'], 'u4' if big else 'u2'), 5125 if big else 5123, 'SCALAR', 34963),
                              material=len(mats) - 1))
        name = os.path.splitext(os.path.basename(path))[0]
        g = dict(asset=dict(version='2.0', generator='livingworld kit.py'), scene=0, scenes=[dict(nodes=[0])],
                 nodes=[dict(mesh=0, name=name)], meshes=[dict(name=name, primitives=prims)], materials=mats, textures=texs, images=imgs,
                 samplers=[dict(magFilter=9729, minFilter=9987, wrapS=10497, wrapT=10497)], accessors=accs, bufferViews=views,
                 buffers=[dict(byteLength=len(buf), uri='data:application/octet-stream;base64,' + base64.b64encode(buf).decode())])
        json.dump(g, open(path, 'w'))

    def tris(self):
        return sum(len(d['idx']) // 3 for d in self.prims.values())


W, H, T = CELL / 2, STOREY, THICK / 2

def wall(mat):
    m = Mesh(); m.box((-W, 0, -T), (W, H, T), mat); return m

def wall_hole(mat, x0, x1, y0, y1, pane):
    m = Mesh()
    m.box((-W, 0, -T), (x0, H, T), mat); m.box((x1, 0, -T), (W, H, T), mat)
    m.box((x0, y1, -T), (x1, H, T), mat)
    if y0 > 0: m.box((x0, 0, -T), (x1, y0, T), mat)
    f, p = 0.12, T + 0.06  # chunky oak frame, proud of the wall
    m.box((x0 - 0.04, y0, -p), (x0 + f, y1, p), 'planks'); m.box((x1 - f, y0, -p), (x1 + 0.04, y1, p), 'planks')
    m.box((x0 - 0.1, y1 - f, -p), (x1 + 0.1, y1 + 0.06, p), 'planks')
    if y0 > 0: m.box((x0 - 0.1, y0 - 0.06, -p - 0.04), (x1 + 0.1, y0 + f, p + 0.04), 'planks')
    if pane:
        m.poly([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], 'window', None, [(0, 1), (1, 1), (1, 0), (0, 0)])
    return m

def door():  # origin at the hinge edge, bottom; swings about Y
    m = Mesh(); m.box((0, 0, -0.04), (1.0, 2.1, 0.04), 'planks'); return m

def shutters(m, x0, x1, y0, y1, z):  # a pair of plank shutters folded back against the wall on the +Z side
    for a, b in ((x0 - 0.42, x0 - 0.04), (x1 + 0.04, x1 + 0.42)):
        m.box((a, y0, z), (b, y1, z + 0.05), 'planks'); m.box((a, y0 + 0.15, z + 0.05), (b, y0 + 0.22, z + 0.08), 'iron'); m.box((a, y1 - 0.22, z + 0.05), (b, y1 - 0.15, z + 0.08), 'iron')
    return m

def wall_door_porch(mat, roof):  # doorway with a small pitched hood on posts, on the +Z side
    m = wall_hole(mat, -0.5, 0.5, 0, 2.1, False)
    for x in (-0.75, 0.65): m.box((x, 0, 0.75), (x + 0.1, 2.25, 0.85), 'planks'); m.box((x, 2.15, T), (x + 0.1, 2.25, 0.85), 'planks')
    c = (0, 2.3, 0.5)
    for sx in (1, -1):
        m.poly([(0, 2.85, T), (0, 2.85, 1.0), (sx * 0.95, 2.2, 1.0), (sx * 0.95, 2.2, T)], roof, c); m.poly([(0, 2.78, T), (0, 2.78, 1.0), (sx * 0.95, 2.13, 1.0), (sx * 0.95, 2.13, T)], 'planks', (0, 3.5, 0.5))
    m.poly([(-0.95, 2.2, 1.0), (0.95, 2.2, 1.0), (0, 2.85, 1.0)], 'planks', c)
    return m

def door_leaf(w, h, studded):  # origin at the hinge edge, bottom; swings about Y
    m = Mesh(); m.box((0, 0, -0.04), (w, h, 0.04), 'planks')
    for y in ((0.3, h - 0.4) if studded else ()): m.box((0, y, -0.06), (w * 0.85, y + 0.1, 0.06), 'iron')
    if not studded:   # barn door: Z brace
        m.box((0.05, 0.2, 0.04), (w - 0.05, 0.32, 0.07), 'planks'); m.box((0.05, h - 0.32, 0.04), (w - 0.05, h - 0.2, 0.07), 'planks')
    return m

def floor():
    m = Mesh(); m.box((-W, -0.15, -W), (W, 0, W), 'planks'); return m

def post():
    m = Mesh(); m.box((-0.19, 0, -0.19), (0.19, H, 0.19), 'planks'); return m

def beam():  # heavy beam along the outside of a wall line, centred on y = 0 (put it at a storey line)
    m = Mesh(); m.box((-W, -0.17, T), (W, 0.17, T + 0.24), 'planks'); return m

def stairs():  # 1 m wide, climbs one storey over two cells, towards -Z
    m = Mesh(); n = 15; rise, tread = H / n, 2 * CELL / n
    for i in range(n):
        m.box((-0.5, 0, CELL - (i + 1) * tread), (0.5, (i + 1) * rise, CELL - i * tread), 'planks')
    return m

def stairs_steep():  # 1 m wide, climbs one storey over ONE cell (2 m), towards -Z; for houses only two cells deep
    m = Mesh(); n = 12; rise, tread = H / n, CELL / n
    for i in range(n):
        m.box((-0.5, max(0, (i - 2) * rise), W - (i + 1) * tread), (0.5, (i + 1) * rise, W - i * tread), 'planks')
    return m

def roof_slope(mat='slate', over_l=0.0, over_r=0.0, rise=None):  # one cell; eave at +Z (y=0), rises ROOF_RISE to -Z; thick, with eave overhang
    rise = ROOF_RISE if rise is None else rise
    m = Mesh(); th = 0.26 if mat == 'slate' else 0.45; ov = 0.5; s = MATS[mat][1]
    d = np.array([0, rise, -CELL]); L0 = np.linalg.norm(d); d /= L0
    up = np.array([0, CELL, rise]) / L0 * th
    lo, hi = np.array([0, 0, W]) - d * ov, np.array([0, rise, -W]); L = L0 + ov
    x0, x1 = -W - over_l, W + over_r
    def q(a, b): return [np.array([x0, *a[1:]]), np.array([x1, *a[1:]]), np.array([x1, *b[1:]]), np.array([x0, *b[1:]])]
    c = (lo + hi) / 2 + up / 2
    m.poly(q(lo + up, hi + up), mat, c, [(x0 / s, L / s), (x1 / s, L / s), (x1 / s, 0), (x0 / s, 0)])
    m.poly(q(lo, hi), 'planks', c)
    m.poly(q(lo, lo + up), 'planks', c); m.poly(q(hi, hi + up), 'planks', c)
    for x in (x0, x1):
        m.poly([(x, *lo[1:]), (x, *hi[1:]), (x, *(hi + up)[1:]), (x, *(lo + up)[1:])], 'planks', c)
    return m

def ridge():  # ridge beam, one cell long, origin on the ridge line at roof-rise height
    m = Mesh(); m.box((-W, 0.0, -0.3), (W, 0.42, 0.3), 'planks'); return m

def ridge_thatch():  # bundled thatch ridge roll, one cell long, same placing as roof_ridge
    m = Mesh(); n = 5; pts = [(0.5 * math.cos(math.pi * k / n), 0.02 + 0.5 * math.sin(math.pi * k / n)) for k in range(n + 1)]
    for k in range(n): a, b = pts[k], pts[k + 1]; m.poly([(-W, a[1], a[0]), (W, a[1], a[0]), (W, b[1], b[0]), (-W, b[1], b[0])], 'thatch', (0, -5, 0), [(0, k / n * 0.4), (0.66, k / n * 0.4), (0.66, (k + 1) / n * 0.4), (0, (k + 1) / n * 0.4)])
    for x in (-W, W): m.poly([(x, y, z) for z, y in pts], 'thatch', (0, 0.2, 0))
    for x in (-0.6, 0.5): m.box((x, 0.0, -0.56), (x + 0.07, 0.56, 0.56), 'bark')
    return m

def gable(mat, rise=None):  # right triangle wall under a roof slope: low at -X, high at +X
    rise = ROOF_RISE if rise is None else rise
    m = Mesh(); a, b, c3 = (-W, 0), (W, 0), (W, rise); cen = (W / 3, rise / 3, 0)
    m.poly([(*a, T), (*b, T), (*c3, T)], mat, cen); m.poly([(*a, -T), (*b, -T), (*c3, -T)], mat, cen)
    for p, q in ((a, b), (b, c3), (c3, a)):
        m.poly([(*p, -T), (*q, -T), (*q, T), (*p, T)], 'planks', cen)
    return m

def _roof_th(mat): return (0.26 if mat == 'slate' else 0.45) * math.hypot(CELL, ROOF_RISE) / CELL   # vertical thickness that matches the slope pieces

def roof_corner(mat, kind):
    """One cell, base at y = 0 like a slope. hip: outer corner, eaves on +Z and +X, rising to the -X -Z corner.
    valley: inner corner where two roofs meet, low point at the +X +Z corner, high along -X and -Z. chamfer: the hip cut along the cell diagonal
    (from the -X +Z corner to the +X -Z corner) for a 45 degree corner, to sit over wall_*_diagonal and gable_timber_diagonal."""
    m = Mesh(); R_ = ROOF_RISE; tv = _roof_th(mat); o = 0.5 * CELL / math.hypot(CELL, R_); dr = o * R_ / CELL
    if kind == 'hip': tris = [[(-W, -dr, W + o), (W + o, -dr, W + o), (-W, R_, -W)], [(W + o, -dr, W + o), (W + o, -dr, -W), (-W, R_, -W)]]; eaves = [((-W, -dr, W + o), (W + o, -dr, W + o)), ((W + o, -dr, W + o), (W + o, -dr, -W))]
    elif kind == 'valley': tris = [[(W, 0, W), (W, R_, -W), (-W, R_, -W)], [(W, 0, W), (-W, R_, -W), (-W, R_, W)]]; eaves = []
    else:
        e = 0.25; d2 = e * R_ / CELL; mid = (0, R_ / 2, 0)
        tris = [[(-W, 0, W), mid, (-W, R_, -W)], [(W, 0, -W), (-W, R_, -W), mid],
                [(-W, 0, W), (-W + e, -d2, W + e), (e, R_ / 2 - d2, e), mid], [(W, 0, -W), mid, (e, R_ / 2 - d2, e), (W + e, -d2, -W + e)]]
        eaves = [((-W + e, -d2, W + e), (e, R_ / 2 - d2, e)), ((e, R_ / 2 - d2, e), (W + e, -d2, -W + e))]
    for t in tris:
        m.poly([(x, y + tv, z) for x, y, z in t], mat, (0, -50, 0)); m.poly(t, 'planks', (0, 50, 0))
    for a, b in eaves: m.poly([a, b, (b[0], b[1] + tv, b[2]), (a[0], a[1] + tv, a[2])], 'planks', (0, 0, 0))
    return m

def dormer(mat):  # a whole slope cell with a small gabled dormer window looking out over the eave (+Z)
    m = roof_slope(mat); R_ = ROOF_RISE; ys = lambda z: R_ * (W - z) / CELL; zf = 0.45; yb, ye, yr = ys(zf) - 0.1, 2.0, 2.55; ze, zr = W - ye * CELL / R_, W - yr * CELL / R_; c = (0, 1.6, -0.2)
    m.poly([(-0.6, yb, zf), (0.6, yb, zf), (0.6, ye, zf), (-0.6, ye, zf)], 'timber', c, [(0, 0.3), (0.3, 0.3), (0.3, 0.05), (0, 0.05)]); m.poly([(-0.6, ye, zf), (0.6, ye, zf), (0, yr - 0.08, zf)], 'timber', c, [(0, 0.3), (0.3, 0.3), (0.15, 0.2)])
    m.poly([(-0.36, 1.15, zf + 0.02), (0.36, 1.15, zf + 0.02), (0.36, 1.9, zf + 0.02), (-0.36, 1.9, zf + 0.02)], 'window', None, [(0, 1), (1, 1), (1, 0), (0, 0)])
    for a, b in (((-0.44, 1.07), (0.44, 1.15)), ((-0.44, 1.9), (0.44, 1.98)), ((-0.44, 1.07), (-0.36, 1.98)), ((0.36, 1.07), (0.44, 1.98))): m.box((a[0], a[1], zf + 0.01), (b[0], b[1], zf + 0.07), 'planks')
    for sx in (1, -1):
        m.poly([(sx * 0.6, yb, zf), (sx * 0.6, ye, zf), (sx * 0.6, ye, ze)], 'timber', c, [(0, 0.3), (0, 0.05), (0.3, 0.05)])
        m.poly([(sx * 0.8, ye - 0.08, zf + 0.25), (sx * 0.8, ye - 0.08, ze), (0, yr, zr), (0, yr, zf + 0.25)], mat, (0, 0, 0)); m.poly([(sx * 0.8, ye - 0.16, zf + 0.25), (sx * 0.8, ye - 0.16, ze), (0, yr - 0.08, zr), (0, yr - 0.08, zf + 0.25)], 'planks', (0, 9, 0))
    return m

DG = W * math.sqrt(2)
def diagonal(kind, mat='timber'):
    """Pieces for a 45 degree corner. Each sits at the CELL CENTRE and runs from the cell's -X +Z corner to its +X -Z corner; outdoors is the +X +Z side.
    Turn in 90 degree steps for the other three corners."""
    global W
    m = Mesh()
    if kind in ('wall', 'window'):
        keep = W; W = DG
        m = wall(mat) if kind == 'wall' else wall_hole(mat, -0.4, 0.4, 1.1, 2.1, True)
        W = keep
    if kind == 'beam': m.box((-DG, -0.22, T - 0.02), (DG, 0.06, T + 0.22), 'planks')
    if kind == 'gable':
        a, b, c3 = (-DG, 0), (DG, 0), (0, ROOF_RISE / 2); cen = (0, 0.4, 0)
        m.poly([(*a, T), (*b, T), (*c3, T)], mat, cen); m.poly([(*a, -T), (*b, -T), (*c3, -T)], mat, cen)
        for p, q in ((a, b), (b, c3), (c3, a)): m.poly([(*p, -T), (*q, -T), (*q, T), (*p, T)], 'planks', cen)
    if kind == 'floor':   # triangular half cell on the indoor side, already in place (no turn baked in)
        t = [(-W, -W), (W, -W), (-W, W)]; c = (-W / 3, -0.07, -W / 3)
        m.poly([(x, 0, z) for x, z in t], 'planks', (0, -9, 0)); m.poly([(x, -0.15, z) for x, z in t], 'planks', (0, 9, 0))
        for k in range(3): (x0, z0), (x1, z1) = t[k], t[(k + 1) % 3]; m.poly([(x0, -0.15, z0), (x1, -0.15, z1), (x1, 0, z1), (x0, 0, z0)], 'planks', c)
        return m
    return Mesh().add(m, 45)

def mirror_x(m):  # mirror a mesh left to right (keeps faces the right way round)
    for d in m.prims.values():
        I = np.array(d['idx']).reshape(-1, 3)[:, [0, 2, 1]]; d['idx'] = [int(v) for v in I.reshape(-1)]
    return m.deform(lambda P: P * np.array([-1.0, 1.0, 1.0]))

def partition(kind):  # thin indoor wall on a cell edge (0.12 m thick), full storey height; 'door' has an open doorway 0.9 m wide
    m = Mesh(); t = 0.06; mat = 'planks' if kind == 'plank' else 'timber'
    if kind == 'door':
        m.box((-W, 0, -t), (-0.45, H, t), mat); m.box((0.45, 0, -t), (W, H, t), mat); m.box((-0.45, 2.05, -t), (0.45, H, t), mat)
        for x in (-0.53, 0.45): m.box((x, 0, -0.09), (x + 0.08, 2.05, 0.09), 'planks')
        m.box((-0.53, 2.05, -0.09), (0.53, 2.15, 0.09), 'planks')
    else:
        m.box((-W, 0, -t), (W, H, t), mat)
        if kind == 'plank':
            for y in (0.9, 2.1): m.box((-W, y, -0.09), (W, y + 0.1, 0.09), 'planks')
    return m

def fireplace():  # stone hearth against the indoor side of a wall: placed like that wall, stands 0.75 m into the room (-Z), breast up to the ceiling
    m = Mesh(); z0, z1 = -0.75, -T
    m.box((-0.8, 0, z0), (-0.45, 1.25, z1), 'stone'); m.box((0.45, 0, z0), (0.8, 1.25, z1), 'stone')
    m.box((-0.8, 1.25, z0), (0.8, 1.5, z1), 'stone'); m.box((-0.92, 1.5, z0 - 0.1), (0.92, 1.6, z1), 'planks')   # lintel and oak mantel
    m.box((-0.6, 1.6, -0.6), (0.6, H, z1), 'stone'); m.box((-0.45, 0, -0.3), (0.45, 1.25, z1), 'brick')   # breast and fire back
    m.box((-0.95, 0, z0 - 0.35), (0.95, 0.08, z1), 'stone')   # hearth slab
    m.box((-0.3, 0.08, -0.62), (0.3, 0.3, -0.34), 'window')   # the fire: glows like the windows
    for x in (-0.32, 0.26): m.box((x, 0.08, -0.7), (x + 0.06, 0.42, -0.64), 'iron')
    return m

def ladder():  # ladder for one storey: stands in a cell, foot at local (-0.5, 0.35), leans to the -Z side, top pokes 0.8 m through the hatch above
    m = Mesh(); top = H + 0.8; z_at = lambda y: 0.35 - y / H * 1.0
    for x in (-0.76, -0.3):
        c = (x + 0.03, top / 2, z_at(top / 2)); A = [(x, 0, 0.31), (x, 0, 0.39), (x + 0.06, 0, 0.39), (x + 0.06, 0, 0.31)]; B = [(px, top, pz - 0.35 + z_at(top)) for px, _, pz in A]
        for i in range(4): j = (i + 1) % 4; m.poly([A[i], A[j], B[j], B[i]], 'planks', c)
        m.poly(B, 'planks', c)
    y = 0.3
    while y < top - 0.1: m.box((-0.72, y - 0.025, z_at(y) - 0.03), (-0.26, y + 0.025, z_at(y) + 0.03), 'planks'); y += 0.3
    return m

def floor_hatch():  # floor cell with a ladder hole at local x -0.95..-0.05, z -0.95..-0.05 (matches ladder_plank in the cell below)
    m = Mesh()
    m.box((-W, -0.15, -0.05), (W, 0, W), 'planks'); m.box((-0.05, -0.15, -W), (W, 0, -0.05), 'planks')
    m.box((-W, -0.15, -W), (-0.95, 0, -0.05), 'planks'); m.box((-0.95, -0.15, -W), (-0.05, 0, -0.95), 'planks')
    return m

def spin_z(m, deg):  # turn a mesh about its Z axis
    a = math.radians(deg); c, sn = math.cos(a), math.sin(a)
    return m.deform(lambda P: np.stack([P[:, 0] * c - P[:, 1] * sn, P[:, 0] * sn + P[:, 1] * c, P[:, 2]], 1))

def waterwheel():  # undershot mill wheel 5.4 m across and 1.3 m wide over the paddles, origin at the hub, axle along +Z; spin it about Z in the game
    m = Mesh(); R = 2.7; n = 12
    m.box((-0.22, -0.22, -0.8), (0.22, 0.22, 0.8), 'planks')
    for k in range(n):
        one = Mesh()
        one.box((-0.05, R - 0.75, -0.65), (0.05, R, 0.65), 'planks')   # broad paddle that sticks out past the rims
        for z in (-0.5, 0.4): one.box((-0.62, R - 0.52, z), (0.62, R - 0.3, z + 0.1), 'dark')   # two dark rims
        if k % 2 == 0:
            for z in (-0.48, 0.4): one.box((-0.07, 0.15, z), (0.07, R - 0.4, z + 0.08), 'planks')   # spokes
        m.add(spin_z(one, 360 / n * k + 7), 0, (0, 0, 0))
    return m

def site(kind):  # work sites for gathering and crafting
    m = Mesh()
    if kind == 'saw_frame':   # sawmill bed: a log on a carriage under an upright frame saw, 5 m along X
        for z in (-0.55, 0.55): m.box((-2.5, 0.5, z - 0.08), (2.5, 0.68, z + 0.08), 'planks')
        for x in (-2.3, -0.8, 0.8, 2.3):
            for z in (-0.55, 0.55): m.box((x - 0.08, 0, z - 0.08), (x + 0.08, 0.5, z + 0.08), 'planks')
            m.box((x - 0.06, 0.4, -0.55), (x + 0.06, 0.5, 0.55), 'planks')
        log(m, -2.2, 1.0, 1.0, 0, 0.3, 'bark')
        for z in (-0.85, 0.85): m.box((-0.12, 0, z - 0.1), (0.12, 3.0, z + 0.1), 'planks')
        m.box((-0.14, 2.8, -0.95), (0.14, 3.0, 0.95), 'planks'); m.box((-0.02, 0.5, -0.04), (0.02, 2.8, 0.04), 'iron')
        for z in (-0.3, 0.3): m.box((-0.05, 0.6, z - 0.03), (0.05, 2.7, z + 0.03), 'planks')
        m.box((-0.06, 2.6, -0.34), (0.06, 2.7, 0.34), 'planks')
        for i in range(3): m.box((1.6, 0.68 + i * 0.07, -0.5 + 0.02 * i), (2.5, 0.73 + i * 0.07, 0.45), 'planks')
    elif kind == 'mine_entrance':   # adit into a rock mound: opening 2 m wide and 2.3 m high faces +Z, dark inside
        g = lumps('cliff', [(-2.4, 1.2, -1.6, 2.6, 0.85), (2.5, 1.0, -1.4, 2.4, 0.8), (0, 2.6, -2.6, 3.2, 0.75), (-1.0, 0.6, -4.6, 2.6, 0.7), (1.8, 0.5, -4.2, 2.2, 0.7)], seed=9); m.add(g, 0, (0, 0, 0))
        m.box((-1.05, 0, -2.4), (1.05, 2.4, 0.12), 'dark')   # the dark tunnel mouth
        for x in (-1.25, 0.95): m.box((x, 0, 0.1), (x + 0.3, 2.5, 0.45), 'planks')
        m.box((-1.5, 2.4, 0.05), (1.5, 2.72, 0.5), 'planks')
        for x in (-0.95, 0.65):
            m.box((x, 0.02, -2.0), (x + 0.3, 0.12, 2.6), 'planks')
        for z in (-1.2, -0.2, 0.8, 1.8): m.box((-1.0, 0, z), (1.0, 0.06, z + 0.22), 'planks')   # cart track
        m.box((1.3, 1.9, 0.3), (1.38, 2.3, 0.38), 'iron'); m.box((1.22, 1.55, 0.22), (1.46, 1.9, 0.46), 'window')   # lantern on the post
    elif kind == 'ore_cart':   # small four-wheeled mine cart heaped with ore, 1.5 m, runs along Z
        m.box((-0.5, 0.35, -0.75), (0.5, 0.42, 0.75), 'planks')
        for x0, x1, z0, z1 in ((-0.55, -0.48, -0.78, 0.78), (0.48, 0.55, -0.78, 0.78), (-0.55, 0.55, -0.82, -0.75), (-0.55, 0.55, 0.75, 0.82)): m.box((x0, 0.35, z0), (x1, 1.0, z1), 'planks')
        for y in (0.5, 0.9): m.box((-0.57, y, -0.84), (0.57, y + 0.06, 0.84), 'iron')
        for z in (-0.45, 0.45):
            for x in (-0.62, 0.62): wheel(m, x, 0.25, z, 0.25, 0.05)
        m.add(lumps('ore', [(0, 1.0, 0, 0.5, 0.6), (0.1, 0.98, 0.4, 0.38, 0.6), (-0.1, 0.98, -0.4, 0.4, 0.6)], seed=4), 0, (0, 0, 0))
    elif kind == 'mine_support':   # timber set for tunnels and pit edges: two leaning legs and a cap, 2.4 m wide
        for sg in (-1, 1): limb(m, [(sg * 1.2, 0, 0), (sg * 1.0, 2.4, 0)], [0.16, 0.14], 'bark', n=6)
        limb(m, [(-1.35, 2.5, 0), (1.35, 2.5, 0)], [0.17, 0.15], 'bark', n=6)
        for sg in (-1, 1): m.box((sg * 0.95 - 0.04, 1.7, -0.05), (sg * 0.95 + 0.04, 1.78, 0.05), 'iron')
    elif kind == 'quarry_hoist':   # sheerlegs hoist: two tall legs leaning out over +Z, a windlass at the back and a block of stone on the rope
        for sg in (-1, 1): limb(m, [(sg * 1.3, 0, -0.4), (sg * 0.12, 5.2 + sg * 0.25, 1.5)], [0.3, 0.17 + sg * 0.03], 'bark', n=6)
        limb(m, [(0, 0, -2.6), (0, 5.2, 1.5)], [0.24, 0.15], 'bark', n=6)
        m.box((-1.3, 1.5, -0.35), (1.3, 1.62, -0.22), 'planks')
        for x in (-0.7, 0.62): m.box((x, 0, -1.9), (x + 0.1, 1.1, -1.75), 'planks')
        log(m, -0.8, 0.8, 0.95, -1.82, 0.16, 'planks')
        for sg in (-1, 1): m.box((sg * 0.95 - 0.03, 0.6, -1.85), (sg * 0.95 + 0.03, 1.3, -1.79), 'planks'); m.box((sg * 0.95 - 0.03, 0.92, -2.2), (sg * 0.95 + 0.03, 0.98, -1.45), 'planks')
        limb(m, [(0, 0.95, -1.82), (0, 5.1, 1.5)], [0.03, 0.03], 'hide', n=4); limb(m, [(0, 5.1, 1.55), (0, 1.75, 1.55)], [0.03, 0.03], 'hide', n=4)
        m.box((-0.12, 4.75, 1.4), (0.12, 5.05, 1.7), 'iron'); m.box((-0.5, 0.95, 1.1), (0.5, 1.7, 1.95), 'stone')
        for x in (-0.3, 0.3): m.box((x - 0.03, 0.93, 1.08), (x + 0.03, 1.74, 1.97), 'hide')
    elif kind == 'footbridge':   # plank footbridge over a stream: 6 m along X, 1.6 m wide, humped deck (0.5 m at the middle), rails; ends meet the ground at y = 0
        n = 12; hump = lambda x: 0.5 * (1 - (x / 3.0) ** 2)
        for i in range(n):
            x0, x1 = -3 + i * 0.5, -3 + (i + 1) * 0.5; y0, y1 = hump(x0), hump(x1)
            m.poly([(x0 + 0.02, y0, -0.8), (x1 - 0.02, y1, -0.8), (x1 - 0.02, y1, 0.8), (x0 + 0.02, y0, 0.8)], 'planks', (0, -9, 0)); m.poly([(x0, y0 - 0.1, -0.8), (x1, y1 - 0.1, -0.8), (x1, y1 - 0.1, 0.8), (x0, y0 - 0.1, 0.8)], 'planks', (0, 9, 0))
            for z in (-0.8, 0.8): m.poly([(x0, y0 - 0.1, z), (x1, y1 - 0.1, z), (x1, y1, z), (x0, y0, z)], 'planks', (0, 0, 0))
        for z in (-0.72, 0.72):
            limb(m, [(-3.1, -0.3, z), (-1.5, 0.2, z), (0, 0.33, z), (1.5, 0.2, z), (3.1, -0.3, z)], [0.13, 0.13, 0.13, 0.13, 0.13], 'bark', n=5)
            for x in (-2.6, -0.9, 0.9, 2.6): limb(m, [(x, hump(x) - 0.2, z * 1.08), (x * 1.02, hump(x) + 1.05, z * 1.12)], [0.06, 0.05], 'bark', n=5)
            limb(m, [(-2.9, hump(-2.6) + 0.9, z * 1.12), (-0.9, hump(-0.9) + 1.0, z * 1.14), (0.9, hump(0.9) + 0.92, z * 1.1), (2.9, hump(2.6) + 1.0, z * 1.13)], [0.045, 0.045, 0.045, 0.045], 'bark', n=5)
        for x in (-1.6, 1.6):
            for z in (-0.6, 0.6): limb(m, [(x, hump(x) - 0.1, z), (x * 1.05, -1.6, z)], [0.1, 0.1], 'bark', n=5)
    elif kind == 'chest':   # iron-bound chest, 0.9 m
        m.box((-0.45, 0, -0.28), (0.45, 0.42, 0.28), 'planks'); m.box((-0.47, 0.42, -0.3), (0.47, 0.56, 0.3), 'planks'); m.box((-0.4, 0.56, -0.22), (0.4, 0.62, 0.22), 'planks')
        for x in (-0.32, 0.26): m.box((x, 0, -0.31), (x + 0.06, 0.63, 0.31), 'iron')
        m.box((-0.05, 0.3, 0.28), (0.05, 0.44, 0.33), 'iron')
    elif kind == 'cupboard':   # tall crooked cupboard, 1 m wide and 1.9 m high, doors on +Z
        m.box((-0.5, 0.1, -0.25), (0.5, 1.85, 0.2), 'planks'); m.box((-0.55, 1.85, -0.28), (0.55, 1.93, 0.26), 'planks')
        for x in (-0.48, 0.4): m.box((x, 0, -0.22), (x + 0.08, 0.1, 0.18), 'planks')
        for x in (-0.46, 0.02): m.box((x, 0.2, 0.2), (x + 0.44, 1.75, 0.24), 'planks')
        for x in (-0.07, 0.03): m.box((x, 0.95, 0.24), (x + 0.04, 1.1, 0.27), 'iron')
        m.deform(lambda P: P + np.stack([P[:, 1] * 0.03, 0 * P[:, 1], 0 * P[:, 1]], 1))
    elif kind == 'candle_table':   # small round side table with a lit candle (the flame glows like the windows)
        prism(m, 0, 0, 0.32, 0.6, 0.65, 'planks', n=8); prism(m, 0, 0, 0.05, 0.05, 0.6, 'planks', n=6); prism(m, 0, 0, 0.22, 0, 0.05, 'planks', n=8)
        prism(m, 0.05, 0, 0.09, 0.65, 0.68, 'iron', n=6); prism(m, 0.05, 0, 0.03, 0.68, 0.86, 'linen', n=6); m.box((0.03, 0.86, -0.02), (0.07, 0.93, 0.02), 'window')
    elif kind == 'rug':   # worn woven rug, 1.6 by 1.1 m, lies on a floor
        m.box((-0.8, 0.0, -0.55), (0.8, 0.025, 0.55), 'awning_red')
        for x in (-0.86, 0.8): m.box((x, 0.0, -0.5), (x + 0.06, 0.02, 0.5), 'linen')
    return m

def spire(mat):  # pointed roof over one cell, for a turret: base at y = 0 like a slope, point 3 m up
    m = Mesh(); e = W + 0.55; yb = -0.35; ap = (0, 3.4, 0); cs = [(-e, yb, e), (e, yb, e), (e, yb, -e), (-e, yb, -e)]; f = 0.62; ms = [(-f, 0.9, f), (f, 0.9, f), (f, 0.9, -f), (-f, 0.9, -f)]   # flared: shallow skirt, steep point
    for k in range(4): m.poly([cs[k], cs[(k + 1) % 4], ms[(k + 1) % 4], ms[k]], mat, (0, 0, 0)); m.poly([ms[k], ms[(k + 1) % 4], ap], mat, (0, 0, 0))
    m.poly(cs, 'planks', (0, 5, 0)); m.box((-0.06, 3.2, -0.06), (0.06, 4.1, 0.06), 'iron'); return m

def balcony():  # one cell wide, hangs 1.1 m out from a wall line (+Z), deck top at y = 0: put it at an upper storey line in front of a door wall
    m = Mesh(); d = 1.1
    m.box((-W, -0.14, T), (W, 0, T + d), 'planks')
    for x in (-W + 0.08, W - 0.08): m.box((x - 0.07, -0.14, T + d - 0.14), (x + 0.07, 1.0, T + d), 'planks'); m.box((x - 0.06, -0.75, T), (x + 0.06, -0.14, T + 0.14), 'planks'); m.box((x - 0.06, -0.3, T), (x + 0.06, -0.16, T + 0.8), 'planks')
    m.box((-W, 0.92, T + d - 0.13), (W, 1.04, T + d - 0.01), 'planks'); m.box((-W, 0.45, T + d - 0.1), (W, 0.53, T + d - 0.04), 'planks')
    for x in (-W + 0.05, W - 0.11): m.box((x, 0.92, T), (x + 0.06, 1.04, T + d), 'planks')
    for k in range(1, 6): x = -W + k * CELL / 6; m.box((x - 0.03, 0, T + d - 0.1), (x + 0.03, 0.92, T + d - 0.04), 'planks')
    return m

def stairs_outside():  # outside stair along a wall line: two cells long (local x -2 to +2), 1.1 m out on +Z, foot at -X, landing at storey height in front of the cell at x = +1
    m = Mesh(); n = 10; z0, z1 = T, T + 1.1; run = 2.8 / n
    for i in range(n): m.box((-2 + i * run, (i + 1) * H / n - 0.12, z0), (-2 + (i + 1) * run + 0.03, (i + 1) * H / n, z1), 'planks')
    m.box((0.8, H - 0.14, z0), (2, H, z1), 'planks')
    for x in (0.9, 1.9): m.box((x - 0.08, 0, z1 - 0.16), (x + 0.08, H + 1.0, z1), 'planks')
    m.box((-0.6, 0, z1 - 0.14), (-0.46, 1.4 + 1.0, z1), 'planks'); m.box((-1.95, 0, z1 - 0.14), (-1.81, 1.15, z1), 'planks')
    m.box((0.8, H + 0.9, z1 - 0.12), (2, H + 1.0, z1 - 0.02), 'planks'); m.box((1.9, H + 0.9, z0), (1.98, H + 1.0, z1), 'planks')
    a, b = np.array([-1.9, 1.05, 0]), np.array([0.9, H + 0.95, 0])
    for zz, lift in ((z1 - 0.07, 0.0), (z1 - 0.07, -1.0)):
        p0, p1 = a + (0, lift, 0), b + (0, lift, 0); h = 0.1 if lift == 0 else 0.2
        m.poly([(p0[0], p0[1], zz + 0.05), (p1[0], p1[1], zz + 0.05), (p1[0], p1[1] + h, zz + 0.05), (p0[0], p0[1] + h, zz + 0.05)], 'planks', (0, 1, 0)); m.poly([(p0[0], p0[1], zz - 0.05), (p1[0], p1[1], zz - 0.05), (p1[0], p1[1] + h, zz - 0.05), (p0[0], p0[1] + h, zz - 0.05)], 'planks', (0, 1, 3))
        m.poly([(p0[0], p0[1] + h, zz - 0.05), (p1[0], p1[1] + h, zz - 0.05), (p1[0], p1[1] + h, zz + 0.05), (p0[0], p0[1] + h, zz + 0.05)], 'planks', (0, -9, 0))
    return m

def chimney2(kind):
    m = Mesh()
    if kind == 'tall':
        m.box((-0.4, 0, -0.4), (0.4, 4.2, 0.4), 'stone'); m.box((-0.52, 4.2, -0.52), (0.52, 4.42, 0.52), 'stone')
        for x in (-0.2, 0.2): m.box((x - 0.13, 4.42, -0.13), (x + 0.13, 4.85, 0.13), 'brick')
    else:   # crooked brick stack that leans as it climbs
        for k in range(5): o = 0.07 * k * (1 if k < 3 else 0.4); w = 0.46 - 0.02 * k; m.box((-w + o, k * 0.68, -w - o * 0.5), (w + o, (k + 1) * 0.68 + 0.01, w - o * 0.5), 'brick')
        m.box((-0.42, 3.4, -0.6), (0.62, 3.58, 0.42), 'stone'); m.box((-0.05, 3.58, -0.28), (0.25, 3.95, 0.02), 'brick')
    return m

def windmill_sails():  # four lattice sails on a hub, origin at the hub, axle along +Z (faces +Z); spin it about Z in the game
    m = Mesh(); m.box((-0.34, -0.34, -0.5), (0.34, 0.34, 0.4), 'planks')
    one = Mesh(); one.box((-0.11, 0.2, 0.1), (0.11, 4.7, 0.28), 'planks')
    for k in range(7): y = 1.1 + k * 0.55; one.box((0.0, y, 0.14), (0.95, y + 0.06, 0.2), 'planks')
    one.box((0.9, 1.1, 0.14), (0.96, 4.46, 0.2), 'planks')
    one.poly([(0.07, 2.6, 0.13), (0.9, 2.6, 0.13), (0.9, 4.4, 0.13), (0.07, 4.4, 0.13)], 'sail', (0.5, 3, 5)); one.poly([(0.07, 2.6, 0.125), (0.9, 2.6, 0.125), (0.9, 4.4, 0.125), (0.07, 4.4, 0.125)], 'sail', (0.5, 3, -5))   # cloth on the inner half, bare lattice beyond
    for k in range(4):
        a = math.radians(90 * k + 12); c, sn = math.cos(a), math.sin(a)
        r = Mesh(); r.add(one, 0, (0, 0, 0)); r.deform(lambda P: np.stack([P[:, 0] * c - P[:, 1] * sn, P[:, 0] * sn + P[:, 1] * c, P[:, 2]], 1)); m.add(r, 0, (0, 0, 0))
    return m

def bell_frame():  # small open belfry: four posts, a cap beam and a bell; sits on a tower floor, fits under a spire
    m = Mesh()
    for x in (-0.7, 0.7):
        for z in (-0.7, 0.7): m.box((x - 0.08, 0, z - 0.08), (x + 0.08, 2.2, z + 0.08), 'planks')
    m.box((-0.8, 2.0, -0.08), (0.8, 2.2, 0.08), 'planks')
    for k, (r, y0, y1) in enumerate(((0.42, 1.0, 1.12), (0.36, 1.12, 1.4), (0.29, 1.4, 1.65), (0.18, 1.65, 1.8))):
        pts = [(r * math.cos(math.pi * j / 4), r * math.sin(math.pi * j / 4)) for j in range(8)]
        for j in range(8): (x0, z0), (x1, z1) = pts[j], pts[(j + 1) % 8]; m.poly([(x0, y0, z0), (x1, y0, z1), (x1, y1, z1), (x0, y1, z0)], 'iron', (0, (y0 + y1) / 2, 0))
        m.poly([(x, y1, z) for x, z in pts], 'iron', (0, 0, 0)); m.poly([(x, y0, z) for x, z in pts], 'iron', (0, 9, 0))
    m.box((-0.04, 1.8, -0.04), (0.04, 2.0, 0.04), 'iron')
    return m

def wall_block():
    m = Mesh(); m.box((-W, 0, -T), (W, ROOF_RISE, T), 'timber'); return m

def chimney():  # fat stone stack with a cap, origin at its base centre
    m = Mesh(); m.box((-0.45, 0, -0.45), (0.45, 2.6, 0.45), 'stone'); m.box((-0.58, 2.6, -0.58), (0.58, 2.85, 0.58), 'stone'); return m

BR_L, BR_W, BR_R, BR_D = 8.0, 6.0, 3.4, 4.2   # span length (X), deck width (Z), arch radius, depth below the deck

def bridge_span():  # 8 m of bridge along X, 6 m wide, deck top at y = 0, one arch underneath
    m = Mesh(); r, d, n = BR_R, BR_D, 10; c = (0, -1.0, 0); hx, hz = BR_L / 2, BR_W / 2
    arc = [(r * math.cos(math.pi - math.pi * k / n), -d + r * math.sin(math.pi * k / n)) for k in range(n + 1)]
    for z in (-hz, hz):
        for k in range(n):
            a, b = arc[k], arc[k + 1]
            m.poly([(a[0], a[1], z), (b[0], b[1], z), (b[0], 0, z), (a[0], 0, z)], 'stone', c)
        for x0, x1 in ((-hx, -r), (r, hx)): m.poly([(x0, -d, z), (x1, -d, z), (x1, 0, z), (x0, 0, z)], 'stone', c)
    for k in range(n):
        a, b = arc[k], arc[k + 1]; m.poly([(a[0], a[1], -hz), (b[0], b[1], -hz), (b[0], b[1], hz), (a[0], a[1], hz)], 'stone', (0, 5, 0))
    m.poly([(-hx, 0, -hz + 0.35), (hx, 0, -hz + 0.35), (hx, 0, hz - 0.35), (-hx, 0, hz - 0.35)], 'cobbles', c)
    for z0, z1 in ((-hz, -hz + 0.35), (hz - 0.35, hz)): m.box((-hx, 0, z0), (hx, 0.95, z1), 'stone')
    return m

def bridge_pier():  # pier under the join between two spans: top at the arch foot, 4 m tall, pointed upstream and downstream
    hz = BR_W / 2; y1, y0 = -BR_D, -BR_D - 4.0; w = BR_L / 2 - BR_R
    m = Mesh(); m.box((-w, y0, -hz), (w, y1, hz), 'stone'); c = (0, (y0 + y1) / 2, 0)
    for sg in (1, -1):
        tz = sg * (hz + 1.2)
        m.poly([(-w, y0, sg * hz), (0, y0, tz), (0, y1, tz), (-w, y1, sg * hz)], 'stone', c)
        m.poly([(w, y0, sg * hz), (0, y0, tz), (0, y1, tz), (w, y1, sg * hz)], 'stone', c)
        m.poly([(-w, y1, sg * hz), (w, y1, sg * hz), (0, y1, tz)], 'stone', (0, y0, 0))
    return m

def bridge_ramp():  # end piece: 8 m of deck with parapets on solid stone, no arch
    hx, hz = BR_L / 2, BR_W / 2
    m = Mesh(); m.box((-hx, -BR_D, -hz), (hx, -0.01, hz), 'stone'); m.poly([(-hx, 0, -hz + 0.35), (hx, 0, -hz + 0.35), (hx, 0, hz - 0.35), (-hx, 0, hz - 0.35)], 'cobbles', (0, -1, 0))
    for z0, z1 in ((-hz, -hz + 0.35), (hz - 0.35, hz)): m.box((-hx, 0, z0), (hx, 0.95, z1), 'stone')
    return m

def town_wall():  # 2 m of town wall along X, 5 m to the walkway, battlements on the outside (+Z)
    m = Mesh(); m.box((-W, 0, -0.6), (W, 5, 0.6), 'stone'); m.box((-W, 5, 0.25), (W, 5.7, 0.6), 'stone')
    for x in (-1.0, 0.0): m.box((x + 0.15, 5.7, 0.25), (x + 0.85, 6.4, 0.6), 'stone')
    return m

def town_wall_wide(n=1):  # n cells of thick town wall along X: 2 m thick, walkway 1.65 m wide at y = 5, battlements on the outside (+Z), open on the town side
    m = Mesh(); L = n * W; m.box((-L, 0, -1.4), (L, 5, 0.6), 'stone'); m.box((-L, 5, 0.25), (L, 5.7, 0.6), 'stone')
    for i in range(2 * n): m.box((-L + i + 0.15, 5.7, 0.25), (-L + i + 0.85, 6.4, 0.6), 'stone')
    return m

def town_wall_stairs():  # 6 m (three cells) of thick wall with a stone stair on the town side: 20 steps from the ground at -X up to the walkway at +X
    m = town_wall_wide(3)
    for i in range(20): m.box((-3.0 + i * 0.3, 0, -2.6), (-3.0 + (i + 1) * 0.3, (i + 1) * 0.25, -1.4), 'stone')
    return m

def town_gate():  # 4 m wide gatehouse section: opening 2.4 m wide and 3.6 m high
    m = Mesh()
    for x0, x1 in ((-2, -1.2), (1.2, 2)): m.box((x0, 0, -0.9), (x1, 3.6, 0.9), 'stone')
    m.box((-2, 3.6, -0.9), (2, 5.6, 0.9), 'stone'); m.box((-2, 5.6, 0.5), (2, 6.3, 0.9), 'stone')
    for x in (-2.0, -1.0, 0.0, 1.0): m.box((x + 0.15, 6.3, 0.5), (x + 0.85, 7.0, 0.9), 'stone')
    m.box((-1.3, 3.3, 0.9), (1.3, 3.7, 1.05), 'planks')
    return m

def town_gatehouse():  # fortified gatehouse: 6 m wide, 6 m deep, passage 3 m wide under a deep arch, fighting platform at y = 8 with battlements all round, outside is +Z
    m = Mesh(); n = 6; arc = [(1.5 * math.cos(math.pi * k / n), 3.0 + 1.5 * math.sin(math.pi * k / n)) for k in range(n + 1)]   # x, y from right to left
    for x0, x1 in ((-3, -1.5), (1.5, 3)): m.box((x0, 0, -3), (x1, 8, 3), 'stone')
    m.box((-1.5, 4.5, -3), (1.5, 8, 3), 'stone')
    for k in range(n):
        (xa, ya), (xb, yb) = arc[k], arc[k + 1]
        for z, cz in ((3, -9), (-3, 9)): m.poly([(xa, ya, z), (xb, yb, z), (xb, 4.5, z), (xa, 4.5, z)], 'stone', (0, 6, cz), [(xa / 3, (8 - ya) / 3), (xb / 3, (8 - yb) / 3), (xb / 3, 3.5 / 3), (xa / 3, 3.5 / 3)])
        m.poly([(xa, ya, -3), (xb, yb, -3), (xb, yb, 3), (xa, ya, 3)], 'stone', (0, 9, 0))
        for z in (3.0, -3.0): m.poly([(xa * 1.12, 3 + (ya - 3) * 1.12, z + (0.18 if z > 0 else -0.18)), (xb * 1.12, 3 + (yb - 3) * 1.12, z + (0.18 if z > 0 else -0.18)), (xb, yb, z + (0.18 if z > 0 else -0.18)), (xa, ya, z + (0.18 if z > 0 else -0.18))], 'rock', (0, 3, -z * 99))
        for z in (3.0, -3.0):   # heavy projecting wedge stones round the arch
            if k % 2 == 0: dz = 0.4 if z > 0 else -0.4; xm, ym = (xa + xb) / 2, (ya + yb) / 2; m.box((xm * 1.18 - 0.3, 3 + (ym - 3) * 1.18 - 0.3, min(z, z + dz)), (xm * 1.18 + 0.3, 3 + (ym - 3) * 1.18 + 0.3, max(z, z + dz)), 'rock')
    for x0, x1 in ((-3.4, -2.2), (2.2, 3.4)): m.box((x0, 0, 2.6), (x1, 6.2, 3.5), 'stone'); m.box((x0 - 0.1, 6.2, 2.5), (x1 + 0.1, 6.5, 3.6), 'rock')   # buttresses
    m.box((-3.2, 8, -3.2), (3.2, 8.3, 3.2), 'stone')
    for k in range(6):
        u = -3.2 + k * 1.16
        for z in (2.8, -3.2): m.box((u, 8.3, z), (u + 0.62, 9.2, z + 0.4), 'stone')
        for x in (-3.2, 2.8): m.box((x, 8.3, u), (x + 0.4, 9.2, u + 0.62), 'stone')
    for x in (-0.9, 0.9): m.box((x - 0.25, 5.4, 3.0), (x + 0.25, 6.4, 3.03), 'iron')   # arrow slits
    for k in range(7): x = -1.35 + k * 0.45; m.box((x - 0.05, 3.4, 2.3), (x + 0.05, 4.6, 2.4), 'iron')   # raised portcullis
    m.box((-1.5, 3.4, 2.3), (1.5, 3.5, 2.4), 'iron'); m.box((-1.5, 3.9, 2.3), (1.5, 4.0, 2.4), 'iron')
    return m

def knee_brace():  # pair of diagonal braces under a beam, placed like the beam's wall at the storey line (y = storey height), for open halls
    m = Mesh()
    for sx in (-1, 1):
        a, b = (sx * (W - 0.12), -1.1), (sx * (W - 0.95), -0.2)
        for z, cz in ((T + 0.02, -9), (T + 0.2, 9)): m.poly([(a[0], a[1], z), (b[0], b[1], z), (b[0], b[1] + 0.2, z), (a[0], a[1] + 0.26, z)], 'planks', (0, -0.6, cz))
        m.poly([(a[0], a[1] + 0.26, T + 0.02), (b[0], b[1] + 0.2, T + 0.02), (b[0], b[1] + 0.2, T + 0.2), (a[0], a[1] + 0.26, T + 0.2)], 'planks', (0, -9, 0)); m.poly([(a[0], a[1], T + 0.02), (b[0], b[1], T + 0.02), (b[0], b[1], T + 0.2), (a[0], a[1], T + 0.2)], 'planks', (0, 9, 0))
    return m

def hanging_sign():  # shop sign on an iron bracket: placed like a wall at about 2.5 m, sticks out 1.5 m on +Z; the board is canted so it reads from above
    m = Mesh(); m.box((-0.04, 0.75, T), (0.04, 0.83, T + 1.55), 'iron'); m.poly([(-0.03, 0.05, T), (0.03, 0.05, T), (0.03, 0.76, T + 0.7), (-0.03, 0.76, T + 0.7)], 'iron', (9, 0, 0))
    b = Mesh(); b.box((-0.05, -0.95, -0.55), (0.05, 0.0, 0.55), 'planks'); b.box((-0.07, -0.8, -0.4), (0.07, -0.15, 0.4), 'awning_red'); b.box((-0.09, -0.62, -0.2), (0.09, -0.33, 0.2), 'bone')
    c, sn = math.cos(math.radians(25)), math.sin(math.radians(25)); b.deform(lambda P: np.stack([P[:, 0] * c - P[:, 1] * sn, P[:, 0] * sn + P[:, 1] * c, P[:, 2]], 1)); m.add(b, 0, (0, 0.72, T + 0.95))
    return m

def gate_door():  # one gate leaf, origin on the hinge
    m = Mesh(); m.box((0, 0, -0.06), (1.2, 3.6, 0.06), 'planks'); m.box((0, 0.6, 0.06), (1.2, 0.75, 0.1), 'planks'); m.box((0, 2.8, 0.06), (1.2, 2.95, 0.1), 'planks'); return m

def town_tower():  # 4 x 4 m tower, 8 m to the platform, battlements all round, slate cap
    m = Mesh(); m.box((-2, 0, -2), (2, 8, 2), 'stone')
    for a, b in (((-2.2, -2.2), (2.2, -1.8)), ((-2.2, 1.8), (2.2, 2.2)), ((-2.2, -1.8), (-1.8, 1.8)), ((1.8, -1.8), (2.2, 1.8))): m.box((a[0], 7.6, a[1]), (b[0], 8.7, b[1]), 'stone')
    for x in (-2.2, 1.5):
        for z in (-2.2, 1.5): m.box((x, 8.7, z), (x + 0.7, 9.4, z + 0.7), 'stone')
    c = (0, 9, 0); q = [(-1.7, 8.7, -1.7), (1.7, 8.7, -1.7), (1.7, 8.7, 1.7), (-1.7, 8.7, 1.7)]
    for k in range(4): m.poly([q[k], q[(k + 1) % 4], (0, 11.3, 0)], 'slate', c)
    return m

def shopfront(colour):  # timber wall with a wide serving hatch, a counter and a striped awning
    m = wall_hole('timber', -0.8, 0.8, 1.0, 2.2, False)
    m.box((-0.95, 0.93, T), (0.95, 1.05, T + 0.5), 'planks')
    a = 'awning_' + colour; L = math.hypot(0.55, 1.1) / 2
    m.poly([(-1.05, 2.6, T), (1.05, 2.6, T), (1.05, 2.05, T + 1.1), (-1.05, 2.05, T + 1.1)], a, None, [(0, 0), (1.05, 0), (1.05, L), (0, L)])
    for x in (-1.0, 0.92): m.box((x, 0, T + 1.0), (x + 0.08, 2.07, T + 1.08), 'planks')
    return m

def fence():  # 2 m of rough plank fence on a cell edge
    m = Mesh()
    for x in (-0.95, 0.85): m.box((x, 0, -0.06), (x + 0.1, 1.25, 0.06), 'planks')
    for y in (0.35, 0.85): m.box((-W, y, -0.03), (W, y + 0.1, 0.03), 'planks')
    for i in range(7): m.box((-0.82 + i * 0.25, 0.05, 0.03), (-0.66 + i * 0.25, 1.0 + 0.12 * ((i * 7) % 3), 0.07), 'planks')
    return m

def palisade():  # 2 m of sharpened log wall on a cell edge
    m = Mesh()
    for i in range(5):
        x0 = -W + i * 0.4; h = 3.3 + 0.25 * ((i * 5) % 3); c = (x0 + 0.2, h / 2, 0)
        m.box((x0, 0, -0.2), (x0 + 0.4, h, 0.2), 'planks')
        tip = (x0 + 0.2, h + 0.55, 0); q = [(x0, h, -0.2), (x0 + 0.4, h, -0.2), (x0 + 0.4, h, 0.2), (x0, h, 0.2)]
        for k in range(4): m.poly([q[k], q[(k + 1) % 4], tip], 'planks', c)
    return m

def prism(m, cx, cz, r, y0, y1, mat, n=8, r1=None):
    r1 = r if r1 is None else r1; c = (cx, (y0 + y1) / 2, cz)
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        p = [(cx + r * math.cos(a0), y0, cz + r * math.sin(a0)), (cx + r * math.cos(a1), y0, cz + r * math.sin(a1)),
             (cx + r1 * math.cos(a1), y1, cz + r1 * math.sin(a1)), (cx + r1 * math.cos(a0), y1, cz + r1 * math.sin(a0))]
        m.poly(p, mat, c); m.poly([p[3], p[2], (cx, y1, cz)], mat, c)

def barrel():
    m = Mesh(); prism(m, 0, 0, 0.3, 0, 0.45, 'planks', r1=0.38); prism(m, 0, 0, 0.38, 0.45, 0.9, 'planks', r1=0.3); return m

def crate():
    m = Mesh(); m.box((-0.35, 0, -0.35), (0.35, 0.7, 0.35), 'planks'); return m

def stall(colour):  # free-standing market stall, front faces +Z
    m = Mesh(); a = 'awning_' + colour
    for x in (-0.98, 0.9):
        m.box((x, 0, 0.55), (x + 0.08, 2.05, 0.63), 'planks'); m.box((x, 0, -0.63), (x + 0.08, 2.45, -0.55), 'planks')
    m.box((-1.0, 0.85, -0.7), (1.0, 0.95, 0.7), 'planks'); m.box((-1.0, 0, 0.62), (1.0, 0.85, 0.68), 'planks')
    L = math.hypot(0.5, 1.75) / 2
    m.poly([(-1.2, 2.5, -0.8), (1.2, 2.5, -0.8), (1.2, 2.0, 0.95), (-1.2, 2.0, 0.95)], a, None, [(0, 0), (1.2, 0), (1.2, L), (0, L)])
    m.add(crate(), 0, (1.45, 0, 0.2)); m.add(barrel(), 0, (-1.5, 0, 0.3))
    return m

def troll_tent(kind='tall'):  # big hide tent with an opening towards +Z; 'low' is a broad shelter with a bowed ridge, 'flap' has one side pulled out on a stake
    m = Mesh(); n = 7; r, h = {'tall': (2.4, 3.9), 'low': (2.9, 2.5), 'flap': (2.3, 3.4)}[kind]; s = MATS['hide'][1]
    top = (0.35, h, -0.3) if kind == 'flap' else (0, h, 0); sz = 1.5 if kind == 'low' else 1.0
    for k in range(n):
        a0, a1 = math.pi / 2 + 2 * math.pi * (k + 0.5) / n, math.pi / 2 + 2 * math.pi * (k + 1.5) / n
        if k == n - 1: continue  # doorway
        r0 = r * (1.5 if kind == 'flap' and k == 1 else 1); r1 = r * (1.5 if kind == 'flap' and k == 0 else 1)
        p0, p1 = (r0 * math.cos(a0), 0, r0 * math.sin(a0) / sz), (r1 * math.cos(a1), 0, r1 * math.sin(a1) / sz)
        w = math.dist(p0, p1) / s; sl = math.hypot(r, h) / s
        m.poly([p0, p1, top], 'hide', (0, 1, 0), [(0, sl), (w, sl), (w / 2, 0)])
        f = 0.34; q0 = tuple(p0[i] * 1.03 + (top[i] - p0[i]) * f for i in range(3)); q1 = tuple(p1[i] * 1.03 + (top[i] - p1[i]) * f for i in range(3))
        m.poly([(p0[0] * 1.03, 0, p0[2] * 1.03), (p1[0] * 1.03, 0, p1[2] * 1.03), q1, q0], 'earth', (0, 1, 0), [(0, 1), (w, 1), (w, 0), (0, 0)])   # muddy lower third
        m.box((p0[0] * 1.02 - 0.07, 0, p0[2] * 1.02 - 0.07), (p0[0] * 1.02 + 0.07, 0.6, p0[2] * 1.02 + 0.07), 'planks')
    if kind == 'low': limb(m, [(-1.9, h - 0.5, 0), (0, h + 0.35, 0), (1.9, h - 0.3, 0)], [0.09, 0.11, 0.09], 'bark', n=5)   # bowed ridgepole
    else: m.box((top[0] - 0.08, h - 0.4, top[2] - 0.08), (top[0] + 0.08, h + 0.8, top[2] + 0.08), 'planks')
    return m

PIECES = {
    'wall_timber': (wall('timber'), 'Plain timber-frame wall'),
    'wall_timber_window': (wall_hole('timber', -0.4, 0.4, 1.1, 2.1, True), 'Timber wall with a leaded window'),
    'wall_timber_door': (wall_hole('timber', -0.5, 0.5, 0, 2.1, False), 'Timber wall with a doorway (add door_plank)'),
    'wall_stone': (wall('stone'), 'Plain stone wall'),
    'wall_stone_window': (wall_hole('stone', -0.4, 0.4, 1.1, 2.1, True), 'Stone wall with a leaded window'),
    'wall_stone_door': (wall_hole('stone', -0.5, 0.5, 0, 2.1, False), 'Stone wall with a doorway (add door_plank)'),
    'wall_timber_window_small': (wall_hole('timber', -0.28, 0.28, 1.45, 2.05, True), 'Timber wall with a small high window'),
    'wall_timber_window_tall': (wall_hole('timber', -0.35, 0.35, 0.7, 2.35, True), 'Timber wall with a tall window'),
    'wall_timber_window_wide': (wall_hole('timber', -0.72, 0.72, 1.1, 2.1, True), 'Timber wall with a wide window (inn, shop, hall)'),
    'wall_timber_window_shuttered': (shutters(wall_hole('timber', -0.4, 0.4, 1.1, 2.1, True), -0.4, 0.4, 1.1, 2.1, T + 0.02), 'Timber wall, leaded window with plank shutters on the +Z side'),
    'wall_stone_window_small': (wall_hole('stone', -0.28, 0.28, 1.45, 2.05, True), 'Stone wall with a small high window'),
    'wall_stone_window_shuttered': (shutters(wall_hole('stone', -0.4, 0.4, 1.1, 2.1, True), -0.4, 0.4, 1.1, 2.1, T + 0.02), 'Stone wall, leaded window with plank shutters on the +Z side'),
    'wall_timber_door_porch': (wall_door_porch('timber', 'thatch'), 'Timber doorway with a thatched hood on posts on the +Z side (add door_plank)'),
    'wall_stone_door_porch': (wall_door_porch('stone', 'slate'), 'Stone doorway with a slate hood on posts on the +Z side (add door_plank)'),
    'wall_timber_door_wide': (wall_hole('timber', -0.9, 0.9, 0, 2.5, False), 'Timber wall with a wide doorway, 1.8 x 2.5 m, for barns and workshops (add two door_barn)'),
    'door_barn': (door_leaf(0.9, 2.5, False), 'Barn door leaf, 0.9 x 2.5 m, origin on the hinge; use two, the second turned 180 degrees'),
    'door_plank_studded': (door_leaf(1.0, 2.1, True), 'Door leaf with iron bands, origin on the hinge'),
    'door_plank': (door(), 'Door leaf, origin on the hinge so it can swing'),
    'floor_plank': (floor(), 'Floor or ceiling, one cell'),
    'post_oak': (post(), 'Thick corner post, hides wall joins'),
    'beam_oak': (beam(), 'Heavy beam along the outside of a wall at a storey line'),
    'stairs_plank': (stairs(), 'Stairs, one storey up over two cells'),
    'stairs_plank_steep': (stairs_steep(), 'Steep stairs, one storey up over one cell (foot at local z = +1, top at z = -1)'),
    'roof_slate_slope': (roof_slope('slate'), 'Slate roof slope, one cell, steep, with eave overhang'),
    'roof_slate_slope_end_l': (roof_slope('slate', over_l=0.4), 'Slate slope that also overhangs the gable on its local -X side'),
    'roof_slate_slope_end_r': (roof_slope('slate', over_r=0.4), 'Slate slope that also overhangs the gable on its local +X side'),
    'roof_thatch_slope': (roof_slope('thatch'), 'Thick thatch roof slope, one cell'),
    'roof_thatch_slope_end_l': (roof_slope('thatch', over_l=0.4), 'Thatch slope that also overhangs the gable on its local -X side'),
    'roof_thatch_slope_end_r': (roof_slope('thatch', over_r=0.4), 'Thatch slope that also overhangs the gable on its local +X side'),
    'wall_brick': (wall('brick'), 'Plain brick wall'),
    'wall_brick_window': (wall_hole('brick', -0.4, 0.4, 1.1, 2.1, True), 'Brick wall with a leaded window'),
    'wall_brick_door': (wall_hole('brick', -0.5, 0.5, 0, 2.1, False), 'Brick wall with a doorway (add door_plank)'),
    'wall_timber_shopfront_red': (shopfront('red'), 'Shop front: serving hatch, counter and red striped awning'),
    'wall_timber_shopfront_green': (shopfront('green'), 'Shop front: serving hatch, counter and green striped awning'),
    'fence_plank': (fence(), 'Plank fence, one cell edge'),
    'palisade_log': (palisade(), 'Sharpened log wall, one cell edge'),
    'bridge_stone_span': (bridge_span(), 'Bridge span: 8 m along X, 6 m wide deck, top at y = 0, one arch'),
    'bridge_stone_pier': (bridge_pier(), 'Bridge pier for the join between two spans (top at y = -4.2, 4 m tall)'),
    'bridge_stone_ramp': (bridge_ramp(), 'Bridge end: 8 m of deck on solid stone'),
    'town_wall_stone': (town_wall(), 'Town wall, 2 m along X, 5 m walkway, battlements on +Z'),
    'town_wall_wide': (town_wall_wide(), 'Thick town wall to stand on: 2 m along X, 2 m thick (z -1.4 to 0.6), walkway 1.65 m wide at y = 5, battlements on +Z'),
    'town_wall_stairs': (town_wall_stairs(), 'Three cells (6 m) of thick wall with a 1.2 m wide stair on the town side: 20 steps of 0.25 m, ground at x = -3 to the walkway at x = +3; a ramp collider from (-3, 0) to (3, 5) fits'),
    'town_gatehouse_stone': (town_gatehouse(), 'Fortified gatehouse, 6 m wide and 6 m deep, arched passage 3 m wide and 4.5 m high, platform at y = 8 with battlements, raised portcullis; outside is +Z; joins town_wall pieces on both sides'),
    'brace_oak_knee': (knee_brace(), 'Pair of knee braces under a beam, placed like a wall at the storey line; for open market halls and canopies'),
    'hanging_sign': (hanging_sign(), 'Shop sign on an iron bracket, placed like a wall at about y = 2.5, sticks out 1.1 m on +Z'),
    'town_gate_stone': (town_gate(), 'Gate section, 4 m wide, opening 2.4 x 3.6 m (add two gate_door_plank)'),
    'gate_door_plank': (gate_door(), 'Gate leaf 1.2 x 3.6 m, origin on the hinge'),
    'town_tower_stone': (town_tower(), 'Tower, 4 x 4 m footprint, 8 m platform, slate cap'),
    'gable_timber_block': (wall_block(), 'Timber wall one cell wide and roof_rise tall, goes under a gable on deeper roofs'),
    'roof_ridge': (ridge(), 'Ridge beam, one cell'),
    'roof_ridge_thatch': (ridge_thatch(), 'Bundled thatch ridge roll with hazel ties, one cell; use on thatch roofs in place of roof_ridge'),
    **{f'roof_{r}_hip': (roof_corner(r, 'hip'), f'{r.title()} roof outer corner (hip): eaves on +Z and +X, rising to the -X -Z corner; for hipped ends and wings') for r in ('slate', 'thatch')},
    **{f'roof_{r}_valley': (roof_corner(r, 'valley'), f'{r.title()} roof inner corner (valley) where two roofs meet: low point at the +X +Z corner; for L and T shapes') for r in ('slate', 'thatch')},
    **{f'roof_{r}_hip_chamfer': (roof_corner(r, 'chamfer'), f'{r.title()} roof over a 45 degree corner: the hip cut along the cell diagonal, goes with wall_*_diagonal and gable_timber_diagonal') for r in ('slate', 'thatch')},
    **{f'roof_{r}_slope_low': (roof_slope(r, rise=ROOF_RISE / 2), f'{r.title()} roof slope at half pitch (rises 1.3 m over the cell) for lean-tos, sheds and porches') for r in ('slate', 'thatch')},
    **{f'dormer_{r}': (dormer(r), f'{r.title()} roof slope cell with a gabled dormer window; use in place of one slope cell') for r in ('slate', 'thatch')},
    'gable_timber_low': (gable('timber', ROOF_RISE / 2), 'Triangular wall under a half-pitch slope: low at -X, high at +X'),
    'gable_timber_low_r': (Mesh().add(gable('timber', ROOF_RISE / 2), 180), 'Triangular wall under a half-pitch slope, mirrored: high at -X, low at +X'),
    'wall_timber_diagonal': (diagonal('wall', 'timber'), '45 degree timber wall across one cell, 2.83 m; sits at the cell centre, runs from the -X +Z corner to the +X -Z corner, outdoors on the +X +Z side'),
    'wall_timber_diagonal_window': (diagonal('window', 'timber'), '45 degree timber wall with a window; placed like wall_timber_diagonal'),
    'wall_stone_diagonal': (diagonal('wall', 'stone'), '45 degree stone wall across one cell; placed like wall_timber_diagonal'),
    'wall_stone_diagonal_window': (diagonal('window', 'stone'), '45 degree stone wall with a window; placed like wall_timber_diagonal'),
    'beam_oak_diagonal': (diagonal('beam'), 'Beam along a 45 degree wall at a storey line; placed like wall_timber_diagonal'),
    'gable_timber_diagonal': (diagonal('gable', 'timber'), 'Small gable over a 45 degree wall, 1.3 m high, under roof_*_hip_chamfer'),
    'floor_plank_corner': (diagonal('floor'), 'Triangular half-cell floor for a 45 degree corner: fills the -X -Z half of the cell'),
    'gable_timber': (gable('timber'), 'Triangular wall under a roof slope'),
    'chimney_stone': (chimney(), 'Stone chimney stack'),
    'windmill_sails': (windmill_sails(), 'Windmill sails on a hub, 9 m across; origin at the hub, axle along +Z; a separate piece so the game can spin it about its Z axis'),
    'bell_frame': (bell_frame(), 'Open belfry frame with a bell, 2.2 m; stands on a tower floor under a spire'),
    'chimney_stone_tall': (chimney2('tall'), 'Tall stone chimney with two brick pots, 4.85 m'),
    'chimney_brick_crooked': (chimney2('crooked'), 'Leaning brick chimney, 3.95 m'),
    'roof_slate_spire': (spire('slate'), 'Pointed slate roof over one cell, for a turret; base at storey height like a slope, 3 m to the point'),
    'roof_thatch_spire': (spire('thatch'), 'Pointed thatch roof over one cell, for a turret or well house'),
    'balcony_plank': (balcony(), 'Balcony one cell wide, 1.1 m out from the wall line on +Z, deck at y = 0; placed like a wall at an upper storey height in front of a door wall'),
    'partition_timber': (partition('plain'), 'Thin indoor wall on a cell edge, plaster and timber, full storey height; either way round'),
    'partition_timber_door': (partition('door'), 'Indoor wall with an open doorway 0.9 m wide and 2.05 m high (hang door_plank in it if wanted)'),
    'partition_plank': (partition('plank'), 'Thin indoor wall of planks, for barns, lofts and cheap rooms'),
    'fireplace_stone': (fireplace(), 'Stone fireplace with an oak mantel and a glowing fire; placed like the wall it stands against, 0.75 m into the room on the indoor side'),
    'ladder_plank': (ladder(), 'Ladder up one storey, placed at a cell centre; foot at local (-0.5, 0.35), leans towards -Z, top comes through floor_plank_hatch above'),
    'floor_plank_hatch': (floor_hatch(), 'Floor cell with a ladder hole in its -X -Z quarter; same placing and rotation as the ladder_plank in the cell below'),
    'waterwheel': (waterwheel(), 'Mill wheel 5.4 m across and 1.3 m wide; origin at the hub, axle along +Z; a separate piece so the game can spin it about its Z axis'),
    'stairs_outside_r': (mirror_x(stairs_outside()), 'Mirror of stairs_outside: foot at local +X, landing at 3 m in front of the cell at local x = -1'),
    'stairs_outside': (stairs_outside(), 'Outside stair along a wall line, two cells long, placed like a wall at the middle of the two cells: foot at local -X, landing at 3 m in front of the cell at local x = +1 (put a door wall there upstairs)'),
}

def wheel(m, x, y, z, r, th):
    c = (x, y, z); n = 8
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        p0 = (y + r * math.cos(a0), z + r * math.sin(a0)); p1 = (y + r * math.cos(a1), z + r * math.sin(a1))
        m.poly([(x - th, *p0), (x - th, *p1), (x + th, *p1), (x + th, *p0)], 'planks', c)
        for sx in (-th, th): m.poly([(x + sx, *p0), (x + sx, *p1), (x + sx, y, z)], 'planks', c)

def cart():  # two-wheeled hand or ox cart, shafts towards +Z
    m = Mesh(); m.box((-0.7, 0.62, -1.2), (0.7, 0.72, 1.2), 'planks')
    for x in (-0.7, 0.62): m.box((x, 0.72, -1.2), (x + 0.08, 1.15, 1.2), 'planks')
    m.box((-0.7, 0.72, -1.2), (0.7, 1.15, -1.12), 'planks')
    for x in (-0.84, 0.84): wheel(m, x, 0.62, 0, 0.62, 0.06)
    for x in (-0.6, 0.52): m.box((x, 0.62, 1.2), (x + 0.08, 0.7, 2.6), 'planks')
    return m

def table():
    m = Mesh(); m.box((-0.9, 0.72, -0.45), (0.9, 0.8, 0.45), 'planks')
    for x in (-0.82, 0.72):
        for z in (-0.38, 0.28): m.box((x, 0, z), (x + 0.1, 0.72, z + 0.1), 'planks')
    return m

def bench():
    m = Mesh(); m.box((-0.8, 0.42, -0.18), (0.8, 0.48, 0.18), 'planks')
    for x in (-0.7, 0.62): m.box((x, 0, -0.15), (x + 0.08, 0.42, 0.15), 'planks')
    return m

def bed():
    m = Mesh(); m.box((-0.5, 0.2, -1.0), (0.5, 0.4, 1.0), 'planks'); m.box((-0.46, 0.4, -0.95), (0.46, 0.55, 0.95), 'linen')
    m.box((-0.5, 0, -1.06), (0.5, 0.95, -1.0), 'planks'); m.box((-0.5, 0, 1.0), (0.5, 0.55, 1.06), 'planks')
    return m

def well():
    m = Mesh(); prism(m, 0, 0, 1.0, 0, 0.9, 'stone')
    for x in (-0.95, 0.83): m.box((x, 0.9, -0.06), (x + 0.12, 2.4, 0.06), 'planks')
    m.box((-0.95, 1.9, -0.05), (0.95, 2.0, 0.05), 'planks')
    m.poly([(-1.2, 2.3, -0.7), (1.2, 2.3, -0.7), (1.2, 2.9, 0), (-1.2, 2.9, 0)], 'thatch', (0, 2.0, 0)); m.poly([(-1.2, 2.3, 0.7), (1.2, 2.3, 0.7), (1.2, 2.9, 0), (-1.2, 2.9, 0)], 'thatch', (0, 2.0, 0))
    m.add(barrel(), 0, (0, 0.9, 0)) if False else None
    return m

def signpost():
    m = Mesh(); m.box((-0.07, 0, -0.07), (0.07, 2.6, 0.07), 'planks')
    m.box((0.0, 2.1, -0.03), (0.9, 2.35, 0.03), 'planks'); m.box((-0.8, 1.7, -0.03), (0.0, 1.95, 0.03), 'planks')
    return m

def lantern_post():
    m = Mesh(); m.box((-0.07, 0, -0.07), (0.07, 2.8, 0.07), 'planks'); m.box((-0.05, 2.6, 0.0), (0.05, 2.7, 0.6), 'planks')
    m.box((-0.12, 2.2, 0.4), (0.12, 2.55, 0.64), 'window'); m.box((-0.15, 2.55, 0.37), (0.15, 2.6, 0.67), 'planks')
    return m

def hay_bale():
    m = Mesh(); m.box((-0.6, 0, -0.35), (0.6, 0.6, 0.35), 'thatch'); return m

def sack():
    m = Mesh(); c = (0, 0.35, 0); b = [(-0.3, 0, -0.25), (0.3, 0, -0.25), (0.3, 0, 0.25), (-0.3, 0, 0.25)]; t = [(-0.18, 0.75, -0.14), (0.18, 0.75, -0.14), (0.18, 0.75, 0.14), (-0.18, 0.75, 0.14)]
    for k in range(4): m.poly([b[k], b[(k + 1) % 4], t[(k + 1) % 4], t[k]], 'linen', c)
    m.poly(t, 'linen', c); m.poly(b, 'linen', c)
    return m

def log(m, x0, x1, y, z, r, mat='planks', n=6):
    c = ((x0 + x1) / 2, y, z)
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        p0 = (y + r * math.cos(a0), z + r * math.sin(a0)); p1 = (y + r * math.cos(a1), z + r * math.sin(a1))
        m.poly([(x0, *p0), (x0, *p1), (x1, *p1), (x1, *p0)], mat, c)
        for x in (x0, x1): m.poly([(x, *p0), (x, *p1), (x, y, z)], mat, c)

def tree():  # a tree to fell: about 7.5 m, crooked trunk and three clumps of dark leaves
    m = Mesh(); prism(m, 0, 0, 0.42, 0, 1.8, 'planks', n=6, r1=0.3); prism(m, 0.12, 0.05, 0.3, 1.8, 3.8, 'planks', n=6, r1=0.2)
    prism(m, 0.15, 0.0, 1.5, 3.2, 4.3, 'leaves', n=7, r1=2.3); prism(m, 0.15, 0.0, 2.3, 4.3, 5.4, 'leaves', n=7, r1=1.7)
    prism(m, 0.3, 0.1, 1.7, 5.4, 6.5, 'leaves', n=7, r1=1.0); prism(m, 0.35, 0.1, 1.0, 6.5, 7.5, 'leaves', n=7, r1=0.15)
    return m

def stump():
    m = Mesh(); prism(m, 0, 0, 0.46, 0, 0.55, 'planks', n=6, r1=0.34)
    c = (0.2, 0.6, 0.1); t = (0.3, 1.5, 0.12); b = [(0.05, 0.55, -0.15), (0.34, 0.55, 0.0), (0.12, 0.55, 0.3)]   # jagged splinter left by the fall
    for k in range(3): m.poly([b[k], b[(k + 1) % 3], t], 'planks', c)
    return m

def rock(worked):  # stone to quarry; the worked-out version is low rubble
    m = Mesh()
    if not worked:
        prism(m, 0, 0, 1.7, 0, 1.3, 'rock', n=7, r1=1.3); prism(m, 0.3, -0.2, 1.2, 1.3, 2.4, 'rock', n=6, r1=0.6); prism(m, -1.3, 0.8, 0.8, 0, 0.9, 'rock', n=5, r1=0.4)
    else:
        prism(m, 0, 0, 1.6, 0, 0.35, 'rock', n=7, r1=1.2)
        for x, z, h in ((0.5, 0.3, 0.6), (-0.6, -0.4, 0.45), (-0.2, 0.8, 0.4)): prism(m, x, z, 0.4, 0.3, 0.3 + h, 'rock', n=5, r1=0.2)
    return m

def log_pile():
    m = Mesh(); r = 0.2
    for row, cnt in enumerate((3, 2, 1)):
        for i in range(cnt): log(m, -1.0, 1.0, r + row * r * 1.75, (i - (cnt - 1) / 2) * r * 2.05, r)
    return m

def stone_pile():
    m = Mesh()
    for row, cnt in enumerate((3, 2, 1)):
        for i in range(cnt):
            z = (i - (cnt - 1) / 2) * 0.42; m.box((-0.35 + 0.05 * row, row * 0.3, z - 0.2), (0.35 - 0.03 * row, row * 0.3 + 0.3, z + 0.2), 'stone')
    return m

def sawhorse():
    m = Mesh(); m.box((-0.8, 0.75, -0.06), (0.8, 0.87, 0.06), 'planks')
    for x in (-0.7, 0.62):
        for z0, z1 in ((-0.3, -0.22), (0.22, 0.3)): m.box((x, 0, z0), (x + 0.08, 0.78, z1), 'planks')
    log(m, -0.9, 0.7, 0.97, 0.0, 0.1)
    return m

def workbench():
    m = table(); m.box((-0.9, 0.8, -0.45), (0.9, 0.86, 0.45), 'planks'); m.box((0.55, 0.86, 0.2), (0.8, 1.0, 0.42), 'iron'); m.box((-0.7, 0.86, -0.3), (-0.2, 0.9, 0.2), 'planks')
    return m

def mason_bench():
    m = Mesh()
    for x in (-0.7, 0.6): m.box((x, 0, -0.35), (x + 0.1, 0.6, 0.35), 'planks')
    m.box((-0.85, 0.6, -0.4), (0.85, 0.72, 0.4), 'planks'); m.box((-0.4, 0.72, -0.25), (0.3, 1.02, 0.2), 'stone'); m.box((0.45, 0.72, -0.1), (0.75, 0.9, 0.15), 'stone')
    return m

def tool(kind):  # origin at the grip, handle along +Z, to sit in a figure's hand (child of arm_r)
    m = Mesh()
    if kind == 'axe': m.box((-0.02, -0.02, -0.1), (0.02, 0.02, 0.7), 'planks'); m.box((-0.015, -0.03, 0.52), (0.015, 0.24, 0.7), 'iron')
    if kind == 'pickaxe': m.box((-0.02, -0.02, -0.1), (0.02, 0.02, 0.8), 'planks'); m.box((-0.025, -0.32, 0.72), (0.025, 0.32, 0.8), 'iron')
    if kind == 'hammer': m.box((-0.02, -0.02, -0.08), (0.02, 0.02, 0.42), 'planks'); m.box((-0.05, -0.1, 0.36), (0.05, 0.1, 0.48), 'iron')
    return m

def limb(m, pts, radii, mat, n=6):
    """Tube along a bent path, radius per point; the last point may be a tip (radius near 0)."""
    pts = [np.asarray(p, float) for p in pts]; rings = []; mpt = MATS[mat][1]; L = 0.0
    for i, p in enumerate(pts):
        d = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]; d /= np.linalg.norm(d)
        a = np.cross(d, (0.3, 0.2, 0.93)); a /= np.linalg.norm(a); b = np.cross(d, a)
        if i: L += np.linalg.norm(p - pts[i - 1])
        rings.append(([p + radii[i] * (math.cos(2 * math.pi * k / n) * a + math.sin(2 * math.pi * k / n) * b) for k in range(n + 1)], L / mpt))
    rep_u = max(1, round(2 * math.pi * max(radii) / mpt))
    for (r0, v0), (r1, v1), p0, p1 in zip(rings, rings[1:], pts, pts[1:]):
        for k in range(n):
            u0, u1 = rep_u * k / n, rep_u * (k + 1) / n
            m.poly([r0[k], r0[k + 1], r1[k + 1], r1[k]], mat, (p0 + p1) / 2, [(u0, -v0), (u1, -v0), (u1, -v1), (u0, -v1)])

def blob(m, c, r, mat, rs, squash=0.72, n=7, bands=4):
    """Lumpy leaf clump: a squashed sphere with every point pushed in or out a little."""
    c = np.asarray(c, float)
    def P(i, k):
        phi = math.pi * i / (bands + 1); th = 2 * math.pi * (k % n) / n + 0.4 * i
        return c + r * J[i][k % n] * np.array((math.sin(phi) * math.cos(th), squash * math.cos(phi), math.sin(phi) * math.sin(th)))
    J = [[1.0] * n] + [[1 + rs.uniform(-0.2, 0.22) for _ in range(n)] for _ in range(bands)] + [[1.0] * n]
    ru = max(1, round(2 * math.pi * r / MATS[mat][1])); rv = max(1, round(math.pi * r * squash / MATS[mat][1]))
    for i in range(bands + 1):
        for k in range(n):
            u0, u1, v0, v1 = ru * k / n, ru * (k + 1) / n, rv * i / (bands + 1), rv * (i + 1) / (bands + 1)
            if i == 0: m.poly([P(0, 0), P(1, k), P(1, k + 1)], mat, c, [((u0 + u1) / 2, v0), (u0, v1), (u1, v1)])
            elif i == bands: m.poly([P(i, k), P(i, k + 1), P(bands + 1, 0)], mat, c, [(u0, v0), (u1, v0), ((u0 + u1) / 2, v1)])
            else: m.poly([P(i, k), P(i, k + 1), P(i + 1, k + 1), P(i + 1, k)], mat, c, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])

def smooth(m):
    """Shares normals between faces that meet, so limbs and leaf clumps shade as rounded forms."""
    for d in m.prims.values():
        acc = {}
        for p, nn in zip(d['pos'], d['nrm']): acc[tuple(np.round(p, 3))] = acc.get(tuple(np.round(p, 3)), 0) + np.asarray(nn)
        d['nrm'] = [acc[tuple(np.round(p, 3))] / max(np.linalg.norm(acc[tuple(np.round(p, 3))]), 1e-9) for p in d['pos']]
    return m

def tree2(kind, seed=3):
    """Gnarled trees in the mood-frame style: 'oak' (fat twisted trunk, heavy boughs, lumpy crown), 'dead' (bare, clawing),
    'pine' (leaning, drooping tiers), 'bush' (bramble clump)."""
    global SUB
    keep = SUB; SUB = 50.0; m = Mesh(); rs = np.random.RandomState(seed)
    if kind == 'oak':
        limb(m, [(0, -0.1, 0), (0.05, 0.5, 0), (0.25, 1.5, 0.1), (-0.1, 2.6, 0.2), (0.2, 3.6, -0.05), (0.1, 4.6, 0.0)], [1.25, 0.68, 0.52, 0.46, 0.36, 0.2], 'bark', n=7)
        limb(m, [(-0.2, 2.2, 0.1), (-1.6, 2.7, 0.5), (-2.9, 2.5, 0.2), (-4.0, 3.3, 0.6), (-4.6, 3.1, 0.9)], [0.34, 0.27, 0.2, 0.11, 0.02], 'bark', n=5)   # one bare crooked bough
        for ang, y0, ln, up in ((20, 2.5, 2.6, 1.3), (140, 2.9, 2.4, 1.6), (255, 2.3, 2.8, 1.0), (320, 3.4, 2.0, 1.8)):
            a = math.radians(ang); dx, dz = math.cos(a), math.sin(a); k = rs.uniform(-0.4, 0.4)
            e = (dx * ln + 0.1, y0 + up, dz * ln)
            limb(m, [(dx * 0.2, y0, dz * 0.2 + 0.1), (dx * ln * 0.5 - dz * k, y0 + up * 0.25, dz * ln * 0.5 + dx * k), e], [0.3, 0.22, 0.1], 'bark', n=5)
            if ang == 320: continue   # one bough stays bare, which leaves a gap in the crown
            r = rs.uniform(1.75, 2.05); blob(m, (e[0], e[1] + 0.3, e[2]), r, 'foliage', rs, squash=0.62)   # three flat masses
            blob(m, (e[0] * 0.55 - dz * 0.9, e[1] + 0.75, e[2] * 0.55 + dx * 0.9), r * 0.68, 'foliage', rs, squash=0.62)
        blob(m, (-0.5, 5.7, -0.5), 1.35, 'foliage', rs, squash=0.5)
        for ang in (60, 190, 300):   # roots
            a = math.radians(ang); limb(m, [(0.3 * math.cos(a), 0.5, 0.3 * math.sin(a)), (0.9 * math.cos(a), 0.15, 0.9 * math.sin(a)), ((2.9 if ang == 60 else 1.5) * math.cos(a), -0.1, (2.9 if ang == 60 else 1.5) * math.sin(a))], [0.34, 0.22, 0.06], 'bark', n=5)
    elif kind == 'dead':
        limb(m, [(0, -0.1, 0), (0.1, 0.6, 0), (0.35, 1.8, 0.1), (0.2, 3.0, -0.15), (0.6, 4.2, 0.0), (0.5, 5.4, 0.3)], [1.15, 0.72, 0.6, 0.5, 0.33, 0.1], 'bark', n=7)
        limb(m, [(0.3, 2.0, 0), (1.2, 2.5, 0.1), (2.2, 2.4, 0.25)], [0.36, 0.3, 0.24], 'bark', n=5)
        limb(m, [(0.2, 3.0, 0), (-0.9, 3.9, 0.4), (-1.3, 5.2, 0.2), (-2.2, 5.8, 0.5)], [0.4, 0.3, 0.2, 0.04], 'bark', n=5)   # heavy crooked limb
        for ang in (40, 170, 290): a = math.radians(ang); limb(m, [(0.4 * math.cos(a), 0.5, 0.4 * math.sin(a)), (1.1 * math.cos(a), 0.15, 1.1 * math.sin(a)), (2.0 * math.cos(a), -0.1, 2.0 * math.sin(a))], [0.36, 0.24, 0.07], 'bark', n=5)   # blunt broken limb
        for ang, y0, ln, up in ((130, 2.7, 1.9, 1.7), (230, 1.7, 1.2, 0.4), (300, 3.3, 1.7, 1.4), (80, 3.9, 1.0, 1.0)):
            a = math.radians(ang); dx, dz = math.cos(a), math.sin(a); k = rs.uniform(-0.5, 0.5)
            limb(m, [(0.25 + dx * 0.15, y0, dz * 0.15), (dx * ln * 0.5 - dz * k, y0 + up * 0.2, dz * ln * 0.5 + dx * k), (dx * ln, y0 + up * 0.7, dz * ln), (dx * ln * 1.25 + dz * k, y0 + up, dz * ln * 1.25 - dx * k)],
                 [0.17, 0.12, 0.07, 0.015], 'bark', n=5)
    elif kind == 'pine':
        limb(m, [(0, -0.1, 0), (0.1, 1.5, 0), (0.35, 4.0, 0.1), (0.5, 7.0, 0.15), (0.55, 9.0, 0.15)], [0.45, 0.32, 0.25, 0.14, 0.03], 'bark', n=6)
        for y, r, x in ((2.3, 2.3, 0.2), (3.9, 1.6, 0.75), (5.4, 1.55, 0.3), (6.8, 1.1, 0.5), (7.9, 0.7, 0.54)):
            o = rs.uniform(-0.2, 0.2, 2); limb(m, [(x + o[0], y - 0.5, 0.1 + o[1]), (x + o[0] * 0.5, y + 0.1, 0.1), (x, y + 1.9, 0.12)], [r, r * 0.72, 0.08], 'foliage', n=7)   # drooping skirts
    else:
        for x, z, r in ((0, 0, 1.0), (0.9, 0.3, 0.75), (-0.5, 0.7, 0.7), (-0.6, -0.6, 0.6)): blob(m, (x, r * 0.5, z), r, 'foliage', rs, squash=0.75, n=6, bands=3)
        for ang in (40, 170, 280): a = math.radians(ang); limb(m, [(0.2 * math.cos(a), 0.2, 0.2 * math.sin(a)), (1.0 * math.cos(a), 0.9, 1.0 * math.sin(a)), (1.6 * math.cos(a), 0.7, 1.6 * math.sin(a))], [0.06, 0.04, 0.01], 'bark', n=4)
    SUB = keep; return smooth(m)

def lumps(mat, spec, seed=5, extra=None):
    """Rounded rock or bush shapes: spec = [(x, y, z, radius, squash)]."""
    global SUB
    keep = SUB; SUB = 50.0; m = Mesh(); rs = np.random.RandomState(seed)
    for x, y, z, r, sq in spec: blob(m, (x, y, z), r, mat, rs, squash=sq, n=6, bands=3)
    if extra: extra(m, rs)
    SUB = keep; return smooth(m)

def pine_snowy():
    def ex(m, rs):
        limb(m, [(0, -0.1, 0), (0.1, 1.5, 0), (0.3, 4.0, 0.1), (0.4, 7.0, 0.15), (0.45, 8.6, 0.15)], [0.45, 0.32, 0.25, 0.14, 0.03], 'bark', n=6)
        for y, r, x in ((2.2, 2.2, 0.2), (3.8, 1.75, 0.5), (5.3, 1.45, 0.3), (6.6, 1.0, 0.42), (7.6, 0.6, 0.45)):
            limb(m, [(x, y - 0.5, 0.1), (x, y + 0.1, 0.1), (x, y + 1.8, 0.12)], [r, r * 0.72, 0.08], 'foliage', n=7)
            limb(m, [(x + 0.1, y + 0.02, 0.15), (x + 0.05, y + 0.5, 0.12), (x, y + 1.3, 0.12)], [r * 0.82, r * 0.6, 0.3 * r], 'snow', n=7)   # snow lying on each tier
    return lumps('snow', [(0.3, 0.0, 0.2, 1.3, 0.25)], extra=ex)

def fallen_tree():  # the gnarled oak's trunk on its side along +X, about 4 m, origin on the ground at the middle
    def ex(m, rs):
        limb(m, [(-2.2, 0.75, 0), (-1.7, 0.55, 0.05), (-0.4, 0.5, -0.05), (1.0, 0.42, 0.08), (2.1, 0.36, 0.0)], [0.95, 0.58, 0.5, 0.42, 0.33], 'bark', n=7)
        limb(m, [(0.6, 0.6, 0.2), (1.1, 1.2, 0.9), (1.3, 1.9, 1.2)], [0.2, 0.14, 0.05], 'bark', n=5); limb(m, [(-0.5, 0.5, -0.3), (-0.2, 0.6, -1.2)], [0.18, 0.1], 'bark', n=5)
        for k in range(7): a = 2 * math.pi * k / 7; m.poly([(-2.2, 0.75, 0), (-2.2, 0.75 + 0.95 * math.cos(a), 0.95 * math.sin(a)), (-2.2, 0.75 + 0.95 * math.cos(a + 0.9), 0.95 * math.sin(a + 0.9))], 'planks', (0, 0.75, 0))
        for k in range(7): a = 2 * math.pi * k / 7; m.poly([(2.1, 0.36, 0), (2.1, 0.36 + 0.33 * math.cos(a), 0.33 * math.sin(a)), (2.1, 0.36 + 0.33 * math.cos(a + 0.9), 0.33 * math.sin(a + 0.9))], 'planks', (0, 0.36, 0))
    return lumps('bark', [], extra=ex)

def plank_stack():  # sawn planks: 2 m long, 1 m wide, 0.4 m high
    m = Mesh()
    for j in range(4):
        for i in range(4): m.box((-1.0 + 0.03 * ((i + j) % 3), j * 0.1, -0.5 + i * 0.25), (1.0 - 0.04 * ((i * 2 + j) % 3), j * 0.1 + 0.085, -0.5 + i * 0.25 + 0.23), 'planks')
    return m

def block_stack():  # five dressed stone blocks
    m = Mesh()
    for x in (-0.62, -0.1, 0.42): m.box((x, 0, -0.2), (x + 0.5, 0.3, 0.2), 'stone')
    m.box((-0.4, 0.3, -0.22), (0.1, 0.6, 0.18), 'stone'); m.box((0.14, 0.3, -0.18), (0.64, 0.6, 0.22), 'stone'); return m

def pack_basket():  # wicker back-basket, 0.5 m tall; origin where it meets the wearer's back (basket hangs towards -Z)
    m = Mesh(); prism(m, 0, -0.27, 0.2, -0.25, 0.25, 'thatch', n=8, r1=0.27); prism(m, 0, -0.27, 0.29, 0.22, 0.27, 'planks', n=8, r1=0.29)
    for x in (-0.16, 0.12): m.box((x, -0.2, -0.04), (x + 0.04, 0.24, 0.0), 'planks')
    return m

def stall_plain():  # empty counter at 0.9 m with four posts and a bare frame, for a player's own stall; front faces +Z
    m = Mesh(); m.box((-1.2, 0.8, -0.5), (1.2, 0.9, 0.5), 'planks'); m.box((-1.15, 0.1, -0.45), (1.15, 0.8, -0.4), 'planks')
    for x in (-1.2, 1.1):
        for z in (-0.5, 0.4): m.box((x, 0, z), (x + 0.1, 2.3 if z < 0 else 2.0, z + 0.1), 'planks')
        m.box((x, 0.1, -0.45), (x + 0.1, 0.8, 0.45), 'planks'); m.box((x + 0.02, 2.0, -0.5), (x + 0.08, 2.06, 0.5), 'planks')
    m.box((-1.2, 2.24, -0.5), (1.2, 2.3, -0.42), 'planks'); m.box((-1.2, 1.94, 0.42), (1.2, 2.0, 0.5), 'planks'); return m

def jetty():  # 4 m of plank jetty along Z, 2 m wide, deck at y = 1.0 over the water; posts go 1.5 m below the origin
    m = Mesh()
    for i in range(8): m.box((-1.0 + 0.02 * (i % 3), 0.9, -2.0 + i * 0.5), (1.0 - 0.03 * (i % 2), 1.0, -2.0 + i * 0.5 + 0.46), 'planks')
    for x in (-0.95, 0.95):
        m.box((x - 0.06, 0.78, -2.0), (x + 0.06, 0.9, 2.0), 'planks')
        for z in (-1.7, 1.7): prism(m, x, z, 0.13, -1.5, 1.35, 'planks', n=6, r1=0.11)
    return m

def fish_rack():
    m = Mesh()
    for x in (-1.0, 1.0):
        for dz in (-0.35, 0.35): limb(m, [(x, 0, dz), (x, 1.7, 0)], [0.04, 0.035], 'planks', n=4)
    m.box((-1.15, 1.66, -0.03), (1.15, 1.72, 0.03), 'planks')
    for i in range(7): m.box((-0.9 + i * 0.3, 1.2 - 0.05 * (i % 2), -0.015), (-0.78 + i * 0.3, 1.66, 0.015), 'linen')
    return m

def gear(kind):  # hand gear: origin at the grip, long axis along +Z, like the tools
    m = Mesh()
    if kind == 'sword': m.box((-0.025, -0.025, -0.1), (0.025, 0.025, 0.1), 'planks'); m.box((-0.14, -0.03, 0.1), (0.14, 0.03, 0.14), 'iron'); m.box((-0.045, -0.012, 0.14), (0.045, 0.012, 0.95), 'iron')
    if kind == 'maul': m.box((-0.03, -0.03, -0.25), (0.03, 0.03, 0.95), 'planks'); m.box((-0.13, -0.24, 0.7), (0.13, 0.24, 0.98), 'iron')
    if kind == 'saw': m.box((-0.02, -0.07, -0.06), (0.02, 0.07, 0.1), 'planks'); m.box((-0.008, -0.1, 0.1), (0.008, 0.06, 0.8), 'iron')
    if kind == 'shield':
        m = Mesh()
    if kind == 'shield':   # origin at the hand grip behind the centre, face towards +X (worn on the left arm)
        for k in range(10):
            a0, a1 = 2 * math.pi * k / 10, 2 * math.pi * (k + 1) / 10; p0 = (0.51 * math.cos(a0), 0.51 * math.sin(a0)); p1 = (0.51 * math.cos(a1), 0.51 * math.sin(a1))
            m.poly([(0.1, 0, 0), (0.1, *p0), (0.1, *p1)], 'planks', (0, 0, 0)); m.poly([(0.04, 0, 0), (0.04, *p0), (0.04, *p1)], 'planks', (0.07, 0, 0)); m.poly([(0.04, *p0), (0.04, *p1), (0.1, *p1), (0.1, *p0)], 'iron', (0.07, 0, 0))
        m.box((0.1, -0.1, -0.1), (0.17, 0.1, 0.1), 'iron')
    return m

def patch(top, side, h, n=2):  # n x n cells of crop standing h high; origin at the middle on the ground
    m = Mesh(); L = n * W; c = (0, h / 2, 0); q = [(-L, -L), (L, -L), (L, L), (-L, L)]
    m.poly([(x, h, z) for x, z in q], top, (0, -1, 0))
    for k in range(4): (x0, z0), (x1, z1) = q[k], q[(k + 1) % 4]; m.poly([(x0, 0, z0), (x1, 0, z1), (x1, h, z1), (x0, h, z0)], side, c)
    return m

def scarecrow():
    def ex(m, rs):
        limb(m, [(0, 0, 0), (0.05, 1.2, 0), (0.0, 2.1, 0.03)], [0.06, 0.05, 0.04], 'planks', n=5); limb(m, [(-0.95, 1.6, 0), (0.0, 1.7, 0.02), (0.95, 1.55, 0)], [0.04, 0.045, 0.04], 'planks', n=5)
        limb(m, [(0, 0.75, 0), (0.02, 1.2, 0), (0, 1.75, 0)], [0.42, 0.3, 0.22], 'hide', n=6)                      # ragged coat
        for sx in (1, -1): limb(m, [(sx * 0.2, 1.68, 0), (sx * 0.85, 1.58, 0)], [0.13, 0.1], 'hide', n=5); limb(m, [(sx * 0.85, 1.58, 0), (sx * 1.05, 1.5, 0)], [0.06, 0.09], 'thatch', n=5)
        limb(m, [(0, 2.55, 0), (0, 2.6, 0)], [0.42, 0.4], 'thatch', n=8); limb(m, [(0, 2.6, 0), (0.03, 2.9, 0)], [0.2, 0.06], 'thatch', n=6)   # straw hat
    return lumps('linen', [(0, 2.25, 0.02, 0.26, 1.1)], seed=3, extra=ex)

def plough():
    m = Mesh(); limb(m, [(0, 0.45, -1.3), (0, 0.5, 0.2), (0, 0.9, 1.6)], [0.06, 0.07, 0.05], 'planks', n=5)
    for sx in (1, -1): limb(m, [(sx * 0.05, 0.4, -1.0), (sx * 0.3, 1.0, -1.9)], [0.04, 0.035], 'planks', n=4)
    m.poly([(0, 0.45, -0.9), (0.02, 0.0, -0.5), (0.02, 0.0, 0.0)], 'iron', (-1, 0.2, 0)); m.poly([(0, 0.45, -0.9), (-0.25, 0.05, -0.55), (0.02, 0.0, 0.0)], 'iron', (1, 0.2, 0))
    wheel(m, 0.0, 0.3, 0.9, 0.3, 0.05); return m

def trough():
    m = Mesh(); m.box((-1.0, 0.15, -0.3), (1.0, 0.25, 0.3), 'planks')
    for z in (-0.3, 0.24): m.box((-1.0, 0.25, z), (1.0, 0.6, z + 0.06), 'planks')
    for x in (-1.0, 0.94): m.box((x, 0.25, -0.3), (x + 0.06, 0.6, 0.3), 'planks')
    for x in (-0.85, 0.75): m.box((x, 0, -0.35), (x + 0.1, 0.15, 0.35), 'planks')
    m.poly([(-0.94, 0.52, -0.24), (0.94, 0.52, -0.24), (0.94, 0.52, 0.24), (-0.94, 0.52, 0.24)], 'water', (0, 0, 0)); return m

def reeds():
    def ex(m, rs):
        for i in range(14):
            a, d = rs.uniform(0, 6.28), rs.uniform(0, 0.75); x, z = d * math.cos(a), d * math.sin(a); h = rs.uniform(1.3, 2.2); lx, lz = rs.uniform(-0.3, 0.3, 2)
            limb(m, [(x, 0, z), (x + lx * 0.5, h * 0.6, z + lz * 0.5), (x + lx, h, z + lz)], [0.035, 0.03, 0.012], 'leaves', n=3)
            if i % 2 == 0: limb(m, [(x + lx * 0.8, h * 0.82, z + lz * 0.8), (x + lx, h, z + lz)], [0.05, 0.045], 'planks', n=4)   # brown reed heads
    return lumps('marsh', [(0, 0.0, 0, 0.95, 0.22)], seed=11, extra=ex)

def boardwalk():  # 4 m of low plank walk along Z over wet ground, 1.4 m wide, deck at y = 0.35, a little crooked
    m = Mesh()
    for i in range(10): d = 0.06 * ((i * 7) % 3 - 1); m.box((-0.7 + d, 0.28, -2.0 + i * 0.4), (0.7 + d, 0.35, -2.0 + i * 0.4 + 0.36), 'planks')
    for x in (-0.55, 0.55):
        m.box((x - 0.05, 0.18, -2.0), (x + 0.05, 0.28, 2.0), 'planks')
        for z in (-1.8, 0.0, 1.8): prism(m, x, z, 0.09, -0.6, 0.3, 'planks', n=5, r1=0.08)
    return m

def toadstool(big):
    def ex(m, rs):
        for x, z, h, r in (((0, 0, 2.6, 1.5), (1.3, 0.6, 1.3, 0.8), (-0.9, 1.0, 0.8, 0.5)) if big else ((0, 0, 0.5, 0.3), (0.4, 0.15, 0.32, 0.2), (-0.25, 0.3, 0.25, 0.16), (0.1, -0.35, 0.38, 0.22))):
            lx = rs.uniform(-0.25, 0.25) * h
            limb(m, [(x, 0, z), (x + lx * 0.6, h * 0.5, z), (x + lx, h, z)], [r * 0.28, r * 0.18, r * 0.2], 'linen', n=6)
            limb(m, [(x + lx, h - 0.05 * r, z), (x + lx, h + 0.12 * r, z), (x + lx * 1.05, h + 0.45 * r, z), (x + lx * 1.08, h + 0.6 * r, z)], [r, r * 0.92, r * 0.5, 0.03], 'toadstool', n=8)
            limb(m, [(x + lx, h - 0.06 * r, z), (x + lx, h - 0.05 * r, z)], [0.05, r], 'linen', n=8)   # gills underneath
    return lumps('marsh', [], seed=13 if big else 14, extra=ex)

def marsh_lantern():  # crooked post with a hanging lantern; the lantern uses the glowing window material
    m = Mesh(); limb(m, [(0, -0.4, 0), (0.08, 1.2, 0), (0.0, 2.4, 0.05)], [0.09, 0.07, 0.06], 'planks', n=5); limb(m, [(0, 2.3, 0.05), (0.5, 2.5, 0.05), (0.75, 2.4, 0.05)], [0.045, 0.04, 0.03], 'planks', n=4)
    m.box((0.74, 2.1, 0.04), (0.76, 2.4, 0.06), 'iron'); m.box((0.63, 1.8, -0.07), (0.87, 2.1, 0.17), 'window'); m.box((0.6, 2.1, -0.1), (0.9, 2.15, 0.2), 'iron'); m.box((0.62, 1.76, -0.08), (0.88, 1.8, 0.18), 'iron')
    return m

def gibbet():  # the mood frame's roadside gibbet: post, arm, chain and an empty iron cage
    m = Mesh(); limb(m, [(0, -0.3, 0), (0.1, 2.0, 0), (0.0, 4.2, 0.05)], [0.16, 0.13, 0.11], 'planks', n=6); limb(m, [(-0.3, 4.0, 0.05), (1.6, 4.1, 0.05)], [0.09, 0.08], 'planks', n=5)
    limb(m, [(0.05, 3.0, 0.05), (1.0, 4.0, 0.05)], [0.06, 0.06], 'planks', n=4); m.box((1.38, 3.3, 0.03), (1.42, 4.05, 0.07), 'iron')
    for k in range(8): a = 2 * math.pi * k / 8; x, z = 1.4 + 0.38 * math.cos(a), 0.05 + 0.38 * math.sin(a); m.box((x - 0.015, 1.9, z - 0.015), (x + 0.015, 3.1, z + 0.015), 'iron')
    for y in (1.88, 2.5, 3.1): prism(m, 1.4, 0.05, 0.4, y, y + 0.04, 'iron', n=8)
    prism(m, 1.4, 0.05, 0.4, 3.14, 3.34, 'iron', n=8, r1=0.04); return m

def tbl(m, x0, x1, z0, z1, h=0.85, th=0.08):  # plain trestle table top with four legs
    m.box((x0, h - th, z0), (x1, h, z1), 'planks')
    for x in (x0 + 0.05, x1 - 0.13):
        for z in (z0 + 0.05, z1 - 0.13): m.box((x, 0, z), (x + 0.08, h - th, z + 0.08), 'planks')
    return m

def shelf(m, w=1.6, h=1.9, d=0.4, rows=3):
    for x in (-w / 2, w / 2 - 0.06): m.box((x, 0, -d / 2), (x + 0.06, h, d / 2), 'planks')
    m.box((-w / 2, 0, -d / 2), (w / 2, h, -d / 2 + 0.04), 'planks')
    for r in range(rows + 1): m.box((-w / 2, 0.1 + r * (h - 0.16) / rows, -d / 2), (w / 2, 0.16 + r * (h - 0.16) / rows, d / 2), 'planks')
    return [0.16 + r * (h - 0.16) / rows for r in range(rows)]

def trade(kind):
    m = Mesh()
    if kind == 'hearth_cauldron':
        for k in range(8): a = 2 * math.pi * k / 8; m.box((0.62 * math.cos(a) - 0.17, 0, 0.62 * math.sin(a) - 0.17), (0.62 * math.cos(a) + 0.17, 0.22, 0.62 * math.sin(a) + 0.17), 'stone')
        m.box((-0.35, 0.02, -0.35), (0.35, 0.16, 0.35), 'window'); prism(m, 0, 0, 0.3, 0.45, 0.95, 'iron', n=8, r1=0.42); prism(m, 0, 0, 0.44, 0.95, 1.0, 'iron', n=8, r1=0.44)
        for a in (0.5, 2.6, 4.7): limb(m, [(0.85 * math.cos(a), 0, 0.85 * math.sin(a)), (0, 1.9, 0)], [0.035, 0.03], 'iron', n=4)
    if kind == 'spit_roast':
        m.box((-0.5, 0.0, -0.3), (0.5, 0.12, 0.3), 'window')
        for x in (-0.9, 0.9): limb(m, [(x, 0, 0), (x, 1.0, 0)], [0.05, 0.04], 'planks', n=4); limb(m, [(x, 1.0, 0), (x, 1.15, 0.1)], [0.03, 0.02], 'planks', n=4); limb(m, [(x, 1.0, 0), (x, 1.15, -0.1)], [0.03, 0.02], 'planks', n=4)
        m.box((-1.1, 1.0, -0.015), (1.1, 1.03, 0.015), 'iron'); limb(m, [(-0.5, 1.02, 0), (-0.2, 1.02, 0), (0.3, 1.02, 0), (0.55, 1.02, 0)], [0.1, 0.24, 0.2, 0.07], 'hide', n=6)
    if kind == 'bread_oven':
        m.box((-0.9, 0, -0.9), (0.9, 0.7, 0.9), 'stone'); limb(m, [(0, 0.7, -0.05), (0, 1.1, -0.05), (0, 1.5, -0.05), (0, 1.62, -0.05)], [0.85, 0.8, 0.45, 0.05], 'brick', n=8)
        m.box((-0.3, 0.72, 0.7), (0.3, 1.15, 0.86), 'brick'); m.box((-0.22, 0.72, 0.8), (0.22, 1.05, 0.88), 'window'); m.box((0.2, 1.5, -0.6), (0.6, 2.6, -0.2), 'brick')
    if kind == 'butcher_block':
        prism(m, 0, 0, 0.42, 0, 0.8, 'planks', n=7, r1=0.45); m.box((-0.05, 0.8, -0.12), (-0.03, 1.02, 0.14), 'iron'); m.box((-0.06, 0.92, 0.14), (-0.02, 0.98, 0.34), 'planks')
        limb(m, [(0.1, 0.86, -0.2), (0.25, 0.9, 0.0), (0.2, 0.86, 0.22)], [0.07, 0.11, 0.05], 'hide', n=5)
    if kind == 'meat_rack':
        for x in (-1.0, 0.92): m.box((x, 0, -0.04), (x + 0.08, 2.1, 0.04), 'planks'); m.box((x - 0.2, 0, -0.3), (x + 0.28, 0.08, 0.3), 'planks')
        m.box((-1.0, 2.0, -0.04), (1.0, 2.08, 0.04), 'planks')
        for i, x in enumerate((-0.65, -0.22, 0.22, 0.65)): m.box((x - 0.01, 1.7, -0.01), (x + 0.01, 2.0, 0.01), 'iron'); limb(m, [(x, 1.72, 0), (x, 1.5, 0), (x, 1.15 - 0.1 * (i % 2), 0.02), (x, 1.0 - 0.1 * (i % 2), 0)], [0.05, 0.15, 0.19, 0.06], 'hide', n=6)
    if kind == 'tailor_table':
        tbl(m, -1.0, 1.0, -0.45, 0.45); m.box((-0.9, 0.85, -0.35), (0.3, 0.87, 0.3), 'linen')
        log(m, -0.2, 0.9, 0.95, -0.25, 0.1, 'awning_red'); log(m, -0.1, 0.9, 0.95, 0.0, 0.1, 'awning_green'); log(m, 0.0, 0.85, 1.12, -0.12, 0.09, 'linen'); m.box((-0.7, 0.87, 0.1), (-0.4, 0.89, 0.16), 'iron')
    if kind == 'mannequin':
        m.box((-0.3, 0, -0.04), (0.3, 0.06, 0.04), 'planks'); m.box((-0.04, 0, -0.3), (0.04, 0.06, 0.3), 'planks'); limb(m, [(0, 0, 0), (0, 1.0, 0)], [0.04, 0.04], 'planks', n=4)
        limb(m, [(0, 0.75, 0), (0, 1.0, 0), (0, 1.35, 0), (0, 1.55, 0), (0, 1.65, 0)], [0.34, 0.24, 0.3, 0.27, 0.1], 'awning_green', n=7); prism(m, 0, 0, 0.07, 1.65, 1.8, 'planks', n=6, r1=0.09)
    if kind == 'cloth_shelf':
        for i, y in enumerate(shelf(m)):
            for j in range(4): log(m, -0.2, 0.2, y + 0.11, 0, 0.1, ('awning_red', 'linen', 'awning_green', 'hide')[(i + j) % 4]) if False else m.box((-0.72 + j * 0.36, y, -0.14), (-0.42 + j * 0.36, y + 0.2 + 0.05 * ((i + j) % 2), 0.18), ('awning_red', 'linen', 'awning_green', 'hide')[(i + j) % 4])
    if kind == 'tanning_frame':
        for x in (-0.9, 0.84): limb(m, [(x, 0, 0.5), (x, 2.0, -0.3)], [0.045, 0.04], 'planks', n=4); limb(m, [(x, 0, -0.7), (x, 1.5, -0.1)], [0.04, 0.035], 'planks', n=4)
        for y, z in ((0.25, 0.4), (1.9, -0.26)): m.box((-0.95, y, z - 0.03), (0.95, y + 0.07, z + 0.03), 'planks')
        m.poly([(-0.7, 0.45, 0.31), (0.7, 0.45, 0.31), (0.6, 1.75, -0.21), (-0.6, 1.75, -0.21)], 'hide', None, [(0, 1), (0.6, 1), (0.6, 0.4), (0, 0.4)])
    if kind == 'tanning_vat':
        prism(m, 0, 0, 0.85, 0, 0.9, 'planks', n=10, r1=0.95)
        for y in (0.2, 0.7): prism(m, 0, 0, 0.87 + 0.11 * y, y, y + 0.06, 'iron', n=10, r1=0.875 + 0.11 * y)
        for k in range(10): a0, a1 = 2 * math.pi * k / 10, 2 * math.pi * (k + 1) / 10; m.poly([(0, 0.93, 0), (0.9 * math.cos(a0), 0.93, 0.9 * math.sin(a0)), (0.9 * math.cos(a1), 0.93, 0.9 * math.sin(a1))], 'water', (0, 0, 0))
        limb(m, [(0.3, 0.9, 0.2), (0.9, 1.5, 0.6)], [0.03, 0.03], 'planks', n=4)
    if kind == 'healer_cot':
        m.box((-0.45, 0.3, -1.0), (0.45, 0.4, 1.0), 'planks'); m.box((-0.42, 0.4, -0.95), (0.42, 0.5, 0.95), 'linen'); m.box((-0.44, 0.5, -0.2), (0.44, 0.56, 0.95), 'awning_green'); m.box((-0.3, 0.5, -0.9), (0.3, 0.6, -0.55), 'linen')
        for x in (-0.45, 0.37):
            for z in (-1.0, 0.92): m.box((x, 0, z), (x + 0.08, 0.3 if z > 0 else 0.75, z + 0.08), 'planks')
        m.box((-0.45, 0.62, -1.0), (0.45, 0.75, -0.94), 'planks')
    if kind == 'apothecary_shelf':
        for i, y in enumerate(shelf(m, w=1.4, rows=4)):
            for j in range(5): prism(m, -0.52 + j * 0.26, 0.0, 0.07, y, y + 0.16 + 0.07 * ((i + j) % 3), ('water', 'iron', 'linen', 'awning_green', 'awning_red')[(i * 2 + j) % 5], n=6, r1=0.04 if (i + j) % 2 else 0.07)
    if kind == 'mortar_table':
        tbl(m, -0.6, 0.6, -0.35, 0.35); prism(m, -0.2, 0, 0.1, 0.85, 1.0, 'stone', n=7, r1=0.16); limb(m, [(-0.2, 0.95, 0), (-0.05, 1.2, 0.05)], [0.03, 0.035], 'planks', n=4)
        prism(m, 0.3, 0.1, 0.06, 0.85, 1.05, 'water', n=6, r1=0.03); m.box((0.1, 0.85, -0.25), (0.45, 0.88, -0.05), 'leaves')
    if kind == 'writing_desk':
        for x in (-0.5, 0.44):
            m.box((x, 0, -0.3), (x + 0.06, 1.0, 0.3), 'planks')
        m.poly([(-0.55, 1.0, 0.35), (0.55, 1.0, 0.35), (0.55, 1.25, -0.35), (-0.55, 1.25, -0.35)], 'planks', (0, 0, 0)); m.poly([(-0.55, 0.96, 0.35), (0.55, 0.96, 0.35), (0.55, 1.21, -0.35), (-0.55, 1.21, -0.35)], 'planks', (0, 3, 0))
        m.poly([(-0.3, 1.035, 0.25), (0.25, 1.035, 0.25), (0.25, 1.215, -0.25), (-0.3, 1.215, -0.25)], 'linen', (0, 0, 0)); m.box((-0.5, 0.3, -0.3), (0.5, 0.36, 0.3), 'planks')
        prism(m, 0.42, -0.2, 0.04, 1.2, 1.3, 'iron', n=6); prism(m, 0, 0.8, 0.2, 0, 0.5, 'planks', n=6, r1=0.22)   # inkpot, stool
    if kind == 'bookshelf':
        for i, y in enumerate(shelf(m, w=1.4, rows=4)):
            x = -0.62
            for j in range(9): w = 0.1 + 0.03 * ((i + j) % 3); m.box((x, y, -0.12), (x + w, y + 0.3 + 0.04 * ((i * 3 + j) % 3), 0.12), ('hide', 'awning_red', 'planks', 'awning_green', 'linen')[(i + j * 2) % 5]); x += w + 0.01
    if kind == 'bar_counter':
        m.box((-1.5, 0, 0.2), (1.5, 1.0, 0.3), 'planks'); m.box((-1.55, 1.0, 0.05), (1.55, 1.08, 0.5), 'planks')
        for x in (-1.5, 1.42): m.box((x, 0, -0.2), (x + 0.08, 1.0, 0.3), 'planks')
        for x in (-0.8, 0.2): m.box((x - 0.5, 0.0, -1.3), (x + 0.5, 0.35, -0.6), 'planks'); log(m, x - 0.45, x + 0.45, 0.72, -0.95, 0.4, 'planks', n=8); m.box((x - 0.03, 0.6, -0.56), (x + 0.03, 0.66, -0.45), 'iron')
        for x in (-1.0, -0.6, 0.9): prism(m, x, 0.3, 0.06, 1.08, 1.24, 'iron', n=6, r1=0.07)
    if kind == 'bar_run':     # 2 m of built-in bar along X, guests on +Z: runs join end to end, and turned they make the corner
        m.box((-1, 0, -0.12), (1, 0.1, 0.26), 'blackoak'); m.box((-1, 0.1, -0.1), (1, 1.0, 0.22), 'planks'); m.box((-1, 1.0, -0.2), (1, 1.09, 0.4), 'blackoak')
        for x in (-1, -0.36, 0.3, 0.94): m.box((x, 0.1, 0.22), (x + 0.06, 1.0, 0.26), 'blackoak')
        for y in (0.1, 0.9): m.box((-1, y, 0.22), (1, y + 0.1, 0.255), 'blackoak')
        log(m, -1, 1, 0.18, 0.42, 0.025, 'wrought')
        for x in (-0.9, 0, 0.9): m.box((x - 0.02, 0.16, 0.26), (x + 0.02, 0.2, 0.42), 'wrought')
        m.box((-0.95, 0.5, -0.1), (0.95, 0.54, 0.2), 'planks')     # the shelf under the top, on the keeper's side
        prism(m, -0.55, 0.15, 0.05, 1.09, 1.21, 'planks', n=6); prism(m, 0.5, 0.05, 0.05, 1.09, 1.21, 'planks', n=6); prism(m, 0.1, -0.05, 0.075, 1.09, 1.3, 'brick', n=6, r1=0.04)
    if kind == 'bar_flap':    # the lift-up flap at the end of a bar, 1.4 m along X: only whoever serves goes through
        m.box((-0.7, 1.0, -0.2), (0.7, 1.07, 0.4), 'blackoak')
        for x in (-0.7, 0.62): m.box((x, 0, -0.1), (x + 0.08, 1.0, 0.22), 'planks')
        for z in (-0.1, 0.3): m.box((0.5, 1.07, z - 0.03), (0.62, 1.09, z + 0.03), 'wrought')
    if kind in ('bar_canopy', 'bar_canopy_short'):  # posts off the bar top and a beam over 4 m of bar (2 m for the short one), lit lanterns and mugs on hooks
        h = 2 if kind == 'bar_canopy' else 1
        for x in (-h, h - 0.08): m.box((x, 1.09, 0.0), (x + 0.08, 2.6, 0.08), 'blackoak')
        m.box((-h, 2.6, -0.05), (h, 2.78, 0.13), 'blackoak')
        for x in ((-1.4, -1.1, 0.1, 0.4, 1.3) if h == 2 else (-0.6, -0.3, 0.6)):
            m.box((x - 0.01, 2.47, 0.03), (x + 0.01, 2.6, 0.05), 'wrought'); prism(m, x, 0.04, 0.05, 2.35, 2.47, 'planks', n=6)
        for x in ((-0.7, 0.8) if h == 2 else (0.15,)):
            m.box((x - 0.02, 2.56, 0.1), (x + 0.02, 2.6, 0.4), 'wrought'); m.box((x - 0.01, 2.3, 0.36), (x + 0.01, 2.58, 0.38), 'wrought')
            m.box((x - 0.09, 2.05, 0.28), (x + 0.09, 2.3, 0.46), 'window'); m.box((x - 0.11, 2.3, 0.26), (x + 0.11, 2.33, 0.48), 'wrought'); m.box((x - 0.11, 2.02, 0.26), (x + 0.11, 2.05, 0.48), 'wrought')
    if kind == 'back_bar':    # the wall behind a bar, 2 m along X, back to the wall on -Z: two casks lying tapped on a stillage, mugs, jugs and bottles above
        for x in (-1, 0.94): m.box((x, 0, -0.2), (x + 0.06, 2.1, 0.3), 'blackoak')
        m.box((-1, 0, -0.2), (1, 2.1, -0.16), 'planks'); m.box((-1.03, 2.1, -0.2), (1.03, 2.18, 0.33), 'blackoak'); m.box((-0.95, 0.24, -0.16), (0.95, 0.32, 0.28), 'planks')
        for x in (-0.9, -0.05, 0.82): m.box((x, 0, -0.16), (x + 0.08, 0.24, 0.28), 'planks')
        for x0 in (-0.86, 0.1):
            log(m, x0, x0 + 0.76, 0.58, 0.05, 0.25, 'planks', n=10)
            for b in (0.08, 0.62): log(m, x0 + b, x0 + b + 0.05, 0.58, 0.05, 0.262, 'wrought', n=10)
            m.box((x0 + 0.36, 0.4, 0.28), (x0 + 0.4, 0.45, 0.4), 'wrought'); m.box((x0 + 0.34, 0.36, 0.37), (x0 + 0.42, 0.4, 0.41), 'wrought')
        for i, y in enumerate((1.02, 1.42, 1.8)):
            m.box((-0.94, y, -0.16), (0.94, y + 0.05, 0.26), 'planks')
            for j in range(9):
                x = -0.8 + j * 0.2; z = 0.05 + 0.04 * ((i + j) % 2)
                if i == 0: prism(m, x, z, 0.05, y + 0.05, y + 0.17, 'planks', n=6)
                elif (i + j) % 3 == 0: prism(m, x, z, 0.075, y + 0.05, y + 0.27, 'brick', n=6, r1=0.04)
                else: prism(m, x, z, 0.045, y + 0.05, y + 0.2 + 0.05 * (j % 2), ('awning_green', 'water', 'linen')[(i + j) % 3], n=6, r1=0.02)
    if kind == 'brewing_vat':
        m.box((-0.7, 0, -0.7), (0.7, 0.45, 0.7), 'stone'); m.box((-0.3, 0.05, 0.6), (0.3, 0.38, 0.72), 'window'); prism(m, 0, 0, 0.7, 0.45, 1.5, 'iron', n=10, r1=0.8); prism(m, 0, 0, 0.82, 1.5, 1.56, 'iron', n=10, r1=0.82)
        limb(m, [(0.2, 1.4, 0.1), (0.6, 2.2, 0.3)], [0.035, 0.035], 'planks', n=4)
    if kind == 'stool': prism(m, 0, 0, 0.2, 0.42, 0.5, 'planks', n=7); [limb(m, [(0.14 * math.cos(a), 0.44, 0.14 * math.sin(a)), (0.24 * math.cos(a), 0, 0.24 * math.sin(a))], [0.03, 0.025], 'planks', n=4) for a in (0.5, 2.6, 4.7)]
    return m

TRADE = {'hearth_cauldron': 'Cooking fire in a stone ring with an iron cauldron on a tripod (cook); the fire glows', 'spit_roast': 'Roasting spit over embers (cook, inn)', 'bread_oven': 'Brick bread oven on a stone base with a flue (baker)',
         'butcher_block': 'Chopping block with cleaver and a joint (butcher)', 'meat_rack': 'Rack of hanging hams (butcher, larder)', 'tailor_table': 'Cutting table with cloth bolts and shears (tailor, clothier)',
         'mannequin': 'Dress stand with a half-made coat (tailor)', 'cloth_shelf': 'Shelves of folded cloth (clothier)', 'tanning_frame': 'Hide stretched on a leaning frame (leatherworker)', 'tanning_vat': 'Tanning vat, 1.9 m across (leatherworker)',
         'healer_cot': 'Sick bed with blanket, head towards -Z (healer)', 'apothecary_shelf': 'Shelves of bottles and jars (healer)', 'mortar_table': 'Small table with mortar, pestle and herbs (healer)',
         'writing_desk': 'Sloped writing desk with parchment, inkpot and stool (scribe, lawyer); sit on the +Z side', 'bookshelf': 'Bookshelf (scribe, lawyer)', 'bar_counter': 'Bar counter 3 m with two kegs behind; serve from the -Z side (innkeeper)',
         'brewing_vat': 'Brewing copper over a firebox (brewer)', 'bar_run': 'Built-in bar, 2 m along X with a dark top and a foot rail; guests on +Z, serve from -Z; runs join end to end', 'bar_flap': 'Lift-up flap closing the end of a bar, 1.4 m along X', 'bar_canopy': 'Posts and a beam over 4 m of bar, with two lit lanterns and mugs on hooks; placed like the middle of the bar', 'bar_canopy_short': 'Posts and a beam over 2 m of bar, with one lit lantern and mugs on hooks', 'back_bar': 'Wall behind a bar, 2 m along X with its back on -Z: two tapped casks lying on a stillage under shelves of mugs, jugs and bottles', 'stool': 'Three-legged stool'}

def anvil():
    m = Mesh(); prism(m, 0, 0, 0.3, 0, 0.5, 'planks', n=6, r1=0.26)
    m.box((-0.12, 0.5, -0.1), (0.12, 0.62, 0.1), 'iron'); m.box((-0.3, 0.62, -0.12), (0.3, 0.78, 0.12), 'iron'); m.box((0.3, 0.68, -0.07), (0.5, 0.76, 0.07), 'iron')
    return m

def forge():  # stone hearth with glowing coals and a hood
    m = Mesh(); m.box((-0.8, 0, -0.6), (0.8, 0.8, 0.6), 'stone'); m.box((-0.6, 0.8, -0.4), (0.6, 0.84, 0.4), 'window')
    m.box((-0.8, 0.8, -0.6), (0.8, 1.0, -0.45), 'stone'); m.box((-0.8, 0.8, -0.6), (-0.65, 1.0, 0.6), 'stone'); m.box((0.65, 0.8, -0.6), (0.8, 1.0, 0.6), 'stone')
    m.box((-0.5, 1.9, -0.6), (0.5, 3.4, -0.1), 'stone'); m.box((-0.85, 1.7, -0.6), (0.85, 1.9, 0.3), 'stone')
    for x in (-0.8, 0.7): m.box((x, 1.0, -0.6), (x + 0.1, 1.7, -0.5), 'stone')
    return m

def loom():
    m = Mesh()
    for x in (-0.7, 0.62):
        m.box((x, 0, -0.4), (x + 0.08, 1.7, -0.32), 'planks'); m.box((x, 0, 0.32), (x + 0.08, 1.0, 0.4), 'planks'); m.box((x, 0.9, -0.4), (x + 0.08, 0.98, 0.4), 'planks')
    m.box((-0.7, 1.6, -0.4), (0.7, 1.7, -0.32), 'planks'); m.box((-0.7, 0.9, 0.32), (0.7, 1.0, 0.4), 'planks')
    m.poly([(-0.6, 1.62, -0.36), (0.6, 1.62, -0.36), (0.6, 0.98, 0.34), (-0.6, 0.98, 0.34)], 'linen', None, [(0, 0), (0.6, 0), (0.6, 0.5), (0, 0.5)])
    return m

def herb_rack():
    m = Mesh()
    for x in (-0.6, 0.54): m.box((x, 0, -0.04), (x + 0.06, 1.8, 0.04), 'planks')
    for y in (1.0, 1.7): m.box((-0.6, y, -0.03), (0.6, y + 0.05, 0.03), 'planks')
    for i in range(5): m.box((-0.5 + i * 0.22, 1.35 - 0.05 * (i % 2), -0.05), (-0.38 + i * 0.22, 1.7, 0.05), 'leaves')
    for i in range(4): m.box((-0.4 + i * 0.24, 0.7, -0.05), (-0.28 + i * 0.24, 1.0, 0.05), 'thatch')
    return m

def notice_board():
    m = Mesh()
    for x in (-0.75, 0.65): m.box((x, 0, -0.05), (x + 0.1, 2.2, 0.05), 'planks')
    m.box((-0.75, 1.0, -0.03), (0.75, 2.0, 0.03), 'planks'); m.box((-0.9, 2.15, -0.2), (0.9, 2.25, 0.2), 'planks')
    for x, y, w in ((-0.55, 1.4, 0.4), (0.0, 1.2, 0.35), (0.15, 1.65, 0.45), (-0.4, 1.1, 0.25)): m.box((x, y, 0.03), (x + w, y + w * 0.8, 0.045), 'linen')
    return m

def scales():
    m = Mesh(); m.box((-0.2, 0, -0.2), (0.2, 0.06, 0.2), 'planks'); m.box((-0.03, 0, -0.03), (0.03, 1.1, 0.03), 'iron'); m.box((-0.5, 1.05, -0.02), (0.5, 1.09, 0.02), 'iron')
    for x in (-0.48, 0.48): m.box((x - 0.01, 0.65, -0.01), (x + 0.01, 1.05, 0.01), 'iron'); prism(m, x, 0, 0.16, 0.6, 0.65, 'iron', n=6, r1=0.2)
    return m

def wagon():  # four-wheeled covered wagon, shafts towards +Z (booked passage, long-haul transport)
    m = Mesh(); m.box((-0.9, 0.8, -2.0), (0.9, 0.92, 2.0), 'planks')
    for x in (-0.9, 0.82): m.box((x, 0.92, -2.0), (x + 0.08, 1.5, 2.0), 'planks')
    m.box((-0.9, 0.92, -2.0), (0.9, 1.5, -1.92), 'planks'); m.box((-0.9, 0.92, 1.92), (0.9, 1.5, 2.0), 'planks')
    for x in (-1.04, 1.04):
        for z in (-1.3, 1.3): wheel(m, x, 0.7, z, 0.7, 0.07)
    n = 6; pts = [(0.95 * math.cos(math.pi * k / n), 1.5 + 1.2 * math.sin(math.pi * k / n)) for k in range(n + 1)]
    for k in range(n):
        a, b = pts[k], pts[k + 1]; m.poly([(a[0], a[1], -1.9), (b[0], b[1], -1.9), (b[0], b[1], 1.5), (a[0], a[1], 1.5)], 'hide', (0, 1.5, 0), [(k / 2, 0), ((k + 1) / 2, 0), ((k + 1) / 2, 1.1), (k / 2, 1.1)])
    for x in (-0.7, 0.62): m.box((x, 0.8, 2.0), (x + 0.08, 0.88, 4.0), 'planks')
    return m

def boat():  # small rowing boat, about 4 m, bow towards +Z, waterline near y = 0.25
    m = Mesh(); c = (0, 0.4, 0); st = [(-2.0, 0.55, 0.3), (-1.0, 0.8, 0.5), (0.5, 0.8, 0.5), (1.6, 0.45, 0.35), (2.1, 0.02, 0.1)]  # z, half beam at gunwale, half beam at keel
    for (z0, b0, k0), (z1, b1, k1) in zip(st, st[1:]):
        for sx in (1, -1):
            m.poly([(sx * k0, 0, z0), (sx * k1, 0, z1), (sx * b1, 0.65, z1), (sx * b0, 0.65, z0)], 'planks', c)
            m.poly([(sx * k0 * 0.9, 0.06, z0), (sx * k1 * 0.9, 0.06, z1), (sx * b1 * 0.92, 0.65, z1), (sx * b0 * 0.92, 0.65, z0)], 'planks', (sx * 3, 0.4, 0))
        m.poly([(-k0, 0, z0), (k0, 0, z0), (k1, 0, z1), (-k1, 0, z1)], 'planks', c); m.poly([(-k0 * 0.9, 0.06, z0), (k0 * 0.9, 0.06, z0), (k1 * 0.9, 0.06, z1), (-k1 * 0.9, 0.06, z1)], 'planks', (0, -3, 0))
    m.poly([(-0.3, 0, -2.0), (0.3, 0, -2.0), (0.55, 0.65, -2.0), (-0.55, 0.65, -2.0)], 'planks', c)
    for z in (-0.9, 0.4): m.box((-0.75, 0.42, z), (0.75, 0.47, z + 0.25), 'planks')
    return m

def travel(kind):
    global SUB
    keep = SUB; SUB = 50.0; m = Mesh()
    def quad(p, mat, c, uv=None): m.poly(p, mat, c, uv)
    if kind == 'coach':   # passenger coach under a canvas hood, shafts towards +Z, boarding from the back (-Z)
        for x, z, r in ((-1.25, -1.2, 0.8), (1.25, -1.2, 0.8), (-1.0, 1.4, 0.6), (1.0, 1.4, 0.6)): wheel(m, x, r, z, r, 0.08)
        m.box((-1.2, 0.76, -1.26), (1.2, 0.86, -1.14), 'iron'); m.box((-0.95, 0.56, 1.34), (0.95, 0.66, 1.46), 'iron')   # axles
        m.box((-0.85, 0.9, -1.8), (0.85, 1.05, 1.9), 'planks')                                                        # bed
        for x in (-0.85, 0.77): m.box((x, 1.05, -1.8), (x + 0.08, 1.6, 1.1), 'planks')
        m.box((-0.85, 1.05, 1.02), (0.85, 1.6, 1.1), 'planks')
        n = 6; pts = [(0.92 * math.cos(math.pi * k / n), 1.6 + 1.0 * math.sin(math.pi * k / n)) for k in range(n + 1)]
        for k in range(n):
            a, b = pts[k], pts[k + 1]; quad([(a[0], a[1], -1.9), (b[0], b[1], -1.9), (b[0], b[1], 1.15), (a[0], a[1], 1.15)], 'sail', (0, 1.6, -0.4), [(k / 2, 0), ((k + 1) / 2, 0), ((k + 1) / 2, 0.8), (k / 2, 0.8)])
            for z in (-1.9, -0.9, 0.1, 1.15): quad([(a[0] * 1.03, 1.6 + (a[1] - 1.6) * 1.03, z - 0.05), (b[0] * 1.03, 1.6 + (b[1] - 1.6) * 1.03, z - 0.05), (b[0] * 1.03, 1.6 + (b[1] - 1.6) * 1.03, z + 0.05), (a[0] * 1.03, 1.6 + (a[1] - 1.6) * 1.03, z + 0.05)], 'planks', (0, 1.6, z))
        quad([(x, y, 1.14) for x, y in pts], 'sail', (0, 2, -9))                                                      # closed front
        quad([(x * 0.86, 1.6 + (y - 1.6) * 0.86, -1.6) for x, y in pts], 'iron', (0, 2, 9))                             # dark inside, seen through the open back
        quad([(-0.3, 1.6, -1.7), (0.5, 1.6, -1.7), (0.5, 2.05, -1.7), (-0.3, 2.05, -1.7)], 'hide', (0, 2, 9)); m.box((-0.5, 0.45, -2.15), (0.5, 0.53, -1.8), 'planks')   # trunk inside, back step
        m.box((-0.8, 1.6, 1.15), (0.8, 1.75, 1.8), 'planks'); m.box((-0.8, 1.05, 1.8), (0.8, 1.2, 1.95), 'planks')      # driver's bench and footboard
        for x in (-0.55, 0.47): m.box((x, 0.85, 1.9), (x + 0.08, 0.93, 4.1), 'planks')
        m.box((0.86, 1.6, 1.0), (0.92, 2.5, 1.06), 'iron'); m.box((0.79, 2.5, 0.93), (0.99, 2.75, 1.13), 'window')      # lamp on an iron arm
        m.box((-0.6, 2.55, -1.3), (0.1, 2.85, -0.5), 'hide'); m.box((-0.05, 2.5, -0.3), (0.55, 2.78, 0.4), 'planks')    # roped luggage on the hood
    if kind == 'ship':    # single-masted trading cog, about 15 m, bow towards +Z, waterline near y = 1.0, deck at y = 2.2
        st = [(-7.0, 1.6, 0.4, 3.6), (-5.5, 2.3, 0.9, 3.3), (-2.5, 2.8, 1.3, 2.9), (1.5, 2.8, 1.3, 2.9), (4.5, 2.2, 0.9, 3.2), (6.5, 1.1, 0.3, 3.7), (7.6, 0.08, 0.05, 4.1)]   # z, half beam at rail, half beam at keel, rail height
        c = (0, 2.0, 0)
        for (z0, b0, k0, g0), (z1, b1, k1, g1) in zip(st, st[1:]):
            for sx in (1, -1):
                quad([(sx * k0, 0, z0), (sx * k1, 0, z1), (sx * b1, g1, z1), (sx * b0, g0, z0)], 'planks', c, [(z0 / 2, 1.5), (z1 / 2, 1.5), (z1 / 2, 0), (z0 / 2, 0)])
                quad([(sx * b0 * 0.93, 2.2, z0), (sx * b1 * 0.93, 2.2, z1), (sx * b1 * 0.95, g1, z1), (sx * b0 * 0.95, g0, z0)], 'planks', (sx * 9, 2.5, 0))
                quad([(sx * b0 * 0.95, g0, z0), (sx * b1 * 0.95, g1, z1), (sx * b1, g1, z1), (sx * b0, g0, z0)], 'planks', (0, -9, 0))
            quad([(-k0, 0, z0), (k0, 0, z0), (k1, 0, z1), (-k1, 0, z1)], 'planks', c); quad([(-b0 * 0.93, 2.2, z0), (b0 * 0.93, 2.2, z0), (b1 * 0.93, 2.2, z1), (-b1 * 0.93, 2.2, z1)], 'planks', (0, -9, 0), [(-b0 / 2, z0 / 2), (b0 / 2, z0 / 2), (b1 / 2, z1 / 2), (-b1 / 2, z1 / 2)])
        quad([(-0.4, 0, -7.0), (0.4, 0, -7.0), (1.6, 3.6, -7.0), (-1.6, 3.6, -7.0)], 'planks', c)
        m.box((-2.0, 3.3, -6.9), (2.0, 3.45, -4.0), 'planks')                     # sterncastle deck
        for x in (-2.0, 1.9): m.box((x, 3.45, -6.9), (x + 0.1, 4.2, -4.0), 'planks')
        m.box((-2.0, 3.45, -6.9), (2.0, 4.2, -6.8), 'planks'); m.box((-2.0, 2.2, -4.1), (-0.5, 3.3, -4.0), 'planks'); m.box((0.5, 2.2, -4.1), (2.0, 3.3, -4.0), 'planks')
        for i in range(5): m.box((-0.45, 2.2 + i * 0.22, -3.9 + i * 0.25 - 0.25), (0.45, 2.2 + (i + 1) * 0.22, -3.9 + i * 0.25), 'planks')   # steps up
        prism(m, 0, 0.3, 0.22, 2.2, 12.5, 'planks', n=6, r1=0.12)                # mast
        log(m, -3.6, 3.6, 11.2, 0.55, 0.1)                                         # yard
        n = 6
        for k in range(n):
            y0, y1 = 11.1 - k * 1.1, 11.1 - (k + 1) * 1.1; bz = lambda y: 0.55 + 0.9 * math.sin(math.pi * (11.1 - y) / 6.6)
            for sgn in (1, -1): quad([(-3.4, y1, bz(y1)), (3.4, y1, bz(y1)), (3.4, y0, bz(y0)), (-3.4, y0, bz(y0))], 'sail', (0, 8, sgn * -30), [(0, (k + 1) * 0.28), (1.7, (k + 1) * 0.28), (1.7, k * 0.28), (0, k * 0.28)])
        for x0, x1, k0 in ((-2.6, -0.9, 1), (0.6, 2.4, 3)):
            y0, y1 = 11.1 - k0 * 1.1, 11.1 - (k0 + 1) * 1.1
            for dz in (0.03, -0.03): quad([(x0, y1, bz(y1) + dz), (x1, y1, bz(y1) + dz), (x1, y0, bz(y0) + dz), (x0, y0, bz(y0) + dz)], 'hide', (0, 8, -dz * 999))
        m.box((-1.1, 2.2, 1.6), (1.1, 2.75, 4.0), 'planks'); m.box((-0.5, 2.2, 5.0), (0.5, 2.9, 5.9), 'hide'); m.box((-0.6, 2.75, 2.2), (0.5, 3.25, 3.3), 'planks')   # hatch and cargo
        log(m, -0.06, 0.06, 4.5, 8.4, 0.08)
    if kind == 'quay':    # stone quay, 4 m along X and 4 m deep, top at y = 0, the water side is +Z; drops 3 m
        quad([(-2, 0, -2), (2, 0, -2), (2, 0, 2), (-2, 0, 2)], 'cobbles', (0, -9, 0), [(-1, -1), (1, -1), (1, 1), (-1, 1)])
        for a, b in (((-2, 2), (2, 2)), ((2, 2), (2, -2)), ((2, -2), (-2, -2)), ((-2, -2), (-2, 2))): quad([(a[0], -3, a[1]), (b[0], -3, b[1]), (b[0], 0, b[1]), (a[0], 0, a[1])], 'stone', (0, -1.5, 0), [(0, 1.5), (2, 1.5), (2, 0), (0, 0)])
        m.box((-2, 0, 1.6), (2, 0.2, 2.0), 'stone'); prism(m, 1.2, 1.4, 0.16, 0.0, 0.75, 'planks', n=6, r1=0.2)
    if kind == 'crane':   # harbour treadwheel crane, jib reaches out over +Z
        m.box((-1.2, 0, -1.2), (1.2, 0.25, 1.2), 'planks'); prism(m, 0, 0, 0.25, 0.25, 5.2, 'planks', n=6, r1=0.18)
        a, b = np.array([0, 4.6, -1.6]), np.array([0, 6.4, 3.6])
        for sx in (-0.1, 0.1): quad([(sx, a[1], a[2]), (sx, b[1], b[2]), (sx, b[1] + 0.22, b[2]), (sx, a[1] + 0.22, a[2])], 'planks', (-sx * 50, 5, 0))
        quad([(-0.1, a[1] + 0.22, a[2]), (-0.1, b[1] + 0.22, b[2]), (0.1, b[1] + 0.22, b[2]), (0.1, a[1] + 0.22, a[2])], 'planks', (0, -9, 0)); quad([(-0.1, a[1], a[2]), (-0.1, b[1], b[2]), (0.1, b[1], b[2]), (0.1, a[1], a[2])], 'planks', (0, 19, 0))
        wheel(m, -0.75, 1.9, -0.2, 1.5, 0.3); m.box((-0.02, 2.6, 3.58), (0.02, 6.4, 3.62), 'hide'); m.box((-0.35, 2.0, 3.25), (0.35, 2.6, 3.95), 'planks')
        for sx in (-0.9, 0.9): quad([(sx, 0.25, -1.0), (sx + 0.12, 0.25, -1.0), (0.06, 3.4, 0), (-0.06, 3.4, 0)], 'planks', (0, 1.5, 3))
    if kind == 'mooring': prism(m, 0, 0, 0.17, 0, 0.8, 'planks', n=6, r1=0.21); prism(m, 0, 0, 0.24, 0.45, 0.6, 'hide', n=6)
    if kind == 'tent':    # traveller's ridge tent, opening on +Z
        for sx in (1, -1): quad([(sx * 1.1, 0, -1.3), (sx * 1.1, 0, 1.3), (0, 1.45, 1.2), (0, 1.45, -1.2)], 'linen', (0, 0, 0), [(0, 1), (1.3, 1), (1.3, 0), (0, 0)]); quad([(sx * 1.05, 0, -1.25), (sx * 1.05, 0, 1.25), (0, 1.4, 1.15), (0, 1.4, -1.15)], 'hide', (sx * 9, 5, 0))
        quad([(-1.1, 0, -1.3), (1.1, 0, -1.3), (0, 1.45, -1.2)], 'linen', (0, 0.5, 0))
        for z in (-1.2, 1.2): m.box((-0.04, 0, z - 0.04), (0.04, 1.6, z + 0.04), 'planks')
        m.box((-0.45, 0, -0.9), (0.45, 0.1, 0.9), 'hide')
    if kind == 'campfire':
        for k in range(7): a = 2 * math.pi * k / 7; m.box((0.55 * math.cos(a) - 0.13, 0, 0.55 * math.sin(a) - 0.13), (0.55 * math.cos(a) + 0.13, 0.17, 0.55 * math.sin(a) + 0.13), 'rock')
        for k in range(3):
            a = math.pi * k / 3; lg = Mesh(); log(lg, -0.42, 0.42, 0.12, 0, 0.07, 'bark'); m.add(lg, math.degrees(a), (0, 0.02 * k, 0))
        for sx in (-0.75, 0.75): m.box((sx - 0.03, 0, -0.03), (sx + 0.03, 1.1, 0.03), 'planks')
        m.box((-0.78, 1.06, -0.02), (0.78, 1.1, 0.02), 'iron'); prism(m, 0, 0, 0.16, 0.55, 0.8, 'iron', n=6, r1=0.2); m.box((-0.01, 0.8, -0.01), (0.01, 1.06, 0.01), 'iron')
    if kind == 'bedroll':
        m.box((-0.4, 0, -0.9), (0.4, 0.07, 0.75), 'hide'); log(m, -0.4, 0.4, 0.14, 0.88, 0.14, 'linen'); m.box((-0.38, 0.07, -0.85), (0.38, 0.13, 0.1), 'awning_green')
    if kind == 'milestone':
        m.box((-0.22, 0, -0.14), (0.22, 0.7, 0.14), 'rock'); m.box((-0.17, 0.7, -0.14), (0.17, 0.82, 0.14), 'rock'); m.deform(lambda P: P + np.stack([0.1 * P[:, 1], 0 * P[:, 1], 0.06 * P[:, 1]], 1))
    SUB = keep; return m

def camp(kind):
    """Troll war camp. Everything is troll-sized (a troll is about 3.4 m)."""
    global SUB
    keep = SUB; SUB = 50.0; m = Mesh(); rs = np.random.RandomState(len(kind) * 13 + 1)
    def bone(a, b, r=0.06):
        a, b = np.array(a, float), np.array(b, float); d = b - a; L = np.linalg.norm(d); lg = Mesh(); log(lg, 0, L, 0, 0, r, 'bone', n=5)
        for x in (0, L): lg.box((x - r * 1.3, -r * 1.6, -r * 1.6), (x + r * 1.3, r * 1.6, r * 1.6), 'bone')
        yaw = math.degrees(math.atan2(-d[2], d[0])); pit = math.asin(d[1] / L); c, sn = math.cos(pit), math.sin(pit)
        lg.deform(lambda P: np.stack([P[:, 0] * c - P[:, 1] * sn, P[:, 0] * sn + P[:, 1] * c, P[:, 2]], 1)); m.add(lg, yaw, tuple(a))
    def skull(x, y, z, r=0.22, yaw=0):
        k = Mesh(); k.box((-r, 0, -r), (r, r * 1.5, r * 0.9), 'bone'); k.box((-r * 0.7, -r * 0.5, r * 0.1), (r * 0.7, 0.02, r * 1.0), 'bone')
        for sx in (-1, 1): k.box((sx * r * 0.55 - r * 0.25, r * 0.45, r * 0.9), (sx * r * 0.55 + r * 0.25, r * 0.95, r * 0.93), 'iron')
        m.add(k, yaw, (x, y, z))
    if kind == 'totem':
        prism(m, 0, 0, 0.42, 0, 1.6, 'bark', n=6, r1=0.36); prism(m, 0.06, 0, 0.36, 1.6, 3.2, 'bark', n=6, r1=0.3); prism(m, 0.14, 0, 0.3, 3.2, 4.4, 'bark', n=6, r1=0.2)
        m.box((-1.3, 3.0, -0.1), (1.5, 3.22, 0.1), 'bark'); skull(0.14, 4.4, 0, 0.36)
        for sx, h in ((-1.1, 1.5), (1.3, 1.1)): m.poly([(sx - 0.3, 3.0 - h, 0.12), (sx + 0.3, 3.0 - h + 0.2, 0.12), (sx + 0.3, 3.0, 0.12), (sx - 0.3, 3.0, 0.12)], 'awning_red', (0, 2, -5)); m.poly([(sx - 0.3, 3.0 - h, 0.1), (sx + 0.3, 3.0 - h + 0.2, 0.1), (sx + 0.3, 3.0, 0.1), (sx - 0.3, 3.0, 0.1)], 'hide', (0, 2, 5))
        for y in (1.0, 2.1): prism(m, 0.03 * y, 0, 0.47, y, y + 0.14, 'hide', n=6)
        for k in range(5): a = 2 * math.pi * k / 5; m.box((0.6 * math.cos(a) - 0.17, 0, 0.6 * math.sin(a) - 0.17), (0.6 * math.cos(a) + 0.17, 0.22, 0.6 * math.sin(a) + 0.17), 'rock')
    if kind == 'bones':
        for k in range(9):
            a = rs.rand() * 6.28; r0 = rs.rand() * 0.6; p = (r0 * math.cos(a), 0.08 + 0.12 * (k % 3), r0 * math.sin(a)); b = rs.rand() * 6.28; bone(p, (p[0] + 0.75 * math.cos(b), p[1] + 0.15 * rs.rand(), p[2] + 0.75 * math.sin(b)), 0.05)
        for i in range(4): bone((-0.5 + i * 0.22, 0.25, -0.3), (-0.4 + i * 0.22, 0.75, 0.25), 0.035)
        skull(0.2, 0.05, 0.5, 0.3, 30); skull(-0.55, 0.12, 0.45, 0.17, -50)
        for z in (-0.25, 0.15):   # two thick ribs arching over the pile
            pr = [(0.85 * math.cos(math.pi * k / 6), 0.05 + 1.0 * math.sin(math.pi * k / 6), z + 0.05 * k) for k in range(7)]
            for pa, pb in zip(pr, pr[1:]): bone(pa, pb, 0.07)
    if kind == 'cage':
        m.box((-1.1, 0, -1.1), (1.1, 0.14, 1.1), 'planks'); [m.box((-1.15, 2.2, z - 0.07), (1.15, 2.36, z + 0.07), 'bark') for z in (-1.08, 1.08)]; [m.box((x - 0.07, 2.2, -1.15), (x + 0.07, 2.36, 1.15), 'bark') for x in (-1.08, 1.08)]
        for z in (-0.7, 0.0, 0.7):   # bowed iron bars over the top
            pr = [(1.08 * math.cos(math.pi * k / 6), 2.3 + 0.75 * math.sin(math.pi * k / 6)) for k in range(7)]
            for (xa, ya), (xb, yb) in zip(pr, pr[1:]): m.poly([(xa, ya, z - 0.05), (xb, yb, z - 0.05), (xb, yb, z + 0.05), (xa, ya, z + 0.05)], 'iron', (0, 0, z)); m.poly([(xa, ya - 0.08, z - 0.05), (xb, yb - 0.08, z - 0.05), (xb, yb - 0.08, z + 0.05), (xa, ya - 0.08, z + 0.05)], 'iron', (0, 9, z))
        for k in range(16):
            t = k / 16 * 4; side = int(t); u = (t - side) * 2.0 - 1.0; x, z = [(u, 1.0), (1.0, -u), (-u, -1.0), (-1.0, u)][side]
            if side == 0 and abs(u) < 0.3: continue
            prism(m, x, z, 0.055, 0.14, 2.2, 'bark', n=5)
        for y in (0.9, 1.6): m.box((-1.05, y, 0.97), (-0.3, y + 0.07, 1.04), 'iron'); m.box((0.3, y, 0.97), (1.05, y + 0.07, 1.04), 'iron')
        m.box((-0.3, 0.14, 1.0), (0.3, 2.0, 1.06), 'planks'); m.box((0.2, 1.0, 1.06), (0.34, 1.2, 1.12), 'iron')
    if kind == 'cookfire':
        for k in range(9): a = 2 * math.pi * k / 9; m.box((1.0 * math.cos(a) - 0.2, 0, 1.0 * math.sin(a) - 0.2), (1.0 * math.cos(a) + 0.2, 0.28, 1.0 * math.sin(a) + 0.2), 'rock')
        for k in range(4):
            lg = Mesh(); log(lg, -0.8, 0.8, 0.16, 0, 0.11, 'bark'); m.add(lg, 45 * k, (0, 0.03 * k, 0))
        m.poly([(-0.5, 0.3, -0.5), (0.5, 0.3, -0.5), (0.5, 0.3, 0.5), (-0.5, 0.3, 0.5)], 'window', (0, -9, 0), [(0, 0), (1, 0), (1, 1), (0, 1)])
        prism(m, 0, 0, 0.62, 0.75, 1.5, 'iron', n=8, r1=0.8); prism(m, 0, 0, 0.74, 1.42, 1.47, 'water', n=8)
        for sx in (-1.4, 1.4): prism(m, sx, 0, 0.09, 0, 2.3, 'bark', n=5); bone((sx, 2.25, -0.25), (sx, 2.3, 0.25), 0.04)
        log(m, -1.5, 1.5, 2.2, 0, 0.07, 'bark'); m.box((-0.02, 1.5, -0.02), (0.02, 2.2, 0.02), 'iron')
    if kind == 'drum':
        prism(m, 0, 0, 0.7, 0.35, 1.25, 'bark', n=8, r1=0.8); prism(m, 0, 0, 0.83, 1.25, 1.3, 'hide', n=8)
        for y in (0.5, 1.05): prism(m, 0, 0, 0.8 if y > 1 else 0.74, y, y + 0.08, 'hide', n=8)
        for k in range(3): a = 2 * math.pi * k / 3; prism(m, 0.55 * math.cos(a), 0.55 * math.sin(a), 0.09, 0, 0.4, 'bark', n=5)
        bone((0.2, 1.36, -0.3), (0.75, 1.42, 0.3), 0.05)
    if kind == 'barricade':   # 2 m long along X like a wall, spikes lean out towards +Z
        log(m, -1.0, 1.0, 0.55, 0, 0.13, 'bark'); log(m, -1.0, 1.0, 0.2, -0.5, 0.11, 'bark')
        for k in range(5):
            x = -0.8 + k * 0.4; h = 1.5 + 0.3 * rs.rand()
            for w in (0.09,): m.poly([(x - w, 0, -0.6), (x + w, 0, -0.6), (x, h, 0.9)], 'bark', (x, 0.5, -5)); m.poly([(x - w, 0, -0.6), (x, 0.14, -0.6), (x, h, 0.9)], 'bark', (x + 5, -3, 0)); m.poly([(x + w, 0, -0.6), (x, 0.14, -0.6), (x, h, 0.9)], 'bark', (x - 5, -3, 0))
        for sx in (-0.9, 0.9): prism(m, sx, -0.25, 0.08, 0, 0.9, 'bark', n=5)
        skull(0.4, 0.68, 0.0, 0.15, 10)
    if kind == 'loot':
        m.box((-0.9, 0, -0.5), (-0.1, 0.7, 0.3), 'planks'); bx = Mesh(); bx.box((-0.35, 0, -0.35), (0.35, 0.6, 0.35), 'planks'); m.add(bx, 30, (0.5, 0, -0.3)); m.add(bx, -20, (-0.4, 0.7, -0.1))
        prism(m, 0.3, 0.55, 0.3, 0, 0.45, 'planks', r1=0.38); prism(m, 0.3, 0.55, 0.38, 0.45, 0.9, 'planks', r1=0.3)
        for x, z, r in ((-0.6, 0.7, 0.3), (0.95, 0.35, 0.27), (0.1, -0.85, 0.3)): blob(m, (x, r * 0.75, z), r, 'linen', rs, squash=0.8, n=6, bands=3)
        m.box((-1.2, 0.0, 0.2), (-1.12, 1.3, 0.28), 'planks'); m.box((-1.4, 1.0, 0.18), (-0.9, 1.5, 0.3), 'awning_green'); m.box((0.8, 0, -0.8), (1.3, 0.06, -0.3), 'iron')
    if kind == 'trophy':
        for sx in (-1.3, 1.3): prism(m, sx, 0, 0.1, 0, 3.0, 'bark', n=5)
        log(m, -1.5, 1.5, 2.8, 0, 0.08, 'bark'); log(m, -1.4, 1.4, 1.5, 0, 0.07, 'bark')
        for x, col in ((-0.8, 'awning_red'), (0.0, 'awning_green'), (0.8, 'planks')):
            pts = [(0.42 * math.cos(2 * math.pi * k / 8), 0.42 * math.sin(2 * math.pi * k / 8)) for k in range(8)]
            m.poly([(x + px, 2.2 + py, 0.1) for px, py in pts], col, (x, 2.2, -5)); m.poly([(x + px, 2.2 + py, 0.06) for px, py in pts], 'planks', (x, 2.2, 5)); m.box((x - 0.08, 2.12, 0.1), (x + 0.08, 2.28, 0.16), 'iron')
        for x in (-0.6, 0.5): skull(x, 1.56, 0.0, 0.16)
        m.box((1.0, 0.2, 0.08), (1.06, 1.5, 0.14), 'iron'); m.box((-1.05, 0.5, 0.08), (-0.95, 1.5, 0.14), 'planks'); m.box((-1.15, 0.2, 0.06), (-0.85, 0.5, 0.16), 'iron')
    SUB = keep; return m

def hovel():
    """A hovel inside a huge hollow tree, door between the roots on +Z."""
    global SUB
    keep = SUB; SUB = 50.0; m = Mesh(); rs = np.random.RandomState(4)
    limb(m, [(0, -0.2, 0), (0, 0.6, 0), (0.15, 2.0, 0.05), (0.0, 3.6, -0.1), (0.35, 5.2, 0.0), (0.2, 6.4, 0.1)], [3.3, 2.3, 2.0, 1.75, 1.3, 0.9], 'bark', n=9)
    for ang, ln in ((62, 4.2), (118, 4.0), (200, 3.4), (275, 3.8), (340, 3.2)):
        a = math.radians(ang); limb(m, [(1.6 * math.cos(a), 1.3, 1.6 * math.sin(a)), (2.6 * math.cos(a), 0.45, 2.6 * math.sin(a)), (ln * math.cos(a), -0.15, ln * math.sin(a))], [0.75, 0.5, 0.12], 'bark', n=6)
    dr = [(-0.75, 0), (0.75, 0), (0.8, 2.0), (0.5, 2.9), (0.05, 3.3), (-0.5, 2.8), (-0.7, 1.9)]
    m.poly([(x, y, 2.62) for x, y in dr], 'planks', (0, 1.5, -9), [(x / 2, -y / 2) for x, y in dr])
    for (xa, ya), (xb, yb) in zip(dr[1:], dr[2:] + dr[:1]): m.poly([(xa * 1.25, ya * 1.06, 2.2), (xb * 1.25, yb * 1.06, 2.2), (xb, yb, 2.7), (xa, ya, 2.7)], 'bark', (0, 1.5, 0))
    m.box((-1.1, 0, 2.6), (1.1, 0.16, 3.9), 'rock')
    for sx in (-1, 1): limb(m, [(sx * 1.2, 2.6, 2.0), (sx * 1.25, 1.2, 2.9), (sx * 1.6, -0.1, 4.2)], [0.55, 0.45, 0.14], 'bark', n=6)
    m.box((0.4, 1.2, 2.62), (0.5, 1.4, 2.68), 'iron')
    for x, y, r_ in ((1.45, 2.6, 0.3), (-1.2, 3.6, 0.24)):   # round glowing windows
        a = math.atan2(x, 1.7); pts = [(r_ * math.cos(2 * math.pi * k / 8), r_ * math.sin(2 * math.pi * k / 8)) for k in range(8)]; zc = math.sqrt(max(2.05 ** 2 - x * x, 0.1)) + (0.12 if y < 3 else -0.08)
        m.poly([(x + px * math.cos(a), y + py, zc - px * math.sin(a)) for px, py in pts], 'window', (0, y, 0), [(0.5 + px / r_ / 2, 0.5 - py / r_ / 2) for px, py in pts])
        for k in range(8): (pa, pb) = pts[k], pts[(k + 1) % 8]; m.poly([(x + pa[0] * 1.25 * math.cos(a), y + pa[1] * 1.25, zc - 0.02 - pa[0] * 1.25 * math.sin(a)), (x + pb[0] * 1.25 * math.cos(a), y + pb[1] * 1.25, zc - 0.02 - pb[0] * 1.25 * math.sin(a)), (x + pb[0] * math.cos(a), y + pb[1], zc + 0.01 - pb[0] * math.sin(a)), (x + pa[0] * math.cos(a), y + pa[1], zc + 0.01 - pa[0] * math.sin(a))], 'planks', (0, y, 0))
    limb(m, [(0.1, 6.0, 0), (1.6, 6.8, 0.4), (3.2, 6.6, 0.2), (4.3, 7.4, 0.6)], [0.6, 0.42, 0.3, 0.05], 'bark', n=5); limb(m, [(0.2, 6.2, 0), (-1.4, 7.4, -0.5), (-2.4, 7.3, -0.3)], [0.55, 0.36, 0.26], 'bark', n=5)   # one clawing bough, one snapped
    limb(m, [(0.3, 6.3, 0.1), (0.6, 7.6, -0.6), (0.2, 8.6, -1.0)], [0.5, 0.3, 0.05], 'bark', n=5)
    blob(m, (0.3, 8.3, -0.9), 1.5, 'foliage', rs); blob(m, (3.9, 7.7, 0.5), 1.1, 'foliage', rs)
    limb(m, [(-0.9, 5.2, -0.8), (-1.1, 6.6, -1.0), (-1.0, 7.3, -1.1)], [0.2, 0.18, 0.2], 'rock', n=5)   # crooked chimney pipe
    for k, (x, z) in enumerate(((-1.5, 3.3), (1.7, 3.2), (2.4, 2.2))): blob(m, (x, 0.2, z), 0.3 + 0.08 * k, 'toadstool', rs, squash=0.6, n=6, bands=3)
    SUB = keep; return smooth(m)

def yard(kind):
    """Yard and field boundaries. Each is 2 m long along X with its origin on the ground at the middle, so it snaps to cell edges like a wall."""
    global SUB
    keep = SUB; SUB = 50.0; m = Mesh(); rs = np.random.RandomState(abs(hash(kind)) % 1000 if False else len(kind) * 7)
    def stake(x, z, h, w=0.06, lean=0.0): m.poly([(x - w, 0, z - w), (x + w, 0, z - w), (x + w + lean, h, z - w), (x - w + lean, h, z - w)], 'planks', (x, h / 2, z + 5)); m.poly([(x - w, 0, z + w), (x + w, 0, z + w), (x + w + lean, h, z + w), (x - w + lean, h, z + w)], 'planks', (x, h / 2, z - 5)); m.poly([(x - w, 0, z - w), (x - w, 0, z + w), (x - w + lean, h, z + w), (x - w + lean, h, z - w)], 'planks', (x + 5, h / 2, z)); m.poly([(x + w, 0, z - w), (x + w, 0, z + w), (x + w + lean, h, z + w), (x + w + lean, h, z - w)], 'planks', (x - 5, h / 2, z)); m.poly([(x - w + lean, h, z - w), (x + w + lean, h, z - w), (x + w + lean, h, z + w), (x - w + lean, h, z + w)], 'planks', (x, 0, z))
    def rail(y, sag, z=0.0, h=0.09):
        a, b = (-1.0, y + sag[0]), (1.0, y + sag[1])
        for zz, cz in ((z - 0.035, 5), (z + 0.035, -5)): m.poly([(a[0], a[1], zz), (b[0], b[1], zz), (b[0], b[1] + h, zz), (a[0], a[1] + h, zz)], 'planks', (0, y, cz))
        m.poly([(a[0], a[1] + h, z - 0.035), (b[0], b[1] + h, z - 0.035), (b[0], b[1] + h, z + 0.035), (a[0], a[1] + h, z + 0.035)], 'planks', (0, -9, 0))
    if kind == 'fence_rail':
        stake(-0.95, 0, 1.25, 0.07, 0.05); stake(0.05, 0, 1.15, 0.06, -0.04); rail(0.95, (0.0, -0.08)); rail(0.5, (-0.05, 0.04))
    if kind == 'fence_wattle':
        for k in range(5): stake(-0.9 + k * 0.45, 0, 1.2 + 0.08 * rs.rand(), 0.04, 0.03 * (rs.rand() - 0.5))
        for j in range(7):
            y = 0.12 + j * 0.14
            for sg in (1, -1) if j % 2 else (-1, 1):
                zz = sg * 0.055; m.poly([(-1.0, y, zz), (1.0, y + 0.02, zz), (1.0, y + 0.13, zz), (-1.0, y + 0.11, zz)], 'bark', (0, y, -sg * 5)); break
            m.poly([(-1.0, y, -zz), (1.0, y + 0.02, -zz), (1.0, y + 0.13, -zz), (-1.0, y + 0.11, -zz)], 'bark', (0, y, zz * 99))
    if kind == 'fence_gate':
        stake(-0.95, 0, 1.45, 0.08, 0.03); stake(0.95, 0, 1.4, 0.08, -0.03)
        for y in (0.3, 0.65, 1.0): m.box((-0.85, y, -0.03), (0.85, y + 0.09, 0.03), 'planks')
        for x in (-0.82, 0.76): m.box((x, 0.25, -0.045), (x + 0.07, 1.15, 0.045), 'planks')
        m.poly([(-0.8, 0.3, 0.04), (-0.72, 0.3, 0.04), (0.8, 1.05, 0.04), (0.72, 1.05, 0.04)], 'planks', (0, 0.6, -5)); m.poly([(-0.8, 0.3, -0.04), (-0.72, 0.3, -0.04), (0.8, 1.05, -0.04), (0.72, 1.05, -0.04)], 'planks', (0, 0.6, 5))
    if kind in ('wall_drystone', 'wall_drystone_gap'):
        gap = kind.endswith('gap'); top = [1.0 + 0.1 * rs.rand() for _ in range(5)]
        segs = [(-1.0, -0.45), (0.45, 1.0)] if gap else [(-1.0, -0.5), (-0.5, 0.0), (0.0, 0.5), (0.5, 1.0)]
        for i, (x0, x1) in enumerate(segs):
            h = top[i]; m.poly([(x0, 0, 0.3), (x1, 0, 0.3), (x1, h, 0.2), (x0, h, 0.2)], 'stone', (0, 0.5, -5), [(x0 / 2, 0.5), (x1 / 2, 0.5), (x1 / 2, 0), (x0 / 2, 0)]); m.poly([(x0, 0, -0.3), (x1, 0, -0.3), (x1, h, -0.2), (x0, h, -0.2)], 'stone', (0, 0.5, 5), [(x0 / 2, 0.5), (x1 / 2, 0.5), (x1 / 2, 0), (x0 / 2, 0)])
            m.poly([(x0, h, -0.2), (x1, h, -0.2), (x1, h, 0.2), (x0, h, 0.2)], 'stone', (0, -9, 0))
            for xe in (x0, x1): m.poly([(xe, 0, -0.3), (xe, 0, 0.3), (xe, h, 0.2), (xe, h, -0.2)], 'stone', ((x0 + x1) / 2, 0.5, 0))
            if not gap or True: m.box((x0, h, -0.14), (x1, h + 0.1 + 0.04 * (i % 2), 0.14), 'rock')
    if kind == 'gravestone':
        m.box((-0.3, 0, -0.07), (0.3, 0.72, 0.07), 'rock'); m.box((-0.22, 0.72, -0.07), (0.22, 0.88, 0.07), 'rock'); m.box((-0.12, 0.88, -0.07), (0.12, 0.96, 0.07), 'rock')
        m.deform(lambda P: P + np.stack([0.12 * P[:, 1], 0 * P[:, 1], -0.1 * P[:, 1]], 1))
        m.box((-0.5, 0, 0.15), (0.5, 0.12, 1.9), 'earth'); m.box((-0.38, 0.12, 0.3), (0.38, 0.2, 1.75), 'earth')
    if kind == 'grave_cross':
        stake(0, 0, 1.3, 0.05, 0.08); m.box((-0.3, 0.85, -0.04), (0.42, 0.95, 0.04), 'planks'); m.box((-0.45, 0, 0.12), (0.45, 0.1, 1.8), 'earth'); m.box((-0.33, 0.1, 0.27), (0.33, 0.18, 1.65), 'earth')
    if kind == 'hitching_post':
        stake(-0.8, 0, 1.15, 0.07); stake(0.8, 0, 1.1, 0.07); m.box((-0.95, 0.95, -0.05), (0.95, 1.05, 0.05), 'planks'); m.box((-0.2, 0.55, -0.02), (-0.16, 0.95, 0.02), 'iron')
    if kind == 'washing_line':
        stake(-0.95, 0, 2.1, 0.05, 0.04); stake(0.95, 0, 2.0, 0.05, -0.04); m.box((-0.92, 1.93, -0.012), (0.92, 1.955, 0.012), 'hide')
        for x0, w, h, mat in ((-0.75, 0.5, 0.8, 'linen'), (-0.15, 0.35, 0.55, 'awning_red'), (0.3, 0.45, 1.0, 'linen')):
            m.poly([(x0, 1.93 - h, 0.015), (x0 + w, 1.93 - h + 0.05, 0.015), (x0 + w, 1.93, 0.015), (x0, 1.93, 0.015)], mat, (0, 1, -5)); m.poly([(x0, 1.93 - h, -0.015), (x0 + w, 1.93 - h + 0.05, -0.015), (x0 + w, 1.93, -0.015), (x0, 1.93, -0.015)], mat, (0, 1, 5))
    if kind == 'chicken_coop':
        m.box((-0.7, 0.5, -0.5), (0.7, 1.2, 0.5), 'planks')
        for x in (-0.62, 0.62):
            for z in (-0.42, 0.42): m.box((x - 0.05, 0, z - 0.05), (x + 0.05, 0.5, z + 0.05), 'planks')
        m.poly([(-0.85, 1.15, 0.65), (0.85, 1.15, 0.65), (0.85, 1.6, 0), (-0.85, 1.6, 0)], 'thatch', (0, 0, -3)); m.poly([(-0.85, 1.15, -0.65), (0.85, 1.15, -0.65), (0.85, 1.6, 0), (-0.85, 1.6, 0)], 'thatch', (0, 0, 3))
        for x in (-0.7, 0.7): m.poly([(x, 1.2, -0.5), (x, 1.2, 0.5), (x, 1.58, 0)], 'planks', (0, 1.3, 0))
        m.poly([(-0.2, 0, 1.2), (0.2, 0, 1.2), (0.2, 0.52, 0.5), (-0.2, 0.52, 0.5)], 'planks', (0, -5, 0)); m.poly([(-0.18, 0.55, 0.505), (0.18, 0.55, 0.505), (0.18, 0.95, 0.505), (-0.18, 0.95, 0.505)], 'iron', (0, 0.7, -5))
    SUB = keep; return m

PROPS = {
    'hollow_tree_hovel': (hovel(), 'Hovel inside a huge hollow tree, 9 m tall, door between the roots on +Z, two round glowing windows; a hermit, witch or outlaw home'),
    'troll_totem': (camp('totem'), 'Troll clan totem pole with a skull and hide banners, 4.9 m; marks a held bridge or camp'),
    'bone_pile': (camp('bones'), 'Pile of bones and skulls'),
    'prisoner_cage': (camp('cage'), 'Log cage for prisoners, 2.2 m cube, door on +Z'),
    'troll_cookfire': (camp('cookfire'), 'Troll cooking fire with a huge cauldron on a pole, 3 m wide'),
    'war_drum': (camp('drum'), 'Troll war drum, 1.3 m high'),
    'barricade_spiked': (camp('barricade'), 'Spiked log barricade, 2 m long along X, spikes lean out towards +Z; snaps to a cell edge'),
    'loot_heap': (camp('loot'), 'Heap of stolen crates, sacks and a barrel with a captured banner'),
    'trophy_rack': (camp('trophy'), 'Rack of captured shields, skulls and weapons, 3 m'),
    'coach_passenger': (travel('coach'), 'Closed coach of oak and red boards with an arched roof, benches inside, luggage above; shafts towards +Z, boarding by steps at the open back door (-Z)'),
    'ship_cog': (travel('ship'), 'Single-masted trading ship, 15 m, bow towards +Z, waterline near y = 1.0, main deck at y = 2.2, sterncastle deck at 3.45'),
    'quay_section': (travel('quay'), 'Stone quay block, 4 m by 4 m, top at y = 0 and 3 m deep, water side on +Z with a kerb and a mooring post'),
    'harbour_crane': (travel('crane'), 'Treadwheel harbour crane, 6.6 m, jib out over +Z'),
    'mooring_post': (travel('mooring'), 'Mooring post with a rope collar, 0.8 m'),
    'camp_tent': (travel('tent'), 'Traveller ridge tent with a bed inside, opening on +Z'),
    'campfire': (travel('campfire'), 'Ring of stones with logs and a cooking pot on a spit'),
    'bedroll': (travel('bedroll'), 'Bedroll with a blanket'),
    'milestone': (travel('milestone'), 'Leaning roadside milestone'),
    **{k: (yard(k), d) for k, d in (('fence_rail', 'Post and rail fence, 2 m; snaps to a cell edge like a wall'), ('fence_wattle', 'Woven wattle fence, 2 m'), ('fence_gate', 'Field gate between two posts, 2 m'),
                                    ('wall_drystone', 'Dry stone wall, 2 m long, 1 m high'), ('wall_drystone_gap', 'Dry stone wall with a 0.9 m gap to walk through'), ('gravestone', 'Gravestone with a grave mound running towards +Z'),
                                    ('grave_cross', 'Leaning wooden grave marker with a mound'), ('hitching_post', 'Hitching rail for horses, 2 m'), ('washing_line', 'Washing line with laundry, 2 m'), ('chicken_coop', 'Chicken coop on legs with a ramp'))},
    'hedge': (lumps('foliage', [(-0.7, 0.6, 0, 0.62, 0.95), (0.0, 0.7, 0.05, 0.7, 0.95), (0.7, 0.6, -0.05, 0.62, 0.95), (-0.35, 1.05, 0, 0.45, 0.8), (0.4, 1.1, 0, 0.45, 0.8)], seed=31), 'Hedge, 2 m long, 1.4 m high; snaps to a cell edge'),
    'market_stall_red': (stall('red'), 'Free-standing market stall, red awning, about 2.4 x 1.8 m'),
    'market_stall_green': (stall('green'), 'Free-standing market stall, green awning'),
    'troll_tent': (troll_tent(), 'Troll hide tent, about 4.8 m across, opening on +Z'),
    'troll_tent_low': (troll_tent('low'), 'Low broad troll shelter with a bowed ridgepole, about 5.8 m wide, opening on +Z'),
    'troll_tent_flap': (troll_tent('flap'), 'Troll hide tent with one side pulled out on a stake, opening on +Z'),
    'barrel': (barrel(), 'Barrel'),
    'crate': (crate(), 'Crate'),
    'cart': (cart(), 'Two-wheeled cart, shafts towards +Z (transport)'),
    'well': (well(), 'Stone well with a thatch cap (infrastructure)'),
    'signpost': (signpost(), 'Wooden signpost with two arms (information)'),
    'lantern_post': (lantern_post(), 'Lantern on a post; the lantern uses the glowing window material'),
    'table': (table(), 'Table (hospitality, food)'),
    'bench': (bench(), 'Bench'),
    'bed': (bed(), 'Bed with linen (hospitality, medical)'),
    'hay_bale': (hay_bale(), 'Hay bale (resources)'),
    'sack': (sack(), 'Grain sack (food, transport)'),
    'tree_fellable': (tree(), 'Tree to fell, about 7.5 m (resources)'),
    'sawmill_frame': (site('saw_frame'), 'Sawmill bed with a log on its carriage under an upright frame saw, 5 m along X (carpenter, resources)'),
    'mine_entrance': (site('mine_entrance'), 'Mine adit in a rock mound, timbered opening facing +Z with a cart track; about 9 m across (resources)'),
    'ore_cart': (site('ore_cart'), 'Mine cart heaped with ore, 1.5 m, runs along Z'),
    'mine_support': (site('mine_support'), 'Timber set: two leaning legs and a cap, 2.4 m wide, 2.6 m high; for tunnels and pit edges'),
    'quarry_hoist': (site('quarry_hoist'), 'Sheerlegs hoist 5.2 m tall leaning over +Z with a windlass and a hanging stone block (mason, resources)'),
    'footbridge_plank': (site('footbridge'), 'Humped plank footbridge, 6 m along X and 1.6 m wide, with rails; ends at y = 0 (carpenter builds and repairs it)'),
    'chest_ironbound': (site('chest'), 'Iron-bound chest, 0.9 m (storage)'),
    'cupboard': (site('cupboard'), 'Tall crooked cupboard, doors on +Z'),
    'candle_table': (site('candle_table'), 'Small round table with a lit candle'),
    'rug_woven': (site('rug'), 'Worn woven rug, 1.6 by 1.1 m'),
    'tree_oak_gnarled': (tree2('oak'), 'Gnarled oak, about 7.5 m, fat twisted trunk and lumpy dark crown; the rounder replacement for tree_fellable'),
    'tree_dead': (tree2('dead'), 'Bare dead tree with clawing branches, for marsh and roadside'),
    'tree_pine_dark': (tree2('pine'), 'Leaning dark pine, about 9 m, drooping tiers'),
    'bush_bramble': (tree2('bush'), 'Bramble clump, about 1.2 m'),
    'tree_fallen': (fallen_tree(), 'Felled oak trunk on its side along +X, about 4.3 m'),
    'plank_stack': (plank_stack(), 'Stack of sawn planks, 2 x 1 m, 0.4 m high'),
    'block_stack': (block_stack(), 'Five dressed stone blocks'),
    'ore_lump': (lumps('ore', [(0, 0.2, 0, 0.36, 0.7), (0.4, 0.14, 0.2, 0.25, 0.7), (-0.3, 0.12, 0.3, 0.22, 0.7), (0.1, 0.45, 0.1, 0.2, 0.7)]), 'Small pile of ore: dark rock with rusty veins'),
    'pack_basket': (pack_basket(), 'Wicker back-basket, 0.5 m; origin where it meets the back, hangs towards -Z'),
    'market_stall_plain': (stall_plain(), 'Empty stall: counter at 0.9 m, posts and bare frame, front faces +Z'),
    'ore_outcrop': (lumps('ore', [(0, 0.5, 0, 1.5, 0.8), (1.0, 0.3, 0.6, 0.9, 0.7)], extra=lambda m, rs: blob(m, (-1.0, 0.3, -0.4), 1.1, 'cliff', rs, squash=0.7, n=6, bands=3)), 'Ore outcrop to mine (highland)'),
    'cliff_crag': (lumps('cliff', [(0, 1.5, 0, 3.4, 1.25), (2.6, 0.8, 1.0, 2.2, 1.1), (-2.2, 0.5, -1.2, 1.9, 0.9)], seed=9), 'Crag about 6 m tall, to build cliffs and block routes (highland)'),
    'boulder_mossy': (lumps('cliff', [(0, 0.45, 0, 1.1, 0.72), (0.9, 0.2, 0.5, 0.55, 0.7)], seed=2), 'Boulder'),
    'cairn': (lumps('cliff', [(0, 0.25, 0, 0.75, 0.5), (0.05, 0.75, 0, 0.55, 0.5), (-0.05, 1.15, 0.03, 0.4, 0.5), (0, 1.48, 0, 0.26, 0.55)], seed=4), 'Waymarker cairn, 1.6 m (moor and highland roads)'),
    'standing_stone': (lumps('cliff', [], extra=lambda m, rs: limb(m, [(0, -0.3, 0), (0.05, 1.0, 0), (0.2, 2.4, 0.05), (0.32, 3.3, 0.08)], [0.75, 0.68, 0.55, 0.2], 'cliff', n=5)), 'Leaning standing stone, 3.3 m'),
    'heather_bush': (lumps('heather', [(0, 0.3, 0, 0.8, 0.6), (0.7, 0.22, 0.3, 0.55, 0.6), (-0.4, 0.2, 0.6, 0.5, 0.6)], seed=6), 'Heather clump (moor)'),
    'tree_pine_snowy': (pine_snowy(), 'Snow-laden pine on a snow drift (highland)'),
    'jetty_section': (jetty(), '4 m of plank jetty along Z, 2 m wide, deck at y = 1.0, posts reach 1.5 m below the origin (coast)'),
    'fish_rack': (fish_rack(), 'Fish drying rack (coast)'),
    'driftwood': (lumps('planks', [], extra=lambda m, rs: (limb(m, [(-1.4, 0.2, 0), (-0.4, 0.3, 0.2), (0.8, 0.22, 0.0), (1.6, 0.35, -0.3)], [0.2, 0.17, 0.13, 0.03], 'planks', n=5), limb(m, [(0.2, 0.3, 0.1), (0.6, 0.8, 0.6)], [0.09, 0.02], 'planks', n=4))), 'Bleached driftwood log (coast)'),
    'tool_sword': (gear('sword'), 'Sword; origin at the grip, blade along +Z'),
    'tool_maul': (gear('maul'), 'Two-handed maul; origin at the grip, head towards +Z'),
    'tool_saw': (gear('saw'), 'Hand saw; origin at the grip, blade along +Z'),
    'shield_round': (gear('shield'), 'Round shield, 1 m; origin at the grip behind the centre, face towards +X'),
    'troll_rock': (lumps('cliff', [(0, 0, 0, 0.5, 0.8)], seed=7), 'Rock for a troll to throw, about 1 m across, origin at its centre'),
    'field_wheat': (patch('wheat', 'thatch', 0.85), 'Standing wheat, 4 x 4 m (two cells square), 0.85 m high; remove it when harvested to show the ploughed ground'),
    'field_cabbage': (patch('cabbage', 'soil', 0.14), 'Vegetable plot, 4 x 4 m, cabbages and turnips in rows'),
    'haystack': (lumps('thatch', [(0, 0.9, 0, 1.6, 0.85), (0.1, 2.0, 0, 1.05, 0.9), (0.15, 2.8, 0, 0.5, 0.9)], seed=8), 'Haystack, about 3 m'),
    'sheaf_stook': (lumps('thatch', [], extra=lambda m, rs: [limb(m, [(0.35 * math.cos(a), 0, 0.35 * math.sin(a)), (0.1 * math.cos(a), 0.8, 0.1 * math.sin(a)), (0.25 * math.cos(a + 0.5), 1.25, 0.25 * math.sin(a + 0.5))], [0.16, 0.1, 0.2], 'thatch', n=5) for a in (0, 1.57, 3.14, 4.71)]), 'Stook of four wheat sheaves'),
    'beehive_skep': (lumps('thatch', [(0, 0.55, 0, 0.36, 0.95), (0, 0.8, 0, 0.26, 0.9)], seed=3, extra=lambda m, rs: m.box((-0.4, 0, -0.4), (0.4, 0.3, 0.4), 'planks')), 'Straw beehive on a stand'),
    'scarecrow': (scarecrow(), 'Scarecrow, 2.9 m'),
    'plough': (plough(), 'Wheeled plough, beam towards +Z for the ox'),
    'trough': (trough(), 'Water trough, 2 m'),
    'reed_clump': (reeds(), 'Clump of reeds on a marsh tussock, about 2 m high'),
    'marsh_hummock': (lumps('marsh', [(0, 0.0, 0, 2.2, 0.28), (1.6, 0.0, 0.8, 1.3, 0.25)], seed=12), 'Low mossy hummock, dry footing in the marsh'),
    'boardwalk_section': (boardwalk(), '4 m of plank walk along Z over wet ground, 1.4 m wide, deck at y = 0.35'),
    'toadstool_giant': (toadstool(True), 'Giant toadstools, the tallest about 3.5 m (the mood frame fairy ring)'),
    'toadstool_cluster': (toadstool(False), 'Small toadstools, knee high'),
    'marsh_lantern': (marsh_lantern(), 'Crooked post with a hanging lantern that glows (window material)'),
    'gibbet_cage': (gibbet(), 'Roadside gibbet with an empty iron cage, 4.2 m'),
    **{k: (trade(k), d) for k, d in TRADE.items()},
    'tree_stump': (stump(), 'Stump left after felling'),
    'rock_outcrop': (rock(False), 'Rock outcrop to quarry'),
    'rock_outcrop_worked': (rock(True), 'Worked-out outcrop: rubble'),
    'log_pile': (log_pile(), 'Pile of six 2 m logs'),
    'stone_pile': (stone_pile(), 'Pile of cut stone blocks'),
    'sawhorse': (sawhorse(), 'Carpenter\'s sawhorse with a log on it'),
    'workbench': (workbench(), 'Carpenter\'s workbench with a vise'),
    'mason_bench': (mason_bench(), 'Mason\'s bench with blocks being dressed'),
    'anvil': (anvil(), 'Anvil on a stump (smithing)'),
    'forge': (forge(), 'Stone forge; the coals use the glowing window material'),
    'loom': (loom(), 'Weaver\'s loom (textiles)'),
    'herb_rack': (herb_rack(), 'Drying rack with herbs (medical)'),
    'notice_board': (notice_board(), 'Notice board with pinned notices (information, communication)'),
    'market_scales': (scales(), 'Standing scales (trade)'),
    'wagon_covered': (wagon(), 'Four-wheeled covered wagon, shafts towards +Z (transportation)'),
    'boat_rowing': (boat(), 'Rowing boat, about 4 m, bow towards +Z'),
    'tool_axe': (tool('axe'), 'Axe; origin at the grip, handle along +Z'),
    'tool_pickaxe': (tool('pickaxe'), 'Pickaxe; origin at the grip, handle along +Z'),
    'tool_hammer': (tool('hammer'), 'Hammer; origin at the grip, handle along +Z'),
}


# ---- crowded market lane set: black timber with cream arched panels, painted shopfronts, jetties, bays, walkways ----
LANE_COLOURS = ('teal', 'red', 'bluegrey')

def _black(m):  # the oak frame that wall_hole adds becomes black oak
    if 'planks' in m.prims: m.prims['blackoak'] = m.prims.pop('planks')
    return m

def lane_wall(kind):  # 'plain', 'window' or 'door': cream plaster in a black oak frame, the upper panels arched. Same size and placing as wall_timber
    m = Mesh(); B = 'blackoak'; f = T + 0.06
    if kind == 'plain': m.box((-W, 0, -T), (W, H, T), 'plaster')
    elif kind == 'window': m = _black(wall_hole('plaster', -0.45, 0.45, 0.95, 2.35, True))
    else: m = _black(wall_hole('plaster', -0.5, 0.5, 0, 2.1, False))
    for x0, x1 in ((-W, -0.86), (0.86, W)): m.box((x0, 0, -T - 0.03), (x1, H, f), B)
    m.box((-W, 0, -T - 0.03), ((-0.5 if kind == 'door' else W), 0.16, f), B)
    if kind == 'door': m.box((0.5, 0, -T - 0.03), (W, 0.16, f), B)
    m.box((-W, 2.84, -T - 0.03), (W, H, f), B)
    spans = ((-0.86, -0.07), (0.07, 0.86)) if kind == 'plain' else ((-0.86, -0.56), (0.56, 0.86))
    if kind == 'plain': m.box((-0.07, 0, T), (0.07, H, f), B)
    for x0, x1 in spans:
        m.box((x0, 1.42, T), (x1, 1.56, f), B)
        if kind == 'plain':   # arched heads: the dark frame closes in round the top of each cream panel, above and below the rail
            r = (x1 - x0) / 2; cx = (x0 + x1) / 2
            for top, squash in ((2.84, 1.0), (1.42, 0.7)):
                for k in range(8):
                    a0, a1 = math.pi * k / 8, math.pi * (k + 1) / 8; p0 = (cx - r * math.cos(a0), top - r * squash * 0.98 + r * squash * 0.86 * math.sin(a0)); p1 = (cx - r * math.cos(a1), top - r * squash * 0.98 + r * squash * 0.86 * math.sin(a1))
                    m.poly([(p0[0], p0[1], f - 0.01), (p1[0], p1[1], f - 0.01), (p1[0], top, f - 0.01), (p0[0], top, f - 0.01)], B, (cx, top, -9)); m.poly([(p0[0], p0[1], f - 0.01), (p1[0], p1[1], f - 0.01), (p1[0], p1[1], T), (p0[0], p0[1], T)], B, (cx, top + 9, 0))
    return m

def jetty(colour):  # overhanging floor edge on carved brackets with a painted band: put it where beam_oak goes (storey line, y = 0 is the floor above), sticks out 0.56 m on +Z
    m = Mesh(); B = 'blackoak'
    m.box((-W, -0.2, T), (W, 0.16, T + 0.5), B); m.box((-W, -0.08, T + 0.5), (W, 0.13, T + 0.56), colour); m.box((-W, -0.3, T), (W, -0.2, T + 0.38), B)
    for x in (-0.78, 0.78):
        m.box((x - 0.08, -0.85, T), (x + 0.08, -0.3, T + 0.16), B); m.box((x - 0.08, -0.55, T + 0.16), (x + 0.08, -0.3, T + 0.31), B); m.box((x - 0.08, -0.4, T + 0.31), (x + 0.08, -0.3, T + 0.44), B)
        m.box((x - 0.1, -0.92, T), (x + 0.1, -0.85, T + 0.2), colour)
    return m

def bay(colour):  # upper wall with a three-sided bay window on brackets under a lead roof; sticks out 0.55 m on +Z
    m = _black(wall_hole('plaster', -0.6, 0.6, 0.9, 2.4, False)); B = 'blackoak'; f = T + 0.06
    for x0, x1 in ((-W, -0.88), (0.88, W)): m.box((x0, 0, -T - 0.03), (x1, H, f), B)
    m.box((-W, 0, T), (W, 0.16, f), B); m.box((-W, 2.86, T), (W, H, f), B)
    pts = [(-0.86, T), (-0.5, T + 0.55), (0.5, T + 0.55), (0.86, T)]; c = (0, 1.6, T)
    for (xa, za), (xb, zb) in zip(pts, pts[1:]):
        w = math.dist((xa, za), (xb, zb))
        m.poly([(xa, 0.5, za), (xb, 0.5, zb), (xb, 0.95, zb), (xa, 0.95, za)], colour, c)
        m.poly([(xa, 0.95, za), (xb, 0.95, zb), (xb, 2.4, zb), (xa, 2.4, za)], 'window', None, [(0, 2.2), (w * 1.6, 2.2), (w * 1.6, 0), (0, 0)])
        m.poly([(xa, 2.4, za), (xb, 2.4, zb), (xb, 2.5, zb), (xa, 2.5, za)], B, c)
        m.poly([(xa * 1.08, 2.48, za + (0.06 if za > T else 0)), (xb * 1.08, 2.48, zb + (0.06 if zb > T else 0)), (xb * 0.7, 2.86, T), (xa * 0.7, 2.86, T)], 'lead', None)
    m.poly([(p[0], 0.5, p[1]) for p in pts], B, (0, 5, 0)); m.poly([(p[0], 0.95, p[1]) for p in pts], B, (0, -5, 0))
    for x, z in pts[1:3]: m.box((x - 0.05, 0.5, z - 0.05), (x + 0.05, 2.5, z + 0.05), B)
    for x in (-0.45, 0.45): m.box((x - 0.06, 0.05, T), (x + 0.06, 0.5, T + 0.16), B); m.box((x - 0.06, 0.3, T + 0.16), (x + 0.06, 0.5, T + 0.4), B)
    return m

def _fascia(m, colour): m.box((-W, 2.32, T), (W, 2.76, T + 0.46), colour); m.box((-W, 2.76, T), (W, 2.85, T + 0.53), 'blackoak')

def shop_bow(colour):  # ground-floor shopfront: bowed window of small panes over a painted stall riser, painted name board above; sticks out 0.5 m on +Z
    m = _black(wall_hole('plaster', -0.85, 0.85, 0.7, 2.3, False)); xs = [-0.92, -0.5, 0, 0.5, 0.92]
    pts = [(x, T + 0.04 + 0.38 * math.cos(x / 0.92 * math.pi / 2)) for x in xs]; c = (0, 1.2, T)
    for (xa, za), (xb, zb) in zip(pts, pts[1:]):
        w = math.dist((xa, za), (xb, zb))
        m.poly([(xa, 0, za), (xb, 0, zb), (xb, 0.72, zb), (xa, 0.72, za)], colour, c)
        m.poly([(xa, 0.72, za), (xb, 0.72, zb), (xb, 2.32, zb), (xa, 2.32, za)], 'window', None, [(0, 3.2), (w * 2, 3.2), (w * 2, 0), (0, 0)])
        m.poly([(xa, 0.72, za + 0.05), (xb, 0.72, zb + 0.05), (xb, 0.72, T), (xa, 0.72, T)], 'blackoak', (0, -5, 0))
    for x, z in pts: m.box((x - 0.04, 0, z - 0.04), (x + 0.04, 2.32, z + 0.04), colour)
    _fascia(m, colour); return m

def shop_door(colour):  # doorway to go with the bowed shopfront: painted posts and the same name board (add door_plank)
    m = _black(wall_hole('plaster', -0.5, 0.5, 0, 2.1, False))
    for x in (-0.7, 0.58): m.box((x, 0, T), (x + 0.12, 2.32, T + 0.14), colour)
    for x0, x1 in ((-W, -0.7), (0.7, W)): m.box((x0, 0, T), (x1, 2.32, T + 0.06), 'blackoak')
    _fascia(m, colour); return m

def canopy_lead():  # small lead hood over a door or window: placed like a wall at about y = 2.3, sticks out 0.75 m on +Z
    m = Mesh()
    m.poly([(-0.85, 0.45, T), (0.85, 0.45, T), (0.75, 0.08, T + 0.75), (-0.75, 0.08, T + 0.75)], 'lead', None)
    for sg in (-1, 1): m.poly([(sg * 0.85, 0.45, T), (sg * 0.75, 0.08, T + 0.75), (sg * 0.8, 0.08, T)], 'lead', None); m.box((sg * 0.6 - 0.03, -0.3, T), (sg * 0.6 + 0.03, 0.2, T + 0.06), 'iron'); m.box((sg * 0.6 - 0.03, 0.08, T), (sg * 0.6 + 0.03, 0.14, T + 0.6), 'iron')
    m.box((-0.78, 0.02, T + 0.7), (0.78, 0.1, T + 0.77), 'blackoak'); return m

def lamp_bracket():  # glowing lantern on an iron arm: placed like a wall at about y = 2.3, hangs 0.5 m out on +Z
    m = Mesh(); m.box((-0.03, 0.34, T), (0.03, 0.4, T + 0.55), 'iron'); m.poly([(-0.02, 0.0, T), (0.02, 0.0, T), (0.02, 0.34, T + 0.3), (-0.02, 0.34, T + 0.3)], 'iron', (9, 0, 0))
    m.box((-0.11, -0.02, T + 0.36), (0.11, 0.26, T + 0.58), 'window'); prism(m, 0, T + 0.47, 0.19, 0.26, 0.4, 'iron', n=4, r1=0.03)
    m.box((-0.13, -0.06, T + 0.34), (0.13, -0.02, T + 0.6), 'iron'); return m

def niche_figure():  # stone niche with a hooded carved figure, set against the +Z face of a wall (placed like that wall, y = 0)
    m = Mesh(); m.box((-0.42, 0.85, T), (0.42, 1.02, T + 0.34), 'stone'); m.box((-0.34, 1.02, T), (0.34, 2.3, T + 0.05), 'dark')
    for sg in (-1, 1): m.box((sg * 0.38 - 0.07, 1.02, T), (sg * 0.38 + 0.07, 2.3, T + 0.26), 'stone')
    m.box((-0.47, 2.3, T), (0.47, 2.5, T + 0.32), 'stone'); m.box((-0.25, 2.5, T), (0.25, 2.64, T + 0.24), 'stone')
    z = T + 0.17; prism(m, 0, z, 0.2, 1.02, 1.72, 'stone', n=6, r1=0.12); prism(m, 0, z, 0.1, 1.72, 1.9, 'stone', n=6, r1=0.09); prism(m, 0, z - 0.02, 0.15, 1.82, 2.1, 'stone', n=6, r1=0.01)
    return m

def walkway_covered():  # covered walk along a wall: slate lean-to on a carved post, 2 m out on +Z; placed like the wall it runs along (y = 0), one post per piece at its middle
    m = Mesh(); r = Mesh(); r.box((-W, 2.42, T), (W, 2.6, 2.15), 'slate'); r.deform(lambda P: np.stack([P[:, 0], P[:, 1] + (2.15 - P[:, 2]) / (2.15 - T) * 0.5, P[:, 2]], 1)); m.add(r)
    m.box((-W, 2.26, 1.72), (W, 2.44, 1.98), 'blackoak'); m.box((-0.1, 0.3, 1.75), (0.1, 2.1, 1.95), 'blackoak')
    m.box((-0.16, 0, 1.69), (0.16, 0.3, 2.01), 'stone'); m.box((-0.15, 2.1, 1.7), (0.15, 2.26, 2.0), 'blackoak'); m.box((-0.13, 1.0, 1.72), (0.13, 1.14, 1.98), 'blackoak')
    for sg in (-1, 1): m.poly([(sg * 0.1, 1.9, 1.85), (sg * 0.55, 2.26, 1.85), (sg * 0.1, 2.26, 1.85)], 'blackoak', None)
    return m

def walkway_raised():  # raised plank walk with a rail, on a post: put it at an upper storey line like balcony_plank (y = 0 is the deck), 1.5 m out on +Z; reach it by stairs_outside or a door
    m = Mesh(); d = 1.5; B = 'blackoak'
    m.box((-W, -0.14, T), (W, 0, T + d), 'planks'); m.box((-W, -0.3, T + d - 0.2), (W, -0.14, T + d - 0.04), B)
    m.box((-W, 0.94, T + d - 0.13), (W, 1.05, T + d - 0.01), B); m.box((-W, 0.45, T + d - 0.1), (W, 0.52, T + d - 0.04), B)
    for k in range(6): x = -W + (k + 0.5) * CELL / 6; m.box((x - 0.03, 0, T + d - 0.1), (x + 0.03, 0.94, T + d - 0.04), B)
    m.box((-0.09, -H, T + d - 0.21), (0.09, 1.05, T + d - 0.03), B); m.box((-0.15, -H, T + d - 0.27), (0.15, -H + 0.3, T + d + 0.03), 'stone')
    for sg in (-1, 1): m.poly([(sg * 0.09, -0.75, T + d - 0.12), (sg * 0.6, -0.3, T + d - 0.12), (sg * 0.09, -0.3, T + d - 0.12)], B, None)
    m.box((-0.07, -0.3, T), (0.07, -0.14, T + d - 0.2), B); return m

def lane_arch():  # stone arch across a 4 m lane with greenery growing over it: spans local X from -2.35 to 2.35, 0.6 m thick, clear height 2.6 m at the sides and 3.8 m in the middle
    m = Mesh(); n = 10; zi, zo = -0.3, 0.3
    for sg in (-1, 1): m.box((min(sg * 2.0, sg * 2.35), 0, zi), (max(sg * 2.0, sg * 2.35), 2.6, zo), 'stone')
    def pt(k, r): a = math.pi * k / n; return (-r * math.cos(a), 2.6 + (1.2 if r < 2.1 else 1.6) * math.sin(a))
    for k in range(n):
        a0, a1, b0, b1 = pt(k, 2.0), pt(k + 1, 2.0), pt(k, 2.35), pt(k + 1, 2.35); c = ((a0[0] + b1[0]) / 2, (a0[1] + b1[1]) / 2, 0)
        for z in (zi, zo): m.poly([(a0[0], a0[1], z), (a1[0], a1[1], z), (b1[0], b1[1], z), (b0[0], b0[1], z)], 'stone', c)
        m.poly([(a0[0], a0[1], zi), (a1[0], a1[1], zi), (a1[0], a1[1], zo), (a0[0], a0[1], zo)], 'stone', c); m.poly([(b0[0], b0[1], zi), (b1[0], b1[1], zi), (b1[0], b1[1], zo), (b0[0], b0[1], zo)], 'stone', c)
        if k in (1, 2, 4, 5, 6, 8):
            x, y = b0; q = 0.25 + 0.1 * (k % 3); m.box((x - 0.35, y - 0.1, -0.3 - q), (x + 0.4, y + 0.3 + q * 0.5, 0.3 + q * 0.6), 'foliage')
            if k % 2 == 0: m.box((x - 0.12, y - 0.9 - q, 0.3), (x + 0.12, y, 0.42 + q * 0.4), 'foliage')
    return m

def paving():  # one cell of wet flagstones, top a little above the ground
    m = Mesh(); m.box((-W, -0.06, -W), (W, 0.03, W), 'flag'); return m

PIECES.update({
    'wall_blacktimber': (lane_wall('plain'), 'Black oak frame with cream arched plaster panels; same size and placing as wall_timber'),
    'wall_blacktimber_window': (lane_wall('window'), 'Black oak and cream plaster wall with a tall leaded window'),
    'wall_blacktimber_door': (lane_wall('door'), 'Black oak and cream plaster wall with a doorway (add door_plank)'),
    'canopy_lead': (canopy_lead(), 'Small lead hood over a door or window; placed like a wall at about y = 2.3, sticks out 0.75 m on +Z'),
    'lamp_bracket': (lamp_bracket(), 'Glowing lantern on an iron wall bracket; placed like a wall at about y = 2.3, hangs 0.5 m out on +Z'),
    'niche_figure': (niche_figure(), 'Stone niche with a hooded carved figure against the +Z face of a wall; placed like that wall at y = 0'),
    'walkway_covered_slate': (walkway_covered(), 'Covered walk along a wall: slate lean-to 2 m out on +Z on a carved post; placed like the wall at y = 0, people walk under it'),
    'walkway_raised_plank': (walkway_raised(), 'Raised plank walk with a rail on a post, 1.5 m out on +Z; placed at an upper storey line like balcony_plank, pieces join end to end'),
    'paving_flagstone': (paving(), 'One 2 m cell of wet flagstones for lanes and under covered walks; origin at the cell centre on the ground'),
    **{f'jetty_carved_{c}': (jetty(c), f'Overhanging floor edge on carved brackets with a {c} painted band; goes where beam_oak goes at a storey line, sticks out 0.56 m on +Z') for c in LANE_COLOURS},
    **{f'wall_blacktimber_bay_{c}': (bay(c), f'Black oak wall with a three-sided bay window on brackets under a lead roof, {c} panel below; sticks out 0.55 m on +Z, upper storeys') for c in LANE_COLOURS},
    **{f'wall_shopfront_bow_{c}': (shop_bow(c), f'Ground-floor shopfront: bowed window of small panes, {c} paint, name board above; sticks out 0.5 m on +Z') for c in LANE_COLOURS},
    **{f'wall_shop_door_{c}': (shop_door(c), f'Shop doorway with {c} painted posts and name board to match wall_shopfront_bow_{c} (add door_plank)') for c in LANE_COLOURS},
})
PROPS.update({'lane_arch_planted': (lane_arch(), 'Stone arch over a 4 m lane with greenery on it; spans local X, piers at x = 2.0 to 2.35 either side, 3.8 m clear in the middle')})



SIGNS = ('boot', 'loaf', 'cup', 'key', 'shears', 'hammer', 'book', 'fish')
def trade_sign(kind):   # like hanging_sign: board on an iron bracket, canted so the emblem reads from above
    m = Mesh(); m.box((-0.04, 0.75, T), (0.04, 0.83, T + 1.45), 'iron'); m.poly([(-0.03, 0.05, T), (0.03, 0.05, T), (0.03, 0.76, T + 0.7), (-0.03, 0.76, T + 0.7)], 'iron', (9, 0, 0))
    b = Mesh(); b.box((-0.05, -0.95, -0.5), (0.05, 0.0, 0.5), 'blackoak'); b.box((-0.065, -0.88, -0.43), (0.065, -0.07, 0.43), SIGN_PAINT[SIGNS.index(kind) % 3])
    E = dict(boot=[(-.2, -.75, .0, -.2), (-.2, -.75, .25, -.58)], loaf=[(-.3, -.62, .3, -.36), (-.2, -.36, .2, -.28)], cup=[(-.2, -.72, .12, -.24), (.12, -.6, .25, -.54), (.2, -.54, .25, -.4), (.12, -.4, .25, -.34)], key=[(-.32, -.5, .1, -.42), (.1, -.6, .32, -.32), (-.3, -.62, -.22, -.5), (-.16, -.6, -.08, -.5)],
             shears=[(-.05, -.5, .05, -.15), (-.18, -.8, -.08, -.42), (.08, -.8, .18, -.42), (-.18, -.5, .18, -.42)], hammer=[(-.04, -.8, .04, -.3), (-.22, -.34, .22, -.16)], book=[(-.28, -.68, -.02, -.26), (.02, -.68, .28, -.26)], fish=[(-.2, -.58, .24, -.34), (-.34, -.66, -.22, -.26)])[kind]
    for z0, y0, z1, y1 in E: b.box((-0.09, y0, z0), (0.09, y1, z1), 'bone')
    c, sn = math.cos(math.radians(25)), math.sin(math.radians(25)); b.deform(lambda P: np.stack([P[:, 0] * c - P[:, 1] * sn, P[:, 0] * sn + P[:, 1] * c, P[:, 2]], 1)); m.add(b, 0, (0, 0.72, T + 0.9)); return m
SIGN_PAINT = ('teal', 'red', 'bluegrey')

def goods(kind):   # what stands outside a lane shop
    m = Mesh(); P = 'planks'
    def tilt(x, mat, balls):   # crate propped up to show what is in it
        c = Mesh(); c.box((-0.32, 0, -0.24), (0.32, 0.2, 0.24), P); rs = np.random.default_rng(int(abs(x) * 10) + 2)
        for i in range(12): c.add(balls(rs), 0, (-0.24 + 0.16 * (i % 4), 0.2, -0.15 + 0.15 * (i // 4)))
        a = math.radians(24); c.deform(lambda Q: np.stack([Q[:, 0], Q[:, 1] * math.cos(a) - Q[:, 2] * math.sin(a), Q[:, 1] * math.sin(a) + Q[:, 2] * math.cos(a)], 1)); m.add(c, 0, (x, 0.52, 0))
    def ball(mat, r=0.075): q = Mesh(); prism(q, 0, 0, r * 0.7, -0.02, r * 0.7, mat, n=6, r1=r); prism(q, 0, 0, r, r * 0.7, r * 1.5, mat, n=6, r1=r * 0.5); return q
    if kind == 'goods_fruit':
        for x, mat in ((-0.68, 'red'), (0, 'wheat'), (0.68, 'cabbage')): tilt(x, mat, lambda rs, mat=mat: ball(mat))
        m.box((-1.0, 0.34, -0.3), (1.0, 0.4, 0.28), P); [m.box((x - 0.04, 0, z - 0.04), (x + 0.04, 0.36, z + 0.04), P) for x in (-0.9, 0.9) for z in (-0.24, 0.22)]
    if kind == 'goods_cloth':
        m.box((-0.95, 0, -0.35), (0.95, 0.55, 0.3), P)
        for i, mat in enumerate(('teal', 'red', 'awning_green', 'bluegrey', 'linen', 'awning_red')): limb(m, [(-0.75 + 0.3 * i, 0.65, -0.32), (-0.75 + 0.3 * i, 0.65, 0.34)], [0.12, 0.12], mat, n=7)
        for i, mat in enumerate(('red', 'linen', 'teal')): limb(m, [(-0.5 + 0.35 * i, 0.86, -0.3), (-0.5 + 0.35 * i, 0.86, 0.3)], [0.11, 0.11], mat, n=7)
    if kind == 'goods_pots':
        for x, z, r_ in ((-0.6, 0, 0.24), (-0.1, 0.12, 0.19), (0.35, -0.05, 0.27), (0.75, 0.15, 0.16), (-0.2, -0.3, 0.2)): prism(m, x, z, r_ * 0.6, 0, r_ * 0.9, 'brick', n=8, r1=r_); prism(m, x, z, r_, r_ * 0.9, r_ * 1.8, 'brick', n=8, r1=r_ * 0.55); prism(m, x, z, r_ * 0.7, r_ * 1.8, r_ * 1.95, 'brick', n=8)
    if kind == 'goods_books':
        m.box((-0.75, 0.68, -0.32), (0.75, 0.74, 0.32), P); [m.box((x - 0.04, 0, z - 0.04), (x + 0.04, 0.68, z + 0.04), P) for x in (-0.68, 0.68) for z in (-0.26, 0.26)]
        for i, (x, w, mat) in enumerate(((-0.5, 0.3, 'red'), (-0.12, 0.26, 'teal'), (0.24, 0.3, 'hide'), (0.55, 0.22, 'bluegrey'))):
            for k in range(1 + i % 3): b = Mesh(); b.box((-w / 2, 0, -0.19), (w / 2, 0.07, 0.19), mat); b.box((-w / 2 + 0.02, 0.012, -0.2), (w / 2 + 0.01, 0.058, 0.2), 'linen'); m.add(b, 14 * k - 10, (x, 0.74 + 0.072 * k, 0))
        m.poly([(-0.2, 0.83, -0.05), (0.05, 0.87, -0.05), (0.05, 0.84, 0.28), (-0.2, 0.8, 0.28)], 'linen', None)
    if kind == 'goods_cages':
        for x, y, h_ in ((-0.4, 0, 0.6), (0.3, 0, 0.75), (-0.35, 0.62, 0.45)):
            m.box((x - 0.24, y, -0.24), (x + 0.24, y + 0.05, 0.24), P); m.box((x - 0.24, y + h_ - 0.04, -0.24), (x + 0.24, y + h_, 0.24), P)
            for k in range(5): a = -0.22 + 0.11 * k; [m.box((x + px - 0.01, y, pz - 0.01), (x + px + 0.01, y + h_, pz + 0.01), 'iron') for px, pz in ((a, 0.22), (a, -0.22), (0.22, a), (-0.22, a))]
            blob(m, (x, y + 0.16, 0), 0.12, 'dark', np.random.default_rng(2), 0.9, n=6, bands=3)
    if kind == 'steps_stone': [m.box((-W, 0, -0.45 + 0.3 * k), (W, 0.54 - 0.18 * k, -0.15 + 0.3 * k), 'flag') for k in range(3)]
    if kind == 'railing_iron':
        m.box((-W, 0.95, -0.03), (W, 1.0, 0.03), 'iron'); m.box((-W, 0.12, -0.02), (W, 0.16, 0.02), 'iron')
        for k in range(9): x = -W + 0.125 + 0.21875 * k; m.box((x - 0.015, 0, -0.015), (x + 0.015, 1.0, 0.015), 'iron'); (k % 2 == 0) and m.add(_scroll(), 0, (x, 0.58, 0))
    return m
def _scroll(): q = Mesh(); limb(q, [(0.1 * math.cos(a), 0.14 * math.sin(a), 0) for a in np.linspace(0.4, 5.9, 7)], [0.012] * 7, 'iron', n=3); return q

def _swap(m, **to):
    q = Mesh().add(m)
    for a, b in to.items():
        if a in q.prims: d = q.prims.pop(a); e = q._p(b); n_ = len(e['pos']); e['pos'] += d['pos']; e['nrm'] += d['nrm']; e['uv'] += d['uv']; e['idx'] += [i + n_ for i in d['idx']]
    return q
def gable_black():   # cream gable with black rafters, posts and a collar, low at -X and high at +X like gable_timber
    m = _swap(gable('timber'), timber='plaster', planks='blackoak'); f = T + 0.05
    for x in (-0.35, 0.3, 0.9): h_ = (x + 1) / 2 * ROOF_RISE; m.box((x - 0.07, 0, T), (x + 0.07, h_ - 0.05, f), 'blackoak')
    m.box((-0.15, 1.05, T), (1, 1.19, f), 'blackoak'); m.box((-1, 0, T), (1, 0.14, f), 'blackoak'); m.poly([(-1, 0, f), (-0.8, 0, f), (1, ROOF_RISE - 0.26, f), (1, ROOF_RISE, f)], 'blackoak', (0, 1, -9)); return m
BLACK = {'post_oak': 'post_black_oak', 'beam_oak': 'beam_black_oak', 'gable_timber': 'gable_blacktimber', 'gable_timber_block': 'gable_blacktimber_block', 'roof_ridge': 'roof_ridge_black', 'brace_oak_knee': 'brace_black_knee'}
PIECES.update({
    'post_black_oak': (_swap(post(), planks='blackoak'), 'post_oak in black oak, for the blacktimber walls'), 'beam_black_oak': (_swap(beam(), planks='blackoak'), 'beam_oak in black oak'),
    'gable_blacktimber': (gable_black(), 'gable_timber in cream plaster and black oak'), 'gable_blacktimber_block': (_swap(wall_block(), timber='plaster', planks='blackoak'), 'gable_timber_block in cream plaster'),
    'roof_ridge_black': (_swap(ridge(), planks='blackoak'), 'roof_ridge in black oak'), 'brace_black_knee': (_swap(knee_brace(), planks='blackoak'), 'brace_oak_knee in black oak'),
    'roof_lead_spire': (spire('lead'), 'Pointed lead roof over one cell, like roof_slate_spire'),
    **{f'sign_{k}': (trade_sign(k), f'Hanging shop sign with a {k}; placed like hanging_sign') for k in SIGNS},
    'steps_stone': (goods('steps_stone'), 'Three stone steps, 2 m wide, up 0.54 m towards -Z; origin on the ground at the middle'), 'railing_iron': (goods('railing_iron'), 'Two metres of wrought iron railing on a cell edge'),
})
PROPS.update({'goods_fruit': (goods('goods_fruit'), 'Apples, onions and cabbages in tilted crates, faces +Z'), 'goods_cloth': (goods('goods_cloth'), 'Bolts of cloth on a chest'), 'goods_pots': (goods('goods_pots'), 'Clay pots on the ground'), 'goods_books': (goods('goods_books'), 'Table of old books'), 'goods_cages': (goods('goods_cages'), 'Caged birds, stacked')})

# ---- everyday life, coaches, farming and the law (27 Dec) ----
def _flames(m, r=0.3, h=0.75, y=0.08, n=6):
    for k in range(n):
        a = 2.4 * k; d = r * (0.15 + 0.75 * ((k * 0.37) % 1)); x, z = d * math.cos(a), d * math.sin(a); t = h * (1.0 - 0.55 * d / max(r, 0.01))
        limb(m, [(x, y, z), (x * 0.9 + 0.03, y + t * 0.4, z * 0.9), (x * 0.45 - 0.03 * (-1) ** k, y + t, z * 0.45)], [0.09 + r * 0.12, 0.08 + r * 0.1, 0.004], 'flame', n=5)

def _pot(m, x, y, z, r=0.2):   # iron pot standing with its base at y, stew at the brim
    prism(m, x, z, r * 0.75, y, y + r * 0.5, 'iron', n=8, r1=r); prism(m, x, z, r, y + r * 0.5, y + r * 1.25, 'iron', n=8, r1=r * 0.88)
    prism(m, x, z, r * 0.76, y + r * 1.24, y + r * 1.29, 'dung', n=8)

def _sack(m, x, y, z, s=1.0): prism(m, x, z, 0.24 * s, y, y + 0.3 * s, 'linen', n=7, r1=0.27 * s); prism(m, x, z, 0.27 * s, y + 0.3 * s, y + 0.55 * s, 'linen', n=7, r1=0.08 * s); prism(m, x, z, 0.09 * s, y + 0.55 * s, y + 0.66 * s, 'linen', n=6, r1=0.13 * s)

def _parcel(m, x, y, z, w, h, d, mat='hide'):   # wrapped and corded
    m.box((x - w / 2, y, z - d / 2), (x + w / 2, y + h, z + d / 2), mat); e = 0.012
    m.box((x - w / 2 - e, y - 0.0, z - 0.02), (x + w / 2 + e, y + h + e, z + 0.02), 'linen'); m.box((x - 0.02, y, z - d / 2 - e), (x + 0.02, y + h + e, z + d / 2 + e), 'linen')

def life(kind):
    m = Mesh(); P = 'planks'
    # coaches
    if kind == 'coach_open':   # open wagon with benches: bed at y = 1.0, bench tops at 1.45, shafts towards +Z, boarding step at the back
        for x, z, r in ((-1.12, -1.35, 0.78), (1.12, -1.35, 0.78), (-1.05, 1.45, 0.62), (1.05, 1.45, 0.62)): wheel(m, x, r, z, r, 0.08)
        m.box((-1.1, 0.7, -1.42), (1.1, 0.84, -1.28), 'iron'); m.box((-1.0, 0.55, 1.38), (1.0, 0.69, 1.52), 'iron')
        for x in (-0.55, 0.43): m.box((x, 0.78, -2.1), (x + 0.12, 0.9, 2.2), P)
        m.box((-0.95, 0.9, -2.1), (0.95, 1.0, 2.2), P)
        for sg in (-1, 1):
            a, b = sorted((sg * 0.95, sg * 0.87)); m.box((a, 1.0, -2.1), (b, 1.28, 1.35), 'teal'); m.box((a, 1.52, -2.1), (b, 1.62, 1.35), P)
            for z in (-2.05, -0.95, 0.15, 1.25): m.box((a, 1.28, z - 0.05), (b, 1.52, z + 0.05), P)
        m.box((-0.95, 1.0, 1.27), (0.95, 1.62, 1.35), 'teal')
        for z in (-1.6, -0.5, 0.6): m.box((-0.87, 1.38, z - 0.2), (0.87, 1.45, z + 0.2), P); [m.box((x - 0.05, 1.0, z - 0.14), (x + 0.05, 1.38, z + 0.14), P) for x in (-0.6, 0.6)]
        m.box((-0.85, 1.45, 1.5), (0.85, 1.52, 1.95), P); [m.box((x - 0.05, 1.0, 1.55), (x + 0.05, 1.45, 1.9), P) for x in (-0.7, 0.7)]   # driver's bench
        m.poly([(-0.9, 1.0, 2.2), (0.9, 1.0, 2.2), (0.9, 1.3, 2.5), (-0.9, 1.3, 2.5)], P, (0, 5, 0)); m.poly([(-0.9, 1.0, 2.19), (0.9, 1.0, 2.19), (0.9, 1.3, 2.49), (-0.9, 1.3, 2.49)], P, (0, -5, 5))
        m.box((-0.45, 0.45, -2.45), (0.45, 0.52, -2.1), P); [m.box((x - 0.03, 0.45, -2.16), (x + 0.03, 0.95, -2.1), 'iron') for x in (-0.4, 0.4)]
        for x in (-0.55, 0.47): m.box((x, 0.82, 2.1), (x + 0.08, 0.9, 4.3), P)
        m.box((0.9, 1.62, 1.28), (0.95, 2.3, 1.33), 'iron'); m.box((0.82, 2.05, 1.35), (1.02, 2.3, 1.55), 'window'); prism(m, 0.92, 1.45, 0.17, 2.3, 2.42, 'iron', n=4, r1=0.03)
    if kind == 'coach_load_goods':   # sits in coach_open with the same origin and turn: goods over the two rear benches, roped under a hide
        for x, z, w in ((-0.45, -1.65, 0.7), (0.4, -1.6, 0.75), (-0.4, -0.75, 0.75)): m.box((x - w / 2, 1.46, z - w / 2), (x + w / 2, 1.46 + w * 0.85, z + w / 2), P)
        for x, z in ((0.3, -0.85), (0.65, -0.6)): _sack(m, x, 1.46, z, 1.0)
        _parcel(m, 0.35, 2.1, -1.6, 0.5, 0.28, 0.4); prism(m, -0.45, -1.65, 0.22, 2.06, 2.4, 'awning_red', n=8)
        for z in (-1.75, -0.7): limb(m, [(-0.92, 1.55, z), (-0.6, 2.2, z), (0.5, 2.25, z), (0.92, 1.55, z)], [0.025] * 4, 'hide', n=4)
    if kind == 'parcel_wrapped': _parcel(m, 0, 0, 0, 0.42, 0.24, 0.3)
    if kind == 'parcel_stack': _parcel(m, 0, 0, 0, 0.6, 0.32, 0.45); _parcel(m, 0.05, 0.33, -0.02, 0.42, 0.24, 0.32, 'linen'); _parcel(m, -0.5, 0, 0.1, 0.3, 0.22, 0.3, 'awning_green'); _parcel(m, 0.0, 0.58, 0.0, 0.24, 0.12, 0.2)
    if kind == 'letter_sealed': m.box((-0.13, 0, -0.09), (0.13, 0.015, 0.09), 'linen'); m.poly([(-0.13, 0.018, -0.09), (0.13, 0.018, -0.09), (0, 0.02, 0.02)], 'plaster', (0, -1, 0)); prism(m, 0, 0.015, 0.032, 0.015, 0.032, 'red', n=7)
    if kind == 'mail_satchel': m.box((-0.24, 0, -0.1), (0.24, 0.34, 0.1), 'hide'); m.box((-0.25, 0.16, 0.1), (0.25, 0.36, 0.13), 'hide'); m.box((-0.03, 0.12, 0.13), (0.03, 0.2, 0.15), 'iron'); [m.box((x, 0.3, -0.03), (x + 0.12, 0.44, 0.0), 'linen') for x in (-0.2, 0.02)]; limb(m, [(-0.23, 0.3, 0), (-0.1, 0.75, 0), (0.1, 0.75, 0), (0.23, 0.3, 0)], [0.02] * 4, 'hide', n=4)
    if kind == 'trunk_travel':
        m.box((-0.45, 0, -0.27), (0.45, 0.36, 0.27), 'hide'); m.box((-0.47, 0.36, -0.29), (0.47, 0.5, 0.29), P); [m.box((x - 0.03, 0, -0.3), (x + 0.03, 0.52, 0.3), 'iron') for x in (-0.3, 0.3)]; m.box((-0.05, 0.28, 0.27), (0.05, 0.42, 0.31), 'iron')
    if kind == 'coach_stop':   # post with a painted wheel, a bench and a lantern: where a coach waits
        m.box((-0.08, 0, -0.08), (0.08, 2.9, 0.08), 'blackoak'); w = Mesh(); wheel(w, 0, 0, 0, 0.42, 0.05); m.add(w, 90, (0, 2.45, 0.14))
        m.box((-0.55, 2.86, -0.06), (0.55, 2.96, 0.1), 'teal'); m.box((0.42, 2.45, -0.05), (0.62, 2.7, 0.15), 'window'); m.box((0.5, 2.7, 0.03), (0.54, 2.86, 0.07), 'iron')
        m.box((-1.0, 0.39, 0.25), (1.0, 0.45, 0.62), P); [m.box((x - 0.05, 0, 0.3), (x + 0.05, 0.39, 0.57), P) for x in (-0.8, 0.8)]
    # fires and food
    if kind in ('fire_open', 'fire_embers', 'fire_cooking'):
        for k in range(9): a = 2 * math.pi * k / 9; q = 0.12 + 0.04 * (k % 3); m.box((0.62 * math.cos(a) - q, 0, 0.62 * math.sin(a) - q), (0.62 * math.cos(a) + q, 0.13 + 0.05 * (k % 2), 0.62 * math.sin(a) + q), 'rock')
        prism(m, 0, 0, 0.5, 0, 0.04, 'dark', n=9)
        for k in range(4): lg = Mesh(); limb(lg, [(-0.46, 0.06, 0), (0.05, 0.17, 0.02)], [0.07, 0.06], 'bark' if kind != 'fire_embers' else 'dark', n=6); m.add(lg, 90 * k + 20, (0, 0, 0))
        if kind == 'fire_embers': [m.box((0.12 * math.cos(k * 2.1) - 0.04, 0.05, 0.13 * math.sin(k * 2.1) - 0.04), (0.12 * math.cos(k * 2.1) + 0.04, 0.09, 0.13 * math.sin(k * 2.1) + 0.04), 'flame') for k in range(5)]
        else: _flames(m, 0.3, 0.85 if kind == 'fire_open' else 0.45)
        if kind == 'fire_cooking':
            for k in range(3): a = 2 * math.pi * k / 3 + 0.5; limb(m, [(0.8 * math.cos(a), 0, 0.8 * math.sin(a)), (0, 1.75, 0), (-0.1 * math.cos(a), 1.95, -0.1 * math.sin(a))], [0.045, 0.035, 0.03], 'bark', n=5)
            _pot(m, 0, 0.62, 0, 0.27); m.box((-0.012, 0.95, -0.012), (0.012, 1.72, 0.012), 'iron'); limb(m, [(-0.24, 0.95, 0), (0, 1.15, 0), (0.24, 0.95, 0)], [0.015] * 3, 'iron', n=4); limb(m, [(0.05, 0.85, 0.05), (0.3, 1.3, 0.12)], [0.02, 0.025], P, n=5)
    if kind == 'spit_roast':   # goes over fire_open with the same origin
        for sx in (-0.95, 0.95): limb(m, [(sx, 0, 0), (sx, 0.95, 0), (sx, 1.1, 0.12)], [0.04, 0.035, 0.025], 'bark', n=5); limb(m, [(sx, 0.9, 0), (sx, 1.1, -0.12)], [0.03, 0.02], 'bark', n=5)
        limb(m, [(-1.2, 0.98, 0), (1.2, 0.98, 0)], [0.022, 0.022], 'iron', n=5); limb(m, [(-0.5, 0.98, 0), (-0.3, 0.98, 0), (0.15, 0.96, 0), (0.45, 0.98, 0), (0.58, 0.98, 0)], [0.04, 0.17, 0.2, 0.12, 0.03], 'ham', n=7)
        for x, y in ((-0.25, -1), (0.3, -1), (-0.2, 1), (0.28, 1)): limb(m, [(x, 0.98, y * 0.1), (x + 0.1, 0.84, y * 0.2)], [0.06, 0.03], 'ham', n=5)
        limb(m, [(1.2, 0.98, 0), (1.2, 0.8, 0), (1.32, 0.8, 0)], [0.02] * 3, 'iron', n=4)
    if kind == 'log_seat': limb(m, [(-0.85, 0.23, 0), (0, 0.24, 0.03), (0.85, 0.22, 0)], [0.23, 0.22, 0.24], 'bark', n=8); [prism(m, 0, 0, 0.001, 0, 0.001, 'bark', n=3)]
    if kind == 'log_seat': [m.poly([(sx * 0.85, 0.23 + 0.23 * math.sin(2 * math.pi * k / 8), 0.23 * math.cos(2 * math.pi * k / 8)), (sx * 0.85, 0.23 + 0.23 * math.sin(2 * math.pi * (k + 1) / 8), 0.23 * math.cos(2 * math.pi * (k + 1) / 8)), (sx * 0.85, 0.23, 0)], P, (0, 0.2, 0)) for sx in (-1, 1) for k in range(8)]
    if kind == 'bowl_stew': prism(m, 0, 0, 0.07, 0, 0.09, P, n=8, r1=0.13); prism(m, 0, 0, 0.11, 0.088, 0.095, 'dung', n=8); limb(m, [(0.03, 0.08, 0), (0.17, 0.17, 0.05)], [0.012, 0.016], P, n=4)
    if kind == 'bread_loaf': limb(m, [(-0.17, 0.07, 0), (-0.08, 0.08, 0), (0.08, 0.08, 0), (0.17, 0.07, 0)], [0.02, 0.085, 0.085, 0.02], 'crust', n=7)
    if kind == 'mug_ale': prism(m, 0, 0, 0.065, 0, 0.16, P, n=8, r1=0.06); prism(m, 0, 0, 0.068, 0.04, 0.06, 'iron', n=8); prism(m, 0, 0, 0.052, 0.16, 0.19, 'linen', n=8, r1=0.04); m.box((0.06, 0.03, -0.015), (0.11, 0.13, 0.015), P)
    if kind == 'table_laid':   # food set out on a table: put it at the table's top height
        for x, z in ((-0.55, 0.22), (0.05, -0.2), (0.6, 0.2)): m.add(life('bowl_stew'), 40 * x, (x, 0, z)); m.add(life('mug_ale'), 90 * x, (x + 0.22, 0, z * 0.5))
        m.add(life('bread_loaf'), 25, (-0.15, 0.0, 0.05)); prism(m, 0.32, 0.02, 0.17, 0, 0.03, P, n=9); limb(m, [(0.2, 0.09, 0.02), (0.32, 0.1, 0.02), (0.44, 0.07, 0.02)], [0.03, 0.08, 0.02], 'ham', n=6)
    if kind == 'bucket_water': prism(m, 0, 0, 0.15, 0, 0.3, P, n=9, r1=0.19); [prism(m, 0, 0, 0.17 + 0.02 * i, y, y + 0.03, 'iron', n=9) for i, y in enumerate((0.06, 0.22))]; prism(m, 0, 0, 0.165, 0.295, 0.305, 'water', n=9); limb(m, [(-0.18, 0.28, 0), (0, 0.5, 0), (0.18, 0.28, 0)], [0.012] * 3, 'iron', n=4)
    if kind == 'firewood_stack':
        for r_, n_ in ((0, 6), (1, 5), (2, 4)): [limb(m, [(-0.36, 0.09 + 0.155 * r_, -0.42 + 0.17 * k + 0.08 * r_), (0.34 + 0.05 * (k % 2), 0.09 + 0.155 * r_, -0.42 + 0.17 * k + 0.08 * r_)], [0.085, 0.08], 'bark', n=6) for k in range(n_)]
        [m.box((x - 0.03, 0, z - 0.03), (x + 0.03, 0.65, z + 0.03), P) for x in (-0.25, 0.25) for z in (-0.55, 0.55)]
    if kind == 'washtub': prism(m, 0, 0, 0.42, 0, 0.42, P, n=11, r1=0.5); prism(m, 0, 0, 0.51, 0.3, 0.35, 'iron', n=11, r1=0.51); prism(m, 0, 0, 0.45, 0.415, 0.425, 'water', n=11); m.box((-0.15, 0.2, 0.2), (0.15, 0.85, 0.25), P); limb(m, [(-0.5, 0.42, 0.1), (-0.3, 0.5, 0.0), (-0.1, 0.44, -0.1)], [0.07, 0.09, 0.05], 'linen', n=5)
    # farming
    if kind == 'stall_divider':   # between two beasts: 2 m along Z from the back wall (-Z) out, low at the front
        [m.box((-0.07, 0, z - 0.07), (0.07, h_, z + 0.07), P) for z, h_ in ((-0.93, 1.5), (0.93, 1.15))]
        for y0, y1 in ((0.45, 0.4), (0.85, 0.7), (1.3, 1.0)): m.poly([(0.045, y0, -0.9), (0.045, y1, 0.9), (0.045, y1 + 0.17, 0.9), (0.045, y0 + 0.17, -0.9)], P, (-1, y0, 0)); m.poly([(-0.045, y0, -0.9), (-0.045, y1, 0.9), (-0.045, y1 + 0.17, 0.9), (-0.045, y0 + 0.17, -0.9)], P, (1, y0, 0)); m.poly([(-0.045, y0 + 0.17, -0.9), (0.045, y0 + 0.17, -0.9), (0.045, y1 + 0.17, 0.9), (-0.045, y1 + 0.17, 0.9)], P, (0, -5, 0))
    if kind == 'manger_hay':   # 2 m of feeding trough against a wall behind it (-Z), hay on top
        m.poly([(-0.95, 0.75, 0.3), (0.95, 0.75, 0.3), (0.95, 0.35, 0.1), (-0.95, 0.35, 0.1)], P, (0, 0.6, -0.2)); m.box((-0.95, 0.35, -0.25), (0.95, 0.42, 0.12), P); m.box((-0.95, 0.35, -0.3), (0.95, 0.95, -0.24), P)
        [m.box((x - 0.05, 0, -0.28), (x + 0.05, 0.78, 0.26), P) for x in (-0.9, 0.9)]; lumps_ = [(-0.6, 0.3), (-0.1, 0.36), (0.45, 0.32)]; [limb(m, [(x - 0.38, 0.62, 0), (x, 0.66 + r_ * 0.25, 0.02), (x + 0.38, 0.62, 0)], [0.1, r_ * 0.75, 0.1], 'thatch', n=6) for x, r_ in lumps_]
        for k in range(5): m.poly([(-0.8 + 0.4 * k - 0.03, 0.7, 0.24), (-0.8 + 0.4 * k + 0.03, 0.7, 0.24), (-0.8 + 0.4 * k + 0.03, 1.25, -0.2), (-0.8 + 0.4 * k - 0.03, 1.25, -0.2)], P, (0, 0, -9))
    if kind == 'straw_bedding': m.box((-0.95, 0, -0.95), (0.95, 0.05, 0.95), 'thatch'); [limb(m, [(x - 0.4, 0.03, z), (x, 0.09, z + 0.1), (x + 0.4, 0.03, z - 0.05)], [0.04, 0.12, 0.04], 'thatch', n=5) for x, z in ((-0.4, 0.4), (0.45, -0.1), (-0.3, -0.5))]
    if kind in ('dung_heap', 'dung_heap_small'):
        k_ = 1.0 if kind == 'dung_heap' else 0.5; rs = np.random.default_rng(3)
        prism(m, 0, 0, 1.5 * k_, 0, 0.5 * k_, 'dung', n=9, r1=1.15 * k_); prism(m, 0.05 * k_, 0, 1.15 * k_, 0.5 * k_, 0.95 * k_, 'dung', n=9, r1=0.35 * k_)
        [limb(m, [(r_ * math.cos(a) - 0.15, y, r_ * math.sin(a)), (r_ * math.cos(a) + 0.2, y + 0.05, r_ * math.sin(a) + 0.1)], [0.05, 0.03], 'thatch', n=4) for a, r_, y in ((0.3, 1.0 * k_, 0.55 * k_), (1.7, 0.8 * k_, 0.68 * k_), (3.1, 1.05 * k_, 0.52 * k_), (4.4, 0.7 * k_, 0.74 * k_), (5.4, 1.1 * k_, 0.5 * k_))]
    if kind == 'dung_barrow':   # wheel in front at +Z, handles at the back: push it towards +Z
        wheel(m, 0, 0.26, 0.85, 0.26, 0.06); [limb(m, [(sx * 0.12, 0.28, 0.88), (sx * 0.3, 0.45, 0), (sx * 0.33, 0.72, -1.05)], [0.035] * 3, P, n=5) for sx in (-1, 1)]; [m.box((sx * 0.3 - 0.03, 0, -0.42), (sx * 0.3 + 0.03, 0.5, -0.36), P) for sx in (-1, 1)]
        m.box((-0.32, 0.45, -0.45), (0.32, 0.51, 0.55), P); [m.box((min(sx * 0.32, sx * 0.37), 0.45, -0.45), (max(sx * 0.32, sx * 0.37), 0.75, 0.55), P) for sx in (-1, 1)]; m.box((-0.37, 0.45, 0.55), (0.37, 0.85, 0.6), P); limb(m, [(0, 0.6, -0.42), (0, 0.72, 0), (0, 0.66, 0.5)], [0.1, 0.28, 0.12], 'dung', n=7)
    if kind == 'milk_churn': prism(m, 0, 0, 0.19, 0, 0.5, P, n=9, r1=0.14); [prism(m, 0, 0, r_, y, y + 0.03, 'iron', n=9) for r_, y in ((0.19, 0.08), (0.165, 0.34))]; prism(m, 0, 0, 0.15, 0.5, 0.55, P, n=9); m.box((-0.02, 0.55, -0.02), (0.02, 0.98, 0.02), P)
    if kind == 'milking_stool': prism(m, 0, 0, 0.17, 0.3, 0.36, P, n=8); [limb(m, [(0.1 * math.cos(a), 0.31, 0.1 * math.sin(a)), (0.17 * math.cos(a), 0, 0.17 * math.sin(a))], [0.025, 0.02], P, n=4) for a in (0.4, 2.5, 4.6)]
    if kind == 'sheaf_single': limb(m, [(0, 0, 0), (0, 0.32, 0), (0.02, 0.62, 0), (0.05, 0.95, 0.02)], [0.2, 0.1, 0.17, 0.2], 'wheat', n=7); prism(m, 0, 0, 0.12, 0.29, 0.36, 'thatch', n=7)
    if kind == 'field_stubble': patch_ = Mesh(); m.box((-1, -0.05, -1), (1, 0.02, 1), 'soil'); [m.box((x - 0.05, 0, z - 0.09), (x + 0.05, 0.13, z + 0.09), 'thatch') for x in (-0.75, -0.25, 0.25, 0.75) for z in (-0.8, -0.4, 0.0, 0.4, 0.8)]
    # tools: origin at the grip, handle along +Z, like tool()
    if kind == 'tool_dungfork': m.box((-0.02, -0.02, -0.45), (0.02, 0.02, 0.85), P); m.box((-0.14, -0.02, 0.83), (0.14, 0.02, 0.88), 'iron'); [m.box((x - 0.012, -0.012, 0.88), (x + 0.012, 0.012, 1.2), 'iron') for x in (-0.13, -0.045, 0.045, 0.13)]
    if kind == 'tool_sickle': m.box((-0.022, -0.022, -0.08), (0.022, 0.022, 0.16), P); limb(m, [(0, 0, 0.16), (0, 0.12, 0.34), (0, 0.06, 0.54), (0, -0.14, 0.58), (0, -0.26, 0.5)], [0.02, 0.028, 0.028, 0.02, 0.004], 'iron', n=4)
    if kind == 'tool_scythe': limb(m, [(0, 0.1, -0.65), (0, 0, 0), (0, 0.0, 0.95)], [0.022] * 3, P, n=5); limb(m, [(0, 0, 0.93), (0.25, 0.01, 1.02), (0.55, 0.02, 0.98), (0.82, 0.0, 0.82)], [0.03, 0.04, 0.032, 0.004], 'iron', n=4); m.box((-0.015, 0, 0.18), (0.015, 0.16, 0.21), P)
    if kind == 'tool_flail': m.box((-0.022, -0.022, -0.5), (0.022, 0.022, 0.75), P); m.box((-0.01, -0.03, 0.75), (0.01, 0.03, 0.83), 'hide'); m.box((-0.035, -0.035, 0.83), (0.035, 0.035, 1.35), P)
    # the law and those who break it
    if kind == 'stocks':
        [m.box((x - 0.09, 0, -0.09), (x + 0.09, 1.25, 0.09), 'blackoak') for x in (-0.85, 0.85)]; m.box((-0.85, 0.62, -0.06), (0.85, 0.88, 0.06), P); m.box((-0.85, 0.9, -0.05), (0.85, 1.14, 0.05), P)
        [m.box((x - r_, 0.89 - r_, -0.066), (x + r_, 0.89 + r_, 0.066), 'dark') for x, r_ in ((0, 0.11), (-0.4, 0.06), (0.4, 0.06))]; m.box((0.72, 0.8, 0.05), (0.8, 0.98, 0.1), 'iron'); m.box((-0.6, 0.3, -0.75), (0.6, 0.36, -0.45), P); [m.box((x - 0.04, 0, -0.7), (x + 0.04, 0.3, -0.5), P) for x in (-0.5, 0.5)]
    if kind == 'wanted_board':
        [m.box((x - 0.06, 0, -0.05), (x + 0.06, 1.95, 0.05), 'blackoak') for x in (-0.6, 0.6)]; m.box((-0.72, 0.95, 0.05), (0.72, 1.85, 0.1), P); m.poly([(-0.85, 1.9, 0.3), (0.85, 1.9, 0.3), (0.85, 2.15, -0.08), (-0.85, 2.15, -0.08)], P, (0, -9, 0)); m.poly([(-0.85, 1.89, 0.3), (0.85, 1.89, 0.3), (0.85, 2.14, -0.08), (-0.85, 2.14, -0.08)], P, (0, 9, 0))
        for x, y, w, h_ in ((-0.38, 1.38, 0.17, 0.24), (0.08, 1.45, 0.16, 0.22), (0.46, 1.3, 0.14, 0.2)): m.poly([(x - w, y - h_, 0.112), (x + w, y - h_ + 0.03, 0.112), (x + w - 0.02, y + h_, 0.112), (x - w, y + h_ - 0.02, 0.112)], 'linen', (0, y, -1)); m.box((x - w * 0.45, y - 0.02, 0.113), (x + w * 0.45, y + h_ * 0.6, 0.118), 'dark')
    if kind == 'shackles_wall':   # against a wall's indoor side: put it at the wall line, 1.5 m up is built in, hangs towards +Z
        for x in (-0.3, 0.3): m.box((x - 0.05, 1.5, 0), (x + 0.05, 1.6, 0.05), 'iron'); [m.box((x - 0.018, 1.5 - 0.09 * k - 0.08, 0.03), (x + 0.018, 1.5 - 0.09 * k, 0.05), 'iron') for k in range(6)]; prism(m, x, 0.05, 0.065, 0.86, 0.92, 'iron', n=7)
    if kind == 'straw_pallet': m.box((-0.42, 0, -0.95), (0.42, 0.09, 0.95), 'thatch'); limb(m, [(-0.35, 0.12, -0.75), (0, 0.15, -0.78), (0.35, 0.12, -0.75)], [0.05, 0.1, 0.05], 'linen', n=6); m.box((-0.4, 0.09, -0.25), (0.42, 0.13, 0.75), 'hide')
    if kind == 'shelter_branches':   # robbers' lean-to of branches, 3 m wide, open towards +Z
        [limb(m, [(sx * 1.4, 0, 0.6), (sx * 1.35, 1.75, 0.5)], [0.07, 0.05], 'bark', n=5) for sx in (-1, 1)]; limb(m, [(-1.6, 1.72, 0.5), (0, 1.62, 0.5), (1.6, 1.76, 0.5)], [0.055] * 3, 'bark', n=5)
        for k in range(8): x = -1.45 + k * 0.41; limb(m, [(x, 1.74, 0.75), (x + 0.08, 0.8, -1.5)], [0.05, 0.06], 'bark', n=4)
        [limb(m, [(sx * 1.4, 0, -1.4), (sx * 1.4, 0.8, -1.4)], [0.07, 0.06], 'bark', n=5) for sx in (-1, 1)]
        for y, c in ((0.07, (0, -9, 0)), (0.0, (0, 9, 0))): m.poly([(-1.6, 1.8 + y, 0.85), (1.6, 1.8 + y, 0.85), (1.7, 0.82 + y, -1.65), (-1.65, 0.82 + y, -1.65)], 'foliage', c)
        m.poly([(-1.6, 0.85, -1.6), (1.6, 0.85, -1.6), (1.65, 0, -1.7), (-1.65, 0, -1.7)], 'foliage', None); rs = np.random.default_rng(8); [blob(m, (x, 1.82 - (0.85 - z) * 0.39, z), 0.42, 'foliage', rs, 0.4, n=6, bands=3) for x, z in ((-1.1, 0.4), (0.3, 0.55), (1.2, -0.2), (-0.3, -0.5), (0.8, -1.2), (-1.2, -1.0))]
    if kind == 'lookout_tree':   # platform 3.2 m up a bare trunk with a ladder of pegs on +Z
        limb(m, [(0, 0, 0), (0.12, 2.5, 0), (-0.1, 5.0, 0.1), (0.5, 6.6, 0)], [0.42, 0.3, 0.24, 0.06], 'bark', n=8); limb(m, [(-0.05, 4.6, 0), (-1.2, 6.0, 0.3), (-1.9, 6.4, 0.2)], [0.16, 0.09, 0.03], 'bark', n=6); limb(m, [(0.0, 4.2, 0), (0.9, 5.0, -0.9)], [0.13, 0.03], 'bark', n=6)
        [m.box((-1.1, 3.1, -1.1 + 0.37 * k), (1.1, 3.17, -0.76 + 0.37 * k), P) for k in range(6)]; [limb(m, [(0.1, 2.0, 0), (sx * 0.95, 3.1, sz * 0.95)], [0.06, 0.05], 'bark', n=5) for sx in (-1, 1) for sz in (-1, 1)]
        [m.box((x - 0.04, 3.17, z - 0.04), (x + 0.04, 4.0, z + 0.04), P) for x, z in ((-1.05, -1.05), (1.05, -1.05), (-1.05, 1.05), (1.05, 1.05))]; m.box((-1.1, 3.9, -1.1), (1.1, 3.98, -1.02), P); [m.box((min(sx * 1.02, sx * 1.1), 3.9, -1.1), (max(sx * 1.02, sx * 1.1), 3.98, 1.1), P) for sx in (-1, 1)]
        [m.box((-0.22, 0.4 + 0.42 * k, 0.28), (0.3, 0.46 + 0.42 * k, 0.5), P) for k in range(7)]
    if kind == 'roadblock_logs':   # felled trunk dragged across a road, 5 m along X
        limb(m, [(-2.6, 0.3, 0.1), (-0.5, 0.36, 0), (1.4, 0.32, -0.1), (2.7, 0.24, 0.05)], [0.32, 0.29, 0.24, 0.15], 'bark', n=8)
        for x, a, l in ((-1.6, 1, 0.9), (-0.6, -1, 1.0), (0.4, 1, 1.1), (1.2, -1, 0.9), (1.9, 1, 0.8)): limb(m, [(x, 0.4, 0), (x + 0.3, 0.4 + l * 0.65, a * l * 0.6), (x + 0.6, 0.35 + l, a * l * 0.8)], [0.09, 0.05, 0.008], 'bark', n=5)
        limb(m, [(-2.2, 0.25, 0.75), (1.0, 0.7, -0.5)], [0.15, 0.11], 'bark', n=6)
    if kind == 'stash_hidden':   # stolen goods half covered with cut branches
        m.box((-0.5, 0, -0.35), (0.2, 0.5, 0.35), P); _sack(m, 0.5, 0, 0.1); _parcel(m, -0.15, 0.5, 0, 0.45, 0.22, 0.35); rs = np.random.default_rng(5); [blob(m, c, 0.42, 'foliage', rs, 0.45, n=6, bands=3) for c in ((-0.55, 0.35, -0.3), (0.35, 0.5, -0.35), (-0.4, 0.75, 0.1))]
    if kind == 'tool_cudgel': limb(m, [(0, 0, -0.1), (0, 0, 0.3), (0.02, 0.01, 0.6), (0, 0, 0.72)], [0.025, 0.035, 0.075, 0.04], 'bark', n=6)
    if kind == 'jail_keys': ring = [(0.09 * math.cos(2 * math.pi * k / 8), 0.09 * math.sin(2 * math.pi * k / 8), 0) for k in range(9)]; limb(m, ring, [0.01] * 9, 'iron', n=4); [(m.box((x - 0.01, -0.3, -0.01 + 0.02 * i), (x + 0.01, -0.08, 0.01 + 0.02 * i), 'iron'), m.box((x, -0.3, -0.01 + 0.02 * i), (x + 0.06, -0.23, 0.01 + 0.02 * i), 'iron')) for i, x in enumerate((-0.04, 0.0, 0.04))]
    return m

def bars(kind):   # 'window': stone wall with a small barred opening; 'cell' and 'cell_door': iron bars on a cell edge, full storey, thin like the partitions
    if kind == 'window':
        m = wall_hole('stone', -0.4, 0.4, 1.35, 2.15, False); [m.box((x - 0.025, 1.35, -0.03), (x + 0.025, 2.15, 0.03), 'iron') for x in (-0.24, -0.08, 0.08, 0.24)]; return m
    m = Mesh(); gap = (-0.5, 0.42) if kind == 'cell_door' else None
    m.box((-W, H - 0.35, -0.06), (W, H, 0.06), 'blackoak'); m.box((-W, 0, -0.06), (W if not gap else gap[0], 0.12, 0.06), 'blackoak')
    if gap: m.box((gap[1], 0, -0.06), (W, 0.12, 0.06), 'blackoak'); [m.box((x - 0.05, 0, -0.06), (x + 0.05, H - 0.35, 0.06), 'iron') for x in (gap[0] - 0.05, gap[1] + 0.05)]; m.box((gap[0], 2.05, -0.04), (gap[1], 2.13, 0.04), 'iron')
    for k in range(12):
        x = -W + (k + 0.5) * CELL / 12; m.box((x - 0.022, 2.1 if gap and gap[0] < x < gap[1] else 0.1, -0.022), (x + 0.022, H - 0.35, 0.022), 'iron')
    m.box((-W, 1.3, -0.03), (W if not gap else gap[0], 1.36, 0.03), 'iron')
    if gap: m.box((gap[1], 1.3, -0.03), (W, 1.36, 0.03), 'iron')
    return m

def bars_leaf():   # barred cell door leaf, origin at the hinge edge like door_plank
    m = Mesh(); w, h_ = 0.9, 2.0
    [m.box((x, 0.05, -0.03), (x + 0.05, h_, 0.03), 'iron') for x in (0, w - 0.05)]; [m.box((0, y, -0.03), (w, y + 0.06, 0.03), 'iron') for y in (0.05, 1.0, h_ - 0.06)]; [m.box((0.13 + 0.15 * k, 0.08, -0.018), (0.166 + 0.15 * k, h_, 0.018), 'iron') for k in range(5)]
    m.box((w - 0.22, 0.95, -0.07), (w - 0.02, 1.2, 0.07), 'iron'); return m

PIECES.update({
    'wall_stone_window_barred': (bars('window'), 'Stone wall with a small barred opening, for a jail'),
    'partition_bars': (bars('cell'), 'Iron bars between cells, indoor, placed like partition_timber'),
    'partition_bars_door': (bars('cell_door'), 'Iron bars with a doorway 0.92 m wide (add door_bars), placed like partition_timber_door'),
    'door_bars': (bars_leaf(), 'Barred cell door leaf, origin at the hinge edge like door_plank'),
})
LIFE = {
    'coach_open': 'Open coach wagon with three passenger benches (two or three to a bench) and a driver bench; bed at y = 1.0, bench tops at 1.45 (driver 1.52); shafts towards +Z, step at the back (-Z)',
    'coach_load_goods': 'Crates, sacks and parcels roped over the two rear benches of coach_open; same origin and turn as the coach',
    'parcel_wrapped': 'One corded parcel, 0.42 m', 'parcel_stack': 'Four corded parcels piled up', 'letter_sealed': 'Folded letter with a red wax seal, lying flat',
    'mail_satchel': 'Leather satchel with letters sticking out', 'trunk_travel': "Traveller's trunk, 0.9 m", 'coach_stop': 'Coach stop: post with a painted wheel, lantern and a bench facing +Z',
    'fire_open': 'Burning campfire in a ring of stones, 1.4 m across; flames use their own glowing material', 'fire_embers': 'The same fire burnt down to embers', 'fire_cooking': 'Low fire under a pot hung from three poles',
    'spit_roast': 'Meat on a spit; stands over fire_open with the same origin', 'log_seat': 'Log to sit on, 1.7 m along X, top at 0.46', 'bowl_stew': 'Bowl of stew with a spoon', 'bread_loaf': 'Loaf of bread', 'mug_ale': 'Wooden mug of ale',
    'table_laid': 'Three places set with bowls, mugs, bread and ham; put it at a table top (table is 0.8 m high)', 'bucket_water': 'Bucket of water', 'firewood_stack': 'Split firewood between posts', 'washtub': 'Washtub with a board and wet linen',
    'stall_divider': 'Rail between two beasts in a shed: 2 m along Z, high end at the back (-Z)', 'manger_hay': 'Manger with hay, 2 m along X, back to a wall on -Z', 'straw_bedding': 'One 2 m cell of straw bedding',
    'dung_heap': 'Dung heap 3 m across', 'dung_heap_small': 'Small dung heap 1.5 m across, as dropped on a strip', 'dung_barrow': 'Barrow of dung, pushed towards +Z', 'milk_churn': 'Butter churn', 'milking_stool': 'Three-legged stool, 0.36 m',
    'sheaf_single': 'One tied sheaf, to carry or stand', 'field_stubble': 'One 2 m cell of cut stubble', 'tool_dungfork': 'Dung fork, origin at the grip', 'tool_sickle': 'Sickle, origin at the grip', 'tool_scythe': 'Scythe, origin at the grip', 'tool_flail': 'Threshing flail, origin at the grip',
    'stocks': 'Stocks with a seat behind (-Z); the locked person faces +Z', 'wanted_board': 'Roofed board with three wanted notices facing +Z', 'shackles_wall': 'Wall shackles, hang towards +Z from a wall line', 'straw_pallet': 'Straw bed on the floor, head at -Z',
    'shelter_branches': "Robbers' lean-to of branches, 3 m wide, open towards +Z", 'lookout_tree': 'Bare tree with a lookout platform 3.17 m up and pegs to climb on +Z', 'roadblock_logs': 'Felled trunk across a road, 5.3 m along X', 'stash_hidden': 'Stolen goods half hidden under branches',
    'tool_cudgel': "Robber's cudgel, origin at the grip", 'jail_keys': 'Ring of keys, 0.35 m',
}
PROPS.update({k: (life(k), v) for k, v in LIFE.items()})

PLANS = {  # cells are 2 m; x is along the ridge, z is the depth (must be even)
    'cottage': dict(nx=2, nz=2, storeys=['timber'], roof='thatch', door=0, chimneys=1, seed=5),
    'house_small': dict(nx=2, nz=2, storeys=['stone', 'timber'], roof='slate', door=0, chimneys=1, seed=3),
    'house_long': dict(nx=3, nz=2, storeys=['stone', 'timber'], roof='slate', door=1, chimneys=1, seed=11),
    'shop': dict(nx=2, nz=2, storeys=['stone', 'timber'], roof='slate', door=0, chimneys=1, shop='red', seed=8),
    'house_brick': dict(nx=3, nz=2, storeys=['brick', 'timber'], roof='thatch', door=2, chimneys=1, seed=14),
    'inn': dict(nx=4, nz=4, storeys=['stone', 'timber'], roof='slate', door=1, chimneys=2, seed=27, bar='inn'),
    'cottage_porch': dict(nx=2, nz=2, storeys=['timber'], roof='thatch', door=1, chimneys=1, seed=51, style='varied'),
    'house_shuttered': dict(nx=3, nz=2, storeys=['stone', 'timber'], roof='slate', door=0, chimneys=1, seed=61, style='varied'),
    'lane_shop': dict(nx=2, nz=2, storeys=['blacktimber'] * 3, roof='slate', door=0, chimneys=1, seed=201, lane=dict(colour='teal', bay=1, sign='key')),
    'lane_shop_gallery': dict(nx=3, nz=2, storeys=['blacktimber'] * 2, roof='slate', door=1, chimneys=1, seed=202, lane=dict(colour='red', gallery=True, sign='book')),
    'lane_house_arcade': dict(nx=3, nz=4, storeys=['blacktimber'] * 3, roof='slate', door=1, chimneys=2, seed=203, lane=dict(colour='bluegrey', arcade=True, bay=2, sign='shears')),
    'lane_house_narrow': dict(nx=1, nz=2, storeys=['blacktimber'] * 3, roof='slate', door=0, chimneys=0, seed=204, lane=dict(colour='teal', shop=False)),
    'lane_gable_house': dict(nx=4, nz=2, storeys=['blacktimber'] * 3, roof='slate', door=0, chimneys=1, seed=205, turn=True, lane=dict(colour='red', bay=2, sign='boot')),
    'lane_gable_narrow': dict(nx=3, nz=2, storeys=['blacktimber'] * 2, roof='slate', door=0, chimneys=1, seed=206, turn=True, lane=dict(colour='bluegrey', bay=1, sign='loaf')),
    'lane_corner_turret': dict(nx=3, nz=2, storeys=['blacktimber'] * 2, roof='slate', door=1, chimneys=1, seed=207, lane=dict(colour='teal', sign='cup'), extras=[('turret', 4, 1, 4, 'blacktimber')], spire='lead'),
    'lane_bridge_room': dict(nx=2, nz=2, storeys=['blacktimber'] * 2, roof='slate', door=0, chimneys=0, seed=208, bridge=True, lane=dict(colour='red', shop=False)),
    'house_tall': dict(nx=2, nz=2, storeys=['stone', 'timber', 'timber'], roof='slate', door=0, chimneys=1, seed=71, style='varied'),
    'bakery': dict(nx=2, nz=2, storeys=['stone', 'timber'], roof='thatch', door=0, chimneys=1, shop='green', seed=81, use='bakery'),
    'butchers_shop': dict(nx=2, nz=2, storeys=['brick', 'timber'], roof='slate', door=0, chimneys=1, shop='red', seed=83, use='butcher'),
    'tailors_shop': dict(nx=3, nz=2, storeys=['timber', 'timber'], roof='slate', door=1, chimneys=1, seed=85, style='varied', use='tailor'),
    'tannery': dict(nx=3, nz=2, storeys=['stone'], roof='thatch', door=1, chimneys=0, seed=87, style='workshop', use='tannery'),
    'infirmary': dict(nx=4, nz=2, storeys=['stone'], roof='slate', door=1, chimneys=1, seed=89, style='varied', use='infirmary'),
    'scribes_office': dict(nx=2, nz=2, storeys=['timber', 'timber'], roof='slate', door=1, chimneys=1, seed=91, style='varied', use='scribe'),
    'house_L': dict(nx=3, nz=2, storeys=['stone', 'timber'], roof='slate', door=2, chimneys=1, seed=101, style='varied', shape='wing', cross=(0, 2)),
    'house_T': dict(nx=4, nz=2, storeys=['timber', 'timber'], roof='thatch', door=0, chimneys=1, seed=103, style='varied', shape='wing', cross=(1, 2)),
    'house_hipped': dict(nx=3, nz=2, storeys=['stone', 'timber'], roof='slate', door=1, chimneys=1, seed=105, style='varied', shape='wing', hip=True, dormer=1),
    'hall_L_hipped': dict(nx=4, nz=2, storeys=['stone', 'timber'], roof='slate', door=0, chimneys=1, seed=107, style='varied', shape='wing', cross=(2, 3), hip=True, dormer=0),
    'house_turret': dict(nx=3, nz=2, storeys=['stone', 'timber'], roof='slate', door=1, chimneys=1, seed=111, style='varied', shape='wing', cross=(0, 1), extras=[('turret', 4, 1, 4, 'stone'), ('chimney', 'chimney_stone_tall')]),
    'house_leanto': dict(nx=3, nz=2, storeys=['timber', 'timber'], roof='thatch', door=1, chimneys=1, seed=113, style='varied', extras=[('leanto', [(-2, -3), (0, -3)], (0, -1)), ('balcony', 2, 2, 0, 1), ('chimney', 'chimney_brick_crooked')]),
    'house_outside_stair': dict(nx=3, nz=2, storeys=['stone', 'timber'], roof='slate', door=0, chimneys=1, seed=115, style='varied', shape='wing', hip=True, extras=[('stair_out', 3, 0, 90), ('balcony', 0, 2, 0, 1), ('chimney', 'chimney_stone_tall')]),
    'market_hall': dict(nx=4, nz=2, storeys=['timber', 'timber'], roof='slate', door=1, chimneys=0, seed=121, style='varied', open_ground=True, extras=[('stair_out', 4, 0, 90)]),
    'chapel': dict(nx=4, nz=2, storeys=['stone'], roof='slate', door=0, chimneys=0, seed=123, style='workshop', use='chapel', extras=[('turret', -5, 1, 4, 'stone'), ('belfry', -5, 1, 3), ('apse', 'stone')]),
    'watchtower': dict(nx=1, nz=1, storeys=['stone', 'stone', 'stone', 'timber'], roof='slate', door=0, chimneys=0, seed=125, shape='tower', extras=[('turret', 0, 0, 4, 'stone'), ('door', 0, 1, 0), ('balcony', 0, 1, 0, 3), ('balcony', 0, -1, 180, 3), ('balcony', 1, 0, 90, 3), ('balcony', -1, 0, -90, 3)]),
    'windmill': dict(nx=1, nz=1, storeys=['timber', 'timber', 'timber'], roof='thatch', door=0, chimneys=0, seed=127, shape='tower', extras=[('turret', 0, 0, 3, 'timber'), ('door', 1, 0, 90), ('piece', 'windmill_sails', 0, 8.4, 1.6, 0)]),
    'waystation': dict(nx=4, nz=2, storeys=['stone', 'timber'], roof='thatch', door=1, chimneys=1, seed=131, bar='waystation', style='varied', extras=[('leanto', [(-3, -3), (-1, -3), (1, -3)], (0, -1)), ('stair_out', 4, 0, 90), ('chimney', 'chimney_stone_tall')]),
    'sawmill': dict(nx=3, nz=2, storeys=['timber'], roof='thatch', door=1, chimneys=0, seed=141, style='workshop', use='sawmill', extras=[('piece', 'waterwheel', -3.9, 2.25, 0, -90)]),
    'cattle_shed': dict(nx=3, nz=2, storeys=['timber'], roof='thatch', door=1, chimneys=0, seed=211, style='barn', use='cattle_shed', open_front=True),
    'cattle_shed_small': dict(nx=2, nz=2, storeys=['timber'], roof='thatch', door=0, chimneys=0, seed=212, style='barn', use='cattle_shed', open_front=True),
    'jail': dict(nx=3, nz=2, storeys=['stone'], roof='slate', door=2, chimneys=1, seed=213, use='jail', jail=True),
    'barn': dict(nx=3, nz=2, storeys=['timber'], roof='thatch', door=1, chimneys=0, seed=21, style='barn', use='barn'),
    'smithy': dict(nx=2, nz=2, storeys=['stone'], roof='slate', door=0, chimneys=1, seed=31, style='smithy', use='smithy', extras=[('chimney', 'chimney_stone_tall'), ('canopy', [(3, 1)], (1, 0))]),
    'workshop': dict(nx=3, nz=2, storeys=['timber'], roof='slate', door=1, chimneys=0, seed=41, style='workshop', use='workshop'),
}

def make_plan(**spec):
    """Styled plan plus the spec's 'extras': turret, lean-to, balcony, outside stair, chimney swap."""
    P = [] if spec.get('shape') == 'tower' else _styled_plan(**spec)
    if spec['roof'] == 'thatch':
        for q in P:
            if q['piece'] == 'roof_ridge': q['piece'] = 'roof_ridge_thatch'
    if spec.get('open_ground'):   # market hall: no walls downstairs, only posts and beams
        P = [q for q in P if not (q['y'] == 0 and (q['piece'].startswith('wall_') or q['piece'].startswith('door_')))]
        have = {(q['x'], q['z']) for q in P if q['piece'] == 'post_oak' and q['y'] == 0}
        for q in [q for q in P if q['piece'] == 'beam_oak' and q['y'] == H]:
            t = math.radians(q['rot_y'])
            for sg in (-1, 1):
                k = (round(q['x'] + sg * math.cos(t)), round(q['z'] - sg * math.sin(t)))
                if k not in have: have.add(k); P.append(dict(piece='post_oak', x=k[0], y=0, z=k[1], rot_y=0, stage='frame', storey=0))
            P.append(dict(q, piece='brace_oak_knee'))
    def add(piece, x, y, z, rot, stage, storey): P.append(dict(piece=piece, x=x, y=y, z=z, rot_y=rot, stage=stage, storey=storey))
    sides = ((0, 1, 0), (0, -1, 180), (1, 0, 90), (-1, 0, -90)); roof = spec['roof']
    def swap(x, y, z, rot, new):
        for q in P:
            if q['piece'].startswith('wall_') and (q['x'], q['y'], q['z'], q['rot_y']) == (x, y, z, rot): q['piece'] = new(q['piece'].split('_')[1]); return True
        return False
    if (spec.get('shop') or spec.get('use') in ('bakery', 'butcher', 'tailor', 'scribe', 'infirmary')) and spec.get('shape') is None:
        add('hanging_sign', spec['nx'] - 1, 2.5 if len(spec['storeys']) > 1 else 2.2, spec['nz'], 0, 'walls', 0)
    for ex in spec.get('extras', ()):
        cells = {(q['x'], q['z']) for q in P if q['piece'] == 'floor_plank' and q['y'] == 0}
        if ex[0] == 'turret':   # one-cell tower beside the house, n storeys, pointed roof
            _, cx, cz, n, mat = ex
            lad0 = 0 if spec.get('shape') == 'tower' else len(spec['storeys']) - 1   # first storey that needs a ladder up (below that the house's own stairs serve)
            lrot = lambda s_: 180 * ((s_ - lad0) % 2)
            for s in range(n):
                y = s * H
                if s > lad0: add('floor_plank_hatch', cx, y, cz, lrot(s - 1), 'floor', s)
                else: add('floor_plank', cx, y, cz, 0, 'floor', s)
                if lad0 <= s < n - 1: add('ladder_plank', cx, y, cz, lrot(s), 'frame', s)
                for dx in (-1, 1):
                    for dz in (-1, 1): add('post_oak', cx + dx, y, cz + dz, 0, 'frame', s)
                for dx, dz, rot in sides:
                    inner = (cx + 2 * dx, cz + 2 * dz) in cells and s < len(spec['storeys'])
                    if inner: P[:] = [q for q in P if not (q['piece'].startswith('wall_') and (q['x'], q['y'], q['z']) == (cx + dx, y, cz + dz))]; continue   # open through to the house
                    add('beam_oak', cx + dx, y + H, cz + dz, rot, 'frame', s)
                    add(f'wall_{mat}_window_small' if s > 0 and f'wall_{mat}_window_small' in PIECES else f'wall_{mat}', cx + dx, y, cz + dz, rot, 'walls', s)
            add('floor_plank', cx, n * H, cz, 0, 'roof', n); add(f"roof_{spec.get('spire', roof)}_spire", cx, n * H, cz, 0, 'roof', n)
        elif ex[0] == 'canopy':   # open work canopy on posts beside the house; ex = (kind, [(x, z), ...], (dx, dz) pointing away from the house)
            _, cs, (dx, dz) = ex; rot = {(0, 1): 0, (0, -1): 180, (1, 0): 90, (-1, 0): -90}[(dx, dz)]; px, pz = (1, 0) if dx == 0 else (0, 1); seen = set()
            for x, z in cs:
                add(f'roof_{roof}_slope_low', x, H, z, rot, 'roof', 1); add('beam_oak', x + dx, H, z + dz, rot, 'frame', 0)
                for sg in (-1, 1):
                    k = (x + dx + sg * px, z + dz + sg * pz)
                    if k not in seen: seen.add(k); add('post_oak', k[0], 0, k[1], 0, 'frame', 0)
        elif ex[0] == 'apse':   # chamfered stone bay on the +X end of a two-deep, one-storey hall, built from the 45 degree pieces; ex = (kind, material)
            mat = ex[1]; x0 = spec['nx']; P[:] = [q for q in P if not (q['piece'].startswith('wall_') and q['x'] == x0 and q['y'] == 0 and q['rot_y'] == 90)]
            for z, rot in ((1, 0), (-1, 90)):
                add('floor_plank_corner', x0 + 1, 0, z, rot, 'floor', 0); add(f'wall_{mat}_diagonal_window', x0 + 1, 0, z, rot, 'walls', 0); add('beam_oak_diagonal', x0 + 1, H, z, rot, 'frame', 0)
                add(f'roof_{roof}_hip_chamfer', x0 + 1, H, z, rot, 'roof', 1); add('gable_timber_diagonal', x0 + 1, H, z, rot, 'roof', 1)
        elif ex[0] == 'door':   # ex = (kind, x, z, rot): the ground-floor wall there becomes a door
            swap(ex[1], 0, ex[2], ex[3], lambda b: f'wall_{b}_door')
        elif ex[0] == 'piece':   # ex = (kind, piece, x, y, z, rot)
            add(ex[1], ex[2], ex[3], ex[4], ex[5], 'roof', len(spec['storeys']))
        elif ex[0] == 'belfry':   # ex = (kind, cx, cz, storey): that turret storey loses its walls and gets a bell
            _, cx, cz, sb = ex; P[:] = [q for q in P if not (q['piece'].startswith('wall_') and q['y'] == sb * H and abs(q['x'] - cx) <= 1 and abs(q['z'] - cz) <= 1 and abs(q['x'] - cx) + abs(q['z'] - cz) == 1)]
            add('bell_frame', cx, sb * H, cz, 0, 'roof', sb)
        elif ex[0] == 'leanto':   # single-storey row of cells against a wall with a half-pitch roof; ex = (kind, [(x, z), ...], (dx, dz) pointing away from the house)
            _, cs, (dx, dz) = ex; rot = {(0, 1): 0, (0, -1): 180, (1, 0): 90, (-1, 0): -90}[(dx, dz)]; px, pz = (1, 0) if dx == 0 else (0, 1)
            for i, (x, z) in enumerate(cs):
                add('floor_plank', x, 0, z, 0, 'floor', 0); add('wall_timber_door_wide' if i == 0 and 'wall_timber_door_wide' in PIECES else 'wall_timber', x + dx, 0, z + dz, rot, 'walls', 0)
                add('beam_oak', x + dx, H, z + dz, rot, 'frame', 0); add(f'roof_{roof}_slope_low', x, H, z, rot, 'roof', 1)
                for sg in (-1, 1): add('post_oak', x + dx + sg * px, 0, z + dz + sg * pz, 0, 'frame', 0)
            for (x, z), sg in ((cs[0], -1), (cs[-1], 1)):
                er = {(1, 0): 90, (-1, 0): -90, (0, 1): 0, (0, -1): 180}[(sg * px, sg * pz)]
                add('wall_timber', x + sg * px, 0, z + sg * pz, er, 'walls', 0)
                low_at_minus_x = np.allclose(np.array([math.cos(math.radians(er)), -math.sin(math.radians(er))]) * -1, (dx, dz))   # gable is low at local -X
                g = Mesh() if True else None
                add('gable_timber_low' if low_at_minus_x else 'gable_timber_low_r', x + sg * px, H, z + sg * pz, er, 'roof', 1)
        elif ex[0] == 'balcony':   # ex = (kind, x, z, rot, storey): the wall there becomes a door with a balcony outside
            _, x, z, rot, s = ex
            if swap(x, s * H, z, rot, lambda b: f'wall_{b}_door'): add('balcony_plank', x, s * H, z, rot, 'walls', s)
        elif ex[0] == 'stair_out':   # ex = (kind, x, z, rot): stair placed like a wall at (x, z); door upstairs at the landing
            _, x, z, rot = ex; t = math.radians(rot); lx, lz = round(x + math.cos(t)), round(z - math.sin(t))
            add('stairs_outside', x, 0, z, rot, 'frame', 0); swap(lx, H, lz, rot, lambda b: f'wall_{b}_door')
        elif ex[0] == 'chimney':
            for q in P:
                if q['piece'] == 'chimney_stone': q['piece'] = ex[1]
    nx, nz = spec['nx'], spec.get('nz', 2)
    if spec.get('shape') != 'tower' and not spec.get('open_ground') and spec.get('use') in (None, 'tailor', 'scribe'):   # a fireplace on the end wall under each chimney
        for c in [q for q in P if q['piece'].startswith('chimney_')]:
            wx = nx if c['x'] > 0 else -nx; wz = int(2 * math.floor(c['z'] / 2) + 1); rot = 90 if wx > 0 else -90
            if any(q['piece'] in ('wall_stone', 'wall_timber', 'wall_brick') and (q['x'], q['y'], q['z'], q['rot_y']) == (wx, 0, wz, rot) for q in P):
                add('fireplace_stone', wx, 0, wz, rot, 'walls', 0)
    if spec.get('shape') is None and spec.get('use') is None and len(spec['storeys']) > 1 and nx >= 3 and not spec.get('open_ground'):   # a bedroom walled off upstairs at the +X end
        px = nx - 2 if nx == 3 else nx - 4; top = len(spec['storeys']) - 1
        for z in range(-nz + 1, nz, 2): add('partition_timber_door' if z == nz - 1 else 'partition_timber', px, top * H, z, 90, 'walls', top)
    if spec.get('bridge'):   # a room over the lane: only the upper storey, open to a neighbour through a door at each end
        P[:] = [q for q in P if q['y'] >= H and q['piece'] not in ('stairs_plank', 'stairs_plank_steep') and not q['piece'].startswith('partition')]
        have = {(q['x'], q['z']) for q in P if q['piece'] == 'floor_plank' and q['y'] == H}
        for x in range(-nx + 1, nx, 2):
            for z in range(-nz + 1, nz, 2):
                if (x, z) not in have: add('floor_plank', x, H, z, 0, 'floor', 1)
        for x in range(-nx + 1, nx, 2): add('beam_oak', x, H, nz, 0, 'frame', 1); add('brace_oak_knee', x, H, nz, 0, 'frame', 1); add('beam_oak', x, H, -nz, 180, 'frame', 1); add('brace_oak_knee', x, H, -nz, 180, 'frame', 1)
        for sx in (-1, 1): swap(sx * nx, H, 1, 90 * sx, lambda b: f'wall_{b}_door')
    if spec.get('turn'):   # gable end to the lane: the same house a quarter turn round, with its door moved to the end wall
        for q in P:
            if q['y'] == 0 and q['z'] == nz and q['rot_y'] == 0 and q['piece'].startswith('wall_'): q['piece'] = f"wall_{spec['storeys'][0]}"
            if q['x'] == nx and q['rot_y'] == 90 and q['piece'].startswith('wall_'): q['piece'] = f"wall_{spec['storeys'][0]}_window"
        P[:] = [q for q in P if not q['piece'].startswith(('door_', 'partition', 'fireplace'))]; swap(nx, 0, 1, 90, lambda b: f'wall_{b}_door')
        for q in P:
            if q['piece'].startswith('chimney_'): q['x'] = -q['x']   # stacks at the back, not over the front gable
        for q in P: q['x'], q['z'], q['rot_y'] = -q['z'], q['x'], (q['rot_y'] - 90 + 180) % 360 - 180
        for q in P: q['rot_y'] = 180 if q['rot_y'] == -180 else q['rot_y']
        nx, nz = nz, nx; add('door_plank', -1 - 0.5, 0, nz, -35, 'walls', 0)
    if spec.get('open_front'):   # cattle shed: no front wall, posts and braces only
        P[:] = [q for q in P if not (q['y'] == 0 and q['z'] == nz and (q['piece'].startswith('wall_') or q['piece'].startswith('door_')))]
        P += [dict(q, piece='brace_oak_knee') for q in P if q['piece'] == 'beam_oak' and q['z'] == nz and q['y'] == H]
    if spec.get('jail'):   # two cells along the left and middle at the back, warder's room in front and on the right
        for q in P:
            if q['piece'].startswith('wall_stone') and 'door' not in q['piece'] and q['y'] == 0: q['piece'] = 'wall_stone_window_barred' if (q['rot_y'] == 180 and q['x'] <= 0) or (q['rot_y'] == 0) else 'wall_stone'
        for x in (-2, 0): add('partition_bars_door', x, 0, 0, 0, 'walls', 0); add('door_bars', x - 0.5, 0, 0, 0, 'walls', 0)
        for x in (-1, 1): add('partition_bars', x, 0, -1, 90, 'walls', 0)
    if spec.get('lane'):   # market lane dress: painted shopfront, jettied upper floors, bay window, lamp; optional raised walk or a covered walk under the upper floors
        L = spec['lane']; c = L['colour']; n = len(spec['storeys']); xs = [-nx + 1 + 2 * i for i in range(nx)]
        front = lambda q, y: q['z'] == nz and q['rot_y'] == 0 and q['y'] == y
        for q in P:
            if front(q, 0) and q['piece'].startswith('wall_') and L.get('shop', True): q['piece'] = f'wall_shop_door_{c}' if q['piece'].endswith('_door') else f'wall_shopfront_bow_{c}'
        for s in range(1, n):
            if s == 1 and L.get('gallery'):
                for x in xs: add('walkway_raised_plank', x, H, nz, 0, 'walls', 1)
                swap(xs[0], H, nz, 0, lambda b: f'wall_{b}_door'); continue
            for q in P:
                if front(q, s * H) and q['piece'] == 'beam_oak': q['piece'] = f'jetty_carved_{c}'
        if L.get('bay'): swap(xs[-1], L['bay'] * H, nz, 0, lambda b: f'wall_blacktimber_bay_{c}')
        add('lamp_bracket', xs[0] + 1 if nx > 1 else xs[0] + 0.8, 2.3 if not L.get('arcade') else 2.0, nz, 0, 'walls', 0)
        if L.get('arcade'):   # ground-floor front wall set back one cell; the upper floors ride over the walk on the front posts
            for q in P:
                if q['y'] == 0 and q['z'] == nz and q['rot_y'] in (0, -35) and (q['piece'].startswith('wall_') or q['piece'].startswith('door_')): q['z'] = nz - 2
                elif front(q, H) and q['piece'] == 'beam_oak': P.append(dict(q, piece='brace_oak_knee'))
            P[:] = [q for q in P if not (q['y'] == 0 and q['piece'].startswith(('wall_', 'fireplace_')) and abs(q['x']) == nx and q['z'] == nz - 1)]
            for q in P:
                if q['piece'] == 'floor_plank' and q['y'] == 0 and q['z'] == nz - 1: q['piece'] = 'paving_flagstone'
        if L.get('sign'):
            P[:] = [q for q in P if q['piece'] != 'hanging_sign']; add(f"sign_{L['sign']}", xs[-1] + (0.95 if nx > 1 else 0), 2.75, nz + (0.5 if not L.get('gallery') else 0), 0, 'walls', 0)
        for q in P: q['piece'] = BLACK.get(q['piece'], q['piece'])
    return P

def _styled_plan(**spec):
    """Placement list in build order, then the plan's style: varied windows, porches, barn doors."""
    P = _make_plan_wing(**spec) if spec.get('shape') == 'wing' else _make_plan(**spec); style = spec.get('style'); rng = np.random.default_rng(spec.get('seed', 0)); out = []; skip_door = False
    if not style: return P
    for q in P:
        pc = q['piece']; q = dict(q); front = q['rot_y'] == 0
        if pc == 'door_plank' and skip_door: continue
        if pc.endswith('_door') and pc.startswith('wall_'):
            base = pc.split('_')[1]
            if style in ('barn', 'workshop'):
                q['piece'] = 'wall_timber_door_wide'; out.append(q); skip_door = True
                out.append(dict(q, piece='door_barn', x=q['x'] - 0.9, rot_y=-50)); out.append(dict(q, piece='door_barn', x=q['x'] + 0.9, rot_y=230)); continue
            if f'wall_{base}_door_porch' in PIECES and (style == 'smithy' or rng.random() < 0.7): q['piece'] = f'wall_{base}_door_porch'
        elif pc.endswith('_window'):
            base = pc.split('_')[1]; opts = [v for v in ('window', 'window_small', 'window_shuttered', 'window_tall') if f'wall_{base}_{v}' in PIECES]
            if style == 'barn': q['piece'] = f'wall_{base}_window_small' if rng.random() < 0.35 else f'wall_{base}'
            elif style == 'smithy': q['piece'] = f'wall_{base}_window_shuttered' if front else f'wall_{base}_window_small'
            elif style == 'workshop': q['piece'] = 'wall_timber_window_tall' if front else 'wall_timber_window_small'
            else: q['piece'] = f'wall_{base}_' + str(rng.choice(opts))
        out.append(q)
    return out

def _make_plan_wing(nx, storeys, roof, door, chimneys=1, cross=None, hip=False, dormer=None, **_):
    """Main wing nx cells along X and two deep (ridge along X), with an optional cross wing two cells wide running out towards +Z from main columns
    cross[0] and cross[0] + 1 for cross[1] cells (L when it is at an end, T otherwise), and optional hipped ends. Roofs meet in valley pieces."""
    P = []; R_ = ROOF_RISE
    def add(piece, x, y, z, rot, stage, storey): P.append(dict(piece=piece, x=x, y=y, z=z, rot_y=rot, stage=stage, storey=storey))
    xs = [-nx + 1 + 2 * i for i in range(nx)]; cells = {(x, z) for x in xs for z in (-1, 1)}; cc = []; czs = []
    if cross: cc = [xs[cross[0]], xs[cross[0] + 1]]; czs = [3 + 2 * k for k in range(cross[1])]; cells |= {(x, z) for x in cc for z in czs}
    sides = ((0, 1, 0), (0, -1, 180), (1, 0, 90), (-1, 0, -90))
    for s, base in enumerate(storeys):
        y = s * H
        for x, z in sorted(cells):
            if s > 0 and (x, z) == (xs[0], -1): continue   # open above the stairs
            add('floor_plank', x, y, z, 0, 'floor', s)
        corners = sorted({(x + dx, z + dz) for x, z in cells for dx in (-1, 1) for dz in (-1, 1) if sum(((x + dx + ex, z + dz + ez) in cells) for ex in (-1, 1) for ez in (-1, 1)) < 4})
        for gx, gz in corners: add('post_oak', gx, y, gz, 0, 'frame', s)
        edges = [(x, z, dx, dz, rot) for x, z in sorted(cells) for dx, dz, rot in sides if (x + 2 * dx, z + 2 * dz) not in cells]
        for x, z, dx, dz, rot in edges: add('beam_oak', x + dx, y + H, z + dz, rot, 'frame', s)
        if s < len(storeys) - 1: add('stairs_plank_steep', xs[0] + 0.5, y, -0.5, 90, 'frame', s)
        for k, (x, z, dx, dz, rot) in enumerate(edges):
            is_door = s == 0 and rot == 0 and x == xs[door] and (x, z + 2) not in cells
            win = (k + s) % 2 == 0 or (rot == 0 and s == 0)
            add(f'wall_{base}_door' if is_door else f'wall_{base}_window' if win else f'wall_{base}', x + dx, y, z + dz, rot, 'walls', s)
            if is_door: add('door_plank', x - 0.5, y, z + 1, -35, 'walls', s)
    ry = len(storeys) * H; top = len(storeys)
    for x, z in sorted(cells): add('floor_plank', x, ry, z, 0, 'roof', top)
    for i, x in enumerate(xs):
        end = hip and i in (0, nx - 1)
        add(f'roof_{roof}_hip' if end else f'roof_{roof}_slope', x, ry, -1, (180 if i == 0 else 90) if end else 180, 'roof', top)
        if x in cc and end: add(f'roof_{roof}_slope', x, ry, 1, -90 if i == 0 else 90, 'roof', top)   # wing at a hipped end: its outer slope simply runs on
        elif x in cc: add(f'roof_{roof}_valley', x, ry, 1, -90 if x == cc[0] else 0, 'roof', top)
        elif end: add(f'roof_{roof}_hip', x, ry, 1, -90 if i == 0 else 0, 'roof', top)
        else: add(f'dormer_{roof}' if dormer == i else f'roof_{roof}_slope', x, ry, 1, 0, 'roof', top)
    if not hip:
        for x in (-nx, nx): add('gable_timber', x, ry, 1, 90, 'roof', top); add('gable_timber', x, ry, -1, -90, 'roof', top)
    for x in (xs[1:-1] if hip else xs): add('roof_ridge', x, ry + R_, 0, 0, 'roof', top)
    if cross:
        xr = cc[0] + 1
        for z in czs: add(f'roof_{roof}_slope', cc[0], ry, z, -90, 'roof', top); add(f'roof_{roof}_slope', cc[1], ry, z, 90, 'roof', top)
        for z in [1] + czs: add('roof_ridge', xr, ry + R_, z, 90, 'roof', top)
        add('gable_timber', cc[0], ry, czs[-1] + 1, 0, 'roof', top); add('gable_timber', cc[1], ry, czs[-1] + 1, 180, 'roof', top)
    for c in range(chimneys): add('chimney_stone', (nx - 2.7) if hip else (nx - 0.7), round(ry + 1.3 / 2 * R_ - 0.9, 2), -0.7, 0, 'roof', top)
    return P

def _make_plan(nx, nz, storeys, roof, door, chimneys=1, shop=None, **_):
    """Placement list in build order. Each entry has a stage (floor, frame, walls, roof) and a storey."""
    P = []; R_ = ROOF_RISE
    def add(piece, x, y, z, rot, stage, storey): P.append(dict(piece=piece, x=x, y=y, z=z, rot_y=rot, stage=stage, storey=storey))
    xs = [-nx + 1 + 2 * i for i in range(nx)]; zs = [-nz + 1 + 2 * j for j in range(nz)]
    long_flight = nz >= 4 and nx >= 3   # a 4 m flight along the back wall, else a steep 2 m one
    open_cells = (xs[0], xs[1]) if long_flight else (xs[0],)
    for s, base in enumerate(storeys):
        y = s * H
        for x in xs:
            for z in zs:
                if s > 0 and z == zs[0] and x in open_cells: continue  # open above the stairs
                add('floor_plank', x, y, z, 0, 'floor', s)
        for gx in range(-nx, nx + 1, 2):
            for gz in range(-nz, nz + 1, 2):
                if abs(gx) == nx or abs(gz) == nz: add('post_oak', gx, y, gz, 0, 'frame', s)
        for x in xs: add('beam_oak', x, y + H, nz, 0, 'frame', s); add('beam_oak', x, y + H, -nz, 180, 'frame', s)
        for z in zs: add('beam_oak', nx, y + H, z, 90, 'frame', s); add('beam_oak', -nx, y + H, z, -90, 'frame', s)
        if s < len(storeys) - 1:   # along the back wall, foot towards +X with a clear cell in front, step off the top towards +Z
            add('stairs_plank' if long_flight else 'stairs_plank_steep', xs[0] + (2.0 if long_flight else 0.5), y, zs[0] + 0.5, 90, 'frame', s)
        for i, x in enumerate(xs):
            add(f'wall_{base}_door' if (s == 0 and i == door) else f'wall_timber_shopfront_{shop}' if (s == 0 and shop) else f'wall_{base}_window', x, y, nz, 0, 'walls', s)
            if s == 0 and i == door: add('door_plank', x - 0.5, y, nz, -35, 'walls', s)
            add(f'wall_{base}_window' if (s > 0 and i % 2 == 1) else f'wall_{base}', x, y, -nz, 180, 'walls', s)
        for j, z in enumerate(zs):
            add(f'wall_{base}_window' if j % 2 == 1 else f'wall_{base}', nx, y, z, 90, 'walls', s)
            add(f'wall_{base}_window' if (s > 0 and j % 2 == 0) else f'wall_{base}', -nx, y, z, -90, 'walls', s)
    ry = len(storeys) * H; top = len(storeys); half = nz // 2
    for x in xs:
        for z in zs: add('floor_plank', x, ry, z, 0, 'roof', top)
    for t in range(half):
        zc = nz - 1 - 2 * t; y = ry + t * R_
        for x in (-nx, nx):
            for k in range(t):
                add('gable_timber_block', x, ry + k * R_, zc, 90, 'roof', top); add('gable_timber_block', x, ry + k * R_, -zc, -90, 'roof', top)
            add('gable_timber', x, y, zc, 90, 'roof', top); add('gable_timber', x, y, -zc, -90, 'roof', top)
        for i, x in enumerate(xs):
            fl = '_end_l' if i == 0 else '_end_r' if i == nx - 1 else ''; bk = '_end_r' if i == 0 else '_end_l' if i == nx - 1 else ''
            add(f'roof_{roof}_slope' + fl, x, y, zc, 0, 'roof', top); add(f'roof_{roof}_slope' + bk, x, y, -zc, 180, 'roof', top)
    for x in xs: add('roof_ridge', x, ry + half * R_, 0, 0, 'roof', top)
    for c in range(chimneys):
        cx, cz = (nx - 0.7, -0.7) if c == 0 else (-nx + 0.7, 0.7)
        add('chimney_stone', cx, round(ry + (nz - abs(cz)) / 2 * R_ - 0.9, 2), cz, 0, 'roof', top)
    return P


def furnish(nx, nz, storeys, door, use=None, **_):
    """Furniture per plan: prop, position, rotation and storey. Keeps clear of the door cell and the stairs."""
    xs = [-nx + 1 + 2 * i for i in range(nx)]; F = []; top = len(storeys) - 1
    def put(prop, x, z, rot, st): F.append(dict(prop=prop, x=round(x, 2), y=st * H, z=round(z, 2), rot_y=rot, storey=st))
    if _.get('shape') == 'tower':   # one 2 m cell per storey with a ladder: only small things in the corners the ladder and hatch leave free
        if storeys[0] == 'timber': put('sack', -0.5, -0.55, 30, top); put('crate', -0.55, 0.5, 0, top)   # windmill
        else: put('barrel', 0.55, -0.55, 0, 0); put('crate', 0.55, -0.55, 0, top); put('stool', 0.5, 0.5, 0, top)   # middle storeys stay empty: ladder, hatch and step-off fill them                       # watchtower
        return F
    U = dict(bakery=[('bread_oven', nx - 1.1, -nz + 1.1, 0), ('table', -nx + 1.1, 0.95, 90), ('sack', -nx + 0.5, -nz + 1.5, 0), ('sack', -nx + 1.15, -nz + 1.5, 0), ('barrel', nx - 0.6, 0.6, 0)],
             butcher=[('butcher_block', 0.9, -0.15, 0), ('meat_rack', nx - 1.3, -nz + 0.6, 0), ('barrel', -nx + 0.6, nz - 2.6, 0), ('table', nx - 1.0, nz - 1.2, 0)],
             tailor=[('tailor_table', nx - 1.4, 0.2, 0), ('mannequin', nx - 0.7, nz - 0.8, 200), ('cloth_shelf', 0.4, -nz + 0.4, 0), ('loom', nx - 1.2, -nz + 0.9, 0), ('stool', nx - 1.4, 0.9, 0)],
             tannery=[('tanning_vat', -nx + 1.3, -nz + 1.0, 0), ('tanning_vat', -nx + 1.3, nz - 1.0, 0), ('tanning_frame', nx - 1.3, -nz + 1.0, 0), ('tanning_frame', nx - 1.3, nz - 1.6, 180), ('barrel', nx - 0.6, 0, 0)],
             infirmary=[('healer_cot', -nx + 0.8, -nz + 1.3, 0), ('healer_cot', -nx + 2.3, -nz + 1.3, 0), ('healer_cot', -nx + 3.8, -nz + 1.3, 0), ('healer_cot', -nx + 5.3, -nz + 1.3, 0), ('apothecary_shelf', nx - 1.0, -nz + 0.4, 0), ('mortar_table', nx - 1.0, 0.6, 0), ('herb_rack', nx - 0.4, nz - 1.0, 90), ('stool', nx - 1.0, 1.2, 0)],
             scribe=[('writing_desk', nx - 1.0, -0.6, 0), ('writing_desk', -nx + 2.0, -nz + 0.9, 0), ('bookshelf', nx - 0.9, -nz + 0.35, 0), ('stool', -nx + 0.7, nz - 0.7, 0), ('notice_board', -nx + 0.5, nz - 1.6, 90)])
    if use in U:
        for prop, x, z, rot in U[use]: put(prop, x, z, rot, 0)
        if len(storeys) > 1: put('bed', nx - 0.75, -nz + 1.2, 0, top)
        return F
    if use == 'chapel':   # rows of benches facing an altar table at the +X end
        for x in range(-nx + 2, nx - 2, 2):
            for z in (-0.95, 0.95): put('bench', x + 0.3, z, 90, 0)
        put('table', nx - 0.9, 0, 90, 0); put('lantern_post', nx - 0.5, -nz + 0.5, 0, 0); return F
    if use == 'sawmill':
        put('sawmill_frame', 0, -0.9, 0, 0); put('plank_stack', nx - 1.2, nz - 0.9, 90, 0); put('sawhorse', -nx + 1.0, nz - 0.8, 0, 0); put('log_pile', nx + 1.6, -0.5, 90, 0); return F
    if use == 'barn':
        for x, z in ((-nx + 0.8, -nz + 0.8), (-nx + 0.8, -nz + 1.9), (-nx + 1.9, -nz + 0.8)): put('hay_bale', x, z, 0, 0)
        put('cart', nx - 1.3, -0.3, 0, 0); put('sack', -nx + 0.6, nz - 0.6, 0, 0); put('trough', nx - 1.3, -nz + 0.6, 0, 0); return F
    if use == 'cattle_shed':   # one stall a cell: bedding, a manger at the back, rails between; beasts face the manger (rot 180)
        for i in range(nx): x = -nx + 1 + 2 * i; put('straw_bedding', x, -0.6, 0, 0); put('manger_hay', x, -nz + 0.45, 0, 0)
        for i in range(nx - 1): put('stall_divider', -nx + 2 + 2 * i, -nz + 1.15, 0, 0)
        put('dung_heap', nx + 1.9, 0.6, 0, 0); put('bucket_water', nx - 0.5, nz - 0.5, 0, 0); return F
    if use == 'jail':   # two cells at the back left and middle, the warder on the right
        for x in (-2, 0): put('straw_pallet', x - 0.45, -nz + 1.05, 0, 0); put('shackles_wall', x + 0.4, -nz + 0.12, 0, 0); put('bucket_water', x + 0.6, -0.5, 0, 0)
        put('table', nx - 1.2, -0.9, 0, 0); put('stool', nx - 1.2, -0.1, 0, 0); put('jail_keys', nx - 1.2, -0.9, 0, 0); F[-1]['y'] = 0.85; put('stocks', -nx + 1.2, nz + 1.75, 0, 0); put('wanted_board', nx + 1.2, nz + 0.6, 0, 0); return F
    if use == 'smithy':
        put('forge', nx - 1.1, -nz + 0.8, 0, 0); put('anvil', nx + 1.3, 0.6, 0, 0); put('trough', nx + 0.6, 1.6, 90, 0); put('workbench', -nx + 0.7, -0.2, 90, 0); put('barrel', -nx + 0.6, -nz + 0.6, 0, 0); return F
    if use == 'workshop':
        put('workbench', -nx + 0.7, -0.4, 90, 0); put('sawhorse', 0.3, -0.6, 0, 0); put('plank_stack', nx - 1.3, -nz + 0.8, 0, 0); put('log_pile', nx - 1.2, nz - 0.9, 90, 0); return F
    tx = xs[-1] if door != nx - 1 else xs[0]
    put('table', tx, nz - 1.0, 0, 0); put('bench', tx, nz - 1.75, 0, 0); put('bench', tx, nz - 0.3, 0, 0)
    sx = (-nx + 0.55) if tx > 0 else (nx - 0.55)   # stores against the side wall away from the table; the +X back corner is the fireplace's
    put('barrel', sx, 0.35, 0, 0)
    full = len(storeys) > 1 and tx > 0 and nz == 2   # the cupboard takes the rest of that wall
    if not full: put('sack', sx, 0.95, 0, 0)
    if tx > 0 and not full: put('crate', sx, 1.55, 0, 0)
    put('rug_woven', tx - (1.6 if tx > 0 else -1.6), -0.1, 0, 0); put('chest_ironbound', nx - (1.57 if nx >= 4 else 1.75), -nz + (1.2 if nx >= 4 else 0.85), 90, top); put('candle_table', nx - (1.57 if nx >= 4 else 0.4), -nz + 2.55 if nz == 2 and nx < 4 else -nz + 0.4, 0, top)
    if len(storeys) > 1 and _.get('bar') != 'inn': put('cupboard', -nx + 0.4, nz - 0.6, 90, 0)   # an inn's corner there is its cask store
    beds = range(nz) if nx >= 4 else range(1)
    for j in beds: put('bed', nx - 0.75 - 0.0, -nz + 1.2 + 2 * j if nx < 4 else -nz + 1 + 2 * j, 0, top)
    if nx >= 4:
        put('table', xs[1], nz - 1.0, 0, 0); put('bench', xs[1], nz - 1.75, 0, 0)
        if len(storeys) == 1: put('barrel', -nx + 0.6, nz - 0.6, 0, 0)
        for j in range(nz): put('bed', nx - 2.4, -nz + 1 + 2 * j, 0, top)
    if _.get('bar') == 'inn':   # the taproom: four metres of bar down the +X wall with the casks behind it, a flap at its end; and a corner walled off as the store room; the casks in it are the game's own, as many as there is ale (RealmFramesRooms.CaskSpots) (the front corner beside the door)
        for z in (-3, -1): put('bar_run', 2.5, z, -90, 0); put('back_bar', 3.7, z, -90, 0)
        put('bar_canopy', 2.5, -2, -90, 0); put('bar_flap', 3.2, -0.2, 0, 0)
        for z in (-3, -2, -1): put('stool', 1.75, z, 0, 0)
        put('partition_timber_door', -3, 2, 0, 0); put('partition_timber', -2, 3, 90, 0); put('crate', -3.6, 2.55, 0, 0)
    if _.get('bar'): put('sign_cup', xs[door] + 1.0, nz, 0, 0); F[-1]['y'] = 2.5     # the house's sign, beside its door
    if _.get('bar') == 'waystation':   # only four metres deep: one run against the back wall, open at the fire's end
        put('bar_run', 1.4, -0.6, 0, 0); put('back_bar', 1.4, -1.7, 0, 0); put('bar_canopy_short', 1.4, -0.6, 0, 0); put('stool', 1.4, 0.3, 0, 0); put('sack', -3.5, -1.6, 0, 0)
    return F

def wonk_params(seed):
    r = np.random.default_rng(seed)
    return dict(lean_x=float(r.choice([-1, 1]) * r.uniform(0.03, 0.065)), lean_z=float(r.choice([-1, 1]) * r.uniform(0.02, 0.05)), twist=float(r.uniform(-0.02, 0.02)),
                sag=float(r.uniform(0.35, 0.6)), flare=float(r.uniform(0.13, 0.2)), phase=[float(v) for v in r.uniform(0, 6.28, 3)])

def wonk(P, p, half_x, roof_y):
    """The crookedness. P is N x 3 in building space (origin: footprint centre at ground level)."""
    x, y, z = P[:, 0].copy(), P[:, 1].copy(), P[:, 2].copy()
    sm = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))
    h = np.minimum(y, 6.0)                                                       # the bend stops growing above two storeys, as in the game
    fl = p['flare'] * sm((y - 2.5) / 1.0) * 2.0 / max(half_x, 2.0) + 0.012 * h   # upper floors swell out (about the same overhang on any size)
    x, z = x * (1 + fl), z * (1 + fl)
    a = p['twist'] * y * 2.0 / max(half_x, 2.0); c, s = np.cos(a), np.sin(a)     # slow twist with height
    x, z = x * c + z * s, -x * s + z * c
    k = y * (1 + 0.08 * h)                                                       # lean, growing faster higher up
    x += p['lean_x'] * k + 0.09 * np.sin(0.9 * y + p['phase'][0]) * np.minimum(y, 1)
    z += p['lean_z'] * k + 0.09 * np.sin(1.1 * y + p['phase'][1]) * np.minimum(y, 1)
    y2 = y + 0.035 * h * np.sin(0.8 * P[:, 0] + 0.6 * P[:, 2] + p['phase'][2])                   # floors not level
    y2 -= p['sag'] * sm((y - roof_y) / 1.2) * np.cos(np.pi * P[:, 0] / (2 * half_x + 1.6))       # ridge sags in the middle
    return np.stack([x, y2, z], 1)

def assemble(placements):
    m = Mesh()
    for q in placements: m.add(PIECES[q['piece']][0], q['rot_y'], (q['x'], q['y'], q['z']))
    return m

def build(spec, seed=None, upto=None):
    pl = make_plan(**spec); p = wonk_params(spec['seed'] if seed is None else seed)
    return assemble(pl[:upto]).deform(lambda P: wonk(P, p, spec['nx'], len(spec['storeys']) * H))

def build_lod(spec):
    """Stand-in for far-away buildings, made from the plan's own piece list so every shape matches (wings, hips, turrets, lean-tos, towers):
    one flat face per wall, roof slope and gable, flat panes for windows and doors. Straight; wonk() works on it too."""
    global SUB
    old, SUB = SUB, 9.0
    m = Mesh(); R_ = ROOF_RISE; up = np.array([0.0, 1.0, 0.0]); P = make_plan(**spec)
    def lod(with_windows):
        m = Mesh()
        for q in P:
            pc = q['piece'].replace('gable_blacktimber', 'gable_timber'); t = math.radians(q['rot_y']); n = np.array([math.sin(t), 0, math.cos(t)]); tg = np.array([math.cos(t), 0, -math.sin(t)])
            o = np.array([q['x'], q['y'], q['z']], float); W_ = lambda x, y, z: o + tg * x + up * y + n * z
            part = pc.split('_')
            if pc.startswith('wall_') and 'diagonal' in pc:
                mat = part[1]; m.poly([W_(-1, 0, 1), W_(1, 0, -1), W_(1, H, -1), W_(-1, H, 1)], mat, W_(-1, 1.5, -1))
            elif pc.startswith('wall_'):
                mat = part[1] if part[1] in ('timber', 'stone', 'brick') else 'timber'
                m.poly([W_(-1, 0, 0), W_(1, 0, 0), W_(1, H, 0), W_(-1, H, 0)], mat, W_(0, 1.5, -1))
                if with_windows and 'window' in pc: m.poly([W_(-0.45, 1.05, 0.12), W_(0.45, 1.05, 0.12), W_(0.45, 2.15, 0.12), W_(-0.45, 2.15, 0.12)], 'window', W_(0, 1.6, -1), [(0, 1), (1, 1), (1, 0), (0, 0)])
                elif with_windows and ('door' in pc or 'shopfront' in pc): m.poly([W_(-0.5, 0, 0.12), W_(0.5, 0, 0.12), W_(0.5, 2.1, 0.12), W_(-0.5, 2.1, 0.12)], 'planks', W_(0, 1, -1))
            elif pc.startswith('gable_timber'):
                rise = 1.3 if 'low' in pc else R_
                if pc == 'gable_timber_block': m.poly([W_(-1, 0, 0), W_(1, 0, 0), W_(1, rise, 0), W_(-1, rise, 0)], 'timber', W_(0, 1, -1))
                elif pc == 'gable_timber_diagonal': m.poly([W_(-1, 0, 1), W_(1, 0, -1), W_(-1, rise, -1)], 'timber', W_(-1, 1, -1) - n - tg)
                elif pc.endswith('_r'): m.poly([W_(-1, 0, 0), W_(1, 0, 0), W_(-1, rise, 0)], 'timber', W_(0, 1, -1))
                else: m.poly([W_(-1, 0, 0), W_(1, 0, 0), W_(1, rise, 0)], 'timber', W_(0, 1, -1))
            elif pc.startswith('roof_') or pc.startswith('dormer_'):
                mat = part[1]; below = W_(0, -6, 0)
                if mat not in ('slate', 'thatch', 'lead'): continue
                if 'spire' in pc:
                    c = [(-1.3, -0.3, 1.3), (1.3, -0.3, 1.3), (1.3, -0.3, -1.3), (-1.3, -0.3, -1.3)]
                    for a in range(4): m.poly([W_(*c[a]), W_(*c[(a + 1) % 4]), W_(0, 3.6, 0)], mat, below)
                elif 'hip' in pc: m.poly([W_(-1, 0, 1.25), W_(1.25, 0, 1.25), W_(-1, R_, -1)], mat, below); m.poly([W_(1.25, 0, 1.25), W_(1.25, 0, -1), W_(-1, R_, -1)], mat, below)
                elif 'valley' in pc: m.poly([W_(1, 0, 1), W_(1, R_, -1), W_(-1, R_, -1)], mat, below); m.poly([W_(1, 0, 1), W_(-1, R_, -1), W_(-1, R_, 1)], mat, below)
                elif 'slope' in pc or pc.startswith('dormer_'):
                    rise = 1.3 if 'low' in pc else R_; xl = -1.35 if pc.endswith('_end_l') else -1; xr = 1.35 if pc.endswith('_end_r') else 1
                    m.poly([W_(xl, -0.15 * rise, 1.3), W_(xr, -0.15 * rise, 1.3), W_(xr, rise, -1), W_(xl, rise, -1)], mat, below)
            elif pc.startswith('chimney_'):
                hh = dict(chimney_stone=2.85, chimney_stone_tall=4.85, chimney_brick_crooked=3.95)[pc]; mat = 'brick' if 'brick' in pc else 'stone'; c = [(-.45, .45), (.45, .45), (.45, -.45), (-.45, -.45)]
                for a in range(4): b = (a + 1) % 4; m.poly([W_(c[a][0], 0, c[a][1]), W_(c[b][0], 0, c[b][1]), W_(c[b][0], hh, c[b][1]), W_(c[a][0], hh, c[a][1])], mat, W_(0, 1, 0))
                m.poly([W_(c[a][0], hh, c[a][1]) for a in range(4)], mat, W_(0, 1, 0))
            elif pc == 'bell_frame':   # open belfry: four plank faces stand in for the posts so the spire does not float
                c = [(-.9, .9), (.9, .9), (.9, -.9), (-.9, -.9)]
                for a in range(4): b = (a + 1) % 4; m.poly([W_(c[a][0], 0, c[a][1]), W_(c[b][0], 0, c[b][1]), W_(c[b][0], H, c[b][1]), W_(c[a][0], H, c[a][1])], 'planks', W_(0, 1, 0))
            elif pc == 'post_oak' and spec.get('open_ground') and q['y'] == 0:
                m.poly([W_(-0.19, 0, 0.19), W_(0.19, 0, 0.19), W_(0.19, H, 0.19), W_(-0.19, H, 0.19)], 'planks', W_(0, 1, -1)); m.poly([W_(-0.19, 0, -0.19), W_(0.19, 0, -0.19), W_(0.19, H, -0.19), W_(-0.19, H, -0.19)], 'planks', W_(0, 1, 1))
                m.poly([W_(0.19, 0, -0.19), W_(0.19, 0, 0.19), W_(0.19, H, 0.19), W_(0.19, H, -0.19)], 'planks', W_(-1, 1, 0)); m.poly([W_(-0.19, 0, -0.19), W_(-0.19, 0, 0.19), W_(-0.19, H, 0.19), W_(-0.19, H, -0.19)], 'planks', W_(1, 1, 0))
            elif pc == 'floor_plank' and spec.get('open_ground') and q['y'] == H:
                m.poly([W_(-1, -0.1, -1), W_(1, -0.1, -1), W_(1, -0.1, 1), W_(-1, -0.1, 1)], 'planks', W_(0, 5, 0))
        return m
    m = lod(True)
    if sum(len(d['idx']) for d in m.prims.values()) // 3 > 200: m = lod(False)
    SUB = old
    return m


def render(mesh, path, size=(1400, 1000), yaw=35, pitch=50, bg=(38, 36, 40)):
    """Small software renderer (orthographic, z-buffer, textures) so the kit can be checked without an engine."""
    tex = {m: np.asarray(Image.open(os.path.join(TEX_DIR, MATS[m][0])).convert('RGB').resize((256, 256))) for m in mesh.prims}
    ya, pa = math.radians(yaw), math.radians(pitch)
    Ry = np.array([[math.cos(ya), 0, math.sin(ya)], [0, 1, 0], [-math.sin(ya), 0, math.cos(ya)]])
    Rx = np.array([[1, 0, 0], [0, math.cos(pa), -math.sin(pa)], [0, math.sin(pa), math.cos(pa)]])
    R = Rx @ Ry
    allp = np.concatenate([np.array(d['pos']) for d in mesh.prims.values()]) @ R.T
    lo, hi = allp.min(0), allp.max(0); sc = min((size[0] - 60) / (hi[0] - lo[0]), (size[1] - 60) / (hi[1] - lo[1]))
    img = np.empty((size[1], size[0], 3), np.uint8); img[:] = bg; zb = np.full((size[1], size[0]), -1e9, np.float32)
    light = np.array([0.45, 0.8, 0.4]); light /= np.linalg.norm(light)
    for mat, d in mesh.prims.items():
        P = np.array(d['pos']) @ R.T; N = np.array(d['nrm']); UV = np.array(d['uv']); I = np.array(d['idx']).reshape(-1, 3)
        sx = (P[:, 0] - (lo[0] + hi[0]) / 2) * sc + size[0] / 2; sy = size[1] / 2 - (P[:, 1] - (lo[1] + hi[1]) / 2) * sc
        for a, b, c in I:
            x0, x1 = int(max(min(sx[[a, b, c]]), 0)), int(min(max(sx[[a, b, c]]) + 1, size[0] - 1))
            y0, y1 = int(max(min(sy[[a, b, c]]), 0)), int(min(max(sy[[a, b, c]]) + 1, size[1] - 1))
            if x1 < x0 or y1 < y0: continue
            den = (sy[b] - sy[c]) * (sx[a] - sx[c]) + (sx[c] - sx[b]) * (sy[a] - sy[c])
            if abs(den) < 1e-9: continue
            gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
            w0 = ((sy[b] - sy[c]) * (gx - sx[c]) + (sx[c] - sx[b]) * (gy - sy[c])) / den
            w1 = ((sy[c] - sy[a]) * (gx - sx[c]) + (sx[a] - sx[c]) * (gy - sy[c])) / den
            w2 = 1 - w0 - w1
            z = w0 * P[a, 2] + w1 * P[b, 2] + w2 * P[c, 2]
            ok = (w0 >= 0) & (w1 >= 0) & (w2 >= 0) & (z > zb[y0:y1 + 1, x0:x1 + 1])
            if not ok.any(): continue
            u = w0 * UV[a, 0] + w1 * UV[b, 0] + w2 * UV[c, 0]; v = w0 * UV[a, 1] + w1 * UV[b, 1] + w2 * UV[c, 1]
            col = tex[mat][(np.floor(v * 256).astype(int) % 256), (np.floor(u * 256).astype(int) % 256)]
            sh = 1.0 if MATS[mat][2] else 0.5 + 0.6 * max(float(N[a] @ light), 0)
            col = np.clip(col * sh, 0, 255).astype(np.uint8)
            img[y0:y1 + 1, x0:x1 + 1][ok] = col[ok]; zb[y0:y1 + 1, x0:x1 + 1][ok] = z[ok]
    Image.fromarray(img).save(path, quality=90)


os.makedirs(os.path.join(OUT, 'textures'), exist_ok=True)
for f, _, _ in MATS.values(): shutil.copyfile(os.path.join(TEX_DIR, f), os.path.join(OUT, 'textures', f))
info = {}
for name, (mesh, desc) in PIECES.items():
    mesh.write(os.path.join(OUT, name + '.gltf')); info[name] = dict(file=name + '.gltf', description=desc, triangles=mesh.tris())
props = {}; prow = Mesh()
for i, (name, (mesh, desc)) in enumerate(PROPS.items()):
    mesh.write(os.path.join(OUT, 'prop_' + name + '.gltf')); props[name] = dict(file='prop_' + name + '.gltf', description=desc, triangles=mesh.tris())
    prow.add(mesh, 0, ((i % 7) * 4.5 * 0.866 + (i // 7) * 3.5, 0, (i % 7) * 4.5 * 0.5 - (i // 7) * 6.5))
prof = Mesh()
for i, name in enumerate(['anvil', 'forge', 'loom', 'herb_rack', 'notice_board', 'market_scales', 'wagon_covered', 'boat_rowing', 'tree_fellable', 'tree_stump', 'rock_outcrop', 'rock_outcrop_worked', 'log_pile', 'stone_pile', 'sawhorse', 'workbench', 'mason_bench', 'tool_axe', 'tool_pickaxe', 'tool_hammer']):
    prof.add(PROPS[name][0], 0, (i * 4.2 * 0.866, 0, i * 4.2 * 0.5))
render(prof, os.path.join(OUT, 'preview_profession_props.jpg'), size=(2800, 900), yaw=30)
tr = Mesh()
for i, name in enumerate(['tree_fellable', 'tree_oak_gnarled', 'tree_dead', 'tree_pine_dark', 'bush_bramble', 'tree_stump']):
    tr.add(PROPS[name][0], 0, (i * 7.5, 0, 0))
render(tr, os.path.join(OUT, 'preview_trees.jpg'), size=(2400, 800), yaw=0, pitch=25)
for fname, names, gap in (('preview_trades.jpg', list(TRADE), 3.2), ('preview_travel.jpg', ['coach_passenger', 'ship_cog', 'quay_section', 'harbour_crane', 'mooring_post', 'camp_tent', 'campfire', 'bedroll', 'milestone'], 9.0), ('preview_round2.jpg', ['hollow_tree_hovel', 'tree_dead'], 12.0), ('preview_troll_camp.jpg', ['troll_totem', 'bone_pile', 'prisoner_cage', 'troll_cookfire', 'war_drum', 'barricade_spiked', 'loot_heap', 'trophy_rack', 'troll_tent'], 4.5), ('preview_yard.jpg', ['fence_rail', 'fence_wattle', 'fence_gate', 'wall_drystone', 'wall_drystone_gap', 'hedge', 'gravestone', 'grave_cross', 'hitching_post', 'washing_line', 'chicken_coop'], 3.0), ('preview_farm_marsh.jpg', ['field_wheat', 'field_cabbage', 'haystack', 'sheaf_stook', 'beehive_skep', 'scarecrow', 'plough', 'trough', 'reed_clump', 'marsh_hummock', 'boardwalk_section', 'toadstool_giant', 'toadstool_cluster', 'marsh_lantern', 'gibbet_cage'], 5.5), ('preview_loop_props.jpg', ['plank_stack', 'block_stack', 'tree_fallen', 'ore_lump', 'pack_basket', 'market_stall_plain'], 4.5),
                          ('preview_biomes.jpg', ['cliff_crag', 'ore_outcrop', 'boulder_mossy', 'cairn', 'standing_stone', 'tree_pine_snowy', 'heather_bush', 'jetty_section', 'fish_rack', 'driftwood'], 7.0)):
    bm = Mesh()
    for i, name in enumerate(names): bm.add(PROPS[name][0], 20, (i * gap, 0, 0))
    render(bm, os.path.join(OUT, fname), size=(3200 if 'farm' in fname or 'travel' in fname else 2600, 1100 if 'travel' in fname else 700), yaw=0, pitch=28)
ch = Mesh()
for pc, x, y, z, rot in (('floor_plank', -1, 0, -1, 0), ('floor_plank', 1, 0, -1, 0), ('floor_plank', -1, 0, 1, 0), ('floor_plank_corner', 1, 0, 1, 0), ('wall_stone_diagonal_window', 1, 0, 1, 0), ('beam_oak_diagonal', 1, 3, 1, 0),
                         ('wall_stone_window', -1, 0, 2, 0), ('wall_stone', 2, 0, -1, 90), ('wall_stone_door', -2, 0, 1, -90), ('wall_stone', -2, 0, -1, -90), ('wall_stone', -1, 0, -2, 180), ('wall_stone', 1, 0, -2, 180),
                         ('gable_timber_diagonal', 1, 3, 1, 0), ('roof_slate_hip_chamfer', 1, 3, 1, 0), ('roof_slate_slope', -1, 3, 1, 0), ('roof_slate_slope', -1, 3, -1, 180), ('roof_slate_hip', 1, 3, -1, 90),
                         ('gable_timber', -2, 3, 1, 90), ('gable_timber', -2, 3, -1, -90), ('roof_ridge', -1, 5.6, 0, 0),
                         ('roof_thatch_slope_low', 6, 0, 0, 0), ('gable_timber_low', 7, 0, 0, 90), ('dormer_thatch', 10, 0, 0, 0), ('roof_slate_valley', 14, 0, 0, 0), ('roof_slate_hip', 18, 0, 0, 0)):
    ch.add(PIECES[pc][0], rot, (x, y, z))
ch.write(os.path.join(OUT, 'example_diagonal_corner.gltf')) if hasattr(ch, 'write') else None
render(ch, os.path.join(OUT, 'preview_angles.jpg'), size=(2400, 900), yaw=35, pitch=40)
wd = Mesh()
for i, name in enumerate(['wall_timber_window_small', 'wall_timber_window_tall', 'wall_timber_window_wide', 'wall_timber_window_shuttered', 'wall_stone_window_small', 'wall_stone_window_shuttered', 'wall_timber_door_porch', 'wall_stone_door_porch', 'wall_timber_door_wide']):
    wd.add(PIECES[name][0], 0, (i * 2.6, 0, 0))
    if 'porch' in name: wd.add(PIECES['door_plank_studded'][0], -40, (i * 2.6 - 0.5, 0, 0))
    if 'wide' in name and 'door' in name: wd.add(PIECES['door_barn'][0], -50, (i * 2.6 - 0.9, 0, 0)); wd.add(PIECES['door_barn'][0], 230, (i * 2.6 + 0.9, 0, 0))
render(wd, os.path.join(OUT, 'preview_windows_doors.jpg'), size=(2600, 620), yaw=-20, pitch=22)
for i, name in enumerate(['wall_brick_window', 'wall_timber_shopfront_red', 'wall_timber_shopfront_green', 'fence_plank', 'palisade_log']):
    prow.add(PIECES[name][0], 0, (i * 4.5 * 0.866 - 3, 0, i * 4.5 * 0.5 + 7))
render(prow, os.path.join(OUT, 'preview_props.jpg'), size=(2200, 1100), yaw=30)
plans = {}; row = Mesh(); lrow = Mesh(); lrow_w = Mesh(); xoff = 0.0
for name, spec in PLANS.items():
    pl = make_plan(**spec); full = build(spec); lod = build_lod(spec)
    full.write(os.path.join(OUT, f'plan_{name}.gltf')); lod.write(os.path.join(OUT, f'lod_{name}.gltf'))
    p = wonk_params(spec['seed']); ry = len(spec['storeys']) * H
    lod_w = build_lod(spec).deform(lambda P: wonk(P, p, spec['nx'], ry))
    xoff += spec['nx'] + 1.6
    off = (xoff * 0.866, 0, xoff * 0.5); row.add(full, 0, off); lrow.add(lod_w, 0, off); xoff += spec['nx'] + 1.6
    plans[name] = dict(cells_x=spec['nx'], cells_z=spec['nz'], storeys=spec['storeys'], roof=spec['roof'], half_x=spec['nx'], half_z=spec['nz'], roof_y=ry,
                       pieces=len(pl), triangles=full.tris(), example_file=f'plan_{name}.gltf', example_seed=spec['seed'],
                       lod_file=f'lod_{name}.gltf', lod_triangles=lod.tris(), placements=pl, furnish=furnish(**spec))
shutil.copyfile(os.path.join(OUT, 'plan_house_small.gltf'), os.path.join(OUT, 'example_house.gltf'))
fort = Mesh()
for i, x in enumerate((-16, -8, 0, 8, 16)): fort.add(PIECES['bridge_stone_ramp' if i in (0, 4) else 'bridge_stone_span'][0], 0, (x, 0, 0))
for x in (-4, 4): fort.add(PIECES['bridge_stone_pier'][0], 0, (x, 0, 0))
fort.add(PIECES['town_tower_stone'][0], 0, (-9, 0, -12)); fort.add(PIECES['town_tower_stone'][0], 0, (11, 0, -12))
for x in (-6, -4, -2, 4, 6, 8): fort.add(PIECES['town_wall_stone'][0], 0, (x, 0, -12))
ww = Mesh(); ww.add(PIECES['town_wall_stairs'][0], 0, (0, 0, 0)); ww.add(PIECES['town_wall_wide'][0], 0, (4, 0, 0)); ww.add(PIECES['town_wall_wide'][0], 0, (6, 0, 0)); render(ww, os.path.join(OUT, 'preview_wall_stairs.jpg'), size=(1400, 900), yaw=215, pitch=35)
fort.add(PIECES['town_gate_stone'][0], 0, (1, 0, -12)); fort.add(PIECES['gate_door_plank'][0], -30, (-0.2, 0, -11.1)); fort.add(PIECES['gate_door_plank'][0], 210, (2.2, 0, -11.1))
fort.write(os.path.join(OUT, 'example_bridge_and_wall.gltf'))
render(fort, os.path.join(OUT, 'preview_bridge_and_wall.jpg'), size=(2000, 1200), yaw=30, pitch=35)
SEEDS = [3, 11, 27]
three = Mesh()
for i, s in enumerate(SEEDS): three.add(build(PLANS['house_small'], seed=s), 0, (i * 6.9, 0, i * 4.0))
stages = Mesh(); n = len(plans['house_small']['placements']); pl = plans['house_small']['placements']
cuts = [max(i for i, q in enumerate(pl) if q['storey'] == 0 and q['stage'] == 'frame') + 1, max(i for i, q in enumerate(pl) if q['storey'] == 0) + 1,
        max(i for i, q in enumerate(pl) if q['stage'] != 'roof') + 1, n]
for i, c in enumerate(cuts): stages.add(build(PLANS['house_small'], upto=c), 0, (i * 6.9, 0, i * 4.0))
inter = Mesh(); sp = PLANS['house_small']; plh = make_plan(**sp)
inter.add(assemble([q for q in plh if q['storey'] == 0 and q['stage'] != 'roof' and not (q['piece'].startswith('beam'))]), 0, (0, 0, 0))
for q in furnish(**sp):
    if q['storey'] == 0: inter.add(PROPS[q['prop']][0], q['rot_y'], (q['x'], q['y'], q['z']))
render(inter, os.path.join(OUT, 'preview_interior.jpg'), size=(1400, 1000), yaw=35, pitch=55)
for n_ in ('inn', 'waystation'):   # the taprooms with the roof and the upper storey off
    tap = Mesh(); sp = PLANS[n_]; tap.add(assemble([q for q in make_plan(**sp) if q['storey'] == 0 and q['stage'] != 'roof' and not q['piece'].startswith('beam')]), 0, (0, 0, 0))
    for q in furnish(**sp):
        if q['storey'] == 0: tap.add((PROPS.get(q['prop']) or PIECES[q['prop']])[0], q['rot_y'], (q['x'], q['y'], q['z']))
    render(tap, os.path.join(OUT, f'preview_taproom_{n_}.jpg'), size=(1400, 1000), yaw=20, pitch=42)
sheet = Mesh()
for i, name in enumerate(PIECES): sheet.add(PIECES[name][0], 0, ((i % 9) * 3.4, 0, -(i // 9) * 6.0))
render(build(PLANS['house_small']), os.path.join(OUT, 'preview_house.jpg'))
render(three, os.path.join(OUT, 'preview_three_houses.jpg'), size=(2000, 1000), yaw=30)
render(row, os.path.join(OUT, 'preview_plans.jpg'), size=(2800, 1000), yaw=30)
ang = Mesh(); ang2 = Mesh()
for i, n_ in enumerate(('waystation',)):
    ang.add(build(PLANS[n_]), 0, (i * 17, 0, 0)); ang2.add(build(PLANS[n_]), 180, (i * 17, 0, 0))
render(ang, os.path.join(OUT, 'preview_waystation.jpg'), size=(2800, 1000), yaw=30)
render(ang2, os.path.join(OUT, 'preview_waystation_back.jpg'), size=(2800, 1000), yaw=30)
render(ch, os.path.join(OUT, 'preview_angles_back.jpg'), size=(2400, 900), yaw=215, pitch=40)
render(lrow, os.path.join(OUT, 'preview_lods.jpg'), size=(2800, 1000), yaw=30)
render(stages, os.path.join(OUT, 'preview_build_stages.jpg'), size=(2200, 900), yaw=30)
render(sheet, os.path.join(OUT, 'preview_pieces.jpg'), size=(1800, 1200), yaw=25)
# ---- use spots: where a person stands to use a piece or prop, in its own measure (before its rot_y and position are applied) ----
# pos = where the feet go, face = the body's rotation about Y in degrees (a figure faces +Z at 0), clip = the movement that fits best.
def _sp(use, clip, x, y, z, face, note=None):
    d = dict(use=use, clip=clip, pos=[x, y, z], face=face)
    if note: d['note'] = note
    return d
def _front(clip, z, x=0.0, use='work', note=None): return _sp(use, clip, x, 0, z, 180, note)     # stands on the +Z side, looking at the prop
def _back(clip, z, x=0.0, use='work', note=None): return _sp(use, clip, x, 0, z, 0, note)        # stands on the -Z side, looking towards +Z
_door = [_sp('outside', 'walk', 0, 0, 0.7, 180, 'walk straight through to the other spot'), _sp('inside', 'walk', 0, 0, -0.7, 0)]
_ring3 = lambda use, clip, r, note=None: [_sp(use, clip, round(r * math.sin(math.radians(a)), 2), 0, round(r * math.cos(math.radians(a)), 2), a - 180 if a > 0 else a + 180, note) for a in (0, 60, 120, 180, -120, -60)]
USE_SPOTS = {
    **{n: _door for n in ('wall_blacktimber_door', 'wall_shop_door_teal', 'wall_shop_door_red', 'wall_shop_door_bluegrey', 'partition_bars_door')},
    'walkway_raised_plank': [_sp('stand', 'idle', 0, 0, 0.8, 0, 'looking out')], 'walkway_covered_slate': [_sp('stand', 'talk', 0, 0, 1.0, 90)],
    'coach_open': [_sp('board', 'walk', 0, 0, -2.9, 0, 'at the step'), _sp('driver', 'drive', 0.35, 1.07, 1.72, 0)] + [_sp('passenger', 'sit', x, 1.0, z, 0) for z in (0.6, -0.5, -1.6) for x in (-0.42, 0.42)]
        + [_sp('load', 'carry', 0, 0, -2.9, 0, 'handing goods up; the load bed is where coach_load_goods sits, over the two rear benches'), _sp('horse', 'walk', 0, 0, 3.3, 0, 'one horse between the shafts; for a pair put them at x -0.55 and 0.55')],
    'coach_stop': [_sp('wait', 'sit', -0.5, 0, 0.43, 0), _sp('wait', 'talk_seated', 0.4, 0, 0.43, 0), _sp('wait', 'idle', 1.3, 0, 0.6, 0)],
    'fire_open': _ring3('sit', 'warm_hands', 1.45, 'on the ground; also eat_ground, talk_ground, sit_ground'), 'fire_embers': _ring3('sit', 'sit_ground', 1.45),
    'fire_cooking': [_sp('cook', 'stir_squat', 0, 0, 0.95, 180)] + _ring3('sit', 'eat_ground', 1.6)[1:], 'spit_roast': [_sp('cook', 'stir', 1.75, 0, 0, -90, 'turning the handle')],
    'log_seat': [_sp('sit', 'warm_hands_seated', x, 0, 0, 0, 'either way round; also eat, drink, talk_seated') for x in (-0.45, 0.45)], 'washtub': [_front('knead', 0.75)],
    'manger_hay': [_sp('beast', 'graze', 0, 0, 1.35, 180, 'an ox, cow or horse, head at the manger'), _sp('work', 'fork', 0.7, 0, 1.0, 180)], 'straw_bedding': [_sp('beast', 'rest', 0, 0, 0, 180)],
    'dung_heap': [_front('fork', 1.9)], 'dung_barrow': [_back('push_cart', -1.35, use='push')], 'milk_churn': [_front('stir', 0.5)], 'milking_stool': [_sp('sit', 'milk', 0, -0.09, 0, 0)], 'field_stubble': [_front('reap', 0)],
    'stocks': [_sp('locked', 'locked', 0, 0, -0.72, 0)], 'wanted_board': [_front('idle', 1.1, use='read')], 'shackles_wall': [_sp('prisoner', 'sit_ground', 0, 0, 0.5, 0)], 'straw_pallet': [_sp('sleep', 'sleep', 0, 0.13, 0.85, 0, 'lie along the bed, head at -Z')],
    'shelter_branches': [_sp('sit', 'sit_ground', -0.6, 0, -0.1, 0), _sp('sit', 'talk_ground', 0.6, 0, 0, -20)], 'lookout_tree': [_sp('foot', 'climb_ladder', 0, 0, 0.75, 180), _sp('watch', 'idle', 0.6, 3.17, 0.6, 0)], 'roadblock_logs': [_sp('ambush', 'threaten', -1.8, 0, -1.2, 0), _sp('ambush', 'threaten', 1.6, 0, -1.2, 0)],
    **{g: [_front('talk', 1.1, use='buy'), _sp('sell', 'serve', 1.2, 0, 0, 0)] for g in ('goods_fruit', 'goods_cloth', 'goods_pots', 'goods_books', 'goods_cages')},
    # pieces
    **{n: _door for n in ('wall_timber_door', 'wall_stone_door', 'wall_brick_door', 'wall_timber_door_porch', 'wall_stone_door_porch', 'wall_timber_door_wide', 'partition_timber_door')},
    'stairs_plank_steep': [_sp('foot', 'walk', 0, 0, 1.4, 180), _sp('top', 'walk', 0, H, -0.85, 180), _sp('step_off', 'walk', -1.0, H, -0.6, 90, 'sideways off the top; in the plans (rot_y 90) this is towards +Z')],
    'stairs_plank': [_sp('foot', 'walk', 0, 0, 2.4, 180), _sp('top', 'walk', 0, H, -1.85, 180), _sp('step_off', 'walk', -1.0, H, -1.6, 90, 'sideways off the top; in the plans (rot_y 90) this is towards +Z')],
    'stairs_outside': [_sp('foot', 'walk', -2.4, 0, 0.65, 90), _sp('top', 'walk', 1.0, H, 0.65, 180, 'the landing; the door wall is straight ahead'), _sp('step_off', 'walk', 1.0, H, -0.7, 180, 'inside, through the door')],
    'stairs_outside_r': [_sp('foot', 'walk', 2.4, 0, 0.65, -90), _sp('top', 'walk', -1.0, H, 0.65, 180, 'the landing; the door wall is straight ahead'), _sp('step_off', 'walk', -1.0, H, -0.7, 180, 'inside, through the door')],
    'ladder_plank': [_sp('foot', 'climb_ladder', -0.5, 0, 0.55, 180, 'climb in a straight line from here to top'), _sp('top', 'climb_ladder', -0.5, H, -0.3, 180), _sp('step_off', 'walk', -0.5, H, 0.5, 0, 'on the hatch floor above')],
    'balcony_plank': [_sp('stand', 'idle', 0, 0, 0.65, 0, 'looking out')],
    'wall_timber_shopfront_red': [_sp('serve', 'serve', 0, 0, -0.6, 0, 'inside, behind the hatch'), _sp('customer', 'idle', 0, 0, 1.75, 180)],
    'wall_timber_shopfront_green': [_sp('serve', 'serve', 0, 0, -0.6, 0, 'inside, behind the hatch'), _sp('customer', 'idle', 0, 0, 1.75, 180)],
    'fireplace_stone': [_sp('warm', 'warm_hands_squat', 0, 0, -1.7, 0, 'in the room, facing the fire'), _sp('cook', 'stir', 0.3, 0, -1.6, 0)],
    # rest
    'bench': [_sp('sit', 'sit', -0.4, 0, 0, 0, 'either way round: face 0 or 180'), _sp('sit', 'sit', 0.4, 0, 0, 0, 'either way round: face 0 or 180')],
    'stool': [_sp('sit', 'sit', 0, 0, 0, 0, 'any direction')],
    'bed': [_sp('sleep', 'sleep', 0, 0.55, 0.85, 0, 'feet here, head lands on the pillow at -Z'), _sp('get_in', 'idle', 0.95, 0, 0.3, -90)],
    'healer_cot': [_sp('sleep', 'sleep', 0, 0.5, 0.85, 0, 'the patient'), _sp('tend', 'knead', 0.9, 0, 0, -90, 'the healer at the bedside')],
    'bedroll': [_sp('sleep', 'sleep', 0, 0.12, 0.85, 0)],
    'campfire': [_sp('sit', 'warm_hands', 0, 0, 1.3, 180, 'on the ground'), _sp('sit', 'sit_ground', 1.3, 0, 0, -90, 'on the ground'), _sp('sit', 'eat_ground', -1.3, 0, 0, 90, 'on the ground')],
    'writing_desk': [_sp('work', 'sit', 0, 0, 0.75, 180, 'on the desk\'s own stool')],
    # trade work places
    'anvil': [_front('hammer', 0.75, 0.1)], 'forge': [_front('fork', 1.1, note='tending the coals')], 'workbench': [_front('hammer', 0.95)], 'mason_bench': [_front('hammer', 0.9)],
    'sawhorse': [_front('saw', 0.8)], 'sawmill_frame': [_front('saw', 1.45, 0.7), _sp('feed', 'push_cart', -3.0, 0, 0, 90, 'pushing the log along the carriage')],
    'loom': [_front('knead', 0.9, note='weaving')], 'tailor_table': [_front('knead', 0.95, note='cutting and stitching')], 'mannequin': [_front('knead', 0.85, note='fitting')],
    'bread_oven': [_front('fork', 1.4, note='the peel going in and out')], 'butcher_block': [_front('chop', 0.9)], 'hearth_cauldron': [_front('fork', 1.3, note='stirring')], 'spit_roast': [_front('knead', 0.8, note='turning the spit')],
    'brewing_vat': [_front('fork', 1.3, note='stirring')], 'tanning_vat': [_front('fork', 1.4, note='stirring hides')], 'tanning_frame': [_front('knead', 1.0, note='scraping')],
    'mortar_table': [_front('knead', 0.85, note='grinding')], 'apothecary_shelf': [_front('idle', 0.7)], 'herb_rack': [_front('knead', 0.6)], 'bookshelf': [_front('idle', 0.7)], 'cloth_shelf': [_front('idle', 0.7)],
    'notice_board': [_front('idle', 0.9, use='read')], 'market_scales': [_back('serve', -0.7), _front('idle', 0.8, use='customer')], 'cupboard': [_front('idle', 0.8, use='open')], 'chest_ironbound': [_front('idle', 0.85, use='open')],
    'bar_run': [_back('serve', -0.55, note='between the bar and the casks'), _front('idle', 0.95, -0.5, use='customer'), _front('idle', 0.95, 0.5, use='customer')],
    'bar_counter': [_back('serve', -0.45, note='between the counter and the shelf'), _front('idle', 1.0, -0.6, use='customer'), _front('idle', 1.0, 0.6, use='customer')],
    'market_stall_red': [_back('serve', -1.15), _front('idle', 1.2, use='customer')], 'market_stall_green': [_back('serve', -1.15), _front('idle', 1.2, use='customer')],
    'market_stall_plain': [_back('serve', -0.95), _front('idle', 1.0, use='customer')],
    'well': [_front('knead', 1.45, note='hauling the rope')], 'trough': [_front('fork', 0.8)], 'chicken_coop': [_front('knead', 1.6, note='feeding')], 'beehive_skep': [_front('knead', 0.85)],
    # gathering
    'tree_fellable': [_sp('work', 'chop', 0.95, 0, 0, -90)], 'tree_oak_gnarled': [_sp('work', 'chop', 1.5, 0, 0.2, -90)], 'tree_pine_dark': [_sp('work', 'chop', 0.9, 0, 0, -90)], 'tree_dead': [_sp('work', 'chop', 1.4, 0, 0, -90)],
    'tree_pine_snowy': [_sp('work', 'chop', 0.9, 0, 0, -90)], 'tree_fallen': [_front('saw', 1.0, note='cutting it up')], 'tree_stump': [_front('chop', 0.95, note='splitting logs on it')],
    'rock_outcrop': [_front('mine', 2.1)], 'rock_outcrop_worked': [_front('mine', 2.0)], 'ore_outcrop': [_front('mine', 1.95)], 'cliff_crag': [_front('mine', 3.9)],
    'mine_entrance': [_front('mine', 0.9, 0.3, note='at the face just inside the mouth'), _sp('enter', 'walk', 0, 0, 3.2, 180, 'on the cart track, walking in')],
    'ore_cart': [_back('push_cart', -1.35, use='push', note='pushes it towards +Z')], 'quarry_hoist': [_sp('work', 'knead', 1.5, 0, -1.82, -90, 'at the windlass handle'), _front('idle', 2.6, use='guide', note='steadying the block')],
    'field_wheat': [_front('fork', 2.4, note='or stand anywhere in the crop')], 'field_cabbage': [_front('knead', 2.3)], 'haystack': [_front('fork', 2.1)], 'plough': [_back('push_cart', -2.3, use='push')],
    'fish_rack': [_front('knead', 0.9)], 'log_pile': [_front('carry', 1.05, use='take')], 'stone_pile': [_sp('take', 'carry', 0.85, 0, 0, -90)], 'plank_stack': [_front('carry', 0.95, use='take')], 'block_stack': [_front('carry', 0.7, use='take')],
    # travel
    'cart': [_sp('pull', 'push_cart', 0, 0, 2.3, 0, 'between the shafts, moving towards +Z')], 'boat_rowing': [_sp('row', 'row', 0, 0.3, 0.2, 180, 'seated facing the stern; the boat moves towards +Z'), _sp('passenger', 'sit', 0, 0.3, -1.2, 0)],
    'coach_passenger': [_sp('board', 'walk', 0, 0, -2.9, 0), _sp('driver', 'drive', 0.32, 1.12, 1.66, 0)] + [_sp('passenger', 'sit', x, 1.1, z, 0) for z in (0.2, -1.25) for x in (-0.4, 0.4)],
    'harbour_crane': [_sp('work', 'walk', 0, 0, -0.9, 0, 'walking in the treadwheel, roughly')], 'mooring_post': [_front('knead', 0.7, note='tying up')], 'hitching_post': [_front('knead', 0.7)],
    'war_drum': [_front('hammer', 1.2, note='a troll drumming; trolls have no hammer clip, use attack')], 'troll_cookfire': [_front('idle', 1.9)],
}
for _n in USE_SPOTS: assert _n in PIECES or _n in PROPS, _n

# ---- which building, props, tool and figure each trade uses ----
def _tr(group, figure, plans, props, tool=None, clips=()): return dict(group=group, figure=figure, plans=plans, props=props, tool=tool, clips=list(clips))
TRADES = {
    'coachman': _tr('transport', 'coachman', ['waystation'], ['coach_open', 'coach_load_goods', 'coach_stop', 'mail_satchel', 'parcel_stack', 'trunk_travel'], None, ['drive', 'carry', 'talk']),
    'herdsman': _tr('food', 'farmer', ['cattle_shed', 'cattle_shed_small'], ['manger_hay', 'straw_bedding', 'dung_heap', 'dung_barrow', 'milking_stool', 'bucket_water', 'milk_churn'], 'tool_dungfork', ['fork', 'push_cart', 'milk']),
    'jailer': _tr('infrastructure', 'jailer', ['jail'], ['stocks', 'wanted_board', 'straw_pallet', 'shackles_wall', 'jail_keys'], None, ['idle', 'walk', 'guard']),
    'robber': _tr('outlaw', 'robber', [], ['shelter_branches', 'lookout_tree', 'roadblock_logs', 'stash_hidden', 'fire_open', 'log_seat', 'bedroll'], 'tool_cudgel', ['threaten', 'attack', 'sit_ground']),
    'woodcutter': _tr('resources', 'woodcutter', ['sawmill'], ['tree_fellable', 'tree_oak_gnarled', 'tree_pine_dark', 'tree_stump', 'log_pile', 'tree_fallen'], 'tool_axe', ['chop', 'carry']),
    'sawyer': _tr('resources', 'carpenter', ['sawmill'], ['sawmill_frame', 'sawhorse', 'log_pile', 'plank_stack'], 'tool_saw', ['saw', 'carry']),
    'miner': _tr('resources', 'miner', [], ['mine_entrance', 'ore_outcrop', 'ore_cart', 'mine_support', 'ore_lump'], 'tool_pickaxe', ['mine', 'push_cart', 'carry']),
    'quarryman': _tr('resources', 'miner', [], ['rock_outcrop', 'rock_outcrop_worked', 'quarry_hoist', 'stone_pile', 'block_stack'], 'tool_pickaxe', ['mine', 'carry']),
    'farmer': _tr('food', 'farmer', ['barn', 'windmill'], ['field_wheat', 'field_cabbage', 'haystack', 'sheaf_stook', 'plough', 'trough', 'scarecrow', 'chicken_coop', 'beehive_skep', 'hay_bale'], None, ['fork', 'carry', 'push_cart']),
    'fisher': _tr('food', 'townsman', [], ['boat_rowing', 'jetty_section', 'fish_rack'], None, ['row', 'knead']),
    'baker': _tr('food', 'baker', ['bakery'], ['bread_oven', 'table', 'sack'], None, ['knead', 'fork', 'serve']),
    'butcher': _tr('food', 'townsman', ['butchers_shop'], ['butcher_block', 'meat_rack'], None, ['chop', 'serve']),
    'cook': _tr('food', 'innkeeper', ['inn'], ['hearth_cauldron', 'spit_roast', 'fireplace_stone'], None, ['fork', 'knead']),
    'brewer': _tr('hospitality', 'innkeeper', ['inn'], ['brewing_vat', 'barrel'], None, ['fork', 'carry']),
    'innkeeper': _tr('hospitality', 'innkeeper', ['inn', 'waystation'], ['bar_counter', 'bar_run', 'bar_flap', 'bar_canopy', 'bar_canopy_short', 'back_bar', 'table', 'bench', 'bed', 'stool'], None, ['serve', 'carry']),
    'smith': _tr('making', 'smith', ['smithy'], ['forge', 'anvil', 'workbench', 'trough'], 'tool_hammer', ['hammer', 'fork']),
    'carpenter': _tr('infrastructure', 'carpenter', ['workshop'], ['workbench', 'sawhorse', 'plank_stack', 'footbridge_plank'], 'tool_saw', ['saw', 'hammer', 'carry']),
    'builder': _tr('infrastructure', 'builder', ['workshop'], ['mason_bench', 'block_stack', 'plank_stack', 'stone_pile'], 'tool_hammer', ['hammer', 'carry']),
    'tailor': _tr('textiles', 'townswoman', ['tailors_shop'], ['tailor_table', 'mannequin', 'cloth_shelf', 'loom'], None, ['knead']),
    'tanner': _tr('textiles', 'townsman', ['tannery'], ['tanning_vat', 'tanning_frame'], None, ['fork', 'knead']),
    'healer': _tr('medical', 'healer', ['infirmary'], ['healer_cot', 'apothecary_shelf', 'mortar_table', 'herb_rack'], None, ['knead']),
    'scribe': _tr('commerce_law', 'merchant', ['scribes_office'], ['writing_desk', 'bookshelf', 'notice_board'], None, ['sit']),
    'merchant': _tr('commerce_law', 'merchant', ['shop', 'market_hall'], ['market_stall_red', 'market_stall_green', 'market_stall_plain', 'market_scales', 'crate', 'barrel'], None, ['serve', 'carry']),
    'carter': _tr('transport', 'courier', ['waystation'], ['cart', 'wagon_covered', 'coach_passenger', 'hitching_post', 'milestone'], None, ['push_cart', 'walk']),
    'sailor': _tr('transport', 'townsman', [], ['ship_cog', 'quay_section', 'harbour_crane', 'mooring_post', 'boat_rowing'], None, ['row', 'carry']),
    'courier': _tr('communication', 'courier', ['waystation'], ['notice_board', 'signpost', 'milestone'], None, ['run']),
    'town_crier': _tr('information', 'townsman', ['market_hall'], ['notice_board'], None, ['idle']),
    'guard': _tr('infrastructure', 'guard', ['watchtower'], ['lantern_post'], 'tool_sword', ['guard', 'thrust', 'attack']),
    'priest': _tr('medical', 'townsman', ['chapel'], ['bench', 'gravestone', 'grave_cross'], None, ['idle']),
    'miller': _tr('food', 'farmer', ['windmill'], ['sack'], None, ['carry', 'climb_ladder']),
}
for _t in TRADES.values():
    for _p in _t['plans']: assert _p in PLANS, _p
    for _p in _t['props'] + ([_t['tool']] if _t['tool'] else []): assert _p in PROPS or _p in PIECES, _p

def _scene(rows):  # rows of (kind, name, x, y, z, rot): kind is 'prop', 'piece' or 'plan'
    return [dict({k: n}, x=x, y=y, z=z, rot_y=r) for k, n, x, y, z, r in rows]
_ring = [(round(15 * math.sin(math.radians(a)), 1), round(15 * math.cos(math.radians(a)), 1), a) for a in (-75, -55, -35, 35, 55, 75, 105, 130, 155, 180, 205, 230, 255)]
def _lane_rows():
    rows = []; x = -14   # fronts on z = -2 and z = +2; every house touches the next
    for name, w, d in (('lane_gable_house', 4, 8), ('lane_house_arcade', 6, 8), ('lane_shop_gallery', 6, 4), ('lane_gable_narrow', 4, 6), ('lane_house_narrow', 2, 4), ('lane_shop', 4, 4)): rows.append(('plan', name, x + w / 2, 0, -2 - d / 2, 0)); x += w
    x = -14
    for name, w, d in (('lane_shop', 4, 4), ('lane_house_narrow', 2, 4), ('lane_gable_narrow', 4, 6), ('lane_gable_house', 4, 8), ('lane_shop_gallery', 6, 4), ('lane_corner_turret', 8, 4)): rows.append(('plan', name, x + w / 2 + (1 if 'corner' in name else 0), 0, 2 + d / 2, 180)); x += w
    for x in range(-15, 15, 2): rows += [('piece', 'paving_flagstone', x, 0, z, 0) for z in (-1, 1)]
    rows += [('prop', 'lane_arch_planted', 13.0, 0, 0, 90), ('piece', 'niche_figure', -10.0, 0, -2, 0), ('prop', 'goods_fruit', -5.2, 0, -1.2, 0), ('prop', 'goods_books', 1.5, 0, -1.2, 0), ('prop', 'goods_cloth', -7, 0, 1.2, 180), ('prop', 'goods_pots', 5, 0, -1.3, 0), ('prop', 'goods_cages', 0.4, 0, 1.25, 180), ('prop', 'crate', -11.5, 0, 1.3, 15), ('prop', 'barrel', 8.7, 0, -1.4, 0)]
    return rows
SCENES = {
    'robber_hideout': dict(description='Robbers camp about 16 m across in a clearing, open towards +Z', placements=_scene([('prop', 'fire_open', 0, 0, 0, 0), ('prop', 'spit_roast', 0, 0, 0, 20), ('prop', 'log_seat', 0, 0, 2.0, 0), ('prop', 'log_seat', -2.1, 0, 0.2, 80), ('prop', 'shelter_branches', -4.2, 0, -3.2, 35), ('prop', 'shelter_branches', 3.6, 0, -3.8, -30), ('prop', 'lookout_tree', 7, 0, 1.5, -20), ('prop', 'stash_hidden', 0.3, 0, -5.2, 0), ('prop', 'loot_heap', -7, 0, 0.5, 40), ('prop', 'bedroll', -3.0, 0, -1.6, 60), ('prop', 'bedroll', 3.4, 0, -1.8, -40), ('prop', 'roadblock_logs', -5.5, 0, 6.0, 20), ('prop', 'tree_dead', 5.0, 0, -8, 0), ('prop', 'bush_bramble', -8, 0, -4.5, 0), ('prop', 'bush_bramble', 8.2, 0, -4.0, 0)])),
    'coach_yard': dict(description='Coach stop: a loaded open coach, a stop post, luggage and parcels; the coach faces +X', placements=_scene([('prop', 'coach_open', 0, 0, 0, 90), ('prop', 'coach_load_goods', 0, 0, 0, 90), ('prop', 'coach_stop', -0.5, 0, -3.2, 0), ('prop', 'trunk_travel', 1.6, 0, -2.7, 15), ('prop', 'parcel_stack', 2.8, 0, -2.6, -20), ('prop', 'mail_satchel', -1.8, 0, -2.7, 0), ('prop', 'trough', 4.5, 0, -2.4, 0), ('prop', 'hay_bale', -3.4, 0, -2.4, 0)])),
    'village_green_fire': dict(description='Evening fire on the green with log seats and a cooking pot', placements=_scene([('prop', 'fire_open', 0, 0, 0, 0), ('prop', 'log_seat', 0, 0, 2.0, 0), ('prop', 'log_seat', 2.0, 0, -0.2, 90), ('prop', 'log_seat', -1.7, 0, -1.2, 55), ('prop', 'fire_cooking', 5, 0, -1.5, 0), ('prop', 'firewood_stack', 3.4, 0, -3.6, 0), ('prop', 'washtub', 6.8, 0, 0.6, 0), ('prop', 'bucket_water', 5.9, 0, 0.3, 0)])),
    'market_lane': dict(description='Crowded market lane 4 m wide along X between two rows of touching lane houses (fronts on z = -2 and z = +2), flagstones, an arch at the +X end. Shows how the lane plans sit wall to wall with jetties, bays, a raised walk and covered walks over the lane edge',
        placements=_scene(_lane_rows())),
    'troll_camp': dict(description='Troll camp about 32 m across on flat ground; the gap in the spiked ring faces +Z, with the clan totems either side of it',
        placements=_scene([('prop', 'troll_tent', -8, 0, -4, 55), ('prop', 'troll_tent_low', 8, 0, -5, -50), ('prop', 'troll_tent_flap', 0, 0, -10, 0),
            ('prop', 'troll_cookfire', 0, 0, 0, 0), ('prop', 'war_drum', 4.5, 0, 3, -30), ('prop', 'troll_totem', -3.2, 0, 14, 10), ('prop', 'troll_totem', 3.2, 0, 14, -10),
            ('prop', 'bone_pile', 3, 0, -2.5, 40), ('prop', 'bone_pile', -5, 0, 2.5, 0), ('prop', 'prisoner_cage', -10, 0, 5, 25), ('prop', 'loot_heap', 5.5, 0, -10, 0),
            ('prop', 'trophy_rack', 10.5, 0, 2, -70), ('prop', 'troll_rock', -2.5, 0, 1.5, 0), ('prop', 'troll_rock', -3.1, 0, 0.9, 50), ('prop', 'tree_fallen', -2, 0, 4.5, 10),
            ('prop', 'hollow_tree_hovel', 12.5, 0, -11.5, -40), ('prop', 'tree_dead', -14, 0, -10, 0), ('prop', 'tree_dead', 16, 0, 9, 120), ('prop', 'boulder_mossy', -12, 0, 11, 0)]
            + [('prop', 'barricade_spiked', x, 0, z, a) for x, z, a in _ring])),
    'harbour': dict(description='Small harbour: 24 m of stone quay along X with its water side on +Z (water level about y = -1.5), a cog alongside, crane, jetty and warehouses behind',
        placements=_scene([('prop', 'quay_section', x, 0, 0, 0) for x in (-10, -6, -2, 2, 6, 10)] + [
            ('prop', 'ship_cog', -1, -2.5, 5.6, 90), ('prop', 'harbour_crane', -7, 0, -0.4, 0), ('prop', 'mooring_post', 9.5, 0, 1.1, 0),
            ('prop', 'jetty_section', 14, -1, 0, 0), ('prop', 'jetty_section', 14, -1, 4, 0), ('prop', 'jetty_section', 14, -1, 8, 0), ('prop', 'boat_rowing', 16.4, -1.75, 6, 8),
            ('prop', 'barrel', -3.5, 0, -0.6, 0), ('prop', 'barrel', -2.7, 0, -1.0, 0), ('prop', 'crate', -4.6, 0, -1.2, 15), ('prop', 'crate', 3, 0, -0.5, -10), ('prop', 'sack', 3.9, 0, -0.9, 0),
            ('prop', 'plank_stack', 7, 0, -1, 90), ('prop', 'cart', 0.5, 0, -3.5, 100), ('prop', 'fish_rack', 15.5, 0, -4, 90), ('prop', 'lantern_post', -11.5, 0, -1.5, 0), ('prop', 'lantern_post', 11.5, 0, -1.5, 0),
            ('prop', 'market_stall_green', 10, 0, -5, 0), ('prop', 'coach_passenger', -12, 0, -6, 90),
            ('plan', 'workshop', -5, 0, -9, 0), ('plan', 'inn', 6, 0, -12, 0), ('plan', 'waystation', -16, 0, -12, 0)])),
}
json.dump(dict(units='metres, Y up', cell=CELL, storey_height=STOREY, wall_thickness=THICK, roof_rise=ROOF_RISE,
               rules=['Walls sit on cell edges: origin is bottom centre of the wall, local +Z faces outward.',
                      'Floors and roof slopes sit on cell centres; a floor top is at y = 0 of its storey.',
                      'Roof slope: eave on local +Z, rises roof_rise to local -Z. Deeper roofs stack slopes: each tier is one cell further in and roof_rise higher, with gable_timber_block under the gable.',
                      'Gable: low at local -X, roof_rise high at local +X; rotate 90 or -90 to sit under a slope.',
                      'Posts go on perimeter grid points, beams on wall lines at each storey top. Door origin is its hinge edge. Rotate everything in 90 degree steps about Y.',
                      'Stairs in plans run along the back wall (rot_y 90: foot towards +X with a clear cell in front, top towards -X, step off towards +Z). Houses two cells deep use stairs_plank_steep (one cell); deeper ones use stairs_plank (two cells). Every floor cell above a flight is left out.',
                      'Each plan has a furnish list: prop, x, y, z, rot_y, storey.',
                      'Bridge pieces are 8 m long along X with a 6 m deck, top at y = 0: ramp, then spans, with a pier under each join between spans. Town walls run along X with the outside on +Z; towers and gates are 4 m wide.',
                      'Placements are listed in build order. stage is floor, frame, walls or roof; storey counts from 0. Show the first N to draw a half-built house.'],
               wonk=dict(how='Pieces are straight and pre-cut into 0.5 m squares. After placing them, move every vertex with wonk() from build_kit.py, in building space '
                             '(origin at the footprint centre on the ground), using one set of parameters per building. Neighbouring pieces stay joined because the '
                             'movement depends only on position. Do it once on the CPU when a building changes, or port wonk() to a vertex shader. It also works on the lod_ meshes.',
                         parameters_from_seed='wonk_params(seed) in build_kit.py', inputs='half_x and roof_y from the plan'),
               materials={k: dict(texture='textures/' + v[0], metres_per_tile=v[1]) for k, v in MATS.items()},
               pieces=info, props=props, plans=plans, scenes=SCENES, use_spots=USE_SPOTS, trades=TRADES,
               example_house=dict(file='example_house.gltf', note='same as plans.house_small, baked with wonk seed 3', placements=plans['house_small']['placements'])),
          open(os.path.join(OUT, 'kit.json'), 'w'), indent=1)
print({k: (v['pieces'], v['triangles'], v['lod_triangles']) for k, v in plans.items()})
# Carts, wagons and coaches are made by vehicles.py beside this file; it replaces the four older props of the same names.
import subprocess
subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'vehicles.py'), os.path.abspath(__file__), OUT], check=True)
subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'trade_stations.py'), OUT], check=True)
