"""How grown people move (figures_v4 on). A movement is written as where the hips, feet and hands go; the joints are worked out
from that, so feet stay on the ground and both hands stay on a two-handed shaft. 33 moments are baked for each, which is what
the game stores, so what is written here is what is seen.  +Z is forward, +X is the figure's own left. Turns are degrees, YXZ."""
import math
import numpy as np
from scipy.interpolate import PchipInterpolator, CubicSpline
HIPY, KN, SH, SOLE = .85, .42, .43, .432
from people import TRUNK
SHO = (.212 * TRUNK, 1.415, -.005); UP, FORE = .29, .33
V = lambda *a: np.array(a, float)
def eul(e):
    x, y, z = np.radians(e); cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    return np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]]) @ np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
def uneul(R):
    x = math.asin(np.clip(-R[1, 2], -1, 1)); return np.degrees([x, math.atan2(R[0, 2], R[2, 2]), math.atan2(R[1, 0], R[1, 1])])
def unit(v): return v / max(np.linalg.norm(v), 1e-9)

def leg(Rb, joint, foot):
    """Thigh and shin so that the sole's middle comes to foot (world)."""
    p = Rb.T @ (foot - joint); d = min(np.linalg.norm(p), KN + SH - .002); p = unit(p) * d
    k = math.pi - math.acos(np.clip((KN ** 2 + SH ** 2 - d * d) / (2 * KN * SH), -1, 1)); vy, vz = -KN - SH * math.cos(k), -SH * math.sin(k)
    b = math.asin(np.clip(-p[0] / vy, -1, 1)) * 1; y1 = math.cos(b) * vy
    a = math.atan2(p[2], p[1]) - math.atan2(vz, y1); a = (a + math.pi) % (2 * math.pi) - math.pi
    return [math.degrees(a), 0, math.degrees(b)], [math.degrees(k), 0, 0]
def sole_low(Rb, joint, l, s):
    R1 = Rb @ eul(l); K = joint + R1 @ V(0, -KN, 0); R2 = R1 @ eul(s)
    return min((K + R2 @ V(0, -SOLE, z))[1] for z in (-.085, .0, .17))
def arm(Rb, joint, hand, pole, axis=None, want=None, free=70):
    """Upper arm and forearm so that the palm comes to hand (world). pole: which way the elbow points. axis 'z' or 'x' of the forearm is turned toward want."""
    d = hand - joint; L = np.clip(np.linalg.norm(d), .12, UP + FORE - .004); u = unit(d); hand = joint + u * L
    m = (UP ** 2 - FORE ** 2 + L * L) / (2 * L); h = math.sqrt(max(UP ** 2 - m * m, 0)); q = unit(pole - u * (pole @ u)); w = np.cross(u, q); best = None
    for s in (np.radians(np.linspace(-free, free, 57)) if axis == 'z' and free else [0.0]):
        e = joint + u * m + (q * math.cos(s) + w * math.sin(s)) * h; f = unit(hand - e); c = (4 * (f @ want) ** 2 if axis == 'z' else 0) + .5 * s * s
        if best is None or c < best[0]: best = (c, e, f)
    _, e, f = best; Y = -unit(e - joint); Z = f - Y * (f @ Y); Z = unit(Z) if np.linalg.norm(Z) > 1e-3 else unit(np.cross(V(1, 0, 0), Y)); X = np.cross(Y, Z)
    A = np.stack([X, Y, Z], 1); Yf = -f; Xf = X; Zf = np.cross(Xf, Yf)
    if axis:
        t = want - Yf * (want @ Yf); t = unit(t)
        if axis == 'z': Zf = t; Xf = np.cross(Yf, Zf)
        else: Xf = t; Zf = np.cross(Xf, Yf)
    F = np.stack([Xf, Yf, Zf], 1); return uneul(Rb.T @ A), uneul(A.T @ F), hand, F

REST = dict(hip=(0, .8485, 0), lean=(1, 0, 0), look=(3, 0, 0), fl=(.105, 0, .02), fr=(-.105, 0, -.02),
            arm_l=(4, 0, 6), arm_r=(4, 0, -6), forearm_l=(-20, 0, -4), forearm_r=(-20, 0, 4), pl=(.5, -.6, -.8), pr=(-.5, -.6, -.8))
HANG_L, HANG_R = (.062 + .212 * TRUNK, .81, .06), (-.062 - .212 * TRUNK, .81, .06)      # where the hands hang

