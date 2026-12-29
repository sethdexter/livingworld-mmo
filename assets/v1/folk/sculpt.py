# Soft-form sculpting kit: every part is layers of distance functions; the surface is cut out of them, thinned to a game mesh,
# unwrapped, and painted texel by texel from the full sculpt (folds, creases, worn edges, stitches), like the project's paintings.
import numpy as np, json, base64
from scipy.ndimage import map_coordinates, distance_transform_edt
from skimage.measure import marching_cubes
from PIL import Image
from scipy.interpolate import PchipInterpolator
import fast_simplification, xatlas
import os; TEX=os.environ.get('TEX','/mnt/project-files/livingworld-mmo/assets/v1/textures/')
_L=np.random.default_rng(7).random((32,32,32)).astype(np.float32)
A=lambda *v: np.array(v,np.float32)
def noise(P,f,s=0.):
    q=P*f+s*3.7+100; return map_coordinates(_L,(q%32).T,order=1,mode='grid-wrap')*2-1
def fbm(P,f,s=0.): return (noise(P,f,s)+.5*noise(P,f*2.1,s+1)+.25*noise(P,f*4.3,s+2))/1.75
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def smin(k,*ds):
    d=ds[0]
    for e in ds[1:]:
        h=np.clip(.5+.5*(e-d)/k,0,1); d=e+(d-e)*h-k*h*(1-h)
    return d
def smax(k,a,b): return -smin(k,-a,-b)
def ell(P,c,r,rot=None):
    q=P-A(*c)
    if rot is not None: q=q@R(*rot)
    r=A(*r); k=np.linalg.norm(q/r,axis=1); k2=np.linalg.norm(q/(r*r),axis=1); return k*(k-1)/np.maximum(k2,1e-6)
def R(x,y,z):
    x,y,z=np.radians([x,y,z]); c,s=np.cos,np.sin
    return (np.array([[c(z),-s(z),0],[s(z),c(z),0],[0,0,1]])@np.array([[c(y),0,s(y)],[0,1,0],[-s(y),0,c(y)]])@np.array([[1,0,0],[0,c(x),-s(x)],[0,s(x),c(x)]])).astype(np.float32)
def cap(P,a,b,ra,rb=None):
    rb=ra if rb is None else rb; a,b=A(*a),A(*b); v=b-a; t=np.clip((P-a)@v/(v@v),0,1)
    return np.linalg.norm(P-a-t[:,None]*v,axis=1)-(ra+(rb-ra)*t)
def chain(P,pts,k=.012): return smin(k,*[cap(P,p[:3],q[:3],p[3],q[3]) for p,q in zip(pts,pts[1:])])
def box(P,c,h,r=.01,rot=None):
    q=P-A(*c)
    if rot is not None: q=q@R(*rot)
    q=np.abs(q)-(A(*h)-r); return np.linalg.norm(np.maximum(q,0),axis=1)+np.minimum(q.max(1),0)-r
def lathe(P,prof,fold=None):          # prof rows: y, rx, rz, centre z. fold(theta,y,P) -> how far the cloth stands out
    pr=np.array(sorted(prof),np.float32); y=P[:,1]; ty=np.linspace(pr[0,0],pr[-1,0],300); tab=PchipInterpolator(pr[:,0],pr[:,1:],axis=0)(ty); g=lambda i: np.interp(y,ty,tab[:,i-1]).astype(np.float32)
    rx,rz,z=g(1),g(2),P[:,2]-g(3); th=np.arctan2(P[:,0]/rx,z/rz)
    k=np.sqrt((P[:,0]/rx)**2+(z/rz)**2); d=(k-1)*np.minimum(rx,rz)
    if fold is not None: d=d-fold(th,y,P)
    return np.maximum(d*.9,np.maximum(pr[0,0]-y,y-pr[-1,0]))
