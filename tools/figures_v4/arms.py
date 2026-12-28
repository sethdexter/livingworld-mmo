"""Weapons and armour (figures_v4 on). A weapon is held at its own origin: the right hand's point along +Z of the forearm with the edge
to -Y; a spear or a fork stands up along +Y and the game lays it level (blue and green vertex colour) for the movements that need it; a bow is held in the
left hand. Armour is a suit with the same joints as a person, drawn over whatever they wear."""
import math
import numpy as np
import people
from people import rings, surf, HS, NECK, SHO, ELB, HIP, KNEE
P_ = {}
def setup(Part, TINT, tile_uv): P_.update(Part=Part, T=TINT, uv=tile_uv)
S = lambda p, V, tile, **k: surf(p, V, tile, P_['T'], P_['uv'], **k)
new = lambda: P_['Part']()
def along(V, axis):   # rings are made about Y; lay them along Z or X
    V = np.asarray(V, float); return V if axis == 'y' else np.stack([V[..., 0], -V[..., 2], V[..., 1]], -1) if axis == 'z' else np.stack([V[..., 1], V[..., 0], V[..., 2]], -1)
def turn(p, rs, tile, n=8, sq=2.0, axis='z', **k): return S(p, along(rings(rs, n, sq), axis), tile, **k)
def rod(p, a, b, r, tile, n=7, axis='z', mid=1.0): return turn(p, [(a, 0, 0, r * .92, r * .92), (a + (b - a) * .5, 0, 0, r * mid, r * mid), (b, 0, 0, r, r)], tile, n, axis=axis)
def plate(p, pts, t, tile, inset=.55, at=None, x=0.0):
    """A flat piece in the YZ plane, thin at its edge and t thick (half) within: pts are (z, y)."""
    q = np.array(pts, float); c = np.array(at if at is not None else q.mean(0)); i = c + (q - c) * inset; P = lambda a, d: np.array([x + d, a[1], a[0]]); m = P(c, 0)
    for s in (1, -1):
        for k in range(len(q)):
            j = (k + 1) % len(q); far = m - np.array([s, 0, 0]); p.quad([P(q[k], 0), P(q[j], 0), P(i[j], s * t), P(i[k], s * t)], tile, far); p.quad([P(i[k], s * t), P(i[j], s * t), P(c, s * t)], tile, far)
    return p
def mark(p, c): p.col = [c] * len(p.col); return p
LEVEL, OTHER = (0.0, 1.0, 1.0, 1.0), (0.0, 0.0, 1.0, 1.0)
GRIP_R, GRIP_L = (-.012, -.345, .03), (.012, -.345, .03); LEAN = .13

def lean(p):   # a shaft carried upright leans away from the head; the game takes the lean out when it is levelled
    p.pos = [np.array([v[0] - LEAN * v[1], v[1], v[2]]) for v in p.pos]; return mark(p, LEVEL)
def _stand(p, first):
    for i in range(first, len(p.pos)): x, y, z = p.pos[i]; p.pos[i] = np.array([y, z, x]); a, b, c = p.nrm[i]; p.nrm[i] = np.array([b, c, a])
def spear():
    p = new(); rod(p, -.74, 1.42, .019, 'wood', axis='y', mid=1.1); Y = lambda rs, t, n=8: turn(p, rs, t, n, axis='y')
    Y([(-.82, 0, 0, .003, .003), (-.74, 0, 0, .02, .02), (-.66, 0, 0, .022, .022)], 'steel', 6); Y([(1.3, 0, 0, .024, .024), (1.46, 0, 0, .02, .02), (1.54, 0, 0, .014, .012)], 'steel')
    for y in (1.33, 1.41): Y([(y - .008, 0, 0, .027, .027), (y + .008, 0, 0, .027, .027)], 'leather2', 6)
    Y([(-.06, 0, 0, .0215, .0215), (.12, 0, 0, .0225, .0225)], 'leather2', 7)
    f = len(p.pos); b = [(1.48, .012), (1.56, .05), (1.66, .043), (1.88, 0)]; plate(p, b + [(y, -x) for y, x in b[-2::-1]], .012, 'bright', .3, at=(1.62, 0)); plate(p, [(1.40, .02), (1.44, .08), (1.47, .02), (1.47, -.02), (1.44, -.08), (1.40, -.02)], .009, 'steel', .5); _stand(p, f)
    return lean(p)
