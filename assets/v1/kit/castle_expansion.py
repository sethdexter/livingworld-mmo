"""Additional interchangeable castle fronts, passages and courtyard buildings."""
from castle_angles import Mesh, course, prism, battlements, assemble, export, render, out
import math

pieces={}


def part(name):
    m=Mesh()
    pieces['castle_'+name]=m
    return m


def canopy(m,y,rise,material):
    for s in (-1,1):
        m.poly([(-1,y,0),(1,y,0),(1,y-rise,s*1.25),(-1,y-rise,s*1.25)],material,(0,y-2,0))
    m.box((-1,y-.08,-.08),(1,y+.08,.08),'blackoak')


for style in ('cloister','bridge','market','hoarding'):
    m=part(style)
    m.box((-1,-.17,-1),(1,0,1),'blackoak')
    for s in (-1,1):
        for x in (-.91,.91):
            m.box((x-.075,0,s*.8-.075),(x+.075,2.7,s*.8+.075),'blackoak')
        m.box((-1,2.55,s*.8-.09),(1,2.72,s*.8+.09),'blackoak')
        if style in ('bridge','hoarding'):
            m.box((-1,0,s*.8-.07),(1,.93,s*.8+.07),'blackoak')
            for x in (-.5,0,.5):
                m.box((x-.045,.93,s*.8-.055),(x+.045,2.6,s*.8+.055),'blackoak')
        if style=='hoarding':
            m.box((-1,1.4,s*.8-.08),(1,2.55,s*.8+.08),'blackoak')
        if style=='cloister':
            for x in (-.9,.9):
                for i in range(3):
                    w=.13+i*.085
                    course(m,x-w,x+w,1.95+i*.2,2.15+i*.2,.19,s*.8,1)
                course(m,x-.17,x+.17,0,1.95,.17,s*.8,1)
    canopy(m,3.62,.95,'awning_green' if style=='market' else 'slate')

for style in ('bell','beacon','lantern','pinnacle'):
    m=part(style)
    for i in range(3):
        course(m,-1,1,i*.36,(i+1)*.36,1)
    for x in (-.83,.83):
        for z in (-.83,.83):
            m.box((x-.085,1.08,z-.085),(x+.085,3.45,z+.085),'blackoak')
    if style=='bell':
        prism(m,0,0,.65,1.64,2.8,'lead',12,.32)
        prism(m,0,0,.73,1.55,1.72,'lead',12,.65)
        prism(m,0,0,.09,1.29,1.59,'lead')
        m.box((-.1,2.75,-.92),(.1,3.04,.92),'blackoak')
    if style=='lantern':
        m.box((-.78,1.1,-.78),(.78,3.34,.78),'window')
        for y in (1.3,2.25,3.23):
            m.box((-.9,y,-.9),(.9,y+.09,.9),'blackoak')
    if style=='beacon':
        prism(m,0,0,.39,1.1,1.85,'iron',8,.75)
        prism(m,0,0,.62,1.85,2.65,'window',8,.04)
        battlements(m,2,3.52)
    if style=='pinnacle':
        prism(m,0,0,1.18,1.08,3.4,'cliff',8,.98)
    m.box((-1.1,3.35,-1.1),(1.1,3.52,1.1),'blackoak')
    if style!='beacon':
        tip=8.6 if style=='pinnacle' else 5.9
        prism(m,0,0,1.63,3.52,tip,'slate',4,.045)
        prism(m,0,0,.07,tip,tip+.75,'lead')

for style in ('barbican','portcullis','procession'):
    m=part(style)
    for s in (-1,1):
        for i in range(12):
            w=1.5 if i<7 else 1.23 if i==7 else .86 if i==8 else .44 if i==9 else 0
            course(m,min(s*w,s*3),max(s*w,s*3),i*.4,(i+1)*.4,.83)
        m.box((s*2.22-.39,1.65,.84),(s*2.22+.39,4.43,.9),'awning_red')
        m.box((s*2.22-.055,1.75,.91),(s*2.22+.055,4.4,.94),'linen')
        m.box((s*2.22-.35,3.54,.91),(s*2.22+.35,3.65,.94),'linen')
        if style=='barbican':
            prism(m,s*2.35,.72,.95,0,6.2,'cliff',8)
            prism(m,s*2.35,.72,1.18,6.2,9.4,'slate',8,.02)
        if style=='procession':
            m.box((s*1.48-.09,0,-.17),(s*1.48+.09,2.8,2.35),'blackoak')
    if style=='portcullis':
        for x in range(-6,7):
            m.box((x*.22-.035,.02,-.04),(x*.22+.035,4,.04),'lead')
        for y in (.4,1.45,2.5):
            m.box((-1.5,y,-.06),(1.5,y+.09,.06),'blackoak')
    if style=='procession':
        m.box((-1.62,2.8,.7),(1.62,2.94,2.48),'awning_red')
    battlements(m,6,4.8)