def folds(n,s,amp,sharp=.6):          # gathers that wander, not a regular pleat
    def f(th,y,P):
        w=th*n+2.2*noise(np.stack([np.cos(th)*2,y*3,np.sin(th)*2],1),1.,s)+s
        v=np.sin(w); return amp(y)*(np.sign(v)*np.abs(v)**sharp)*(.65+.5*noise(np.stack([np.cos(th)*3,y*.5,np.sin(th)*3],1),1.3,s+5))
    return f
def ragged(th,s,a=.03):                # torn hem: long bites and small tatters
    c=np.stack([np.cos(th),np.sin(th),th*0],1)
    return a*(1.3*noise(c,2.6,s)+.9*np.abs(noise(c,7,s+1))+.5*noise(c,15,s+2))
def front(sdf,x,y,z0=.7,back=False):   # where the surface is met coming from the front (or the back)
    z=np.linspace(z0,-z0,1400,dtype=np.float32); z=-z if back else z
    P=np.stack([np.full_like(z,x),np.full_like(z,y),z],1); return float(z[np.argmax(sdf(P)<0)])
class Mat:                              # colour in shade / mid / light, how worn, which painted texture lends its grain
    def __init__(s,lo,mid,hi,grain,k=.5,scale=.7,edge=.5,dirt=.5,mottle=.12,dye=0): s.lo,s.mid,s.hi,s.grain,s.k,s.scale,s.edge,s.dirt,s.mottle,s.dye=[A(*c)/255 for c in (lo,mid,hi)]+[grain,k,scale,edge,dirt,mottle,dye]
_t={}
def grain(name):
    if name not in _t:
        a=np.asarray(Image.open(TEX+name+'.png').convert('L').resize((512,512)),np.float32)/255
        from scipy.ndimage import gaussian_filter
        a=a/np.maximum(gaussian_filter(a,60,mode='wrap'),.05); _t[name]=np.clip(a,.45,1.7)
    return _t[name]
def tri(name,P,N,scale):
    g=grain(name); w=np.abs(N)**4; w/=w.sum(1,keepdims=True); q=P/scale*512; o=0
    for i,(a,b) in enumerate(((2,1),(0,2),(0,1))): o=o+w[:,i]*map_coordinates(g,[(-q[:,b])%512,q[:,a]%512],order=1,mode='grid-wrap')
    return o