def fork():
    p = new(); rod(p, -.6, 1.3, .019, 'wood', axis='y', mid=1.1); turn(p, [(1.2, 0, 0, .024, .024), (1.32, 0, 0, .022, .022)], 'steel', 7, axis='y')
    for x in (-.11, 0, .11): S(p, [[(x * q + a, y, .05 * math.sin((y - 1.3) * 5) + c) for a, c in ((.009, 0), (0, .009), (-.009, 0), (0, -.009))] for y, q in ((1.3, .15), (1.38, .85), (1.5, 1), (1.64, .96), (1.78, .9))], 'steel')
    return lean(p)
def staff():
    p = new(); S(p, [[(.02 * math.sin(y * 3) + r * math.cos(a), y, .012 * math.sin(y * 5) + r * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 7, endpoint=False)] for y, r in ((-.72, .014), (-.3, .02), (.2, .019), (.7, .022), (1.05, .024), (1.18, .04), (1.27, .03), (1.32, .008))], 'wood')
    p.pos = [np.array([v[0] - LEAN * v[1], v[1], v[2]]) for v in p.pos]; return p
def handle(p, a, b, r=.018, tile='wood'):   # an oval haft, a little thicker at the end the hand stops at
    return turn(p, [(a, 0, 0, r * .95, r * 1.35), (a + .05, 0, 0, r * .85, r * 1.15), (a + (b - a) * .5, 0, 0, r * .9, r * 1.2), (b, 0, 0, r, r * 1.3)], tile, 8)
def sword():
    p = new(); turn(p, [(-.075, 0, 0, .014, .017), (0, 0, 0, .0165, .02), (.075, 0, 0, .0135, .017)], 'leather2', 8)
    for z in (-.05, -.02, .01, .04): turn(p, [(z - .004, 0, 0, .018, .0215), (z + .004, 0, 0, .018, .0215)], 'shade', 7)
    S(p, along(rings([(-.017, 0, 0, .026, .026), (-.012, 0, 0, .036, .036), (.012, 0, 0, .036, .036), (.017, 0, 0, .026, .026)], 12), 'x') + np.array([0, 0, -.112]), 'steel')
    S(p, [[(x, y, .088 + w * z + .1 * y * y) for x, z in ((.011, -1), (.011, 1), (-.011, 1), (-.011, -1))] for y, w in ((-.115, .013), (-.09, .009), (0, .013), (.09, .009), (.115, .013))], 'steel')
    e = [(.098, .026), (.45, .0235), (.76, .0185), (.875, .009), (.915, 0)]; r = [(z, h, .0065 - .003 * z) for z, h in e[:-1]]; q = lambda *a: p.quad([np.array(v) for v in a], 'bright', (-100 * np.sign(sum(v[0] for v in a)), 0, .5))
    for s in (1, -1):      # diamond section with a fuller's dark line down it
        for (z0, h0, t0), (z1, h1, t1) in zip(r, r[1:] + [(.915, 0, 0)]):
            for u in (1, -1): q((0, u * h0, z0), (0, u * h1, z1), (s * t1, u * h1 * .22, z1), (s * t0, u * h0 * .22, z0))
            q((s * t0, h0 * .22, z0), (s * t1, h1 * .22, z1), (s * t1, -h1 * .22, z1), (s * t0, -h0 * .22, z0))
    return p
def shield():
    p = new(); c = .075; D = lambda rs, tl, n=18, **k: S(p, along(rings(rs, n), 'x') + np.array([c, -.155, .0]), tl, **k)
    D([(-.03, 0, 0, .35, .35), (.012, 0, 0, .33, .33), (.045, 0, 0, .22, .22), (.06, 0, 0, .08, .08)], 'livery', capb=False); D([(-.032, 0, 0, .345, .345), (-.012, 0, 0, .2, .2), (.0, 0, 0, .02, .02)], 'wood', capb=False)
    D([(-.042, 0, 0, .335, .335), (-.045, 0, 0, .362, .362), (-.012, 0, 0, .366, .366), (.014, 0, 0, .325, .325)], 'steel', capt=False, capb=False)
    D([(.05, 0, 0, .125, .125), (.062, 0, 0, .12, .12), (.066, 0, 0, .082, .082), (.105, 0, 0, .062, .062), (.128, 0, 0, .02, .02)], 'bright', 12, capb=False)
    for a in np.arange(8) * math.pi / 4 + .39: y, z = -.155 + .27 * math.sin(a), .27 * math.cos(a); p.block((c + .026, y - .013, z - .013), (c + .042, y + .013, z + .013), 'steel')
    p.block((c - .05, -.2, -.05), (c - .02, -.17, .05), 'leather2'); return p
