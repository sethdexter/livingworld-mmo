"""A light going-over of the kit, so that what was made of square blocks sits beside the newer hand-made pieces (30 Dec 2026).
usage: touch_up.py <build_kit.py> <textures_dir> <out_dir> [kit.json, to be brought up to date]
Everything is made as build_kit.py makes it, in the same sizes, places and paints, but a wooden block comes out as a hewn timber: grain along it, edges worn off, legs a
little crooked, and a wide one made up of boards. Stone blocks of props lose their sharp edges. Run it after build_kit.py and before fences.py, market.py and vehicles.py."""
import sys, json, zlib, os, math, ast
SRC, TEX, OUT = sys.argv[1:4]; KIT = sys.argv[4] if len(sys.argv) > 4 else None; os.makedirs(OUT, exist_ok=True)
import numpy as np
WOODS, STONES = {'planks', 'blackoak', 'red', 'teal', 'bluegrey'}, {'stone', 'rock'}; HAND = dict(prop=False, true=False)
src = open(SRC).read(); cut = src.index('\nPIECES = {'); end = src.index("for f, _, _ in MATS.values(): shutil.copyfile"); end = min(end, src.index('\ndef render('))
sys.argv = [SRC, TEX, OUT]; G = {'__name__': 'kit'}

def timber(m, lo, hi, axis, mat, rng, wear, bow, uneven):
    """A timber along `axis` within lo..hi, its four long edges worn off."""
    a, b = [i for i in range(3) if i != axis]; s = G['MATS'][mat][1]; h = np.array([(hi[a] - lo[a]) / 2, (hi[b] - lo[b]) / 2]); c = np.array([(hi[a] + lo[a]) / 2, (hi[b] + lo[b]) / 2]); L0, L1 = lo[axis], hi[axis]
    L0 += rng.uniform(0, uneven); L1 -= rng.uniform(0, uneven); w = min(wear, h.min() * .55); n = 2 if bow and L1 - L0 > .5 else 1; rings = []; o = rng.uniform(0, 1)
    for k in range(n + 1):
        t = k / n; e = rng.uniform(0, bow, 2) if bow else np.zeros(2); q = h - e; g = (h - q) * rng.choice([-1, 1], 2); f = [w * rng.uniform(.7, 1.0) for _ in range(4)] if bow else [w] * 4; P = []
        for (x, y), z in zip(((-1, -1), (1, -1), (1, 1), (-1, 1)), f):
            u, v = (x * q[0], y * (q[1] - z)), (x * (q[0] - z), y * q[1]); P += [u, v] if x * y > 0 else [v, u]
        R = []
        for p in P: r = np.zeros(3); r[a], r[b], r[axis] = c[0] + g[0] + p[0], c[1] + g[1] + p[1], L0 + (L1 - L0) * t; R.append(r)
        rings.append(R)
    mid = np.zeros(3); mid[a], mid[b], mid[axis] = c[0], c[1], (L0 + L1) / 2
    for r0, r1 in zip(rings, rings[1:]):
        d = 0.0
        for k in range(8):
            j = (k + 1) % 8; e = np.linalg.norm(r0[j] - r0[k]); cc = mid.copy(); cc[axis] = (r0[0][axis] + r1[0][axis]) / 2
            if e > 1e-4: m.poly([r0[k], r0[j], r1[j], r1[k]], mat, cc, [((o + d) / s, -r0[k][axis] / s), ((o + d + e) / s, -r0[j][axis] / s), ((o + d + e) / s, -r1[j][axis] / s), ((o + d) / s, -r1[k][axis] / s)])
            d += e
    for R in (rings[0], rings[-1]):
        for q in ((0, 1, 2, 3), (0, 3, 4, 7), (7, 4, 5, 6)): m.poly([R[i] for i in q], mat, mid)

def box(self, lo, hi, mat):
    keep = G['SUB']; G['SUB'] = max(keep, .95) if HAND['prop'] else keep
    try: hewn(self, lo, hi, mat)
    finally: G['SUB'] = keep

