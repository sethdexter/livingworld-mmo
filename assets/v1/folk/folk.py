import sys; from sculpt import *
WOOL =lambda **k: Mat((24,17,18),(92,66,49),(146,110,80),'cloth_wool_brown',.28,.55,**{**dict(edge=.45,mottle=.18),**k})
LINEN=lambda **k: Mat((52,40,38),(158,134,104),(212,192,156),'cloth_linen_dirty',.3,.6,**{**dict(edge=.35,mottle=.16),**k})
SKIN =lambda **k: Mat((74,34,30),(176,116,86),(214,160,124),'cloth_linen_dirty',.10,.5,**{**dict(edge=.12,mottle=.10),**k})
GREEN=lambda **k: Mat((20,20,16),(80,76,50),(126,118,80),'cloth_wool_brown',.28,.5,**{**dict(edge=.35,mottle=.2),**k})
BOOT =lambda **k: Mat((22,15,14),(86,60,45),(158,116,82),'leather_worn',.5,.4,**{**dict(edge=.75,mottle=.2),**k})
BELT =lambda **k: Mat((26,16,14),(98,60,40),(160,108,72),'leather_worn',.45,.35,**{**dict(edge=.8),**k})
BRASS=lambda **k: Mat((30,20,14),(118,86,50),(196,156,96),'leather_worn',.25,.3,**{**dict(edge=.9),**k})
HAIR =lambda c=1,**k: Mat((26,14,12),(94*c,58*c,36*c),(156*c,104*c,66*c),'cloth_wool_brown',.2,.5,**{**dict(edge=.5),**k})
DARK =Mat((14,10,10),(30,20,18),(48,34,30),'leather_worn',.3,.4,0,0,.1)
EYE  =Mat((96,76,66),(176,158,138),(204,190,170),'cloth_linen_dirty',0,.5,0,0,0)
RED  =lambda **k: Mat((34,14,16),(118,50,40),(172,92,70),'cloth_wool_brown',.28,.5,**{**dict(edge=.4,mottle=.18),**k})
BLUE =lambda **k: Mat((20,22,30),(70,78,88),(120,128,130),'cloth_wool_brown',.28,.5,**{**dict(edge=.4,mottle=.18),**k})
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
    for a in np.linspace(-150,150,17 if back else 13):
        t=np.radians(a+r.uniform(-5,5)); sx,cz=np.sin(t),np.cos(t); fr=max(0,cz)
        end=.345+.02*r.uniform(-1,1.2) if fr>.6 else (.255-long+.03*r.uniform(-1,1))
        w=.030+.006*r.random(); rows.append([(.035*sx+parting,.525,-.01+.03*cz,w*.8),(.125*sx,.478+.012*r.random(),-.012+.150*cz,w),(.178*sx+.01*r.uniform(-1,1),(.42+end)/2+.03,-.014+.196*cz,w*.85),(.180*sx+.02*r.uniform(-1,1),end,-.012+(.200 if fr>.6 else .182)*cz,.007)])
    f=locks(rows,.012); return lambda P: smin(.02,ell(P,(0,.375,-.022),(.180,.170,.190))+.35*np.maximum(0,.36-P[:,1]+np.maximum(0,P[:,2]+.02)*1.4),f(P))
