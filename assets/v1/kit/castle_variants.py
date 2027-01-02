from pathlib import Path
import sys

kitdir = Path(__file__).resolve().parent
sys.argv = ['castle', kitdir/'build_kit.py', kitdir, kitdir/'kit.json', kitdir/'castle_variants.jpg']
exec((kitdir/'castle.py').read_text().split('pieces = {')[0])


def panel(style):
    m = Mesh()
    heights = [0,.4,.8,1.2,1.6,2,2.4,2.8,3.1,3.36,3.6]
    for a,b in zip(heights, heights[1:]):
        gap = 0
        if style == 'postern' and a < 2.4:
            gap = .6 if a < 2 else .42
        if style == 'slit' and 1.6 <= a < 2.8:
            gap = .09
        if style == 'breach' and a >= 1.2:
            gap = .23 + (a-1.2)*.27
        if gap:
            course(m,-1,-gap,a,b,count=1)
            course(m,gap,1,a,b,count=1)
        else:
            course(m,-1,1,a,b,.44 if a>=3.36 else .41)
    if style == 'buttress':
        for i in range(8):
            course(m,-.32,.32,i*.4,(i+1)*.4,.28-i*.02,.54,1)
    if style == 'covered':
        for x in (-.86,.86):
            for z in (-.32,.32):
                m.box((x-.06,3.6,z-.06),(x+.06,5,z+.06),'blackoak')
        for s in (-1,1):
            slab_roof = [(0,5.45),(.69*s,4.95),(.69*s,5.08),(0,5.58)]
            for i in range(4):
                a,b = slab_roof[i], slab_roof[(i+1)%4]
                m.poly([(-1,*a[::-1]),(1,*a[::-1]),(1,*b[::-1]),(-1,*b[::-1])],'slate',(0,5.25,.3*s))
    if style == 'plain':
        course(m,-1,1,3.6,4,.14,.28)
    elif style != 'breach':
        battlements(m,2,3.6)
    return m


sheet = Mesh()
catalog = json.loads(manifest.read_text())
for i,style in enumerate(['plain','slit','buttress','postern','covered','breach']):
    mesh = panel(style)
    name = 'castle_wall_' + style
    filename = 'prop_' + name + '.gltf'
    assert 0 < mesh.tris() < 6000
    mesh.write(out/filename)
    shutil.copy2(out/filename, out.parents[2]/'godot/kit'/filename)
    catalog['props'][name] = dict(file=filename,description='2 m castle wall, 3.6 m walk, '+style,triangles=mesh.tris())
    sheet.add(mesh,18,((i%3-1)*3.2, 6 if i<3 else 0,0))
render(sheet,preview,size=(920,980),yaw=0,pitch=16,bg=(104,116,109))
manifest.write_text(json.dumps(catalog,indent=1,ensure_ascii=False),encoding='utf-8')
scene = Mesh()
scene.add(gate(),0,(0,0,0))
for s in (-1,1):
    scene.add(tower(1.5,6,12),0,(s*10.5,0,0))
    for j,style in enumerate(['slit','covered','buttress']):
        scene.add(panel(style),0,(s*(4+2*j),0,0))
render(scene,out/'castle_line.jpg',size=(1200,470),yaw=12,pitch=17,bg=(112,127,119))
