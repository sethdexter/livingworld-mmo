"""Adds the three cattle sheds to the kit's kit.json, with their far-away stand-ins.
usage: byres.py <build_kit.py> <textures_dir> <godot/kit dir>"""
import sys, os, json, re
src, tex, out = sys.argv[1:4]
code = open(src).read(); code = code[:code.index("os.makedirs(os.path.join(OUT, 'textures')")]
sys.argv = ['kit', tex, out]; exec(compile(code, src, 'exec'))

def byre(nx):
    """Open to the front, boarded behind and at the ends, thatched: a rail between every two stalls, and no loft."""
    P = []
    def add(piece, x, y, z, rot, stage, storey): P.append(dict(piece=piece, x=x, y=y, z=z, rot_y=rot, stage=stage, storey=storey))
    xs = [-nx + 1 + 2 * i for i in range(nx)]; nz = 2; zs = [-1, 1]
    for x in xs:
        for z in zs: add('floor_plank', x, 0, z, 0, 'floor', 0)
    for gx in range(-nx, nx + 1, 2):
        for gz in (-nz, 0, nz):
            if abs(gx) == nx or gz: add('post_oak', gx, 0, gz, 0, 'frame', 0)
    for x in xs: add('beam_oak', x, H, nz, 0, 'frame', 0); add('brace_oak_knee', x, H, nz, 0, 'frame', 0); add('beam_oak', x, H, -nz, 180, 'frame', 0)
    for z in zs: add('beam_oak', nx, H, z, 90, 'frame', 0); add('beam_oak', -nx, H, z, -90, 'frame', 0)
    for x in xs: add('partition_plank', x, 0, -nz, 180, 'walls', 0)
    add('partition_plank', nx, 0, -1, 90, 'walls', 0); add('partition_plank', -nx, 0, -1, -90, 'walls', 0)
    for gx in range(-nx + 2, nx, 2): add('fence_plank', gx, 0, -1, 90, 'walls', 0)
    for x in xs:
        a = '_end_l' if x == xs[0] else '_end_r' if x == xs[-1] else ''; b = '_end_r' if x == xs[0] else '_end_l' if x == xs[-1] else ''
        add('roof_thatch_slope' + a, x, H, 1, 0, 'roof', 1); add('roof_thatch_slope' + b, x, H, -1, 180, 'roof', 1)
    for x in (-nx, nx): add('gable_timber', x, H, 1, 90, 'roof', 1); add('gable_timber', x, H, -1, -90, 'roof', 1)
    for x in xs: add('roof_ridge_thatch', x, H + ROOF_RISE, 0, 0, 'roof', 1)
    F = []
    def put(prop, x, z, rot): F.append(dict(prop=prop, x=round(x, 2), y=0, z=round(z, 2), rot_y=rot, storey=0))
    for x in xs: put('trough', x, -nz + 0.42, 0)
    put('hay_bale', nx - 0.75, nz - 0.6, 0)
    if nx > 2: put('hay_bale', nx - 0.7, nz - 1.55, 90)
    return P, F

path = os.path.join(out, 'kit.json'); raw = open(path).read(); kit = json.loads(raw)
for name, nx, seed in (('byre_small', 2, 151), ('byre', 3, 153), ('byre_long', 4, 155)):
    P, F = byre(nx); make_plan = lambda **_: P
    assert all(q['piece'] in kit['pieces'] for q in P) and all(q['prop'] in kit['props'] for q in F)
    lod = build_lod(dict(nx=nx, open_ground=True)); lod.write(os.path.join(out, f'lod_{name}.gltf'))
    kit['plans'][name] = dict(cells_x=nx, cells_z=2, storeys=['timber'], roof='thatch', half_x=nx, half_z=2, roof_y=H, pieces=len(P), triangles=assemble(P).tris(), example_seed=seed,
                              lod_file=f'lod_{name}.gltf', lod_triangles=lod.tris(), placements=P, furnish=F)
    n = {}
    for q in P: n[q['piece']] = n.get(q['piece'], 0) + 1
    print(name, len(P), n)
json.dump(kit, open(path, 'w'), indent=1 if raw[1] == '\n' and raw[2:4] != '  ' else 2 if raw[1] == '\n' else None)
