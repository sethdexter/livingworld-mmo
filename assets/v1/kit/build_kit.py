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
    'timber': ('wall_timber_plaster.png', 4.0, 0),
    'stone': ('wall_stone.png', 3.0, 0),
    'slate': ('roof_slate.png', 3.0, 0),
    'planks': ('wood_planks.png', 2.0, 0),
    'window': ('window_leaded.png', 1.0, 0.6),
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
                     doubleSided=(mat == 'window'))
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

def roof_slope(over_l=0.0, over_r=0.0):  # one cell; eave at +Z (y=0), rises ROOF_RISE to -Z; thick, with eave overhang
    m = Mesh(); th = 0.26; ov = 0.5; s = MATS['slate'][1]
    d = np.array([0, ROOF_RISE, -CELL]); L0 = np.linalg.norm(d); d /= L0
    up = np.array([0, CELL, ROOF_RISE]) / L0 * th
    lo, hi = np.array([0, 0, W]) - d * ov, np.array([0, ROOF_RISE, -W]); L = L0 + ov
    x0, x1 = -W - over_l, W + over_r
    def q(a, b): return [np.array([x0, *a[1:]]), np.array([x1, *a[1:]]), np.array([x1, *b[1:]]), np.array([x0, *b[1:]])]
    c = (lo + hi) / 2 + up / 2
    m.poly(q(lo + up, hi + up), 'slate', c, [(x0 / s, L / s), (x1 / s, L / s), (x1 / s, 0), (x0 / s, 0)])
    m.poly(q(lo, hi), 'planks', c)
    m.poly(q(lo, lo + up), 'planks', c); m.poly(q(hi, hi + up), 'planks', c)
    for x in (x0, x1):
        m.poly([(x, *lo[1:]), (x, *hi[1:]), (x, *(hi + up)[1:]), (x, *(lo + up)[1:])], 'planks', c)
    return m

def ridge():  # ridge beam, one cell long, origin on the ridge line at roof-rise height
    m = Mesh(); m.box((-W, 0.0, -0.3), (W, 0.42, 0.3), 'planks'); return m

def gable(mat):  # right triangle wall under a roof slope: low at -X, high at +X
    m = Mesh(); a, b, c3 = (-W, 0), (W, 0), (W, ROOF_RISE); cen = (W / 3, ROOF_RISE / 3, 0)
    m.poly([(*a, T), (*b, T), (*c3, T)], mat, cen); m.poly([(*a, -T), (*b, -T), (*c3, -T)], mat, cen)
    for p, q in ((a, b), (b, c3), (c3, a)):
        m.poly([(*p, -T), (*q, -T), (*q, T), (*p, T)], 'planks', cen)
    return m

def chimney():  # fat stone stack with a cap, origin at its base centre
    m = Mesh(); m.box((-0.45, 0, -0.45), (0.45, 2.6, 0.45), 'stone'); m.box((-0.58, 2.6, -0.58), (0.58, 2.85, 0.58), 'stone'); return m

PIECES = {
    'wall_timber': (wall('timber'), 'Plain timber-frame wall'),
    'wall_timber_window': (wall_hole('timber', -0.4, 0.4, 1.1, 2.1, True), 'Timber wall with a leaded window'),
    'wall_timber_door': (wall_hole('timber', -0.5, 0.5, 0, 2.1, False), 'Timber wall with a doorway (add door_plank)'),
    'wall_stone': (wall('stone'), 'Plain stone wall'),
    'wall_stone_window': (wall_hole('stone', -0.4, 0.4, 1.1, 2.1, True), 'Stone wall with a leaded window'),
    'wall_stone_door': (wall_hole('stone', -0.5, 0.5, 0, 2.1, False), 'Stone wall with a doorway (add door_plank)'),
    'door_plank': (door(), 'Door leaf, origin on the hinge so it can swing'),
    'floor_plank': (floor(), 'Floor or ceiling, one cell'),
    'post_oak': (post(), 'Thick corner post, hides wall joins'),
    'beam_oak': (beam(), 'Heavy beam along the outside of a wall at a storey line'),
    'stairs_plank': (stairs(), 'Stairs, one storey up over two cells'),
    'roof_slate_slope': (roof_slope(), 'Roof slope, one cell, steep, with eave overhang'),
    'roof_slate_slope_end_l': (roof_slope(over_l=0.4), 'Roof slope that also overhangs the gable on its local -X side'),
    'roof_slate_slope_end_r': (roof_slope(over_r=0.4), 'Roof slope that also overhangs the gable on its local +X side'),
    'roof_ridge': (ridge(), 'Ridge beam, one cell'),
    'gable_timber': (gable('timber'), 'Triangular wall under a roof slope'),
    'chimney_stone': (chimney(), 'Stone chimney stack'),
}

