"""The second, bigger step on buildings and props (30 Dec 2026): new shapes for what build_kit.py makes out of plain blocks. Run by touch_up.py, never by itself:
every function here takes the place of the one of the same name in build_kit.py; TRADES and LIVES take the place of single kinds of trade(), life() and site().
Same names, sizes, heights and joins as before, so nothing that places, sits on or stands by them has to change. Signs, posts and boards stand upright."""
rnd = lambda *k: np.random.default_rng(zlib.crc32(repr(k).encode()))
P_, B_, I_, S_, E_ = 'planks', 'blackoak', 'wrought', 'stone', 'crust'      # E_: the pale end of cut wood, and rope

class big:                                                                   # faces left whole: props are not bent
    def __enter__(self): self.k = SUB; globals()['SUB'] = 50.0
    def __exit__(self, *_): globals()['SUB'] = self.k
class straight:                                                              # what is made meanwhile stands true
    def __enter__(self): HAND['true'] = True
    def __exit__(self, *_): HAND['true'] = False

def rod(m, a, b, r, mat=P_, n=6, r1=None, ends=None):                        # a round stick, grain along it, with its cut ends
    with big(): _rod(m, a, b, r, mat, n, r1, ends)
def _rod(m, a, b, r, mat, n, r1, ends):
    r1 = r if r1 is None else r1; q = Mesh(); limb(q, [a, b], [r, r1], mat, n=n); smooth(q); m.add(q); a, b = np.asarray(a, float), np.asarray(b, float); d = (b - a) / np.linalg.norm(b - a)
    u = np.cross(d, (0.3, 0.2, 0.93)); u /= np.linalg.norm(u); v = np.cross(d, u)
    for c, rr, s in ((a, r, -1), (b, r1, 1)):
        if rr < .012: continue
        ring = [c + rr * (math.cos(2 * math.pi * k / n) * u + math.sin(2 * math.pi * k / n) * v) for k in range(n)]
        for k in range(1, n - 1): m.poly([ring[0], ring[k], ring[k + 1]], ends or mat, c - s * d)
def turned(m, x, z, prof, mat=P_, n=8):                                      # a turned post: (height, radius) from the foot up
    q = Mesh()
    with big(): limb(q, [(x, y, z) for y, _ in prof], [r for _, r in prof], mat, n=n); smooth(q)
    m.add(q)
def leg(m, a, b, w=.045, mat=P_): rod(m, a, b, w * 1.25, mat, 4)
def disc(m, x, z, y, r, mat, n=12, up=True):
    with big():
        for k in range(n): a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; m.poly([(x, y, z), (x + r * math.cos(a), y, z + r * math.sin(a)), (x + r * math.cos(b), y, z + r * math.sin(b))], mat, (x, y - (1 if up else -1), z))
def ring(m, x, z, y0, y1, r0, r1, mat, n=14, t=.012):                        # an iron hoop round something
    with big():
        for k in range(n):
            a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; f = lambda q, y, an: (x + q * math.cos(an), y, z + q * math.sin(an))
            m.poly([f(r0 + t, y0, a), f(r0 + t, y0, b), f(r1 + t, y1, b), f(r1 + t, y1, a)], mat, (x, (y0 + y1) / 2, z)); m.poly([f(r1, y1, a), f(r1, y1, b), f(r1 + t, y1, b), f(r1 + t, y1, a)], mat, (x, y0, z)); m.poly([f(r0, y0, a), f(r0, y0, b), f(r0 + t, y0, b), f(r0 + t, y0, a)], mat, (x, y1, z))
def tub(m, x, z, y0, y1, r0, r1, mat=P_, n=16, full=None, hoops=(.14, .8), t=.05):   # staves, some prouder and taller than others, bound with iron
    rs = rnd('tub', x, z, y0, r0); R = lambda y: r0 + (r1 - r0) * (y - y0) / (y1 - y0)
    with big():
        for k in range(n):
            a, b = 2 * math.pi * (k + .03) / n, 2 * math.pi * (k + .97) / n; p, top = rs.uniform(0, .012), y1 + rs.uniform(-.02, .025); f = lambda r, y, an: (x + r * math.cos(an), y, z + r * math.sin(an)); s = 2.0; u0 = rs.uniform(0, 1); w = 2 * math.pi * r1 / n
            uv = [(u0, -y0 / s), (u0 + w / s, -y0 / s), (u0 + w / s, -top / s), (u0, -top / s)]; mid = f((r0 + r1) / 2 - t / 2, (y0 + top) / 2, (a + b) / 2)
            m.poly([f(r0 + p, y0, a), f(r0 + p, y0, b), f(r1 + p, top, b), f(r1 + p, top, a)], mat, mid, uv); m.poly([f(r0 - t, y0, a), f(r0 - t, y0, b), f(r1 - t, top, b), f(r1 - t, top, a)], mat, mid, uv)
            m.poly([f(r1 + p, top, a), f(r1 + p, top, b), f(r1 - t, top, b), f(r1 - t, top, a)], mat, mid)
            for an in (a, b): m.poly([f(r0 + p, y0, an), f(r1 + p, top, an), f(r1 - t, top, an), f(r0 - t, y0, an)], mat, mid)
    for h in hoops: y = y0 + (y1 - y0) * h; ring(m, x, z, y, y + .055, R(y) + .012, R(y + .055) + .012, I_, n)
    if full: disc(m, x, z, y1 - .09, r1 - t * .8, full, n)
def cushion(m, lo, hi, mat, puff=.35, nx=4, nz=5):                           # bedding: a slab with soft edges
    q = Mesh(); lo, hi = np.array(lo, float), np.array(hi, float); c, h = (lo + hi) / 2, (hi - lo) / 2; rs = rnd('cu', *lo, *hi); J = rs.uniform(-.12, .12, (nx + 1, nz + 1))
    def P(i, j, s): u, v = 2 * i / nx - 1, 2 * j / nz - 1; e = (1 - abs(u) ** 4) * (1 - abs(v) ** 4); return c + h * np.array([u * (1 - .04 * v * v), s * (1 - puff + puff * e ** .5 + J[i, j] * e * (s > 0)), v * (1 - .03 * u * u)])
    with big():
        for s in (1, -1):
            for i in range(nx):
                for j in range(nz): q.poly([P(i, j, s), P(i + 1, j, s), P(i + 1, j + 1, s), P(i, j + 1, s)], mat, c - (0, s * 9, 0))
        for i in range(nx):
            for j in (0, nz): q.poly([P(i, j, -1), P(i + 1, j, -1), P(i + 1, j, 1), P(i, j, 1)], mat, c)
        for j in range(nz):
            for i in (0, nx): q.poly([P(i, j, -1), P(i, j + 1, -1), P(i, j + 1, 1), P(i, j, 1)], mat, c)
    m.add(smooth(q))
def stone_(m, c, s, mat=S_, turn=0, key=0):                                  # one rough stone, corners knocked off
    rs = rnd('st', *np.round(c, 3), key); s = np.array(s, float) / 2; q = Mesh(); keep = HAND['prop']; HAND['prop'] = True
    try: q.box(-s, s, mat)
    finally: HAND['prop'] = keep
    k = rs.uniform(-.09, .09, 3); q.deform(lambda P: P * (1 + k[0] * P[:, [1]] / s[1] * [1, 0, 1]) + np.stack([P[:, 2] * k[1], P[:, 0] * k[2] * .5, 0 * P[:, 0]], 1)); m.add(q, turn, c)
def cut(m, x, pts, mat, z=0, y=0):                                           # a flat shape sawn out of board, standing along Z (sign emblems); the outline must be convex
    for sx in (1, -1): m_ = [(sx * x, y + b, z + a) for a, b in pts]; [m.poly([m_[0], m_[k], m_[k + 1]], mat, (0, y, z)) for k in range(1, len(pts) - 1)]
    c = np.mean([(0, y + b, z + a) for a, b in pts], 0)
    for (a, b), (e, f) in zip(pts, pts[1:] + pts[:1]): m.poly([(-x, y + b, z + a), (x, y + b, z + a), (x, y + f, z + e), (-x, y + f, z + e)], mat, c)
oval = lambda cz, cy, a, b, n=10, t0=0, t1=2 * math.pi: [(cz + a * math.cos(t0 + (t1 - t0) * k / (n if t1 - t0 > 6 else n - 1)), cy + b * math.sin(t0 + (t1 - t0) * k / (n if t1 - t0 > 6 else n - 1))) for k in range(n)]
bar = lambda a, b, w: (lambda d: [(a[0] - d[1], a[1] + d[0]), (b[0] - d[1], b[1] + d[0]), (b[0] + d[1], b[1] - d[0]), (a[0] + d[1], a[1] - d[0])])(np.array([b[0] - a[0], b[1] - a[1]]) / math.dist(a, b) * w / 2)