def facepaint(stubble=1.,soft=0.,iris=(70,62,44)):
    def f(P,N,C,ms,top,v):
        M=mx(P); sk=top==0; C=C.copy()
        def mix(m,col,a): a=np.clip(a,0,1)*m; C[:]=C+(A(*col)/255*(.55+.75*v[:,None])-C)*a[:,None]
        g=lambda c,r: np.exp(-(((M-A(*c))/A(*r))**2).sum(1))
        mix(sk,(196,86,66),.55*g((0,.230,.235),(.045,.04,.05))); mix(sk,(190,88,68),.38*g((.092,.235,.13),(.045,.04,.06)))          # ruddy nose and cheeks
        mix(sk,(96,50,48),.55*g((.066,.270,.16),(.045,.024,.05))); mix(sk,(150,66,56),.5*g((0,.165,.17),(.05,.012,.04)))              # tired eyes, lips
        mix(sk,(176,78,60),.4*g((.18,.28,0),(.03,.06,.05)))
        jaw=ss(.225,.165,P[:,1]+.35*np.maximum(0,.09-M[:,2]))*ss(.03,.07,P[:,1])*(P[:,2]>-.02); mix(sk,(84,66,56),stubble*jaw*(.55+.45*noise(P,130)))
        wr=np.maximum.reduce([np.exp(-((P[:,1]-y-.010*np.cos(P[:,0]*30+y*90))/.0028)**2) for y in (.385,.405)])*ss(.10,.05,M[:,0])*(P[:,2]>.1); mix(sk,(92,46,38),.5*wr*(1-soft))
        crow=np.exp(-((np.abs(((M[:,1]-.283)/np.maximum(M[:,0]-.09,.01)))%.55-.27)/.07)**2)*ss(.100,.112,M[:,0])*ss(.145,.125,M[:,0])*(np.abs(M[:,1]-.283)<.03)*(P[:,2]>.06); mix(sk,(100,50,42),.45*crow*(1-soft))
        i=[k for k,m in enumerate(ms) if m is EYE][0]; e=top==i; d=np.linalg.norm((M-A(.060,.280,.168))[:,:2],axis=1)
        C[e&(d<.0125)]=A(*iris)/255; C[e&(d<.0062)]=.05; C[e&(d>.0125)&(d<.0145)]*=.45; hl=np.linalg.norm((P-A(0,.2845,0))[:,:2]-np.sign(P[:,:1])*A(.060,0)-A(.004,0),axis=1)<.0032; C[e&hl]=.95
        return C
    return f
def hood(s=3):                                                      # pointed, sagging, with a deep opening and a turned edge
    def f(P):
        Q=P.copy(); Q[:,0]-=.05*ss(.45,.7,P[:,1])                      # the tip flops to one side
        o=smin(.09,ell(Q,(0,.33,-.03),(.240,.275,.262)),chain(Q,[(0,.50,-.06,.15),(.0,.60,-.13,.085),(.02,.63,-.22,.036)],.06),ell(Q,(0,.06,-.03),(.27,.13,.235)))
        o=o-.013*np.sin(Q[:,1]*34+np.abs(Q[:,0])*26+3*noise(Q,6,s))*ss(.12,-.10,Q[:,2])-.010*fbm(Q,9,s)
        i=smin(.05,ell(Q,(0,.32,.01),(.200,.225,.235)),ell(Q,(0,.27,.17),(.166,.205,.22)),ell(Q,(0,.02,0),(.2,.15,.18)))
        d=smax(.018,o,-i); edge=.205+.012*noise(Q,22,s)+.10*(Q[:,1]-.36); return smax(.012,d,Q[:,2]-edge)
    return f
# ---- body. Pivot at the ground between the feet.
ST=lambda y: .172*ss(.80,1.30,y)                                    # the stoop
def rows(*r): return [(y,a,b,float(ST(y))+c) for y,a,b,c in r]
TORSO=rows((1.42,.09,.09,.02),(1.38,.13,.11,.0),(1.33,.22,.15,-.02),(1.25,.295,.20,-.03),(1.12,.30,.235,-.02),(1.0,.275,.235,.03),(.92,.262,.222,.03),(.84,.30,.25,.02),(.70,.325,.275,.01),(.50,.355,.30,0.))
def tunic(s,hem=.60,n=10):
    fo=folds(n,s,lambda y: .006+.026*ss(.90,.62,y)+.007*ss(.96,1.05,y)*ss(1.3,1.12,y))
    def f(P):
        d=lathe(P,TORSO,fo)-.006*fbm(P*A(1,.6,1),14,s); th=np.arctan2(P[:,0],P[:,2]); h=hem+ragged(th,s,.045)
        inner=lathe(P,[(y,a-.035,b-.035,c) for y,a,b,c in TORSO],fo); d=smax(.012,d,-np.maximum(inner,P[:,1]-.80)); return np.maximum(d,h-P[:,1])
    return f
def band(y,h,out,tilt=.0,src=TORSO):
    def f(P):
        q=P[:,1]-y-tilt*P[:,0]-.05*(P[:,2]); return smax(.010,lathe(P,src)-out,np.abs(q)-h)
    return f
