# Pictures for the bags out of the sculpted things, for wares that have no painted picture:  python3 tools/tool_icons.py <things cache> godot/ui
# The cache is what assets/v1/folk/things.py leaves in /tmp/things_cache.
import sys, pickle, numpy as np
from PIL import Image, ImageFilter
# ware (as in Callings.cs, small letters) : model
WARES = dict(iron='bar_iron', crowbar='crowbar', saw='saw', plane='plane', hoe='hoe', scythe='scythe', spade='spade', sickle='sickle', shears='shears', knife='knife_skinning', cleaver='cleaver', awl='awl', tongs='tongs', ladle='ladle', censer='censer',
    rod='fishing_rod', crook='crook', shovel='grain_shovel', peel='peel', paddle='mash_paddle', shuttle='shuttle', pestle='pestle', scoop='scoop', quill='quill', ledger='ledger', whip='whip', lock='lock', pan='pan')
SIZE, OVER = 120, 6
def icon(d):
    v, f, uv, im = d['v'].astype(float), d['f'], d['uv'], d['im'][..., :3].astype(float); mid = (v.max(0) + v.min(0)) / 2; v = v - mid
    size = v.max(0) - v.min(0); long, wide, thin = np.argsort(-size); depth = np.eye(3)[thin]; up = np.eye(3)[long]; side = np.cross(up, depth)
    # Seen a little from the side, so that it has a body, and aslant if it is a long thing.
    a = np.radians(28); depth, side = depth * np.cos(a) + side * np.sin(a), side * np.cos(a) - depth * np.sin(a); s = np.radians(-42 if size[long] > 1.5 * size[wide] else 0); up, side = up * np.cos(s) - side * np.sin(s), side * np.cos(s) + up * np.sin(s)
    if size[long] <= 1.5 * size[wide] and long != 1 and thin != 1: up, side = side, -up
    if d.get('upright'): up, side, depth = np.array([0, 1., 0]), np.array([.9, 0, -.43]), np.array([.43, 0, .9])
    x, y, z = v @ side, -(v @ up), v @ depth; n = SIZE * OVER; k = n * .88 / max(np.ptp(x), np.ptp(y)); x = (x - (x.max() + x.min()) / 2) * k + n / 2; y = (y - (y.max() + y.min()) / 2) * k + n / 2
    out = np.zeros((n, n, 4)); far = np.full((n, n), -1e9); sun = side * -.5 + up * .65 + depth * .6; sun /= np.linalg.norm(sun)
    for t in f:
        X, Y = x[t], y[t]; x0, x1, y0, y1 = int(max(0, X.min())), int(min(n - 1, X.max()) + 1), int(max(0, Y.min())), int(min(n - 1, Y.max()) + 1); area = (X[1] - X[0]) * (Y[2] - Y[0]) - (X[2] - X[0]) * (Y[1] - Y[0])
        if abs(area) < 1e-6: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); b1 = ((gx - X[0]) * (Y[2] - Y[0]) - (X[2] - X[0]) * (gy - Y[0])) / area; b2 = ((X[1] - X[0]) * (gy - Y[0]) - (gx - X[0]) * (Y[1] - Y[0])) / area; b0 = 1 - b1 - b2; hit = (b0 >= -1e-6) & (b1 >= -1e-6) & (b2 >= -1e-6) & (gx < n) & (gy < n)
        if not hit.any(): continue
        px, py = gx[hit], gy[hit]; b = np.stack([b0[hit], b1[hit], b2[hit]], 1); deep = b @ z[t]; near = deep > far[py, px]; px, py, b = px[near], py[near], b[near]; far[py, px] = deep[near]
        q = b @ uv[t]; h, w = im.shape[:2]; tint = im[np.clip(q[:, 1].astype(int), 0, h - 1), np.clip(q[:, 0].astype(int), 0, w - 1)]; face = np.abs(b @ d['n'][t] @ sun) * .75 + .55
        out[py, px, :3] = np.clip(tint * face[:, None] * 1.25, 0, 255); out[py, px, 3] = 255
    pic = Image.fromarray(out.astype('uint8'), 'RGBA'); edge = Image.new('RGBA', pic.size, (30, 22, 16, 255)); edge.putalpha(pic.getchannel('A').filter(ImageFilter.MaxFilter(9))); edge.alpha_composite(pic); return edge.resize((SIZE, SIZE), Image.LANCZOS)
if __name__ == '__main__':
    for ware, model in WARES.items(): d = pickle.load(open(f'{sys.argv[1]}/{model}', 'rb')); d['upright'] = ware == 'lock'; icon(d).save(f'{sys.argv[2]}/{ware}.png')
