from pathlib import Path
import sys
kind=sys.argv[1]
source=Path(__file__).with_name('residence.py').read_text()
exec(source.split('for name,m in parts.items():')[0])
exec(source[source.index('import base64'):source.index('files=sorted')])
original=layout
layout=[]
for group,name,(x,y,z),turn in original:
    if group=='Roof':
        y+=7.2 if kind=='Crown' else 3.6
    if group=='Gardens' and kind!='Crown':
        continue
    if group=='Bridges' and kind!='Crown' and y>=7:
        continue
    if name.startswith('castle_spire'):
        if kind=='West' and x>0:
            name='castle_tower' if y==0 else 'castle_spire_small'
        if kind=='Twins' and group=='Keep':
            name='castle_spire_high'
    layout.append((group,name,(x,y,z),turn))
    if name.startswith('castle_hall_') and group=='Apartments' and y==3.6:
        for level in range(2,4 if kind=='Crown' else 3):
            put('Upper','hall_banner' if abs(x)==3 else 'hall_lancet' if level==2 else 'hall_twin',x,z,level*3.6,turn)
for s in (-1,1):
    if kind=='Twins':
        put('Keep','spire_high',s*8,6)
        for z in (-1,1,3,5):
            put('Bridges','skywalk',s*8,z,10.8,90)
        for x in (1,3,5,7):
            put('Bridges','skywalk',s*x,6,10.8)
            put('Yard','hall_arcade',s*x,6)
            put('Yard','parapet',s*x,6,3.6)
        for z in (-1,3,7):
            put('Yard','garden',s*13,z)
            put('Yard','heather_bush',s*13,z,.33)
    if kind=='West':
        for z in range(-1,12,2):
            for h in (0,3.6,7.2):
                put('WestWing','hall_twin',-14,z,h,90)
                put('WestWing','hall_banner',-10,z,h,-90)
            for slope in (1,2,3):
                put('WestWing','roof_'+str(slope),-12,z,10.8,90)
        for x in (-14,-10):
            put('WestWing','spire' if x==-10 else 'spire_high',x,12)
        for x in range(-9,10,2):
            put('Yard','hall_arcade',x,4)
            put('Yard','parapet',x,4,3.6)
        for z in (-6,2,10):
            put('Yard','tree_oak_gnarled',12,z)
        break
    if kind=='Crown':
        for x in (1,3,5,7):
            put('Upper','balcony_open',s*x,-1.1,10.8)
        put('Upper','spire_small',s*4,-11,12.6)
        put('Upper','spire_small',s*6,-5,12.6)
files=sorted(set(n for _,n,_,_ in layout))
exec(source[source.index("lines=['[gd_scene"):source.index("(game/'CastleCourt.tscn')")])
model=Mesh()
for i,(group,name,pos,angle) in enumerate(layout):
    x,y,z=pos
    scale=1
    if name.startswith('castle_spire'):
        scale={'Crown':1.43,'Twins':1.28,'West':1.55}[kind]
        if kind=='West' and x>0:
            scale=1
        if name=='castle_spire_high' and group=='Keep':
            scale+=.25
    if scale!=1:
        lines[lines.index(f'[node name="{name}_{i}" parent="{group}" instance=ExtResource("m{files.index(name)}")]')+2]+=f'\nscale = Vector3(1, {scale}, 1)'
    mesh=existing(name)
    if scale!=1:
        stretched=Mesh()
        stretched.add(mesh)
        for d in stretched.prims.values():
            for p in d['pos']:
                p[1]*=scale
        mesh=stretched
    model.add(mesh,angle,pos)
assert all((game/'kit'/('prop_'+name+'.gltf')).exists() for name in files)
(game/('Castle'+kind+'.tscn')).write_text('\n'.join(lines)+'\n')
render(model,out/(kind+'.jpg'),size=(1050,1100),yaw=24,pitch=25,bg=(119,132,126))
