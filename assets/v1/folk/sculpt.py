# Soft-form sculpting kit: every part is layers of distance functions; the surface is cut out of them, thinned to a game mesh,
# unwrapped, and painted texel by texel from the full sculpt (folds, creases, worn edges, stitches), like the project's paintings.
import numpy as np, json, base64
from scipy.ndimage import map_coordinates, distance_transform_edt
from skimage.measure import marching_cubes
from PIL import Image
from scipy.interpolate import PchipInterpolator
import fast_simplification, xatlas
TEX='/mnt/project-files/livingworld-mmo/assets/v1/textures/'
_L=np.random.default_rng(7).random((32,32,32)).astype(np.float32)
A=lambda *v: np.array(v,np.float32)
from numba import njit
@njit(cache=True,fastmath=True,nogil=True)
def _noise(L,P,fx,fy,fz,o):
    n=len(P); out=np.empty(n,np.float32)
    for i in range(n):
        x=P[i,0]*fx+o; y=P[i,1]*fy+o; z=P[i,2]*fz+o; a=int(np.floor(x)); b=int(np.floor(y)); c=int(np.floor(z)); x-=a; y-=b; z-=c; a&=31; b&=31; c&=31; d=(a+1)&31; e=(b+1)&31; g=(c+1)&31
        out[i]=(((L[a,b,c]*(1-z)+L[a,b,g]*z)*(1-y)+(L[a,e,c]*(1-z)+L[a,e,g]*z)*y)*(1-x)+((L[d,b,c]*(1-z)+L[d,b,g]*z)*(1-y)+(L[d,e,c]*(1-z)+L[d,e,g]*z)*y)*x)*2-1
    return out
def noise(P,f,s=0.): return _noise(_L,np.ascontiguousarray(P,np.float32),float(f),float(f),float(f),s*3.7+100.)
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
_T={}
def lathe(P,prof,fold=None):          # prof rows: y, rx, rz, centre z. fold(theta,y,P) -> how far the cloth stands out
    k=tuple(sorted(tuple(map(float,r)) for r in prof))
    if k not in _T: pr=np.array(k,np.float32); ty=np.linspace(pr[0,0],pr[-1,0],300); _T[k]=(pr,ty,PchipInterpolator(pr[:,0],pr[:,1:],axis=0)(ty))
    pr,ty,tab=_T[k]; y=P[:,1]; g=lambda i: np.interp(y,ty,tab[:,i-1]).astype(np.float32)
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
import os; PAINTING=os.environ.get('PAINTING','/mnt/project-files/livingworld-mmo/assets/v1/sprites/townsperson.png')      # the townsperson painting
SRC=dict(wool=(370,340,500,450),linen=(395,470,530,548),skin=(278,625,348,700),trouser=(338,742,430,812),boot=(515,832,615,892),leather=(385,605,458,680))
_t={}
def swatch(name):                       # -> tile of brush marks (light left out), and the painting's own dark / middle / light
    if name not in _t:
        from scipy.ndimage import gaussian_filter
        a=np.asarray(Image.open(PAINTING).convert('RGB').crop(SRC[name]),np.float32)/255; h,w,_=a.shape
        L=a.mean(2); o=np.argsort(L.ravel()); c=a.reshape(-1,3)[o]; n=len(c); q=[c[int(n*x):int(n*y)].mean(0) for x,y in ((0,.06),(.4,.6),(.93,1))]
        g=np.stack([gaussian_filter(a[...,k],11,mode='nearest') for k in range(3)],2); a=np.clip(a/np.maximum(g,.03),.4,1.9)
        B,O,S=34,12,528; z=B-O; rng=np.random.default_rng(len(name)); out=np.zeros((S+B,S+B,3),np.float32); wt=np.zeros((S+B,S+B,1),np.float32)
        ramp=np.minimum(1,(np.minimum(np.arange(B),np.arange(B)[::-1])+1)/O)**2; W=(ramp[:,None]*ramp[None])[...,None].astype(np.float32)
        for y in range(0,S,z):
            for x in range(0,S,z):
                best=None; m=wt[y:y+B,x:x+B]>0; cur=out[y:y+B,x:x+B]/np.maximum(wt[y:y+B,x:x+B],1e-6)
                for _ in range(24):
                    v,u=rng.integers(0,h-B),rng.integers(0,w-B); b=a[v:v+B,u:u+B]; b=b[:,::-1] if rng.random()<.5 else b; e=(((b-cur)**2)*m).sum()
                    if best is None or e<best[0]: best=(e,b)
                out[y:y+B,x:x+B]+=best[1]*W; wt[y:y+B,x:x+B]+=W
        t=(out/np.maximum(wt,1e-6))[:512,:512]; m=16; f=np.linspace(0,1,m)[:,None,None]; t[:m]=t[:m]*f+t[-m:][::-1]*(1-f); f=f.reshape(1,-1,1); t[:,:m]=t[:,:m]*f+t[:,-m:][:,::-1]*(1-f)
        _t[name]=(t,q)
    return _t[name]