for style in ('rose','shutter','timber','arrow','balustrade'):
    m=part(style)
    for i in range(9):
        if style=='balustrade' and i>=2:
            break
        if 2<=i<7:
            gap=.12 if style=='arrow' else .61
            for s in (-1,1):
                course(m,min(s*gap,s),max(s*gap,s),i*.4,(i+1)*.4,.22,count=1)
            if style!='arrow':
                m.box((-gap,i*.4,-.04),(gap,(i+1)*.4,.04),'window')
        else:
            course(m,-1,1,i*.4,(i+1)*.4,.22)
    if style=='rose':
        for i in range(8):
            t=i*math.pi/8
            x,z=math.cos(t)*.59,math.sin(t)*.59
            m.poly([(-x,1.8-z,.08),(x,1.8+z,.08),(x-.07*z,1.8+z+.07*x,.08),(-x-.07*z,1.8-z+.07*x,.08)],'blackoak',(0,1.8,0))
    if style=='shutter':
        for s in (-1,1):
            m.box((s*.77-.19,.76,.23),(s*.77+.19,2.82,.31),'awning_green')
    if style=='timber':
        for y in (.78,1.8,2.78,3.5):
            m.box((-1,y-.065,.22),(1,y+.065,.35),'blackoak')
        for x in (-.92,0,.92):
            m.box((x-.07,0,.2),(x+.07,3.6,.36),'blackoak')
    if style=='balustrade':
        for x in range(-4,5):
            prism(m,x*.22,0,.072,.8,1.4,'cliff')
        course(m,-1,1,1.4,1.56,.26)



def row(name,x,z,count,y=0,yaw=0):
    t=math.radians(yaw)
    return [(name,x+2*i*math.cos(t),z-2*i*math.sin(t),y,yaw) for i in range(count)]


def block(topping,x,z,levels):
    items=[]
    for level in range(levels):
        for side in (-1,1):
            for u in (-1,1):
                items.append(('timber' if level%2 else 'rose',x+u,z+side*2,level*3.6,90-90*side))
                items.append(('arrow',x+side*2,z+u,level*3.6,90*side))
    for u in (-1,1):
        for v in (-1,1):
            items.append(('floor_blackoak',x+u,z+v,levels*3.6))
    items.append((topping,x,z,levels*3.6))
    return items


if __name__=='__main__':
    import numpy as np
    for mesh in pieces.values():
        for d in mesh.prims.values():
            assert np.isfinite(d['nrm']).all() and np.isfinite(d['pos']).all()
    export(pieces)
    sheet=Mesh()
    for i,m in enumerate(pieces.values()):
        sheet.add(m,20,((i%4-1.5)*7,0,(i//4)*10))
    render(sheet,out/'court_modules.jpg',size=(1360,1480),yaw=0,pitch=51,bg=(130,142,136))
    d=math.sqrt(2)*6
    from tower_rooms import high_cross
    high_cross()
    assemble('Crescent',[(-12,12+d),(12,12+d),(12+d,12),(12+d,-4),(12,-4-d),(-12,-4-d),(-12-d,-4),(-12-d,12)],
             [(-12,1,45,4,6),(0,-6,0,3,7),(12,1,-45,2,6)],
             row('market',-7,12,8)+row('cloister',-7,8,8)+block('beacon',-13,11,2)
             +block('bell',13,11,1),'procession')
    assemble('Fork',[(-8,20),(8,20),(8,8),(22,8),(22,-14),(-22,-14),(-22,8),(-8,8)],
             [(0,-7,0,5,7),(-15,-3,90,2,7),(15,-3,-90,4,7)],
             block('pinnacle',-5,10,2)+block('pinnacle',5,10,2)
             +row('bridge',-2,10,3,7.2)+row('market',-5,1,6),'barbican')
    assemble('Lantern',[(-16,16),(16,16),(16,0),(8,0),(8,-18),(-8,-18),(-8,0),(-16,0)],
             [(0,-8,90,5,7),(-10,7,0,2,4),(10,7,0,2,4)],
             block('lantern',-5,-6,3)+block('lantern',5,-6,3)
             +row('cloister',-3,10,4)+row('balustrade',-3,10.8,4,3.6),'procession')