def hewn(self, lo, hi, mat):
    """What a box is made into: a timber, a panel of boards, a block faced with boards, or, where it is too small to tell, a box."""
    lo, hi = np.minimum(lo, hi).astype(float), np.maximum(lo, hi).astype(float); D = hi - lo; prop = HAND['prop']; plain = G['Mesh'].plain_box
    rng = np.random.default_rng(zlib.crc32(np.round(np.concatenate([lo, hi]), 3).tobytes())); order = np.argsort(D); S, M, L = order; seam = np.r_[lo, hi]
    if mat in STONES and prop and D[S] > .1: return timber(self, lo, hi, int(L), mat, rng, min(.045, D[S] * .2), .012 if D[L] < 1.2 else 0, 0)
    if mat not in WOODS or D[L] < .16 or D[S] < .018: return plain(self, tuple(lo), tuple(hi), mat)
    if D[M] >= .34 and D[S] <= (.16 if prop else .085):      # a panel: boards side by side, some a hair prouder than others
        n = max(2, int(round(D[M] / .22))); w = rng.uniform(.8, 1.2, n); x = lo[M] + np.concatenate([[0], np.cumsum(w)]) / w.sum() * D[M]
        for k in range(n):
            a, b = lo.copy(), hi.copy(); a[M], b[M] = x[k], x[k + 1]; t = rng.uniform(0, min(.013 if prop else .010, D[S] * .22), 2); a[S] += t[0]; b[S] -= t[1]; timber(self, a, b, int(L), mat, rng, min(.016, D[S] * .34), 0, .028 if prop else .008)
        return
    if D[M] >= .34 and D[S] >= .34:                           # a solid block, faced with boards
        if not prop: return plain(self, tuple(lo), tuple(hi), mat)
        t = .02; plain(self, tuple(lo + t * .8), tuple(hi - t * .8), mat); up = 1
        for ax in (0, 2):
            o = 2 - ax; n = max(2, int(round(D[o] / .2))); w = rng.uniform(.8, 1.2, n); x = lo[o] + np.concatenate([[0], np.cumsum(w)]) / w.sum() * D[o]
            for side in (0, 1):
                for k in range(n): a, b = lo.copy(), hi.copy(); a[o], b[o] = x[k], x[k + 1]; p = rng.uniform(0, .006); a[ax], b[ax] = (lo[ax] + p, lo[ax] + t + p) if side == 0 else (hi[ax] - t - p, hi[ax] - p); timber(self, a, b, up, mat, rng, .006, 0, .006)
        return
    if D[M] >= .34 and not prop and D[L] < 4 * D[M]: return plain(self, tuple(lo), tuple(hi), mat)
    timber(self, lo, hi, int(L), mat, rng, min(.042, D[S] * .27), (min(.020, D[S] * .17) if prop and not HAND['true'] else 0), (.012 if prop else 0))

exec(compile(src[:cut], SRC, 'exec'), G); G['Mesh'].plain_box = G['Mesh'].box; G['Mesh'].box = box
# remake.py's new shapes take the place of build_kit.py's of the same name, now or as soon as build_kit.py gets to them.
for n in ast.parse(src[:end]).body:                                         # every tool to hand from the start: new pieces use some that build_kit.py makes further down
    if isinstance(n, ast.FunctionDef) and n.name not in G: exec(compile(ast.Module([n], []), SRC, 'exec'), G)
mine = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'remake.py'); G.update(HAND=HAND, zlib=zlib); before = dict(G)
exec(compile(open(mine).read(), mine, 'exec'), G); REMADE = {k: v for k, v in G.items() if callable(v) and before.get(k) is not v}
def kinds(name, new):
    old = G[name]; G[name] = lambda kind, *a, **k: new[kind]() if kind in new else old(kind, *a, **k)
kinds('site', G['SITES'])
# The lists of pieces and of props are filled in turn; which hand is wanted is told by the name of whatever is being filled.
tree = ast.parse(src[:end]); first = src[:cut].count('\n') + 1
def names(n):
    t = n.targets[0] if isinstance(n, ast.Assign) else n.value.func.value if isinstance(n, ast.Expr) and isinstance(n.value, ast.Call) and isinstance(n.value.func, ast.Attribute) else None
    while isinstance(t, (ast.Subscript, ast.Attribute)): t = t.value
    return getattr(t, 'id', '')
for n in tree.body:
    if n.lineno <= first: continue
    HAND['prop'] = names(n) != 'PIECES'; exec(compile(ast.Module([n], []), SRC, 'exec'), G)
    if isinstance(n, ast.FunctionDef):
        if n.name in REMADE: G[n.name] = REMADE[n.name]
        if n.name in ('trade', 'life'): kinds(n.name, G[{'trade': 'TRADES', 'life': 'LIVES'}[n.name]])
G['MATS']['iron'] = G['MATS']['wrought']                      # iron is dark, not the pale scree it was first painted with
# Left as they are: floors and stairs, which people stand on, whatever has a maker of its own since, and what has no wood or stone in it.
SKIP = ('floor_', 'stairs_', 'steps_', 'town_', 'bridge_', 'fence_', 'palisade', 'paving', 'windmill', 'waterwheel'); OWN = {'barrel', 'crate', 'sack', 'pack_basket', 'chest_ironbound', 'market_scales', 'trough', 'bucket_water', 'market_stall_red', 'market_stall_green', 'market_stall_plain', 'fence_rail', 'fence_wattle', 'fence_gate', 'ship_cog', 'coach_open', 'coach_passenger', 'coach_load_goods', 'wagon_covered'}
kit = json.load(open(KIT)) if KIT else None; was = now = 0
for kind, pre in (('PIECES', ''), ('PROPS', 'prop_')):
    for name, (mesh, _) in G[kind].items():
        if name in OWN or kind == 'PIECES' and name.startswith(SKIP) or name not in ('hay_bale', 'log_pile', 'straw_pallet') and not (WOODS | STONES) & set(mesh.prims): continue
        mesh.write(f'{OUT}/{pre}{name}.gltf')
        if kit and name in kit[kind.lower()]: e = kit[kind.lower()][name]; was += e['triangles']; e['triangles'] = mesh.tris(); now += e['triangles']
if kit:
    kit['materials']['iron']['texture'] = kit['materials']['wrought']['texture']; json.dump(kit, open(KIT, 'w'), indent=1, ensure_ascii=False); print('triangles', was, 'to', now)