class Mat:                              # which piece of the painting lends its strokes and colours; tint moves the colour; edge = how worn
    def __init__(s,src,tint=(1,1,1),k=1.,edge=.5,mottle=.12,dab=.026,lift=1.,cols=None,deep=.55,dye=0):
        s.dye=dye
        s.deep=deep
        s.grain,s.k,s.edge,s.mottle,s.dab=src,k*.30,edge,mottle*.5,dab*1.5;      # simple, broad paint: little grain, big strokes
        q=[A(*c)/255 for c in cols] if cols else swatch(src)[1]; s.lo,s.mid,s.hi=[np.clip(c*A(*tint)*lift,0,1) for c in q]
def tri(name,P,N,scale=1.):
    g=swatch(name)[0]; w=np.abs(N)**6; w/=w.sum(1,keepdims=True); q=P/scale*512; o=0
    for a,b,i in ((2,1,0),(0,2,1),(0,1,2)):
        c=[(-q[:,b])%512,q[:,a]%512]; o=o+w[:,i:i+1]*np.stack([map_coordinates(g[...,k],c,order=1,mode='grid-wrap') for k in range(3)],1)
    return o
def dabs(P,size,s=0):                   # flat brush dabs: which stroke each point belongs to
    q=P/size+50; c=np.floor(q).astype(int); best=np.full(len(P),9e9); who=np.zeros(len(P),np.int64)
    for dx in (-1,0,1):
        for dy in (-1,0,1):
            for dz in (-1,0,1):
                k=c+[dx,dy,dz]; h=(k[:,0]*73856093)^(k[:,1]*19349663)^(k[:,2]*83492791)^s; j=np.stack([(h*m%1009)/1009. for m in (7919,104729,15485863)],1); d=((k+j-q)**2).sum(1); m=d<best; best[m]=d[m]; who[m]=(k[m,0]*512+k[m,1])*512+k[m,2]
    return np.unique(who,return_inverse=True)[1].reshape(-1)