# ---- signs, posts and boards: upright ----
EMBLEM = dict(
    boot=[[(-.22, -.18), (.03, -.18), (.05, -.5), (-.2, -.5)], [(-.2, -.48), (.05, -.48), (.2, -.56), (.27, -.64), (.27, -.7), (-.2, -.7)], [(-.21, -.7), (-.06, -.7), (-.07, -.78), (-.2, -.78)]],
    loaf=[oval(0, -.58, .32, .3, 11, 0, math.pi) , [(-.32, -.57), (.32, -.57), (.27, -.68), (-.27, -.68)]], cup=[[(-.2, -.22), (.12, -.22), (.15, -.72), (-.23, -.72)], bar((.12, -.3), (.27, -.34), .06), bar((.27, -.32), (.27, -.56), .06), bar((.27, -.55), (.13, -.62), .06)],
    key=[bar((-.32, -.46), (-.25, -.33), .06), bar((-.27, -.34), (-.13, -.34), .06), bar((-.15, -.34), (-.08, -.46), .06), bar((-.08, -.46), (-.15, -.58), .06), bar((-.13, -.58), (-.27, -.58), .06), bar((-.25, -.58), (-.32, -.46), .06), bar((-.08, -.46), (.33, -.46), .07), bar((.29, -.46), (.29, -.64), .06), bar((.18, -.46), (.18, -.6), .06)],
    shears=[bar((-.12, -.52), (.13, -.12), .07), bar((.12, -.52), (-.13, -.12), .07), *[p for c in (-.16, .16) for p in (bar((c - .1, -.63), (c, -.52), .045), bar((c, -.52), (c + .1, -.63), .045), bar((c + .1, -.63), (c, -.78), .045), bar((c, -.78), (c - .1, -.63), .045))]],
    hammer=[bar((0, -.3), (0, -.82), .08), [(-.24, -.16), (.14, -.16), (.27, -.27), (.14, -.34), (-.24, -.34)]], book=[[(-.3, -.24), (-.02, -.3), (-.02, -.7), (-.3, -.64)], [(.3, -.24), (.02, -.3), (.02, -.7), (.3, -.64)]],
    fish=[oval(.05, -.46, .24, .14, 12), [(-.16, -.46), (-.33, -.3), (-.27, -.46), (-.33, -.62)][:3], [(-.16, -.46), (-.27, -.46), (-.33, -.62)]], star=[bar((-.2, -.46), (.2, -.46), .09), bar((0, -.24), (0, -.68), .09), bar((-.15, -.31), (.15, -.61), .07), bar((.15, -.31), (-.15, -.61), .07)])

MARKS = dict(loaf=[bar((c - .05, -.52), (c + .06, -.36), .035) for c in (-.16, 0, .16)], fish=[oval(.18, -.42, .022, .022, 6), bar((.09, -.38), (.09, -.54), .02)], book=[bar((s * .07, y - s * s * .0), (s * .25, y + .03), .02) for s in (-1, 1) for y in (-.38, -.47, -.56)], cup=[bar((c, -.3), (c, -.66), .02) for c in (-.12, -.03, .06)], boot=[bar((-.2, -.7), (.27, -.7), .022), bar((-.21, -.27), (.03, -.27), .025)])
def _bracket(m, L):                                                          # wrought arm with a curl under it and two hooks
    m.box((-.05, -.02, T), (.05, .9, T + .035), I_); m.box((-.028, .78, T), (.028, .84, T + L), I_)
    with big():
        limb(m, [(0, .04, T + .03), (0, .2, T + .28), (0, .45, T + .5), (0, .78, T + .62)], [.022] * 4, I_, n=4)
        c = (.62, T + .2); limb(m, [(0, c[0] + r * math.sin(a), c[1] + r * math.cos(a)) for a, r in zip(np.linspace(-1.2, 5.6, 9), np.linspace(.15, .05, 9))], [.015] * 9, I_, n=4)
        limb(m, [(0, .81, T + L - .02), (0, .86, T + L + .05), (0, .93, T + L + .02)], [.028, .02, .008], I_, n=4)
def _board(kind, paint):                                                     # a painted board in a frame, its emblem cut out and standing proud on both faces
    b = Mesh(); w, top, lo = .5, 0.0, -.95
    for z in (-w, w - .09): b.box((-.05, lo + .02, z), (.05, top - .02, z + .09), B_)
    b.box((-.055, top - .1, -w - .05), (.055, top, w + .05), B_); b.box((-.055, lo, -w - .03), (.055, lo + .09, w + .03), B_); b.box((-.028, lo + .06, -w + .06), (.028, top - .06, w - .06), paint)
    for q in EMBLEM[kind]: cut(b, .05, q, 'bone')
    for q in MARKS.get(kind, ()): cut(b, .056, q, 'dark')
    for z in (-.3, .3): b.box((-.014, 0, z - .014), (.014, .09, z + .014), I_); b.box((-.06, -.11, z - .02), (.06, .012, z + .02), I_)
    return b
def _tilt(b, deg): c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg)); return b.deform(lambda P: np.stack([P[:, 0] * c - P[:, 1] * s, P[:, 0] * s + P[:, 1] * c, P[:, 2]], 1))
def hanging_sign(): m = Mesh(); _bracket(m, 1.5); return m.add(_board('star', 'red'), 0, (0, .7, T + .93))
def trade_sign(kind): m = Mesh(); _bracket(m, 1.45); k = SIGNS.index(kind); return m.add(_tilt(_board(kind, SIGN_PAINT[k % 3]), (1.5, -1.5, 0, 2)[k % 4]), 0, (0, .7, T + .9))

def _cap(m, x, y, z, w, h=.12, mat=P_):                                      # a post's pointed top
    q = [(x - w, y, z - w), (x + w, y, z - w), (x + w, y, z + w), (x - w, y, z + w)]
    for k in range(4): m.poly([q[k], q[(k + 1) % 4], (x, y + h, z)], mat, (x, y, z))
def _footing(m, x, z, r=.2, n=6, key=0):
    for k in range(n): a = 2 * math.pi * k / n + key; s = rnd('f', x, z, k).uniform(.8, 1.2, 3); stone_(m, (x + r * math.cos(a), .06, z + r * math.sin(a)), (.17 * s[0], .17 * s[1], .15 * s[2]), 'rock', math.degrees(-a), k)
def signpost():
    m = Mesh()
    with straight():
        m.box((-.075, 0, -.075), (.075, 2.55, .075), P_); _cap(m, 0, 2.55, 0, .095); _footing(m, 0, 0, .19)
        for y, s in ((2.1, 1), (1.7, -1)):
            x0, x1, h = -.16, .78, .27; q = [(s * x0, y), (s * x1, y), (s * (x1 + .17), y + h / 2), (s * x1, y + h), (s * x0, y + h)]
            for z, c in ((.105, -9), (.075, 9)): [m.poly([(*q[0], z), (*q[k], z), (*q[k + 1], z)], P_, (0, y, c), [(p[1] / 2 + .1 * s, p[0] / 2) for p in (q[0], q[k], q[k + 1])]) for k in range(1, 4)]
            for a, b in zip(q, q[1:] + q[:1]): m.poly([(*a, .075), (*b, .075), (*b, .105), (*a, .105)], P_, (s * .3, y + h / 2, .09))
            for dy in (.06, .17): m.box((s * .1 - .3 if s > 0 else -.62, y + dy, .105), (.62 if s > 0 else s * .1 + .3 - .0, y + dy + .025, .112), 'dark') if dy < .1 else None
            for xx in (-.035, .035): m.box((xx - .014, y + h / 2 - .014, .1), (xx + .014, y + h / 2 + .014, .125), I_)
    return m
def _lantern(m, x, y0, y1, z, w=.11):                                        # four corner bars, a lit pane between them, a hipped cap and a ring
    m.box((x - w * .78, y0 + .04, z - w * .78), (x + w * .78, y1 - .02, z + w * .78), 'window')
    for sx in (-1, 1):
        for sz in (-1, 1): m.box((x + sx * w - .016, y0, z + sz * w - .016), (x + sx * w + .016, y1, z + sz * w + .016), I_)
    m.box((x - w - .03, y0 - .02, z - w - .03), (x + w + .03, y0 + .03, z + w + .03), I_); m.box((x - w - .04, y1 - .03, z - w - .04), (x + w + .04, y1 + .01, z + w + .04), I_); _cap(m, x, y1 + .01, z, w + .02, .13, I_); m.box((x - .012, y1 + .1, z - .012), (x + .012, y1 + .22, z + .012), I_)