class Part:
    def __init__(s,name,lo,hi,step,tris,layers,paint=None): s.name,s.lo,s.hi,s.step,s.tris,s.layers,s.paint=name,A(*lo),A(*hi),step,tris,layers,paint   # layers: (material, fn)
    def all(s,P): return np.stack([f(P) for _,f in s.layers])
    def d(s,P): return s.all(P).min(0)
    def mesh(s):
        ax=[np.arange(a,b+s.step,s.step,dtype=np.float32) for a,b in zip(s.lo,s.hi)]; G=np.stack(np.meshgrid(*ax,indexing='ij'),-1); sh=G.shape[:3]
        V=np.concatenate([s.d(c) for c in np.array_split(G.reshape(-1,3),8)]).reshape(sh)
        V[0],V[-1],V[:,0],V[:,-1],V[:,:,0],V[:,:,-1]=[.02]*6
        v,f,_,_=marching_cubes(V,0,spacing=(s.step,)*3); v=v+s.lo
        # drop crumbs
        from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
        n,l=connected_components(coo_matrix((np.ones(len(f)*2),(np.r_[f[:,0],f[:,1]],np.r_[f[:,1],f[:,2]])),shape=(len(v),)*2)); c=np.bincount(l[f[:,0]],minlength=n); f=f[c[l[f[:,0]]]>60]
        u,i=np.unique(f,return_inverse=True); v,f=v[u].astype(np.float32),i.reshape(-1,3)
        for _ in range(3): 
            if len(f)>s.tris*1.02: v,f=fast_simplification.simplify(v,f.astype(np.int32),target_count=s.tris,agg=4)
        return v.astype(np.float32),f.astype(np.uint32)
    def normal(s,P,e=.004):
        g=np.stack([s.d(P+A(*[(e if i==j else 0) for j in range(3)]))-s.d(P-A(*[(e if i==j else 0) for j in range(3)])) for i in range(3)],1); return g/np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-6)
    def colour(s,P,M):
        out=np.zeros((len(P),3),np.float32)
        for c in np.array_split(np.arange(len(P)),max(1,len(P)//150000)): out[c]=s._colour(P[c],M[c])
        return out
    def _colour(s,P,M):
        Q=P+M*.028; hit=s.d(Q)<0; dn=np.zeros(len(P),np.float32); Q[hit]=(P+M*.010)[hit]; bad=s.d(Q)<0      # come in from outside, so thin cloth never shows its inner side
        for _ in range(9): Q=Q-M*(np.clip(s.d(Q),-.004,.03)*.8)[:,None]
        bad|=(np.linalg.norm(Q-P,axis=1)>.05); P=np.where(bad[:,None],P,Q)
        for _ in range(2): P=P-s.normal(P)*np.clip(s.d(P),-.01,.01)[:,None]
        N=s.normal(P); D=s.all(P); top=D.argmin(0); srt=np.sort(D,axis=0)
        ao=1.
        for h,k in ((.012,.34),(.03,.42),(.07,.36),(.14,.24)): ao=ao-k*np.clip(1-s.d(P+N*h)/h,0,1)
        inn=np.clip(1+s.d(P-N*.012)/.012,0,1)+.6*np.clip(1+s.d(P-N*.03)/.03,0,1)       # thin or sharp: a worn edge
        seam=np.exp(-(srt[1]/.006)**2) if len(D)>1 else np.zeros(len(P))
        light=.52+.34*N[:,1]+.12*N[:,2]+.06*N[:,0]; v=np.clip(light*(.22+.78*np.clip(ao,0,1)),0,1)
        v=v+.11*fbm(P,9,3)+.10*fbm(P*A(1,.45,1),30,4)                                        # loose brush strokes
        C=np.zeros_like(P); 
        for i,(m,_) in enumerate(s.layers):
            j=top==i
            if not j.any(): continue
            p,n,t=P[j],N[j],np.clip(v[j]*1.18,0,1)[:,None]
            c=np.where(t<.5,m.lo+(m.mid-m.lo)*ss(0,.5,t),m.mid+(m.hi-m.mid)*ss(.5,1,t))
            c=c*(1+m.k*(tri(m.grain,p,n,m.scale)-1))[:,None]
            c=c*(1+m.mottle*fbm(p,5,i+9))[:,None]; c=c*(1+m.mottle*.5*np.stack([fbm(p,7,20),fbm(p,7,21)*.4,fbm(p,7,22)],1))
            e=np.clip(inn[j]*1.4-.35,0,1)*m.edge*(.55+.6*noise(p,40,2)); c=c+(m.hi*1.12-c)*np.clip(e,0,.8)[:,None]
            C[j]=c
        C=C*(1-.5*seam)[:,None]
        if s.paint: C=s.paint(P,N,C,[m for m,_ in s.layers],top,v)
        C=np.clip(C,0,1); g=C.mean(1,keepdims=True); C=g+(C-g)*.86; return np.clip(C**1.32*.80,0,1)      # darker best
def patch(P,C,sel,c,u,v,hw,hh,col,s,stitch=(150,118,78)):      # a sewn-on patch with big crooked stitches; u,v = its axes
    u,v=A(*u),A(*v); q=P-A(*c); x,y,far=q@u,q@v,np.linalg.norm(q,axis=1)
    a=np.maximum(np.abs(x)/hw,np.abs(y)/hh)+.13*noise(P,17,s)+.06*noise(P,45,s); near=sel&(far<max(hw,hh)*1.9)
    inside=near&(a<1); rim=near&(np.abs(a-1.04)<.09)
    C=C.copy(); lum=C.mean(1,keepdims=True); C[inside]=(A(*col)/255*.92*(lum/lum[inside].mean() if inside.any() else lum))[inside]; C[rim]*=.45
    per=np.where(np.abs(x)/hw>np.abs(y)/hh,y,x); st=near&(np.abs(a-1.03)<.2)&(np.abs((per/.034+.5*noise(P,9,s))%1-.5)<.13)
    C[st]=A(*stitch)/255*(.7+.5*lum[st]); return C
def seamline(P,C,sel,pts,w=.004,stitch=(170,134,88),gap=.03):   # a mended tear
    C=C.copy(); L=0
    for a,b in zip(pts,pts[1:]):
        a,b=A(*a),A(*b); d=b-a; n=np.linalg.norm(d); t=(P-a)@d/n; q=P-a-np.clip(t,0,n)[:,None]*d/n; r=np.linalg.norm(q,axis=1); on=sel&(t>-.004)&(t<n+.004)
        C[on&(r<w)]*=.35; k=on&(r<w*5)&(np.abs(((t+L)/gap)%1-.5)<.14); C[k]=A(*stitch)/255; L+=n
    return C
def unwrap(parts,size):
    at=xatlas.Atlas(); M=[]
    for p,(v,f) in parts: at.add_mesh(v,f); M.append((v,f))
    co=xatlas.ChartOptions(); co.max_iterations=3; co.normal_deviation_weight=1.2; po=xatlas.PackOptions(); po.resolution=size; po.padding=4; po.bilinear=True
    at.generate(co,po); out=[]
    for i in range(len(M)): vm,fi,uv=at[i]; out.append((M[i][0][vm],fi,uv))
    return out,(at.width,at.height)
def smooth(v,f):                       # normals of the thinned mesh, joined across the unwrap's cuts
    _,w=np.unique(np.round(v,5),axis=0,return_inverse=True); w=w.reshape(-1); n=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); a=np.zeros((w.max()+1,3))
    e=[v[f[:,(i+1)%3]]-v[f[:,i]] for i in range(3)]; l=[np.maximum(np.linalg.norm(x,axis=1),1e-9) for x in e]; nn=n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12)
    for i in range(3): np.add.at(a,w[f[:,i]],nn*np.arccos(np.clip(-(e[i]*e[i-1]).sum(1)/l[i]/l[i-1],-1,1))[:,None])
    return (a/np.maximum(np.linalg.norm(a,axis=1,keepdims=True),1e-9))[w].astype(np.float32)
