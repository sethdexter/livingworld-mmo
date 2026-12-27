"""Builds low-poly figures as glTF: one file per figure, nodes body/head/arm_l/arm_r/leg_l/leg_r (+ extras),
origins at the joints, standing straight, facing +Z, origin between the feet. One shared material and atlas.
Vertex colour is white where a per-person cloth tint applies and black elsewhere.
usage: figures.py <textures_dir> <out_dir>
"""
import sys, os, json, base64, math
import numpy as np
from PIL import Image, ImageFilter

TEX, OUT = sys.argv[1], sys.argv[2]
JOINTS = len(sys.argv) > 3 and sys.argv[3] == 'joints'   # figures_v3: people get elbows (forearm_l/r) and knees (shin_l/r)
os.makedirs(OUT, exist_ok=True)
TILES = ['cloth', 'cloth_dark', 'skin', 'face', 'leather', 'wood', 'metal', 'hair', 'troll_skin', 'troll_face', 'hide', 'linen', 'oat', 'fleece', 'feather', 'bay', 'livery', 'straw', 'fur', 'clan']
G = 5; TS = 256
TINT = {'clan': (1.0, 0.0, 0.0, 1.0), 'cloth': (1.0, 0.0, 0.0, 1.0), 'cloth_dark': (1.0, 0.0, 0.0, 1.0), 'livery': (0.0, 1.0, 0.0, 1.0)}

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
             face=face, leather=leather, wood=load('wood_planks.png'), metal=mul(grey(load('ground_scree.png'), 92), 1, (0.95, 0.97, 1.0)),
             hair=mul(leather, 0.55), troll_skin=mul(load('skin_troll.png'), 0.9, (1.0, 0.97, 0.9)), troll_face=load('face_troll.png'), hide=load('cloth_hide_tent.png'), linen=linen, oat=mul(linen, 0.74, (1.0, 0.97, 0.88)), fleece=mul(linen, 0.66, (1.0, 0.96, 0.88)),
             feather=mul(grey(leather, 42), 1, (0.8, 0.88, 1.15)), bay=mul(leather, 0.85, (1.05, 0.95, 0.9)),
             livery=grey(linen, 215), straw=mul(load('roof_thatch.png'), 1.15), fur=mul(grey(load('cloth_hide_tent.png'), 70), 1, (1.0, 0.92, 0.82)), clan=grey(load('cloth_hide_tent.png'), 185))
    at = Image.new('RGB', (G * TS, G * TS))
    for i, n in enumerate(TILES): at.paste(t[n], ((i % G) * TS, (i // G) * TS))
    at.save(os.path.join(OUT, 'figures_atlas.png'))
    mask = Image.new('L', (G * TS, G * TS), 0)  # same layout: white on the tintable cloth tiles
    for n in TINT:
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
        b = len(self.pos); c = TINT.get(tile, (0.0, 0.0, 0.0, 1.0))
        for p, t in zip(pts, uv):
            self.pos.append(p); self.nrm.append(n); self.uv.append(tile_uv(tile, *t)); self.col.append(c)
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

    def _sq(self, P, Nn, UV, tile):
        b = len(self.pos); c = TINT.get(tile, (0.0, 0.0, 0.0, 1.0))
        for p, n, t in zip(P, Nn, UV):
            self.pos.append(np.asarray(p, float)); self.nrm.append(np.asarray(n, float)); self.uv.append(tile_uv(tile, *t)); self.col.append(c)
        self.idx += [b, b + 1, b + 2, b, b + 2, b + 3]
    def loft(self, rings, tile, n=8, axis='y', front=None, fw=1, cap=None):
        """Rounded tube through elliptical rings (t, a, b, ra, rb): t along the axis, (a, b) the centre and (ra, rb) the radii
        on the two other axes (y: x, z;  z: x, y;  x: y, z). Smooth normals. Segment 0 faces +Z (axis y) so `front` puts a
        tile (face, apron) across the 2 * fw + 1 front segments."""
        R = len(rings); th = [math.pi / 2 - math.pi / n + 2 * math.pi * k / n for k in range(n)]
        def pt(r, k):
            t, a, b, ra, rb = rings[r]; c, s = math.cos(th[k % n]), math.sin(th[k % n])
            return np.array({'y': (a + ra * c, t, b + rb * s), 'z': (a + ra * c, b + rb * s, t), 'x': (t, a + ra * c, b + rb * s)}[axis])
        V = [[pt(r, k) for k in range(n)] for r in range(R)]; cen = [np.mean(V[r], 0) for r in range(R)]
        FN = [[None] * n for _ in range(R - 1)]
        for r in range(R - 1):
            for k in range(n):
                q = [V[r][k], V[r][(k + 1) % n], V[r + 1][(k + 1) % n], V[r + 1][k]]
                f = np.cross(q[1] - q[0], q[3] - q[0]) + np.cross(q[3] - q[2], q[1] - q[2]); f /= max(np.linalg.norm(f), 1e-9)
                if f @ (np.mean(q, 0) - (cen[r] + cen[r + 1]) / 2) < 0: f = -f
                FN[r][k] = f
        def vn(r, k):
            s = sum(FN[rr][kk % n] for rr in (r - 1, r) if 0 <= rr < R - 1 for kk in (k - 1, k)); return s / max(np.linalg.norm(s), 1e-9)
        t0, t1 = rings[0][0], rings[-1][0]; vv = [1 - (rg[0] - t0) / ((t1 - t0) or 1) for rg in rings]
        for r in range(R - 1):
            for k in range(n):
                if front and (k <= fw or k >= n - fw):
                    j = k if k <= fw else k - n; u0 = 1 - (j + fw) / (2 * fw + 1); u1 = 1 - (j + fw + 1) / (2 * fw + 1); tl = front
                else:
                    u0 = ((k + n // 2) % n) / n; u1 = u0 + 1 / n; tl = tile
                P = [V[r][k], V[r][(k + 1) % n], V[r + 1][(k + 1) % n], V[r + 1][k]]
                Nn = [vn(r, k), vn(r, k + 1), vn(r + 1, k + 1), vn(r + 1, k)]; UV = [(u0, vv[r]), (u1, vv[r]), (u1, vv[r + 1]), (u0, vv[r + 1])]
                if np.cross(P[1] - P[0], P[2] - P[0]) @ FN[r][k] < 0: P, Nn, UV = P[::-1], Nn[::-1], UV[::-1]
                self._sq(P, Nn, UV, tl)
        mid = np.mean(cen, 0)
        for ring, tl in ((V[0], tile), (V[-1], cap or tile)):
            for k in range(1, n - 1): self.quad([ring[0], ring[k], ring[k + 1]], tl, mid)
        return self
    def tris(self): return len(self.idx) // 3

def R(y, rx, rz, cz=0.0, cx=0.0): return (y, cx, cz, rx, rz)

HUMANS = {  # trade looks: people are recognised by silhouette, headgear, apron, tool and livery, never by a name tag
    'townsman':   dict(over='cloak', hat='hood'),
    'townswoman': dict(base='woman', apron='oat', hat='scarf', shawl=True),
    'guard':      dict(over='jerkin', mantle=True, hat='kettle', tool='spear', hair=True),
    'guard_livery': dict(over='tabard', hat='kettle', tool='spear', hair=True),
    'builder':    dict(apron='leather', hat='cap', sleeves='rolled', tool='hammer', hair=True),
    'smith':      dict(apron='leather', hat='bald', sleeves='rolled', tool='hammer', belly=1.12),
    'baker':      dict(apron='oat', hat='coif', sleeves='rolled', belly=1.15),
    'innkeeper':  dict(base='woman', apron='oat', hat='coif', sleeves='rolled'),
    'healer':     dict(over='robe', hat='hood', tool='staff', satchel=True),
    'merchant':   dict(over='coat', hat='beret', belly=1.18, hair=True),
    'farmer':     dict(hat='straw', tool='fork', sleeves='rolled', hair=True),
    'farmwife':   dict(base='woman', apron='oat', hat='straw', shawl=True),
    'woodcutter': dict(mantle=True, hat='hood', tool='axe'),
    'miner':      dict(hat='cap', sleeves='rolled', tool='pick', satchel=True, hair=True),
    'courier':    dict(mantle=True, hat='beret', satchel=True, hair=True),
    'carpenter':  dict(apron='leather', hat='coif', sleeves='rolled', tool='saw'),
    'militia_sword': dict(over='jerkin', hat='kettle', tool='sword', shield=True, hair=True),
    'militia_maul':  dict(over='tabard', hat='hood', tool='maul'),
    'coachman':   dict(over='coat', hat='broad', tool='whip', hair=True),
    'robber':     dict(mantle=True, hat='hood', tool='cudgel', mask=True),
    'robber_blade': dict(over='jerkin', hat='broad', tool='sword', mask=True, hair=True),
    'jailer':     dict(over='jerkin', hat='coif', tool='keys', belly=1.18),
    'child_boy':  dict(hat='cap', hair=True, scale=0.6),
    'child_girl': dict(base='woman', apron='oat', hat='scarf', scale=0.6),
}

def human(kind):
    """About 1.9 m, stooped forward, big head, hands and feet. Returns {node: (Part, translation, parent)}."""
    sp = HUMANS[kind]; woman = sp.get('base') == 'woman'; over = sp.get('over'); hat = sp.get('hat'); B = sp.get('belly', 1.0)
    N = {}; body = Part(); k = 0.12 if woman else 0.2
    def RL(y, rx, rz, cz=0.0, cx=0.0): return R(y, rx, rz, cz + max(0.0, k * (y - 0.6)), cx)
    if woman:
        body.loft([RL(0.1, 0.47, 0.41), RL(0.4, 0.44, 0.38), RL(0.75, 0.36, 0.3, 0.01), RL(0.98, 0.23, 0.2, 0.02)], 'cloth', front=sp.get('apron'), fw=0)   # wide skirt and apron
        body.loft([RL(0.95, 0.24, 0.21, 0.02), RL(1.15, 0.28, 0.22, 0.03), RL(1.33, 0.27, 0.19, 0.03), RL(1.43, 0.12, 0.11, 0.03)], 'cloth_dark')
        if sp.get('shawl'): body.loft([RL(1.02, 0.06, 0.05, -0.2), RL(1.2, 0.33, 0.26, 0.0), RL(1.35, 0.32, 0.23, 0.02), RL(1.45, 0.16, 0.14, 0.03)], 'oat', n=5)
    else:
        if over == 'robe': body.loft([RL(0.12, 0.43, 0.37), RL(0.58, 0.4, 0.32)], 'cloth')
        body.loft([RL(0.56, 0.39, 0.31), RL(0.75, 0.35, 0.28 * B, 0.02 * B), RL(0.97, 0.31 * B, 0.27 * B, 0.04 * B), RL(1.2, 0.33, 0.24, 0.02), RL(1.34, 0.31, 0.21, 0.0), RL(1.43, 0.13, 0.12, 0.0)],
                  'cloth', front=sp.get('apron'), fw=0)                                                                                           # tunic with a paunch
        body.loft([RL(0.92, 0.335 * B, 0.285 * B, 0.035 * B), RL(1.0, 0.325 * B, 0.285 * B, 0.04 * B)], 'leather')                                # belt
        body.loft([RL(0.74, 0.07, 0.05, 0.31 * B, 0.24), RL(0.84, 0.09, 0.07, 0.31 * B, 0.24), RL(0.94, 0.06, 0.05, 0.3 * B, 0.24)], 'leather', n=6)  # pouch
        if over in ('cloak', 'coat'):
            body.loft([RL(0.38, 0.4, 0.2, -0.24, 0.03), RL(0.8, 0.39 * B, 0.24, -0.2, 0.02), RL(1.2, 0.38, 0.27, -0.06), RL(1.36, 0.36, 0.25, -0.01), RL(1.46, 0.2, 0.17, 0.0)], 'cloth_dark', n=7)
        if over == 'coat': body.loft([RL(1.28, 0.39, 0.29, 0.0), RL(1.4, 0.37, 0.27), RL(1.48, 0.2, 0.18)], 'fur')                                # fur collar
        if over == 'jerkin': body.loft([RL(0.99, 0.33, 0.285, 0.04), RL(1.2, 0.35, 0.26, 0.02), RL(1.36, 0.33, 0.23, 0.0), RL(1.44, 0.15, 0.14, 0.0)], 'leather')
        if over == 'tabard': body.loft([RL(0.6, 0.4, 0.32), RL(0.97, 0.34, 0.3, 0.04), RL(1.2, 0.36, 0.27, 0.02), RL(1.37, 0.34, 0.24), RL(1.45, 0.16, 0.15)], 'livery')
        if sp.get('mantle'): body.loft([RL(1.16, 0.44, 0.3, -0.02), RL(1.32, 0.4, 0.27, 0.0), RL(1.46, 0.2, 0.17, 0.0)], 'cloth_dark')
    if sp.get('satchel'): body.loft([RL(0.66, 0.15, 0.06, -0.06, -0.36), RL(0.8, 0.17, 0.1, -0.06, -0.37), RL(0.97, 0.15, 0.08, -0.05, -0.36)], 'leather', n=6)
    N['body'] = (body, (0, 0, 0), None); hz = k * 0.76
    head = Part().loft([R(0, 0.12, 0.12), R(0.08, 0.19, 0.19, 0.02), R(0.24, 0.235, 0.24, 0.02), R(0.4, 0.22, 0.22), R(0.5, 0.13, 0.13, -0.02)], 'skin', front='face', fw=1, cap='skin' if hat == 'bald' else 'hair')
    head.loft([(0.2, 0.0, 0.24, 0.06, 0.07), (0.3, 0.012, 0.21, 0.055, 0.065), (0.35, 0.015, 0.18, 0.025, 0.03)], 'skin', n=5, axis='z')         # big bent nose
    if sp.get('hair'): head.loft([R(0.16, 0.24, 0.2, -0.05), R(0.4, 0.235, 0.2, -0.04), R(0.52, 0.12, 0.11, -0.03)], 'hair')
    if hat == 'hood': head.loft([R(0.0, 0.27, 0.25, -0.05), R(0.3, 0.285, 0.265, -0.06), R(0.48, 0.23, 0.21, -0.1), R(0.57, 0.08, 0.08, -0.22)], 'cloth_dark')
    if hat == 'scarf':
        head.loft([R(0.0, 0.25, 0.24, -0.05), R(0.3, 0.27, 0.25, -0.06), R(0.5, 0.2, 0.2, -0.06), R(0.57, 0.08, 0.08, -0.08)], 'oat')
        head.loft([R(0.2, 0.1, 0.08, -0.32), R(0.3, 0.13, 0.1, -0.33), R(0.4, 0.08, 0.06, -0.3)], 'oat', n=6)                                     # bun
    if hat == 'cap': head.loft([R(0.4, 0.25, 0.25), R(0.5, 0.23, 0.23, -0.03), R(0.57, 0.1, 0.1, -0.08)], 'leather')
    if hat == 'coif': head.loft([R(0.12, 0.245, 0.2, -0.07), R(0.38, 0.25, 0.24, -0.03), R(0.5, 0.22, 0.22, -0.02), R(0.58, 0.1, 0.1, -0.03)], 'oat')
    if hat == 'beret': head.loft([R(0.41, 0.24, 0.24), R(0.47, 0.34, 0.31, -0.02, 0.05), R(0.54, 0.2, 0.2, -0.03, 0.07)], 'cloth_dark')
    if hat == 'straw':
        head.loft([R(0.39, 0.45, 0.45), R(0.43, 0.42, 0.42)], 'straw', n=10); head.loft([R(0.43, 0.25, 0.25), R(0.56, 0.21, 0.21), R(0.61, 0.1, 0.1)], 'straw')
    if hat == 'broad':   # wide felt hat, one side turned down
        head.loft([R(0.37, 0.44, 0.42, 0.0, 0.03), R(0.43, 0.38, 0.37)], 'leather', n=9); head.loft([R(0.42, 0.25, 0.25), R(0.6, 0.19, 0.19, -0.02), R(0.64, 0.1, 0.1, -0.03)], 'leather')
    if sp.get('mask'): head.loft([R(-0.03, 0.17, 0.17, 0.03), R(0.08, 0.215, 0.225, 0.035), R(0.2, 0.25, 0.262, 0.03)], 'cloth_dark')   # cloth tied over the lower face
    if hat == 'kettle':
        head.loft([R(0.37, 0.37, 0.37), R(0.41, 0.34, 0.34)], 'metal', n=10); head.loft([R(0.41, 0.24, 0.24), R(0.53, 0.2, 0.2), R(0.61, 0.07, 0.07)], 'metal')
    N['head'] = (head, (0, 1.32, 0.05 + hz), 'body')
    sleeve = 'cloth_dark' if woman else 'livery' if over == 'tabard' and False else 'cloth'
    for s, sx in (('l', 1), ('r', -1)):
        if JOINTS:   # upper arm and thigh keep the old node names; forearm and shin hang under them at the elbow and knee
            rolled = sp.get('sleeves') == 'rolled'
            arm = Part().loft([R(-0.4, 0.115, 0.115), R(-0.24, 0.125 if rolled else 0.105, 0.125 if rolled else 0.105), R(0, 0.12, 0.12), R(0.07, 0.05, 0.05)], sleeve, n=6)
            fore = Part().loft([R(-0.16, 0.115, 0.115), R(0.0, 0.125, 0.125), R(0.06, 0.09, 0.09)], 'skin' if rolled else sleeve, n=6)
            fore.loft([R(-0.37, 0.06, 0.07), R(-0.26, 0.105, 0.115), R(-0.12, 0.08, 0.08)], 'skin', n=6)
            N['arm_' + s] = (arm, (sx * 0.38, 1.32, 0.02 + hz), 'body'); N['forearm_' + s] = (fore, (0, -0.36, 0), 'arm_' + s)
            leg = Part().loft([R(-0.47, 0.115, 0.115), R(-0.3, 0.12, 0.12), R(0, 0.14, 0.14)], 'cloth_dark', n=6)
            shin = Part().loft([R(-0.24, 0.11, 0.11), R(0.0, 0.125, 0.125), R(0.06, 0.1, 0.1)], 'cloth_dark', n=6)
            shin.loft([R(-0.43, 0.14, 0.15), R(-0.18, 0.135, 0.135)], 'leather', n=6)
            shin.loft([(-0.14, 0, -0.35, 0.13, 0.08), (0.1, 0, -0.35, 0.14, 0.08), (0.32, 0, -0.38, 0.1, 0.05)], 'leather', n=6, axis='z')
            N['leg_' + s] = (leg, (sx * 0.15, 0.85, 0), 'body'); N['shin_' + s] = (shin, (0, -0.42, 0), 'leg_' + s)
            continue
        if sp.get('sleeves') == 'rolled':   # rolled sleeves, thick bare forearms
            arm = Part().loft([R(-0.24, 0.13, 0.13), R(0, 0.12, 0.12), R(0.07, 0.05, 0.05)], sleeve, n=6)
            arm.loft([R(-0.5, 0.115, 0.115), R(-0.36, 0.125, 0.125), R(-0.22, 0.1, 0.1)], 'skin', n=6)
        else:
            arm = Part().loft([R(-0.5, 0.125, 0.125), R(-0.25, 0.1, 0.1), R(0, 0.115, 0.115), R(0.07, 0.05, 0.05)], sleeve, n=6)
        arm.loft([R(-0.73, 0.06, 0.07), R(-0.62, 0.105, 0.115), R(-0.48, 0.08, 0.08)], 'skin', n=6)
        N['arm_' + s] = (arm, (sx * 0.38, 1.32, 0.02 + hz), 'body')
        leg = Part().loft([R(-0.66, 0.11, 0.11), R(-0.3, 0.12, 0.12), R(0, 0.14, 0.14)], 'cloth_dark', n=6)
        leg.loft([R(-0.85, 0.14, 0.15), R(-0.6, 0.135, 0.135)], 'leather', n=6)
        leg.loft([(-0.14, 0, -0.77, 0.13, 0.08), (0.1, 0, -0.77, 0.14, 0.08), (0.32, 0, -0.8, 0.1, 0.05)], 'leather', n=6, axis='z')
        N['leg_' + s] = (leg, (sx * 0.15, 0.85, 0), 'body')
    tool = sp.get('tool'); T = None
    if tool in ('spear', 'fork', 'staff'):   # long things lean away from the body
        T = Part().loft([R(-0.75, 0.028, 0.028), R(1.6, 0.028, 0.028, 0, -0.28)], 'wood', n=5); at = (-0.04, -0.6, 0.14)
        if tool == 'spear': T.loft([R(1.6, 0.07, 0.025, 0, -0.28), R(1.78, 0.05, 0.02, 0, -0.3), R(1.98, 0.005, 0.005, 0, -0.325)], 'metal', n=4)
        if tool == 'fork':
            T.block((-0.42, 1.58, -0.02), (-0.14, 1.63, 0.02), 'metal')
            for x in (-0.42, -0.3, -0.18): T.spike((x, 1.63, -0.02), (x + 0.04, 1.63, 0.02), 2.0, 'metal')
        if tool == 'staff': T.loft([R(1.55, 0.03, 0.03, 0, -0.275), R(1.68, 0.08, 0.08, 0, -0.29), R(1.8, 0.03, 0.03, 0, -0.3)], 'wood', n=5)
    if tool == 'hammer': T = Part().block((-0.025, -0.025, 0.0), (0.025, 0.025, 0.46), 'wood').block((-0.08, -0.15, 0.36), (0.08, 0.15, 0.54), 'metal'); at = (-0.06, -0.6, 0.12)
    if tool == 'axe': T = Part().block((-0.025, -0.025, -0.1), (0.025, 0.025, 0.7), 'wood').block((-0.02, -0.3, 0.5), (0.02, 0.04, 0.7), 'metal', top=(1, 0.6)); at = (-0.06, -0.6, 0.12)
    if tool == 'pick': T = Part().block((-0.025, -0.025, -0.1), (0.025, 0.025, 0.75), 'wood').block((-0.03, -0.34, 0.66), (0.03, 0.34, 0.74), 'metal', top=(1, 0.5)); at = (-0.06, -0.6, 0.12)
    if tool == 'saw': T = Part().block((-0.02, -0.07, -0.06), (0.02, 0.07, 0.1), 'wood').block((-0.008, -0.1, 0.1), (0.008, 0.06, 0.8), 'metal', top=(1, 0.75)); at = (-0.06, -0.6, 0.12)
    if tool == 'whip': T = Part().loft([R(-0.12, 0.022, 0.022), R(1.25, 0.012, 0.012, 0.25)], 'wood', n=4).loft([R(1.25, 0.008, 0.008, 0.25), R(1.0, 0.008, 0.008, 0.62), R(0.55, 0.004, 0.004, 0.75)][::-1], 'leather', n=3); at = (-0.06, -0.6, 0.1)
    if tool == 'cudgel': T = Part().loft([(-0.12, 0, 0, 0.026, 0.026), (0.3, 0, 0, 0.04, 0.04), (0.58, 0, 0, 0.08, 0.08), (0.7, 0, 0, 0.045, 0.045)], 'wood', n=6, axis='z'); at = (-0.06, -0.6, 0.12)
    if tool == 'keys': T = Part().loft([R(-0.1, 0.06, 0.012), R(0.0, 0.08, 0.012), R(0.06, 0.03, 0.012)], 'metal', n=6).block((-0.05, -0.32, -0.01), (-0.025, -0.08, 0.01), 'metal').block((0.0, -0.36, 0.0), (0.025, -0.08, 0.02), 'metal').block((0.04, -0.3, -0.01), (0.065, -0.08, 0.01), 'metal'); at = (0, -0.7, 0.03)
    if tool == 'sword':
        T = Part().block((-0.025, -0.025, -0.1), (0.025, 0.025, 0.1), 'leather').block((-0.14, -0.03, 0.1), (0.14, 0.03, 0.14), 'metal').block((-0.045, -0.012, 0.14), (0.045, 0.012, 0.95), 'metal')
        T.spike((-0.045, 0, 0), (0.045, 0, 0), 0, 'metal'); T.pos = T.pos[:-12]; T.nrm = T.nrm[:-12]; T.uv = T.uv[:-12]; T.col = T.col[:-12]; T.idx = T.idx[:-12]; at = (-0.06, -0.6, 0.12)
    if tool == 'maul': T = Part().block((-0.03, -0.03, -0.25), (0.03, 0.03, 0.95), 'wood').block((-0.13, -0.24, 0.7), (0.13, 0.24, 0.98), 'metal', top=(0.85, 0.9)); at = (-0.06, -0.6, 0.12)
    if T: N['tool_r'] = (T, (at[0], at[1] + 0.36, at[2]), 'forearm_r') if JOINTS else (T, at, 'arm_r')
    if sp.get('shield'):   # round shield on the left forearm, face outward, painted in the livery colour
        sh = Part().loft([(0.04, 0.1, 0, 0.5, 0.5), (0.09, 0.1, 0, 0.51, 0.51), (0.13, 0.1, 0, 0.44, 0.44)], 'livery', n=10, axis='x').loft([(0.12, 0.1, 0, 0.13, 0.13), (0.2, 0.1, 0, 0.07, 0.07)], 'metal', n=6, axis='x')
        N['tool_l'] = (sh, (0.08, -0.09, 0.04), 'forearm_l') if JOINTS else (sh, (0.08, -0.45, 0.04), 'arm_l')
    sc = sp.get('scale')
    if sc:   # children: smaller body, head kept large
        for nm, (p, tr, par) in list(N.items()):
            f = sc * (1.35 if nm == 'head' else 1.0); p.pos = [q * f for q in p.pos]; N[nm] = (p, tuple(v * sc for v in tr), par)
    return N

def troll(kind):
    """About 3.1 m at the hump, pitched well forward, pot belly, head slung ahead of the chest, long bent arms. The plain troll
    carries a porter's load (node 'load', hide it for a troll without one)."""
    N = {}; S = 'troll_skin'; war = kind == 'troll_warrior'
    body = Part().loft([R(1.0, 0.72, 0.62, 0.12), R(1.4, 0.94, 0.9, 0.3), R(1.9, 0.97, 0.8, 0.42), R(2.3, 1.06, 0.68, 0.5), R(2.62, 0.82, 0.58, 0.42), R(2.84, 0.4, 0.34, 0.3)], S, n=10)
    body.loft([R(0.8, 0.82, 0.72, 0.12), R(1.2, 0.89, 0.82, 0.22), R(1.46, 0.98, 0.94, 0.31)], 'clan', n=10)
    if war:
        body.loft([R(1.42, 1.0, 0.96, 0.31), R(1.56, 1.01, 0.95, 0.33)], 'leather', n=10); body.block((-0.45, 1.85, 1.08), (0.45, 2.3, 1.24), 'metal', top=(0.85, 1.0))
    N['body'] = (body, (0, 0, 0), None)
    head = Part().loft([R(0, 0.32, 0.3), R(0.14, 0.6, 0.5, 0.08), R(0.42, 0.47, 0.43, 0.03), R(0.72, 0.36, 0.36, -0.03), R(0.88, 0.18, 0.18, -0.06)], S, front='troll_face', fw=1)
    head.loft([(0.4, 0, 0.4, 0.14, 0.16), (0.64, 0.02, 0.33, 0.15, 0.17), (0.78, 0.03, 0.26, 0.07, 0.08)], S, n=6, axis='z')                     # nose
    for sx in (1, -1):
        head.loft([(sx * 0.38, 0.45, -0.05, 0.13, 0.06), (sx * 0.65, 0.52, -0.1, 0.1, 0.04), (sx * 0.92, 0.64, -0.16, 0.02, 0.015)], S, n=5, axis='x')  # ears
        head.spike((min(sx * 0.2, sx * 0.32), 0.17, 0.46), (max(sx * 0.2, sx * 0.32), 0.17, 0.58), 0.44, 'oat')                                   # tusks
    head.loft([R(0.82, 0.16, 0.2, -0.1), R(0.96, 0.12, 0.16, -0.14), R(1.06, 0.03, 0.04, -0.24)], 'hair', n=6)
    N['head'] = (head, (0, 2.08, 1.0), 'body')
    for s, sx in (('l', 1), ('r', -1)):   # elbows bent, forearms forward
        if JOINTS:   # elbow at (0, -0.6, 0.08) under the shoulder, knee at -0.5 under the hip
            arm = Part().loft([R(-0.72, 0.27, 0.27, 0.13), R(-0.4, 0.23, 0.23, 0.0), R(0, 0.3, 0.3), R(0.2, 0.24, 0.24), R(0.3, 0.1, 0.1)], S, n=7)
            if war and s == 'l': arm.loft([R(-0.3, 0.4, 0.4), R(0.05, 0.4, 0.4), R(0.3, 0.12, 0.12)], 'hair', n=5)
            fore = Part().loft([R(-0.65, 0.32, 0.32, 0.42), R(-0.25, 0.29, 0.29, 0.14), R(0.06, 0.26, 0.26, -0.02)], S, n=7)
            fore.loft([R(-1.1, 0.2, 0.22, 0.52), R(-0.9, 0.34, 0.36, 0.5), R(-0.62, 0.3, 0.3, 0.42)], S, n=7)
            N['arm_' + s] = (arm, (sx * 1.16, 2.25, 0.5), 'body'); N['forearm_' + s] = (fore, (0, -0.6, 0.08), 'arm_' + s)
            leg = Part().loft([R(-0.57, 0.3, 0.3), R(-0.3, 0.33, 0.33), R(0, 0.37, 0.37)], S, n=7)
            shin = Part().loft([R(-0.45, 0.27, 0.27), R(0, 0.31, 0.31), R(0.08, 0.26, 0.26)], S, n=7)
            shin.loft([(-0.3, 0, -0.49, 0.28, 0.13), (0.2, 0, -0.49, 0.33, 0.16), (0.58, 0, -0.56, 0.25, 0.09)], S, n=7, axis='z')
            N['leg_' + s] = (leg, (sx * (0.6 if war else 0.45), 1.15, 0.2), 'body'); N['shin_' + s] = (shin, (0, -0.5, 0), 'leg_' + s)
            continue
        arm = Part().loft([R(-1.25, 0.32, 0.32, 0.5), R(-0.85, 0.29, 0.29, 0.22), R(-0.4, 0.23, 0.23, 0.0), R(0, 0.3, 0.3), R(0.2, 0.24, 0.24), R(0.3, 0.1, 0.1)], S, n=7)
        arm.loft([R(-1.7, 0.2, 0.22, 0.6), R(-1.5, 0.34, 0.36, 0.58), R(-1.22, 0.3, 0.3, 0.5)], S, n=7)
        if war and s == 'l': arm.loft([R(-0.3, 0.4, 0.4), R(0.05, 0.4, 0.4), R(0.3, 0.12, 0.12)], 'hair', n=5)                                     # dark angular shoulder guard
        N['arm_' + s] = (arm, (sx * 1.16, 2.25, 0.5), 'body')
        leg = Part().loft([R(-0.95, 0.27, 0.27), R(-0.5, 0.31, 0.31), R(0, 0.37, 0.37)], S, n=7)
        leg.loft([(-0.3, 0, -0.99, 0.28, 0.13), (0.2, 0, -0.99, 0.33, 0.16), (0.58, 0, -1.06, 0.25, 0.09)], S, n=7, axis='z')
        N['leg_' + s] = (leg, (sx * (0.6 if war else 0.45), 1.15, 0.2), 'body')
    if war:   # club swung outward so it clears the leg
        cl = Part().loft([(-0.3, 0.1, 0, 0.08, 0.08), (0.6, -0.3, 0, 0.1, 0.1), (1.1, -0.55, 0, 0.23, 0.23), (1.6, -0.82, 0, 0.29, 0.27), (1.8, -0.92, 0, 0.14, 0.14)], 'wood', n=7, axis='z')
        cl.loft([(1.2, -0.6, 0, 0.27, 0.27), (1.36, -0.69, 0, 0.295, 0.29)], 'metal', n=7, axis='z')
        N['club_r'] = (cl, (0, -0.85, 0.67), 'forearm_r') if JOINTS else (cl, (0, -1.45, 0.75), 'arm_r')
    else:
        ld = Part().block((-1.0, 1.7, -1.0), (1.0, 2.45, -0.15), 'wood').block((-0.85, 2.45, -0.95), (0.6, 3.05, -0.1), 'wood').block((-0.1, 3.05, -0.85), (0.75, 3.4, -0.25), 'hide', top=(0.8, 0.8))
        ld.loft([R(1.98, 1.0, 0.83, 0.44), R(2.14, 1.04, 0.79, 0.47)], 'leather', n=10)                                                           # chest strap
        N['load'] = (ld, (0, 0, 0), 'body')
    return N

def quadruped(kind):
    """Nodes body, head, leg_fl, leg_fr, leg_bl, leg_br, tail (ox also 'yoke'). Facing +Z."""
    d = dict(ox=dict(w=0.48, top=1.5, belly=0.62, L=1.0, coat='leather', legs='hair', hw=0.26, hh=0.52, hl=0.6, lw=0.13, sh=1.25, hip=0.95),
             horse=dict(w=0.34, top=1.6, belly=0.9, L=1.0, coat='bay', legs='hair', hw=0.16, hh=0.36, hl=0.62, lw=0.1),
             sheep=dict(w=0.46, top=0.95, belly=0.28, L=0.55, coat='fleece', legs='hair', hw=0.13, hh=0.26, hl=0.3, lw=0.065, mid=1.2),
             cow=dict(w=0.44, top=1.35, belly=0.55, L=0.95, coat='fur', legs='hair', hw=0.3, hh=0.46, hl=0.55, lw=0.11, horn=0.5),
             pig=dict(w=0.33, top=0.78, belly=0.22, L=0.6, coat='leather', legs='skin', hw=0.17, hh=0.34, hl=0.36, lw=0.07),
             boar=dict(w=0.36, top=0.95, belly=0.3, L=0.68, coat='hair', legs='hair', hw=0.19, hh=0.4, hl=0.46, lw=0.075, sh=1.3, hip=0.8),
             goat=dict(w=0.18, top=0.85, belly=0.42, L=0.48, coat='hair', legs='hair', hw=0.1, hh=0.24, hl=0.3, lw=0.05),
             dog=dict(w=0.17, top=0.62, belly=0.32, L=0.4, coat='hair', legs='hair', hw=0.11, hh=0.22, hl=0.2, lw=0.045),
             wolf=dict(w=0.23, top=0.9, belly=0.48, L=0.62, coat='fur', legs='hair', hw=0.13, hh=0.28, hl=0.4, lw=0.06, sh=1.25, hip=0.82))[kind]
    w, top, belly, L, lw = d['w'], d['top'], d['belly'], d['L'], d['lw']; N = {}; cy = (top + belly) / 2; ry = (top - belly) / 2
    sh, hip, mid = d.get('sh', 1.0), d.get('hip', 1.0), d.get('mid', 1.0)
    N['body'] = (Part().loft([(-L, 0, cy + 0.05, 0.55 * w * hip, 0.6 * ry), (-0.7 * L, 0, cy + 0.03, w * hip, ry), (0, 0, cy - 0.04, 1.12 * w * mid, 1.1 * ry), (0.6 * L, 0, cy - 0.04, 1.08 * w * sh, 1.22 * ry * (1 + (sh - 1) * 0.6)), (L, 0, cy + 0.04, 0.6 * w * sh, 0.75 * ry)],
                             d['coat'], axis='z'), (0, 0, 0), None)
    head = Part(); hw, hh, hl = d['hw'], d['hh'], d['hl']
    if kind == 'horse':   # neck raked forward
        head.loft([R(-0.3, 0.25, 0.38, -0.15), R(0.22, 0.17, 0.25, 0.3), R(0.58, 0.12, 0.16, 0.62)], 'bay', n=6)
        head.loft([(0.48, 0, 0.62, 0.13, 0.15), (0.82, 0, 0.5, 0.12, 0.14), (1.18, 0, 0.36, 0.085, 0.09)], 'bay', n=6, axis='z')
        head.loft([R(-0.3, 0.085, 0.12, -0.42), R(0.25, 0.075, 0.12, 0.08), R(0.66, 0.06, 0.1, 0.5)], 'hair', n=4)                            # mane
        for sx in (1, -1): head.spike((sx * 0.1 - 0.04, 0.72, 0.5), (sx * 0.1 + 0.04, 0.72, 0.58), 0.9, 'bay')
    else:
        head.loft([(-0.12, 0, -0.04, hw * 0.9, hh * 0.5), (hl * 0.4, 0, -0.1, hw, hh * 0.5), (hl * 0.8, 0, -0.18, hw * 0.75, hh * 0.4)], 'skin' if kind == 'pig' else 'fur' if kind in ('dog', 'wolf') else 'hair', n=6, axis='z')   # brow and face
        if kind in ('ox', 'cow'):
            head.loft([(hl * 0.75, 0, -0.19, hw * 0.78, hh * 0.4), (hl + 0.12, 0, -0.26, hw * 0.7, hh * 0.34)], 'oat', n=6, axis='z')              # broad pale muzzle
            hn = d.get('horn', 1.0)
            for sx in (1, -1): head.loft([(sx * 0.18, 0.1, 0.08, 0.06, 0.06), (sx * (0.18 + 0.3 * hn), 0.16, 0.1, 0.045, 0.045), (sx * (0.18 + 0.44 * hn), 0.16 + 0.3 * hn, 0.13, 0.012, 0.012)], 'oat', n=5, axis='x')
        elif kind in ('dog', 'wolf'):
            head.loft([(hl * 0.7, 0, -0.16, hw * 0.55, hh * 0.28), (hl + (0.14 if kind == 'wolf' else 0.06), 0, -0.2, hw * 0.4, hh * 0.22)], 'oat' if kind == 'dog' else 'hair', n=5, axis='z')   # snout
            if kind == 'wolf':
                for sx in (1, -1): head.spike((sx * hw * 0.75 - 0.045, hh * 0.3, -0.08), (sx * hw * 0.75 + 0.045, hh * 0.3, 0.02), hh * 0.3 + hh * 0.6, 'hair')   # tall pricked ears
            else:
                for sx in (1, -1): head.block((min(sx * hw * 0.8, sx * (hw * 0.8 + 0.1)), -0.12, -0.02), (max(sx * hw * 0.8, sx * (hw * 0.8 + 0.1)), 0.06, 0.07), 'oat')   # drop ears that stick out
        elif kind in ('pig', 'boar'):
            head.loft([(hl * 0.75, 0, -0.17, hw * 0.75, hh * 0.36), (hl + 0.05, 0, -0.2, hw * 0.7, hh * 0.32)], 'skin' if kind == 'pig' else 'leather', n=6, axis='z', cap='skin' if kind == 'pig' else None)   # short flat snout
            if kind == 'boar':
                for sx in (1, -1): head.loft([(sx * hw * 0.55, -0.22, hl * 0.85, 0.03, 0.03), (sx * (hw * 0.55 + 0.1), -0.1, hl * 0.95, 0.022, 0.022), (sx * (hw * 0.55 + 0.14), 0.06, hl * 0.9, 0.005, 0.005)], 'oat', n=4, axis='x')   # tusks
                head.loft([R(-0.05, 0.03, 0.2, -0.25), R(0.16, 0.03, 0.2, -0.2), R(0.3, 0.03, 0.12, 0.0)], 'hair', n=4)                          # bristle crest
            for sx in (1, -1): head.block((min(sx * 0.1, sx * 0.25), 0.02, 0.0), (max(sx * 0.1, sx * 0.25), 0.1, 0.12), 'skin' if kind == 'pig' else 'hair')
        else:
            for sx in (1, -1): head.block((min(sx * 0.1, sx * 0.3), -0.02, 0.0), (max(sx * 0.1, sx * 0.3), 0.04, 0.09), 'hair')                   # ears that stick out
            if kind == 'goat':
                for sx in (1, -1): head.loft([(0.02, sx * 0.1, 0.06, 0.035, 0.035), (-0.14, sx * 0.14, 0.22, 0.028, 0.028), (-0.3, sx * 0.2, 0.26, 0.006, 0.006)], 'oat', n=4, axis='z')   # swept-back horns, one head length
                head.block((-0.02, -0.3, hl * 0.6), (0.02, -0.14, hl * 0.7), 'hair')                                                                   # beard
    N['head'] = (head, (0, top - 0.12, L - 0.05 + (0.15 if kind == 'sheep' else 0)), 'body')
    H = belly + 0.14
    for nm, sx, sz in (('leg_fl', 1, 1), ('leg_fr', -1, 1), ('leg_bl', 1, -1), ('leg_br', -1, -1)):
        if JOINTS:   # upper leg keeps the node name; the lower leg (shin_fl and so on) hangs under it at half height
            N[nm] = (Part().loft([R(-0.53 * H, lw * 0.9, lw * 0.9), R(-0.25 * H, lw * 1.1, lw * 1.2), R(0, lw * 1.6, lw * 1.9)], d['legs'], n=5), (sx * (w - lw - 0.08), H, sz * (L - lw - 0.2)), 'body')
            N['shin' + nm[3:]] = (Part().loft([R(-0.5 * H, lw * 1.35, lw * 1.45), R(-0.5 * H + 0.1, lw * 0.85, lw * 0.85), R(0.03, lw * 0.98, lw * 0.98)], d['legs'], n=5), (0, -0.5 * H, 0), nm)
            continue
        N[nm] = (Part().loft([R(-H, lw * 1.35, lw * 1.45), R(-H + 0.1, lw * 0.85, lw * 0.85), R(-0.5 * H, lw * 0.9, lw * 0.9), R(0, lw * 1.6, lw * 1.9)], d['legs'], n=5), (sx * (w - lw - 0.08), H, sz * (L - lw - 0.2)), 'body')
    tl = {'sheep': 0.18, 'pig': 0.16, 'boar': 0.2, 'goat': 0.16, 'dog': 0.32, 'wolf': 0.42}.get(kind, 0.7)
    tw = 2.4 if kind == 'horse' else 3.2 if kind == 'wolf' else 1.0
    N['tail'] = (Part().loft([R(-tl * (1.3 if kind == 'horse' else 1), 0.03, 0.03, -0.12), R(-tl * 0.5, 0.05 * tw, 0.05 * tw, -0.1), R(0, 0.04 * tw, 0.04 * tw)], 'hair', n=5), (0, top - 0.1, -L + 0.03), 'body')
    if kind == 'ox': N['yoke'] = (Part().block((-0.7, top + 0.06, L - 0.22), (0.7, top + 0.2, L - 0.06), 'wood'), (0, 0, 0), 'body')
    return N

def raven():
    """Nodes body, head, wing_l, wing_r. About 0.75 m long so it reads from the game camera. Facing +Z."""
    N = {}
    body = Part().loft([(-0.34, 0, 0.22, 0.05, 0.03), (-0.12, 0, 0.24, 0.12, 0.1), (0.08, 0, 0.27, 0.13, 0.125), (0.18, 0, 0.31, 0.07, 0.08)], 'hair', n=6, axis='z')
    body.block((-0.05, 0.17, -0.75), (0.05, 0.21, -0.3), 'feather', top=(2.6, 1.0)); body.block((-0.05, 0, -0.03), (-0.02, 0.14, 0.0), 'hair'); body.block((0.02, 0, -0.03), (0.05, 0.14, 0.0), 'hair')
    N['body'] = (body, (0, 0, 0), None)
    hd = Part().loft([R(0, 0.08, 0.08), R(0.1, 0.125, 0.135), R(0.23, 0.06, 0.07)], 'feather', n=6)
    hd.loft([(0.1, 0, 0.11, 0.05, 0.055), (0.24, 0, 0.09, 0.04, 0.045), (0.36, 0, 0.05, 0.008, 0.008)], 'hair', n=4, axis='z')
    N['head'] = (hd, (0, 0.32, 0.12), 'body')
    for s, sx in (('l', 1), ('r', -1)):
        N['wing_' + s] = (Part().block((min(0, sx * 0.05), -0.2, -0.46), (max(0, sx * 0.05), 0.02, 0.1), 'feather', top=(1, 0.8)), (sx * 0.125, 0.35, 0), 'body')
    return N

FIGS = {**{k: human(k) for k in HUMANS},
        'troll': troll('troll'), 'troll_warrior': troll('troll_warrior'),
        'ox': quadruped('ox'), 'horse': quadruped('horse'), 'sheep': quadruped('sheep'), 'raven': raven(), **{k: quadruped(k) for k in ('cow', 'pig', 'boar', 'goat', 'dog', 'wolf')}}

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
            for k in range(0, len(p.idx), 3): tris.append((P[p.idx[k:k + 3]], np.array(p.uv)[p.idx[k:k + 3]], np.array(p.nrm)[p.idx[k:k + 3]], p.col[p.idx[k]], tint))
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
        if c[0] > 0.5: col = col * np.array(tint)
        if c[1] > 0.5: col = col * np.array(LIVERY)
        lam = np.clip(w0 * float(n[0] @ light) + w1 * float(n[1] @ light) + w2 * float(n[2] @ light), 0, None)
        col = np.clip(col * (0.5 + 0.6 * lam)[..., None], 0, 255).astype(np.uint8)
        img[y0:y1 + 1, x0:x1 + 1][ok] = col[ok]; zb[y0:y1 + 1, x0:x1 + 1][ok] = z[ok]
    Image.fromarray(img).save(path, quality=90)

atlas = make_atlas(); info = {}
LIVERY = (0.55, 0.16, 0.14)
TINTS = [(0.5, 0.5, 0.55), (0.3, 0.3, 0.32), (0.4, 0.33, 0.25), (0.5, 0.45, 0.38), (0.32, 0.36, 0.3), (0.42, 0.36, 0.2), (0.35, 0.3, 0.4), (0.3, 0.36, 0.28), (0.38, 0.3, 0.24), (0.3, 0.3, 0.42)] and [(0.42, 0.34, 0.27), (0.42, 0.3, 0.38), (0.45, 0.2, 0.2), (0.36, 0.42, 0.5), (0.6, 0.55, 0.4), (0.5, 0.4, 0.45)] * 5
items = []; x = 0.0
for i, (name, nodes) in enumerate(FIGS.items()):
    write(nodes, os.path.join(OUT, f'figure_{name}.gltf'))
    hgt = max(float((np.array(p.pos)[:, 1] + world(nodes, nm)[1]).max()) for nm, (p, _, _) in nodes.items())
    info[name] = dict(file=f'figure_{name}.gltf', nodes=list(nodes), triangles=sum(p.tris() for p, _, _ in nodes.values()), height_m=round(hgt, 2),
                      joints={nm: [round(float(v), 3) for v in world(nodes, nm)] for nm in nodes})
    x += 0.75 if 'troll' not in name else 2.4
    items.append((nodes, (x, 0, 0), TINTS[i % len(TINTS)])); x += 0.75 if 'troll' not in name else 2.4
render(items, atlas, os.path.join(OUT, 'preview_figures.jpg'), yaw=35)
render(items, atlas, os.path.join(OUT, 'preview_figures_back.jpg'), yaw=205)
json.dump(dict(units='metres, Y up, figures face +Z, origin between the feet', material='one shared material, texture figures_atlas.png (5 x 5 tiles)',
               tint='Trolls: red = 1 on the loincloth, for a clan colour. COLOR_0 red = 1 on cloth that takes the per-person colour, green = 1 on livery cloth that takes the colour of a town, guild or lord (guard_livery tabard); both tiles are painted light grey. Black elsewhere. figures_tint_mask.png marks the tinted tiles in atlas space', trades={k: v for k, v in HUMANS.items()},
               atlas_tiles=TILES, animation='no skeleton: rotate arm_*, leg_* and head about their node origins (joints); tool_r and club_r are children of arm_r. Animals: leg_fl, leg_fr, leg_bl, leg_br, tail; raven: wing_l, wing_r',
               figures=info), open(os.path.join(OUT, 'figures.json'), 'w'), indent=1)
print({k: (v['triangles'], v['height_m']) for k, v in info.items()})

# ---------------------------------------------------------------- movement
def humanoid_clips(slow=1.0, stride=28, lie=0.28):
    Z = {}
    return dict(
        idle=dict(length=3.0 * slow, loop=True, keys=[dict(t=0), dict(t=1.5 * slow, head=[4, 0, 0], body=[1.5, 0, 0], arm_l=[0, 0, 3], arm_r=[0, 0, -3]), dict(t=3.0 * slow)]),
        walk=dict(length=1.0 * slow, loop=True, keys=[
            dict(t=0, leg_l=[-stride, 0, 0], leg_r=[stride, 0, 0], arm_l=[stride * 0.8, 0, 0], arm_r=[-stride * 0.8, 0, 0], body=[2, 4, 0]),
            dict(t=0.25 * slow, root=dict(pos=[0, 0.03, 0]), body=[3, 0, 0]),
            dict(t=0.5 * slow, leg_l=[stride, 0, 0], leg_r=[-stride, 0, 0], arm_l=[-stride * 0.8, 0, 0], arm_r=[stride * 0.8, 0, 0], body=[2, -4, 0]),
            dict(t=0.75 * slow, root=dict(pos=[0, 0.03, 0]), body=[3, 0, 0]),
            dict(t=1.0 * slow, leg_l=[-stride, 0, 0], leg_r=[stride, 0, 0], arm_l=[stride * 0.8, 0, 0], arm_r=[-stride * 0.8, 0, 0], body=[2, 4, 0])]),
        work=dict(length=1.2 * slow, loop=True, note='hammering or chopping with the right hand; the strike lands at 0.35 of the length', keys=[
            dict(t=0, arm_r=[-150, 0, 0], arm_l=[-30, 0, 0], body=[-5, 0, 0], head=[-6, 0, 0]),
            dict(t=0.35 * slow, arm_r=[-40, 0, 0], arm_l=[-20, 0, 0], body=[14, 0, 0], head=[8, 0, 0]),
            dict(t=0.6 * slow, arm_r=[-48, 0, 0], arm_l=[-20, 0, 0], body=[12, 0, 0], head=[8, 0, 0]),
            dict(t=1.2 * slow, arm_r=[-150, 0, 0], arm_l=[-30, 0, 0], body=[-5, 0, 0], head=[-6, 0, 0])]),
        attack=dict(length=0.7 * slow, loop=False, note='right-hand swing; the hit lands at 0.4 of the length', keys=[
            dict(t=0), dict(t=0.25 * slow, arm_r=[40, 0, -15], body=[-4, -25, 0], leg_r=[12, 0, 0]),
            dict(t=0.4 * slow, arm_r=[-115, 0, 10], body=[10, 20, 0], leg_l=[-18, 0, 0], head=[5, 0, 0]), dict(t=0.7 * slow)]),
        hit=dict(length=0.5, loop=False, note='struck from the front: jolts back and recovers, no net movement', keys=[
            dict(t=0), dict(t=0.12, body=[-15, 6, 0], head=[-14, 10, 0], arm_l=[-20, 0, 32], arm_r=[-15, 0, -30], leg_r=[16, 0, 0], root=dict(pos=[0, 0, -0.14])),
            dict(t=0.3, body=[-7, 3, 0], head=[-4, 0, 0], arm_l=[-10, 0, 15], arm_r=[-8, 0, -14], leg_l=[10, 0, 0], root=dict(pos=[0, 0, -0.08])), dict(t=0.5)]),
        thrust=dict(length=0.7, loop=False, note='overarm spear thrust (the spear stands along the hand, so the arm goes up and back and the point comes forward and down); the hit is pose 4', keys=[
            dict(t=0), dict(t=0.24, arm_r=[100, 0, 0], arm_l=[-45, 0, -10], body=[-6, -20, 0], leg_r=[10, 0, 0]),
            dict(t=0.35, arm_r=[128, 0, 0], arm_l=[-30, 0, -10], body=[22, 15, 0], head=[-12, 0, 0], leg_l=[-30, 0, 0], leg_r=[14, 0, 0], root=dict(pos=[0, -0.03, 0.28])),
            dict(t=0.46, arm_r=[124, 0, 0], arm_l=[-30, 0, -10], body=[20, 14, 0], head=[-12, 0, 0], leg_l=[-28, 0, 0], leg_r=[14, 0, 0], root=dict(pos=[0, -0.03, 0.26])), dict(t=0.7)]),
        guard=dict(length=2.0, loop=True, note='shield arm raised out and up so the shield face tilts skyward against a blow from above (and shows from a high camera), weapon ready', keys=[
            dict(t=q, arm_l=[-38, 0, 104 + b * 0.5], arm_r=[-32, 0, 12], body=[b, -14, 0], head=[-4, 12, 0], leg_l=[-14, 0, 0], leg_r=[11, 0, 0]) for q, b in ((0, 6), (1.0, 9), (2.0, 6))]),
        walk_wounded=dict(length=1.6 * slow, loop=True, note='slow limp: stooped, left hand clutching the side, right arm hanging, right leg dragging behind', keys=[
            dict(t=q * 0.4 * slow, leg_l=[-16 * sg, 0, 0], leg_r=[12 + 6 * sg, 0, -5], arm_l=[-42, 0, -38], arm_r=[5 + 3 * sg, 0, 8], body=[20, 0, 8], head=[16, 0, -8],
                 root=dict(pos=[0, -0.05 if q == 1 else 0, 0])) for q, sg in ((0, 1), (1, 0), (2, -1), (3, 0), (4, 1))]),
        idle_wounded=dict(length=3.0 * slow, loop=True, note='standing hurt: stooped and swaying, left hand at the side, right arm hanging', keys=[
            dict(t=q * 1.5 * slow, arm_l=[-42, 0, -38], arm_r=[6, 0, 8], body=[18 + b, 0, 7 + b], head=[16 + b, 0, -8], leg_r=[10, 0, -4]) for q, b in ((0, 0), (1, 4), (2, 0))]),
        get_up=dict(length=1.6 * slow, loop=False, note='from lying on the back (the last pose of fall) to standing', keys=[
            dict(t=0, root=dict(rot=[-90, 0, 0], pos=[0, lie, 0]), arm_l=[0, 0, 70], arm_r=[0, 0, -70], leg_l=[-4, 0, 10], leg_r=[3, 0, -12], head=[0, 20, 0]),
            dict(t=0.5 * slow, root=dict(rot=[-55, 0, 0], pos=[0, lie * 0.6, 0]), arm_l=[40, 0, 25], arm_r=[40, 0, -25], leg_l=[-60, 0, 0], leg_r=[-45, 0, 0], head=[25, 0, 0]),
            dict(t=1.0 * slow, root=dict(rot=[-10, 0, 0], pos=[0, -0.15 * lie / 0.28, 0]), arm_l=[-20, 0, 15], arm_r=[-30, 0, -10], leg_l=[-50, 0, 0], leg_r=[20, 0, 0], body=[25, 0, 0], head=[10, 0, 0]),
            dict(t=1.6 * slow)]),
        pickup=dict(length=1.0, loop=False, note='troll stoops and heaves a rock up in the right hand; rock leaves the ground at pose 4; follow with throw', keys=[
            dict(t=0), dict(t=0.45, body=[42, 10, 0], head=[20, 0, 0], arm_r=[-55, 0, 0], arm_l=[-20, 0, -15], leg_l=[-25, 0, 0], leg_r=[-20, 0, 0], root=dict(pos=[0, -0.25, 0])),
            dict(t=0.55, body=[40, 10, 0], head=[20, 0, 0], arm_r=[-50, 0, 0], arm_l=[-20, 0, -15], leg_l=[-25, 0, 0], leg_r=[-20, 0, 0], root=dict(pos=[0, -0.25, 0])),
            dict(t=1.0, arm_r=[-40, 0, -8], body=[4, 0, 0])]),
        fork=dict(length=1.4, loop=True, note='forking hay: dig low, toss up over the right side at pose 3', keys=[
            dict(t=0, arm_r=[-38, 0, 0], arm_l=[-48, 0, -12], body=[22, 0, 0], head=[10, 0, 0], leg_l=[-12, 0, 0]),
            dict(t=0.5, arm_r=[-125, 0, 12], arm_l=[-110, 0, -14], body=[-8, -18, 0], head=[-8, 0, 0], leg_l=[-12, 0, 0]),
            dict(t=0.8, arm_r=[-110, 0, 12], arm_l=[-100, 0, -14], body=[-4, -14, 0], leg_l=[-12, 0, 0]),
            dict(t=1.4, arm_r=[-38, 0, 0], arm_l=[-48, 0, -12], body=[22, 0, 0], head=[10, 0, 0], leg_l=[-12, 0, 0])]),
        knead=dict(length=0.8, loop=True, note='both hands pressing at table height', keys=[
            dict(t=q * 0.4, arm_r=[a, 0, 8], arm_l=[a, 0, -8], body=[b, 0, 0], head=[12, 0, 0]) for q, a, b in ((0, -52, 13), (1, -70, 21), (2, -52, 13))]),
        serve=dict(length=1.2, loop=False, note='hands something across a counter with the right hand; held out at poses 3 to 5', keys=[
            dict(t=0), dict(t=0.4, arm_r=[-84, 0, -8], body=[9, 8, 0], head=[4, 0, 0]), dict(t=0.8, arm_r=[-84, 0, -8], body=[9, 8, 0], head=[8, 0, 0]), dict(t=1.2)]),
        stagger=dict(length=0.8, loop=False, note='troll struck: rocks back and recovers', keys=[
            dict(t=0), dict(t=0.2, body=[-12, 8, 0], head=[-14, 12, 0], arm_l=[-25, 0, 28], arm_r=[-20, 0, -26], leg_r=[14, 0, 0], root=dict(pos=[0, 0, -0.3])),
            dict(t=0.5, body=[-5, 3, 0], arm_l=[-10, 0, 12], arm_r=[-8, 0, -12], leg_l=[9, 0, 0], root=dict(pos=[0, 0, -0.15])), dict(t=0.8)]),
        knockdown=dict(length=2.0, loop=False, note='troll knocked on its back, lies from pose 3 to pose 4, then heaves itself up', keys=[
            dict(t=0), dict(t=0.25, root=dict(rot=[-25, 0, 0]), arm_l=[-30, 0, 40], arm_r=[-30, 0, -40], head=[-15, 0, 0]),
            dict(t=0.65, root=dict(rot=[-88, 0, 0], pos=[0, lie, 0]), arm_l=[0, 0, 55], arm_r=[0, 0, -55], leg_l=[-8, 0, 6]),
            dict(t=1.05, root=dict(rot=[-88, 0, 0], pos=[0, lie, 0]), arm_l=[0, 0, 60], arm_r=[0, 0, -60], leg_l=[-4, 0, 8]),
            dict(t=1.5, root=dict(rot=[-40, 0, 0], pos=[0, lie * 0.3, 0]), arm_l=[30, 0, 20], arm_r=[30, 0, -20], leg_l=[-40, 0, 0], leg_r=[-30, 0, 0], head=[20, 0, 0]),
            dict(t=2.0)]),
        throw=dict(length=1.2, loop=False, note='troll hurls a rock overarm with the right hand; release at pose 5', keys=[
            dict(t=0), dict(t=0.5, arm_r=[-195, 0, -10], arm_l=[-50, 0, -15], body=[-14, -16, 0], head=[-10, 0, 0], leg_r=[10, 0, 0]),
            dict(t=0.75, arm_r=[-62, 0, 0], arm_l=[-10, 0, -10], body=[22, 12, 0], head=[6, 0, 0], leg_l=[-20, 0, 0]), dict(t=1.2)]),
        run=dict(length=0.6 * slow, loop=True, keys=[
            dict(t=0, leg_l=[-48, 0, 0], leg_r=[40, 0, 0], arm_l=[45, 0, 0], arm_r=[-50, 0, 0], body=[12, 6, 0], head=[-8, 0, 0]),
            dict(t=0.15 * slow, root=dict(pos=[0, 0.07, 0]), body=[14, 0, 0], head=[-8, 0, 0]),
            dict(t=0.3 * slow, leg_l=[40, 0, 0], leg_r=[-48, 0, 0], arm_l=[-50, 0, 0], arm_r=[45, 0, 0], body=[12, -6, 0], head=[-8, 0, 0]),
            dict(t=0.45 * slow, root=dict(pos=[0, 0.07, 0]), body=[14, 0, 0], head=[-8, 0, 0]),
            dict(t=0.6 * slow, leg_l=[-48, 0, 0], leg_r=[40, 0, 0], arm_l=[45, 0, 0], arm_r=[-50, 0, 0], body=[12, 6, 0], head=[-8, 0, 0])]),
        carry=dict(length=1.2 * slow, loop=True, note='walking bent under a load on the back, hands up at the straps', keys=[
            dict(t=q * 0.3 * slow, leg_l=[-stride * 0.7 * sg, 0, 0], leg_r=[stride * 0.7 * sg, 0, 0], arm_l=[-55, 0, -22], arm_r=[-55, 0, 22], body=[14, 3 * sg, 0], head=[-6, 0, 0],
                 root=dict(pos=[0, 0.02 if q % 2 else 0, 0])) for q, sg in ((0, 1), (1, 0), (2, -1), (3, 0), (4, 1))]),
        chop=dict(length=0.9 * slow, loop=False, note='axe from over the right shoulder down to hip height in front; the hit is pose 5', keys=[
            dict(t=0, arm_r=[-30, 0, 0]), dict(t=0.36 * slow, arm_r=[-172, 0, -18], arm_l=[-60, 0, -25], body=[-9, -16, 0], head=[-8, 0, 0]),
            dict(t=0.5625 * slow, arm_r=[-34, 0, 6], arm_l=[-30, 0, -20], body=[17, 10, 0], head=[8, 0, 0], leg_l=[-10, 0, 0]),
            dict(t=0.7 * slow, arm_r=[-38, 0, 6], arm_l=[-30, 0, -20], body=[15, 9, 0], head=[8, 0, 0], leg_l=[-10, 0, 0]), dict(t=0.9 * slow, arm_r=[-30, 0, 0])]),
        mine=dict(length=0.9 * slow, loop=False, note='pickaxe straight overhead and down in front; the hit is pose 5', keys=[
            dict(t=0, arm_r=[-30, 0, 0]), dict(t=0.36 * slow, arm_r=[-178, 0, 0], arm_l=[-150, 0, 0], body=[-12, 0, 0], head=[-10, 0, 0]),
            dict(t=0.5625 * slow, arm_r=[-48, 0, 0], arm_l=[-55, 0, -10], body=[22, 0, 0], head=[6, 0, 0], leg_l=[-12, 0, 0], leg_r=[8, 0, 0]),
            dict(t=0.7 * slow, arm_r=[-52, 0, 0], arm_l=[-55, 0, -10], body=[20, 0, 0], head=[6, 0, 0], leg_l=[-12, 0, 0], leg_r=[8, 0, 0]), dict(t=0.9 * slow, arm_r=[-30, 0, 0])]),
        hammer=dict(length=0.8 * slow, loop=True, note='short strokes at bench height; strikes at poses 3 and 7', keys=[
            dict(t=q * 0.1 * slow, arm_r=[a, 0, 0], arm_l=[-62, 0, -18], body=[10, 0, 0], head=[10, 0, 0]) for q, a in ((0, -95), (2, -120), (3, -68), (4, -95), (6, -120), (7, -68), (8, -95))]),
        saw=dict(length=1.0 * slow, loop=True, note='push and pull at a sawhorse', keys=[
            dict(t=q * 0.25 * slow, arm_r=[a, 0, 0], arm_l=[-58, 0, -15], body=[b, yv, 0], head=[10, 0, 0], leg_l=[-14, 0, 0], leg_r=[10, 0, 0]) for q, a, b, yv in ((0, -40, 8, 8), (1, -62, 13, 0), (2, -85, 18, -8), (3, -62, 13, 0), (4, -40, 8, 8))]),
        fall=dict(length=1.1 * slow, loop=False, note='falls on the back and stays down; hold the last key', keys=[
            dict(t=0), dict(t=0.3 * slow, root=dict(rot=[-22, 0, 0]), arm_l=[-30, 0, 40], arm_r=[-30, 0, -40], head=[-15, 0, 0], leg_l=[-20, 0, 0]),
            dict(t=0.7 * slow, root=dict(rot=[-88, 0, 0], pos=[0, lie, 0]), arm_l=[0, 0, 55], arm_r=[0, 0, -55], leg_l=[-8, 0, 6], leg_r=[5, 0, -8]),
            dict(t=1.1 * slow, root=dict(rot=[-90, 0, 0], pos=[0, lie, 0]), arm_l=[0, 0, 70], arm_r=[0, 0, -70], leg_l=[-4, 0, 10], leg_r=[3, 0, -12], head=[0, 20, 0])]))

def gait(a):
    def k(t, s): return dict(t=t, leg_fl=[-a * s, 0, 0], leg_br=[-a * s, 0, 0], leg_fr=[a * s, 0, 0], leg_bl=[a * s, 0, 0], head=[3 * s, 0, 0], tail=[0, 0, 10 * s])
    return [k(0, 1), k(0.5, -1), k(1.0, 1)]
CLIPS = dict(
    human=dict(figures=list(HUMANS), clips={k: v for k, v in humanoid_clips().items() if k not in ('work', 'stagger', 'knockdown', 'throw', 'pickup')}),
    troll=dict(figures=['troll', 'troll_warrior'], clips={k: v for k, v in humanoid_clips(slow=1.5, stride=22, lie=0.75).items() if k in ('idle', 'walk', 'carry', 'attack', 'fall', 'stagger', 'knockdown', 'throw', 'pickup', 'walk_wounded', 'idle_wounded')}),
    quadruped=dict(figures=['ox', 'horse', 'sheep', 'cow', 'pig', 'boar', 'goat', 'dog', 'wolf'], clips=dict(
        idle=dict(length=3.0, loop=True, keys=[dict(t=0), dict(t=1.0, head=[4, 10, 0], tail=[0, 0, 22]), dict(t=2.0, head=[2, -6, 0], tail=[0, 0, -18]), dict(t=3.0)]),
        graze=dict(length=4.0, loop=True, keys=[dict(t=0, head=[38, 0, 0]), dict(t=1.0, head=[34, 8, 0], tail=[0, 0, 25]), dict(t=2.0, head=[40, 0, 0]), dict(t=3.0, head=[34, -8, 0], tail=[0, 0, -20]), dict(t=4.0, head=[38, 0, 0])]),
        walk=dict(length=1.0, loop=True, keys=gait(22)),
        work=dict(length=1.2, loop=True, note='pulling a load: head down, short steps', keys=[dict(k, body=[4, 0, 0], head=[14 + k['head'][0], 0, 0]) for k in [dict(g, t=g['t'] * 1.2) for g in gait(15)]]),
        attack=dict(length=0.6, loop=False, note='butt or kick', keys=[dict(t=0), dict(t=0.2, head=[-15, 0, 0], body=[-4, 0, 0]), dict(t=0.35, head=[30, 0, 0], body=[5, 0, 0], leg_fl=[-25, 0, 0]), dict(t=0.6)]),
        fall=dict(length=1.0, loop=False, note='falls on its side and stays down; root pos y is for the ox, use about half the body width', keys=[
            dict(t=0), dict(t=0.4, root=dict(rot=[0, 0, 30]), head=[10, 0, 0]), dict(t=1.0, root=dict(rot=[0, 0, 88], pos=[0, 0.45, 0]), head=[20, 0, 0], leg_fl=[-20, 0, 0], leg_bl=[15, 0, 0])]))),
    raven=dict(figures=['raven'], clips=dict(
        idle=dict(length=2.0, loop=True, keys=[dict(t=0), dict(t=0.4, head=[0, 35, 0]), dict(t=1.0, head=[0, 35, 0]), dict(t=1.3, head=[0, -30, 10]), dict(t=2.0)]),
        hop=dict(length=0.4, loop=True, keys=[dict(t=0), dict(t=0.2, root=dict(pos=[0, 0.08, 0]), body=[8, 0, 0]), dict(t=0.4)]),
        work=dict(length=0.8, loop=True, note='pecking', keys=[dict(t=0), dict(t=0.3, head=[55, 0, 0], body=[20, 0, 0]), dict(t=0.45, head=[20, 0, 0], body=[10, 0, 0]), dict(t=0.6, head=[55, 0, 0], body=[20, 0, 0]), dict(t=0.8)]),
        fly=dict(length=0.4, loop=True, keys=[dict(t=0, wing_l=[0, 0, 55], wing_r=[0, 0, -55]), dict(t=0.2, wing_l=[0, 0, -35], wing_r=[0, 0, 35]), dict(t=0.4, wing_l=[0, 0, 55], wing_r=[0, 0, -55])]),
        fall=dict(length=0.6, loop=False, keys=[dict(t=0), dict(t=0.6, root=dict(rot=[0, 0, 85], pos=[0, 0.1, 0]), wing_l=[0, 0, 40])]))))

def euler(e):  # degrees, Godot's default YXZ order: R = Ry * Rx * Rz
    x, y, z = [math.radians(v) for v in e]
    Rx = np.array([[1, 0, 0], [0, math.cos(x), -math.sin(x)], [0, math.sin(x), math.cos(x)]]); Ry = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]])
    Rz = np.array([[math.cos(z), -math.sin(z), 0], [math.sin(z), math.cos(z), 0], [0, 0, 1]]); return Ry @ Rx @ Rz

def sample(clip, t):
    ks = clip['keys']; i = max(k for k in range(len(ks)) if ks[k]['t'] <= t + 1e-9); a = ks[i]; b = ks[min(i + 1, len(ks) - 1)]
    f = 0 if b is a else (t - a['t']) / (b['t'] - a['t']); f = (1 - math.cos(math.pi * f)) / 2; out = {}
    for nm in set(a) | set(b):
        if nm == 't': continue
        if nm == 'root':
            ra, rb = a.get('root', {}), b.get('root', {})
            out['root'] = {q: list((1 - f) * np.array(ra.get(q, [0, 0, 0]), float) + f * np.array(rb.get(q, [0, 0, 0]), float)) for q in ('rot', 'pos')}
        else: out[nm] = list((1 - f) * np.array(a.get(nm, [0, 0, 0]), float) + f * np.array(b.get(nm, [0, 0, 0]), float))
    return out

def posed(nodes, pose):
    root = pose.get('root', {}); M = {}; out = {}
    def tf(nm):
        if nm not in M:
            p, tr, par = nodes[nm]; Rp, tp = tf(par) if par else (euler(root.get('rot', [0, 0, 0])), np.array(root.get('pos', [0, 0, 0]), float))
            M[nm] = (Rp @ euler(pose.get(nm, [0, 0, 0])), tp + Rp @ np.array(tr, float))
        return M[nm]
    for nm, (p, tr, par) in nodes.items():
        Rw, tw = tf(nm); q = Part(); q.pos = list(np.array(p.pos) @ Rw.T + tw); q.nrm = list(np.array(p.nrm) @ Rw.T); q.uv, q.col, q.idx = p.uv, p.col, p.idx
        out[nm] = (q, (0, 0, 0), None)
    return out

def baked(clip):
    n = 8 if clip['loop'] else 9; poses = []
    for i in range(n):
        p = sample(clip, clip['length'] * i / 8); poses.append({k: ({q: [round(float(x), 2) for x in v[q]] for q in v} if k == 'root' else [round(float(x), 2) for x in v]) for k, v in p.items()
                                                                  if any(abs(float(x)) > 1e-6 for x in (v['rot'] + v['pos'] if k == 'root' else v))})
    return dict(length=round(clip['length'], 3), loop=clip['loop'], **({'note': clip['note']} if 'note' in clip else {}), poses=poses)
def _both(k, **kw): return dict(k, **kw)
_w = CLIPS['human']['clips']['walk']['keys']
CLIPS['human']['clips'].update(
    climb_ladder=dict(length=1.0, loop=True, note='hand over hand up a ladder, facing it; the game moves the figure up about 0.6 m per loop', keys=[
        dict(t=0, arm_l=[-150, 0, 0], arm_r=[-95, 0, 0], leg_l=[-12, 0, 0], leg_r=[-58, 0, 0], body=[8, 0, -3], head=[-18, 0, 0]),
        dict(t=0.25, arm_l=[-125, 0, 0], arm_r=[-120, 0, 0], leg_l=[-30, 0, 0], leg_r=[-35, 0, 0], body=[8, 0, 0], head=[-18, 0, 0], root=dict(pos=[0, 0.04, 0])),
        dict(t=0.5, arm_l=[-95, 0, 0], arm_r=[-150, 0, 0], leg_l=[-58, 0, 0], leg_r=[-12, 0, 0], body=[8, 0, 3], head=[-18, 0, 0]),
        dict(t=0.75, arm_l=[-120, 0, 0], arm_r=[-125, 0, 0], leg_l=[-35, 0, 0], leg_r=[-30, 0, 0], body=[8, 0, 0], head=[-18, 0, 0], root=dict(pos=[0, 0.04, 0])),
        dict(t=1.0, arm_l=[-150, 0, 0], arm_r=[-95, 0, 0], leg_l=[-12, 0, 0], leg_r=[-58, 0, 0], body=[8, 0, -3], head=[-18, 0, 0])]),
    push_cart=dict(length=1.1, loop=True, note='leaning into a cart or barrow with both hands on the shafts', keys=[
        dict(k, t=k['t'] * 1.1, arm_l=[-58, 0, -6], arm_r=[-58, 0, 6], body=[16 + k.get('body', [0])[0], 0, 0], head=[-8, 0, 0]) for k in _w]),
    sit=dict(length=4.0, loop=True, note='sitting on a bench or stool 0.45 m high, legs straight out to the front; put the figure at the seat', keys=[
        dict(t=0, root=dict(pos=[0, -0.36, 0]), leg_l=[-84, 0, 5], leg_r=[-84, 0, -5], arm_l=[-28, 0, 4], arm_r=[-28, 0, -4], body=[4, 0, 0]),
        dict(t=2.0, root=dict(pos=[0, -0.36, 0]), leg_l=[-84, 0, 5], leg_r=[-80, 0, -5], arm_l=[-30, 0, 4], arm_r=[-24, 0, -4], body=[7, 0, 0], head=[6, 14, 0]),
        dict(t=4.0, root=dict(pos=[0, -0.36, 0]), leg_l=[-84, 0, 5], leg_r=[-84, 0, -5], arm_l=[-28, 0, 4], arm_r=[-28, 0, -4], body=[4, 0, 0])]),
    sleep=dict(length=5.0, loop=True, note='lying on the back, slow breathing; root pos y is for the ground, add the bed top (0.55 m) and put the head towards the headboard (-Z of the bed)', keys=[
        dict(t=0, root=dict(rot=[-90, 0, 0], pos=[0, 0.28, 0]), arm_l=[0, 0, 12], arm_r=[0, 0, -12], head=[0, 25, 0]),
        dict(t=2.5, root=dict(rot=[-90, 0, 0], pos=[0, 0.3, 0]), arm_l=[-3, 0, 14], arm_r=[-3, 0, -14], head=[0, 25, 0], body=[-2, 0, 0]),
        dict(t=5.0, root=dict(rot=[-90, 0, 0], pos=[0, 0.28, 0]), arm_l=[0, 0, 12], arm_r=[0, 0, -12], head=[0, 25, 0])]),
    row=dict(length=1.8, loop=True, note='seated rowing, facing the stern; the pull is poses 1 to 4', keys=[
        dict(t=tt, root=dict(pos=[0, -0.36, 0]), leg_l=[-80, 0, 6], leg_r=[-80, 0, -6], arm_l=[a, 0, -8], arm_r=[a, 0, 8], body=[b, 0, 0], head=[-b * 0.4, 0, 0])
        for tt, a, b in ((0, -95, 26), (0.45, -75, 8), (0.9, -48, -14), (1.35, -70, 6), (1.8, -95, 26))]))

def _loop(length, note, keys):   # keys: list of poses, evenly spaced; the first is repeated at the end
    ks = keys + [keys[0]]; return dict(length=length, loop=True, note=note, keys=[dict(k, t=length * i / (len(ks) - 1)) for i, k in enumerate(ks)])
def _once(length, note, keys): return dict(length=length, loop=False, note=note, keys=[dict(k, t=length * i / (len(keys) - 1)) for i, k in enumerate(keys)])
_G = dict(root=dict(pos=[0, -0.68, -0.05]), leg_l=[-112, 0, 12], leg_r=[-108, 0, -12], shin_l=[84, 0, 0], shin_r=[80, 0, 0]) if JOINTS else dict(root=dict(pos=[0, -0.72, 0]), leg_l=[-86, 0, 10], leg_r=[-86, 0, -10])   # sitting on the ground, knees up
_S = dict(root=dict(pos=[0, -0.36, 0]), leg_l=[-84, 0, 5], leg_r=[-84, 0, -5])                                   # on a seat 0.45 m high
_Q = dict(root=dict(pos=[0, -0.36, -0.1]), leg_l=[-96, 0, 14], leg_r=[-88, 0, -14], shin_l=[118, 0, 0], shin_r=[112, 0, 0], body=[16, 0, 0]) if JOINTS else dict(root=dict(pos=[0, -0.1, 0]), leg_l=[-30, 0, 8], leg_r=[14, 0, -8], body=[24, 0, 0])   # squatting
def _p(base, **kw): return dict(base, **kw)
def _fa(l, r): return dict(forearm_l=l, forearm_r=r) if JOINTS else {}
_rest = dict(arm_l=[-42, 0, 6], arm_r=[-42, 0, -6], **_fa([-38, 0, -22], [-38, 0, 22]))                         # hands on the knees
_warm = lambda b, w: dict(arm_l=[-52 - w, 0, 2], arm_r=[-52 + w, 0, -2], body=[b, 0, 0], head=[-4, 0, 0], **_fa([-34 + w, 0, 0], [-34 - w, 0, 0]))
_eat = lambda up, b: dict(arm_l=[-34, 0, -10], arm_r=[-58 if up else -36, 0, 16 if up else 8], body=[b, 0, 0], head=[10 if not up else 2, 0, 0], **_fa([-72, 0, 0], [-122 if up else -62, 0, 42 if up else 6]))
CLIPS['human']['clips'].update(
    sit_ground=_loop(4.0, 'sitting on the ground, knees up, hands on the knees; root at ground level', [_p(_G, body=[8, 0, 0], **_rest), _p(_G, body=[10, 0, 0], head=[4, 16, 0], **_rest), _p(_G, body=[8, 0, 0], head=[2, 0, 0], **_rest), _p(_G, body=[10, 0, 0], head=[2, -14, 0], **_rest)]),
    warm_hands=_loop(4.0, 'sitting on the ground at a fire, palms out to it; root at ground level', [_p(_G, **_warm(14, 0)), _p(_G, **_warm(18, 5)), _p(_G, **_warm(14, 0)), _p(_G, **_warm(18, -5))]),
    warm_hands_squat=_loop(4.0, 'squatting at a fire, palms out to it; root at ground level', [_p(_Q, **_warm(18, 0)), _p(_Q, **_warm(22, 5)), _p(_Q, **_warm(18, 0)), _p(_Q, **_warm(22, -5))]),
    warm_hands_seated=_loop(4.0, 'as warm_hands on a seat 0.45 m high (log_seat, bench, stool)', [_p(_S, **_warm(16, 0)), _p(_S, **_warm(20, 5)), _p(_S, **_warm(16, 0)), _p(_S, **_warm(20, -5))]),
    eat=_loop(3.2, 'eating on a seat 0.45 m high: bowl in the left hand, right hand to the mouth at poses 2 and 3', [_p(_S, **_eat(0, 12)), _p(_S, **_eat(1, 8)), _p(_S, **_eat(1, 6)), _p(_S, **_eat(0, 10))]),
    eat_ground=_loop(3.2, 'as eat, sitting on the ground; root at ground level', [_p(_G, **_eat(0, 14)), _p(_G, **_eat(1, 10)), _p(_G, **_eat(1, 8)), _p(_G, **_eat(0, 12))]),
    drink=_loop(3.2, 'drinking on a seat 0.45 m high, mug in the right hand, head back at pose 4', [_p(_S, **_eat(0, 4)), _p(_S, **_eat(1, 2)), _p(_S, **dict(_eat(1, -8), head=[-22, 0, 0])), _p(_S, **_eat(0, 4))]),
    talk=_loop(4.0, 'standing and talking, small gestures of both hands; start two people half a loop apart', [
        dict(arm_l=[-8, 0, 6], arm_r=[-30, 0, 6], head=[2, 6, 0], **_fa([-16, 0, 0], [-70, 0, 14])), dict(arm_l=[-8, 0, 6], arm_r=[-38, 0, -16], body=[4, -4, 0], head=[8, 0, 0], **_fa([-16, 0, 0], [-62, 0, -18])),
        dict(arm_l=[-28, 0, 14], arm_r=[-30, 0, -10], body=[2, 3, 0], head=[-4, -6, 4], **_fa([-66, 0, 16], [-70, 0, -10])), dict(arm_l=[-12, 0, 6], arm_r=[-10, 0, -6], body=[1, 0, 0], head=[6, 4, -4], **_fa([-24, 0, 0], [-20, 0, 0]))]),
    talk_seated=_loop(4.0, 'as talk on a seat 0.45 m high', [_p(_S, body=[8, 0, 0], head=[2, 12, 0], **_rest), _p(_S, body=[10, 6, 0], head=[6, 10, 0], arm_l=[-42, 0, 6], arm_r=[-44, 0, -14], **_fa([-38, 0, -22], [-70, 0, -12])), _p(_S, body=[4, 0, 0], head=[-8, 0, 5], arm_l=[-40, 0, 14], arm_r=[-40, 0, -12], **_fa([-68, 0, 10], [-64, 0, -10])), _p(_S, body=[8, 0, 0], head=[4, -12, 0], **_rest)]),
    talk_ground=_loop(4.0, 'as talk, sitting on the ground', [_p(_G, body=[8, 0, 0], head=[2, 12, 0], **_rest), _p(_G, body=[10, 6, 0], head=[6, 10, 0], arm_l=[-42, 0, 6], arm_r=[-44, 0, -14], **_fa([-38, 0, -22], [-70, 0, -12])), _p(_G, body=[4, 0, 0], head=[-8, 0, 5], arm_l=[-40, 0, 14], arm_r=[-40, 0, -12], **_fa([-68, 0, 10], [-64, 0, -10])), _p(_G, body=[8, 0, 0], head=[4, -12, 0], **_rest)]),
    stir=_loop(1.8, 'standing at a pot about 0.9 m high, right hand circling with the spoon', [dict(body=[18 + 2 * c, 0, 0], head=[12, 0, 0], arm_l=[-14, 0, 10], arm_r=[-48 - 8 * c, 0, 10 * d], leg_l=[-10, 0, 0], leg_r=[8, 0, 0], **_fa([-60, 0, -20], [-28 + 8 * c, 0, 0])) for c, d in ((1, 0), (0, 1), (-1, 0), (0, -1))]),
    stir_squat=_loop(1.8, 'squatting at a pot on the fire, right hand circling with the spoon; root at ground level', [_p(_Q, body=[22 + 2 * c, 0, 0], head=[4, 0, 0], arm_l=[-46, 0, 8], arm_r=[-58 - 8 * c, 0, 10 * d], **_fa([-40, 0, -20], [-30 + 8 * c, 0, 0])) for c, d in ((1, 0), (0, 1), (-1, 0), (0, -1))]),
    play=_loop(1.2, "a child's skipping hop with the arms thrown up; turn or move the figure as it plays", [dict(root=dict(pos=[0, 0.0, 0]), arm_l=[-20, 0, 40], arm_r=[-20, 0, -40], leg_l=[-20, 0, 0], leg_r=[14, 0, 0], body=[6, 0, 0]), dict(root=dict(pos=[0, 0.2, 0]), arm_l=[-40, 0, 125], arm_r=[-40, 0, -125], **_fa([-10, 0, 0], [-10, 0, 0]), leg_l=[-55, 0, 0], leg_r=[6, 0, 0], head=[-12, 0, 0]),
        dict(root=dict(pos=[0, 0.0, 0]), arm_l=[-20, 0, 40], arm_r=[-20, 0, -40], leg_l=[14, 0, 0], leg_r=[-20, 0, 0], body=[6, 0, 0]), dict(root=dict(pos=[0, 0.2, 0]), arm_l=[-40, 0, 125], arm_r=[-40, 0, -125], **_fa([-10, 0, 0], [-10, 0, 0]), leg_l=[6, 0, 0], leg_r=[-55, 0, 0], head=[-12, 0, 0])]),
    drive=_loop(3.0, 'seated on a driver bench holding the reins; seat 0.45 m above the figure root', [_p(_S, body=[8, 0, 0], arm_l=[-40, 0, 0], arm_r=[-40, 0, 0], **_fa([-40, 0, -10], [-40, 0, 10])), _p(_S, body=[11, 0, 0], head=[0, 10, 0], arm_l=[-46, 0, 0], arm_r=[-38, 0, 0], **_fa([-32, 0, -10], [-44, 0, 10])), _p(_S, body=[8, 0, 0], arm_l=[-40, 0, 0], arm_r=[-40, 0, 0], **_fa([-40, 0, -10], [-40, 0, 10])), _p(_S, body=[11, 0, 0], head=[0, -10, 0], arm_l=[-38, 0, 0], arm_r=[-46, 0, 0], **_fa([-44, 0, -10], [-32, 0, 10]))]),
    milk=_loop(1.0, 'on a milking stool, leaning in, hands pulling in turn; put the figure 0.09 m down for the 0.36 m stool', [_p(_S, body=[30, 0, 0], head=[-6, 24, 0], arm_l=[-62 + a, 0, -4], arm_r=[-62 - a, 0, 4], **_fa([-18, 0, 0], [-18, 0, 0])) for a in (7, 0, -7, 0)]),
    reap=_loop(1.4, 'stooped, left hand gathers the stalks, right hand draws the sickle across; step forward 0.5 m per loop', [dict(body=[44, b, 0], head=[-14, 0, 0], arm_l=[-72, 0, -14], arm_r=[-58, 0, r], leg_l=[-24, 0, 0], leg_r=[14, 0, 0], **_fa([-20, 0, 0], [-34, 0, 0])) for b, r in ((-24, -46), (-8, -20), (18, 26), (0, -10))]),
    scythe=_loop(1.8, 'wide swing of a scythe from right to left; the cut is poses 1 to 4; step forward 0.6 m per loop', [dict(body=[18, b, 0], head=[8, -b * 0.4, 0], arm_l=[-44, 0, -18], arm_r=[-38, 0, 8], leg_l=[-14, 0, 6], leg_r=[12, 0, -6], **_fa([-34, 0, 0], [-26, 0, 0])) for b in (-52, -20, 46, 10)]),
    plough=_loop(1.1, 'walking behind a plough, both hands down on the handles, leaning back a little', [dict(k, body=[10 + k.get('body', [0])[0], 0, 0], head=[4, 0, 0], arm_l=[-34, 0, 4], arm_r=[-34, 0, -4], **_fa([-24, 0, 0], [-24, 0, 0])) for k in [{q: v for q, v in z.items() if q not in ('arm_l', 'arm_r')} for z in _w[:4]]]),
    flail=_loop(1.3, 'threshing: both hands swing the flail up and down; it lands at pose 4', [dict(arm_l=[-130, 0, -14], arm_r=[-140, 0, 14], body=[-6, 0, 0], **_fa([-40, 0, 0], [-40, 0, 0])), dict(arm_l=[-100, 0, -14], arm_r=[-108, 0, 14], body=[8, 0, 0], **_fa([-24, 0, 0], [-24, 0, 0])), dict(arm_l=[-46, 0, -14], arm_r=[-50, 0, 14], body=[28, 0, 0], head=[-6, 0, 0], **_fa([-8, 0, 0], [-8, 0, 0])), dict(arm_l=[-80, 0, -14], arm_r=[-88, 0, 14], body=[12, 0, 0], **_fa([-40, 0, 0], [-40, 0, 0]))]),
    hands_up=_loop(2.4, 'robbed: both hands held up, trembling', [dict(arm_l=[-24, 0, 138 + a], arm_r=[-24, 0, -138 + a], body=[-3, 0, 0], head=[-4, a * 2, 0], leg_l=[-6, 0, 3], leg_r=[6, 0, -3], **_fa([-18, 0, 0], [-18, 0, 0])) for a in (0, 3, 0, -3)]),
    threaten=_loop(1.8, 'weapon raised over the shoulder, left hand pointing; for holding up a coach', [dict(arm_r=[-128 + a, 0, 8], arm_l=[-78, 0, 6], body=[10 + a * 0.3, -14, 0], head=[-4, 12, 0], leg_l=[-20, 0, 0], leg_r=[14, 0, 0], **_fa([-8, 0, 0], [-64, 0, 0])) for a in (0, 8, 0, -6)]),
    locked=_loop(4.0, 'bent over in the stocks, head and wrists through the board', [dict(body=[52 + a, 0, 0], head=[-24 + a, 0, 0], arm_l=[-94, 0, 4], arm_r=[-94, 0, -4], leg_l=[-14, 0, 0], leg_r=[4, 0, 0], **_fa([-4, 0, 0], [-4, 0, 0])) for a in (0, 3, 6, 3)]))
CLIPS['quadruped']['clips'].update(
    trot=dict(length=0.6, loop=True, note='fast gait for horse, dog and wolf; about 2.5 times the walk speed', keys=[dict(g, t=g['t'] * 0.6, body=[-2, 0, 0], root=dict(pos=[0, 0.04 if i != 1 else 0.0, 0])) for i, g in enumerate(gait(36))]),
    rest=dict(length=4.0, loop=True, note='lying down with the legs folded under; root pos y is for the ox, scale it by leg length', keys=[
        dict(t=tt, root=dict(pos=[0, -0.55, 0]), leg_fl=[-82, 0, 0], leg_fr=[-78, 0, 0], leg_bl=[80, 0, 0], leg_br=[84, 0, 0], head=[h, hy, 0], tail=[0, 0, tl]) for tt, h, hy, tl in ((0, 10, 0, 0), (2.0, 14, 12, 15), (4.0, 10, 0, 0))]))
def add_joints(clips, base=14, kf=0.5):
    """figures_v3: give every pose elbows and knees. A rule bends the forearm with how far the arm is raised and the shin with how far the thigh comes
    forward (so a raised axe has a bent elbow and a seated figure's lower legs hang down); walk, run and carry get hand-made knees."""
    for nm, c in clips.items():
        for key in c['keys']:
            for sd in ('l', 'r'):
                a = key.get('arm_' + sd, [0, 0, 0])[0]; g = key.get('leg_' + sd, [0, 0, 0])[0]
                key.setdefault('forearm_' + sd, [round(-(base + min(80, kf * abs(a))), 1), 0, 0])
                key.setdefault('shin_' + sd, [round(6 + max(0.0, -g) * (1.0 if g < -45 else 0.35), 1), 0, 0])
    def gait_knees(c, lift, plant=4):   # five keys: l forward, passing (r swinging), r forward, passing (l swinging), l forward
        ks = c['keys']
        if len(ks) != 5: return
        for i, (sl, sr) in enumerate(((plant, lift * 0.45), (plant + 6, lift), (lift * 0.45, plant), (lift, plant + 6), (plant, lift * 0.45))): ks[i]['shin_l'] = [sl, 0, 0]; ks[i]['shin_r'] = [sr, 0, 0]
    gait_knees(clips['walk'], 58); gait_knees(clips['carry'], 50, 12)
    if 'run' not in clips: return
    gait_knees(clips['run'], 95, 12); gait_knees(clips['push_cart'], 55, 10)
    for key in clips['run']['keys']: key['forearm_l'] = [-85, 0, 0]; key['forearm_r'] = [-85, 0, 0]
    for key in clips['sleep']['keys']: key['shin_l'] = [4, 0, 0]; key['shin_r'] = [14, 0, 0]; key['forearm_l'] = [-70, 0, -30]; key['forearm_r'] = [-25, 0, 0]
def add_joints_quad(clips):
    """Lower legs for the animals: a leg swinging forward lifts its lower half, folded legs tuck right under when lying down."""
    for nm in ('walk', 'work', 'trot'):
        ks = clips[nm]['keys']; out = []
        for i, k in enumerate(ks):
            out.append(k)
            if i + 1 < len(ks):   # passing pose between two strides: the pair now coming forward is lifted
                nxt = ks[i + 1]; m = {q: v for q, v in k.items() if q in ('body', 'root')}; m['t'] = (k['t'] + nxt['t']) / 2
                for lg in ('fl', 'fr', 'bl', 'br'): m['shin_' + lg] = [62 if nm == 'trot' else 42, 0, 0] if nxt['leg_' + lg][0] < k['leg_' + lg][0] else [5, 0, 0]
                out.append(m)
        clips[nm]['keys'] = out
    for c in clips.values():
        for key in c['keys']:
            for lg in ('fl', 'fr', 'bl', 'br'):
                g = key.get('leg_' + lg, [0, 0, 0])[0]
                key.setdefault('shin_' + lg, [round(min(150, 1.8 * -g), 1) if g < -45 else round(-min(150, 1.8 * g), 1) if g > 45 else 5, 0, 0])
if JOINTS: add_joints(CLIPS['human']['clips']); add_joints(CLIPS['troll']['clips'], base=0, kf=0.3); add_joints_quad(CLIPS['quadruped']['clips'])
json.dump(dict(convention='Evenly spaced poses: 8 per looping clip (pose 8 would be pose 0 again and is not stored), 9 per one-shot (first to last; hold the last). '
               'Per pose, per node: rotation in degrees for rotation_degrees (Godot default YXZ order) about the node origin (its joint). Negative X swings an arm or leg forward. '
               'root = the whole figure about its origin between the feet: rot in degrees, pos in metres. A node missing from a pose is at zero. '
               'Limbs are children of body, so a body rotation carries them; tool_r and club_r follow arm_r.',
               families={f: dict(figures=v['figures'], clips={c: baked(cl) for c, cl in v['clips'].items()}) for f, v in CLIPS.items()}), open(os.path.join(OUT, 'animations.json'), 'w'), indent=1)
strip = []; x = 0.0
for fig, clip, times, gap in (('militia_sword', 'guard', (0, 1.0), 2.0), ('townsman', 'get_up', (0, 0.5, 1.0), 2.4), ('troll', 'walk_wounded', (0, 0.6), 4.0), ('troll_warrior', 'idle_wounded', (0,), 4.0), ('troll', 'pickup', (0.45, 1.0), 4.4), ('guard', 'thrust', (0.24, 0.35), 2.4), ('militia_sword', 'attack', (0.4,), 2.0), ('militia_maul', 'hit', (0.12,), 1.8), ('townsman', 'walk_wounded', (0, 0.4), 1.6), ('farmer', 'fork', (0, 0.5), 2.2), ('baker', 'knead', (0.4,), 1.6), ('innkeeper', 'serve', (0.4,), 1.6), ('carpenter', 'saw', (0, 0.5), 1.8), ('child_boy', 'run', (0,), 1.2), ('child_girl', 'idle', (0,), 1.2), ('troll', 'throw', (0.5, 0.75), 4.2), ('troll_warrior', 'stagger', (0.2,), 4.0), ('troll_warrior', 'knockdown', (1.05, 1.5), 5.0),
                              ('townsman', 'walk', (0, 0.25), 1.5), ('courier', 'run', (0, 0.15), 1.7), ('farmer', 'carry', (0, 0.3), 1.6), ('woodcutter', 'chop', (0.36, 0.5625), 2.0), ('miner', 'mine', (0.36, 0.5625), 2.0), ('smith', 'hammer', (0.2, 0.3), 1.6), ('builder', 'saw', (0, 0.5), 1.6), ('guard_livery', 'attack', (0.25, 0.4), 2.2), ('townswoman', 'fall', (0.3, 1.1), 2.6),
                              ('troll_warrior', 'walk', (0, 0.75), 3.6), ('troll_warrior', 'attack', (0.375, 0.6), 4.0), ('troll', 'carry', (0, 0.9), 3.8), ('ox', 'walk', (0, 0.5), 3.2), ('sheep', 'graze', (2.0,), 2.0), ('raven', 'fly', (0,), 1.5), ('townsman', 'climb_ladder', (0, 0.5), 1.5), ('farmer', 'push_cart', (0, 0.3), 1.6), ('townsman', 'sit', (0,), 1.6), ('townsman', 'sleep', (0,), 2.6), ('fisher' if 'fisher' in FIGS else 'townsman', 'row', (0, 0.9), 1.8), ('horse', 'trot', (0, 0.3), 3.2), ('ox', 'rest', (0,), 3.2), ('dog', 'rest', (0,), 2.0)):
    fam = next(f for f in CLIPS.values() if fig in f['figures'])
    for t in times: x += gap / 2; strip.append((posed(FIGS[fig], sample(fam['clips'][clip], t)), (x * math.cos(math.radians(65)), 0, x * math.sin(math.radians(65))), TINTS[len(strip) % 6])); x += gap / 2
    x += 0.8
render(strip, atlas, os.path.join(OUT, 'preview_movement.jpg'), size=(16200, 520), yaw=65, pitch=12)

if os.environ.get('ANIM_GIF'):   # moving preview: every clip on a figure, as GIF rows
    from PIL import Image as _I
    rows = [[('townsman', 'idle'), ('townsman', 'walk'), ('courier', 'run'), ('farmer', 'carry'), ('farmer', 'push_cart'), ('townsman', 'climb_ladder'), ('townsman', 'sit'), ('townsman', 'sleep'), ('townsman', 'row')],
            [('woodcutter', 'chop'), ('miner', 'mine'), ('smith', 'hammer'), ('carpenter', 'saw'), ('farmer', 'fork'), ('baker', 'knead'), ('innkeeper', 'serve'), ('townsman', 'fall'), ('townsman', 'get_up')],
            [('militia_sword', 'attack'), ('guard', 'thrust'), ('militia_sword', 'guard'), ('townsman', 'hit'), ('townsman', 'walk_wounded'), ('troll', 'walk'), ('troll_warrior', 'attack'), ('troll', 'carry'), ('troll', 'throw')],
            [('horse', 'walk'), ('horse', 'trot'), ('ox', 'work'), ('cow', 'graze'), ('ox', 'rest'), ('dog', 'trot'), ('wolf', 'attack'), ('sheep', 'fall'), ('raven', 'fly')]]
    if os.environ['ANIM_GIF'] == 'life':
        rows = [[('townsman', 'sit_ground'), ('courier', 'eat_ground'), ('townswoman', 'warm_hands'), ('merchant', 'talk_ground'), ('miner', 'warm_hands_squat'), ('innkeeper', 'stir_squat'), ('townsman', 'eat'), ('merchant', 'drink'), ('townsman', 'talk_seated')],
                [('merchant', 'talk'), ('townswoman', 'talk'), ('baker', 'stir'), ('child_boy', 'play'), ('child_girl', 'play'), ('coachman', 'drive'), ('coachman', 'walk'), ('robber', 'threaten'), ('merchant', 'hands_up')],
                [('farmwife', 'milk'), ('farmwife', 'reap'), ('courier', 'scythe'), ('courier', 'plough'), ('courier', 'flail'), ('robber', 'idle'), ('robber_blade', 'guard'), ('jailer', 'walk'), ('townsman', 'locked')]]
    NF = 16; dx, dz = math.cos(math.radians(65)), math.sin(math.radians(65)); gap = 3.3
    def anchor(x0, x1, y1):
        q = Part(); q.pos = []; q.nrm = []; q.uv = []; q.col = []; q.idx = []
        for x, y in ((x0, -0.4), (x1, y1)):
            b = len(q.pos); q.pos += [(x * dx, y, x * dz), (x * dx + 0.001, y, x * dz), (x * dx, y + 0.001, x * dz)]; q.nrm += [(0, 0, 1)] * 3; q.uv += [(0, 0)] * 3; q.col += [(1, 1, 1)] * 3; q.idx += [b, b + 1, b + 2]
        return {'a': (q, (0, 0, 0), None)}
    frames = []
    for f in range(NF):
        tiles = []
        for r, row in enumerate(rows):
            items = [(anchor(-1.8, gap * len(row) - 1.2, 3.6 if r == 2 and len(rows) == 4 else 2.9), (0, 0, 0), TINTS[0])]
            for i, (fig, clip) in enumerate(row):
                fam = next(v for v in CLIPS.values() if fig in v['figures']); c = fam['clips'][clip]
                items.append((posed(FIGS[fig], sample(c, c['length'] * f / NF * (1.0 if c['loop'] else 0.999))), (i * gap * dx, 0, i * gap * dz), TINTS[(i + r) % 6]))
            p = os.path.join(OUT, '_f.png'); render(items, atlas, p, size=(1500, 210 if r != 2 or len(rows) == 3 else 250), yaw=65, pitch=14); tiles.append(_I.open(p).convert('RGB'))
        im = _I.new('RGB', (1500, sum(t.size[1] for t in tiles))); y = 0
        for t in tiles: im.paste(t, (0, y)); y += t.size[1]
        frames.append(im)
    os.remove(os.path.join(OUT, '_f.png'))
    frames[0].save(os.path.join(OUT, 'preview_animations.gif'), save_all=True, append_images=frames[1:], duration=80, loop=0)