def bake(length, loop, note, keys, n=33, legs=None, flight=None, tool='z', left=None, soft=False):
    """keys: [(t from 0 to 1, {channel: value})]. A channel left out of a key is carried smoothly past it. left: how far along the right hand's
    shaft the left hand holds. legs(u): turns of thighs and shins, instead of where the feet go; the hips then ride at what the lower foot allows."""
    U = np.linspace(0, 1, n); ch = {}
    for t, k in keys:
        for c, v in k.items(): ch.setdefault(c, []).append((t, np.array(v, float)))
    def curve(c, pts):
        t = np.array([p[0] for p in pts]); v = np.array([p[1] for p in pts])
        if len(t) == 1: return np.repeat(v, n, 0)
        if loop:
            if t[-1] < 1: t = np.append(t, t[0] + 1); v = np.vstack([v, v[:1]])
            if soft: return CubicSpline(t, v, bc_type='periodic')(np.where(U < t[0], U + 1, U))
            t = np.concatenate([t[:-1] - 1, t, t[1:] + 1]); v = np.vstack([v[:-1], v, v[1:]])
            return PchipInterpolator(t, v)(U)
        return PchipInterpolator(t, v, extrapolate=False)(np.clip(U, t[0], t[-1]))
    C = {c: curve(c, p) for c, p in ch.items()}; G = lambda c, i: C[c][i] if c in C else np.array(REST[c], float); out = []
    for i, u in enumerate(U):
        Rb = eul(G('lean', i)); hip = G('hip', i).copy(); o = {}
        J = lambda sx: hip + Rb @ V(sx * .092 * TRUNK, 0, 0)
        if legs:
            o.update(legs(u)); low = min(sole_low(Rb, J(1), o['leg_l'], o['shin_l']), sole_low(Rb, J(-1), o['leg_r'], o['shin_r'])); hip[1] += (flight(u) if flight else 0) - low
        else:
            for sd, sx in (('l', 1), ('r', -1)):
                f = G('f' + sd, i).copy(); aim = f.copy()
                for _ in range(4): l, s = leg(Rb, J(sx), aim); aim[1] += f[1] - sole_low(Rb, J(sx), l, s)
                o['leg_' + sd], o['shin_' + sd] = l, s
        pos = hip - Rb @ V(0, HIPY, 0); o['root'] = dict(pos=list(pos)); o['body'] = G('lean', i); o['head'] = uneul(Rb.T @ eul(G('look', i)))
        at = lambda sx: pos + Rb @ V(sx * SHO[0], SHO[1], SHO[2]); grip = None
        for sd, sx in (('r', -1), ('l', 1)):
            h, w, x = 'h' + sd, 'd' + sd, 'x' + sd
            if sd == 'l' and left is not None and grip: T = grip[0] + grip[1][:, 2] * (left if np.isscalar(left) else np.interp(u, left[0], left[1]))
            elif h in C: T = G(h, i)
            else: o['arm_' + sd], o['forearm_' + sd] = G('arm_' + sd, i), G('forearm_' + sd, i); continue
            ax, want = ('z', G(w, i)) if w in C else ('x', G(x, i)) if x in C else (None, None)
            a, f, T, F = arm(Rb, at(sx), T, G('p' + sd, i), ax, unit(want) if want is not None else None); o['arm_' + sd], o['forearm_' + sd] = a, f
            if sd == 'r': grip = (T, F)
        out.append(o)
    if loop: out = out[:-1]
    return pack(length, loop, note, out)
def pack(length, loop, note, out):
    r = lambda v: [round(float(x), 2 if True else 3) for x in v]
    return dict(length=length, loop=loop, note=note, poses=[{k: ({q: [round(float(x), 3) for x in w] for q, w in v.items()} if k == 'root' else r(v)) for k, v in o.items()} for o in out])
def smooth(c, n=33):
    """An older movement, written as joint turns: the same poses run through with a curve that does not halt at every one of them."""
    ks = c['keys']; t = np.array([k['t'] for k in ks]) / c['length']; U = np.linspace(0, 1, n); names = sorted({k for q in ks for k in q if k != 't'}); poses = [dict() for _ in U]
    def run(v):
        if c['loop']: return CubicSpline(t, np.vstack([v[:-1], v[:1]]), bc_type='periodic')(U) if len(t) > 3 else PchipInterpolator(np.concatenate([t[:-1] - 1, t, t[1:] + 1]), np.vstack([v[:-1], v[:-1], v, v[1:]][1:]))(U)
        return PchipInterpolator(t, v)(U)
    for nm in names:
        if nm == 'root':
            for q in ('rot', 'pos'):
                a = run(np.array([k.get('root', {}).get(q, [0, 0, 0]) for k in ks], float))
                for i in range(n): poses[i].setdefault('root', {})[q] = a[i]
        else:
            a = run(np.array([k.get(nm, [0, 0, 0]) for k in ks], float))
            for i in range(n): poses[i][nm] = a[i]
    return pack(c['length'], c['loop'], c.get('note', ''), poses[:-1] if c['loop'] else poses)

def per(t, v): return CubicSpline(np.append(t, 1.0), np.append(v, v[0]), bc_type='periodic')
def gait(fwd, back, knee, load=16, drop=0):
    """Thigh and shin through one stride, from the heel's coming down."""
    th = per([0, .1, .25, .4, .5, .6, .72, .86, .95], [fwd, fwd * .82, fwd * .25, -back * .55, -back * .95, -back * .72, fwd * .3, fwd * .98, fwd * 1.05])
    kn = per([0, .13, .28, .4, .5, .6, .7, .8, .92], [5 + drop, load + drop, 9 + drop, 8 + drop, 22 + drop, knee * .8, knee, knee * .66, 8 + drop])
    def f(u):
        o = {}
        for sd, s, z in (('l', 0, 2), ('r', .5, -2)): o['leg_' + sd] = [-float(th((u + s) % 1)), 0, z]; o['shin_' + sd] = [max(2, float(kn((u + s) % 1))), 0, 0]
        return o
    return f
