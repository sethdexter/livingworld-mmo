"""Build two-metre corner modules and three editable castle enclosures."""
from pathlib import Path
import sys
import base64
from functools import cache

kitdir = Path(__file__).resolve().parent
sys.argv = ['castle', kitdir/'build_kit.py', kitdir, kitdir/'kit.json', kitdir/'angles.jpg']
exec((kitdir/'castle.py').read_text().split('pieces = {')[0])
game = out.parents[2]/'godot'
parts = {}


def corner(turn):
    result = Mesh()
    for side in (-1,1):
        m = Mesh()
        for i in range(9):
            course(m,-1,1,i*.4,(i+1)*.4)
        battlements(m,2,3.6)
        # Keep the outer socket square and shear the inner end to the shared bisector.
        def mitre(p):
            p[:,0] = np.clip(p[:,0],-1,1)
            p[:,0] += p[:,2]*math.tan(math.radians(turn/2))*(1-side*p[:,0])/2
            return p
        m.deform(mitre)
        angle = turn if side==1 else 0
        t = math.radians(angle)
        result.add(m,angle,(side*math.cos(t),0,-side*math.sin(t)))
    return result


for angle in (30,45,60,90,120):
    for sign in (-1,1):
        key='castle_joint_'+('in_' if sign<0 else 'out_')+str(angle)
        parts[key]=corner(angle*sign)

for style in ('oriel','loggia','chapel'):
    m=Mesh()
    for i in range(-1,2):
        t=math.radians(i*45)
        bay=Mesh()
        for j in range(9):
            if 2<=j<7 and style!='loggia':
                for side in (-1,1):
                    course(bay,side*.76-.24,side*.76+.24,j*.4,(j+1)*.4,.16,count=1)
                bay.box((-.52,j*.4,-.04),(.52,(j+1)*.4,.04),'window')
            elif style!='loggia' or j in (0,8):
                course(bay,-1,1,j*.4,(j+1)*.4,.16)
        for x in (-.95,.95):
            bay.box((x-.05,0,-.18),(x+.05,3.6,.18),'blackoak')
        bay.deform(lambda p: np.column_stack((p[:,0]*(1+p[:,2]*math.tan(math.pi/8)),p[:,1],p[:,2])))
        r=1/math.tan(math.pi/8)
        m.add(bay,i*45,(r*math.sin(t),0,r*math.cos(t)))
        for y,h,mat in [(0,0,'blackoak'),(3.6,2.6 if style=='chapel' else 1.1,'slate')]:
            m.poly([(-1.1*math.cos(t)+r*math.sin(t),y,r*math.cos(t)+1.1*math.sin(t)),
                    (1.1*math.cos(t)+r*math.sin(t),y,r*math.cos(t)-1.1*math.sin(t)),(0,y+h,0)],mat,(0,y-1,0))
    parts['castle_bay_'+style]=m

def export(models):
    for path in (manifest,game/'kit/kit.json'):
        db=json.loads(path.read_text(encoding='utf-8'))
        for name,m in models.items():
            assert 0<m.tris()<6000
            filename='prop_'+name+'.gltf'
            m.write(path.parent/filename)
            db['props'][name]=dict(file=filename,description=name.replace('_',' '),triangles=m.tris())
        path.write_bytes(json.dumps(db,indent=1,ensure_ascii=False).encode('utf-8'))
    
@cache
def existing(name):
    doc=json.loads((game/'kit'/('prop_'+name+'.gltf')).read_text())
    data=base64.b64decode(doc['buffers'][0]['uri'].split(',')[1])
    def read(i):
        a=doc['accessors'][i]
        v=doc['bufferViews'][a['bufferView']]
        return np.frombuffer(data,dtype={5126:'<f4',5123:'<u2',5125:'<u4'}[a['componentType']],offset=v.get('byteOffset',0),count=a['count']*{'VEC3':3,'VEC2':2,'SCALAR':1}[a['type']]).reshape(a['count'],-1)
    model=Mesh()
    for prim in doc['meshes'][0]['primitives']:
        d=model._p(doc['materials'][prim['material']]['name'])
        for key,attr in [('pos','POSITION'),('nrm','NORMAL'),('uv','TEXCOORD_0')]:
            d[key]=list(read(prim['attributes'][attr]))
        d['idx']=read(prim['indices']).flatten().tolist()
    return model