CAPE=[(1.47,.10,.10,.13),(1.44,.17,.155,.14),(1.40,.29,.21,.145),(1.35,.42,.265,.145),(1.28,.49,.325,.14),(1.18,.515,.345,.12),(1.05,.51,.34,.09),(.80,.48,.36,.03),(.45,.50,.38,-.02)]
def cape(s,front_y=1.10,side=1.10,back=.62,gap=.42,pinch=1.335,scale=1.):
    pr=[(y,a*scale,b*scale,c) for y,a,b,c in CAPE]; f1=folds(11,s,lambda y: .004+.042*ss(1.42,1.02,y),.9); fo=lambda th,y,P: f1(th,y,P)+.011*np.sin(np.arctan2(P[:,0],1.36-y)*9+2*noise(P,5,s))*(P[:,2]>.1)*ss(.05,.16,np.hypot(P[:,0],1.33-y))*ss(1.42,1.34,y)
    def f(P):
        d=np.abs(lathe(P,pr,fo)+.013)-.0135; th=np.arctan2(P[:,0],P[:,2]-.08); c=np.cos(th); h=np.where(c>0,side+(front_y-side)*c**2,side+(back-side)*ss(0,.75,-c))+ragged(th,s,.05)
        d=smax(.008,d,h-P[:,1]); open_=(pinch-P[:,1])*gap+.012*noise(P,16,s)-np.abs(P[:,0]-.015); return np.where(P[:,2]>.05,smax(.008,d,open_-.002),d)
    return f
def ring(P,c,rx,ry,w,rot=(0,0,0)):
    q=(P-A(*c))@R(*rot); a=np.sqrt((q[:,0]/rx)**2+(q[:,1]/ry)**2); return np.sqrt(((a-1)*min(rx,ry))**2+q[:,2]**2)-w
def frame(P,c,hx,hy,w,rot=(0,0,0)):
    q=(P-A(*c))@R(*rot); return np.sqrt((np.maximum(np.abs(q[:,0])-hx,np.abs(q[:,1])-hy)).clip(-1,1)**2+q[:,2]**2)-w
def pouch(c,yaw):
    r=(0,yaw,0); a=R(*r); at=lambda x,y,z: tuple(A(*c)+a@A(x,y,z))
    return [(BELT(),lambda P: smin(.02,box(P,at(0,-.02,0),(.066,.058,.036),.026,r),ell(P,at(0,-.05,.005),(.074,.05,.045),r))-.003*fbm(P,20)),
            (BOOT(),lambda P: smin(.006,smax(.006,box(P,at(0,.018,.012),(.072,.040,.040),.014,r),-((P-A(*at(0,-.012,0)))@a)[:,1]-.0+np.abs(((P-A(*at(0,0,0)))@a)[:,0])*.45-.02),box(P,at(-.04,.075,-.004),(.012,.05,.024),.006,r),box(P,at(.04,.075,-.004),(.012,.05,.024),.006,r))),
            (BRASS(),lambda P: ell(P,at(0,-.012,.054),(.010,.010,.008),r))]
# ---- limbs, made for the right side in their own space, mirrored for the left
def upper(m,s): return [(m,lambda P: smin(.03,ell(P,(0,-.060,0),(.088,.085,.086)),lathe(P,[(-.05,.08,.08,0),(-.08,.106,.10,0),(-.2,.10,.095,0),(-.33,.108,.103,0),(-.41,.085,.085,0)],folds(5,s,lambda y: .007+.004*ss(-.2,-.35,y))))-.005*np.sin(P[:,1]*55+4*noise(P,8,s)+P[:,2]*20)*ss(-.12,-.3,P[:,1])-.003*fbm(P,20,s))]
def hand(P):
    P=(P-A(0,-.20,0))/1.18+A(0,-.20,0)
    d=smin(.02,ell(P,(0,-.262,.0),(.042,.060,.060)),ell(P,(.006,-.285,.012),(.040,.045,.058)),cap(P,(0,-.18,0),(0,-.23,0),.042,.044))
    for i,z in enumerate((.046,.017,-.013,-.040)):
        q=1-.10*abs(i-1.2); d=smin(.009,d,chain(P,[(.012,-.300,z,.0205),(.020,-.348*(.5+.5*q),z*1.04,.0195),(-.006,-.378*(.45+.55*q),z*1.02,.0185),(-.034,-.362*(.5+.5*q),z,.016)],.008))
    return smin(.013,d,chain(P,[(-.008,-.235,.046,.024),(-.022,-.285,.078,.0215),(-.034,-.325,.074,.018)],.010))*1.18
