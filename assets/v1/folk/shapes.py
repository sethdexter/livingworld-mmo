from sculpt import *
K=lambda src,**d: (lambda **k: Mat(src,**{**d,**k}))
WOOL=K('wool',k=.85,tint=(.84,.85,.84),edge=.55,mottle=.16); LINEN=K('linen',k=.6,edge=.4,mottle=.14,dab=.024); SKIN=K('skin',tint=(.94,.98,.92),deep=.95,edge=.12,mottle=.07,dab=.013); GREEN=K('trouser',edge=.4,mottle=.16)
BOOT=K('boot',lift=.88,edge=.8,mottle=.18,dab=.020); BELT=K('leather',edge=.85,dab=.018); BRASS=K('leather',k=.5,edge=.9,dab=.010,cols=((44,26,16),(102,72,44),(150,114,70)))
HAIR=lambda c=1,**k: Mat('wool',**{**dict(edge=.45,k=.6,dab=.012,cols=((24,15,11),(70*c,46*c,31*c),(116*c,80*c,54*c))),**k})
DARK=Mat('leather',edge=0,cols=((16,11,10),(34,23,20),(56,40,34)))
EYE=Mat('skin',k=0,edge=0,mottle=0,cols=((70,54,46),(158,138,118),(196,178,156)))
RED=K('wool',tint=(1.12,.66,.62),k=.7,edge=.5,mottle=.16); BLUE=K('wool',tint=(.66,.88,1.16),k=.7,edge=.5,mottle=.16)
mx=lambda P: np.stack([np.abs(P[:,0]),P[:,1],P[:,2]],1)

# ---- heads. Pivot is the base of the neck; the face looks along +z, chin about .10, crown about .52
def face(nose=1.,jaw=1.,soft=0.):
    def f(P):
        M=mx(P); L=P[:,0]*1.0
        skull=smin(.05,ell(P,(0,.35,-.005),(.165,.185,.185)),ell(P,(0,.225,.045),(.128*jaw,.125,.125)))
        d=smin(.035,skull,ell(M,(.085,.225,.105),(.052,.045,.045)),ell(P,(0,.135,.105),(.066*jaw,.045,.052)))            # cheeks, chin
        d=smin(.03,d,ell(M,(.062,.335,.140),(.062,.024-.006*soft,.036),(0,18,-10+4*soft)))                                # heavy brow, sad slope
        d=smax(.022,d,-ell(M,(.066,.288,.178),(.040,.024,.030)))                                                          # sockets
        d=smin(.014,d,ell(M,(.066,.258,.142),(.036,.011,.022),(0,18,-6)))                                                 # bags
        n=chain(P,[(0,.325,.158,.022),(0,.285,.190,.026*nose),(0,.235,.222*(.9+.1*nose),.042*nose)],.02)                  # big drooping nose
        n=smin(.016,n,ell(M,(.030*nose,.228,.188),(.020*nose,.018*nose,.024))); d=smin(.016,d,n)
        d=smax(.008,d,-ell(M,(.016,.198,.206),(.008,.008,.012)))
        d=smin(.018,d,ell(P,(0,.187,.150),(.058,.018,.030)))                                                              # muzzle
        d=smax(.007,d,-cap(M,(0,.171,.182),(.046,.162,.150),.0045))                                                       # downturned mouth
        d=smin(.010,d,ell(P,(0,.157,.160),(.036,.011,.018)))                                                              # lower lip
        d=smax(.012,d,-cap(M,(.046,.238,.168+.006*soft),(.066,.168,.140+.006*soft),.006))                                                     # folds beside the nose
        ear=smin(.01,ell(M,(.172,.285,-.005),(.020,.050,.034),(0,-25,8)),ell(M,(.165,.245,.0),(.014,.020,.020))); ear=smax(.01,ear,-ell(M,(.192,.288,.006),(.010,.032,.018),(0,-25,8)))
        d=smin(.014,d,ear); return smin(.04,d,cap(P,(0,-.02,-.03),(0,.18,.0),.088,.080))
    return f
