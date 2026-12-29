# Everybody in the game, sculpted and painted in the manner of our townsperson painting.
#   python3 people.py <out dir> [kinds to make again, or "all"]     (a part made before is kept in $FOLK_CACHE, default /tmp/folk_cache)
import sys, os, time, pickle, inspect; from shapes import *
METAL=lambda **k: Mat('leather',**{**dict(k=.5,edge=.9,dab=.016,mottle=.2,cols=((24,24,28),(66,66,70),(108,108,106))),**k})
STRAW=lambda **k: Mat('linen',**{**dict(k=.6,edge=.6,dab=.014,cols=((54,36,18),(150,116,60),(212,176,104))),**k})
WOOD=lambda **k: Mat('leather',**{**dict(k=.9,edge=.6,dab=.014,cols=((30,19,12),(98,68,44),(156,116,78))),**k})
FUR=lambda **k: Mat('wool',**{**dict(edge=.7,dab=.012,cols=((22,17,15),(74,58,46),(138,114,90))),**k})
FELT=K('leather',tint=(.72,.76,.80),edge=.5); OAT=K('linen',tint=(.92,.86,.74),k=.6,edge=.4); BROWN=K('trouser',tint=(1.05,.84,.80),edge=.4); GREY=K('trouser',tint=(.86,.88,1.12),edge=.4)
DYE=K('wool',k=.85,edge=.55,mottle=.12,dye=1); LIV=K('wool',k=.7,edge=.5,mottle=.12,dye=2)
MEN=dict(
 townsman  =dict(over='cloak',hat='hood',nose=1.0,seed=5),
 townsman_2=dict(over='jerkin',sleeve='dye',hat='cap',nose=.86,jaw=1.12,beard='tache',hair=1.3,seed=21,legs='brown'),
 townsman_3=dict(over='cloak',nose=1.12,jaw=.92,hair=.7,style='fringe',beard='stubble',seed=33,legs='grey',cowl=True),
 guard     =dict(over='jerkin',sleeve='dye',mantle=True,hat='kettle',tool='spear',nose=.9,jaw=1.15,beard='full',hair=.8,seed=41),
 guard_livery=dict(over='tabard',mail=True,sleeve='grey',hat='kettle',tool='spear',nose=.95,jaw=1.1,beard='tache',hair=1.1,seed=43,legs='grey'),
 builder   =dict(tunic='dye',apron='leather',rolled=True,hat='cap',tool='hammer',nose=.95,jaw=1.1,hair=1.1,seed=51,legs='brown'),
 smith     =dict(tunic='dye',apron='leather',rolled=True,style='bald',beard='full',hair=.6,tool='hammer',belly=1.10,nose=1.05,jaw=1.18,seed=53,legs='brown'),
 baker     =dict(tunic='dye',apron='linen',rolled=True,hat='coif',belly=1.14,nose=.9,jaw=1.18,soft=.4,beard='none',seed=55),
 healer    =dict(over='robe',hat='hood',tool='staff',satchel=True,nose=1.12,jaw=.9,beard='long',hair=2.2,seed=57),
 merchant  =dict(over='coat',hat='beret',belly=1.14,nose=1.0,jaw=1.15,beard='point',hair=.6,seed=59,legs='grey'),
 farmer    =dict(tunic='dye',rolled=True,hat='straw',tool='fork',nose=1.05,beard='stubble',hair=1.7,seed=61,legs='brown'),
 woodcutter=dict(tunic='dye',mantle=True,hat='hood',tool='axe',nose=.95,jaw=1.12,beard='full',hair=1.2,seed=63),
 miner     =dict(tunic='dye',rolled=True,hat='cap',tool='pick',satchel=True,nose=1.1,jaw=1.0,beard='full',hair=.7,seed=65,legs='grey'),
 courier   =dict(over='cloak',cowl=True,satchel=True,nose=.88,jaw=1.0,soft=.3,hair=1.0,seed=67,legs='brown'),
 carpenter =dict(tunic='dye',apron='leather',rolled=True,hat='coif',tool='saw',nose=1.1,jaw=.95,beard='tache',hair=1.8,seed=69),
 militia_sword=dict(over='jerkin',sleeve='dye',hat='kettle',tool='sword',shield=True,nose=1.0,jaw=1.05,hair=1.0,seed=71,legs='brown'),
 militia_maul=dict(over='tabard',sleeve='dye',hat='hood',tool='maul',nose=1.0,jaw=1.2,beard='full',hair=.9,seed=73),
 coachman  =dict(over='coat',hat='broad',tool='whip',nose=1.1,jaw=1.1,beard='tache',hair=1.6,seed=75,legs='brown'),
 robber    =dict(tunic='dye',mantle=True,hat='hood',tool='cudgel',mask=True,nose=1.0,hair=.6,seed=77,legs='grey'),
 robber_blade=dict(over='jerkin',sleeve='dye',hat='broad',tool='sword',mask=True,nose=.95,hair=.8,seed=79,legs='grey'),
 jailer    =dict(over='jerkin',sleeve='dye',hat='coif',tool='keys',belly=1.14,nose=1.08,jaw=1.2,beard='stubble',seed=81,legs='grey'),
 child_boy =dict(tunic='dye',rolled=True,hat='cap',child=True,nose=.62,jaw=.95,soft=1.,beard='none',hair=1.5,seed=83,legs='brown'))
WOMEN=dict(
 townswoman  =dict(apron=True,shawl=True,hat='scarf',nose=.70,seed=4,iris=(62,78,70)),
 townswoman_2=dict(apron=False,shawl=True,hat='none',nose=.80,jaw=1.0,hair=1.45,seed=14,iris=(70,58,40)),
 townswoman_3=dict(apron=True,shawl=False,hat='coif',nose=.92,jaw=.9,hair=.7,soft=.4,seed=24,iris=(60,66,84)),
 innkeeper   =dict(apron=True,shawl=False,hat='coif',rolled=True,nose=.78,jaw=1.08,hair=1.4,seed=34,iris=(66,74,50)),
 farmwife    =dict(apron=True,shawl=True,hat='straw',rolled=True,nose=.84,hair=1.6,seed=44,iris=(70,62,44)),
 child_girl  =dict(apron=True,shawl=False,hat='scarf',child=True,nose=.52,jaw=.92,soft=1.,hair=1.8,seed=54,iris=(62,78,70)))
sel=lambda ms,top,m: top==[i for i,x in enumerate(ms) if x is m][0]
CLOTH=lambda n: dict(dye=DYE,linen=LINEN,grey=GREY,brown=BROWN,green=GREEN)[n]
# ---- heads
def skullcap(P,r=.012): return ell(P,(0,.36,-.022),(.176+r,.176+r,.194+r))
def disc(P,y,r,w,sag=0.,tilt=0.):                       # a hat's brim, wavy
    th=np.arctan2(P[:,0],P[:,2]); d=np.hypot(P[:,0],P[:,2]+.01); q=P[:,1]-y-tilt*P[:,0]+sag*ss(.15,r,d)-.010*np.sin(th*3+1)*ss(.15,r,d)
    return smax(.008,np.abs(q)-w,(d-r-.012*np.sin(th*5+2))*.9)