def axe():
    p = new(); handle(p, -.42, .5); plate(p, [(.44, -.02), (.455, -.09), (.40, -.185), (.375, -.215), (.47, -.232), (.545, -.215), (.575, -.17), (.53, -.09), (.52, -.02)], .012, 'bright', .55, at=(.485, -.1))
    turn(p, [(.425, 0, -.0, .026, .036), (.455, 0, 0, .029, .044), (.52, 0, 0, .029, .044), (.545, 0, 0, .024, .034)], 'steel', 8, 3); turn(p, [(-.08, 0, 0, .0195, .026), (.08, 0, 0, .0195, .026)], 'leather2'); return p
def pick():
    p = new(); handle(p, -.42, .52); V = []
    for y, z, w in ((-.36, .4, .003), (-.27, .47, .011), (-.14, .525, .018), (0, .54, .026), (.13, .525, .018), (.24, .48, .013), (.31, .435, .007)):
        V.append([(a * w * (.8 if y < .1 else .8 + (y - .1) * 8), y, z + b * w) for a, b in ((1, 0), (0, 1), (-1, 0), (0, -1))])
    S(p, V, 'steel'); turn(p, [(.49, 0, 0, .032, .038), (.585, 0, 0, .03, .036)], 'steel', 8, 3); return p
def hammer():
    p = new(); handle(p, -.09, .3, .016); S(p, [[(a * w, y, .285 + b * w) for a, b in ((1, .5), (.5, 1), (-.5, 1), (-1, .5), (-1, -.5), (-.5, -1), (.5, -1), (1, -.5))] for y, w in ((-.085, .024), (-.075, .03), (-.045, .03), (-.035, .022), (.035, .022), (.05, .019), (.095, .006))], 'steel'); return p
def maul():
    p = new(); handle(p, -.46, .56, .021); B = lambda rs, t: S(p, along(rings([(y, x, z, a, b) for y, x, z, a, b in rs], 10, 2.6), 'y') + np.array([0, 0, .56]), t)
    B([(-.155, 0, 0, .056, .056), (-.145, 0, 0, .064, .064), (.145, 0, 0, .064, .064), (.155, 0, 0, .056, .056)], 'wood')
    for y in (-.112, .112): B([(y - .03, 0, 0, .07, .07), (y + .03, 0, 0, .07, .07)], 'steel')
    for y in (-.16, .16): B([(y - .008, 0, 0, .052, .052), (y + .008, 0, 0, .052, .052)], 'steel')
    turn(p, [(-.08, 0, 0, .0225, .03), (.1, 0, 0, .0225, .03)], 'leather2'); turn(p, [(-.47, 0, 0, .025, .033), (-.42, 0, 0, .025, .033)], 'steel'); return p
def saw():
    p = new(); S(p, [[(x, y, z) for x, y in ((.013, h0), (.013, h1), (-.013, h1), (-.013, h0))] for z, h0, h1 in ((-.055, -.03, .045), (-.04, -.055, .07), (.03, -.05, .06), (.075, -.075, .045))], 'wood')
    n = 13; z = np.linspace(.06, .66, n); q = [(.06, .035), (.66, -.015)] + [(z[k], -.075 - (.012 if k % 2 else 0)) for k in range(n - 1, -1, -1)]
    c = np.array([.35, -.03]); P = lambda a, d: np.array([d, a[1], a[0]])
    for s in (.003, -.003): [p.quad([P(q[k], s), P(q[(k + 1) % len(q)], s), P(c, s)], 'bright', (-s * 99, 0, .35)) for k in range(len(q))]
    return p
def cudgel():
    p = new(); S(p, [[(r * math.cos(a) * (1 + .1 * math.sin(3 * a + z * 9)), .012 * math.sin(z * 7) + r * math.sin(a), z) for a in np.linspace(0, 2 * math.pi, 8, endpoint=False)] for z, r in ((-.1, .02), (-.05, .017), (.12, .02), (.32, .03), (.46, .046), (.56, .044), (.61, .022))], 'wood'); return p
HOLD = dict(spear=spear, fork=fork, staff=staff, sword=sword, axe=axe, pick=pick, hammer=hammer, maul=maul, saw=saw, cudgel=cudgel)