# Example house: 2 x 2 cells, stone ground floor, timber upper floor, slate roof. [piece, x, y, z, rotation about Y in degrees]
HOUSE = []
for storey, base in ((0, 'stone'), (1, 'timber')):
    y = storey * H
    for i in (-1, 1):
        front = f'wall_{base}_door' if (storey == 0 and i == -1) else f'wall_{base}_window' if (storey == 1 or i == 1) else f'wall_{base}'
        HOUSE += [[front, i, y, 2, 0], [f'wall_{base}_window' if (storey == 1 and i == 1) else f'wall_{base}', i, y, -2, 180],
                  [f'wall_{base}_window' if i == 1 else f'wall_{base}', 2, y, i, 90], [f'wall_{base}', -2, y, i, -90]]
        HOUSE += [['beam_oak', i, y + H, 2, 0], ['beam_oak', i, y + H, -2, 180], ['beam_oak', 2, y + H, i, 90], ['beam_oak', -2, y + H, i, -90]]
        for j in (-1, 1):
            HOUSE += [['floor_plank', i, y, j, 0], ['post_oak', 2 * i, y, 2 * j, 0]]
HOUSE.append(['door_plank', -1.5, 0, 2, -35])
for i in (-1, 1):
    HOUSE += [['floor_plank', i, 2 * H, 1, 0], ['floor_plank', i, 2 * H, -1, 0], ['roof_ridge', i, 2 * H + ROOF_RISE, 0, 0],
              ['roof_slate_slope_end_' + ('r' if i == 1 else 'l'), i, 2 * H, 1, 0], ['roof_slate_slope_end_' + ('l' if i == 1 else 'r'), i, 2 * H, -1, 180]]
for x in (-2, 2):
    HOUSE += [['gable_timber', x, 2 * H, 1, 90], ['gable_timber', x, 2 * H, -1, -90]]
HOUSE.append(['chimney_stone', 1.3, 2 * H + 0.9, -0.7, 0])
HOUSE_INFO = dict(half_x=2.0, half_z=2.0, roof_y=2 * H)


def wonk_params(seed):
    r = np.random.default_rng(seed)
    return dict(lean_x=float(r.choice([-1, 1]) * r.uniform(0.03, 0.065)), lean_z=float(r.choice([-1, 1]) * r.uniform(0.02, 0.05)), twist=float(r.uniform(-0.02, 0.02)),
                sag=float(r.uniform(0.35, 0.6)), flare=float(r.uniform(0.13, 0.2)), phase=[float(v) for v in r.uniform(0, 6.28, 3)])