def eyes(P): return ell(mx(P),(.064,.284,.142),(.030,.026,.026))
def lids(d=.0): return lambda P: smin(.006,smax(.004,ell(mx(P),(.064,.284,.143),(.0345,.031,.0305)),(.284-d)-P[:,1]+.25*(mx(P)[:,0]-.064)),smax(.004,ell(mx(P),(.064,.282,.142),(.034,.029,.029)),P[:,1]-.268))
def brows(P): return smin(.008,chain(mx(P),[(.022,.336,.182,.010),(.060,.338,.180,.013),(.108,.316,.150,.007)],.008))-.0025*noise(P*A(1,.4,1),90)
def locks(rows,k=.014):                                            # hair in heavy painted clumps
    return lambda P: smin(k,*[chain(P,r,.01) for r in rows])
def mop(s,parting=.03,long=0.,back=True):                           # messy fringe and sides
    r=np.random.default_rng(s); rows=[]
    for a in np.linspace(-152,152,27 if back else 21):
        t=np.radians(a+r.uniform(-5,5)); sx,cz=np.sin(t),np.cos(t); fr=max(0,cz)
        end=.345+.02*r.uniform(-1,1.2) if fr>.6 else (.255-long+.03*r.uniform(-1,1))
        w=.023+.005*r.random(); rows.append([(.035*sx+parting,.525,-.01+.03*cz,w*.8),(.125*sx,.478+.012*r.random(),-.012+.150*cz,w),(.178*sx+.01*r.uniform(-1,1),(.42+end)/2+.03,-.014+.196*cz,w*.85),(.180*sx+.02*r.uniform(-1,1),end,-.012+(.200 if fr>.6 else .182)*cz,.007)])
    f=locks(rows,.012); return lambda P: smin(.02,ell(P,(0,.375,-.022),(.180,.170,.190))+.35*np.maximum(0,.36-P[:,1]+np.maximum(0,P[:,2]+.02)*1.4),f(P))-.0014*np.sin(np.arctan2(P[:,0],P[:,2]+.02)*46+7*noise(P,7))-.004*noise(P*A(1,.5,1),26)
def facepaint(stubble=1.,soft=0.,iris=(70,62,44)):
    def f(P,N,C,ms,top,v):
        M=mx(P); sk=top==0; C=C.copy()
        def mix(m,col,a): a=np.clip(a,0,1)*m; C[:]=C+(A(*col)/255*(.55+.75*v[:,None])-C)*a[:,None]
        g=lambda c,r: np.exp(-(((M-A(*c))/A(*r))**2).sum(1))
        mix(sk,(196,86,66),.42*g((0,.230,.235),(.045,.04,.05))); mix(sk,(190,88,68),.24*g((.092,.235,.13),(.045,.04,.06)))          # ruddy nose and cheeks
        mix(sk,(96,50,48),.55*g((.066,.270,.16),(.045,.024,.05))); mix(sk,(150,66,56),.5*g((0,.165,.17),(.05,.012,.04)))              # tired eyes, lips
        mix(sk,(176,78,60),.25*g((.18,.28,0),(.03,.06,.05)))
        jaw=ss(.225,.165,P[:,1]+.35*np.maximum(0,.09-M[:,2]))*ss(.03,.07,P[:,1])*(P[:,2]>-.02); mix(sk,(84,66,56),stubble*jaw*(.55+.45*noise(P,130)))
        wr=np.maximum.reduce([np.exp(-((P[:,1]-y-.010*np.cos(P[:,0]*30+y*90))/.0028)**2) for y in (.385,.405)])*ss(.10,.05,M[:,0])*(P[:,2]>.1); mix(sk,(92,46,38),.5*wr*(1-soft))
        crow=np.exp(-((np.abs(((M[:,1]-.283)/np.maximum(M[:,0]-.09,.01)))%.55-.27)/.07)**2)*ss(.100,.112,M[:,0])*ss(.145,.125,M[:,0])*(np.abs(M[:,1]-.283)<.03)*(P[:,2]>.06); mix(sk,(100,50,42),.45*crow*(1-soft))
        i=[k for k,m in enumerate(ms) if m is EYE][0]; e=top==i; d=np.linalg.norm((M-A(.060,.280,.168))[:,:2],axis=1)
        C[e&(d<.0125)]=A(*iris)/255; C[e&(d<.0062)]=.05; C[e&(d>.0125)&(d<.0145)]*=.45; hl=np.linalg.norm((P-A(0,.2845,0))[:,:2]-np.sign(P[:,:1])*A(.060,0)-A(.004,0),axis=1)<.0032; C[e&hl]=.95
        return C
    return f