def lantern_post():
    m = Mesh()
    with straight():
        m.box((-.08, 0, -.08), (.08, 2.8, .08), P_); _cap(m, 0, 2.8, 0, .1); _footing(m, 0, 0, .2, key=.4); m.box((-.05, 2.62, -.18), (.05, 2.72, .66), P_)
        rod(m, (0, 2.2, .06), (0, 2.62, .42), .035, P_, 4); m.box((-.1, .95, -.1), (.1, 1.0, .1), I_); m.box((-.1, 2.1, -.1), (.1, 2.15, .1), I_); _lantern(m, 0, 2.1, 2.42, .52, .12)
    return m
def _paper(m, x, y, w, h, z, key=0, seal=False):                             # a sheet with writing on it, one corner lifting
    r = rnd('p', x, y, key).uniform(-.02, .02, 2); m.poly([(x, y, z), (x + w, y + r[0], z), (x + w, y + h + r[0], z), (x, y + h, z)], 'linen', (0, y, z - 1)); m.box((x + w / 2 - .012, y + h - .035, z), (x + w / 2 + .012, y + h - .011, z + .012), I_)
    for k in range(int((h - .08) / .045)): m.box((x + .035, y + h - .075 - k * .045, z + .001), (x + w - (.04 if k % 3 else .11), y + h - .064 - k * .045, z + .003), 'dark')
    if seal: m.box((x + w - .09, y + .03, z), (x + w - .04, y + .08, z + .01), 'red')
def _boardroof(m, w, y, d, z=0):                                             # a little pitched roof of boards over a notice board
    for s in (1, -1):
        q = Mesh(); q.box((-w, -.02, 0), (w, .02, d), P_); a = math.radians(34); q.deform(lambda P: np.stack([P[:, 0], P[:, 1] * math.cos(a) - P[:, 2] * math.sin(a), P[:, 2] * math.cos(a) + P[:, 1] * math.sin(a)], 1)); m.add(q, 0 if s > 0 else 180, (0, y, z))
    m.box((-w - .03, y - .01, z - .045), (w + .03, y + .045, z + .045), B_)
def notice_board():
    m = Mesh()
    with straight():
        for x in (-.8, .68): m.box((x, 0, -.06), (x + .12, 2.2, .06), P_); _footing(m, x + .06, 0, .17, 5, x)
        m.box((-.68, 1.0, -.03), (.68, 1.98, .02), P_); m.box((-.86, .92, -.05), (.86, 1.02, .05), B_); m.box((-.86, 1.95, -.05), (.86, 2.05, .05), B_); _boardroof(m, .98, 2.42, .42)
        for x in (-.74, .74): m.box((x - .04, 2.1, -.03), (x + .04, 2.4, .03), P_)
        for i, (x, y, w, h) in enumerate(((-.58, 1.42, .36, .46), (-.14, 1.55, .27, .34), (.2, 1.38, .4, .5), (-.12, 1.1, .28, .36), (-.5, 1.08, .26, .27))): _paper(m, x, y, w, h, .024, i, i in (0, 2))
    return m
def _wanted():
    m = Mesh()
    with straight():
        for x in (-.62, .62): m.box((x - .06, 0, -.05), (x + .06, 2.02, .06), B_); _footing(m, x, 0, .16, 5, x)
        m.box((-.58, .95, .03), (.58, 1.85, .08), P_); m.box((-.72, .9, .02), (.72, .99, .1), B_); m.box((-.72, 1.82, .02), (.72, 1.91, .1), B_); _boardroof(m, .86, 2.24, .38, .04)
        for i, (x, y, w, h) in enumerate(((-.52, 1.1, .33, .5), (-.12, 1.22, .3, .45), (.24, 1.06, .3, .46))):
            _paper(m, x, y, w, h * .45, .084, i); m.poly([(x, y + h * .44, .084), (x + w, y + h * .44, .084), (x + w, y + h, .084), (x, y + h, .084)], 'linen', (0, y, -1))
            cx, cy = x + w / 2, y + h * .72
            for pts, k in ((oval(cx, cy + .02, .06, .075, 8), .087), ([(cx - .1, cy - .12), (cx + .1, cy - .12), (cx + .06, cy - .05), (cx - .06, cy - .05)], .086)): [m.poly([(*pts[0], k), (*pts[j], k), (*pts[j + 1], k)], 'dark', (0, y, -1)) for j in range(1, len(pts) - 1)]
    return m

# ---- furniture ----
def _trestle(m, x, h, d, w=.1, mat=P_):                                      # one end of a table: two splayed legs on a foot, under a head
    m.box((x - w * .6, h - .1, -d * .82), (x + w * .6, h, d * .82), mat); m.box((x - w * .6, 0, -d * .95), (x + w * .6, .085, d * .95), mat)
    for s in (-1, 1): leg(m, (x, .06, s * d * .62), (x, h - .06, s * d * .36), w * .62, mat)
def _top(m, x0, x1, z0, z1, y0, y1, mat=P_):                                 # boards the long way, a cleat across each end
    c = min(.11, (x1 - x0) * .12); m.box((x0 + c * .8, y0, z0), (x1 - c * .8, y1, z1), mat); m.box((x0, y0 - .005, z0 - .02), (x0 + c, y1 + .008, z1 + .02), mat); m.box((x1 - c, y0 - .005, z0 - .02), (x1, y1 + .008, z1 + .02), mat)
def tbl(m, x0, x1, z0, z1, h=.85, th=.08):
    cx, cz, d = (x0 + x1) / 2, (z0 + z1) / 2, (z1 - z0) / 2; q = Mesh(); _top(q, x0 - cx, x1 - cx, -d, d, h - th, h); e = (x1 - x0) / 2 - .24
    for s in (-1, 1): _trestle(q, s * e, h - th, d); [q.box((s * e + s * .07 - .02, .3, -.03), (s * e + s * .07 + .02, .46, .03), P_)]
    q.box((-e - .13, .34, -.035), (e + .13, .43, .035), P_); m.add(q, 0, (cx, 0, cz)); return m
def table(): return tbl(Mesh(), -.9, .9, -.45, .45, .8, .08)
def bench():
    m = Mesh(); m.box((-.8, .42, -.18), (.8, .485, .18), P_)
    for s in (-1, 1):
        for z in (-1, 1): leg(m, (s * .7, 0, z * .17), (s * .58, .43, z * .09), .045)
        m.box((s * .58 - .04, .36, -.16), (s * .58 + .04, .43, .16), P_); m.box((s * .655 - .025, .15, -.13), (s * .655 + .025, .21, .13), P_)
    m.box((-.66, .155, -.025), (.66, .205, .025), P_); return m
def _stool(m, x=0, z=0, h=.5):
    turned(m, x, z, [(h - .075, .17), (h - .06, .205), (h - .015, .21), (h, .19)], P_, 10); disc(m, x, z, h, .19, P_, 10); disc(m, x, z, h - .075, .17, P_, 10, False)
    A = (.5, 2.6, 4.7); f = lambda a, r, y: (x + r * math.cos(a), y, z + r * math.sin(a))
    for a in A: rod(m, f(a, .23, 0), f(a, .12, h - .06), .024, P_, 6, .03)
    for a, b in zip(A, A[1:] + A[:1]): rod(m, f(a, .19, .17), f(b, .19, .17), .014, P_, 4)
def _bedstead(m, head, foot, hang, sheet, cover, y=.4, top=.55):             # turned posts, a boarded head, rails, a stuffed mattress and a blanket thrown over it
    for x in (-.47, .47):
        for z, h in ((-1.0, head), (1.0, foot)): turned(m, x, z, [(0, .04), (.1, .055), (.34, .055), (.38, .042), (h - .14, .045), (h - .1, .06), (h - .06, .04), (h - .02, .058), (h + .03, .045), (h + .06, .01)])
    for x in (-.47, .47): m.box((x - .035, y - .17, -.98), (x + .035, y, .98), P_)
    for z in (-1.0, 1.0): m.box((-.45, y - .17, z - .03), (.45, y, z + .03), P_)
    m.box((-.44, y, -1.02), (.44, head - .16, -.985), P_); m.box((-.45, head - .2, -1.035), (.45, head - .11, -.965), P_)
    with big(): limb(m, [(-.42, head - .12, -1.0), (-.2, head - .05, -1.0), (0, head - .02, -1.0), (.2, head - .05, -1.0), (.42, head - .12, -1.0)], [.03, .045, .055, .045, .03], P_, n=4)
    m.box((-.45, foot - .2, .975), (.45, foot - .1, 1.03), P_); m.box((-.44, y - .02, .985), (.44, foot - .19, 1.02), P_)
    cushion(m, (-.45, y - .06, -.96), (.45, top, .96), sheet); cushion(m, (-.33, top - .03, -.93), (.33, top + .11, -.58), 'linen', .6, 4, 3); cushion(m, (-.485, y - hang, -.33), (.485, top + .035, .95), cover, .12, 5, 5); cushion(m, (-.49, top - .06, -.42), (.49, top + .055, -.2), 'linen', .5, 5, 2)