def wonk(P, p, half_x, roof_y):
    """The crookedness. P is N x 3 in building space (origin: footprint centre at ground level)."""
    x, y, z = P[:, 0].copy(), P[:, 1].copy(), P[:, 2].copy()
    sm = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))
    fl = p['flare'] * sm((y - 2.5) / 1.0) + 0.012 * y           # upper floors swell out over the ground floor
    x, z = x * (1 + fl), z * (1 + fl)
    a = p['twist'] * y; c, s = np.cos(a), np.sin(a)             # slow twist with height
    x, z = x * c + z * s, -x * s + z * c
    k = y * (1 + 0.08 * y)                                      # lean, growing faster higher up
    x += p['lean_x'] * k + 0.09 * np.sin(0.9 * y + p['phase'][0]) * np.minimum(y, 1)
    z += p['lean_z'] * k + 0.09 * np.sin(1.1 * y + p['phase'][1]) * np.minimum(y, 1)
    y2 = y + 0.035 * y * np.sin(0.8 * P[:, 0] + 0.6 * P[:, 2] + p['phase'][2])                     # floors not level
    y2 -= p['sag'] * sm((y - roof_y) / 1.2) * np.cos(np.pi * P[:, 0] / (2 * half_x + 1.6))       # ridge sags in the middle
    return np.stack([x, y2, z], 1)

def build_house(seed):
    m = Mesh()
    for name, x, y, z, rot in HOUSE: m.add(PIECES[name][0], rot, (x, y, z))
    p = wonk_params(seed)
    return m.deform(lambda P: wonk(P, p, HOUSE_INFO['half_x'], HOUSE_INFO['roof_y']))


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
SEEDS = [3, 11, 27]
houses = [build_house(s) for s in SEEDS]
houses[0].write(os.path.join(OUT, 'example_house.gltf'))
row = Mesh()
for i, h in enumerate(houses): row.add(h, 0, (i * 6.9, 0, i * 4.0))
sheet = Mesh()  # every piece laid out for the preview
for i, name in enumerate(PIECES): sheet.add(PIECES[name][0], 0, ((i % 6) * 3.4, 0, -(i // 6) * 6.0))
render(houses[0], os.path.join(OUT, 'preview_house.jpg'))
render(houses[0], os.path.join(OUT, 'preview_house_back.jpg'), yaw=215)
render(row, os.path.join(OUT, 'preview_three_houses.jpg'), size=(2000, 1000), yaw=30)
render(sheet, os.path.join(OUT, 'preview_pieces.jpg'), size=(1800, 1100), yaw=25)
json.dump(dict(units='metres, Y up', cell=CELL, storey_height=STOREY, wall_thickness=THICK, roof_rise=ROOF_RISE,
               rules=['Walls sit on cell edges: origin is bottom centre of the wall, local +Z faces outward.',
                      'Floors and roof slopes sit on cell centres; a floor top is at y = 0 of its storey.',
                      'Roof slope: eave on local +Z, rises roof_rise to local -Z. Two facing slopes make a ridge; put roof_ridge on the ridge line at storey top + roof_rise.',
                      'Gable: low at local -X, roof_rise high at local +X; rotate 90 or -90 to sit under a slope.',
                      'Posts go on cell corners, beams on wall lines at each storey top. Door origin is its hinge edge. Rotate everything in 90 degree steps about Y.',
                      'Stairs: 1 m wide, start at local z = +2 and reach one storey up at z = -2.'],
               wonk=dict(how='Pieces are straight and pre-cut into 0.5 m squares. After placing them, move every vertex with wonk() from build_kit.py, in building space '
                             '(origin at the footprint centre on the ground), using one set of parameters per building. Neighbouring pieces stay joined because the '
                             'movement depends only on position. Do it once on the CPU when a building changes, or port wonk() to a vertex shader.',
                         parameters_from_seed='wonk_params(seed) in build_kit.py', example_seeds=SEEDS, example_parameters=wonk_params(SEEDS[0]),
                         inputs=dict(half_x=HOUSE_INFO['half_x'], roof_y=HOUSE_INFO['roof_y'])),
               materials={k: dict(texture='textures/' + v[0], metres_per_tile=v[1]) for k, v in MATS.items()},
               pieces=info, example_house=dict(file='example_house.gltf', note='baked with wonk seed %d' % SEEDS[0],
                                               placements=[dict(piece=p, x=x, y=y, z=z, rot_y=r) for p, x, y, z, r in HOUSE])),
          open(os.path.join(OUT, 'kit.json'), 'w'), indent=1)
print({k: v['triangles'] for k, v in info.items()}, 'house tris', houses[0].tris())