def fore(m,s,rolled=True):
    cuff=(lambda P: smin(.012,lathe(P,[(.07,.07,.07,0),(.03,.086,.084,0),(-.06,.106,.10,0),(-.12,.088,.086,0)],folds(5,s,lambda y:.005)),smin(.008,*[ring(P[:,[0,2,1]],(0,.0,y),r,r*.96,w,(4*t,6*t,0)) for y,r,w,t in ((-.10,.078,.025,1),(-.132,.074,.022,-1))]))-.004*fbm(P,22,s)) if rolled else (lambda P: lathe(P,[(.07,.07,.07,0),(.03,.098,.094,0),(-.10,.092,.088,0),(-.18,.084,.08,0),(-.215,.092,.088,0)],folds(7,s,lambda y:.006))-.004*np.sin(P[:,1]*70+4*noise(P,8,s))-.003*fbm(P,22,s))
    arm=lambda P: smin(.02,hand(P),cap(P,(0,-.02,0),(0,-.13,.004),.060,.063),cap(P,(0,-.13,.004),(0,-.21,0),.063,.045))
    return [(SKIN(),arm),(m,cuff)]
def handpaint(P,N,C,ms,top,v):
    s=top==0; C=C.copy(); k=s*np.exp(-((P[:,1]+.31)/.016)**2)*(P[:,0]>.0); C+=(A(196,92,72)/255*(.5+.8*v[:,None])-C)*(k*.4)[:,None]; g=(s*ss(-.28,-.39,P[:,1])*(.3+.35*noise(P,30)))[:,None]; C=C+(A(92,62,48)/255-C)*np.clip(g,0,.6); return C
def thigh(m,s): return [(m,lambda P: smin(.03,ell(P,(0,-.02,0),(.125,.10,.115)),lathe(P,[(.05,.10,.10,0),(-.1,.128,.122,0),(-.3,.132,.126,0),(-.43,.125,.12,0),(-.50,.09,.09,0)],folds(5,s,lambda y:.008)))-.004*fbm(P,18,s))]
def shin(m,s,z=1.):
    baggy=lambda P: lathe(P,[(.07,.09,.09,0),(.02,.128,.122,.004),(-.08,.138,.132,.008),(-.15,.125,.118,.0),(-.19,.09,.09,0)],folds(6,s,lambda y:.012))-.009*np.sin(P[:,1]*60+4*noise(P,8,s))*ss(.03,-.08,P[:,1])
    def boot(P):
        sh=lathe(P,[(-.17,.102,.10,.0),(-.27,.092,.094,-.004),(-.34,.092,.10,0),(-.42,.09,.105,.01)])-.007*np.sin(P[:,1]*75+3*noise(P,9,s))*ss(-.40,-.30,P[:,1])
        ft=smin(.05,ell(P,(-.01,-.355,.10),(.090,.080,.150)),ell(P,(-.012,-.362,.195),(.102,.074,.098)),ell(P,(0,-.37,-.035),(.082,.075,.075)))-.004*np.sin(P[:,2]*80+2*noise(P,9,s))*ss(.17,.08,P[:,2])
        return smax(.010,smin(.03,sh,ft),-.405-P[:,1])
    def sole(P):
        q=P.copy(); q[:,1]=0; o=smin(.05,ell(q,(-.012,0,.185),(.115,.2,.118)),ell(q,(-.006,0,.08),(.088,.2,.13)),ell(q,(0,0,-.03),(.092,.2,.090))); return smax(.008,o,np.abs(P[:,1]+.413)-.020)
    cuff=lambda P: smax(.008,lathe(P,[(-.12,.116,.112,0),(-.17,.124,.12,0),(-.24,.118,.116,0)],folds(5,s+2,lambda y:.006)),-.215+ragged(np.arctan2(P[:,0],P[:,2]),s,.02)-P[:,1])
    return [(m,baggy),(BOOT(),boot),(DARK,sole),(BELT(edge=.6),cuff)]