def hats(k,s):
    if k=='kettle': return [(METAL(),lambda P: smin(.008,smax(.006,ell(P,(0,.385,-.018),(.212,.205,.225)),.395-P[:,1]),disc(P,.392,.300,.010,.045),ell(P*A(1,1,1),(0,.49,-.018),(.020,.115,.19)))),(BELT(),lambda P: np.abs(np.hypot(P[:,0]*1.05,P[:,2]+.018)-.218)-.006+np.maximum(0,np.abs(P[:,1]-.415)-.012)*2)]
    if k=='cap':
        m=BELT(tint=(.8,.8,.8)); return [(m,lambda P: smin(.02,smax(.012,smin(.05,ell(P,(0,.40,-.03),(.220,.160,.240)),ell(P,(.03,.50,-.10),(.13,.07,.12))),.385-P[:,1]-.10*P[:,2]),ring(P[:,[0,2,1]],(0,-.02,.392),.218,.238,.018,(5,0,0)))-.004*fbm(P,18,s)-.004*np.sin(P[:,2]*40+P[:,1]*30))]
    if k=='beret': return [(DYE(),lambda P: smin(.03,ell(P,(.05,.475,-.03),(.262,.072,.245),(0,0,-10)),ring(P[:,[0,2,1]],(0,-.02,.405),.195,.212,.020))-.007*np.sin(np.arctan2(P[:,0]-.05,P[:,2]+.03)*9+2*noise(P,6,s))-.003*fbm(P,20))]
    if k=='coif': return [(OAT(),lambda P: smax(.010,smax(.010,smin(.05,ell(P,(0,.36,-.026),(.226,.228,.240)),ell(P,(0,.20,-.05),(.205,.14,.17)))-.006*np.sin(P[:,2]*46+2*noise(P,8,s))*ss(.1,.0,P[:,2])-.003*fbm(P,18),-ell(P,(0,.24,.15),(.170,.190,.17))),.10-P[:,1]))]
    if k=='straw': return [(STRAW(),lambda P: smin(.02,disc(P,.415,.375,.012,.040,.05),smax(.01,ell(P,(0,.415,-.02),(.205,.185,.220)),.41-P[:,1]))-.0035*np.sin(np.hypot(P[:,0],P[:,2]+.02)*330+P[:,1]*200)-.004*noise(P,30)),(RED(),lambda P: np.abs(np.hypot(P[:,0]*1.07,P[:,2]+.02)-.214)-.010+np.maximum(0,np.abs(P[:,1]-.445)-.018)*2)]
    if k=='broad': return [(FELT(),lambda P: smin(.03,disc(P,.410,.360,.012,.05,.16),smax(.02,ell(P,(0,.42,-.03),(.200,.245,.212)),.41-P[:,1]))-.005*fbm(P,12,s)),(BELT(),lambda P: np.abs(np.hypot(P[:,0]*1.06,P[:,2]+.03)-.205)-.010+np.maximum(0,np.abs(P[:,1]-.45)-.014)*2)]
    return []
def beard(k,m,s):
    if k in('none','stubble',None): return []
    fur=lambda P: .006*np.sin(P[:,0]*120+5*noise(P*A(1,.4,1),22,s))+.007*noise(P*A(1,.35,1),34,s)
    ta=lambda P: chain(mx(P),[(.004,.200,.196,.018),(.045,.180,.180,.017),(.085,.140,.140,.007)],.012)-fur(P)*.5
    if k=='tache': return [(m,ta)]
    jaw={'full':((.060,.155,.075),(.140,.095,.095)),'long':((.0,.06,.115),(.105,.175,.070)),'point':((0,.105,.145),(.055,.075,.050))}[k]
    b=lambda P: smin(.012,ta(P),smax(.012,smax(.02,smin(.05,ell(P,(0,)+jaw[0][1:],jaw[1]),*( [ell(P,(0,.17,.05),(.150,.10,.115))] if k!='point' else [])),P[:,1]-.205-.45*np.maximum(0,mx(P)[:,0]-.07)),-ell(P,(0,.172,.200),(.040,.013,.04))))-fur(P)*1.3
    return [(m,b)]
def head(sp,woman):
    c=sp.get('hair',1.); hm=HAIR(c); s=sp['seed']; hat=sp.get('hat','none'); soft=sp.get('soft',.8 if woman else 0.); f=face(sp.get('nose',1.)*.94,sp.get('jaw',.94 if woman else 1.),soft); sty=sp.get('style'); bd=sp.get('beard','none' if woman else 'stubble')
    L=[(SKIN(),f),(EYE,eyes),(SKIN(),lids(-.004 if woman or sp.get('child') else .004+.003*((s%3)-1))),(HAIR(c*.8),lambda P: brows(P)+(.003 if woman else 0))]
    if hat=='scarf':
        r=np.random.default_rng(s); st=[[(x*.75,.44,.075,.018),(x*.97,.41,.150-abs(x)*.50,.016),(x*1.1,.285,.166-abs(x)*.55,.013),(x*1.12,.192+.012*r.uniform(-1,1),.166-abs(x)*.60,.004)] for x in (-.152,-.13,.135,.15)]
        L.append((hm,lambda P: smin(.012,locks(st)(P),chain(P,[(.10,.19,-.10,.03),(.15,.09,-.02,.028),(.145,.0,.05,.024),(.13,-.08,.085,.012)],.012)-.008*np.sin(P[:,1]*85+P[:,0]*50))))
        L.append((LINEN(),lambda P: smax(.010,smax(.010,smin(.06,ell(P,(0,.365,-.028),(.205,.190,.215)),ell(P,(0,.33,-.19),(.10,.09,.09)),ell(P,(0,.16,-.12),(.13,.12,.10)))-.007*np.sin(P[:,1]*30-P[:,2]*34+3*noise(P,7,4))*ss(.08,-.05,P[:,2])-.004*fbm(P,16),-ell(P,(0,.27,.13),(.172,.165,.17))),.205-.55*np.maximum(0,-P[:,2])-P[:,1]+.02*noise(P,14))))
    elif sty=='bald': L.append((hm,lambda P: smax(.012,smax(.010,skullcap(P,.006),P[:,1]-.36+.25*P[:,2]),-ell(P,(0,.27,.13),(.176,.20,.17)))-.005*noise(P*A(1,.4,1),30)))
    elif sty=='fringe': L.append((hm,mop(s,long=.09)))
    elif woman and hat in('none','coif','straw'):                    # drawn back, parted in the middle, a plait or a bun
        L.append((hm,lambda P: smin(.02,smax(.012,skullcap(P,.055 if hat=='none' else .012 if hat=='coif' else .03)-.004*np.sin(np.arctan2(P[:,1]-.30,P[:,2]+.02)*3+P[:,0]*110+4*noise(P,6,s))+.012*np.exp(-(P[:,0]/.006)**2),-ell(P,(0,.265,.125),(.158,.172,.17))),ell(P,(0,.30,-.215),(.085,.085,.065)) if s%2==0 else chain(P,[(-.12,.22,-.10,.035),(-.165,.10,-.01,.032),(-.16,.0,.06,.027),(-.145,-.09,.10,.012)],.012))-.004*np.sin(P[:,1]*70+P[:,0]*40)))
    else: L.append((hm,mop(s,parting=.03*(1 if s%4<2 else -1),long=.0 if not woman else .1,back=hat not in('hood',))))
    L+=beard(bd,hm,s)
    if sp.get('mask'): L.append((Mat('wool',edge=.4,cols=((18,15,16),(58,46,42),(96,80,70))),lambda P: smax(.010,smin(.03,f(P)-.016,ell(P,(0,.12,.10),(.115,.09,.11)))-.005*np.sin(P[:,1]*55+4*noise(P,7)),P[:,1]-.232-.10*np.maximum(0,.1-P[:,2]))))
    up=hat=='hood'
    if up: hf=hood(3+s%5); L.append(((DYE if sp.get('over')!='robe' else DYE)(),hf))
    else: L+=hats(hat,s)
    fp=facepaint(dict(none=0.,stubble=1.).get(bd,.5) if not woman else 0.,soft,sp.get('iris',((70,62,44),(62,74,84),(58,48,36))[s%3]))
    def paint(P,N,C,ms,top,v):
        C=fp(P/1.22,N,C,ms,top,v); q=P/1.22; T=top==len(ms)-1
        if up:
            C=patch(q,C,T,(-.150,.49,.07),(.35,-.35,.86),(.5,.86,.1),.066,.054,((128,114,104),(92,88,50),(120,66,50))[s%3],s); C=seamline(q,C,T,[(.14,.56,.0),(.20,.48,.02),(.235,.38,.03),(.235,.29,.05)]); C[T&(np.linalg.norm((q-A(0,.31,.02))/A(.222,.245,.262),axis=1)<1)]*=.55
        if hat=='scarf': C=patch(q,C,T,(.12,.51,.05),(.6,-.5,-.6),(.1,.6,-.7),.045,.04,(118,58,48),4)
        return C
    big_=hat in('straw','broad','kettle'); w=.50 if big_ else .40
    return Part('head',(-w,-.14,-.50 if not big_ else -w),(w,.90 if up else .84,.40 if not big_ else w),.0075,1700,big(1.22,L),paint)