def hood(s=3):                                                      # wide and pointed, its folds running down into the cloak
    def f(P):
        Q=P.copy(); Q[:,0]-=.05*ss(.45,.7,P[:,1])
        o=smin(.10,ell(Q,(0,.31,-.02),(.245,.250,.250)),chain(Q,[(0,.43,-.04,.18),(.0,.545,-.13,.095),(.02,.57,-.225,.050),(.035,.535,-.285,.026)],.07),ell(Q,(0,.07,-.03),(.205,.20,.205)),ell(Q,(0,.37,.075),(.225,.200,.215)))
        a=np.arctan2(Q[:,1]-.50,Q[:,2]+.24); w=ss(.15,-.02,Q[:,2])*ss(.10,.30,np.hypot(Q[:,1]-.50,Q[:,2]+.24))
        o=o-.016*np.sin(a*13+2.5*noise(Q,4,s)+np.abs(Q[:,0])*8)*w-.010*np.sin(Q[:,1]*30+np.abs(Q[:,0])*22+3*noise(Q,6,s))*ss(.22,.05,Q[:,1])-.008*fbm(Q,9,s)
        i=smin(.05,ell(Q,(0,.315,.05),(.198,.215,.225)),ell(Q,(0,.27,.17),(.178,.205,.22)),ell(Q,(0,.04,.05),(.17,.13,.20)))
        d=smax(.018,o,-i); edge=.215+.014*noise(Q,22,s)+.20*(Q[:,1]-.34)-1.9*np.maximum(0,.175-Q[:,1]); return smax(.012,d,Q[:,2]-edge)
    return f
# ---- body. Pivot at the ground between the feet.
ST=lambda y: .185*ss(.78,1.24,y)                                    # the stoop
def rows(*r): return [(y,a,b,float(ST(y))+c) for y,a,b,c in r]
TORSO=rows((1.36,.09,.09,.02),(1.31,.14,.12,.0),(1.26,.21,.16,-.01),(1.18,.285,.215,-.02),(1.06,.315,.25,-.01),(.96,.305,.25,.02),(.89,.292,.238,.03),(.81,.325,.265,.02),(.68,.355,.29,.01),(.42,.395,.32,0.))
def tunic(s,hem=.54,n=10):
    fo=folds(n,s,lambda y: .006+.026*ss(.87,.58,y)+.010*ss(.92,1.0,y)*ss(1.26,1.08,y))
    def f(P):
        d=lathe(P,TORSO,fo)-.006*fbm(P*A(1,.6,1),14,s); th=np.arctan2(P[:,0],P[:,2]); h=hem+ragged(th,s,.045)
        inner=lathe(P,[(y,a-.035,b-.035,c) for y,a,b,c in TORSO],fo); d=smax(.012,d,-np.maximum(inner,P[:,1]-.80)); return np.maximum(d,h-P[:,1])
    return f
def band(y,h,out,tilt=.0,src=TORSO):
    def f(P):
        q=P[:,1]-y-tilt*P[:,0]-.05*(P[:,2]); return smax(.010,lathe(P,src)-out,np.abs(q)-h)
    return f