def bed(): m = Mesh(); _bedstead(m, 1.0, .68, .08, 'linen', 'awning_red'); return m
def _cot(): m = Mesh(); _bedstead(m, .82, .5, .02, 'linen', 'awning_green', .36, .5); return m
def _pallet():
    m = Mesh(); cushion(m, (-.45, 0, -.97), (.45, .14, .97), 'sacking', .45); cushion(m, (-.3, .1, -.92), (.3, .22, -.62), 'linen', .6, 4, 3); cushion(m, (-.44, .06, -.3), (.47, .17, .82), 'hide', .3, 4, 4); rs = rnd('straw')
    for k in range(14): x, z = rs.choice([-1, 1]) * rs.uniform(.42, .5), rs.uniform(-.9, .95); a = rs.uniform(0, 6.3); rod(m, (x, .03, z), (x + .13 * math.cos(a), .02 + rs.uniform(0, .05), z + .13 * math.sin(a)), .009, 'thatch', 3)
    return m
def shelf(m, w=1.6, h=1.9, d=.4, rows=3):
    for x in (-w / 2, w / 2 - .07): m.box((x, 0, -d / 2), (x + .07, h, d / 2), P_)
    m.box((-w / 2, .1, -d / 2), (w / 2, h, -d / 2 + .04), P_); m.box((-w / 2 - .05, h - .02, -d / 2 - .01), (w / 2 + .05, h + .05, d / 2 + .05), P_); m.box((-w / 2 - .02, h - .1, d / 2 - .02), (w / 2 + .02, h - .02, d / 2 + .025), B_)
    m.box((-w / 2, .02, d / 2 - .06), (w / 2, .11, d / 2 - .02), P_)
    for r in range(rows + 1): m.box((-w / 2 + .02, .1 + r * (h - .16) / rows, -d / 2), (w / 2 - .02, .16 + r * (h - .16) / rows, d / 2 - .01), P_)
    return [.16 + r * (h - .16) / rows for r in range(rows)]
def _cupboard():
    m = Mesh(); m.box((-.48, .14, -.25), (.48, 1.84, .17), P_); m.box((-.52, .04, -.26), (.52, .16, .21), B_); m.box((-.53, 1.8, -.27), (.53, 1.87, .23), B_); m.box((-.57, 1.87, -.29), (.57, 1.94, .28), P_)
    for x in (-.5, .5): [turned(m, x * .92, z, [(0, .03), (.03, .05), (.06, .045)], B_, 6) for z in (-.2, .17)]
    for x in (-.5, -.03, .44): m.box((x, .16, .17), (x + .06, 1.8, .21), P_)
    m.box((-.48, .52, .17), (.48, .58, .208), P_); m.box((-.42, .19, .175), (-.05, .5, .2), P_); m.box((.05, .19, .175), (.42, .5, .2), P_)
    for s in (-1, 1):
        a, b = sorted((s * .045, s * .425)); m.box((a, .6, .17), (b, 1.79, .2), P_)
        for y in (.6, 1.16, 1.69): m.box((a, y, .2), (b, y + .1, .222), P_)
        for x in (a, b - .07): m.box((x, .6, .2), (x + .07, 1.79, .222), P_)
        for y in (.7, 1.6): m.box((min(s * .24, s * .46), y, .222), (max(s * .24, s * .46), y + .045, .236), I_)
        turned(m, s * .09, .245, [(1.1, .012), (1.13, .024), (1.16, .012)], I_, 6); turned(m, s * .235, .215, [(.33, .01), (.355, .026), (.38, .01)], I_, 6)
    return m
def _desk():
    m = Mesh()
    for x in (-.47, .47): m.box((x - .035, .02, -.28), (x + .035, 1.14, -.2), P_); m.box((x - .035, .02, .2), (x + .035, .97, .28), P_); m.box((x - .045, 0, -.34), (x + .045, .08, .34), P_); m.box((x - .03, .55, -.22), (x + .03, .62, .22), P_)
    m.box((-.47, .3, -.24), (.47, .345, .2), P_); m.box((-.47, .9, .2), (.47, .97, .25), P_); m.box((-.47, .82, -.25), (.47, 1.12, -.21), P_); a = math.atan2(.25, .7)
    q = Mesh(); q.box((-.57, -.045, -.38), (.57, 0, .38), P_); q.box((-.57, -.05, .36), (.57, .035, .4), P_); q.poly([(-.3, .006, -.26), (.2, .006, -.28), (.2, .006, .26), (-.3, .006, .28)], 'linen', (0, -1, 0))
    for k in range(9): q.box((-.24, .007, -.2 + k * .045), (.14 - (.1 if k in (3, 8) else 0), .009, -.188 + k * .045), 'dark')
    q.box((.28, .002, -.2), (.48, .05, .06), 'hide'); q.box((.29, .012, -.19), (.485, .042, .055), 'linen'); q.deform(lambda P: np.stack([P[:, 0], P[:, 1] * math.cos(a) - P[:, 2] * math.sin(a), P[:, 2] * math.cos(a) + P[:, 1] * math.sin(a)], 1)); m.add(q, 0, (0, 1.125, 0))
    m.box((-.57, 1.22, -.42), (.57, 1.26, -.3), P_); turned(m, .42, -.36, [(1.26, .04), (1.3, .045), (1.34, .025), (1.36, .03)], I_, 7); rod(m, (.42, 1.33, -.36), (.5, 1.62, -.42), .006, 'bone', 4, .02); turned(m, -.44, -.36, [(1.26, .06), (1.275, .06), (1.28, .022), (1.42, .02)], 'linen', 7); turned(m, -.44, -.36, [(1.42, .012), (1.45, .02), (1.5, .002)], 'flame', 5)
    for k in range(3): rod(m, (-.38, .385 + (k == 2) * .07, -.1 + (k % 2) * .1 + (k == 2) * .05), (.05, .385 + (k == 2) * .07, -.1 + (k % 2) * .1 + (k == 2) * .05), .04, 'linen', 7)
    _stool(m, 0, .8); return m
def _trunk():
    m = Mesh(); m.box((-.44, .03, -.26), (.44, .32, .26), P_); n = 6; W_ = .46; pr = [(.28 * math.cos(math.pi * k / n), .32 + .19 * math.sin(math.pi * k / n)) for k in range(n + 1)]
    with big():
        for (za, ya), (zb, yb) in zip(pr, pr[1:]): m.poly([(-W_, ya, za), (W_, ya, za), (W_, yb, zb), (-W_, yb, zb)], 'hide', (0, .3, 0))
        for x in (-W_, W_): [m.poly([(x, .32, 0), (x, pr[k][1], pr[k][0]), (x, pr[k + 1][1], pr[k + 1][0])], 'hide', (0, .3, 0)) for k in range(n)]
        for x in (-.3, .3):
            for (za, ya), (zb, yb) in zip(pr, pr[1:]): f = 1.05; m.poly([(x - .035, .32 + (ya - .32) * f, za * f), (x + .035, .32 + (ya - .32) * f, za * f), (x + .035, .32 + (yb - .32) * f, zb * f), (x - .035, .32 + (yb - .32) * f, zb * f)], I_, (0, .3, 0))
            for z in (-.285, .265): m.box((x - .035, 0, z), (x + .035, .33, z + .02), I_)
    for z in (-.275, .235): m.box((-.47, .28, z), (.47, .34, z + .04), B_)
    for x in (-.46, .42): [m.box((x, 0, z), (x + .04, .3, z + .06), B_) for z in (-.28, .22)]; rod(m, (x + (.0 if x < 0 else .04), .2, -.08), (x + (0 if x < 0 else .04), .2, .08), .018, E_, 5)
    m.box((-.06, .22, .27), (.06, .38, .3), I_); m.box((-.015, .26, .3), (.015, .31, .306), 'dark'); return m

# ---- work ----
def workbench():
    m = Mesh(); _top(m, -.9, .9, -.45, .45, .75, .86)
    for s in (-1, 1): _trestle(m, s * .62, .75, .42, .13)
    m.box((-.68, .24, -.3), (.68, .29, .3), P_); m.box((.35, .42, .46), (.75, .86, .54), P_); rod(m, (.55, .6, .4), (.55, .6, .68), .032, P_, 8, ends=E_); rod(m, (.44, .6, .65), (.66, .6, .65), .015, P_, 5)     # a wooden vice on the front
    m.box((-.62, .86, -.12), (-.26, .93, -.02), P_); m.box((-.5, .93, -.1), (-.44, 1.0, -.04), P_); m.box((-.4, .9, -.09), (-.37, 1.0, -.05), I_)                                                     # a plane
    rod(m, (.1, .885, -.3), (.42, .885, -.18), .017, P_, 5); m.box((.38, .86, -.24), (.5, .95, -.1), P_); m.box((-.15, .86, .1), (.3, .885, .26), P_); m.box((-.55, .29, -.2), (-.1, .42, .1), P_); rod(m, (.1, .35, -.15), (.6, .35, -.1), .055, 'bark', 7, ends=E_); return m