def stride(lean, yaw, roll, look=(3, 0, 0), sway=.018, fore=0):
    # the body turns against the legs, leans over the foot that bears it and nods a little at each step
    return [(i / 16, dict(lean=(lean + 1.4 * math.cos(4 * math.pi * (i / 16 - .08)), yaw * math.cos(2 * math.pi * i / 16), roll * math.sin(2 * math.pi * i / 16)),
                          hip=(sway * math.sin(2 * math.pi * i / 16), .85, fore), look=(look[0], look[1] + yaw * .25 * math.cos(2 * math.pi * i / 16), look[2]))) for i in range(16)]
def swing(keys, amp, bend, more, out=7, mid=4, lag=.03):
    for t, k in keys:
        c = math.cos(2 * math.pi * (t - lag)); d = math.cos(2 * math.pi * (t - lag - .06))
        k['arm_l'] = (mid + amp * c, 0, out); k['arm_r'] = (mid - amp * c, 0, -out); k['forearm_l'] = (-bend + more * d, 0, -8); k['forearm_r'] = (-bend - more * d, 0, 8)
    return keys

def clips():
    Z = {}; L = lambda nm, ln, note, keys, **k: Z.__setitem__(nm, bake(ln, True, note, keys, **k)); O = lambda nm, ln, note, keys, **k: Z.__setitem__(nm, bake(ln, False, note, keys, **k))
    ev = lambda *ks: [(i / len(ks), k) for i, k in enumerate(ks)]
    # ---- standing and going ----
    idle = lambda x, r, y, h: dict(hip=(x, .8485, -.01), lean=(1.5 + r, y * .3, -x * 40), look=(3 + h, y, 0), fl=(.125, 0, .05), fr=(-.1, 0, -.03))
    L('idle', 6.0, 'standing at ease: the weight goes from one leg to the other and the eyes wander', [
        (0, dict(idle(-.03, 0, 0, 0), arm_l=(2, 0, 8), arm_r=(5, 0, -7), forearm_l=(-24, 0, -10), forearm_r=(-18, 0, 8))), (.2, dict(idle(-.032, 1.2, 14, 1), arm_l=(0, 0, 9), arm_r=(3, 0, -8), forearm_l=(-27, 0, -10), forearm_r=(-20, 0, 8))),
        (.42, dict(idle(-.02, 0, 12, 0), arm_l=(3, 0, 8), arm_r=(4, 0, -7), forearm_l=(-22, 0, -10), forearm_r=(-18, 0, 8))), (.58, dict(idle(.022, .8, -4, 2), arm_l=(5, 0, 7), arm_r=(1, 0, -9), forearm_l=(-20, 0, -8), forearm_r=(-24, 0, 10))),
        (.8, dict(idle(.024, 0, -15, 0), arm_l=(4, 0, 7), arm_r=(2, 0, -8), forearm_l=(-21, 0, -8), forearm_r=(-22, 0, 10)))])
    L('walk', 1.0, 'one stride of 1.9 m: heel down, over the foot, off the toe', swing(stride(4.5, 5, 1.8), 25, 30, 10), legs=gait(31, 29, 62))
    L('run', .6, 'one stride of 2.9 m, both feet off the ground between', swing(stride(13, 8, 2.5, (0, 0, 0)), 44, 84, 14, 9, 6), legs=gait(47, 34, 104, 34, 6), flight=lambda u: .075 * max(0, math.sin(4 * math.pi * (u - .42))) ** 1)
    ks = stride(17, 3, 2.5, (4, 0, 0), .025)
    for t, k in ks: k.update(hl=(.12, 1.35, .3), hr=(-.12, 1.35, .3), pl=(.4, -1, 0), pr=(-.4, -1, 0))
    L('carry', 1.2, 'walking bent under a load on the back, hands at the straps', ks, legs=gait(28, 12, 50, 24, 10))
    lg = gait(20, 16, 40, 20, 8); rg = gait(13, 21, 26, 14, 14)
    ks = stride(17, 3, 0, (12, 0, 0), .0)
    for t, k in ks: s = math.sin(2 * math.pi * t); k.update(lean=(17 + 3 * math.cos(2 * math.pi * (t - .6)), 4, -5 + 4 * s), hip=(.02 + .02 * s, .85, 0), hl=(-.04, 1.08, .26), pl=(1, -.3, .2), arm_r=(6 - 9 * math.cos(2 * math.pi * t), 0, -8), forearm_r=(-24, 0, 6))
    L('walk_wounded', 1.6, 'slow limp: stooped, left hand clutching the side, the right leg hardly bearing', ks, legs=lambda u: dict({k: v for k, v in lg(u).items() if k.endswith('_l')}, **{k: v for k, v in rg(u).items() if k.endswith('_r')}))
    L('idle_wounded', 3.0, 'standing hurt: stooped and swaying, left hand at the side', ev(*[dict(hip=(.03, .8, -.03), lean=(18 + b, 4, -4 - b * .5), look=(16 + b, 0, -4), fl=(.12, 0, .05), fr=(-.12, 0, -.06), hl=(-.02, 1.07, .26), pl=(1, -.3, .2), arm_r=(10, 0, -9), forearm_r=(-22, 0, 6)) for b in (0, 4)]))
    def crept(t, sx):
        u = (t + (0 if sx > 0 else .5)) % 1
        return (sx * .13, 0, .24 - .48 * u / .56) if u < .56 else (sx * .13, .13 * math.sin(math.pi * (u - .56) / .44), -.24 + .48 * (.5 - .5 * math.cos(math.pi * (u - .56) / .44)))
    L('creep', 1.4, 'going low and slow, one stride of 0.9 m: knees bent, back bent, hands ready', [(t, dict(hip=(.025 * math.sin(2 * math.pi * t), .6 + .012 * math.cos(4 * math.pi * t), -.08), lean=(33, 5 * math.cos(2 * math.pi * t), 0), look=(0, 0, 0), fl=crept(t, 1), fr=crept(t, -1),
        hl=(.2, .88 + .02 * math.sin(2 * math.pi * t), .42 - .05 * math.cos(2 * math.pi * t)), hr=(-.22, .86 - .02 * math.sin(2 * math.pi * t), .38 + .05 * math.cos(2 * math.pi * t)), dr=(.1, .1, 1), pl=(1, -.6, -.6), pr=(-1, -.6, -.6))) for t in np.arange(16) / 16])
    L('bound', 5.0, 'standing with the wrists tied behind the back, head down, shifting on the feet', ev(*[dict(hip=(x, .8485, .01), lean=(9 + b, 0, -x * 50), look=(20 + b * 2, y, 0), fl=(.09, 0, .03), fr=(-.09, 0, -.01), hl=(.035, .9, -.2), hr=(-.035, .88, -.21), pl=(1, .1, -.5), pr=(-1, .1, -.5)) for x, b, y in ((.02, 0, 8), (.022, 2, -6), (-.02, 0, -10), (-.022, 2, 4))]))
    # ---- fighting ----
    READY = dict(hip=(0, .8485, 0), lean=(1, 0, 0), look=(3, 0, 0), fl=(.105, 0, .02), fr=(-.105, 0, -.02))
    sh = dict(hl=(.09, 1.13, .36), pl=(1, -.35, .1), xl=(.25, .05, 1)); hang = dict(hr=HANG_R, dr=(.05, .3, 1), pr=(-.3, -.3, -1)); hl0 = dict(hl=HANG_L, xl=(1, 0, .2), pl=(.3, -.3, -1))
    O('attack', .7, 'a cut from over the right shoulder across the body, left arm kept before it; it lands at 0.4 of the length', [
        (0, dict(READY, **hang, **hl0)), (.22, dict(hip=(-.05, .8, -.07), lean=(-4, -30, 0), look=(2, 0, 0), fl=(.12, .03, .06), fr=(-.15, 0, -.2), hr=(-.34, 1.62, -.16), dr=(-.25, .75, -.65), pr=(-1, .1, -.3), **dict(sh, hl=(.14, 1.2, .34)))),
        (.4, dict(hip=(.03, .745, .15), lean=(15, 16, 0), look=(5, 0, 0), fl=(.14, 0, .4), fr=(-.15, 0, -.2), hr=(-.02, 1.24, .6), dr=(.3, .05, 1), pr=(-.8, -.6, 0), **dict(sh, hl=(.24, 1.1, .28)))),
        (.54, dict(hip=(.04, .74, .16), lean=(17, 32, 0), look=(6, 0, 0), fl=(.14, 0, .4), fr=(-.15, 0, -.19), hr=(.27, .98, .42), dr=(1, -.35, .35), pr=(-.6, -.6, .4), **dict(sh, hl=(.33, 1.08, .14)))),
        (1, dict(READY, **hang, **hl0))])
    O('thrust', .7, 'a level thrust with both hands on the shaft and a long step; the point is home at half the length', [
        (0, dict(READY, **hang)), (.27, dict(hip=(-.04, .77, -.13), lean=(1, -38, 0), look=(3, 0, 0), fl=(.12, .02, .1), fr=(-.15, 0, -.27), hr=(-.3, 1.03, -.22), dr=(.18, .03, 1), pr=(-.7, .1, -.8))),
        (.5, dict(hip=(.02, .69, .27), lean=(15, 2, 0), look=(4, 0, 0), fl=(.13, 0, .58), fr=(-.15, 0, -.25), hr=(-.13, 1.13, .5), dr=(.05, .0, 1), pr=(-.8, -.4, -.4))),
        (.62, dict(hip=(.02, .69, .26), lean=(14, 0, 0), look=(4, 0, 0), fl=(.13, 0, .58), fr=(-.15, 0, -.25), hr=(-.14, 1.12, .46), dr=(.05, .0, 1), pr=(-.8, -.4, -.4))), (1, dict(READY, **hang))], left=([0, .16, .3, .5, .62, .9, 1], [.1, .42, .5, .3, .3, .3, .1]))
    L('guard', 2.0, 'side on behind the shield, knees bent, the weapon held ready beside it', ev(*[dict(hip=(0, .775 + a, -.02), lean=(8 + b, -24, 0), look=(3, 0, 0), fl=(.13, 0, .2), fr=(-.16, 0, -.2), **dict(sh, hl=(.02, 1.17 + a, .42)), hr=(-.29, 1.12 + a, .08), dr=(.12, .32, 1), pr=(-.8, -.3, -.8)) for a, b in ((0, 0), (.012, 1.5))]))
    O('hit', .5, 'struck from the front: jolts back and recovers, no net movement', [
        (0, dict(READY, arm_l=(4, 0, 6), arm_r=(4, 0, -6), forearm_l=(-20, 0, 0), forearm_r=(-20, 0, 0))), (.2, dict(hip=(-.03, .78, -.17), lean=(-13, 14, 4), look=(-20, 16, 0), fl=(.12, 0, .08), fr=(-.13, .03, -.2), arm_l=(-28, 0, 34), arm_r=(-14, 0, -30), forearm_l=(-55, 0, 0), forearm_r=(-46, 0, 0))),
        (.45, dict(hip=(-.02, .76, -.17), lean=(10, 8, 3), look=(10, 6, 0), fl=(.12, 0, .06), fr=(-.13, 0, -.28), arm_l=(-22, 0, 16), arm_r=(-6, 0, -14), forearm_l=(-60, 0, 0), forearm_r=(-34, 0, 0))), (1, dict(READY, arm_l=(4, 0, 6), arm_r=(4, 0, -6), forearm_l=(-20, 0, 0), forearm_r=(-20, 0, 0)))])
    bow = dict(xl=None); D = dict(dl=(.12, 1, .05), pl=(1, -.5, 0))
    O('draw_bow', 1.0, 'side on: raises a bow, draws to the cheek and looses at 0.6 of the length', [
        (0, dict(READY, hl=HANG_L, dl=(0, .3, 1), pl=(.3, -.3, -1), hr=HANG_R, pr=(-.3, -.3, -1))), (.2, dict(hip=(0, .82, .0), lean=(0, -58, 0), look=(2, 0, 0), fl=(.09, 0, .16), fr=(-.1, 0, -.18), hl=(.04, 1.36, .74), hr=(.0, 1.33, .6), pr=(-1, .1, -.3), **D)),
        (.54, dict(hip=(0, .815, -.02), lean=(-2, -72, 0), look=(0, 0, 0), fl=(.09, 0, .18), fr=(-.1, 0, -.2), hl=(.03, 1.44, .84), hr=(-.09, 1.47, .1), pr=(-.7, .35, -1), **D)), (.6, dict(hip=(0, .815, -.02), lean=(-2, -72, 0), look=(0, 0, 0), fl=(.09, 0, .18), fr=(-.1, 0, -.2), hl=(.03, 1.44, .84), hr=(-.09, 1.47, .08), pr=(-.7, .35, -1), **D)),
        (.67, dict(hip=(0, .815, -.03), lean=(-2, -76, 0), look=(0, 0, 0), hl=(.05, 1.42, .82), hr=(-.17, 1.47, -.1), pr=(-.7, .35, -1), **D)), (.82, dict(hip=(0, .82, -.01), lean=(0, -50, 0), look=(2, 0, 0), fl=(.09, 0, .16), fr=(-.1, 0, -.18), hl=(.14, 1.2, .62), hr=(-.26, 1.1, .1), dl=(.1, .8, .5), pl=(1, -.5, 0), pr=(-.6, -.2, -1))),
        (1, dict(READY, hl=HANG_L, dl=(0, .3, 1), pl=(.3, -.3, -1), hr=HANG_R, pr=(-.3, -.3, -1)))])
    # ---- work with a tool ----
    LOW = dict(hip=(0, .838, -.03), lean=(9, 0, 0), look=(12, 0, 0), fl=(.13, 0, .13), fr=(-.15, 0, -.14), hr=(-.13, 1.0, .36), dr=(.12, .3, 1), pr=(-.8, -.5, -.4))
    O('chop', .9, 'both hands on the shaft, from over the right shoulder down before the body; the hit is at 5/8', [
        (0, LOW), (.4, dict(hip=(-.03, .835, -.05), lean=(-7, -20, 0), look=(4, 0, 0), fl=(.13, 0, .13), fr=(-.15, 0, -.14), hr=(-.24, 1.74, -.02), dr=(-.25, .35, -.9), pr=(-1, .4, .1))), (.53, dict(hip=(-.01, .8, -.02), lean=(6, -4, 0), look=(8, 0, 0), hr=(-.12, 1.68, .42), dr=(0, 1, .25), pr=(-1, 0, 0))),
        (.625, dict(hip=(.0, .74, -.09), lean=(27, 6, 0), look=(20, 0, 0), fl=(.13, 0, .13), fr=(-.15, 0, -.14), hr=(-.05, .98, .56), dr=(.05, -.12, 1), pr=(-.8, -.4, 0))), (.74, dict(hip=(.0, .745, -.09), lean=(26, 6, 0), look=(20, 0, 0), hr=(-.05, .99, .55), dr=(.05, -.08, 1), pr=(-.8, -.4, 0))), (1, LOW)], left=([0, .4, .625, .74, 1], [-.3, -.16, -.34, -.34, -.3]))
    O('mine', .9, 'both hands on the shaft, straight overhead and down before the feet; the hit is at 5/8', [
        (0, LOW), (.4, dict(hip=(0, .84, -.03), lean=(-9, -6, 0), look=(4, 0, 0), fl=(.14, 0, .13), fr=(-.15, 0, -.14), hr=(-.12, 1.86, .06), dr=(0, .3, -1), pr=(-1, .3, .3))), (.53, dict(hip=(0, .78, -.05), lean=(10, 0, 0), look=(12, 0, 0), hr=(-.08, 1.6, .5), dr=(0, .9, .6), pr=(-1, 0, 0))),
        (.625, dict(hip=(0, .69, -.16), lean=(38, 2, 0), look=(30, 0, 0), fl=(.14, 0, .13), fr=(-.15, 0, -.14), hr=(-.05, .74, .55), dr=(0, -.35, 1), pr=(-.8, -.3, 0))), (.76, dict(hip=(0, .7, -.15), lean=(36, 2, 0), look=(30, 0, 0), hr=(-.05, .76, .54), dr=(0, -.3, 1), pr=(-.8, -.3, 0))), (1, LOW)], left=([0, .4, .625, .76, 1], [-.3, -.14, -.36, -.36, -.3]))
    B = lambda y, z, d, l: dict(hip=(-.01, .842, -.05), lean=(l, -6, 0), look=(24, 4, 0), fl=(.13, 0, .1), fr=(-.13, 0, -.1), hl=(.13, 1.0, .42), pl=(1, -.5, -.3), hr=(-.17, y, z), dr=d, pr=(-1, -.3, -.4))
    up, dn = B(1.44, .2, (.1, 1, -.2), 9), B(1.08, .4, (.15, -.05, 1), 17)
    L('hammer', .8, 'short strokes at bench height, the left hand holding the work; strikes at 3/8 and 7/8', [(.08, dict(up)), (.25, dict(up, hr=(-.18, 1.5, .16))), (.375, dn), (.43, dict(dn, hr=(-.17, 1.1, .4))), (.58, dict(up)), (.75, dict(up, hr=(-.18, 1.5, .16))), (.875, dn), (.93, dict(dn, hr=(-.17, 1.1, .4)))])
    L('saw', 1.0, 'push and pull at a sawhorse, the left hand holding the wood', [(t, dict(hip=(0, .79, -.05 - .03 * math.cos(2 * math.pi * t)), lean=(25 - 5 * math.cos(2 * math.pi * t), -8 - 7 * math.cos(2 * math.pi * t), 0), look=(28, 0, 0), fl=(.14, 0, .2), fr=(-.14, 0, -.2), hl=(.14, .9, .46), pl=(1, -.2, -.4), hr=(-.14, .96 - .03 * math.cos(2 * math.pi * t), .42 - .15 * math.cos(2 * math.pi * t)), dr=(0, -.18, 1), pr=(-.6, .3, -1))) for t in np.arange(8) / 8])
    L('fork', 1.4, 'forking hay with both hands: dig low, toss up over the left side at 3/8', [
        (0, dict(hip=(0, .74, -.08), lean=(27, 4, 0), look=(24, 0, 0), fl=(.14, 0, .2), fr=(-.14, 0, -.18), hr=(-.24, .96, .08), dr=(.18, -.5, 1), pr=(-1, 0, -.8))), (.12, dict(hip=(0, .72, -.04), lean=(29, 6, 0), look=(26, 0, 0), hr=(-.2, .9, .2), dr=(.18, -.42, 1), pr=(-1, 0, -.8))),
        (.375, dict(hip=(.02, .83, -.03), lean=(-3, 16, 0), look=(-8, 10, 0), fl=(.14, 0, .2), fr=(-.14, 0, -.18), hr=(-.2, 1.04, .22), dr=(.25, .95, .7), pr=(-1, -.4, -.4))), (.5, dict(hip=(.02, .84, -.03), lean=(-4, 18, 0), look=(-10, 12, 0), hr=(-.2, 1.08, .22), dr=(.28, 1.05, .6), pr=(-1, -.4, -.4))), (.78, dict(hip=(0, .8, -.05), lean=(12, 6, 0), look=(10, 0, 0), hr=(-.24, 1.0, .1), dr=(.2, .1, 1), pr=(-1, 0, -.8)))], left=.42)
    kn = lambda d, s: dict(hip=(0, .842, -.09), lean=(20 + 9 * d, s * 3, 0), look=(30, 0, 0), fl=(.13, 0, .06), fr=(-.13, 0, -.08), hl=(.09, 1.02 - .06 * d, .4 + .1 * d), hr=(-.09, 1.02 - .06 * d, .4 + .1 * d), pl=(1, -.1, -.5), pr=(-1, -.1, -.5))
    L('knead', 1.0, 'both hands pressing and folding at table height, the shoulders behind them', ev(kn(0, 1), kn(.9, .4), kn(1, 0), kn(.3, -1)))
    hs = dict(READY, hr=HANG_R, pr=(-.4, -.4, -1), arm_l=(4, 0, 6), forearm_l=(-22, 0, 0)); ho = dict(hip=(0, .848, .03), lean=(9, 12, 0), look=(5, 0, 0), fl=(.11, 0, .08), fr=(-.11, 0, -.06), hr=(-.1, 1.17, .6), pr=(-.5, -1, -.2), arm_l=(8, 0, 8), forearm_l=(-30, 0, 0))
    O('serve', 1.2, 'hands something over with the right hand; held out from 3/8 to 5/8', [(0, hs), (.34, ho), (.66, dict(ho, look=(9, 0, 0))), (1, hs)])
    L('stir', 1.8, 'standing at a pot about 0.9 m high, right hand circling with the spoon', ev(*[dict(hip=(0, .845, -.06), lean=(19 + 1.5 * c, 3 * d, 0), look=(30, 0, 0), fl=(.12, 0, .1), fr=(-.13, 0, -.08), hr=(-.06 + .08 * d, 1.13, .44 + .08 * c), pr=(-1, .1, -.5), hl=(.17, .93, .16), pl=(1, 0, -.6)) for c, d in ((1, 0), (.7, .7), (0, 1), (-.7, .7), (-1, 0), (-.7, -.7), (0, -1), (.7, -.7))]))
    L('talk', 5.0, 'standing and talking, the hands helping; start two people half a loop apart', ev(
        dict(hip=(-.025, .8485, 0), lean=(2, 3, 1), look=(3, 6, 0), fl=(.13, 0, .06), fr=(-.1, 0, -.03), hr=(-.17, 1.12, .3), hl=(.2, .86, .1)), dict(hip=(-.025, .8485, .01), lean=(5, -5, 1), look=(7, 0, 0), hr=(-.3, 1.2, .36), hl=(.2, .88, .12)),
        dict(hip=(-.02, .8485, .01), lean=(4, -2, 1), look=(2, -3, 3), hr=(-.2, 1.1, .34), hl=(.16, 1.0, .28)), dict(hip=(.02, .8485, 0), lean=(1, 4, -1), look=(-3, -6, 4), hr=(-.24, 1.13, .3), hl=(.27, 1.15, .32)),
        dict(hip=(.024, .8485, 0), lean=(3, 2, -1), look=(6, 2, -3), hr=(-.23, .9, .14), hl=(.2, 1.05, .3)), dict(hip=(.0, .8485, 0), lean=(2, 0, 0), look=(4, 4, 0), hr=(-.22, .88, .12), hl=(.22, .86, .1))))
    # ---- seated: hips at 0.49 on a bench or stool, at 0.17 on the ground ----
    S = dict(hip=(0, .49, 0), fl=(.13, 0, .42), fr=(-.12, 0, .4)); G_ = dict(hip=(0, .17, -.05), fl=(.15, 0, .43), fr=(-.13, 0, .37))
    lapS = dict(hl=(.13, .645, .3), hr=(-.12, .645, .28), pl=(1, .1, -.6), pr=(-1, .1, -.6)); lapG = dict(hl=(.13, .55, .3), hr=(-.12, .55, .27), pl=(1, -.2, -.2), pr=(-1, -.2, -.2))
    for nm, base, lap, dy, wh in (('', S, lapS, 0, 'on a seat 0.45 m high'), ('_ground', G_, lapG, -.32, 'on the ground, knees up; root at ground level')):
        h = lambda x, y, z: (x, y + dy, z)
        L('sit' + nm, 6.0, 'sitting ' + wh + ', hands on the legs', ev(dict(base, **lap, lean=(8, 0, 0), look=(5, 0, 0)), dict(base, **lap, lean=(10, 3, 0), look=(8, 16, 0)), dict(base, **lap, lean=(8, 0, 0), look=(4, 6, 0)), dict(base, **lap, lean=(11, -3, 0), look=(7, -15, 0))))
        L('talk' + ('_ground' if nm else '_seated'), 5.0, 'talking, sitting ' + wh, ev(dict(base, **lap, lean=(9, 2, 0), look=(4, 12, 0)), dict(base, **dict(lap, hr=h(-.24, .95, .4)), lean=(12, 6, 0), look=(7, 10, 0)), dict(base, **dict(lap, hr=h(-.18, .9, .42), hl=h(.22, .94, .38)), lean=(8, 0, 0), look=(-2, 0, 4)), dict(base, **lap, lean=(8, -3, 0), look=(5, -12, 0))))
        bowl = h(.09, .85, .34) if not nm else (.09, .66, .34); dip = h(-.08, .9, .35) if not nm else (-.08, .71, .35); mouth = h(-.07, 1.055, .31); mp = dict(pl=(1, -.5, -.3), pr=(-1, -.35, -.1))
        L('eat' + nm, 3.2, 'eating ' + wh + ': bowl in the left hand, the right to the mouth about the middle', ev(dict(base, hl=bowl, hr=dip, **mp, lean=(14, 0, 0), look=(20, 0, 0)), dict(base, hl=bowl, hr=(dip[0], dip[1] - .03, dip[2] + .02), **mp, lean=(14, 0, 0), look=(20, 0, 0)), dict(base, hl=bowl, hr=mouth, **mp, lean=(13, 0, 0), look=(9, 0, 0)), dict(base, hl=bowl, hr=mouth, **mp, lean=(12, 0, 0), look=(6, 0, 0)), dict(base, hl=bowl, hr=dip, **mp, lean=(12, 0, 0), look=(8, 8, 0)), dict(base, hl=bowl, hr=dip, **mp, lean=(12, 0, 0), look=(8, -8, 0))))
        L('warm_hands' + ('' if nm else '_seated'), 5.0, 'sitting ' + wh + ', palms out to a fire', ev(*[dict(base, lean=(14 + b, 0, 0), look=(10, y, 0), hl=h(.13 - w, .92 + w, .46 + w) if not nm else (.12 - w, .6 + w, .47 + w), hr=h(-.13 + w, .92 - w, .47 - w) if not nm else (-.12 + w, .6 - w, .48 - w), pl=(1, -.6, -.2), pr=(-1, -.6, -.2)) for b, w, y in ((0, 0, 0), (3, .025, 8), (1, 0, 4), (3, -.025, -8))]))
    mug = dict(pl=(1, -.2, -.5), pr=(-1, -.2, 0), hl=lapS['hl'])
    L('drink', 4.0, 'drinking on a seat 0.45 m high, mug in the right hand, head back about the middle', ev(dict(S, **mug, hr=(-.14, .92, .36), lean=(6, 0, 0), look=(5, 8, 0)), dict(S, **mug, hr=(-.13, .93, .35), lean=(6, 0, 0), look=(5, 0, 0)), dict(S, **mug, hr=(-.06, 1.07, .29), lean=(4, 0, 0), look=(0, 0, 0)), dict(S, **mug, hr=(-.05, 1.12, .24), lean=(-3, 0, 0), look=(-24, 0, 0)), dict(S, **mug, hr=(-.06, 1.07, .29), lean=(3, 0, 0), look=(-2, 0, 0)), dict(S, **mug, hr=(-.14, .92, .36), lean=(6, 0, 0), look=(6, -10, 0))))
    # ---- down ----
    lie = dict(rot=[-90, 0, 0], pos=[0, .17, 0])
    Z['fall'] = smooth(dict(length=1.1, loop=False, note='the knees give, then flat on the back; hold the last key', keys=[
        dict(t=0, arm_l=[4, 0, 6], arm_r=[4, 0, -6], forearm_l=[-20, 0, 0], forearm_r=[-20, 0, 0], shin_l=[3, 0, 0], shin_r=[3, 0, 0]),
        dict(t=.22, root=dict(rot=[-8, 0, 0], pos=[0, -.1, .05]), body=[-6, 8, 0], head=[-20, 10, 0], arm_l=[-40, 0, 40], arm_r=[-30, 0, -36], forearm_l=[-50, 0, 0], forearm_r=[-50, 0, 0], leg_l=[-32, 0, 4], leg_r=[-24, 0, -4], shin_l=[58, 0, 0], shin_r=[50, 0, 0]),
        dict(t=.5, root=dict(rot=[-38, 0, 0], pos=[0, -.34, .12]), body=[4, 10, 0], head=[14, 8, 0], arm_l=[20, 0, 44], arm_r=[24, 0, -40], forearm_l=[-30, 0, 0], forearm_r=[-26, 0, 0], leg_l=[-62, 0, 8], leg_r=[-50, 0, -8], shin_l=[86, 0, 0], shin_r=[74, 0, 0]),
        dict(t=.76, root=dict(rot=[-86, 0, 0], pos=[0, .13, .0]), body=[-2, 2, 0], head=[-10, 8, 0], arm_l=[-6, 0, 64], arm_r=[-4, 0, -58], forearm_l=[-34, 0, 0], forearm_r=[-28, 0, 0], leg_l=[-34, 0, 10], leg_r=[-12, 0, -8], shin_l=[52, 0, 0], shin_r=[24, 0, 0]),
        dict(t=.86, root=dict(rot=[-88, 0, 0], pos=[0, .19, 0]), head=[4, 14, 0], arm_l=[-3, 0, 70], arm_r=[-3, 0, -62], forearm_l=[-22, 0, 0], forearm_r=[-20, 0, 0], leg_l=[-26, 0, 12], leg_r=[-5, 0, -10], shin_l=[44, 0, 0], shin_r=[12, 0, 0]),
        dict(t=1.1, root=lie, head=[0, 22, 0], arm_l=[0, 0, 72], arm_r=[0, 0, -64], forearm_l=[-18, 0, 0], forearm_r=[-24, 0, 0], leg_l=[-20, 0, 14], leg_r=[-2, 0, -10], shin_l=[36, 0, 0], shin_r=[6, 0, 0])]))
    return Z