class Part:
    def __init__(s,name,lo,hi,step,tris,layers,paint=None): s.name,s.lo,s.hi,s.step,s.tris,s.layers,s.paint=name,A(*lo),A(*hi),step,tris,layers,paint   # layers: (material, fn)
    def all(s,P):                                                                    # neighbours are asked together, and only of the layers that come near them
        L=len(s.layers)
        if len(P)<6000 or L<2: return np.stack([f(P) for _,f in s.layers])
        out=np.full((L,len(P)),9.,np.float32); n=4000; cuts=np.arange(0,len(P),n); pick=np.concatenate([np.linspace(a,min(a+n,len(P))-1,14).astype(int) for a in cuts]); T=np.stack([f(P[pick]) for _,f in s.layers]).reshape(L,-1,14).min(2)
        for k,a in enumerate(cuts):
            q=P[a:a+n]; r=np.linalg.norm(q.max(0)-q.min(0))*.5
            for i in np.flatnonzero(T[:,k]<T[:,k].min()+r*1.3+.05): out[i,a:a+n]=s.layers[i][1](q)
        return out
    def d(s,P): return s.all(P).min(0)
    def mesh(s,tris=None):
        tris=tris or s.tris
        ax=[np.arange(a,b+s.step,s.step,dtype=np.float32) for a,b in zip(s.lo,s.hi)]; G=np.stack(np.meshgrid(*ax,indexing='ij'),-1); sh=G.shape[:3]
        # Feel it out coarsely first, and work out finely only what lies near the skin.
        from scipy.ndimage import zoom, minimum_filter
        k=4; ci=[np.minimum(np.arange(0,n+k-1,k),n-1) for n in sh]; co=G[np.ix_(*ci)]; cv=s.d(co.reshape(-1,3)).reshape(co.shape[:3]); near=minimum_filter(np.abs(cv),3)<s.step*k*1.3+.012
        ix=[np.minimum((np.arange(n)+k//2)//k,len(c)-1) for n,c in zip(sh,ci)]; N=near[np.ix_(*ix)]; V=np.sign(cv).astype(np.float32)[np.ix_(*ix)]*.05; at=np.flatnonzero(N.reshape(-1)); fl=G.reshape(-1,3); Vf=V.reshape(-1)
        for c in np.array_split(at,8): Vf[c]=s.d(fl[c])
        V=Vf.reshape(sh)
        V[0],V[-1],V[:,0],V[:,-1],V[:,:,0],V[:,:,-1]=[.02]*6
        v,f,_,_=marching_cubes(V,0,spacing=(s.step,)*3); v=v+s.lo
        # drop crumbs
        from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
        n,l=connected_components(coo_matrix((np.ones(len(f)*2),(np.r_[f[:,0],f[:,1]],np.r_[f[:,1],f[:,2]])),shape=(len(v),)*2)); c=np.bincount(l[f[:,0]],minlength=n); f=f[c[l[f[:,0]]]>60]
        u,i=np.unique(f,return_inverse=True); v,f=v[u].astype(np.float32),i.reshape(-1,3)
        for _ in range(4):
            if len(f)>tris*1.02: v,f=fast_simplification.simplify(v,f.astype(np.int32),target_count=tris,agg=2 if s.name.startswith(('trim','tool')) else 4)
        return v.astype(np.float32),f.astype(np.uint32)
    def normal(s,P,e=.004):
        g=np.stack([s.d(P+A(*[(e if i==j else 0) for j in range(3)]))-s.d(P-A(*[(e if i==j else 0) for j in range(3)])) for i in range(3)],1); return g/np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-6)
    def colour(s,P,M):
        out=np.zeros((len(P),5),np.float32); q=np.clip((P-P.min(0))/.04,0,1023).astype(np.int64); m=np.zeros(len(P),np.int64)
        for b in range(6):
            for i in range(3): m|=((q[:,i]>>b)&1)<<(3*b+i)
        for c in np.array_split(np.argsort(m,kind='stable'),max(1,len(P)//250000)): out[c]=s._colour(P[c],M[c])
        return out
    def _colour(s,P,M):
        Q=P+M*.028; hit=s.d(Q)<0; dn=np.zeros(len(P),np.float32); Q[hit]=(P+M*.010)[hit]; bad=s.d(Q)<0      # come in from outside, so thin cloth never shows its inner side
        for _ in range(9): Q=Q-M*(np.clip(s.d(Q),-.004,.03)*.8)[:,None]
        bad|=(np.linalg.norm(Q-P,axis=1)>.05); P=np.where(bad[:,None],P,Q)
        for _ in range(2): P=P-s.normal(P)*np.clip(s.d(P),-.01,.01)[:,None]
        N=s.normal(P); D=s.all(P); top=D.argmin(0); srt=np.sort(D,axis=0)
        def light(P,N):
            ao=1.
            for h,k in ((.012,.30),(.03,.42),(.07,.38),(.14,.26)): ao=ao-k*np.clip(1-s.d(P+N*h)/h,0,1)
            return np.clip(.54+.36*N[:,1]+.14*N[:,2]+.08*N[:,0],0,1)*(.16+.84*np.clip(ao,0,1))
        h=.026; cav=sum(s.d(P+A(*e)*h)+s.d(P-A(*e)*h) for e in ((1,0,0),(0,1,0),(0,0,1)))/(6*h); h=.055; cav=cav+.8*sum(s.d(P+A(*e)*h)+s.d(P-A(*e)*h) for e in ((1,0,0),(0,1,0),(0,0,1)))/(6*h)
        fine=light(P,N)*np.clip(.86+1.5*cav,.35,1.35); flat=np.zeros_like(fine); warm=np.zeros_like(fine)     # creases sink, ridges catch the light
        W=P+.012*np.stack([noise(P,26,31),noise(P,26,32),noise(P,26,33)],1)                                    # a brush does not pull a straight edge
        for i,(m,_) in enumerate(s.layers):                                          # laid on in separate strokes, each of one tone, big ones under small ones; no smooth blends
            j=np.flatnonzero(top==i)
            if len(j)==0: continue
            for size,w,lean in ((m.dab*1.5,.5,.45),(m.dab*.8,.5,.55)):
                g=dabs(W[j]*A(1,lean,1),size,i); n=np.maximum(np.bincount(g),1); jit=np.random.default_rng(i+7).uniform(-1,1,(2,len(n))); flat[j]+=w*(np.bincount(g,fine[j])/n*(1+.25*jit[0]))[g]; warm[j]+=w*jit[1][g]
        k=flat*4.5; step=(np.floor(k)+ss(.30,.70,k-np.floor(k)))/4.5; v=.62*step+.26*flat+.12*fine
        inn=np.clip(1+s.d(P-N*.012)/.012,0,1)+.6*np.clip(1+s.d(P-N*.03)/.03,0,1)       # thin or sharp: a worn edge
        seam=np.exp(-(srt[1]/.0075)**2) if len(D)>1 else np.zeros(len(P))
        if len(D)>1:                                                                 # only where two things meet, not where one lies close under the other
            j=np.flatnonzero(seam>.03); k=np.argsort(D[:,j],axis=0)[1]; B=s.all(P[j]-N[j]*.006); sink=(D[k,j]-B[k,np.arange(len(j))])/.006; seam[j]*=1-ss(.70,.95,sink)
        C=np.zeros_like(P)
        for i,(m,_) in enumerate(s.layers):
            j=top==i
            if not j.any(): continue
            p,n,t=P[j],N[j],np.clip(v[j]*1.22,0,1)[:,None]
            c=np.where(t<.5,m.lo*m.deep+(m.mid-m.lo*m.deep)*ss(0,.5,t),m.mid+.6*(m.hi-m.mid)*ss(.5,1,t))      # the light side stays matt: no glossy patches
            c=c*(1+m.k*(tri(m.grain,p,n)-1))
            c=c*(1+m.mottle*fbm(p,5,i+9))[:,None]; c=c*(1+m.mottle*.5*np.stack([fbm(p,7,20),fbm(p,7,21)*.4,fbm(p,7,22)],1))
            c=c*(1+warm[j,None]*A(.10,.0,-.12)+(t-.5)*A(.10,.02,-.14))                      # strokes differ in warmth; light is warm and shade cool
            e=np.clip(inn[j]*1.4-.35,0,1)*m.edge*(.6+.7*noise(p,40,2)); c=c+(m.hi-c)*np.clip(e*.7,0,.6)[:,None]
            C[j]=c
        C=C*(1-.72*seam)[:,None]
        global PLAIN
        PLAIN=np.zeros(len(P),bool)                                                  # patches and stitches keep their own colour
        if s.paint: C=s.paint(P,N,C,[m for m,_ in s.layers],top,v)
        grade=lambda C: np.clip(np.clip(C,0,1)**1.14*.90,0,1)      # darker best
        out=np.zeros((len(P),5),np.float32); out[:,:3]=grade(C)
        for i,(m,_) in enumerate(s.layers):
            if not m.dye: continue
            j=(top==i)&~PLAIN; out[j,:3]=np.clip(out[j,:3]/grade(m.mid)*.57,0,1); out[j,2+m.dye]=1
        return out
def patch(P,C,sel,c,u,v,hw,hh,col,s,stitch=(140,104,64)):      # a sewn-on patch, torn square, held by big separate stitches; u,v = its axes
    u,v=A(*u),A(*v); u=u/np.linalg.norm(u); v=v/np.linalg.norm(v); q=P-A(*c); x,y,far=q@u,q@v,np.linalg.norm(q,axis=1); near=sel&(far<max(hw,hh)*1.9)
    a=np.maximum(np.abs(x)/hw,np.abs(y)/hh)+.16*noise(P,17,s)+.07*noise(P,45,s); inside=near&(a<1); C=C.copy(); lum=C.mean(1,keepdims=True); PLAIN[inside]=True
    if inside.any(): C[inside]=A(*col)/255*.80*(lum[inside]/lum[inside].mean())*(1+.9*(tri('wool',P[inside],np.tile(A(0,0,1),(inside.sum(),1)))-1))
    d=(a-1)*min(hw,hh); C[near&(d>=0)&(d<.008)]*=.32; C[near&(d<0)&(d>-.006)]*=1.3; rng=np.random.default_rng(s)
    for side in range(4):
        L=hw if side<2 else hh
        for k in np.arange(-L*.78,L*.8,.036):
            k=k+rng.uniform(-.006,.006); lean=rng.uniform(-.35,.35); o,al=(y,x) if side<2 else (x,y); e=(hh if side<2 else hw)*(1 if side%2 else -1); m=near&(np.abs(o-e)<.021)&(np.abs(al-k-(o-e)*lean)<.0095); w=near&(np.abs(o-e)<.017)&(np.abs(al-k-(o-e)*lean)<.0055); C[m]*=.35; C[w]=A(*stitch)/255; PLAIN[w]=True
    return C
def seamline(P,C,sel,pts,w=.005,stitch=(140,104,64),gap=.042):   # a mended tear
    C=C.copy(); L=0
    for a,b in zip(pts,pts[1:]):
        a,b=A(*a),A(*b); d=b-a; n=np.linalg.norm(d); t=(P-a)@d/n; q=P-a-np.clip(t,0,n)[:,None]*d/n; r=np.linalg.norm(q,axis=1); on=sel&(t>-.004)&(t<n+.004)
        C[on&(r<w)]*=.25; k=on&(r<.026)&(np.abs(((t+L)/gap)%1-.5)<.24); C[k]*=.35; k=on&(r<.022)&(np.abs(((t+L)/gap)%1-.5)<.14); PLAIN[k]=True; C[k]=A(*stitch)/255; L+=n
    return C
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

def make(p,tris,dens):                                          # one part: mesh, its own little unwrap, its own paint
    v,f=p.mesh(tris); at=xatlas.Atlas(); at.add_mesh(v,f); co=xatlas.ChartOptions(); co.max_iterations=3; co.normal_deviation_weight=1.2
    po=xatlas.PackOptions(); po.texels_per_unit=dens; po.padding=4 if dens>90 else 2; po.bilinear=True; at.generate(co,po); vm,fi,uv=at[0]; W,H=at.width,at.height; v=v[vm]
    ij,c=bake(p,v,fi,uv,W,H); im=np.zeros((H,W,5),np.float32); hit=np.zeros((H,W),bool); im[ij[:,0],ij[:,1]]=c; hit[ij[:,0],ij[:,1]]=True
    idx=distance_transform_edt(~hit,return_distances=False,return_indices=True); im=im[idx[0],idx[1]]
    return dict(v=v.astype(np.float32),n=smooth(v,fi),f=fi.astype(np.uint32),uv=(uv*A(W,H)).astype(np.float32),im=(np.clip(im,0,1)*255).astype(np.uint8))