def mason_bench():
    m = Mesh()
    for s in (-1, 1): m.box((s * .6 - .11, 0, -.36), (s * .6 + .11, .58, .36), P_); m.box((s * .6 - .14, 0, -.42), (s * .6 + .14, .1, .42), P_)
    _top(m, -.87, .87, -.4, .4, .6, .72); stone_(m, (-.08, .87, -.03), (.68, .3, .44), S_, 6); stone_(m, (.6, .8, .02), (.28, .17, .24), S_, -20)
    rod(m, (.15, .745, .32), (.46, .745, .26), .016, P_, 5); m.box((.42, .72, .19), (.52, .8, .33), I_); m.box((-.6, .72, .24), (-.35, .745, .262), I_); return m
def sawhorse():
    m = Mesh(); m.box((-.8, .74, -.06), (.8, .87, .06), P_)
    for x in (-.62, .62):
        for s in (-1, 1): leg(m, (x * 1.08, 0, s * .3), (x, .82, s * .05), .045)
        m.box((x * 1.05 - .025, .3, -.2), (x * 1.05 + .025, .37, .2), P_)
    rod(m, (-.95, .98, 0), (.75, .985, .01), .115, 'bark', 9, .1, E_); return m
def log_pile():
    m = Mesh(); r = .2; rs = rnd('logs')
    for row, cnt in enumerate((3, 2, 1)):
        for i in range(cnt): q, d, e = r * rs.uniform(.9, 1.02), rs.uniform(-.09, .09), rs.uniform(-.02, .02, 2); y, z = r + row * r * 1.72, (i - (cnt - 1) / 2) * r * 2.05; rod(m, (-1.0 + d, y + e[0], z), (1.0 + d * .6, y, z + e[1]), q, 'bark', 9, q * .92, E_)
    for x in (-.6, .6):
        for s in (-1, 1): rod(m, (x, 0, s * .66), (x, .62, s * .68), .035, 'bark', 5, .028, E_)
    return m
def stone_pile():
    m = Mesh(); rs = rnd('stones')
    for y, R, cnt, s in ((.13, .43, 7, .33), (.12, .1, 1, .3), (.36, .22, 4, .31), (.57, .04, 1, .3)):
        for k in range(cnt): a = 2 * math.pi * k / cnt + y * 5; g = rs.uniform(.82, 1.15, 3) * s; stone_(m, (R * .9 * math.cos(a), y, R * 1.2 * math.sin(a)), (g[0], g[1] * .82, g[2]), S_, rs.uniform(0, 180), k)
    return m
def block_stack():
    m = Mesh()
    for i, (x, y, z, w) in enumerate(((-.37, .15, 0, .48), (.15, .15, .01, .5), (.66, .15, -.02, .47), (-.13, .45, -.02, .5), (.4, .45, .02, .49))): stone_(m, (x, y, z), (w, .295, .4), S_, (2, -2, 3, -3, 4)[i], i)
    return m
def well():
    m = Mesh()
    with big():
        for r, (y, n, R, h) in enumerate(((.14, 13, .9, .3), (.42, 13, .885, .28), (.68, 12, .875, .26))):
            for k in range(n): a = 2 * math.pi * (k + r * .5) / n; s = rnd('w', r, k).uniform(.93, 1.05, 3); stone_(m, (R * math.cos(a), y, R * math.sin(a)), (.24 * s[0], h * s[1], 2 * math.pi * R / n * 1.06), S_, math.degrees(-a), k)
        for k in range(10): a = 2 * math.pi * k / 10 + .1; stone_(m, (.88 * math.cos(a), .86, .88 * math.sin(a)), (.36, .13, .575), 'rock', math.degrees(-a), k)      # the kerb
        n = 14
        for k in range(n): a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n; m.poly([(.78 * math.cos(a), .02, .78 * math.sin(a)), (.78 * math.cos(b), .02, .78 * math.sin(b)), (.76 * math.cos(b), .9, .76 * math.sin(b)), (.76 * math.cos(a), .9, .76 * math.sin(a))], S_, (3 * math.cos(a), .5, 3 * math.sin(a)))
        disc(m, 0, 0, .3, .78, 'water', n)
    with straight():
        for x in (-.92, .92):
            m.box((x - .075, .7, -.075), (x + .075, 2.45, .075), P_)
            for s in (-1, 1): rod(m, (x, 1.95, s * .05), (x, 2.32, s * .42), .035, P_, 4)
        m.box((-1.12, 2.38, -.06), (1.12, 2.5, .06), P_)
    rod(m, (-1.08, 1.72, 0), (1.14, 1.72, 0), .085, P_, 10, ends=E_); [ring_x(m, x, 1.72, 0, .09, .045, E_) for x in (-.16, -.11, -.06, -.01, .04, .09, .14)]     # the windlass, with its rope and crank
    m.box((1.12, 1.5, -.02), (1.16, 1.74, .02), I_); rod(m, (1.14, 1.5, 0), (1.34, 1.5, 0), .022, P_, 6); rod(m, (.0, 1.66, .085), (0, 1.27, .085), .013, E_, 5); tub(m, 0, .085, .96, 1.2, .1, .14, P_, 9, 'water', (.15, .72), .02)
    with big(): limb(m, [(.13, 1.18, .085), (.09, 1.27, .085), (0, 1.3, .085), (-.09, 1.27, .085), (-.13, 1.18, .085)], [.009] * 5, I_, n=4)
    for s in (1, -1):                                                         # a thick thatch cap, its edge trimmed uneven
        q = [(-1.32, 2.2), (-.9, 2.12), (-.45, 2.2), (0, 2.11), (.45, 2.19), (.9, 2.12), (1.32, 2.2)]
        for (xa, ya), (xb, yb) in zip(q, q[1:]):
            L = 3.0; m.poly([(xa, ya + .13, s * .78), (xb, yb + .13, s * .78), (xb, 2.95, 0), (xa, 2.95, 0)], 'thatch', (0, 2, 0), [(xa / L, .36), (xb / L, .36), (xb / L, 0), (xa / L, 0)]); m.poly([(xa, ya, s * .74), (xb, yb, s * .74), (xb, yb + .13, s * .78), (xa, ya + .13, s * .78)], 'thatch', (0, 2.2, 0)); m.poly([(xa, ya, s * .74), (xb, yb, s * .74), (xb, 2.72, 0), (xa, 2.72, 0)], P_, (0, 9, 0))
        for x in (-1.32, 1.32): m.poly([(x, 2.2, s * .74), (x, 2.33, s * .78), (x, 2.95, 0), (x, 2.72, 0)], 'thatch', (0, 2.5, 0))
    for s in (1, -1): rod(m, (-1.3, 2.83, s * .2), (1.3, 2.83, s * .2), .02, P_, 4)
    rod(m, (-1.38, 2.96, 0), (1.38, 2.96, 0), .07, 'thatch', 7); return m
def ring_x(m, x, y, z, r, w, mat, n=10):
    with big(): q = Mesh(); limb(q, [(x - w / 2, y, z), (x, y, z), (x + w / 2, y, z)], [r, r + .012, r], mat, n=n); m.add(smooth(q))
def _hearthbase(m, w, h, d):                                                  # a base laid of rough stones, coarse at the foot
    m.box((-w + .05, 0, -d + .05), (w - .05, h - .02, d - .05), S_)
    for r in range(3):
        y0, hh = r * h / 3, h / 3
        for ax, L, D in ((0, w, d), (1, d, w)):
            n = max(3, int(round(2 * L / .42)))
            for s in (-1, 1):
                for k in range(n):
                    c = -L + (k + .5) * 2 * L / n; q = rnd('hb', r, ax, s, k).uniform(.94, 1.04, 2); g = 2 * L / n * q[0]
                    stone_(m, (c, y0 + hh / 2, s * (D - .06)) if ax == 0 else (s * (D - .06), y0 + hh / 2, c), (g, hh * .98, .15 * q[1]) if ax == 0 else (.15 * q[1], hh * .98, g), S_, 0, k)
