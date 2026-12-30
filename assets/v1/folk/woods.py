# Trees, bushes, what grows under them, the stones that lie about and the palisades of villages: chunky, crooked, with big painted leaves, in the manner of the people and the houses.
#   python3 woods.py <out dir>      writes <out>/woods.gltf and woods_atlas.webp; copy both to godot/woods and run Godot --import
# Every model stands on y = 0. The colour of a corner tells the shader: r how light it is painted (dark within and below), g how far the
# wind moves it, b 1 for leaves that turn in autumn and fall, a 0 for leaves. The second uv is a number of its own for every spray of leaves.
import sys,json,base64,numpy as np
from PIL import Image,ImageDraw,ImageFilter
out=sys.argv[1]; C=512; SS=2; A=lambda *v: np.array(v,float)
# ---- the picture: 4 x 5 squares
CELL={n:(i%4,i//4) for i,n in enumerate(['oak_a','oak_b','birch','pine','bush','gorse','frond','grass','reeds','flowers','mass','massp','bark','barkp','barkb','rock','rings','hewn','rope'])}
OAK=[(26,40,24),(50,72,34),(80,102,46),(122,136,66)]; BIRCH=[(40,52,24),(78,96,40),(118,132,56),(160,164,84)]; PINE=[(16,32,28),(34,58,44),(56,86,60),(92,118,80)]; BUSH=[(24,40,26),(44,70,40),(70,98,52),(108,130,72)]
GORSE=[(28,42,22),(46,66,32),(70,90,42),(98,112,54)]; FERN=[(38,50,22),(72,88,34),(108,118,48),(146,140,66)]; STRAW=[(78,72,36),(126,114,58),(166,150,84),(196,180,112)]; REED=[(48,58,30),(84,92,46),(124,122,66),(160,150,92)]
class Cell:
    def __init__(s,seed): s.n=C*SS; s.im=Image.new('RGBA',(s.n,s.n),(0,0,0,0)); s.d=ImageDraw.Draw(s.im); s.r=np.random.default_rng(seed)
    def poly(s,P,col): s.d.polygon([tuple(p) for p in np.asarray(P)*s.n],fill=tuple(int(np.clip(c,0,255)) for c in col)+(255,))
    def line(s,P,col,w): s.d.line([tuple(p) for p in np.asarray(P)*s.n],fill=tuple(int(c) for c in col)+(255,),width=max(1,int(w*s.n)),joint='curve')
    # one leaf from its stalk: a dark rim, the shaded half, the lit half and a stroke of light, as a brush would lay them
    def leaf(s,p,a,l,w,pal,t,lobes=0):
        d=A(np.cos(a),np.sin(a)); e=A(-d[1],d[0]); u=np.linspace(0,1,15); half=w*np.sin(np.pi*u**.8)**.8*(1+(.20*np.sin(u*np.pi*2*lobes) if lobes else 0)); bend=e*(s.r.normal()*.10*l)
        mid=p+d*u[:,None]*l+bend*(u**2)[:,None]; up=mid+e*half[:,None]; dn=mid-e*half[:,None]; col=lambda k: A(*pal[0])*(1-min(k,1))+A(*pal[1])*min(k,1) if k<1 else A(*pal[int(min(k,2.999))])*(1-k%1)+A(*pal[min(3,int(min(k,2.999))+1)])*(k%1)
        rim=.006; big=np.r_[mid+e*(half+rim)[:,None],(mid-e*(half+rim)[:,None])[::-1]]; s.poly(big,A(*pal[0])*.72)
        lit,sh=(up,dn) if e[1]<0 else (dn,up); s.poly(np.r_[mid,sh[::-1]],col(t*.75)); s.poly(np.r_[mid,lit[::-1]],col(t+.35)); k=slice(3,11); s.poly(np.r_[(mid*.62+lit*.38)[k],(mid*.22+lit*.78)[k][::-1]],col(min(3,t+.95)))
        s.line(mid[:13],A(*pal[0])*1.05,.0035)
    def done(s,pal=None):
        im=s.im.resize((C,C),Image.LANCZOS); a=np.asarray(im).astype(float); al=a[...,3:]/255; blur=np.asarray(Image.fromarray(np.uint8(np.dstack([a[...,:3]*al,al*255]))).filter(ImageFilter.GaussianBlur(14))).astype(float); base=blur[...,:3]/np.maximum(blur[...,3:]/255,.02); mean=(a[...,:3]*al).sum((0,1))/max(al.sum(),1); w=np.clip(blur[...,3:]/40,0,1); a[...,:3]=a[...,:3]*al+(1-al)*(base*w+mean*(1-w)); return np.uint8(np.clip(a,0,255))
def spray(seed,pal,n,l,w,lobes=0,spread=.36,extra=None):
    c=Cell(seed); r=c.r; items=[]
    for i in range(n):
        q=(i+.5)/n; rad=spread*np.sqrt(1-q)*1.05; th=i*2.39996+r.normal()*.25; p=A(.5,.5)+A(np.cos(th),np.sin(th))*(rad*.72-l*.75*max(0,q-.45)); items.append((q,p,th+r.normal()*1.0))
    for q,p,a in items: up=.5-.5*np.sin(a)*1; c.leaf(p,a,l*(.8+.35*r.random()),w*(.85+.3*r.random()),pal,np.clip(.35+1.35*q+.55*(.5-p[1])*2+r.normal()*.18,0,2.4),lobes)
    if extra: extra(c)
    return c.done()
def fan(seed,pal,n):                      # a bough of a pine: needles in heavy strokes either side of a twig, tip at the top
    c=Cell(seed); r=c.r; c.line([(.5,.99),(.5,.10)],(52,38,28),.022)
    for lay in range(2):
        for i in range(n):
            u=i/(n-1); y=.96-.84*u; L=(.40*np.sin(np.pi*(.18+.80*u))**.7+.05)*(1-.12*lay)
            for sgn in (-1,1):
                a=-np.pi/2+sgn*(1.05-.55*u+r.normal()*.10+lay*-.18); c.leaf(A(.5,y),a,L*(.85+.25*r.random()),.024,pal,np.clip(.4+.5*lay+.7*u+r.normal()*.2,0,2.4))
    c.leaf(A(.5,.16),-np.pi/2,.15,.024,pal,2); return c.done()
def frond(seed,pal):
    c=Cell(seed); r=c.r; c.line([(.5,1.0),(.5,.04)],(86,74,36),.014); n=15
    for i in range(n):
        u=i/(n-1); y=.93-.85*u; L=.44*(1-u)**.75*np.clip(.55+u*3,0,1)+.03
        for sgn in (-1,1): c.leaf(A(.5,y),-np.pi/2+sgn*(1.18-.2*u),L,.030*(1-.5*u),pal,np.clip(.7+.9*u+(.35 if sgn>0 else 0)+r.normal()*.15,0,2.4),3)
    return c.done()
def blades(seed,pal,n,h,w,extra=None,lean=.30):
    c=Cell(seed); r=c.r; xs=np.linspace(.22,.78,n)[r.permutation(n)]
    for i,x in enumerate(xs):
        q=i/n; H=h*(.62+.4*r.random())*(1-.25*q); a=(x-.5)*lean*3+r.normal()*.10; u=np.linspace(0,1,9); mid=np.c_[x*.75+.125+a*u**2*.42,1.0-H*u*(1-.10*abs(a)*u)]; ww=w*(1-u)**.6*(.8+.4*r.random()); t=.4+1.5*q+r.normal()*.15
        k=lambda t: A(*pal[int(np.clip(t,0,2.99))])*(1-np.clip(t,0,2.99)%1)+A(*pal[int(np.clip(t,0,2.99))+1])*(np.clip(t,0,2.99)%1)
        c.poly(np.r_[mid-np.c_[ww+.005,0*ww],(mid+np.c_[ww+.005,0*ww])[::-1]],A(*pal[0])*.75); c.poly(np.r_[mid-np.c_[ww,0*ww],mid[::-1]],k(t+.7)); c.poly(np.r_[mid,(mid+np.c_[ww,0*ww])[::-1]],k(t))
        if extra: extra(c,i,mid)
    return c.done()
def heads(c,i,m):
    if i%3==1: p=m[-2]; d=m[-1]-m[-3]; d/=np.linalg.norm(d); c.line([p-d*.11,p+d*.02],(40,26,18),.034); c.line([p-d*.10+A(-.006,0),p+A(-.006,0)],(98,64,40),.016)
def yellow(c):
    r=c.r
    for i in range(34): p=A(.5,.5)+r.normal(size=2)*.15; [c.leaf(p,a+r.random()*6,.036,.017,[(120,84,14),(196,146,26),(226,180,48),(244,214,104)],1.6) for a in (0,2.1,4.2)]
def petals(c,i,m):
    if i%2==0:
        p=m[-2]; col=[[(120,112,100),(190,184,170),(224,218,204),(240,236,224)],[(120,84,20),(200,150,40),(228,186,76),(244,216,120)],[(70,46,84),(124,88,140),(164,126,176),(196,166,204)]][(i//2)%3]
        for a in np.arange(6)*np.pi/3+.3: c.leaf(p,a,.055,.018,col,1.8)
        c.poly(p+np.c_[np.cos(np.arange(8)*.785),np.sin(np.arange(8)*.785)]*.013,(178,126,40))
def mass(seed,pal):                       # the dark inside of a crown: loose strokes, no gaps
    c=Cell(seed); r=c.r; c.poly([(0,0),(1,0),(1,1),(0,1)],A(*pal[0])*.85+A(*pal[1])*.15)
    for i in range(420): c.leaf(r.random(2)*1.1-.05,r.random()*6.28,.10,.032,pal,np.clip(.3+r.random()*.7+i/900,0,1.6))
    return c.done()
def bark(seed,pal,n=150,scars=0,white=False):
    c=Cell(seed); r=c.r; c.poly([(0,0),(1,0),(1,1),(0,1)],pal[1])
    for i in range(n):
        x,y=r.random(2); L=.08+.22*r.random(); w=.010+.016*r.random(); u=np.linspace(0,1,8); m=np.c_[x+.018*np.sin(u*5+r.random()*6),y+L*u]; ww=w*np.sin(np.pi*np.clip(u,.03,.97)); col=A(*pal[[0,0,2,1,3][i%5]])*(.9+.2*r.random())
        for ox in (-1,0,1): c.poly(np.r_[m+A(ox,0)-np.c_[ww,0*ww],(m+A(ox,0)+np.c_[ww,0*ww])[::-1]],col)
    for i in range(scars):
        x,y=r.random(2); w=.04+.10*r.random(); h=.006+.014*r.random(); u=np.linspace(0,np.pi*2,12); [c.poly(np.c_[x+ox+w*np.cos(u),y+h*np.sin(u)+.01*np.cos(u*2)],(44,38,34)) for ox in (-1,0,1)]
    return c.done()
def rings(seed):
    c=Cell(seed); r=c.r; c.poly([(0,0),(1,0),(1,1),(0,1)],(150,112,70)); t=np.linspace(0,2*np.pi,60)
    for k in range(13): R=.50-.037*k; w=1+.05*np.sin(t*3+k*.3)+.03*np.sin(t*7+k); c.poly(np.c_[.5+R*w*np.cos(t),.5+R*w*np.sin(t)],[(176,134,84),(144,104,62),(190,150,98)][k%3] if k else (74,56,40))
    for i in range(7): a=r.random()*6.28; c.line([(.5+.06*np.cos(a),.5+.06*np.sin(a)),(.5+.42*np.cos(a+.1),.5+.42*np.sin(a+.1))],(98,68,42),.006)
    return c.done()
def stone(seed):                            # broad flat strokes, a few cracks, moss in dabs toward the top
    c=Cell(seed); r=c.r; pal=[(52,54,56),(88,90,88),(112,112,106),(142,140,130)]; c.poly([(0,0),(1,0),(1,1),(0,1)],pal[1])
    for i in range(260):
        p=r.random(2)*1.1-.05; a=r.normal()*.5+.5; d=A(np.cos(a),np.sin(a)); e=A(-d[1],d[0]); l=.05+.10*r.random(); w=.016+.026*r.random(); col=A(*pal[[1,2,0,2,1,3][i%6]])*(.92+.16*r.random()); c.poly([p-d*l-e*w*.5,p-d*l*.6+e*w,p+d*l*.7+e*w*.8,p+d*l,p+d*l*.5-e*w,p-d*l*.5-e*w*.9],col)
    for i in range(9):
        p=r.random(2); q=[p]; a=r.random()*6.28
        for _ in range(5): a+=r.normal()*.6; q.append(q[-1]+A(np.cos(a),np.sin(a))*.05)
        c.line(q,(34,35,38),.007); c.line([v+A(.004,.006) for v in q],(150,148,138),.003)
    for i in range(130): p=A(r.random(),abs(r.normal())*.13); c.leaf(p,r.random()*6.28,.035,.014,[(38,48,26),(60,74,36),(84,98,48),(108,120,62)],.6+r.random()*1.2)
    return c.done()
def hewn(seed):                             # split and axed wood: long strokes down the grain
    c=bark(seed,[(84,62,40),(128,98,64),(150,118,78),(176,142,98)],110); return c
def rope(seed):                             # turn on turn of old rope
    c=Cell(seed); c.poly([(0,0),(1,0),(1,1),(0,1)],(58,46,30))
    for j in range(9):
        y=(j+.5)/9
        for i in range(-1,12): x=i/11; c.poly([(x,y+.045),(x+.05,y+.045),(x+.13,y-.045),(x+.08,y-.045)],[(142,118,78),(122,98,62),(160,136,94)][(i+j)%3])
    return c.done()
cells=dict(oak_a=spray(1,OAK,64,.150,.040,2.5),oak_b=spray(2,OAK,54,.165,.043,2.5),birch=spray(3,BIRCH,70,.115,.036),pine=fan(4,PINE,15),bush=spray(5,BUSH,66,.135,.036),gorse=spray(6,GORSE,54,.17,.020,0,.36,yellow),frond=frond(7,FERN),grass=blades(8,STRAW,17,.88,.014),reeds=blades(9,REED,13,.96,.016,heads,.16),
  flowers=blades(10,[(34,50,24),(60,84,36),(92,114,50),(126,142,72)],13,.72,.014,petals),mass=mass(11,OAK),massp=mass(12,PINE),bark=bark(13,[(38,30,24),(74,60,47),(106,88,68),(134,114,88)]),barkp=bark(14,[(44,28,22),(84,56,42),(118,80,58),(144,106,78)]),barkb=bark(15,[(120,114,104),(172,166,152),(196,190,176),(212,208,196)],70,42),rock=stone(16),rings=rings(17),hewn=hewn(18),rope=rope(19))
ROWS=5; atlas=np.zeros((C*ROWS,C*4,4),np.uint8)
for n,(x,y) in CELL.items(): atlas[y*C:(y+1)*C,x*C:(x+1)*C]=cells[n]
Image.fromarray(atlas).save(out+'/woods_atlas.webp',lossless=False,quality=92,exact=True)
# ---- the shapes
class M:
    def __init__(s,seed): s.V,s.N,s.U,s.U2,s.C,s.I=[],[],[],[],[],[]; s.n=0; s.r=np.random.default_rng(seed)
    def add(s,V,N,U,col,I,own=0.):
        V=np.asarray(V,float); N=np.asarray(N,float); N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-6); col=np.broadcast_to(np.asarray(col,float),(len(V),4)); s.V.append(V); s.N.append(N); s.U.append(U); s.C.append(col); s.U2.append(np.full((len(V),2),own)); s.I.append(np.asarray(I)+s.n); s.n+=len(V)
    def uv(s,cell,u,v,pad=.012): x,y=CELL[cell]; return np.c_[(x+pad+(1-2*pad)*np.clip(u,0,1))/4,(y+pad+(1-2*pad)*np.clip(v,0,1))/5]
    # a trunk or a branch: a crooked tube through points, its foot spread into roots
    def tube(s,P,R,cell,k=8,roots=0.,light=1.,v=(0,1),sway=0.,top=True):
        P=np.asarray(P,float); n=len(P); T=np.gradient(P,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True); e=np.cross(T[0],A(0,0,1) if abs(T[0][2])<.8 else A(1,0,0)); V=[];N=[];U=[];Cc=[]; ph=s.r.random()*6
        for i in range(n):
            e=e-T[i]*e.dot(T[i]); e/=np.linalg.norm(e); f=np.cross(T[i],e); th=np.linspace(0,2*np.pi,k+1); y=P[i][1]; r=R[i]*(1+.13*np.sin(th*2+i*.9+ph)+(roots*max(0,1-y/.75)**1.6*(.9+.8*np.maximum(0,np.sin(th*2.5+ph))) if roots else 0)); r[-1]=r[0]; d=np.cos(th)[:,None]*e+np.sin(th)[:,None]*f
            V.append(P[i]+d*r[:,None]); N.append(d); U.append(s.uv(cell,np.linspace(0,1,k+1),np.full(k+1,v[0]+(v[1]-v[0])*(1-i/(n-1))))); q=light*(.62+.38*min(1,y/1.2)); Cc.append(np.tile([q,sway*i/(n-1),0,1],(k+1,1)))
        I=[]; w=k+1
        for i in range(n-1):
            for j in range(k): a=i*w+j; I+= [a,a+w,a+1,a+1,a+w,a+w+1]
        s.add(np.vstack(V),np.vstack(N),np.vstack(U),np.vstack(Cc),I)
    def blob(s,c,r,cell,light,turn=1.,sway=.5,sub=1,sq=.86):
        V,I=ico(sub); q=V*(1+.16*np.sin(V@A(5,3,4)+s.r.random()*6)+.10*np.sin(V@A(-4,7,2)+s.r.random()*6))[:,None]; P=c+q*r*A(1,sq,1); s.add(P,V,s.uv(cell,np.arctan2(V[:,2],V[:,0])/6.28+.5,.5-.5*V[:,1]),np.c_[light*(.55+.45*np.clip(V[:,1]*.5+.5,0,1)),np.full(len(V),sway),np.full(len(V),turn),np.zeros(len(V))],I,2.)
    def card(s,c,n,up,w,h,cell,light,norm,turn=1.,sway=.6,own=None,curl=0.):
        n=n/np.linalg.norm(n); x=np.cross(up,n); x/=max(np.linalg.norm(x),1e-6); y=np.cross(n,x); P=np.array([c-x*w-y*h,c+x*w-y*h,c+x*w+y*h,c-x*w+y*h])-n*curl; N=np.array([norm+(p-c)*.35/max(w,h) for p in P]); s.add(P,N,s.uv(cell,A(0,1,1,0),A(1,1,0,0)),[[light*.88,sway,turn,0]]*2+[[light*1.08,sway,turn,0]]*2,[0,1,2,0,2,3],s.r.random() if own is None else own)
    # leaves in sprays all round a clump, as if it had been dabbed on with a big brush
    def clump(s,c,r,cells_,centre,n=20,size=.62,turn=1.,core='mass',lo=.0,hi=1.,sub=1,sq=.86):
        c=A(*c); 
        if core: s.blob(c,r*.80,core,.62*(lo+(1-lo)*.6)+.15,turn,.5,sub,sq)
        for i in range(n):
            y=1-2*(i+.5)/n; y=y*.96+.06; t=i*2.39996+s.r.random()*.5; q=np.sqrt(max(0,1-y*y)); d=A(q*np.cos(t),y,q*np.sin(t)); p=c+d*A(1,sq,1)*r*(.86+.16*s.r.random()); face=d+s.r.normal(size=3)*.34; up=A(0,1,0)*.7+s.r.normal(size=3)*.5; k=size*r*(.85+.35*s.r.random())
            o=p-centre; hgt=np.clip(.5+.5*(d[1]*.6+o[1]/max(abs(o).max(),.5)*.5),0,1); s.card(p,face,up,k,k,cells_[i%len(cells_)],.50+.58*hgt,d*.6+o/np.linalg.norm(o)*.5+A(0,.25,0),turn,.7)
    def strip(s,p,out,L,w,cell,light,rise,fall,norm=None,turn=0.,sway=.8,segs=2,own=None):    # a bough or a frond that goes out and hangs over
        side=np.cross(out,A(0,1,0)); V=[];N=[];U=[];Cc=[]
        for i in range(segs+1):
            u=i/segs; q=p+out*L*u+A(0,1,0)*(rise*u-fall*u*u)*L
            for sg in (-1,1): V.append(q+side*sg*w-A(0,.18*w,0)); N.append((norm if norm is not None else A(0,.9,0)+out*.6)+side*sg*.35); U.append(s.uv(cell,[.5+.5*sg],[1-u])[0]); Cc.append([light*(.62+.46*u),sway*u,turn,0])
        I=[]
        for i in range(segs): a=i*2; I+=[a,a+1,a+3,a,a+3,a+2]
        s.add(V,N,np.array(U),Cc,I,s.r.random() if own is None else own)
def ico(sub):
    t=(1+5**.5)/2; V=[(-1,t,0),(1,t,0),(-1,-t,0),(1,-t,0),(0,-1,t),(0,1,t),(0,-1,-t),(0,1,-t),(t,0,-1),(t,0,1),(-t,0,-1),(-t,0,1)]; F=[(0,11,5),(0,5,1),(0,1,7),(0,7,10),(0,10,11),(1,5,9),(5,11,4),(11,10,2),(10,7,6),(7,1,8),(3,9,4),(3,4,2),(3,2,6),(3,6,8),(3,8,9),(4,9,5),(2,4,11),(6,2,10),(8,6,7),(9,8,1)]; V=[A(*v)/np.linalg.norm(v) for v in V]
    for _ in range(sub):
        mem={}; G=[]
        def mid(a,b):
            k=(min(a,b),max(a,b))
            if k not in mem: v=V[a]+V[b]; V.append(v/np.linalg.norm(v)); mem[k]=len(V)-1
            return mem[k]
        for a,b,c in F: x,y,z=mid(a,b),mid(b,c),mid(c,a); G+=[(a,x,z),(b,y,x),(c,z,y),(x,y,z)]
        F=G
    return np.array(V),np.array(F).ravel()
S={}
def broad(name,seed,trunk,limbs,cells_,barkc,cards=20,size=.62,r0=.36,roots=.9,sub=1,far=False,leaf=1.):
    m=M(seed); P=np.array(trunk,float); t=np.linspace(0,1,len(P)); fine=np.linspace(0,1,4 if far else 8); Q=np.c_[[np.interp(fine,t,P[:,i]) for i in range(3)]].T
    if not far: Q[1:-1]+=m.r.normal(size=(6,3))*A(.05,0,.05)
    m.tube(Q,r0*(1-.62*fine),barkc,4 if far else 9,0 if far else roots,sway=.15); mid=np.mean([l[1] for l in limbs],0)*A(1,.86,1)
    for i,(at,c,r) in enumerate(limbs):
        a=A(*[np.interp(at,t,P[:,k]) for k in range(3)]); c=A(*c)
        if not far: b=(a*.45+c*.55)+A(0,-.25,0)+m.r.normal(size=3)*.12; m.tube([a,a*.6+b*.4+A(0,-.02,0),b,c],[r0*.42,r0*.33,r0*.24,r0*.10],barkc,5,v=(.2,.8),sway=.3)
        m.clump(c,r,cells_,mid,cards,size,lo=np.clip((c[1]-3)/5,0,1),sub=sub)
    S[name]=m
O=['oak_a','oak_b','oak_a']
oak1=[(.55,(1.9,4.3,.5),1.55),(.60,(-1.75,4.6,.9),1.60),(.75,(.3,4.7,-1.8),1.55),(.8,(-.5,5.1,1.85),1.35),(.9,(1.1,6.3,-.4),1.60),(1.,(-.9,6.7,-.3),1.65),(1.,(.25,7.6,.35),1.25)]
oak2=[(.45,(-2.2,3.7,-.3),1.35),(.55,(2.0,4.5,-.9),1.50),(.7,(.9,4.6,1.75),1.45),(.8,(-1.2,5.3,-1.4),1.45),(.95,(-.8,6.1,.9),1.60),(1.,(.9,6.8,-.2),1.50)]
t1=[(0,0,0),(.10,1.2,.05),(-.12,2.4,-.08),(.10,3.6,.05),(.0,5.0,.0)]; t2=[(0,0,0),(-.22,1.1,.10),(.12,2.2,.14),(.35,3.3,-.05),(.15,4.8,-.05)]
broad('oak_1',1,t1,oak1,O,'bark',20,.62,.40); broad('oak_2',2,t2,oak2,O,'bark',20,.62,.42,1.1)
bir=[(.5,(.75,4.4,.35),.95),(.6,(-.8,5.0,.2),1.0),(.7,(.1,5.3,-.9),.95),(.8,(.45,6.2,.55),1.0),(.95,(-.35,7.1,-.1),1.05),(1.,(.1,8.2,.0),.80)]; tb=[(0,0,0),(.14,1.8,.05),(-.05,3.6,.1),(.16,5.4,0),(.05,7.8,0)]
broad('birch',3,tb,bir,['birch'],'barkb',16,.70,.21,.5,0)
simple=lambda L,k: [(a,c,r*1.22) for a,c,r in L][::k]
broad('oak_mid',4,t1,[(.5,(1.7,4.4,.2),1.9),(.6,(-1.5,4.7,.8),1.9),(.8,(.0,4.9,-1.4),1.8),(1.,(-.1,6.8,.1),2.0)],O,'bark',9,.85,.40,0,0,True); broad('birch_mid',5,tb,[(.5,(.4,4.7,.2),1.25),(.7,(-.4,5.9,.0),1.3),(1.,(.1,7.6,0),1.1)],['birch'],'barkb',7,.90,.21,0,0,True)
def pine(name,seed,H,tiers,n,W,far=False,bend=.15):
    m=M(seed); r=m.r; y=np.linspace(0,1,3 if far else 7); P=np.c_[bend*np.sin(y*4),y*H,bend*.7*np.sin(y*5+1)]; m.tube(P,.29*(1-.93*y),'barkp',4 if far else 8,0 if far else .7,sway=.2)
    V,I=ico(0 if far else 1); lo=.24*H; c=V.copy(); u=np.clip(V[:,1]*.5+.5,0,1); cone=np.c_[V[:,0]*W*.50*(1-u*.93)**.9*1.05,lo+u*(H-lo-.3),V[:,2]*W*.50*(1-u*.93)**.9*1.05]; m.add(cone,V+A(0,.2,0),m.uv('massp',np.arctan2(V[:,2],V[:,0])/6.28+.5,1-u),np.c_[.42+.3*u,.3*u,0*u,0*u],I,.5)
    for t in range(tiers):
        q=t/(tiers-1); yy=.17*H+(H*.80)*q**.92; R=W*(1-q)**.80*(.92+.2*r.random())+.42; k=max(4,int(round(n*(1-.45*q))))
        for i in range(k):
            a=6.283*(i+r.random()*.55)/k+t*1.7; o=A(np.cos(a),0,np.sin(a)); x=A(np.interp(yy/H,y,P[:,0]),yy+r.normal()*.10,np.interp(yy/H,y,P[:,2])); L=R*(.84+.3*r.random()); m.strip(x,o,L,L*.40+.10,'pine',.62+.40*q,.10+.35*q,.46-.15*q,o*.75+A(0,.65,0),0.,.7,1 if far else 2)
    # the top: a point that grows out of the crown, never a leaf standing on its own above it
    k=4 if far else 7; th=np.linspace(0,2*np.pi,k+1); hs=A(.72,.86,1.035)*H; rs=A(.19,.11,.006)*W; V=[];N=[];U=[];K=[]
    for i,(h_,r_) in enumerate(zip(hs,rs)): x=A(np.interp(h_/H,y,P[:,0]),h_,np.interp(h_/H,y,P[:,2])); d=np.c_[np.cos(th),0*th,np.sin(th)]; V.append(x+d*r_); N.append(d+A(0,.45,0)); U.append(m.uv('massp',th/6.29,np.full(k+1,(.45,.22,.02)[i]))); K.append(np.tile([.66+.12*i,.24+.05*i,0,0],(k+1,1)))
    I=[]
    for i in range(2):
        for j in range(k): a=i*(k+1)+j; I+=[a,a+k+1,a+1,a+1,a+k+1,a+k+2]
    m.add(np.vstack(V),np.vstack(N),np.vstack(U),np.vstack(K),I,.5)
    S[name]=m
pine('pine_1',6,10.2,10,8,2.5); pine('pine_2',7,9.0,9,8,2.15,bend=.32); pine('pine_mid',8,10.0,6,6,2.6,True)
def far(name,seed,blobs,cell,cards,size,bark_=None):
    m=M(seed); 
    if bark_: m.tube([(0,0,0),(0,3.4,0)],[.34,.2],bark_,3)
    mid=np.mean([A(*b[0]) for b in blobs],0)
    for c,r,sq in blobs: m.clump(c,r,cell,mid,cards,size,sub=0,sq=sq)
    S[name]=m
far('oak_far',9,[((0,5.0,0),2.9,.95)],O,6,.80,'bark'); pine('pine_far',10,10.0,3,4,2.9,True)
# bushes
def bush(name,seed,L,cell,n,size,turn=1.,core='mass'):
    m=M(seed); mid=A(0,.2,0)
    for c,r in L: m.clump(c,r,cell,mid,n,size,turn,core,.3,sub=1,sq=.88)
    S[name]=m
bush('bush_1',11,[((0,.55,0),.74),((.62,.40,.25),.52),((-.50,.42,.38),.56),((-.1,.40,-.58),.50)],['bush'],15,.66); bush('bush_2',12,[((0,.72,0),.70),((.40,.38,-.30),.54),((-.48,.36,.10),.50)],['bush','bush','oak_b'],15,.68); bush('gorse',13,[((0,.50,0),.70),((.58,.38,.18),.50),((-.40,.36,-.42),.52)],['gorse'],15,.66,0.)
def tuft(name,seed,cell,n,w,h,spread,turn=0.,lean=.22):
    m=M(seed)
    for i in range(n): a=3.1416*i/n+m.r.random()*.4; o=A(np.cos(a),0,np.sin(a)); p=A(m.r.normal()*spread,0,m.r.normal()*spread); hh=h*(.8+.35*m.r.random()); x=A(-o[2],0,o[0]); tip=o*lean*hh*(1 if i%2 else -1)+A(0,hh,0); V=[p-x*w,p+x*w,p+x*w*1.05+tip,p-x*w*1.05+tip]; m.add(V,[A(0,1,0)+o*.2]*4,m.uv(cell,A(0,1,1,0),A(1,1,0,0)),[[.62,0,turn,0]]*2+[[1.05,1,turn,0]]*2,[0,1,2,0,2,3],m.r.random())
    S[name]=m
tuft('reeds',14,'reeds',5,.62,2.0,.30); tuft('grass',15,'grass',4,.52,.80,.20); tuft('flowers',16,'flowers',4,.50,.56,.26)
m=M(17)
for i in range(9): a=6.283*(i+m.r.random()*.6)/9; m.strip(A(0,.02,0),A(np.cos(a),0,np.sin(a)),.80+.35*m.r.random(),.30,'frond',.85,.95,.80,None,1.,.6,3)
S['bracken']=m
# stones: lumps with their sides knocked flat, sunk a little in the ground
def rocks(name,seed,L,sub=2):
    m=M(seed); r=m.r
    for i,(c,R,sq) in enumerate(L):
        V,I=ico(sub if i==0 else 1); q=V*A(1,sq,1)*(1+.10*np.sin(V@A(3,5,4)+r.random()*6))[:,None]
        for _ in range(11): n=r.normal(size=3)*A(1,.8,1); n/=np.linalg.norm(n); k=(.62+.22*r.random())*np.linalg.norm(n*A(1,sq,1)); q-=np.maximum(0,q@n-k)[:,None]*n
        T=(q*R)[I].reshape(-1,3,3); fn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); fn/=np.maximum(np.linalg.norm(fn,axis=1,keepdims=True),1e-9); fn*=np.sign((fn*T.mean(1)).sum(1,keepdims=True)); P=T.reshape(-1,3); N=np.repeat(fn,3,0)*.75+(P/np.linalg.norm(P,axis=1,keepdims=True))*.25
        F=np.repeat(fn,3,0); flat=F[:,1]>.70; L2=np.maximum(np.hypot(F[:,0],F[:,2]),1e-6); side=(P[:,0]*F[:,2]-P[:,2]*F[:,0])/L2; h=P[:,1]/(R*sq)*.5+.5; m.add(P+A(*c),N,m.uv('rock',np.clip(np.where(flat,P[:,0],side)/(2.4*R)+.5,0,1),np.clip(np.where(flat,.13+.11*P[:,2]/R,1-.92*h),0,1)),np.c_[.58+.50*h+.06*np.repeat(r.normal(size=len(T)),3),0*h,0*h,1+0*h],np.arange(len(P)))
    S[name]=m
rocks('stone_1',21,[((0,.34,0),.92,.80),((.98,.14,.32),.46,.75),((-.72,.08,.66),.30,.8)]); rocks('stone_2',22,[((0,.26,0),1.02,.52),((-.70,.40,-.35),.60,.95)]); rocks('stone_3',23,[((0,.16,0),.44,.8),((.62,.10,.20),.32,.75),((-.35,.09,.55),.27,.7),((.20,.07,-.62),.22,.8),((-.66,.06,-.20),.18,.8)],1); rocks('stone_4',24,[((0,.62,0),.66,1.55),((.52,.22,.40),.50,.85),((-.50,.10,.42),.30,.7)])
# what is left of a felled tree: the foot of it, and its rings
m=M(25); m.tube([(0,0,0),(.02,.16,0),(.03,.34,.01)],[.40,.36,.345],'bark',10,1.0,v=(.0,.35)); th=np.linspace(0,2*np.pi,11)[:-1]; m.add(np.r_[[(.03,.375,.01)],np.c_[.03+.34*np.cos(th),np.full(10,.335)+.03*np.sin(th*3),.01+.34*np.sin(th)]],[(0,1,0)]*11,m.uv('rings',np.r_[.5,.5+.49*np.cos(th)],np.r_[.5,.5+.49*np.sin(th)]),(1.,0,0,1),[[0,1+i,1+(i+1)%10][k] for i in range(10) for k in (0,2,1)]); S['stump']=m
# palisades: stakes with their bark on and axed points, split rails lashed along them, and the gateway of a village. A run goes along x.
def point(m,x,y,z,r,h,k,ph,seed_=0):
    th=np.linspace(0,2*np.pi,k+1)+ph; tip=A(x+r*.25*np.sin(ph*3),y+h,z+r*.2)
    for a,b in zip(th,th[1:]):
        P=[A(x+r*np.cos(a),y+.05*np.sin(a*2),z+r*np.sin(a)),A(x+r*np.cos(b),y+.05*np.sin(b*2),z+r*np.sin(b)),tip]; n=A(np.cos((a+b)/2),.45,np.sin((a+b)/2)); g=.86+.26*m.r.random(); u=m.r.random()*.7; m.add(P,[n]*3,m.uv('hewn',A(u,u+.25,u+.12),A(.9,.9,.2)),(g,0,0,1),[0,2,1])
def baulk(m,a,b,w,h,light=1.,cell='hewn',up=(0,1,0)):          # a timber from a to b, w across and h deep
    a,b=A(*a),A(*b); d=(b-a)/np.linalg.norm(b-a); s=np.cross(up,d); s/=np.linalg.norm(s); u=np.cross(d,s); q=[(-1,-1),(1,-1),(1,1),(-1,1)]; off=[s*i*w/2+u*j*h/2 for i,j in q]
    for k in range(4): n=off[k]+off[(k+1)%4]; g=light*(.86+.2*m.r.random()); o=m.r.random()*.6; m.add([a+off[k],a+off[(k+1)%4],b+off[(k+1)%4],b+off[k]],[n]*4,m.uv(cell,A(o,o+.35,o+.35,o),A(0,0,1,1)),(g,0,0,1),[0,2,1,0,3,2])
    for p,n in ((a,-d),(b,d)): m.add([p+o for o in off],[n]*4,m.uv('rings',A(.2,.8,.8,.2),A(.2,.2,.8,.8)),(light,0,0,1),[0,1,2,0,2,3] if n is not d else [0,2,1,0,3,2])
def lash(m,c,d,r,w=.16):                       # rope wound round a timber that runs along d
    d=A(*d); c=A(*c); m.tube([c-d*w/2,c,c+d*w/2],[r,r*1.06,r],'rope',7,0,1.3)
for i,(R,H,b) in enumerate(((.265,3.15,.06),(.235,3.45,-.07),(.285,2.9,.04))):
    m=M(40+i); m.tube([(0,-.5,0),(b*.5,1.1,.02),(b,2.2,-.02),(b*.6,H,.01)],[R*1.08,R,R*.96,R*.90],'bark',7,0,1.05); point(m,b*.6,H,.01,R*.92,.62,7,i*1.3); S['stake_%d'%(i+1)]=m
m=M(44); m.tube([(0,-.5,0),(0,3.1,0)],[.27,.25],'bark',4,0,1.05); point(m,0,3.1,0,.25,.6,4,0); S['stake_far']=m
m=M(45); m.tube([(-1.04,.02,0),(-.3,-.03,.01),(.4,.03,0),(1.04,-.01,0)],[.085,.10,.09,.08],'hewn',6,0,1.15); [lash(m,(x,0,0),(1,0,0),.125,.15) for x in (-.62,.36)]; S['rail']=m
m=M(46)
for z in (-2.75,2.75):
    m.tube([(0,-.6,z),(.04,1.6,z+.03),(-.02,3.2,z-.03),(0,4.75,z)],[.36,.32,.30,.29],'bark',9,.35,1.05); s_=-np.sign(z)
    baulk(m,(0,2.95,z+s_*.12),(0,4.12,z+s_*1.35),.20,.22,.95,up=(1,0,0)); lash(m,(0,4.1,z),(0,1,0),.36,.34); lash(m,(0,2.75,z),(0,1,0),.345,.20)
m.tube([(.03,4.30,-3.35),(0,4.24,-1.2),(.02,4.22,1.1),(-.02,4.32,3.35)],[.20,.23,.23,.19],'bark',8,0,1.1)
for z in (-2.75,-.9,.9,2.75):
    for sx in (-1,1): baulk(m,(sx*1.02,4.62,z),(0,5.42,z),.13,.14,.9,up=(0,0,1))
    baulk(m,(-.8,4.74,z),(.8,4.74,z),.13,.15,.9)
for sx in (-1,1):                              # a little roof of split boards, no two of a length
    for i in range(17):
        z=-3.44+i*.43; o=m.r.random()*.16; L=A(sx*(1.12+o),4.62-o*.75+m.r.normal()*.02,z+m.r.normal()*.02); baulk(m,L,(sx*-.03,5.56+m.r.normal()*.02,z),.41,.055,.80+.3*m.r.random(),up=(sx*.6,.8,0))
baulk(m,(0,5.60,-3.62),(0,5.56,3.62),.16,.10,.85); S['gateway']=m
# bridges, a section of two metres at a time along x, with the top of the planks where people walk
m=M(50); x=-1.0
while x<.98:                                   # planks as they came from the axe: no two of a width or a length
    w=min(.24+.12*m.r.random(),1.0-x); w=1.0-x if 1.0-x-w<.14 else w; a,b=1.78+.16*m.r.random(),1.78+.16*m.r.random(); t=m.r.normal()*.012; y=-.045+m.r.normal()*.008
    baulk(m,(x+w/2+t,y,-a),(x+w/2-t,y+m.r.normal()*.008,b),w-.025,.09,.78+.34*m.r.random()); x+=w
for z in (-1.25,0,1.25): m.tube([(-1.03,-.27,z),(0,-.29,z+.02),(1.03,-.27,z)],[.17,.18,.17],'bark',7,0,.95)
S['bridge_deck']=m
m=M(51); m.tube([(0,-.55,0),(.02,.5,.01),(0,1.12,-.01)],[.12,.11,.105],'bark',7,0,1.05); point(m,0,1.12,-.01,.10,.17,7,.4)
m.tube([(-1.04,.96,.12),(-.3,.91,.12),(.4,.98,.12),(1.04,.95,.12)],[.075,.085,.08,.07],'hewn',6,0,1.15); m.tube([(-1.04,.50,.11),(0,.46,.12),(1.04,.51,.11)],[.055,.06,.055],'hewn',5,0,1.05)
lash(m,(0,.94,.06),(1,0,0),.135,.14); baulk(m,(.04,-.12,-.52),(.02,.62,-.09),.09,.09,.95,up=(1,0,0)); S['bridge_rail']=m      # +z is the way over, -z the water
m=M(52)
for z in (-1.42,1.42): m.tube([(0,-7,z*1.22),(.03,-2.4,z*1.06),(0,-.36,z)],[.23,.21,.20],'bark',8,0,1.); lash(m,(0,-.72,z*1.01),(0,1,0),.235,.26)
m.tube([(.0,-.56,-2.05),(0,-.58,0),(0,-.55,2.05)],[.16,.18,.16],'bark',8,0,1.05)
for k,z in ((.2,1),(-.2,-1)): baulk(m,(k,-.8,-1.45*z),(k,-2.5,1.5*z),.10,.17,.9,up=(1,0,0))
S['bridge_piles']=m
m=M(53)                                        # where it comes down on the bank: a log to step over, and a stout post to either side
m.tube([(0,-.12,-2.0),(.03,-.10,0),(0,-.12,2.0)],[.15,.16,.15],'bark',8,0,1.05)
for z in (-1.92,1.92): m.tube([(0,-.8,z),(.02,.7,z),(0,1.5,z)],[.20,.17,.165],'bark',8,.25,1.05); point(m,0,1.5,z,.16,.30,8,z); lash(m,(0,.95,z),(0,1,0),.19,.26)
S['bridge_end']=m
# ---- written down
buf=b''; acc=[]; views=[]; meshes=[]; nodes=[]
def put(a,t,ct,target):
    global buf
    while len(buf)%4: buf+=b'\0'
    views.append(dict(buffer=0,byteOffset=len(buf),byteLength=a.nbytes,target=target)); acc.append(dict(bufferView=len(views)-1,componentType=ct,count=len(a),type=t,**(dict(min=a.min(0).tolist(),max=a.max(0).tolist()) if t=='VEC3' else {}))); buf+=a.tobytes(); return len(acc)-1
for n,m in S.items():
    f=lambda L: np.vstack(L).astype(np.float32); V=f(m.V); C4=np.clip(f(m.C),0,1.3)/1.3*A(1,1.3,1.3,1.3); C4=np.clip(C4,0,1).astype(np.float32); I=np.concatenate(m.I).astype(np.uint32)
    meshes.append(dict(name=n,primitives=[dict(attributes=dict(POSITION=put(V,'VEC3',5126,34962),NORMAL=put(f(m.N),'VEC3',5126,34962),TEXCOORD_0=put(f(m.U),'VEC2',5126,34962),TEXCOORD_1=put(f(m.U2),'VEC2',5126,34962),COLOR_0=put(C4,'VEC4',5126,34962)),indices=put(I,'SCALAR',5125,34963))])); nodes.append(dict(name=n,mesh=len(meshes)-1)); print(n,len(I)//3,'triangles',V.min(0).round(1),V.max(0).round(1))
json.dump(dict(asset=dict(version='2.0'),scene=0,scenes=[dict(nodes=list(range(len(nodes))))],nodes=nodes,meshes=meshes,accessors=acc,bufferViews=views,buffers=[dict(byteLength=len(buf),uri='data:application/octet-stream;base64,'+base64.b64encode(buf).decode())]),open(out+'/woods.gltf','w'))