CAPE=[(1.49,.17,.16,.14),(1.43,.235,.205,.14),(1.36,.305,.25,.135),(1.27,.395,.31,.13),(1.17,.465,.35,.125),(1.02,.525,.375,.09),(.80,.555,.39,.03),(.40,.58,.41,-.03)]
def cape(s,front_y=1.09,side=.98,back=.56,gap=.55,pinch=1.27,scale=1.):
    pr=[(y,a*scale,b*scale,c) for y,a,b,c in CAPE]; f1=folds(11,s,lambda y: .005+.046*ss(1.40,.95,y),.75); fo=lambda th,y,P: f1(th,y,P)+.032*np.sin(np.arctan2(P[:,0],1.33-y)*9+2*noise(P,5,s))*(P[:,2]>.1)*ss(.04,.13,np.hypot(P[:,0],1.27-y))*ss(.42,.25,np.hypot(P[:,0],1.27-y))*ss(1.42,1.32,y)
    def f(P):
        d=np.abs(lathe(P,pr,fo)+.013)-.0135; th=np.arctan2(P[:,0],P[:,2]-.08); c=np.cos(th); h=np.where(c>0,side+(front_y-side)*c**2,side+(back-side)*ss(0,.75,-c))+ragged(th,s,.05)
        d=smax(.008,d,h-P[:,1]); open_=(pinch-P[:,1])*gap+.012*noise(P,16,s)-np.abs(P[:,0]-.015); d=smax(.012,d,-ell(P,(0,1.44,.38),(.20,.150,.24))); return np.where(P[:,2]>.05,smax(.008,d,open_-.002),d)
    return f
def ring(P,c,rx,ry,w,rot=(0,0,0)):
    q=(P-A(*c))@R(*rot); a=np.sqrt((q[:,0]/rx)**2+(q[:,1]/ry)**2); return np.sqrt(((a-1)*min(rx,ry))**2+q[:,2]**2)-w
def loop(P,pts,w): return np.min([cap(P,a,b,w) for a,b in zip(pts,pts[1:]+pts[:1])],0)     # metal bent through points
def pouch(c,yaw,k=1.32):
    C=A(*c); return [(m,(lambda f: lambda P: f((P-C)/k+C)*k)(f)) for m,f in _pouch(c,yaw)]
def _pouch(c,yaw):
    r=(0,yaw,0); a=R(*r); at=lambda x,y,z: tuple(A(*c)+a@A(x,y,z))
    return [(BELT(),lambda P: smin(.02,box(P,at(0,-.02,0),(.066,.058,.036),.026,r),ell(P,at(0,-.05,.005),(.074,.05,.045),r))-.003*fbm(P,20)),
            (BELT(),lambda P: smin(.006,smax(.006,box(P,at(0,.018,.012),(.072,.040,.040),.014,r),-((P-A(*at(0,-.012,0)))@a)[:,1]-.0+np.abs(((P-A(*at(0,0,0)))@a)[:,0])*.45-.02),box(P,at(-.04,.075,-.004),(.012,.05,.024),.006,r),box(P,at(.04,.075,-.004),(.012,.05,.024),.006,r))),
            (BRASS(),lambda P: ell(P,at(0,-.012,.054),(.010,.010,.008),r))]