def _arch(m, z, w, y0, h, mat, n=7, t=.12, d=.1, cx=0):                       # a ring of wedge stones round an opening on +Z, dark inside
    pt = lambda r, a: (cx + r * math.cos(a), y0 + h - w + r * math.sin(a)); m.box((cx - w - t, y0, z - .02), (cx - w, y0 + h - w, z + d), mat); m.box((cx + w, y0, z - .02), (cx + w + t, y0 + h - w, z + d), mat)
    for k in range(n):
        a, b = math.pi * (k + .04) / n, math.pi * (k + .96) / n; q = [pt(w, a), pt(w + t, a), pt(w + t, b), pt(w, b)]; p = .02 * (k % 2); c = (*np.mean(q, 0), z)
        m.poly([(*e, z + d + p) for e in q], mat, c); [m.poly([(*e, z - .02), (*f, z - .02), (*f, z + d + p), (*e, z + d + p)], mat, c) for e, f in zip(q, q[1:] + q[:1])]
def _mouth(m, z, w, y0, h, mat, cx=0, n=8):
    p = [(cx - w, y0), (cx + w, y0)] + [(cx + w * math.cos(math.pi * k / n), y0 + h - w + w * math.sin(math.pi * k / n)) for k in range(n + 1)]
    for k in range(1, len(p) - 1):
        if abs((p[k][0] - p[0][0]) * (p[k + 1][1] - p[0][1]) - (p[k][1] - p[0][1]) * (p[k + 1][0] - p[0][0])) > 1e-6: m.poly([(*p[0], z), (*p[k], z), (*p[k + 1], z)], mat, (cx, y0, z - 1))
def _oven():
    m = Mesh(); _hearthbase(m, .9, .66, .9); m.box((-.93, .64, -.93), (.93, .73, .93), 'rock'); _mouth(m, .912, .3, .02, .5, 'dark'); _arch(m, .84, .3, .02, .5, 'rock', 7, .11, .1)
    for k in range(5): rod(m, (-.2 + k * .1, .07 + (k % 2) * .07, .6), (-.2 + k * .1, .07 + (k % 2) * .07, .95 + .02 * k), .045, 'bark', 7, ends=E_)
    q = Mesh()
    with big(): limb(q, [(0, .72 + y, -.08) for y in (0, .25, .5, .7, .84, .9)], [.82, .82, .73, .55, .3, .02], 'brick', n=14)
    m.add(smooth(q)); _mouth(m, .88, .24, .73, .42, 'window'); _arch(m, .62, .24, .73, .42, 'brick', 9, .13, .28); m.box((-.42, .7, .7), (.42, .76, 1.0), 'rock')
    m.box((.2, 1.35, -.62), (.6, 2.5, -.22), 'brick'); m.box((.14, 2.42, -.68), (.66, 2.52, -.16), 'rock'); m.box((.24, 2.52, -.58), (.56, 2.6, -.26), 'brick')
    rod(m, (-.78, .02, .98), (-.72, 1.75, .74), .018, P_, 6); m.box((-.84, 1.7, .68), (-.6, 2.05, .71), P_); return m                                                # the peel leans on it
def forge():
    m = Mesh(); _hearthbase(m, .8, .76, .6); m.box((-.83, .74, -.63), (.83, .82, .63), 'rock'); _mouth(m, .612, .2, .02, .42, 'dark', -.35); _arch(m, .54, .2, .02, .42, 'rock', 6, .09, .1, -.35)
    for lo, hi in (((-.8, .82, -.6), (.8, 1.02, -.44)), ((-.8, .82, -.44), (-.62, 1.0, .5)), ((.62, .82, -.44), (.8, 1.0, .5)), ((-.62, .82, .38), (.62, .92, .5))): m.box(lo, hi, S_)
    m.box((-.62, .8, -.44), (.62, .85, .38), 'window'); rs = rnd('coal')
    for k in range(16): x, z = rs.uniform(-.55, .55), rs.uniform(-.38, .32); stone_(m, (x, .87, z), (.14, .1, .13), 'dark' if k % 3 else I_, rs.uniform(0, 90), k)
    for x in (-.8, .68): m.box((x, 1.0, -.6), (x + .12, 1.72, -.46), S_)
    m.box((-.88, 1.7, -.62), (.88, 1.84, .34), 'rock'); lo_, up_ = [(-.82, 1.84, -.6), (.82, 1.84, -.6), (.82, 1.84, .28), (-.82, 1.84, .28)], [(-.36, 2.6, -.6), (.36, 2.6, -.6), (.36, 2.6, -.1), (-.36, 2.6, -.1)]
    for k in range(4): j = (k + 1) % 4; m.poly([lo_[k], lo_[j], up_[j], up_[k]], S_, (0, 2.2, -.3))
    m.box((-.36, 2.58, -.6), (.36, 3.4, -.1), S_); m.box((-.42, 2.56, -.62), (.42, 2.66, -.04), 'rock'); m.box((-.7, 1.6, .36), (.7, 1.63, .39), I_)
    for x, L in ((-.5, .5), (-.3, .42), (.3, .46), (.52, .55)): m.box((x - .012, 1.6 - L, .38), (x + .012, 1.62, .4), I_)
    m.box((-.54, 1.08, .36), (-.46, 1.14, .42), I_); m.box((.24, 1.1, .355), (.36, 1.18, .425), I_); return m
def anvil():
    m = Mesh(); rod(m, (0, 0, 0), (0, .5, 0), .31, 'bark', 10, .27, E_); ring(m, 0, 0, .36, .42, .295, .285, I_, 10, .015); q = Mesh()
    with big():
        def blk(y0, y1, a, b): (xa, za), (xb, zb) = a, b; p, r = [(-xa, y0, -za), (xa, y0, -za), (xa, y0, za), (-xa, y0, za)], [(-xb, y1, -zb), (xb, y1, -zb), (xb, y1, zb), (-xb, y1, zb)]; [q.poly([p[k], p[(k + 1) % 4], r[(k + 1) % 4], r[k]], I_, (0, (y0 + y1) / 2, 0)) for k in range(4)]; q.poly(r, I_, (0, y0, 0)); q.poly(p, I_, (0, y1, 0))
        blk(.5, .55, (.19, .14), (.19, .14)); blk(.55, .62, (.18, .13), (.09, .07)); blk(.62, .68, (.09, .07), (.24, .1)); blk(.68, .79, (.27, .115), (.27, .115)); limb(q, [(.26, .745, 0), (.38, .755, 0), (.5, .78, 0), (.56, .8, 0)], [.075, .06, .032, .005], I_, n=7); q.box((-.42, .72, -.09), (-.26, .79, .09), I_)
    m.add(q); rod(m, (-.05, .81, .02), (.22, .81, -.05), .013, P_, 5); m.box((-.11, .79, -.04), (-.03, .86, .1), I_); return m
def _block():
    m = Mesh(); turned(m, 0, 0, [(.12, .4), (.3, .42), (.62, .43), (.76, .45), (.8, .43)], 'bark', 12); disc(m, 0, 0, .8, .43, E_, 12); [ring(m, 0, 0, y, y + .06, r, r + .004, I_, 12) for y, r in ((.2, .42), (.62, .445))]
    for a in (.5, 2.1, 3.7, 5.3): rod(m, (.36 * math.cos(a), 0, .36 * math.sin(a)), (.28 * math.cos(a), .16, .28 * math.sin(a)), .055, P_, 6)
    q = Mesh(); [cut(q, .008, s, I_) for s in ([(-.16, 0), (.12, 0), (.12, .17), (-.13, .19)],)]; rod(q, (0, .15, .1), (0, .2, .32), .019, P_, 6); m.add(q, 12, (-.1, .775, -.04)); q = Mesh()
    with big(): limb(q, [(.1, .87, -.24), (.2, .89, -.12), (.25, .9, .04), (.21, .87, .2), (.17, .85, .28)], [.04, .1, .125, .07, .025], 'ham', n=8); limb(q, [(.17, .85, .26), (.14, .85, .38), (.13, .86, .41)], [.018, .016, .028], 'bone', n=5)
    m.add(smooth(q)); return m
def _tanvat():
    m = Mesh(); tub(m, 0, 0, .04, .92, .86, .95, P_, 22, 'water', (.12, .72), .06); [m.box((-.7, 0, z - .06), (.7, .07, z + .06), P_) for z in (-.4, .4)]
    rod(m, (-1.0, 1.0, -.28), (1.0, 1.0, -.2), .035, P_, 6); q = Mesh(); cushion(q, (-.3, 0, -.04), (.42, .32, .04), 'hide', .3, 4, 3); m.add(q, 0, (0, .68, -.24)); rod(m, (.2, .6, .35), (.86, 1.55, .74), .026, P_, 6); m.box((.14, .8, .27), (.28, .88, .4), P_); return m