def bake(p,v,f,uv,W,H):
    vn=smooth(v,f); nor=[]
    px=uv*A(W,H); im=np.zeros((H,W,3),np.float32); hit=np.zeros((H,W),bool); pos=[];ij=[]
    for t in f:
        a,b,c=px[t]; lo=np.floor(np.minimum(np.minimum(a,b),c)-1).astype(int); hi=np.ceil(np.maximum(np.maximum(a,b),c)+1).astype(int); lo=np.maximum(lo,0); hi=np.minimum(hi,[W-1,H-1])
        X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1)); q=np.stack([X+.5,Y+.5],-1).reshape(-1,2); den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(den)<1e-9: continue
        u=((b[1]-c[1])*(q[:,0]-c[0])+(c[0]-b[0])*(q[:,1]-c[1]))/den; w=((c[1]-a[1])*(q[:,0]-c[0])+(a[0]-c[0])*(q[:,1]-c[1]))/den; k=1-u-w; m=(u>-.05)&(w>-.05)&(k>-.05)
        if m.any(): pos.append(u[m,None]*v[t[0]]+w[m,None]*v[t[1]]+k[m,None]*v[t[2]]); nor.append(u[m,None]*vn[t[0]]+w[m,None]*vn[t[1]]+k[m,None]*vn[t[2]]); ij.append(np.stack([Y.reshape(-1)[m],X.reshape(-1)[m]],1))
    pos=np.concatenate(pos).astype(np.float32); nor=np.concatenate(nor).astype(np.float32); ij=np.concatenate(ij); key=ij[:,0]*W+ij[:,1]; _,i=np.unique(key,return_index=True); return ij[i],p.colour(pos[i],nor[i]/np.maximum(np.linalg.norm(nor[i],axis=1,keepdims=True),1e-6))