def mud(y0,y1,col=(74,58,42)): return lambda P,C: C+(A(*col)/255*(.6+.6*C.mean(1,keepdims=True)/.35)-C)*(np.clip(ss(y1,y0,P[:,1])+.45*fbm(P,16,8)*(P[:,1]<y1+.05),0,1)*.7)[:,None]
def shinpaint(P,N,C,ms,top,v): return mud(-.44,-.30)(P,C)
def tree(z=.158,x=.35): return dict(body=(None,(0,0,0),'body',0),head=(None,(0,1.32,z+.044),'head',0),arm_r=(None,(-x,1.31,z),'arm',0),forearm_r=('arm_r',(0,-.36,0),'fore',0),leg_r=(None,(-.15,.85,0),'leg',0),shin_r=('leg_r',(0,-.42,0),'shin',0),
    arm_l=(None,(x,1.31,z),'arm',1),forearm_l=('arm_l',(0,-.36,0),'fore',1),leg_l=(None,(.15,.85,0),'leg',1),shin_l=('leg_l',(0,-.42,0),'shin',1))
def limbs(top,legs,s,rolled=True): return [Part('arm',(-.16,-.44,-.16),(.16,.12,.16),.008,190,upper(top,s)),Part('fore',(-.15,-.45,-.15),(.15,.10,.15),.005,640,fore(top,s,rolled),handpaint),
    Part('leg',(-.18,-.53,-.18),(.18,.12,.18),.009,150,thigh(legs,s)),Part('shin',(-.2,-.45,-.2),(.2,.10,.34),.007,460,shin(legs,s),shinpaint)]
def neckline(tf,ys=(1.30,1.255,1.21),w=.022):                           # the laced slit at the throat
    z=[front(tf,0,y) for y in ys]; e=[(x,y,front(tf,x,y)+.004) for y in ys for x in (-w,w)]
    slit=lambda P: smax(.004,chain(P,[(0,ys[0]+.03,z[0]-.004,.014),(0,ys[1],z[1]-.002,.011),(0,ys[2]-.015,z[2]-.004,.005)],.006),z[0]*0-1)
    lace=lambda P: smin(.002,*[cap(P,a,b,.0062) for a,b in ((e[0],e[3]),(e[1],e[2]),(e[2],e[5]),(e[3],e[4]))],cap(P,e[4],(e[4][0]-.012,ys[2]-.07,z[2]+.010),.005),cap(P,e[5],(e[5][0]+.006,ys[2]-.055,z[2]+.012),.005)); return [(DARK,slit),(BELT(),lace)]
def man(name,hooded):
    tf=tunic(4); bz=front(tf,0,.92)+.016; c0=cape(2); cowl=lambda P: smin(.05,ring(P[:,[0,2,1]],(0,.105,1.425),.150,.140,.050,(8,0,0)),ell(P,(.015,1.36,-.085),(.185,.125,.085),(-22,0,0)))-.012*np.sin(np.arctan2(P[:,0],P[:,2]-.1)*7+3*noise(P,7))-.004*fbm(P,16)
    cf=c0 if hooded else (lambda P: smin(.025,c0(P),cowl(P))); cz=front(cf,.05,1.31)
    nk=neckline(tf); body=[(LINEN(),tf),(BELT(),band(.92,.034,.026,.05)),nk[0]]
    trim=[(BRASS(),lambda P: smin(.004,frame(P,(.03,.925,bz+.022),.046,.042,.0115,(-4,5,3)),cap(P,(.03,.925,bz+.030),(.080,.927,bz+.024),.008))),nk[1]]+pouch((-.225,.835,.225),-48)
    body+=[(WOOL(),cf)]; trim+=[(BRASS(),lambda P: smin(.003,ring(P,(.0,1.312,cz+.030),.048,.030,.0115,(-28,0,-8)),cap(P,(-.036,1.312,cz+.040),(.054,1.322,cz+.036),.008)))]
    def bp(P,N,C,ms,top,v):
        w=top==[i for i,(m,f) in enumerate(body) if f is cf][0]; li=top==0
        C=mud(.52,.70,(96,72,48))(P,C)
        bk=lambda x,y: (x,y,front(cf,x,y,back=True))
        C=patch(P,C,w,bk(.20,1.12),(.92,0,-.38),(0,1,0),.075,.062,(92,88,46),3); C=patch(P,C,w,bk(-.17,.86),(.95,0,.3),(.1,1,0),.066,.075,(132,72,54),5)
        fz=lambda x,y:(x,y,front(cf,x,y)); C=patch(P,C,w,fz(-.36,1.19),(.8,0,.6),(0,1,-.2),.060,.052,(128,108,96),7); C=seamline(P,C,w,[fz(.27,1.29),fz(.31,1.22),fz(.29,1.14)])
        C=patch(P,C,li,(.17,.72,front(tf,.17,.72)),(.85,0,-.5),(0,1,0),.05,.055,(126,112,84),9); return C
    hd=[(SKIN(),face(.94)),(EYE,eyes),(SKIN(),lids(-.003)),(HAIR(),brows),(HAIR(),mop(5,back=not hooded))]
    if hooded: hf=hood(); hd=hd[:4]+[(HAIR(),mop(5,back=False)),(WOOL(),hf)]
    fp=facepaint()
    def hp(P,N,C,ms,top,v):
        C=fp(P,N,C,ms,top,v)
        if hooded:
            w=(top==5)&(N[:,2]*0+1>0); side=lambda x,y: (x,y,front(hf,x,y,back=True)); tp=(.10,.56,.03)
            C=patch(P,C,w,(-.165,.50,.07),(.35,-.35,.86),(.5,.86,.1),.062,.050,(140,124,112),11); C=seamline(P,C,w,[(.14,.56,.0),(.20,.48,.02),(.235,.38,.03),(.235,.29,.05)])
            deep=w&(np.linalg.norm((P-A(0,.31,.02))/A(.222,.245,.262),axis=1)<1); C[deep]*=.55
        return C
    parts=[Part('body',(-.62,.42,-.50),(.62,1.52,.52),.0095,2200,body,bp),Part('trim',(-.4,.70,.05),(.4,1.42,.55),.0050,560,trim),Part('head',(-.32,-.10,-.36),(.32,.74,.32),.0058,1900,hd,hp)]+limbs(LINEN(),GREEN(),6)
    figure(name,parts,{**tree(),'body':(None,(0,0,0),'body+trim',0)},OUT,SIZE)