# ---- bodies
def torso(b): return [(y,a*(1+(b-1)*.8*ss(1.2,1.0,y)),z*(1+(b-1)*ss(1.2,1.0,y)),c+(b-1)*.12*ss(1.2,1.0,y)) for y,a,z,c in TORSO]
def wrap(src,out,hem,s,fo=None,top=9.,ragg=.03,shell=0.):               # a layer of clothing over a body
    def f(P):
        d=lathe(P,src,fo)-out; h=hem+ragged(np.arctan2(P[:,0],P[:,2]),s,ragg)
        if shell: d=smax(.010,d,-np.maximum(lathe(P,src,fo)-out+shell,P[:,1]-.75))
        return smax(.008,np.maximum(d,h-P[:,1]),P[:,1]-top)
    return f
def man_body(sp):
    s=sp['seed']; src=torso(sp.get('belly',1.)); over=sp.get('over'); out=.026; fo=folds(10,s%7+2,lambda y: .006+.026*ss(.87,.58,y)+.010*ss(.92,1.0,y)*ss(1.26,1.08,y)); trim=[]
    tm=CLOTH(sp.get('tunic','linen'))(); tf0=wrap(src,0,.54,s%9,fo,ragg=.045,shell=.035); sh=lambda P: ell(mx(P),(.285,1.232,.140),(.128,.098,.140)); tf=tf0 if over=='cloak' else (lambda P: smin(.06,tf0(P),sh(P))); L=[(tm,tf)]; nk=neckline(tf)
    if over=='jerkin':
        jm=BELT(tint=(.86,.84,.82)); jf0=wrap(src,.024,.74,s%9+3,lambda th,y,P: .006*np.sin(y*46+3*noise(P,6,s)),ragg=.018); jf=lambda P: smax(.008,smin(.03,jf0(P),sh(P)-.010),(.030+.02*noise(P,9)-np.abs(P[:,0]))*np.where(P[:,2]>.1,1,-9)); L.append((jm,jf)); out=.050
        z=[(y,front(jf0,.03,y)+.004) for y in (1.14,1.08,1.02,.96)]; trim.append((LINEN(),lambda P: np.min([cap(P,(-.042,a[0],a[1]),(.042,b[0],b[1]),.0065) for a,b in zip(z,z[1:])]+[cap(P,(.042,a[0],a[1]),(-.042,b[0],b[1]),.0065) for a,b in zip(z,z[1:])],0)))
    if over=='tabard':
        jm=LIV(); jf=wrap(src,.022,.56,s%9+3,folds(8,s%5,lambda y: .004+.022*ss(.86,.6,y)),ragg=.035); jg=lambda P: smin(.03,smax(.01,jf(P),(np.abs(np.arctan2(P[:,0],np.abs(P[:,2]-.05)))-1.05)*.3+np.where(P[:,1]>.95,-9,0)),sh(P)-.012); L.append((jm,jg)); out=.050
    if over in('coat','robe'):
        hem=.36 if over=='coat' else .15; long=src[:-1]+rows((.42,.40,.335,-.01),(.05,.44,.38,-.03)); jm=DYE(); f2=folds(9,s%6,lambda y: .006+.036*ss(.88,.45,y)); jf0=wrap(long,.030,hem,s%9+1,f2,ragg=.04,shell=.035); jf=lambda P: smin(.06,jf0(P),sh(P)-.012); L=[(LINEN(),tf)]; out=.056
        L.append((jm,(lambda P: smax(.010,jf(P),np.where(P[:,2]>.1,.012+.30*np.maximum(0,.86-P[:,1])+.012*noise(P,8)-np.abs(P[:,0]-.01),-9.))) if over=='coat' else jf))
        if over=='coat':
            L.append((FUR(),lambda P: smin(.03,ring(P[:,[0,2,1]],(0,.125,1.30),.200,.165,.056,(16,0,0)),np.where(P[:,2]>.1,np.maximum(np.abs(np.abs(P[:,0])-.055-.30*np.maximum(0,.86-P[:,1]))-.030,np.maximum(np.abs(jf(P))-.020,np.maximum(P[:,1]-1.26,hem+.03-P[:,1]))),9.))-.010*noise(P,34)-.008*noise(P,60)))
    ap=sp.get('apron')
    if ap:
        am=BELT(tint=(.9,.86,.8),edge=.6) if ap=='leather' else OAT(); wide=lambda y: .74-.22*ss(.95,1.12,y)
        af=lambda P: smax(.008,smax(.008,np.abs(lathe(P,src,fo)-.018)-.012,(np.abs(np.arctan2(P[:,0],P[:,2]-.05))-wide(P[:,1])-.02*noise(P,9))*.3),smax(.01,.42+ragged(np.arctan2(P[:,0],P[:,2]),s%5,.025)-P[:,1],P[:,1]-1.13)); L.append((am,af)); out=.034
        L.append((am if ap=='leather' else LINEN(),lambda P: smax(.006,np.abs(lathe(P,src)-.010)-.012,np.maximum(np.abs(mx(P)[:,0]-.135+.25*(P[:,1]-1.12))-.018,1.10-P[:,1]))))
    bel=band(.89,.036,out,.05,src); L.append((BELT(),bel)); zf=lambda P: bel(P); bz=front(bel,.03,.89)
    bk=[(.03+x,.893+y,front(bel,.03+x,.89)+.014) for x,y in ((-.054,-.050),(.054,-.050),(.054,.050),(-.054,.050))]
    trim.append((BRASS(),lambda P: np.minimum(loop(P,bk,.0115),cap(P,(-.022,.893,bz+.006),(.082,.897,bz+.006),.008))))
    px=-.250*sp.get('belly',1.); trim+=pouch((px,.795,.235+(out-.026)*.8+(sp.get('belly',1.)-1)*.2),-48)
    if over in(None,'cloak') and not ap: L.append(nk[0]); trim.append(nk[1])
    if sp.get('satchel'):
        trim+=pouch((.375,.76,.02),84,1.75); L.append((BELT(),lambda P: smax(.006,lathe(P,src)-out-.004 if over!='cloak' else lathe(P,src)-.030,np.abs((P[:,1]-1.02)-.95*P[:,0]*-1)*.72-.026)))
    cm=None
    if over=='cloak' or sp.get('mantle'):
        cm=DYE(); c0=cape(2+s%5) if over=='cloak' else cape(2+s%5,1.10,1.05,.96); cz=front(c0,.05,1.25)
        cowl=lambda P: smin(.05,ring(P[:,[0,2,1]],(0,.13,1.385),.170,.150,.052,(8,0,0)),ell(P,(.015,1.31,-.10),(.195,.13,.09),(-22,0,0)))-.012*np.sin(np.arctan2(P[:,0],P[:,2]-.1)*7+3*noise(P,7))-.004*fbm(P,16)
        cf=c0 if sp.get('hat')=='hood' else (lambda P: smin(.025,c0(P),cowl(P))); L.append((cm,cf)); br=[(.052*np.cos(a),1.256+.033*np.sin(a),max(cz+.030,front(c0,.05,1.23+.03*np.sin(a))+.012)) for a in np.linspace(0,2*np.pi,11)[:-1]]
        trim.append((BRASS(),lambda P: np.minimum(loop(P,br,.0115),cap(P,(-.058,1.250,cz+.040),(.062,1.262,cz+.040),.008))))
    cols=((92,88,46),(132,72,54),(126,78,58),(84,84,92),(120,104,70)); r=np.random.default_rng(s)
    def paint(P,N,C,ms,top,v):
        C=mud(.46 if over not in('coat','robe') else .2,.64 if over not in('coat','robe') else .42,(110,80,48))(P,C)
        if cm is not None:
            w=sel(ms,top,cm); lo=.84 if over=='cloak' else 1.10; bk_=lambda x,y:(x,y,front(cf,x,y,back=True)); fz=lambda x,y:(x,y,front(cf,x,y)); e=1 if s%2 else -1
            C=patch(P,C,w,bk_(.20*e,1.14),(.92,0,-.38*e),(0,1,0),.085,.072,cols[s%5],3); 
            if over=='cloak': C=patch(P,C,w,bk_(-.20*e,.84),(.95,0,.3*e),(.1,1,0),.066,.075,cols[(s+1)%5],5)
            C=patch(P,C,w,fz(-.38*e,1.12),(.8,0,.6*e),(0,1,-.2),.070,.060,cols[(s+2)%5],7); C=seamline(P,C,w,[fz(.25*e,1.27),fz(.31*e,1.20),fz(.32*e,1.10)])
        m=[x for x in ms if x is not cm and x.edge>0][0 if over in(None,'cloak','jerkin') else 1]; g=[f for x,f in L if x is m][0]; x=.17 if s%3 else -.12
        if not ap: C=patch(P,C,sel(ms,top,m),(x,.68,front(g,x,.68)),(.85,0,-.5*np.sign(x)),(0,1,0),.055,.058,cols[(s+3)%5],9)
        else: C=patch(P,C,sel(ms,top,am),(.10,.60,front(af,.10,.60)),(1,0,-.2),(0,1,.1),.055,.05,cols[(s+3)%5],9)
        return C
    return Part('body',(-.68,.10 if over in('coat','robe') else .34,-.56),(.68,1.54,.56),.0105,2000,L,paint),Part('trim',(-.60,.52,-.30),(.60,1.42,.60),.0050,460,trim)
