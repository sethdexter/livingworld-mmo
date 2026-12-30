# How somebody sits a horse: two movements for people, "ride" (standing and walking) and "ride_trot", put into animations.json beside the rest.
#   python3 ride.py <animations.json> ...
# The figure's root is Saddle (0.82 m) above the ground; a round of either movement is a round of the horse's own steps.
import json,sys
import numpy as np
from math import sin,cos,pi,degrees,asin,atan2,radians
X=lambda a: np.array([[1,0,0],[0,cos(a),-sin(a)],[0,sin(a),cos(a)]]); Y=lambda a: np.array([[cos(a),0,sin(a)],[0,1,0],[-sin(a),0,cos(a)]]); Z=lambda a: np.array([[cos(a),-sin(a),0],[sin(a),cos(a),0],[0,0,1]])
def yxz(m): x=asin(max(-1,min(1,-m[1,2]))); return [round(degrees(v),2) for v in (x,atan2(m[0,2],m[2,2]),atan2(m[1,0],m[1,1]))]
def limb(way,face):                      # the turn that lays a limb, modelled hanging down, along `way`, with its front toward `face`
    d=-np.array(way,float); d/=np.linalg.norm(d); f=np.array(face,float); f-=d*(f@d); f/=np.linalg.norm(f); return np.stack([np.cross(d,f),d,f],1)
def leg(s,back=0):
    up=limb((s*.31,-.10,.15),(s*.35,.6,.8)); low=limb((s*.02,-1,-.06-back),(s*.28,0,1)); return yxz(up),yxz(up.T@low)
def pose(lean,bob,roll,nod,hand,back=0):
    p=dict(root=dict(rot=[0,0,0],pos=[0,round(.07+bob,3),0]),body=[lean,0,roll],head=[nod,0,-roll*.7],arm_l=[-30-lean+hand,0,2],arm_r=[-30-lean+hand,0,-2],forearm_l=[-58-hand*1.4,0,-20],forearm_r=[-58-hand*1.4,0,20])
    for s,n in ((1,'l'),(-1,'r')): p['leg_'+n],p['shin_'+n]=leg(s,back)
    return p
r=lambda i,k=1: sin(2*pi*i*k/8)
CLIPS=dict(ride=dict(length=2.4,loop=True,note='astride a horse, reins in both hands: swaying with its walk',poses=[pose(3+1.2*r(i,2),.010*r(i,2),1.6*r(i),-1-1.0*r(i,2),2.0*r(i,2)) for i in range(8)]),
  ride_trot=dict(length=.6,loop=True,note='astride a trotting horse: leaning in, up and down with it',poses=[pose(13+2*r(i,2),.03+.035*r(i,2),1.0*r(i),-9-1.5*r(i,2),3*r(i,2),.12) for i in range(8)]))
if __name__=='__main__':
    for f in sys.argv[1:]:
        was=open(f).read(); d=json.loads(was); d['families']['human']['clips'].update(CLIPS); s=json.dumps(d,indent=1); open(f,'w').write(s+('\n' if was.endswith('\n') else '')); print(f,len(was),len(s))