def bow(half, drawn):
    p = new(); b = .2 if half > .7 else .19; h, tip = (half * .95, b + .13) if drawn else (half, b); g = np.array(GRIP_L); V = []; r0 = .0165 if half > .7 else .014
    for t in np.linspace(-1, 1, 13): y = tip * abs(t) ** 2.2 + (-.03 * max(0, abs(t) - .85) / .15 if half < .7 else 0); r = r0 * (1.05 - .6 * abs(t)); V.append([g + (r * math.cos(a), y - .012 + r * 1.15 * math.sin(a), t * h) for a in np.linspace(0, 2 * math.pi, 7, endpoint=False)])
    S(p, V, 'wood'); S(p, [[g + (r0 * 1.2 * math.cos(a), -.012 + r0 * 1.4 * math.sin(a), z) for a in np.linspace(0, 2 * math.pi, 7, endpoint=False)] for z in (-.07, .07)], 'leather2')
    ends = [g + (0, tip - .012 - (.02 if half < .7 else 0), s * h * .975) for s in (1, -1)]; nock = np.array([-2 * SHO[0] * people.TRUNK - .012, -.345, .03]); tri = [(.0035 * math.cos(a), .0035 * math.sin(a)) for a in (0, 2.1, 4.2)]
    def cord(a, b, tile, far, r=1.0, sides=tri):
        f = len(p.pos); n = len(sides)
        for k in range(n):
            u, v = sides[k], sides[(k + 1) % n]; m = np.array([u[0] + v[0], 0, u[1] + v[1]]); m = m / max(np.linalg.norm(m), 1e-9); i = len(p.pos)
            for w, end, o in ((a, 0, u), (a, 0, v), (b, 1, v), (b, 1, u)): p.pos.append(np.array([w[0] + o[0] * r, w[1], w[2] + o[1] * r])); p.nrm.append(m); p.uv.append(P_['uv'](tile, .5, .5)); p.col.append(OTHER if far and end else (0, 0, 0, 1.0))
            p.idx += [i, i + 1, i + 2, i, i + 2, i + 3]
    if not drawn: cord(ends[0], ends[1], 'linen', False, .8, [(.004, 0), (-.002, .0035), (-.002, -.0035)])
    else:
        for e in ends: cord(e, nock, 'linen', True)
        a = g + (.022, -.1, .012); cord(a, nock, 'wood', True, 1.6); f = len(p.pos); q = new(); S(q, [[a + (r * math.cos(t), y, r * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 4, endpoint=False)] for y, r in ((.01, .006), (-.005, .013), (-.06, .001))], 'steel'); q2 = new()
        for t in (0, 2.1, 4.2): d = np.array([math.cos(t), 0, math.sin(t)]) * .026; q2.quad([nock + (0, -.03, 0), nock + d + (0, -.04, 0), nock + d * .9 + (0, -.13, 0), nock + (0, -.17, 0)], 'linen', nock - np.cross(d, (0, 1, 0)))
        mark(q2, OTHER)
        for z in (q, q2): i = len(p.pos); p.pos += z.pos; p.nrm += z.nrm; p.uv += z.uv; p.col += z.col; p.idx += [i + k for k in z.idx]
    return p
def quiver():
    p = new(); a, b = np.array([.06, .92, -.24]), np.array([-.15, 1.42, -.245]); u = (b - a) / np.linalg.norm(b - a); x = np.cross(u, (0, 0, 1.)); x /= np.linalg.norm(x); y = np.cross(x, u)
    R = lambda s, r, n=9, o=(0, 0): [a + u * s + x * (o[0] + r * math.cos(t)) + y * (o[1] + r * .8 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, n, endpoint=False)]
    S(p, [R(-.02, .035), R(0, .05), R(.3, .055), R(.52, .066)], 'leather2', capt=False, both=True, inner='shade'); S(p, [R(.47, .07), R(.51, .072)], 'steel')
    for i, (ox, oy) in enumerate(((-.03, .01), (.0, .025), (.03, .005), (-.012, -.025), (.022, -.022))):
        t = .64 + .02 * (i % 3); S(p, [R(.3, .005, 4, (ox, oy)), R(t, .005, 4, (ox, oy))], 'wood')
        for w in (0, 1.57): d = (x * math.cos(w + i) + y * math.sin(w + i)) * .022; c = a + x * ox + y * oy; p.quad([c + u * (t - .1) - d, c + u * (t - .1) + d, c + u * (t - .015) + d, c + u * (t - .015) - d], 'linen', c - np.cross(d, u))
    S(p, [[(-.17 + dx, 1.44 + dy, -.02), (-.03 + dx, 1.25 + dy, .165), (.17 + dx, 1.02 + dy, .1)] for dx, dy in ((-.014, -.014), (.014, .014))], 'leather2', closed=False, both=True); return p