def _brewvat():
    m = Mesh(); _hearthbase(m, .7, .44, .7); _mouth(m, .712, .24, .02, .38, 'window'); _arch(m, .64, .24, .02, .38, 'rock', 6, .09, .1); q = Mesh()
    with big(): limb(q, [(0, y, 0) for y in (.44, .6, .95, 1.3, 1.46, 1.54)], [.6, .74, .8, .77, .76, .82], I_, n=14)
    m.add(smooth(q)); ring(m, 0, 0, 1.0, 1.06, .8, .8, 'lead', 14, .012); disc(m, 0, 0, 1.47, .77, 'water', 14); ring(m, 0, 0, 1.5, 1.55, .79, .8, 'lead', 14, .03)
    with big(): limb(m, [(.7, .62, .1), (.85, .6, .1), (.93, .55, .1)], [.03, .03, .025], I_, n=5)
    rod(m, (-.2, 1.3, 0), (-.62, 2.2, .3), .025, P_, 6); m.box((-.25, 1.38, -.1), (-.12, 1.5, .1), P_)
    for s in (-1, 1): m.box((s * .3 - .16 if s < 0 else .2, 1.55, -.62), (-.1 if s < 0 else .62, 1.585, .3), P_) if s > 0 else None
    return m
def hay_bale():
    m = Mesh(); q = Mesh(); cushion(q, (-.6, 0, -.35), (.6, .6, .35), 'thatch', .12, 5, 4); m.add(q); rs = rnd('hay')
    for x in (-.3, .3): m.box((x - .018, .0, -.362), (x + .018, .606, .362), E_)
    for k in range(18): x, y, s = rs.uniform(-.55, .55), rs.uniform(.05, .55), rs.choice([-1, 1]); a = rs.uniform(-1, 1); rod(m, (x, y, s * .33), (x + .1 * a, y + rs.uniform(-.05, .08), s * .43), .009, 'thatch', 3)
    return m
def herb_rack():
    m = Mesh(); rs = rnd('herbs')
    for x in (-.6, .6): m.box((x - .035, 0, -.035), (x + .035, 1.82, .035), P_); m.box((x - .04, 0, -.24), (x + .04, .07, .24), P_); [rod(m, (x, .05, s * .2), (x, .42, s * .02), .02, P_, 4) for s in (-1, 1)]
    for y in (1.0, 1.7): rod(m, (-.68, y, 0), (.68, y, 0), .026, P_, 6)
    for y, n, mats in ((1.7, 6, ('foliage', 'heather', 'leaves')), (1.0, 5, ('thatch', 'foliage', 'heather'))):
        for k in range(n):
            x = -.48 + k * .96 / (n - 1); L = rs.uniform(.32, .46); q = Mesh(); r = rs.uniform(.07, .1); o = rs.uniform(-.03, .03)
            with big(): limb(q, [(x, y - .02, 0), (x, y - .1, 0), (x + o, y - .1 - L * .5, o), (x + o, y - .1 - L * .85, 0), (x + o, y - .1 - L, 0)], [.012, .025, r, r * 1.15, .02], mats[k % 3], n=7)
            m.add(smooth(q)); ring(m, x, 0, y - .115, y - .09, .024, .024, E_, 6, .008)
    return m
TRADES = dict(bread_oven=_oven, butcher_block=_block, tanning_vat=_tanvat, healer_cot=_cot, writing_desk=_desk, brewing_vat=_brewvat, stool=lambda: (lambda m: (_stool(m), m)[1])(Mesh()))
LIVES = dict(trunk_travel=_trunk, straw_pallet=_pallet, wanted_board=_wanted); SITES = dict(cupboard=_cupboard)

# ---- buildings ----
def _peg(m, x, y, z, r=.028): m.box((x - r, y - r, z), (x + r, y + r, z + .022), E_ if False else B_)
def wall_hole(mat, x0, x1, y0, y1, pane):
    m = Mesh(); m.box((-W, 0, -T), (x0, H, T), mat); m.box((x1, 0, -T), (W, H, T), mat); m.box((x0, y1, -T), (x1, H, T), mat)
    if y0 > 0: m.box((x0, 0, -T), (x1, y0, T), mat)
    f, p = .13, T + .06; e = min(W - .02, max(-x0, x1) + .2)
    m.box((x0 - .05, y0, -p), (x0 + f - .02, y1, p + .015), P_); m.box((x1 - f + .02, y0, -p), (x1 + .05, y1, p + .015), P_)
    m.box((x0 - .1, y1 - .1, -p), (x1 + .1, y1 + .06, p), P_)
    m.box((max(x0 - .2, -e), y1 - .07, T), (min(x1 + .2, e), y1 + .16, p + .085), P_)                                       # a heavy lintel, its ends out past the frame
    for x in (x0 + .03, x1 - .03): _peg(m, x, y1 + .045, p + .083)
    if y0 > 0:                                                                                                              # a sill on two brackets
        m.box((x0 - .1, y0 - .06, -p - .04), (x1 + .1, y0 + .09, p + .03), P_); m.box((max(x0 - .17, -e), y0 - .045, T), (min(x1 + .17, e), y0 + .035, p + .15), P_)
        for x in (x0 + .02, x1 - .02): m.box((x - .05, y0 - .24, T), (x + .05, y0 - .04, p + .02), P_); m.box((x - .045, y0 - .14, p), (x + .045, y0 - .04, p + .09), P_)
    if pane:
        m.poly([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], 'window', None, [(0, 1), (1, 1), (1, 0), (0, 0)]); w = x1 - x0
        for x in ((0,) if w < 1 else (-w / 6, w / 6)): m.box((x - .03, y0 + .05, -.045), (x + .03, y1 - .05, .05), P_)
        if y1 - y0 > .8: y = y0 + (y1 - y0) * .62; m.box((x0 + .08, y - .025, -.04), (x1 - .08, y + .025, .045), P_)
    return m
def shutters(m, x0, x1, y0, y1, z):
    for s, (a, b) in ((-1, (x0 - .47, x0 - .09)), (1, (x1 + .09, x1 + .47))):
        m.box((a, y0 - .02, z + .02), (b, y1 + .02, z + .06), P_); hx = b if s < 0 else a
        for y in (y0 + .12, y1 - .22): m.box((a + .02, y, z + .06), (b - .02, y + .1, z + .09), P_); m.box((min(hx, hx + s * .3), y + .03, z + .088), (max(hx, hx + s * .3), y + .07, z + .102), I_)
    return m
def _leaf(w, h, straps, both=True):                                          # boards, ledges behind, long strap hinges and nails in front, a ring to pull
    m = Mesh(); m.box((0, 0, -.035), (w, h, .035), P_)
    for y in (.22, h * .5 - .06, h - .36): m.box((.04, y, -.065), (w - .04, y + .14, -.035), P_)
    for y in ((.26, h - .32) if straps else ()):
        for z0, z1 in ((.034, .052), (-.08, -.064)): m.box((0, y, z0), (w * .52, y + .075, z1), I_); m.box((w * .5, y + .015, z0), (w * .82, y + .06, z1), I_)
        for k in range(4): x = .1 + k * w * .2; m.box((x - .017, y + .02, .05), (x + .017, y + .054, .066), I_)
    for z, s in ((.036, 1), (-.036, -1)):
        x, y = w - .14, h * .48; m.box((x - .04, y - .06, min(z, z + s * .012)), (x + .04, y + .08, max(z, z + s * .012)), I_)
        with big(): limb(m, [(x + .055 * math.cos(a), y - .045 + .055 * math.sin(a), z + s * .03) for a in np.linspace(1.6, 7.9, 9)], [.011] * 9, I_, n=4)
    return m
def door(): return _leaf(1.0, 2.1, True)
def door_leaf(w, h, studded):
    m = _leaf(w, h, True)
    if studded: [m.box((x - .018, y - .018, .034), (x + .018, y + .018, .055), I_) for x in np.linspace(.1, w - .1, 5) for y in (.12, .62, .82, 1.32, 1.52, h - .12)]
    else:
        for y in (.24, h - .42): m.box((.05, y - .03, .036), (w - .05, y + .13, .062), P_)
        n = np.array([-(h - .84), w - .24]) / math.hypot(h - .84, w - .24) * .06; a, b = np.array([.12, .38]), np.array([w - .12, h - .46]); q = [a + n, b + n, b - n, a - n]; m.poly([(*e, .06) for e in q], P_, (0, 1, -9), [(0, 0), (0, 1), (.06, 1), (.06, 0)]); [m.poly([(*e, .035), (*f_, .035), (*f_, .06), (*e, .06)], P_, (w / 2, h / 2, .05)) for e, f_ in zip(q, q[1:] + q[:1])]
    return m