# ---- limbs, made for the right side in their own space, mirrored for the left
def upper(m,s): return [(m,lambda P: smin(.03,ell(P,(0,-.060,0),(.088,.085,.086)),lathe(P,[(-.05,.08,.08,0),(-.08,.106,.10,0),(-.2,.10,.095,0),(-.33,.108,.103,0),(-.41,.085,.085,0)],folds(5,s,lambda y: .007+.004*ss(-.2,-.35,y))))-.004*np.sin(P[:,1]*45+4*noise(P,8,s)+P[:,2]*20)*ss(-.12,-.3,P[:,1])-.003*fbm(P,20,s))]
def hand(P):                                                          # a right hand hanging: thumb to the front, palm to the thigh (+x)
    P=P*A(-1,1,1); P=(P-A(0,-.20,0))/1.42+A(0,-.20,0)
    d=smin(.02,ell(P,(0,-.262,.0),(.042,.060,.060)),ell(P,(.006,-.285,.012),(.040,.045,.058)),cap(P,(0,-.18,0),(0,-.23,0),.042,.044))
    for i,z in enumerate((.046,.017,-.013,-.040)):
        q=1-.10*abs(i-1.2); d=smin(.009,d,chain(P,[(.012,-.300,z,.0205),(.020,-.348*(.5+.5*q),z*1.04,.0195),(-.006,-.378*(.45+.55*q),z*1.02,.0185),(-.034,-.362*(.5+.5*q),z,.016)],.008))
    d=smin(.010,d,*[ell(P,(.024,-.302,z),(.014,.015,.0125)) for z in (.046,.017,-.013,-.040)])
    return smin(.013,d,chain(P,[(-.008,-.235,.046,.024),(-.022,-.285,.078,.0215),(-.034,-.325,.074,.018)],.010))*1.42
def fore(m,s,rolled=True):
    cuff=(lambda P: smin(.012,lathe(P,[(.07,.07,.07,0),(.03,.086,.084,0),(-.06,.106,.10,0),(-.12,.088,.086,0)],folds(5,s,lambda y:.005)),smin(.008,*[ring(P[:,[0,2,1]],(0,.0,y),r,r*.96,w,(4*t,6*t,0)) for y,r,w,t in ((-.10,.078,.025,1),(-.132,.074,.022,-1))]))-.004*fbm(P,22,s)) if rolled else (lambda P: lathe(P,[(.07,.07,.07,0),(.03,.098,.094,0),(-.10,.092,.088,0),(-.18,.084,.08,0),(-.215,.092,.088,0)],folds(7,s,lambda y:.006))-.002*np.sin(P[:,1]*50+4*noise(P,8,s))-.003*fbm(P,22,s))
    arm=lambda P: smin(.02,hand(P),cap(P,(0,-.02,0),(0,-.13,.004),.062,.068),cap(P,(0,-.13,.004),(0,-.21,0),.068,.056))
    return [(SKIN(),arm),(m,cuff)]
def handpaint(P,N,C,ms,top,v):
    s=top==0; C=C.copy(); k=s*np.exp(-((P[:,1]+.31)/.016)**2)*(P[:,0]<.0); C+=(A(196,92,72)/255*(.5+.8*v[:,None])-C)*(k*.4)[:,None]; g=(s*ss(-.28,-.39,P[:,1])*(.3+.35*noise(P,30)))[:,None]; C=C+(A(92,62,48)/255-C)*np.clip(g,0,.6); return C