def woman(name):
    SK=rows((1.42,.08,.08,.02),(1.38,.12,.10,.0),(1.33,.19,.135,-.02),(1.25,.255,.185,-.02),(1.14,.265,.225,.0),(1.03,.232,.20,.01),(.96,.228,.195,.01),(.88,.29,.245,.0),(.70,.345,.30,-.01),(.40,.39,.345,-.02),(.06,.43,.385,-.03))
    fo=folds(11,3,lambda y: .005+.034*ss(.92,.45,y))
    bod=lambda P: smin(.03,lathe(P,[r for r in SK if r[0]>.87],None),ell(mx(P),(.095,1.185,.255),(.098,.085,.085)))-.007*np.sin(P[:,1]*36+5*noise(P,7,2))*ss(1.15,1.0,P[:,1])-.003*fbm(P,20)
    def skirt(P):
        d=lathe(P,[r for r in SK if r[0]<1.0],fo)-.004*fbm(P,14); th=np.arctan2(P[:,0],P[:,2]); d=smax(.012,d,-np.maximum(lathe(P,[(y,a-.04,b-.04,c) for y,a,b,c in SK if y<1.0],fo),P[:,1]-.6)); return np.maximum(d,.13+ragged(th,8,.05)-P[:,1])
    def apron(P):
        d=np.abs(lathe(P,[r for r in SK if r[0]<1.0],fo)-.012)-.011; th=np.arctan2(P[:,0],P[:,2]); w=.62-.10*ss(.9,.4,P[:,1])+.03*noise(P,9); return smax(.008,smax(.008,d,(np.abs(th)-w)*.3),.30+ragged(th,12,.045)-P[:,1])
    SH=[(1.46,.09,.09,.12),(1.43,.15,.14,.125),(1.39,.26,.19,.13),(1.34,.385,.245,.135),(1.27,.45,.285,.13),(1.18,.455,.29,.11),(1.0,.45,.31,.08),(.75,.43,.32,.02)]
    sf=folds(8,9,lambda y:.005+.032*ss(1.42,1.05,y),.9)
    def shawl(P):
        d=np.abs(lathe(P,SH,sf)+.013)-.0135; th=np.arctan2(P[:,0],P[:,2]-.08); c=np.cos(th); h=np.where(c>0,1.09+.02*c,1.09-.24*ss(0,1,-c))+.6*ragged(th,14,.04)+.018*np.abs(np.sin(th*26))   # fringed
        d=smax(.008,d,h-P[:,1]); return np.where(P[:,2]>.05,smax(.008,d,(1.33-P[:,1])*.75-np.abs(P[:,0])),d)
    bz=front(shawl,.06,1.29); knot=lambda P: smin(.012,ell(P,(0,1.27,bz+.028),(.040,.032,.030)),ell(P,(-.045,1.185,bz+.034),(.030,.085,.016),(0,0,-22)),ell(P,(.038,1.175,bz+.040),(.028,.090,.016),(0,0,16)))-.005*fbm(P,24)
    body=[(BLUE(),bod),(RED(),skirt),(LINEN(),apron),(BELT(),band(.965,.024,.024,.04,SK)),(WOOL(),shawl)]; trim=[(WOOL(),knot)]+pouch((-.265,.85,.185),-55)
    def bp(P,N,C,ms,top,v):
        C=mud(.05,.34)(P,C); C=patch(P,C,top==2,(.10,.62,front(apron,.10,.62)),(1,0,-.2),(0,1,.1),.06,.055,(112,84,62),3); C=patch(P,C,top==1,(-.27,.45,front(skirt,-.27,.45)),(.75,0,.65),(0,1,0),.07,.06,(84,80,52),5)
        C=patch(P,C,top==4,(.16,1.12,front(shawl,.16,1.12,back=True)),(.95,0,-.3),(0,1,0),.07,.055,(112,58,46),6); st=(top==2)&(P[:,1]<.60)&(fbm(P,7,30)>.18); C[st]*=A(.78,.68,.56); return C
    def scarf(P):                                                      # a headcloth tied behind, hair straggling out in front
        o=smin(.06,ell(P,(0,.365,-.028),(.205,.190,.215)),ell(P,(0,.33,-.19),(.10,.09,.09)),ell(P,(0,.16,-.12),(.13,.12,.10)))-.007*np.sin(P[:,1]*30-P[:,2]*34+3*noise(P,7,4))*ss(.08,-.05,P[:,2])-.004*fbm(P,16)
        return smax(.010,smax(.010,o,-ell(P,(0,.27,.13),(.172,.165,.17))),.205-.55*np.maximum(0,-P[:,2])-P[:,1]+.02*noise(P,14))
    r=np.random.default_rng(4); strands=[[(x*.75,.44,.075,.018),(x*.97,.41,.150-abs(x)*.50,.016),(x*1.1,.385-.10*(abs(x)>.12),.166-abs(x)*.55,.013),(x*1.12+.010*r.uniform(-1,1),.362-.17*(abs(x)>.12)+.012*r.uniform(-1,1),.166-abs(x)*.60,.004)] for x in (-.152,-.13,.135,.15)]
    bun=lambda P: smin(.012,locks(strands)(P),chain(P,[(.10,.19,-.10,.03),(.15,.09,-.02,.028),(.145,.0,.05,.024),(.13,-.08,.085,.012)],.012)-.008*np.sin(P[:,1]*85+P[:,0]*50))
    hd=[(SKIN(),face(.70,.94,.8)),(EYE,eyes),(SKIN(),lids(-.007)),(HAIR(1.25),lambda P: brows(P)+.004),(HAIR(1.25),bun),(LINEN(),scarf)]
    fp=facepaint(0,.7,(62,78,70)); hp=lambda P,N,C,ms,top,v: patch(P,fp(P,N,C,ms,top,v),top==5,(.12,.51,.05),(.6,-.5,-.6),(.1,.6,-.7),.045,.04,(118,58,48),4)
    parts=[Part('body',(-.56,.04,-.52),(.56,1.5,.48),.0100,2200,body,bp),Part('trim',(-.4,.70,.05),(.4,1.42,.55),.0050,480,trim),Part('head',(-.28,-.10,-.34),(.28,.62,.32),.0055,1900,hd,hp)]+limbs(BLUE(),GREEN(),11,False)
    figure(name,parts,{**tree(.138,.315),'body':(None,(0,0,0),'body+trim',0)},OUT,SIZE)
OUT=sys.argv[1]; SIZE=int(sys.argv[3]) if len(sys.argv)>3 else 1024
for w in sys.argv[2].split(','): {'man_hood':lambda: man('man_hood',True),'man':lambda: man('man',False),'woman':lambda: woman('woman')}[w]()