SKEL = dict(body=((0, 0, 0), None), head=((0, NECK, 0), 'body'), **{'arm_' + s: ((x * SHO[0], SHO[1], -.005), 'body') for s, x in (('l', 1), ('r', -1))}, **{'forearm_' + s: ((0, -ELB, 0), 'arm_' + s) for s in 'lr'},
            **{'leg_' + s: ((x * .092, HIP, 0), 'body') for s, x in (('l', 1), ('r', -1))}, **{'shin_' + s: ((0, -KNEE, 0), 'leg_' + s) for s in 'lr'})
def skeleton(**parts): return {k: (parts.get(k), t, par) for k, (t, par) in SKEL.items()}
def held(name):
    """The thing alone on an empty body, for the game to lay over anybody. Returns {node: (Part or None, translation, parent)}."""
    N = people.stout(skeleton(), people.TRUNK, people.LIMB)
    if 'bow' in name: d = name.endswith('_drawn'); N['bow'] = (bow(.88 if name.startswith('long') else .56, d), (0, 0, 0), 'forearm_l'); N['quiver'] = (quiver(), (0, 0, 0), 'body'); return N
    N['tool_r'] = (HOLD[name](), GRIP_R, 'forearm_r')
    if name == 'sword': N['tool_l'] = (shield(), (0, 0, 0), 'forearm_l')
    return N