_P=[]
def _m(i): return _P[i].mesh()
def _b(a): return bake(_P[a[0]],*a[1:])
def figure(name,parts,tree,out,size=1024):     # tree: node -> (parent, pivot, part name, mirrored)
    from multiprocessing import Pool
    from multiprocessing import get_context
    _P[:]=parts
    with get_context('fork').Pool(4) as po:
        ms=po.map(_m,range(len(parts)),chunksize=1); un,(W,H)=unwrap(list(zip(parts,ms)),size)
        r=po.map(_b,[(i,v,f,uv,W,H) for i,(v,f,uv) in enumerate(un)],chunksize=1)
    im=np.zeros((H,W,3),np.float32); hit=np.zeros((H,W),bool)
    for ij,c in r: im[ij[:,0],ij[:,1]]=c; hit[ij[:,0],ij[:,1]]=True
    idx=distance_transform_edt(~hit,return_distances=False,return_indices=True); im=im[idx[0],idx[1]]
    Image.fromarray((im*255).astype(np.uint8)).save(f'{out}/{name}.png')
    buf=b''; g=dict(asset=dict(version='2.0',generator='livingworld folk'),scene=0,scenes=[dict(nodes=[])],nodes=[],meshes=[],accessors=[],bufferViews=[],materials=[dict(pbrMetallicRoughness=dict(baseColorTexture=dict(index=0),metallicFactor=0,roughnessFactor=1))],textures=[dict(source=0)],images=[dict(uri=name+'.png')])
    def acc(a,typ,ct,mm=False):
        nonlocal buf
        g['bufferViews'].append(dict(buffer=0,byteOffset=len(buf),byteLength=a.nbytes)); d=dict(bufferView=len(g['bufferViews'])-1,componentType=ct,count=len(a),type=typ)
        if mm: d.update(min=a.min(0).tolist(),max=a.max(0).tolist())
        buf+=a.tobytes(); g['accessors'].append(d); return len(g['accessors'])-1
    ix={p.name:i for i,p in enumerate(parts)}; ids={}; total=0
    for node,(par,piv,part,mir) in tree.items():
        vs=[];ns=[];fs=[];us=[];b=0
        for q in part.split('+'):
            v,f,uv=un[ix[q]]; vs.append(v); ns.append(smooth(v,f)); fs.append(f+b); us.append(uv); b+=len(v)
        v,n,f,uv=[np.concatenate(k) for k in (vs,ns,fs,us)]
        if mir: v[:,0]*=-1; n[:,0]*=-1; f=f[:,::-1]
        total+=len(f); at=dict(POSITION=acc(v.astype(np.float32),'VEC3',5126,True),NORMAL=acc(n.astype(np.float32),'VEC3',5126),TEXCOORD_0=acc(uv.astype(np.float32),'VEC2',5126),COLOR_0=acc(np.tile(A(0,0,0,1),(len(v),1)),'VEC4',5126))
        g['meshes'].append(dict(primitives=[dict(attributes=at,indices=acc(np.ascontiguousarray(f,np.uint32).reshape(-1),'SCALAR',5125),material=0)]))
        ids[node]=len(g['nodes']); g['nodes'].append(dict(name=node,mesh=len(g['meshes'])-1,translation=list(piv)))
        if par: g['nodes'][ids[par]].setdefault('children',[]).append(ids[node])
        else: g['scenes'][0]['nodes'].append(ids[node])
    g['buffers']=[dict(byteLength=len(buf),uri='data:application/octet-stream;base64,'+base64.b64encode(buf).decode())]
    json.dump(g,open(f'{out}/figure_{name}.gltf','w')); print(name,total,'triangles',W,H)