def assemble(title,points,buildings,extras=(),entrance="gate"):
    layout=[]
    def place(name,x,z,y=0,yaw=0):
        layout.append(('castle_'+name,(x,y,z),yaw))

    points=np.array(points,float).reshape(-1,2)
    edges=np.roll(points,-1,axis=0)-points
    lengths=np.linalg.norm(edges,axis=1)
    headings=np.degrees(np.arctan2(-edges[:,1],edges[:,0]))
    for i,((x,z),distance,yaw) in enumerate(zip(points,lengths,headings)):
        turn=round((yaw-headings[i-1]+180)%360-180,5)
        joint='joint_'+('in_' if turn<0 else 'out_')+str(int(abs(turn)))
        assert 'castle_'+joint in parts and abs(turn-round(turn))<.001
        place(joint,x,z,0,yaw-turn)
        step=edges[i]/distance
        assert abs(distance-round(distance))<.001 and int(round(distance))%2==0
        for j in range(2,round(distance),2):
            px,pz=points[i]+j*step
            if i==0 and abs(j-distance/2)<3:
                if j==distance/2:
                    place(entrance,px,pz,0,yaw)
                continue
            style=['wall_plain','wall_slit','wall_buttress','wall_covered','wall'][j//2%5]
            place(style,px,pz,0,yaw)
        if i==0:
            assert round(distance)%4==0
    for x,z,turn,levels,bays in buildings:
        t=math.radians(turn)
        def local(name,u,v,h=0,rotation=0):
            place(name,x+u*math.cos(t)+v*math.sin(t),z-u*math.sin(t)+v*math.cos(t),h,turn+rotation)
        for u in range(1-bays,bays,2):
            for k in range(levels):
                style='door' if k==0 and u==1 else 'banner' if abs(u)==3 and k%2 else 'twin'
                local('hall_'+style,u,3,k*3.6)
                local('hall_lancet',u,-3,k*3.6,180)
            for slope in (1,2,3):
                local('roof_'+str(slope),u,0,levels*3.6)
        for s in (-1,1):
            local('gable',s*bays,0,levels*3.6,s*90)
            for v in (-2,0,2):
                for k in range(levels):
                    local('hall_ashlar',s*bays,v,k*3.6,s*90)
            local('spire_high' if levels>=4 else 'spire',s*bays,-2.5,0,s*90)
            local('balcony_open',s,3.88,3.6)
        local('bay_'+['loggia','oriel','chapel'][levels%3],0,2.0,(levels-1)*3.6)
    for item in extras:
        place(*item)
    write_scene(title,layout)

def write_scene(title,layout,pitch=32,yaw=28):
    files=sorted(set(n for n,_,_ in layout))
    lines=['[gd_scene format=3]']
    for i,n in enumerate(files):
        assert (game/'kit'/('prop_'+n+'.gltf')).is_file(),n
        lines.append(f'[ext_resource type="PackedScene" path="res://kit/prop_{n}.gltf" id="m{i}"]')
    lines.append(f'[node name="{title}" type="Node3D"]')
    scene=Mesh()
    for i,(name,(x,y,z),yaw) in enumerate(layout):
        lines.extend([f'[node name="{name}_{i}" parent="." instance=ExtResource("m{files.index(name)}")]',
                      f'position = Vector3({x}, {y}, {z})',f'rotation = Vector3(0, {math.radians(yaw)}, 0)'])
        if pitch is not None:
            scene.add(existing(name),yaw,(x,y,z))
    (game/('Castle'+title+'.tscn')).write_text('\n'.join(lines)+'\n')
    if pitch is None:
        return
    render(scene,out/(title+'.jpg'),size=(1050,950),yaw=yaw,pitch=pitch,bg=(128,140,130))


d=6*math.sqrt(2)
h=10*math.sqrt(3)
if __name__=='__main__':
    export(parts)
    assemble('Octagon',[(-12,8+d),(12,8+d),(12+d,8),(12+d,-8),(12,-8-d),(-12,-8-d),(-12-d,-8),(-12-d,8)],
             [(0,-9,0,4,8),(-11,1,45,2,5),(11,1,-45,3,5)])
    assemble('Hook',[(-20,16),(0,16),(0,6),(20,6),(20,-16),(-20,-16)],
             [(-13,1,90,5,9),(5,-10,0,3,10),(11,0,-30,2,4)])
    assemble('Hexagon',[(-10,h),(10,h),(20,0),(10,-h),(-10,-h),(-20,0)],
             [(0,-10,0,5,7),(10,0,-60,3,6),(-10,0,60,2,6),(0,8,0,2,4)])
    sheet=Mesh()
    for i,angle in enumerate((30,45,60,90,120)):
        for sign,tag in ((1,'out'),(-1,'in')):
            part=parts['castle_joint_'+tag+'_'+str(angle)]
            sheet.add(part,-sign*angle/2,((i-2)*6,0,sign*4))
    for i,style in enumerate(('oriel','loggia','chapel')):
        sheet.add(parts['castle_bay_'+style],0,((i-1)*8,0,10))
    render(sheet,out/'angle_kit.jpg',size=(1400,900),yaw=0,pitch=38,bg=(128,140,130))