def post():                                                                  # a corner post that widens at the head and stands on a stone
    m = Mesh(); m.box((-.19, .16, -.19), (.19, H, .19), P_); m.box((-.24, 0, -.24), (.24, .2, .24), S_)
    m.box((-.215, H - .5, -.215), (.215, H - .02, .215), P_)
    for s in (-1, 1): m.box((-.03, H - .3, s * .215 - .012), (.03, H - .24, s * .215 + .012), B_); m.box((s * .215 - .012, H - .38, -.03), (s * .215 + .012, H - .32, .03), B_)
    return m
def beam():                                                                  # the storey beam, with the ends of the joists showing under it
    m = Mesh(); m.box((-W, -.15, T), (W, .17, T + .26), P_)
    for k, x in enumerate((-.75, -.25, .25, .75)): d = rnd('j', k).uniform(-.02, .03); m.box((x - .075, -.32, T - .02), (x + .075, -.14, T + .19 + d), P_)
    return m
def ridge():                                                                 # two boards leaning on each other over the top of the slates, and a pole along the join
    m = Mesh(); a = math.atan(ROOF_RISE / CELL); top = _roof_th('slate') + .07
    for s in (1, -1):
        q = Mesh(); q.box((-W, -.03, -.01), (W, .03, .4), P_); q.deform(lambda P: np.stack([P[:, 0], P[:, 1] * math.cos(a) - P[:, 2] * math.sin(a), P[:, 2] * math.cos(a) + P[:, 1] * math.sin(a)], 1)); m.add(q, 0 if s > 0 else 180, (0, top, 0))
    r = Mesh(); limb(r, [(-W, top + .03, 0), (0, top + .035, 0), (W, top + .03, 0)], [.075] * 3, P_, n=7); m.add(smooth(r))
    for x in (-W + .001, W - .001): m.poly([(x, top - .3, -.25), (x, top - .3, .25), (x, top + .02, 0)], P_, (0, top, 0))
    return m
def ridge_thatch():                                                          # a cap of straw cut in points, held down with split hazel
    m = Mesh(); tv = _roof_th('thatch'); S = lambda z: tv - ROOF_RISE / CELL * abs(z); pr = [(0, .1), (.17, .13), (.42, .115)]; lift = [(z, S(z) + d - (.06 if z == 0 else 0)) for z, d in pr]; n = 4; low = lambda k: .66 if k % 2 else .75
    for s in (1, -1):
        for k in range(2 * n):
            xa, xb = -W + k * CELL / (2 * n), -W + (k + 1) * CELL / (2 * n); rows = [[(xa, y, s * z), (xb, y, s * z)] for z, y in lift]; za, zb = low(k), low(k + 1); rows.append([(xa, S(za) + .05, s * za), (xb, S(zb) + .05, s * zb)])
            for j, (r0, r1) in enumerate(zip(rows, rows[1:])): v = (0, .12, .3, .5); m.poly([r1[0], r1[1], r0[1], r0[0]], 'thatch', (0, -9, 0), [(xa / 3, v[j + 1] / 1.6), (xb / 3, v[j + 1] / 1.6), (xb / 3, v[j] / 1.6), (xa / 3, v[j] / 1.6)])
            m.poly([(xa, S(za) - .02, s * (za - .02)), (xb, S(zb) - .02, s * (zb - .02)), rows[-1][1], rows[-1][0]], 'thatch', ((xa + xb) / 2, S(.7), 0), [(xa / 3, .33), (xb / 3, .33), (xb / 3, .3), (xa / 3, .3)])
        g = lambda x, z: (x, S(z) + .125, s * z)
        for z in (.2, .5): limb(m, [g(-W, z), g(0, z), g(W, z)], [.02] * 3, P_, n=4)
        for k in range(n): x = -W + k * .5; limb(m, [g(x, .2), g(x + .25, .5)], [.016] * 2, P_, n=4); limb(m, [g(x + .25, .5), g(x + .5, .2)], [.016] * 2, P_, n=4)
    for x in (-W, W): p = [(x, y, z) for z, y in reversed(lift)] + [(x, y, -z) for z, y in lift[1:]]; c = (x, .1, 0); [m.poly([a, b, c], 'thatch', (0, .1, 0)) for a, b in zip(p, p[1:])]
    return m
_slope = roof_slope
def roof_slope(mat='slate', over_l=0., over_r=0., rise=None):                # as before, with rafters under the eave, a straw lip on thatch, and boards up the gable end
    m = _slope(mat, over_l, over_r, rise); rise = ROOF_RISE if rise is None else rise; th = .26 if mat == 'slate' else .45; d = np.array([0, rise, -CELL]); d /= np.linalg.norm(d); up = np.array([0, -d[2], d[1]]); eave = np.array([0, 0, W]) - d * .5; ridge_ = np.array([0, rise, -W])
    def along(x0, x1, a, b, lo, hi, mt):                                     # a timber laid up the slope: x0..x1 wide, from a to b, lo..hi off its underside
        q = Mesh(); L = np.linalg.norm(b - a); q.box((x0, lo, 0), (x1, hi, L), mt); m.add(q.deform(lambda P: a + P[:, [0]] * [1, 0, 0] + P[:, [1]] * up + P[:, [2]] * (b - a) / L))
    for x in (-.8, -.27, .27, .8): along(x - .055, x + .055, eave + d * .05, eave + d * .85, -.13, .01, P_)
    if mat == 'thatch':
        c = eave + up * th / 2
        for x0, x1 in ((-W - over_l, W + over_r),): a, b, e = eave - up * .03, eave - d * .09 + up * th * .45, eave + up * (th + .012) + d * .08; X = lambda x, p: (x, p[1], p[2]); m.poly([X(x0, a), X(x1, a), X(x1, b), X(x0, b)], 'thatch', c, [(x0 / 3, .2), (x1 / 3, .2), (x1 / 3, .1), (x0 / 3, .1)]); m.poly([X(x0, b), X(x1, b), X(x1, e), X(x0, e)], 'thatch', c, [(x0 / 3, .1), (x1 / 3, .1), (x1 / 3, 0), (x0 / 3, 0)]); [m.poly([X(x, a), X(x, b), X(x, e)], 'thatch', (0, *c[1:])) for x in (x0, x1)]
    for over, x in ((over_l, -W - over_l), (over_r, W + over_r)):
        if over: s = 1 if x > 0 else -1; a, b = sorted((x - s * .02, x + s * .07)); along(a, b, eave - d * .1, ridge_ + d * .06, th - .32, th + .06, P_)
    return m
def chimney():
    m = Mesh(); m.box((-.5, 0, -.5), (.5, .75, .5), S_)
    for a, b in (((-.5, -.5), (.5, -.5)), ((.5, -.5), (.5, .5)), ((.5, .5), (-.5, .5)), ((-.5, .5), (-.5, -.5))): m.poly([(a[0], .75, a[1]), (b[0], .75, b[1]), (b[0] * .82, .98, b[1] * .82), (a[0] * .82, .98, a[1] * .82)], S_, (0, .8, 0))
    m.box((-.41, .9, -.41), (.41, 2.5, .41), S_); m.box((-.5, 2.42, -.5), (.5, 2.55, .5), 'rock'); m.box((-.58, 2.55, -.58), (.58, 2.72, .58), S_); m.box((-.48, 2.72, -.48), (.48, 2.8, .48), 'rock'); _pots(m, 2.8, ((-.2, -.05), (.22, .06))); return m
def _pots(m, y, at):
    for x, z in at:
        q = Mesh(); limb(q, [(x, y - .02, z), (x, y + .08, z), (x, y + .34, z), (x, y + .37, z), (x, y + .43, z)], [.17, .15, .125, .16, .155], 'brick', n=8); m.add(smooth(q)); disc(m, x, z, y + .425, .15, 'dark', 8)
def chimney2(kind):
    m = Mesh()
    if kind == 'tall': m.box((-.48, 0, -.48), (.48, .9, .48), S_); m.box((-.4, .85, -.4), (.4, 4.1, .4), S_); m.box((-.48, 2.3, -.48), (.48, 2.42, .48), 'rock'); m.box((-.46, 4.0, -.46), (.46, 4.12, .46), 'rock'); m.box((-.55, 4.12, -.55), (.55, 4.36, .55), S_); _pots(m, 4.36, ((-.22, 0), (.22, .03)))
    else:
        for k in range(5): o = .07 * k * (1 if k < 3 else .4); w = .46 - .02 * k; m.box((-w + o, k * .68, -w - o * .5), (w + o, (k + 1) * .68 + .01, w - o * .5), 'brick')
        m.box((-.3, 3.22, -.5), (.54, 3.34, .33), 'brick'); m.box((-.42, 3.4, -.6), (.62, 3.58, .42), S_); _pots(m, 3.58, ((-.1, -.12), (.3, -.06)))
    return m