def armour(kind):
    b, h = new(), new(); plate_, mail = kind == 'plate', kind == 'mail'; N = {}; M = dict(padded='quilt', mail='mail', plate='bright')[kind]
    def keel(rs, n, sq, k, **kw):   # a ridge down the front of a breastplate
        V = np.asarray(rings(rs, n, sq, **kw), float); f = np.exp(-(V[..., 0] / .035) ** 2) * (V[..., 2] > 0); V[..., 2] += k * f; return V
    n = 24 if not plate_ else 20; fold = (lambda t: .018) if kind == 'padded' else None; r = 3 if mail else 2
    coat = [(.965, 0, .008, .178, .142), (1.02, 0, .01, .176, .14), (1.15, 0, .012, .2, .155), (1.29, 0, .012, .24, .172), (1.385, 0, .0, .24, .15), (1.45, 0, -.008, .165, .122), (1.5, 0, -.012, .098, .1)]
    low = .56 if mail else .6
    if not plate_:
        S(b, rings(coat, n, 2.4, fold), M, reps=r); S(b, rings([(low, 0, -.012, .272, .232), (.8, 0, -.004, .232, .192), (1.0, 0, .008, .182, .146)], n, 2.1, (lambda t: .03) if kind == 'padded' else (lambda t: .05 * (1 - t)), 1.0, hem=.008), M, reps=r)
        S(b, rings([(.965, 0, .008, .19, .154), (1.015, 0, .008, .188, .152)], 18, 2.3), 'leather2'); b.block((-.03, .96, .155), (.03, 1.02, .172), 'steel'); S(b, [[(x + .03 * y, 1.0 - y, .168 + .1 * y) for x in (-.018, .018)] for y in (0, .22)], 'leather2', closed=False, both=True)
        S(b, rings([(1.44, 0, -.01, .12, .115), (1.49, 0, -.012, .096, .104), (1.545, 0, -.008, .09, .102)], 16, 2.0, fold), M, capb=False, both=True)
        if kind == 'padded':
            for y in (1.06, 1.14, 1.22, 1.3, 1.38): b.block((-.02, y - .008, .152 + (.02 if y > 1.1 else 0) - (.02 if y > 1.35 else 0)), (.02, y + .008, .168 + (.02 if y > 1.1 else 0) - (.02 if y > 1.35 else 0)), 'leather2')
    else:
        S(b, rings([(.62, 0, -.01, .262, .222), (.8, 0, -.004, .228, .188), (1.0, 0, .008, .18, .144)], n, 2.1, lambda t: .04 * (1 - t), 1.0, hem=.006), 'mail', reps=3)
        S(b, keel([(.985, 0, .01, .176, .142), (1.02, 0, .012, .172, .14), (1.12, 0, .018, .2, .165), (1.24, 0, .018, .238, .186), (1.34, 0, .01, .244, .176), (1.405, 0, .0, .222, .15), (1.44, 0, -.005, .15, .118)], n, 2.4, .02), M)
        for i in range(4): y = .99 - i * .055; q = i * .013; S(b, keel([(y - .058, 0, .004, .2 + q, .163 + q), (y, 0, .006, .182 + q, .147 + q)], n, 2.2, .006), 'bright' if i % 2 else 'steel', capt=False, capb=False)
        S(b, rings([(1.395, 0, .0, .2, .15), (1.46, 0, -.006, .13, .122), (1.5, 0, -.01, .1, .108), (1.515, 0, -.012, .1, .108), (1.522, 0, -.012, .105, .113)], 18, 2.0), 'steel', capt=False, both=True, inner='shade')
        S(b, rings([(.968, 0, .008, .192, .156), (1.0, 0, .008, .19, .154)], 18, 2.3), 'leather2'); b.block((-.025, .962, .158), (.025, 1.005, .176), 'steel')
    s = HS; H = lambda rs, tl, m=16, sq=2.0, **k: S(h, rings([tuple(q * s for q in r_) for r_ in rs], m, sq, k.pop('fold', None), 0, k.pop('a0', 0), k.pop('a1', 360)), tl, **k); face = dict(a0=132, a1=408, closed=False, both=True)
    if kind == 'padded':
        H([(.2, 0, -.014, .107, .13), (.25, 0, -.02, .1, .12), (.29, 0, -.024, .07, .086), (.312, 0, -.024, .02, .03)], M, 18, fold=lambda t: .02, capb=False); H([(-.0, 0, -.02, .09, .1), (.08, 0, -.02, .1, .118), (.21, 0, -.014, .107, .13)], M, 16, fold=lambda t: .015, **face); H([(.2, 0, -.014, .112, .135), (.222, 0, -.014, .111, .134)], 'leather2')
    else:
        H([(-.085, 0, -.012, .17, .135), (-.04, 0, -.016, .125, .118), (.0, 0, -.016, .103, .116), (.1, 0, -.016, .106, .124), (.21, 0, -.014, .107, .13)], 'mail', 16, reps=2, **face); H([(-.085, 0, -.012, .17, .135), (-.045, 0, -.01, .125, .12), (-.012, 0, .0, .092, .118)], 'mail', 16, reps=2, capt=False, capb=False)
        if mail:      # a riveted cap with a bar over the nose
            H([(.185, 0, -.013, .114, .137), (.235, 0, -.016, .108, .13), (.29, 0, -.02, .08, .098), (.335, 0, -.022, .038, .046), (.36, 0, -.022, .006, .008)], 'steel', 18, capb=False); H([(.18, 0, -.013, .12, .143), (.21, 0, -.013, .119, .142)], 'bright', 18, capt=False, capb=False)
            S(h, [[(x * s, y * s, z * s) for x in (-w, 0, w)] for y, w, z in ((.21, .012, .131), (.15, .012, .142), (.105, .016, .15))], 'bright', closed=False, both=True)
            for a in (0, 90, 180, 270): t = math.radians(a + 90); S(h, [[(s * (c * rx + dx), y * s, s * (-.018 + d * rz + dz)) for dx, dz in ((.009 * math.sin(t), -.009 * math.cos(t)), (-.009 * math.sin(t), .009 * math.cos(t)))] for y, rx, rz, c, d in [(y, rx, rz, math.cos(t), math.sin(t)) for y, rx, rz in ((.2, .118, .142), (.24, .111, .134), (.293, .083, .101), (.34, .038, .046))]], 'bright', closed=False)
        else:         # a deep war hat drawn down over the brow, its face plate lifted
            H([(.13, 0, -.06, .118, .125), (.2, 0, -.022, .12, .142), (.26, 0, -.022, .11, .134), (.32, 0, -.03, .078, .098), (.35, 0, -.036, .03, .04), (.358, 0, -.038, .004, .006)], 'bright', 20, capb=False); H([(-.03, 0, -.03, .115, .12), (.07, 0, -.022, .114, .128), (.17, 0, -.02, .12, .14)], 'bright', 16, a0=150, a1=390, closed=False, both=True)
            V = np.asarray(rings([(.0, 0, 0, .124, .146), (.05, 0, 0, .13, .17), (.1, 0, 0, .124, .158), (.13, 0, 0, .118, .14)], 13, 2.0, None, 0, 0, 180)); V[..., 2] += .03 * np.exp(-(V[..., 0] / .03) ** 2); a = math.radians(-62); y, z = V[..., 1].copy(), V[..., 2].copy(); V[..., 1] = .19 + y * math.cos(a) - z * math.sin(a) - .0; V[..., 2] = -.02 + y * math.sin(a) + z * math.cos(a)
            S(h, V * s, 'steel', closed=False, both=True)
            for x in (-1, 1): S(h, along(rings([(0, 0, 0, .018, .018), (.012, 0, 0, .014, .014)], 8), 'x') * [x, 1, 1] + np.array([x * .122, .2, -.02]) * s, 'steel')
    N.update(body=b, head=h)
    for n_, sx in (('l', 1), ('r', -1)):
        L = lambda rs: [(y, cx * sx, cz, rx, rz) for y, cx, cz, rx, rz in rs]; a, f, l, k = new(), new(), new(), new(); f2 = (lambda t: .025) if kind == 'padded' else None
        if not plate_:
            q = 1.0 if mail else 1.04; S(a, rings(L([(-.31, 0, 0, .064 * q, .067 * q), (-.2, .002, .002, .078 * q, .082 * q), (-.11, .01, 0, .094 * q, .1 * q), (-.0, .004, 0, .09 * q, .1 * q), (.05, -.012, 0, .072, .086), (.078, -.04, 0, .026, .04)]), 14, 2, f2), M, reps=2)
            if mail: S(f, rings(L([(-.11, 0, .002, .071, .074), (-.05, 0, 0, .069, .072), (.03, 0, 0, .052, .058)]), 12), M, reps=2)
            S(f, rings(L([(-.225, 0, .004, .047, .05), (-.12, 0, .002, .058, .061), (-.03, 0, 0, .066, .07), (.03, 0, 0, .05, .055)]) if not mail else L([(-.235, 0, .004, .047, .05), (-.16, 0, .003, .053, .056), (-.09, 0, .002, .06, .063)]), 12, 2, f2), M if not mail else 'leather2')
            S(l, rings(L([(-.36, 0, .004, .076, .082), (-.2, 0, .004, .088, .094), (-.02, -.004, 0, .096, .106)]), 12, 2, f2), M if not mail else 'mail')
            if mail: S(k, rings(L([(-.3, 0, -.008, .066, .073), (-.24, 0, -.01, .073, .079), (-.12, 0, -.006, .091, .098), (.05, 0, 0, .07, .076)]), 12), 'mail', reps=2); S(k, rings(L([(-.05, 0, .022, .06, .068), (.0, 0, .03, .07, .072), (.05, 0, .02, .058, .06)]), 10), 'steel')
        else:
            S(a, rings(L([(-.3, 0, 0, .06, .063), (-.1, 0, 0, .072, .078), (0, 0, 0, .072, .08)]), 10), 'mail'); S(a, rings(L([(-.255, 0, .0, .064, .068), (-.18, .002, .0, .073, .078), (-.1, .004, 0, .076, .083)]), 12), 'bright')
            for i in range(4): y = -.13 + i * .047; g = 1 - i * .0; S(a, rings(L([(y, .014 - i * .004, 0, .106 - i * .006, .116 - i * .006), (y + .04, .008 - i * .006, 0, .1 - i * .008, .109 - i * .008), (y + .058, .0 - i * .008, 0, .088 - i * .01, .096 - i * .01)]), 14), 'bright' if i % 2 else 'steel', capb=False, both=i == 0, inner='shade')
            S(a, rings(L([(.055, -.012, 0, .078, .09), (.085, -.022, 0, .056, .068), (.1, -.03, 0, .02, .026)]), 14), 'bright', capb=False)
            S(f, rings(L([(-.045, 0, -.004, .06, .068), (-.01, 0, -.012, .072, .082), (.03, 0, -.01, .06, .07), (.05, 0, -.004, .03, .036)]), 12), 'bright'); S(f, along(rings([(0, 0, 0, .05, .045), (.012, 0, 0, .03, .028)], 10), 'x') * [sx, 1, 1] + np.array([sx * .066, 0, 0]), 'steel')
            S(f, rings(L([(-.215, 0, .004, .047, .05), (-.16, 0, .003, .054, .057), (-.07, 0, .001, .062, .066)]), 12), 'bright'); S(f, rings(L([(-.265, 0, .004, .044, .048), (-.235, 0, .004, .049, .054), (-.175, 0, .004, .068, .074)]), 12), 'steel', capt=False, both=True, inner='shade')
            S(f, rings(L([(-.35, .004, .012, .028, .05), (-.3, .003, .01, .037, .053), (-.255, .002, .006, .038, .047)]), 10, 2.6), 'bright'); S(f, rings(L([(-.412, -.036, .012, .016, .036), (-.385, -.02, .013, .024, .044), (-.345, -.002, .013, .027, .049)]), 10, 3), 'steel')
            S(l, rings(L([(-.35, 0, .006, .072, .078), (-.2, 0, .006, .086, .094), (-.04, -.002, .002, .096, .108)]), 14), 'bright')
            S(k, rings(L([(-.055, 0, .018, .068, .076), (-.02, 0, .03, .076, .082), (.02, 0, .034, .076, .082), (.06, 0, .018, .07, .072)]), 12), 'steel', both=True, inner='shade'); S(k, along(rings([(0, 0, 0, .05, .055), (.012, 0, 0, .03, .035)], 10), 'x') * [sx, 1, 1] + np.array([sx * .074, 0, .0]), 'bright')
            S(k, keel([(-.385, 0, -.008, .066, .075), (-.33, 0, -.01, .067, .076), (-.24, 0, -.01, .073, .081), (-.17, 0, -.008, .08, .088), (-.12, 0, -.006, .092, .099), (-.05, 0, -.002, .092, .098)], 14, 2, .01), 'bright')
            ft = []
            for i, (z, hw, hh) in enumerate(((-.03, .058, .098), (.03, .062, .09), (.08, .064, .068), (.13, .063, .052), (.172, .05, .04), (.205, .016, .022))): ft.append([(sx * .008 * (z > .03) + hw * math.copysign(abs(math.cos(u)) ** .7, math.cos(u)), -.428 + hh * max(0, math.sin(u)) ** .8, z) for u in np.linspace(-.1, math.pi + .1, 9)])
            S(k, ft, 'steel')
        N.update({'arm_' + n_: a, 'forearm_' + n_: f, 'leg_' + n_: l, 'shin_' + n_: k})
    return people.stout(skeleton(**N), people.TRUNK, people.LIMB)