def woman_body(sp):
    s=sp['seed']; SK=rows((1.35,.08,.08,.02),(1.30,.13,.11,.0),(1.25,.19,.145,-.01),(1.17,.255,.195,-.01),(1.07,.275,.23,.0),(.97,.25,.215,.01),(.91,.245,.21,.01),(.83,.31,.26,.0),(.66,.365,.315,-.01),(.38,.41,.36,-.02),(.05,.45,.40,-.03))
    kid=sp.get('child'); fo=folds(11,s%7+3,lambda y: .005+.034*ss(.88,.42,y)); low=[r for r in SK if r[0]<.95]; bust=.02 if kid else .085
    bod=lambda P: smin(.03,lathe(P,[r for r in SK if r[0]>.82],None),ell(mx(P),(.095,1.105,.265 if not kid else .16),(.098,bust,bust)))-.007*np.sin(P[:,1]*36+5*noise(P,7,2))*ss(1.08,.95,P[:,1])-.003*fbm(P,20)
    bm=[BLUE,BROWN,GREEN,GREY,LINEN][s//10%5](); sm=DYE(); L=[(bm,bod),(sm,wrap(low,0,.13,s%9,fo,ragg=.05,shell=.04))]; sk=L[1][1]
    if sp.get('apron'):
        am=OAT() if s%4 else LINEN()
        def apron(P): th=np.arctan2(P[:,0],P[:,2]); return smax(.008,smax(.008,np.abs(lathe(P,low,fo)-.012)-.011,(np.abs(th)-.62+.10*ss(.9,.4,P[:,1])-.03*noise(P,9))*.3),.30+ragged(th,12+s,.045)-P[:,1])
        L.append((am,apron))
    L.append((BELT(),band(.915,.024,.024,.04,SK))); trim=pouch((-.275,.80,.195),-55); shm=None
    if sp.get('shawl'):
        SH=[(1.49,.12,.12,.18),(1.43,.18,.17,.17),(1.36,.265,.23,.155),(1.27,.365,.285,.14),(1.16,.435,.32,.115),(1.0,.475,.335,.08),(.75,.48,.34,.02)]; sf=folds(8,9+s%5,lambda y:.005+.032*ss(1.42,1.05,y),.9); shm=WOOL() if s%3 else GREY()
        def shawl(P):
            d=np.abs(lathe(P,SH,sf)+.013)-.0135; th=np.arctan2(P[:,0],P[:,2]-.08); c=np.cos(th); h=np.where(c>0,1.03+.02*c,1.03-.26*ss(0,1,-c))+.6*ragged(th,14,.04)+.018*np.abs(np.sin(th*26))
            d=smax(.008,d,h-P[:,1]); d=smax(.012,d,-ell(P,(0,1.42,.35),(.18,.155,.23))); return np.where(P[:,2]>.05,smax(.008,d,(1.27-P[:,1])*.75-np.abs(P[:,0])),d)
        L.append((shm,shawl)); bz=front(shawl,.06,1.23); trim=[(shm,lambda P: smin(.012,ell(P,(0,1.21,bz+.028),(.040,.032,.030)),ell(P,(-.045,1.125,bz+.034),(.046,.085,.016),(0,0,-22)),ell(P,(.038,1.115,bz+.040),(.044,.090,.016),(0,0,16)))-.005*fbm(P,24))]+trim
    else:                                                               # a laced bodice and a linen neck
        L.append((LINEN(),lambda P: smax(.01,smin(.02,lathe(P,[r for r in SK if r[0]>.95])-.010,ell(mx(P),(.252,1.222,.120),(.125,.098,.130))),1.155+.10*np.abs(P[:,0])-P[:,1])-.004*fbm(P,18)))
        z=[(y,front(bod,.03,y)+.005) for y in (1.10,1.04,.98)]; trim=trim+[(LINEN(),lambda P: np.min([cap(P,(-.036,a[0],a[1]),(.036,b[0],b[1]),.006) for a,b in zip(z,z[1:])]+[cap(P,(.036,a[0],a[1]),(-.036,b[0],b[1]),.006) for a,b in zip(z,z[1:])],0))]
    cols=((84,80,52),(112,84,62),(112,58,46),(84,84,92))
    def paint(P,N,C,ms,top,v):
        C=mud(.05,.34)(P,C)
        if sp.get('apron'): C=patch(P,C,sel(ms,top,am),(.10,.62,front(apron,.10,.62)),(1,0,-.2),(0,1,.1),.06,.055,cols[(s+1)%4],3); st=sel(ms,top,am)&(P[:,1]<.60)&(fbm(P,7,30)>.18); C[st]*=A(.78,.68,.56)
        C=patch(P,C,sel(ms,top,sm),(-.27,.45,front(sk,-.27,.45)),(.75,0,.65),(0,1,0),.07,.06,cols[s%4],5)
        if shm is not None: C=patch(P,C,sel(ms,top,shm),(.16,1.10,front(shawl,.16,1.10,back=True)),(.95,0,-.3),(0,1,0),.07,.055,cols[(s+2)%4],6)
        return C
    return Part('body',(-.56,.04,-.52),(.56,1.5,.50),.0105,2000,L,paint),Part('trim',(-.55,.55,-.30),(.55,1.42,.60),.0050,460,trim)
# ---- armour: a quilted jack (1), a mail shirt (2) and a coat of plates (3), worn in place of the clothes, with the wearer's own face, legs and colours
STEEL=lambda **k: METAL(**{**dict(cols=((22,22,26),(60,61,65),(98,98,97)),edge=1.0),**k}); RINGS=lambda: METAL(cols=((14,14,17),(56,57,61),(92,92,92)),edge=.35,k=.3,dab=.010)
WEARERS=('townsman','townsman_2','townsman_3','courier','townswoman','townswoman_2','townswoman_3','child_boy','child_girl')
quilt=lambda n,row=0.: (lambda P,th: .013*(1-np.abs(np.sin(th*n)))**3+(.010*(1-np.abs(np.sin(P[:,1]*row)))**3 if row else 0))     # stitched channels
def rings(P,C,on,th):                                                 # rows of rings, each row half a ring aside of the one above
    y=P[:,1]/.046; k=np.floor(y); u=th/.052+.5*(k%2); a=((u%1)-.5)/.5; b=((y%1)-.5)/.5; q=np.sqrt(a*a+b*b); v=np.clip(.42+1.05*np.exp(-((q-.72)/.24)**2)*(.75+.35*b),0,1.6); C=C.copy(); C[on]*=v[on,None]; return C
def plates(ys,src,out,cut,s=0):                                         # overlapping lames about the body
    def f(P):
        d=[smax(.007,np.abs(lathe(P,src)-out-.016*(i%2)-.22*(y+h-P[:,1])*.5)-.013,np.abs(P[:,1]-y)-h) for i,(y,h) in enumerate(ys)]; return np.maximum(np.min(d,0),cut(P)) if cut else np.min(d,0)
    return f
def shoulders(P,o=0.): return ell(mx(P),(.285,1.232,.140),(.128+o,.098+o,.140+o))
def armour_body(n,livery=False):
    src=torso(1.); fo=folds(9,4,lambda y: .004+.020*ss(.86,.55,y)); th_=lambda P: np.arctan2(P[:,0],P[:,2]-.03); trim=[]
    if n==1:
        m=DYE(edge=.7); q=quilt(9); f0=wrap(src,.036,.60,3,None,ragg=.018,shell=.05); f=lambda P: smin(.05,f0(P),shoulders(P,.012))+q(P,th_(P)); out=.072
        col=lambda P: smin(.02,ring(P[:,[0,2,1]],(0,.09,1.335),.150,.140,.040,(10,0,0)),ring(P[:,[0,2,1]],(0,.085,1.375),.140,.130,.034,(10,0,0)))
        z=[(y,front(f,.0,y)+.006) for y in (1.20,1.11,1.02,.80,.71)]; L=[(m,f),(LINEN(),col)]; trim=[(BELT(),lambda P: np.min([cap(P,(-.060,y,a-.004),(.060,y+.006,a-.004),.012) for y,a in z],0)),(BRASS(),lambda P: np.min([ell(P,(.050,y+.005,a+.010),(.020,.020,.013)) for y,a in z],0))]
        paint=lambda P,N,C,ms,top,v: patch(P,mud(.5,.68)(P,C),top==0,(-.15,.72,front(f,-.15,.72)),(.9,0,.4),(0,1,0),.055,.05,(132,72,54),9)
    elif n==2:
        m=RINGS(); f0=wrap(src,.030,.50,5,fo,ragg=.03,shell=.04); man=lambda P: smax(.01,smin(.06,lathe(P,[(1.42,.15,.14,.10),(1.36,.21,.18,.10),(1.29,.31,.235,.10),(1.20,.40,.28,.09),(1.10,.42,.30,.07)])-.004*np.sin(th_(P)*9),shoulders(P,.02)),1.145+.03*np.cos(th_(P)*2)-P[:,1])
        f=lambda P: smin(.05,f0(P),shoulders(P,.008)); L=[(m,f)]; out=.058
        if livery: tb=LIV(); t0=wrap(src,.050,.46,6,folds(8,4,lambda y: .004+.022*ss(.86,.55,y)),ragg=.035); L.append((tb,lambda P: smax(.01,t0(P),(np.abs(np.arctan2(P[:,0],np.abs(P[:,2]-.05)))-1.0)*.3))); out=.076
        else: L.append((m,man))
        if livery: trim=[(RINGS(),lambda P: ring(P[:,[0,2,1]],(0,.09,1.335),.150,.140,.034,(10,0,0)))]
        paint=lambda P,N,C,ms,top,v: rings(P,mud(.42,.58)(P,C),np.isin(top,[i for i,x in enumerate(ms) if x is m]),np.where(P[:,1]>1.0,np.arctan2(P[:,0],P[:,2]-.06)*.34,np.arctan2(P[:,0],P[:,2]-.03)*.33))
    else:
        under=DYE(); f0=wrap(src,.026,.56,3,fo,ragg=.03,shell=.05); st=STEEL(); L=[(under,lambda P: smin(.05,f0(P),shoulders(P)))]; out=.075
        br=lambda P: smax(.012,smin(.03,lathe(P,src)-.052,ell(P,(0,1.08,.165),(.215,.19,.175)))-.010*np.exp(-(P[:,0]/.014)**2)*(P[:,2]>0),np.maximum(np.maximum(.925-P[:,1],P[:,1]-1.255+.35*np.maximum(0,.10-np.abs(P[:,0]))),(np.abs(P[:,0])-.265)))
        L+=[(st,br),(STEEL(tint=(.9,.9,.92)),plates([(.835,.045),(.765,.045),(.695,.050)],src,.052,None))]; L.append((BELT(),lambda P: smin(.02,ring(P[:,[0,2,1]],(0,.09,1.335),.150,.140,.036,(10,0,0)))))
        rv=[(x,y) for x in (-.20,.20) for y in (1.19,1.10,1.0)]+[(x,y) for y in (.835,.765,.695) for x in (-.18,.0,.18)]; Z=[None]
        def rivets(P):
            if Z[0] is None: g=lambda Q: np.minimum(br(Q),L[2][1](Q)); Z[0]=[(x,y,front(g,x,y)+.002) for x,y in rv]
            return np.min([ell(P,c,(.015,.015,.012)) for c in Z[0]],0)
        trim=[(BRASS(),rivets)]; paint=lambda P,N,C,ms,top,v: C+(A(88,56,38)/255*.8-C)*(np.isin(top,[1,2])*np.clip(fbm(P,13,6)*1.6-.45,0,.55))[:,None]       # rust
    bel=band(.89,.036,out,.05,src); L.append((BELT(),bel)); bz=front(bel,.03,.89); bk=[(.03+x,.893+y,front(bel,.03+x,.89)+.014) for x,y in ((-.054,-.050),(.054,-.050),(.054,.050),(-.054,.050))]
    trim=trim+[(BRASS(),lambda P: np.minimum(loop(P,bk,.0115),cap(P,(-.022,.893,bz+.006),(.082,.897,bz+.006),.008)))]+pouch((-.268,.795,.235+(out-.026)*.8),-48)
    return Part('body',(-.60,.34,-.50),(.60,1.50,.56),.0100,2100,L,paint),Part('trim',(-.60,.52,-.30),(.60,1.42,.60),.0050,520,trim)
def armour_head(sp,woman,n):                                          # their own face, cropped, under a quilted cap, a mail hood or a helm
    s=sp['seed']; sp=dict(sp); base=head({**sp,'hat':'none','mask':False},woman); L=[(m,(lambda f: lambda P: f(P*1.22)/1.22)(f)) for m,f in base.layers]; bare=L[:4]+(L[5:] if not woman else []); hm=HAIR(sp.get('hair',1.))
    bare.append((hm,lambda P: smax(.010,smax(.010,skullcap(P,.004),-ell(P,(0,.24,.14),(.168,.175,.17))),.12-P[:,1])-.004*noise(P*A(1,.4,1),30)))
    opening=lambda P,w=.150,h=.150,y=.235: ell(P,(0,y,.20),(w,h,.20)); al=lambda P: np.arctan2(P[:,0],P[:,2]+.02)
    shell=lambda P,r: smin(.05,ell(P,(0,.36,-.024),(.186+r,.176+r,.204+r)),ell(P,(0,.20,-.030),(.180+r,.14+r,.175+r)))
    if n==1: H=[(OAT(),lambda P: smax(.012,smax(.012,shell(P,.026)+quilt(6)(P,al(P)),-opening(P)),.085-P[:,1])),(BELT(),lambda P: chain(P,[(.165,.17,.055,.013),(.09,.055,.125,.012),(0,.030,.150,.013),(-.09,.055,.125,.012),(-.165,.17,.055,.013)],.008))]
    elif n==2: rm=RINGS(); H=[(rm,lambda P: smax(.012,smax(.012,smin(.05,shell(P,.026),ell(P,(0,.05,.01),(.20,.11,.185))),-opening(P,.142,.155,.235)),-.02-P[:,1]))]
    else: H=[(STEEL(),lambda P: smax(.010,smax(.010,smin(.03,ell(P,(0,.365,-.026),(.218,.215,.238)),ell(P,(0,.20,-.05),(.205,.14,.195)))-.012*np.exp(-(P[:,0]/.012)**2)*(P[:,1]>.40),-opening(P,.140,.175,.190)),.115+.10*np.maximum(0,-P[:,2])-P[:,1])),(STEEL(),lambda P: smin(.01,chain(P,[(0,.40,.196,.018),(0,.31,.218,.017),(0,.262,.262,.013)],.01),lambda_brow(P))),(BRASS(),lambda P: np.min([ell(P,(x,y,z),(.013,.013,.013)) for x,y,z in ((.17,.385,.10),(-.17,.385,.10),(.10,.395,.172),(-.10,.395,.172),(.186,.25,.03),(-.186,.25,.03))],0))]
    k=len(bare); fp=facepaint(dict(none=0.,stubble=1.).get(sp.get('beard','stubble'),.5) if not woman else 0.,sp.get('soft',.8 if woman else 0.),sp.get('iris',((70,62,44),(62,74,84),(58,48,36))[s%3]))
    def paint(P,N,C,ms,top,v):
        C=fp(P/1.22,N,C,ms,np.where(top>=k,99,top),v)
        if n==2: C=rings(P,C,top==k,al(P/1.22)*.235)
        if n==3: C=C+(A(88,56,38)/255*.8-C)*(np.isin(top,[k,k+1])*np.clip(fbm(P,13,6)*1.6-.5,0,.5))[:,None]
        return C
    return Part('head',(-.40,-.14,-.44),(.40,.84,.40),.0075,1800,big(1.22,bare+H),paint)
def lambda_brow(P): return smax(.006,np.abs(ell(P,(0,.365,-.026),(.226,.222,.246)))-.012,np.maximum(np.abs(P[:,1]-.375)-.020,-P[:,2]))
def armour_limb(kind):
    g=lambda P: np.arctan2(P[:,0],P[:,2]); base=upper(DYE(),6)[0]; o=lambda P,k: base[1](P)-k
    if kind=='padarm': return Part('arm',(-.18,-.44,-.18),(.18,.14,.18),.008,220,[(DYE(edge=.7),lambda P: o(P,.012)+quilt(4)(P,g(P)))])
    if kind=='padfore': L=fore(DYE(edge=.7),6,False); c=L[1]; return Part('fore',(-.17,-.50,-.17),(.17,.10,.17),.0055,560,[L[0],(c[0],lambda P: c[1](P)-.012+quilt(4)(P,g(P)))],handpaint)
    if kind=='mailarm': return Part('arm',(-.18,-.44,-.18),(.18,.14,.18),.008,200,[(RINGS(),lambda P: smin(.02,o(P,.010),lathe(P,[(-.2,.115,.11,0),(-.33,.128,.122,0),(-.40,.13,.124,0)],folds(5,6,lambda y:.007))))],lambda P,N,C,ms,top,v: rings(P,C,top==0,g(P)*.11))
    if kind=='mailfore':
        L=fore(LINEN(),6,True); return Part('fore',(-.17,-.50,-.17),(.17,.10,.17),.0055,560,[L[0],(LINEN(),lambda P: lathe(P,[(.07,.07,.07,0),(.03,.088,.085,0),(-.10,.080,.077,0)],folds(6,3,lambda y:.006))),(BELT(),lambda P: lathe(P,[(-.07,.098,.092,0),(-.13,.094,.088,0),(-.205,.080,.078,0)])-.004*(np.abs(np.abs(P[:,1]+.138)-.045)<.008))],handpaint)
    if kind=='platearm': return Part('arm',(-.20,-.44,-.20),(.20,.17,.20),.008,300,[(DYE(),lambda P: o(P,.004)),(STEEL(),lambda P: np.min([smax(.008,np.abs(ell(P,(.0,-.045-.058*i,0),(.142-.010*i,.125,.142-.010*i)))-.013,np.maximum(-.085-.058*i-P[:,1],P[:,1]-.10)) for i in range(3)],0)),(BRASS(),lambda P: np.min([ell(P,(x*.128,-.09,z*.128),(.014,.014,.014)) for x,z in ((1,0),(-1,0),(0,1),(0,-1))],0))])
    if kind=='platefore': L=fore(LINEN(),6,False); return Part('fore',(-.18,-.50,-.18),(.18,.12,.18),.0055,600,[L[0],(DYE(),L[1][1]),(STEEL(),lambda P: smin(.004,lathe(P,[(-.045,.112,.107,0),(-.12,.104,.099,0),(-.215,.098,.094,0),(-.235,.112,.108,0)]),smax(.01,ell(P,(0,.0,-.02),(.125,.085,.125)),P[:,2]-.02)))],handpaint)
    if kind=='plateshin': L=shin(GREY(),6); return Part('shin',(-.21,-.45,-.21),(.21,.12,.34),.007,520,L+[(STEEL(),lambda P: smin(.004,smax(.008,lathe(P,[(-.10,.160,.158,.012),(-.20,.142,.140,.004),(-.31,.118,.120,.0)])-.008*np.exp(-(P[:,0]/.012)**2),-.02-P[:,2]),ell(P,(0,-.01,.10),(.105,.095,.085))))],shinpaint)
# ---- things in the hand: the handle lies along +z through the closed fist, long poles stand upright beside it
def tool(k):
    wob=lambda P: .004*noise(P,7)+.002*noise(P*A(4,4,1),20); H=lambda a,b,r=.022: (lambda P: cap(P,(0,0,a),(.006,.004,b),r,r*1.1)-wob(P)); GR=(BELT(),lambda P: cap(P,(0,0,-.06),(0,0,.07),.027)-.003*np.sin(P[:,2]*160))
    pole=lambda P: cap(P,(-.028,-.52,0),(-.28,1.6,0),.024,.022)-.003*noise(P*A(3,1,3),8)
    dn=lambda P,c,u: P-A(*c)
    if k=='spear': L=[(WOOD(),pole),(METAL(),lambda P: smax(.004,smin(.02,ell(P,(-.302,1.78,0),(.070,.20,.022),(0,0,6.8)),cap(P,(-.27,1.52,0),(-.29,1.68,0),.032,.026)),-9+P[:,1]*0)),(BELT(),lambda P: cap(P,(-.258,1.42,0),(-.27,1.52,0),.030)-.004*np.sin(P[:,1]*190))]
    elif k=='fork': L=[(WOOD(),pole),(METAL(),lambda P: np.min([cap(P,(-.42,1.62,0),(-.16,1.60,0),.018),*[chain(P,[(x,1.62,0,.016),(x-.02,1.80,.03,.013),(x-.03,2.0,.02,.004)]) for x in (-.415,-.29,-.165)]],0))]
    elif k=='staff': L=[(WOOD(),lambda P: smin(.03,pole(P)-.006*noise(P,9),chain(P,[(-.27,1.55,0,.032),(-.34,1.68,.02,.036),(-.28,1.80,.03,.034),(-.20,1.74,.02,.026),(-.22,1.66,.01,.018)])))]
    elif k=='hammer': L=[(WOOD(),H(-.16,.46)),(METAL(),lambda P: smin(.012,box(P,(0,.01,.45),(.058,.145,.062),.016),box(P,(0,-.12,.45),(.070,.045,.074),.018))-.003*fbm(P,22))]
    elif k=='axe': L=[(WOOD(),H(-.18,.68)),(METAL(),lambda P: smax(.006,smin(.03,box(P,(0,0,.60),(.034,.055,.055),.012),smax(.01,ell(P,(0,-.14,.60),(.026,.19,.155)),-ell(P,(0,-.02,.79),(.2,.12,.12)))),-.27-P[:,1]-.6*(P[:,2]-.6)**2))]
    elif k=='pick': L=[(WOOD(),H(-.18,.74)),(METAL(),lambda P: chain(P,[(0,-.36,.60,.007),(0,-.18,.68,.026),(0,0,.71,.040),(0,.18,.68,.026),(0,.34,.61,.010)],.02))]
    elif k=='saw': L=[(WOOD(),lambda P: smin(.02,cap(P,(0,-.075,.02),(0,.075,-.02),.024),cap(P,(0,.06,0),(0,.05,.14),.020),cap(P,(0,-.06,.02),(0,-.05,.14),.020))),(METAL(),lambda P: smax(.002,box(P,(0,-.02+0*1,.46),(.0085,.085,.35),.003),(np.abs(P[:,1]+.02)-(.092-.05*(P[:,2]-.1)-.008*np.abs(np.sin(P[:,2]*70)))))) ]
    elif k=='sword': L=[(BELT(),lambda P: cap(P,(0,0,-.10),(0,0,.09),.022)-.003*np.sin(P[:,2]*150)),(BRASS(),lambda P: smin(.01,chain(P,[(-.135,.0,.135,.020),(0,0,.105,.022),(.135,0,.135,.020)]),ell(P,(0,0,-.135),(.034,.034,.034)))),(METAL(),lambda P: smax(.003,ell(P,(0,0,.45),(.052,.017,.62)),np.maximum(.10-P[:,2],P[:,2]-.99)))]
    elif k=='maul': L=[(WOOD(),H(-.28,.95,.026)),(METAL(),lambda P: smin(.02,box(P,(0,0,.84),(.105,.20,.105),.030),box(P,(0,.17,.84),(.122,.045,.122),.022),box(P,(0,-.17,.84),(.122,.045,.122),.022))-.005*fbm(P,14))]
    elif k=='whip': L=[(WOOD(),lambda P: cap(P,(0,-.12,0),(.25,1.25,0),.020,.012)),(BELT(),lambda P: chain(P,[(.25,1.25,0,.011),(.42,1.30,0,.010),(.60,1.08,.02,.010),(.72,.75,.03,.009),(.70,.52,.02,.007)],.01))]
    elif k=='cudgel': L=[(WOOD(),lambda P: chain(P,[(0,0,-.16,.026),(0,0,.25,.036),(0,.01,.52,.066),(0,.01,.64,.058)],.03)-.008*noise(P,14)),(METAL(),lambda P: np.min([ell(P,(.072*np.cos(a),.01+.072*np.sin(a),.54+.03*(i%2)),(.014,.014,.014)) for i,a in enumerate(np.linspace(0,6.28,8)[:-1])],0))]
    elif k=='keys': L=[(METAL(),lambda P: np.min([ring(P,(0,-.06,0),.075,.075,.011)]+[smin(.004,cap(P,(x*.6,-.13,z),(x*1.3,-.30,z),.011),ring(P,(x*.55,-.115,z),.024,.024,.009),box(P,(x*1.3+.018,-.285,z),(.022,.020,.008),.004)) for x,z in ((-.05,-.014),(.0,.012),(.055,-.006))],0))]
    elif k=='shield':
        r=lambda P: np.hypot(P[:,1]-0,P[:,2]); dome=lambda P: P[:,0]-.10-.045*np.clip(1-(r(P)/.40)**2,0,1); sl=lambda P: smax(.01,np.abs(dome(P))-.022,r(P)-.39); L=[(LIV(),sl),(METAL(),lambda P: smin(.006,ring(P[:,[2,1,0]],(0,0,.10),.385,.385,.022),smax(.01,ell(P,(.12,0,0),(.095,.105,.105)),.12-P[:,0]))),(WOOD(),lambda P: smax(.006,np.abs(dome(P)+.030)-.012,r(P)-.375))]
        return Part('tool_shield',(-.02,-.45,-.45),(.27,.45,.45),.0080,420,L,lambda P,N,C,ms,top,v: C*(1-.5*((top==0)&(np.abs(((P[:,2]/.13+.5)%1)-.5)<.03)))[:,None])
    hi=dict(spear=(-.45,-.82,-.12),fork=(-.50,-.82,-.12),staff=(-.45,-.82,-.12),whip=(-.1,-.2,-.1),keys=(-.14,-.36,-.06)).get(k,(-.20,-.42,-.33)); up=dict(spear=(.10,2.05,.12),fork=(.10,2.05,.12),staff=(.10,1.90,.12),whip=(.80,1.36,.12),keys=(.14,.06,.06)).get(k,(.20,.40,1.10))
    return Part('tool_'+k,hi,up,.0075 if k in('spear','fork','staff') else .0055,260,L)
AT=dict(spear=(-.125,-.30,.100),fork=(-.125,-.30,.100),staff=(-.125,-.30,.100),whip=(-.035,-.30,.06),keys=(0,-.40,.0),shield=(.045,-.13,.02))
# ---- putting them together
def limbset(sp,woman):                                                  # shared between people, by cloth and cut
    if woman:
        bm=['blue','brown','green','grey','linen'][sp['seed']//10%5]; top='linen' if not sp.get('shawl') else bm; r=sp.get('rolled',False); leg='green'
    else: top=sp.get('sleeve') or ('dye' if sp.get('tunic')=='dye' or sp.get('over') in('coat','robe') else 'linen'); r=sp.get('rolled',top=='linen'); leg=sp.get('legs','green')
    return top,bool(r),leg
def limbparts(key):
    kind,m,r=key; M=dict(dye=DYE,linen=LINEN,grey=GREY,brown=BROWN,green=GREEN,blue=BLUE)[m]()
    L=limbs(M,M,6 if m in('linen','green') else 11,r); return L[{'arm':0,'fore':1,'leg':2,'shin':3}[kind]]
DENS=dict(body=170,head=240,trim=200,arm=170,fore=200,leg=150,shin=190,tool=170,hood=170)      # points of paint to a metre: enough for a stroke to have an edge
FARTRIS=dict(body=400,head=330,trim=70,arm=40,fore=80,leg=30,shin=70,tool=50,hood=120)
def jobs():
    J={}
    for n,sp in {**MEN,**WOMEN}.items():
        w=n in WOMEN; J[n+'/body']=(lambda sp=sp,w=w: (woman_body if w else man_body)(sp)[0]); J[n+'/trim']=(lambda sp=sp,w=w: (woman_body if w else man_body)(sp)[1]); J[n+'/head']=(lambda sp=sp,w=w: head(sp,w))
        a,r,l=limbset(sp,w)
        for k in (('arm',a,False),('fore',a,r),('leg',l,False),('shin',l,False)): J['limb/%s_%s_%d'%(k[0],k[1],k[2])]=(lambda k=k: limbparts(k))
        for t in [sp.get('tool')]+(['shield'] if sp.get('shield') else []):
            if t: J['tool/'+t]=(lambda t=t: tool(t))
    for n in (1,2,3):
        J['armour_%d/body'%n]=lambda n=n: armour_body(n)[0]; J['armour_%d/trim'%n]=lambda n=n: armour_body(n)[1]
        for w in WEARERS: J['%s_a%d/head'%(w,n)]=lambda w=w,n=n: armour_head({**MEN,**WOMEN}[w],w in WOMEN,n)
    J['guard_livery/body']=lambda: armour_body(2,True)[0]; J['guard_livery/trim']=lambda: armour_body(2,True)[1]
    for k,part in (('padarm','arm'),('padfore','fore'),('mailarm','arm'),('mailfore','fore'),('platearm','arm'),('platefore','fore'),('plateshin','shin')): J['limb/%s_%s'%(part,k)]=lambda k=k: armour_limb(k)
    J['hood/hood']=lambda: Part('hood',(-.40,-.14,-.50),(.40,.90,.40),.0075,620,big(1.22,[(DYE(),hood(3))]),lambda P,N,C,ms,top,v: seamline(P/1.22,C,top==0,[(.14,.56,.0),(.20,.48,.02),(.235,.38,.03),(.235,.29,.05)]))
    return J
T0=time.time(); CACHE=os.environ.get('FOLK_CACHE','/tmp/folk_cache'); _J={}
def part_kind(j): a,b=j.split('/'); return b.split('_')[0] if a=='limb' else 'tool' if a=='tool' else b
def work(a):
    j,far=a; p=_J[j](); k=part_kind(j); p.step*=1.25 if far else 1; d=make(p,(260 if 'plateshin' in j else FARTRIS[k]) if far else p.tris,DENS[k]*(.38 if far else 1)*(1.1 if any(x in j for x in ('armour_2/body','guard_livery/body','mail')) else 1)); pickle.dump(d,open(f"{CACHE}/{j.replace('/','__')}{'~far' if far else ''}",'wb')); print(round(time.time()-T0),j,'far' if far else '',len(d['f']),d['im'].shape[:2],flush=True)
def run(a):
    try: work(a)
    except Exception: import traceback; print('FAILED',a,traceback.format_exc()[-600:],flush=True)
def pack(ds,width):                                                     # shelves, tallest first
    x=y=h=0; at={}
    for j in sorted(ds,key=lambda j:-ds[j]['im'].shape[0]):
        H,W=ds[j]['im'].shape[:2]
        if x+W>width: x=0; y+=h; h=0
        at[j]=(x,y); x+=W; h=max(h,H)
    H=(y+h+3)//4*4; im=np.zeros((H,width,5),np.uint8)
    for j,(x,y) in at.items(): a=ds[j]['im']; im[y:y+a.shape[0],x:x+a.shape[1]]=a
    return at,im
def write(path,nodes):                                                  # nodes: (name, parent, pivot, [(v,n,uv,f)...])
    buf=[b'']; n0=0; g=dict(asset=dict(version='2.0',generator='livingworld people'),scene=0,scenes=[dict(nodes=[])],nodes=[],meshes=[],accessors=[],bufferViews=[],materials=[dict(pbrMetallicRoughness=dict(metallicFactor=0,roughnessFactor=1))]); ids={}; tris=0
    def acc(a,typ,ct,target,mm=False):
        nonlocal n0
        g['bufferViews'].append(dict(buffer=0,byteOffset=n0,byteLength=a.nbytes,target=target)); d=dict(bufferView=len(g['bufferViews'])-1,componentType=ct,count=len(a),type=typ)
        if mm: d.update(min=a.min(0).tolist(),max=a.max(0).tolist())
        buf.append(a.tobytes()); n0+=a.nbytes; g['accessors'].append(d); return len(g['accessors'])-1
    for name,par,piv,(v,n,uv,f) in nodes:
        tris+=len(f); g['meshes'].append(dict(primitives=[dict(attributes=dict(POSITION=acc(v.astype(np.float32),'VEC3',5126,34962,True),NORMAL=acc(n.astype(np.float32),'VEC3',5126,34962),TEXCOORD_0=acc(uv.astype(np.float32),'VEC2',5126,34962)),indices=acc(np.ascontiguousarray(f,np.uint32).reshape(-1),'SCALAR',5125,34963),material=0)]))
        ids[name]=len(g['nodes']); g['nodes'].append(dict(name=name,mesh=len(g['meshes'])-1,translation=[float(x) for x in piv]))
        if par: g['nodes'][ids[par]].setdefault('children',[]).append(ids[name])
        else: g['scenes'][0]['nodes'].append(ids[name])
    g['buffers']=[dict(byteLength=n0,uri='data:application/octet-stream;base64,'+base64.b64encode(b''.join(buf)).decode())]; json.dump(g,open(path,'w')); return tris
def assemble(out,far):
    J=jobs(); ds={j:pickle.load(open(f"{CACHE}/{j.replace('/','__')}{'~far' if far else ''}",'rb')) for j in J}; at,im=pack(ds,1024 if far else 4096); H,W=im.shape[:2]; os.makedirs(out,exist_ok=True)
    Image.fromarray(im[...,:3]).save(out+'/figures_atlas.webp',quality=93,method=5); m=np.dstack([im[...,3],im[...,4],im[...,4]*0]); Image.fromarray(m).resize((W//2,H//2),Image.BOX).save(out+'/figures_mask.png',optimize=True)
    def geo(js,mir=False,scale=1.):
        vs=[];ns=[];us=[];fs=[];b=0
        for j in js:
            d=ds[j]; v,n,f=d['v']*scale,d['n'],d['f']
            if mir: v=v*A(-1,1,1); n=n*A(-1,1,1); f=f[:,::-1]
            vs.append(v); ns.append(n); fs.append(f+b); us.append((d['uv']+A(*at[j]))/A(W,H)); b+=len(v)
        return np.concatenate(vs),np.concatenate(ns),np.concatenate(us),np.concatenate(fs)
    total=[]
    ALL={**MEN,**WOMEN}; OWN={1:('padarm','padfore',None),2:('mailarm','mailfore',None),3:('platearm','platefore','plateshin')}
    for n,sp,arm in [(n,sp,0) for n,sp in ALL.items()]+[(n,ALL[n],k) for n in WEARERS for k in (1,2,3)]:
        w=n in WOMEN; a,r,l=limbset(sp,w); c=.6 if sp.get('child') else 1.; hc=c*(1.35 if sp.get('child') else 1.); T=tree(.138,.29) if w else tree(); N=[]; me=n+('_a%d'%arm if arm else '')
        lim=dict(arm='limb/arm_%s_0'%a,fore='limb/fore_%s_%d'%(a,r),leg='limb/leg_%s_0'%l,shin='limb/shin_%s_0'%l); own=OWN.get(arm) or (OWN[2] if sp.get('mail') else (None,)*3)
        for k,o in zip(('arm','fore','shin'),own):
            if o: lim[k]='limb/%s_%s'%(k,o)
        slim=A(.90,1,.92) if arm and w else 1.
        for node,(par,piv,pt,mir) in T.items():
            js=['armour_%d/body'%arm,'armour_%d/trim'%arm] if pt=='body' and arm else [n+'/body',n+'/trim'] if pt=='body' else [me+'/head'] if pt=='head' else [lim[pt]]
            N.append((node,par,A(*piv)*c,geo(js,mir,hc if pt=='head' else c*slim if pt=='body' else c)))
        if sp.get('tool'): N.append(('tool_r','forearm_r',A(*AT.get(sp['tool'],(-.012,-.355,.0)))*A(-1,1,1)*c,geo(['tool/'+sp['tool']])))
        if sp.get('shield'): N.append(('tool_l','forearm_l',A(*AT['shield']),geo(['tool/shield'])))
        total.append((me,write(f'{out}/figure_{me}.gltf',N)))
    tiny=(np.zeros((3,3),np.float32),np.tile(A(0,1,0),(3,1)),np.zeros((3,2),np.float32),np.array([[0,1,2]],np.uint32))
    write(f'{out}/figure_hood.gltf',[('head',None,(0,1.215,.253),tiny),('hood','head',(0,0,0),geo(['hood/hood']))]); print(out,(W,H),total)
if __name__=='__main__':
    os.makedirs(CACHE,exist_ok=True); _J=jobs(); want=sys.argv[2].split(',') if len(sys.argv)>2 else []
    todo=[(j,far) for j in _J for far in (False,True) if 'all' in want or any(j.startswith(w) for w in want) or not os.path.exists(f"{CACHE}/{j.replace('/','__')}{'~far' if far else ''}")]
    todo.sort(key=lambda a:(a[1],-dict(body=5,head=4,trim=2).get(part_kind(a[0]),1)))
    from multiprocessing import get_context
    with get_context('fork').Pool(4) as po: po.map(run,todo,chunksize=1)
    if os.environ.get('PARTS_ONLY'): sys.exit()
    assemble(sys.argv[1]+'/folk',False); assemble(sys.argv[1]+'/folk_far',True)