def thigh(m,s): return [(m,lambda P: smin(.03,ell(P,(0,-.02,0),(.125,.10,.115)),lathe(P,[(.05,.10,.10,0),(-.1,.14,.135,0),(-.25,.15,.145,0),(-.37,.14,.135,0),(-.45,.09,.09,0)],folds(5,s,lambda y:.008)))-.004*fbm(P,18,s))]
def shin(m,s,z=1.):
    baggy=lambda P: lathe(P,[(.07,.09,.09,0),(.02,.142,.138,.004),(-.08,.156,.150,.010),(-.15,.140,.134,.0),(-.19,.09,.09,0)],folds(6,s,lambda y:.012))-.009*np.sin(P[:,1]*60+4*noise(P,8,s))*ss(.03,-.08,P[:,1])
    def boot(P):
        sh=lathe(P,[(-.17,.102,.10,.0),(-.27,.092,.094,-.004),(-.34,.092,.10,0),(-.42,.09,.105,.01)])-.007*np.sin(P[:,1]*75+3*noise(P,9,s))*ss(-.40,-.30,P[:,1])
        ft=smin(.05,ell(P,(-.01,-.355,.10),(.090,.080,.150)),ell(P,(-.012,-.362,.195),(.102,.074,.098)),ell(P,(0,-.37,-.035),(.082,.075,.075)))-.004*np.sin(P[:,2]*80+2*noise(P,9,s))*ss(.17,.08,P[:,2])
        return smax(.010,smin(.03,sh,ft),-.405-P[:,1])
    def sole(P):
        q=P.copy(); q[:,1]=0; o=smin(.05,ell(q,(-.012,0,.185),(.115,.2,.118)),ell(q,(-.006,0,.08),(.088,.2,.13)),ell(q,(0,0,-.03),(.092,.2,.090))); return smax(.008,o,np.abs(P[:,1]+.413)-.020)
    cuff=lambda P: smax(.008,lathe(P,[(-.12,.120,.116,0),(-.17,.134,.13,0),(-.25,.130,.126,0)],folds(5,s+2,lambda y:.006)),-.215+ragged(np.arctan2(P[:,0],P[:,2]),s,.02)-P[:,1])
    return [(m,baggy),(BOOT(),boot),(DARK,sole),(BELT(lift=1.05),cuff)]
def mud(y0,y1,col=(74,58,42)): return lambda P,C: C+(A(*col)/255*(.6+.6*C.mean(1,keepdims=True)/.35)-C)*(np.clip(ss(y1,y0,P[:,1])+.45*fbm(P,16,8)*(P[:,1]<y1+.05),0,1)*.7)[:,None]
def shinpaint(P,N,C,ms,top,v): return mud(-.44,-.30)(P,C)
def tree(z=.158,x=.325): return dict(body=(None,(0,0,0),'body',0),head=(None,(0,1.215,z+.095),'head',0),arm_r=(None,(-x,1.24,z),'arm',0),forearm_r=('arm_r',(0,-.36,0),'fore',0),leg_r=(None,(-.165,.79,0),'leg',0),shin_r=('leg_r',(0,-.36,0),'shin',0),
    arm_l=(None,(x,1.24,z),'arm',1),forearm_l=('arm_l',(0,-.36,0),'fore',1),leg_l=(None,(.165,.79,0),'leg',1),shin_l=('leg_l',(0,-.36,0),'shin',1))
def big(k,layers): return [(m,(lambda f: lambda P: f(P/k)*k)(f)) for m,f in layers]
def limbs(top,legs,s,rolled=True): return [Part('arm',(-.16,-.44,-.16),(.16,.12,.16),.008,190,upper(top,s)),Part('fore',(-.17,-.50,-.17),(.17,.10,.17),.0055,760,fore(top,s,rolled),handpaint),
    Part('leg',(-.18,-.53,-.18),(.18,.12,.18),.009,150,thigh(legs,s)),Part('shin',(-.2,-.45,-.2),(.2,.10,.34),.007,460,shin(legs,s),shinpaint)]
def neckline(tf,ys=(1.20,1.155,1.11),w=.022):                           # the laced slit at the throat
    z=[front(tf,0,y) for y in ys]; e=[(x,y,front(tf,x,y)+.004) for y in ys for x in (-w,w)]
    slit=lambda P: smax(.004,chain(P,[(0,ys[0]+.03,z[0]-.004,.014),(0,ys[1],z[1]-.002,.011),(0,ys[2]-.015,z[2]-.004,.005)],.006),z[0]*0-1)
    lace=lambda P: smin(.002,*[cap(P,a,b,.0062) for a,b in ((e[0],e[3]),(e[1],e[2]),(e[2],e[5]),(e[3],e[4]))],cap(P,e[4],(e[4][0]-.012,ys[2]-.07,z[2]+.010),.005),cap(P,e[5],(e[5][0]+.006,ys[2]-.055,z[2]+.012),.005)); return [(DARK,slit),(BELT(),lace)]