ARMS = ['spear', 'sword', 'maul', 'axe', 'pick', 'hammer', 'saw', 'bow', 'bow_drawn', 'longbow', 'longbow_drawn']; SUITS = ['padded', 'mail', 'plate']
def paint(T, TS):
    """Two more painted tiles: quilted cloth and bright plate."""
    from PIL import Image, ImageFilter
    rng = np.random.default_rng(9); Y, X = np.mgrid[0:TS, 0:TS] / TS
    def noise(n, blur): a = np.asarray(Image.fromarray((rng.random((n, n)) * 255).astype('u1')).resize((TS, TS), Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur))).astype('f4'); return (a - a.mean()) / (a.std() + 1e-6)
    im = lambda a: Image.fromarray(np.clip(a, 0, 255).astype('u1')); d = np.minimum(np.abs(((X * 9 + Y * 9) % 1) - .5), np.abs(((X * 9 - Y * 9) % 1) - .5)); seam = np.exp(-(d / .06) ** 2); puff = np.minimum(d / .5, 1)
    T['quilt'] = im((np.array([112, 90, 62]) * (.74 + .5 * puff - .42 * seam + .0)[..., None]) * (1.08 - .25 * Y)[..., None] + 5 * noise(7, 8)[..., None] + 3 * noise(70, 1)[..., None])
    st = 98 + 22 * np.sin(Y * 6.2 + .5) + 9 * noise(5, 14) + 5 * np.asarray(Image.fromarray((rng.random((TS, 8)) * 255).astype('u1')).resize((TS, TS), Image.BICUBIC)).astype('f4') / 60 + 5 * noise(60, 1)
    T['bright'] = im(st[..., None] * np.array([.94, .97, 1.02]) - np.maximum(noise(18, 3) - 1.4, 0)[..., None] * np.array([18, 34, 46]) + 26 * (np.exp(-((Y - .05) / .03) ** 2) + np.exp(-((Y - .95) / .03) ** 2))[..., None])
    return T
