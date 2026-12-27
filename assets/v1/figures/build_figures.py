"""Builds low-poly figures as glTF: one file per figure, nodes body/head/arm_l/arm_r/leg_l/leg_r (+ extras),
origins at the joints, standing straight, facing +Z, origin between the feet. One shared material and atlas.
Vertex colour is white where a per-person cloth tint applies and black elsewhere.
usage: figures.py <textures_dir> <out_dir>
"""
import sys, os, json, base64, math
import numpy as np
from PIL import Image, ImageFilter

TEX, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
TILES = ['cloth', 'cloth_dark', 'skin', 'face', 'leather', 'wood', 'metal', 'hair', 'troll_skin', 'troll_face', 'hide', 'linen']
G = 4; TS = 256

def make_atlas():
    def load(n): return Image.open(os.path.join(TEX, n)).convert('RGB').resize((TS, TS), Image.LANCZOS)
    def grey(im, mean):
        a = np.asarray(im.convert('L')).astype(np.float32); a = (a - a.mean()) * 0.6 + mean
        return Image.fromarray(np.clip(np.stack([a] * 3, 2), 0, 255).astype(np.uint8))
    def mul(im, f, tint=(1, 1, 1)):
        return Image.fromarray(np.clip(np.asarray(im).astype(np.float32) * f * np.array(tint), 0, 255).astype(np.uint8))
    face = load('face_townsperson.png'); linen = load('cloth_linen_dirty.png'); leather = load('leather_worn.png')
    skin_col = np.asarray(face).reshape(-1, 3).astype(np.float32); skin_col = np.median(skin_col, 0)
    skin = np.asarray(grey(linen, 128)).astype(np.float32) / 128 * skin_col
    t = dict(cloth=grey(linen, 205), cloth_dark=grey(load('cloth_wool_brown.png'), 150), skin=Image.fromarray(np.clip(skin, 0, 255).astype(np.uint8)),
             face=face, leather=leather, wood=load('wood_planks.png'), metal=mul(grey(load('ground_scree.png'), 135), 1, (1.0, 0.95, 0.9)),
             hair=mul(leather, 0.55), troll_skin=load('skin_troll.png'), troll_face=load('face_troll.png'), hide=load('cloth_hide_tent.png'), linen=linen)
    at = Image.new('RGB', (G * TS, G * TS))
    for i, n in enumerate(TILES): at.paste(t[n], ((i % G) * TS, (i // G) * TS))
    at.save(os.path.join(OUT, 'figures_atlas.png'))
    mask = Image.new('L', (G * TS, G * TS), 0)  # same layout: white on the tintable cloth tiles
    for n in ('cloth', 'cloth_dark'):
        i = TILES.index(n); mask.paste(255, ((i % G) * TS, (i // G) * TS, (i % G + 1) * TS, (i // G + 1) * TS))
    mask.save(os.path.join(OUT, 'figures_tint_mask.png'))
    return np.asarray(at)

def tile_uv(tile, u, v):  # u, v in 0..1 inside the tile, inset to avoid bleeding
    i = TILES.index(tile); m = 0.06
    return (((i % G) + m + u * (1 - 2 * m)) / G, ((i // G) + m + v * (1 - 2 * m)) / G)

class Part:
    def __init__(self): self.pos, self.nrm, self.uv, self.col, self.idx = [], [], [], [], []
    def quad(self, pts, tile, center):
        pts = [np.asarray(p, float) for p in pts]
        n = np.cross(pts[1] - pts[0], pts[2] - pts[0]); n /= max(np.linalg.norm(n), 1e-9)
        uv = [(0, 1), (1, 1), (1, 0), (0, 0)][:len(pts)] if len(pts) == 4 else [(0, 1), (1, 1), (0.5, 0)]
        if np.dot(n, np.mean(pts, 0) - np.asarray(center, float)) < 0:
            pts = pts[::-1]; uv = uv[::-1]; n = -n
        b = len(self.pos); c = 1.0 if tile in ('cloth', 'cloth_dark') else 0.0
        for p, t in zip(pts, uv):
            self.pos.append(p); self.nrm.append(n); self.uv.append(tile_uv(tile, *t)); self.col.append((c, c, c, 1.0))
        for i in range(1, len(pts) - 1): self.idx += [b, b + i, b + i + 1]
    def block(self, lo, hi, tile, top=(1, 1), front=None, cap=None):
        """Box from lo to hi; top = (x, z) scale of the upper face for a taper. front: tile for the +Z face. cap: tile for the top."""
        (x0, y0, z0), (x1, y1, z1) = lo, hi; cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
        def T(x, z): return (cx + (x - cx) * top[0], y1, cz + (z - cz) * top[1])
        b = [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)]; t = [T(x0, z0), T(x1, z0), T(x1, z1), T(x0, z1)]
        c = (cx, (y0 + y1) / 2, cz)
        self.quad([b[3], b[2], t[2], t[3]], front or tile, c)           # front +Z, texture upright
        self.quad([b[1], b[0], t[0], t[1]], tile, c)                    # back
        self.quad([b[2], b[1], t[1], t[2]], tile, c); self.quad([b[0], b[3], t[3], t[0]], tile, c)
        self.quad([t[3], t[2], t[1], t[0]], cap or tile, c); self.quad([b[0], b[1], b[2], b[3]], tile, c)
        return self
    def spike(self, lo, hi, tip_y, tile):
        (x0, y0, z0), (x1, _, z1) = lo, hi; q = [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)]; tip = ((x0 + x1) / 2, tip_y, (z0 + z1) / 2)
        c = ((x0 + x1) / 2, (y0 + tip_y) / 2, (z0 + z1) / 2)
        for k in range(4): self.quad([q[k], q[(k + 1) % 4], tip], tile, c)
        return self
    def tris(self): return len(self.idx) // 3


def human(kind):
    """1.8 m tall. Returns {node: (Part, translation, parent)}."""
    N = {}
    body = Part()
    if kind == 'townswoman':
        body.block((-0.34, 0.12, -0.26), (0.34, 0.98, 0.26), 'cloth', top=(0.72, 0.72))      # long skirt
        body.block((-0.25, 0.95, -0.17), (0.25, 1.36, 0.17), 'cloth_dark', top=(1.08, 1.0))  # bodice
        body.block((-0.2, 0.55, 0.2), (0.2, 1.05, 0.235), 'linen')                           # apron
    else:
        body.block((-0.3, 0.95, -0.2), (0.3, 1.36, 0.2), 'cloth', top=(0.88, 0.85))          # chest
        body.block((-0.4, 0.6, -0.27), (0.4, 0.97, 0.27), 'cloth', top=(0.78, 0.78))         # tunic skirt
        body.block((0.2, 0.78, 0.2), (0.33, 0.95, 0.3), 'leather')                           # pouch
        if kind == 'townsman': body.block((-0.34, 0.9, -0.3), (0.34, 1.38, -0.2), 'cloth_dark', top=(0.85, 1.0))  # short cape          # tunic
        body.block((-0.33, 0.93, -0.22), (0.33, 1.02, 0.22), 'leather')                        # belt
        if kind == 'builder': body.block((-0.22, 0.55, 0.17), (0.22, 1.3, 0.215), 'leather') # apron
        if kind == 'guard': body.block((-0.32, 1.02, -0.21), (0.32, 1.38, 0.21), 'leather', top=(0.86, 0.86))  # jerkin
    N['body'] = (body, (0, 0, 0), None)
    head = Part().block((-0.2, 0, -0.2), (0.2, 0.46, 0.22), 'skin', front='face', cap='hair', top=(1.12, 1.08))
    if kind == 'townsman': head.block((-0.24, 0.1, -0.25), (0.24, 0.52, 0.08), 'cloth_dark', top=(0.8, 0.75))      # hood
    if kind == 'townswoman': head.block((-0.24, 0.02, -0.25), (0.24, 0.5, 0.06), 'linen', top=(0.95, 0.9))         # headscarf
    if kind == 'builder': head.block((-0.24, 0.34, -0.24), (0.24, 0.53, 0.18), 'leather', top=(0.8, 0.8))              # cap
    if kind == 'guard':
        head.block((-0.23, 0.32, -0.23), (0.23, 0.55, 0.25), 'metal', top=(0.7, 0.7)); head.block((-0.34, 0.3, -0.34), (0.34, 0.34, 0.36), 'metal')  # kettle hat
    head.block((-0.05, 0.15, 0.22), (0.05, 0.29, 0.31), 'skin', top=(0.6, 0.6))                                        # nose
    if kind == 'townswoman': head.block((-0.1, 0.22, -0.36), (0.1, 0.4, -0.24), 'linen')                               # bun under the scarf
    N['head'] = (head, (0, 1.34, 0.02), 'body')
    for s, sx in (('l', 1), ('r', -1)):
        arm = Part().block((-0.1, -0.5, -0.1), (0.1, 0.0, 0.1), 'cloth' if kind != 'townswoman' else 'cloth_dark', top=(0.75, 0.75))
        arm.block((-0.11, -0.7, -0.11), (0.11, -0.5, 0.11), 'skin')
        N['arm_' + s] = (arm, (sx * 0.36, 1.33, 0), 'body')
        leg = Part().block((-0.11, -0.66, -0.11), (0.11, 0.0, 0.11), 'cloth_dark', top=(1.2, 1.2))
        leg.block((-0.14, -0.85, -0.14), (0.14, -0.6, 0.26), 'leather', top=(0.85, 0.7))
        N['leg_' + s] = (leg, (sx * 0.15, 0.85, 0), 'body')
    if kind == 'guard':
        sp = Part().block((-0.025, -0.75, -0.025), (0.025, 1.55, 0.025), 'wood').spike((-0.06, 1.55, -0.02), (0.06, 1.55, 0.02), 1.9, 'metal')
        N['tool_r'] = (sp, (0, -0.58, 0.12), 'arm_r')
    if kind == 'builder':
        hm = Part().block((-0.02, -0.02, 0.0), (0.02, 0.02, 0.42), 'wood').block((-0.05, -0.1, 0.36), (0.05, 0.1, 0.48), 'metal')
        N['tool_r'] = (hm, (0, -0.58, 0.08), 'arm_r')
    return N

def troll(kind):
    """About 3.2 m tall, hunched, long arms."""
    N = {}
    body = Part().block((-0.72, 1.15, -0.45), (0.72, 2.5, 0.5), 'troll_skin', top=(1.25, 0.9))
    body.block((-0.6, 1.3, 0.35), (0.6, 2.1, 0.85), 'troll_skin', top=(0.75, 0.6))
    body.block((-0.78, 0.9, -0.5), (0.78, 1.5, 0.9), 'hide', top=(0.97, 0.97))
    if kind == 'troll_warrior':
        body.block((-0.45, 2.0, 0.42), (0.45, 2.45, 0.62), 'metal'); body.block((-0.8, 1.48, -0.52), (0.8, 1.6, 0.92), 'leather')
    body.block((-0.65, 2.0, -0.8), (0.65, 2.6, -0.2), 'troll_skin', top=(0.65, 0.6))                   # hump
    for sx in (1, -1): body.block((min(sx * 0.6, sx * 1.25), 2.15, -0.35), (max(sx * 0.6, sx * 1.25), 2.5, 0.3), 'troll_skin', top=(0.8, 0.8))  # shoulders
    N['body'] = (body, (0, 0, 0), None)
    head = Part().block((-0.45, 0, -0.38), (0.45, 0.85, 0.4), 'troll_skin', front='troll_face', top=(0.8, 0.8))
    head.block((-0.15, 0.2, 0.38), (0.15, 0.52, 0.68), 'troll_skin', top=(0.6, 0.5))                       # nose
    for sx in (1, -1): head.block((sx * 0.4 - 0.03, 0.3, -0.25), (sx * 0.4 + 0.03, 0.62, 0.02), 'troll_skin') if False else head.block((min(sx * 0.42, sx * 0.78), 0.3, -0.12), (max(sx * 0.42, sx * 0.78), 0.62, -0.04), 'troll_skin', top=(1.0, 1.0))  # ears
    head.block((-0.42, 0.6, 0.3), (0.42, 0.7, 0.46), 'troll_skin', top=(0.9, 0.8))                       # brow
    head.block((-0.2, 0.78, -0.3), (0.2, 0.98, 0.1), 'hair', top=(0.5, 0.5))                             # hair tuft
    for sx in (1, -1): head.spike((min(sx * 0.14, sx * 0.24), 0.2, 0.4), (max(sx * 0.14, sx * 0.24), 0.2, 0.5), 0.42, 'linen')  # tusks
    N['head'] = (head, (0, 2.32, 0.38), 'body')
    for s, sx in (('l', 1), ('r', -1)):
        arm = Part().block((-0.23, -1.25, -0.23), (0.23, 0.0, 0.23), 'troll_skin', top=(0.8, 0.8))
        arm.block((-0.29, -1.7, -0.27), (0.29, -1.25, 0.31), 'troll_skin')
        if kind == 'troll_warrior' and s == 'l': arm.block((-0.26, -0.3, -0.26), (0.26, 0.12, 0.26), 'metal', top=(0.8, 0.8))  # pauldron
        N['arm_' + s] = (arm, (sx * 1.08, 2.4, 0.05), 'body')
        leg = Part().block((-0.24, -0.95, -0.24), (0.24, 0.0, 0.24), 'troll_skin', top=(1.1, 1.1))
        leg.block((-0.28, -1.2, -0.26), (0.28, -0.92, 0.44), 'troll_skin')
        N['leg_' + s] = (leg, (sx * 0.42, 1.2, 0), 'body')
    if kind == 'troll_warrior':
        cl = Part().block((-0.09, -0.09, -0.3), (0.09, 0.09, 0.6), 'wood').block((-0.2, -0.2, 0.6), (0.2, 0.2, 1.7), 'wood', top=(1, 1))
        cl.block((-0.22, -0.22, 1.2), (0.22, 0.22, 1.35), 'metal')
        N['club_r'] = (cl, (0, -1.45, 0.25), 'arm_r')
    return N

def quadruped(kind):
    """Nodes body, head, leg_fl, leg_fr, leg_bl, leg_br (+ tail). Facing +Z."""
    d = dict(ox=dict(w=0.42, top=1.5, belly=0.75, L=1.0, coat='leather', legs='hair', hw=0.24, hh=0.5, hl=0.6),
             horse=dict(w=0.3, top=1.6, belly=0.95, L=1.0, coat='hair', legs='hair', hw=0.16, hh=0.36, hl=0.62),
             sheep=dict(w=0.3, top=0.95, belly=0.42, L=0.55, coat='linen', legs='hair', hw=0.13, hh=0.26, hl=0.32))[kind]
    w, top, belly, L = d['w'], d['top'], d['belly'], d['L']; N = {}
    N['body'] = (Part().block((-w, belly, -L), (w, top, L), d['coat'], top=(0.8, 0.95)), (0, 0, 0), None)
    head = Part()
    if kind == 'horse':
        head.block((-0.13, -0.15, -0.2), (0.13, 0.75, 0.2), d['coat'], top=(0.8, 0.8))                      # neck
        head.block((-d['hw'], 0.5, 0.0), (d['hw'], 0.5 + d['hh'], d['hl']), d['coat'], top=(0.8, 0.9))
        head.block((-0.03, 0.2, -0.24), (0.03, 0.85, -0.18), 'leather')                                     # mane
    else:
        head.block((-d['hw'], -d['hh'] * 0.6, 0.0), (d['hw'], d['hh'] * 0.4, d['hl']), 'hair' if kind == 'sheep' else d['coat'], top=(0.85, 0.9))
        if kind == 'ox':
            for sx in (1, -1): head.block((min(sx * 0.22, sx * 0.55), 0.14, 0.05), (max(sx * 0.22, sx * 0.55), 0.22, 0.13), 'linen')
    N['head'] = (head, (0, top - 0.12, L - 0.05), 'body')
    lw = 0.1 if kind != 'sheep' else 0.06
    for nm, sx, sz in (('leg_fl', 1, 1), ('leg_fr', -1, 1), ('leg_bl', 1, -1), ('leg_br', -1, -1)):
        N[nm] = (Part().block((-lw, -belly - 0.05, -lw), (lw, 0.0, lw), d['legs'], top=(1.3, 1.3)), (sx * (w - lw - 0.03), belly + 0.05, sz * (L - lw - 0.05)), 'body')
    N['tail'] = (Part().block((-0.04, -0.6 if kind != 'sheep' else -0.15, -0.04), (0.04, 0.0, 0.04), 'hair'), (0, top - 0.1, -L), 'body')
    return N

def raven():
    """Nodes body, head, wing_l, wing_r. About 0.6 m long so it reads from the game camera. Facing +Z."""
    N = {}
    body = Part().block((-0.12, 0.12, -0.3), (0.12, 0.36, 0.14), 'hair', top=(0.8, 0.9))
    body.block((-0.08, 0.14, -0.55), (0.08, 0.2, -0.3), 'hair'); body.block((-0.05, 0, -0.03), (-0.02, 0.12, 0.0), 'metal'); body.block((0.02, 0, -0.03), (0.05, 0.12, 0.0), 'metal')
    N['body'] = (body, (0, 0, 0), None)
    N['head'] = (Part().block((-0.09, 0, -0.08), (0.09, 0.18, 0.1), 'hair').block((-0.03, 0.04, 0.1), (0.03, 0.1, 0.26), 'metal', top=(0.6, 1.0)), (0, 0.33, 0.1), 'body')
    for s, sx in (('l', 1), ('r', -1)):
        N['wing_' + s] = (Part().block((min(0, sx * 0.05), -0.2, -0.38), (max(0, sx * 0.05), 0.02, 0.1), 'hair'), (sx * 0.12, 0.34, 0), 'body')
    return N

FIGS = {'townsman': human('townsman'), 'townswoman': human('townswoman'), 'guard': human('guard'), 'builder': human('builder'),
        'troll': troll('troll'), 'troll_warrior': troll('troll_warrior'),
        'ox': quadruped('ox'), 'horse': quadruped('horse'), 'sheep': quadruped('sheep'), 'raven': raven()}

def write(nodes, path):
    buf = b''; views = []; accs = []; meshes = []; gn = []; names = list(nodes)
    def acc(arr, ctype, typ, target, mm=False):
        nonlocal buf
        raw = arr.tobytes(); off = len(buf); buf += raw + b'\0' * (-len(raw) % 4)
        views.append(dict(buffer=0, byteOffset=off, byteLength=len(raw), target=target))
        a = dict(bufferView=len(views) - 1, componentType=ctype, count=len(arr), type=typ)
        if mm: a['min'] = arr.min(0).tolist(); a['max'] = arr.max(0).tolist()
        accs.append(a); return len(accs) - 1
    for nm in names:
        p, tr, par = nodes[nm]
        meshes.append(dict(name=nm, primitives=[dict(material=0, indices=acc(np.array(p.idx, 'u2'), 5123, 'SCALAR', 34963), attributes=dict(
            POSITION=acc(np.array(p.pos, 'f4'), 5126, 'VEC3', 34962, True), NORMAL=acc(np.array(p.nrm, 'f4'), 5126, 'VEC3', 34962),
            TEXCOORD_0=acc(np.array(p.uv, 'f4'), 5126, 'VEC2', 34962), COLOR_0=acc(np.array(p.col, 'f4'), 5126, 'VEC4', 34962)))]))
        gn.append(dict(name=nm, mesh=len(meshes) - 1, translation=list(map(float, tr))))
    for i, nm in enumerate(names):
        par = nodes[nm][2]
        if par: gn[names.index(par)].setdefault('children', []).append(i)
    name = os.path.splitext(os.path.basename(path))[0]
    gn.append(dict(name=name, children=[i for i, nm in enumerate(names) if nodes[nm][2] is None]))
    g = dict(asset=dict(version='2.0', generator='livingworld figures.py'), scene=0, scenes=[dict(nodes=[len(gn) - 1])], nodes=gn, meshes=meshes,
             materials=[dict(name='figure', pbrMetallicRoughness=dict(baseColorTexture=dict(index=0), metallicFactor=0.0, roughnessFactor=1.0))],
             textures=[dict(source=0, sampler=0)], images=[dict(uri='figures_atlas.png')],
             samplers=[dict(magFilter=9729, minFilter=9987, wrapS=33071, wrapT=33071)], accessors=accs, bufferViews=views,
             buffers=[dict(byteLength=len(buf), uri='data:application/octet-stream;base64,' + base64.b64encode(buf).decode())])
    json.dump(g, open(path, 'w'))

def world(nodes, nm):
    p, tr, par = nodes[nm]; t = np.array(tr, float)
    return t + world(nodes, par) if par else t

def render(items, atlas, path, size=(2200, 1000), yaw=25, pitch=20, bg=(38, 36, 40)):
    """items: list of (nodes, offset, tint). Simple orthographic z-buffer renderer for checking the figures."""
    ya, pa = math.radians(yaw), math.radians(pitch)
    Ry = np.array([[math.cos(ya), 0, math.sin(ya)], [0, 1, 0], [-math.sin(ya), 0, math.cos(ya)]])
    Rx = np.array([[1, 0, 0], [0, math.cos(pa), -math.sin(pa)], [0, math.sin(pa), math.cos(pa)]]); R = Rx @ Ry
    tris = []
    for nodes, off, tint in items:
        for nm, (p, tr, par) in nodes.items():
            P = (np.array(p.pos) + world(nodes, nm) + np.array(off)) @ R.T
            for k in range(0, len(p.idx), 3): tris.append((P[p.idx[k:k + 3]], np.array(p.uv)[p.idx[k:k + 3]], p.nrm[p.idx[k]], p.col[p.idx[k]][0], tint))
    allp = np.concatenate([t[0] for t in tris]); lo, hi = allp.min(0), allp.max(0)
    sc = min((size[0] - 60) / (hi[0] - lo[0]), (size[1] - 60) / (hi[1] - lo[1]))
    img = np.empty((size[1], size[0], 3), np.uint8); img[:] = bg; zb = np.full((size[1], size[0]), -1e9, np.float32)
    light = np.array([0.45, 0.8, 0.4]); light /= np.linalg.norm(light); A = atlas.shape[0]
    for P, UV, n, c, tint in tris:
        sx = (P[:, 0] - (lo[0] + hi[0]) / 2) * sc + size[0] / 2; sy = size[1] / 2 - (P[:, 1] - (lo[1] + hi[1]) / 2) * sc
        x0, x1 = int(max(sx.min(), 0)), int(min(sx.max() + 1, size[0] - 1)); y0, y1 = int(max(sy.min(), 0)), int(min(sy.max() + 1, size[1] - 1))
        den = (sy[1] - sy[2]) * (sx[0] - sx[2]) + (sx[2] - sx[1]) * (sy[0] - sy[2])
        if x1 < x0 or y1 < y0 or abs(den) < 1e-9: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        w0 = ((sy[1] - sy[2]) * (gx - sx[2]) + (sx[2] - sx[1]) * (gy - sy[2])) / den
        w1 = ((sy[2] - sy[0]) * (gx - sx[2]) + (sx[0] - sx[2]) * (gy - sy[2])) / den; w2 = 1 - w0 - w1
        z = w0 * P[0, 2] + w1 * P[1, 2] + w2 * P[2, 2]
        ok = (w0 >= 0) & (w1 >= 0) & (w2 >= 0) & (z > zb[y0:y1 + 1, x0:x1 + 1])
        if not ok.any(): continue
        u = w0 * UV[0, 0] + w1 * UV[1, 0] + w2 * UV[2, 0]; v = w0 * UV[0, 1] + w1 * UV[1, 1] + w2 * UV[2, 1]
        col = atlas[np.clip((v * A).astype(int), 0, A - 1), np.clip((u * A).astype(int), 0, A - 1)].astype(np.float32)
        if c > 0.5: col = col * np.array(tint)
        col = np.clip(col * (0.5 + 0.6 * max(float(n @ light), 0)), 0, 255).astype(np.uint8)
        img[y0:y1 + 1, x0:x1 + 1][ok] = col[ok]; zb[y0:y1 + 1, x0:x1 + 1][ok] = z[ok]
    Image.fromarray(img).save(path, quality=90)

atlas = make_atlas(); info = {}
TINTS = [(0.55, 0.42, 0.3), (0.45, 0.5, 0.38), (0.62, 0.3, 0.26), (0.4, 0.45, 0.55), (0.6, 0.55, 0.4), (0.5, 0.4, 0.45)] * 2
items = []; x = 0.0
for i, (name, nodes) in enumerate(FIGS.items()):
    write(nodes, os.path.join(OUT, f'figure_{name}.gltf'))
    hgt = max(float((np.array(p.pos)[:, 1] + world(nodes, nm)[1]).max()) for nm, (p, _, _) in nodes.items())
    info[name] = dict(file=f'figure_{name}.gltf', nodes=list(nodes), triangles=sum(p.tris() for p, _, _ in nodes.values()), height_m=round(hgt, 2),
                      joints={nm: [round(float(v), 3) for v in world(nodes, nm)] for nm in nodes})
    x += 1.2 if 'troll' not in name else 2.4
    items.append((nodes, (x, 0, 0), TINTS[i])); x += 1.2 if 'troll' not in name else 2.4
render(items, atlas, os.path.join(OUT, 'preview_figures.jpg'), yaw=35)
render(items, atlas, os.path.join(OUT, 'preview_figures_back.jpg'), yaw=205)
json.dump(dict(units='metres, Y up, figures face +Z, origin between the feet', material='one shared material, texture figures_atlas.png (4 x 4 tiles)',
               tint='COLOR_0 is white on cloth that takes a per-person colour (painted light or mid grey) and black elsewhere; figures_tint_mask.png marks the same tiles in atlas space',
               atlas_tiles=TILES, animation='no skeleton: rotate arm_*, leg_* and head about their node origins (joints); tool_r and club_r are children of arm_r. Animals: leg_fl, leg_fr, leg_bl, leg_br, tail; raven: wing_l, wing_r',
               figures=info), open(os.path.join(OUT, 'figures.json'), 'w'), indent=1)
print({k: (v['triangles'], v['height_m']) for k, v in info.items()})
