# The dark things of the design: goblins, werewolves, vampires and bears, sculpted and painted as the people are.
#   python3 dark.py <out dir> [kinds, or "all"]      writes <out>/folk_dark and <out>/folk_dark_far (godot/), parts kept in $DARK_CACHE
# They move by the people's own movements (the bear by the beasts'), so they need none of their own.
import sys, os, pickle; _argv=sys.argv; sys.argv=sys.argv[:1]; from people import *; sys.argv=_argv
cols=lambda src,a,b,c,**k: Mat(src,**{**dict(k=.6,edge=.5,dab=.013,mottle=.14,cols=(a,b,c)),**k})
GOB=lambda: cols('skin',(30,38,22),(86,102,62),(138,150,102)); IVORY=lambda: cols('skin',(120,108,84),(214,204,176),(240,234,214),edge=.2)
PELT=lambda: cols('wool',(16,13,12),(58,48,42),(118,102,88),edge=.8,dab=.012); DUSK=lambda: cols('wool',(30,24,20),(92,76,62),(150,130,108),edge=.8)
BEAR=lambda: cols('wool',(20,11,7),(76,46,28),(136,94,60),edge=.8,dab=.014); SNOUT=lambda: cols('wool',(60,40,26),(128,94,66),(176,140,104),edge=.5)
BLACK=lambda: cols('leather',(8,7,8),(22,20,22),(52,48,50),edge=.6); CLAW=lambda: cols('leather',(20,16,12),(70,60,48),(140,128,104),edge=.9)
AMBER=(232,170,28); BLOOD=(186,26,20)
def cone(a,b,r0,r1=.004): return lambda P: cap(P,a,b,r0,r1)
def fur(f,k=38,d=.009): return lambda P: f(P)-d*(noise(P*A(1,.45,1),k,3)+.5*noise(P*A(1,.45,1),k*2,5))
def toward(col,amount,mats):            # paints those materials toward a colour, after whatever paint they have
    def wrapped(old):
        def paint(P,N,C,ms,top,v):
            if old: C=old(P,N,C,ms,top,v)
            C=C.copy(); on=np.isin(top,mats); g=C[on].mean(1,keepdims=True); C[on]+=(A(*col)/255*(.45+.95*g)-C[on])*amount; return C
        return paint
    return wrapped

# ---- goblins: small, long nosed, long eared, in rags
def goblin_head(s,woman):
    sp=dict(seed=s,hat='none',style='bald',nose=1.85,jaw=.86,beard='none',iris=AMBER); h=head(sp,woman)
    skin=GOB(); L=[(skin,h.layers[0][1]),h.layers[1],(skin,h.layers[2][1]),(BLACK(),h.layers[3][1])]
    ears=lambda P: smax(.006,chain(mx(P),[(.17,.31,-.01,.052),(.29,.355,-.05,.030),(.40,.43,-.095,.005)],.02),-cap(mx(P),(.21,.335,.03),(.33,.39,-.04),.022,.006))
    fang=lambda P: cone((.028,.172,.182),(.034,.205,.196),.010,.002)(mx(P))
    k=1.22; L+=big(k,[(skin,ears),(IVORY(),fang)])
    if woman: L+=big(k,[(HAIR(.4),lambda P: chain(P,[(0,.53,-.02,.050),(0,.50,-.17,.045),(.01,.36,-.25,.030),(.02,.20,-.24,.008)],.03)-.008*noise(P*A(1,.4,1),34))])
    return Part('head',(-.56,-.14,-.46),(.56,.82,.46),.0075,1900,L,h.paint)
def goblin_body(s,woman):
    sp=dict(seed=s,tunic='linen',over='jerkin' if s%2 else None,belly=1.08,legs='brown'); b,t=man_body(sp)
    return b,t
# ---- vampires: the person somebody was, gone white, red eyed and long toothed, in a long black coat
def vamp_head(s,woman):
    sp=dict(seed=s,hat='none',nose=.78 if woman else .9,jaw=.92 if woman else 1.0,soft=.6 if woman else .1,hair=.34,beard='none',iris=BLOOD); h=head(sp,woman)
    fang=lambda P: cone((.021,.172,.190),(.022,.134,.188),.0085,.0018)(mx(P))
    L=list(h.layers)+big(1.22,[(IVORY(),fang)])
    pale=toward((214,208,214),.72,[0,2])(h.paint)
    def paint(P,N,C,ms,top,v):
        C=pale(P,N,C,ms,top,v).copy(); e=top==[k for k,m in enumerate(ms) if m is EYE][0]; dd=np.linalg.norm((mx(P)-A(.062,.276,.168))[:,:2],axis=1)
        C[e]=A(*BLOOD)/255*.6; C[e&(dd<.013)]=A(255,60,40)/255; C[e&(dd<.005)]=.03; return C
    return Part('head',h.lo,h.hi,.007,1900,L,paint)
def vamp_body(s,woman):
    sp=dict(seed=s,over='coat',legs='grey'); b,t=man_body(sp)
    collar=lambda P: smax(.006,np.abs(np.hypot(P[:,0],(P[:,2]-.10)*1.15)-.17-.35*np.maximum(0,P[:,1]-1.30))-.012,np.maximum(np.maximum(1.28-P[:,1],P[:,1]-1.48-.55*np.abs(P[:,0])),P[:,2]-.15))
    b.layers=b.layers+[(BLACK(),collar)]
    return b,t
def dark_coat(im):                      # the dyed cloth goes black, lined with old blood, whoever wears it
    im=im.copy(); dyed=im[...,3]>60; g=im[...,:3].astype(np.float32).mean(2,keepdims=True)/255
    black=(A(34,28,36)*(.35+1.9*g)).clip(0,255).astype(np.uint8); im[...,:3]=np.where(dyed[...,None],black,im[...,:3]); im[...,3:]=np.where(dyed[...,None],0,im[...,3:]); return im
# ---- werewolves: a wolf stood upright, heavy in the shoulder, long armed
def wolf_head():
    skull=lambda P: smin(.06,ell(P,(0,.33,.02),(.17,.165,.18)),ell(mx(P),(.10,.27,.07),(.085,.085,.10)),chain(P,[(0,.30,.13,.105),(0,.265,.30,.066),(0,.255,.41,.045)],.04))
    jaw=lambda P: chain(P,[(0,.17,.10,.075),(0,.165,.27,.040),(0,.175,.37,.024)],.03)
    head_=lambda P: smin(.012,smax(.008,fur(skull,40,.008)(P),-cap(mx(P),(0,.215,.42),(.085,.225,.19),.020,.028)),fur(jaw,40,.005)(P))
    ears=lambda P: smax(.006,chain(mx(P),[(.105,.43,-.02,.060),(.150,.55,-.05,.028),(.175,.63,-.07,.004)],.02),-cap(mx(P),(.125,.47,.04),(.170,.59,-.02),.028,.006))
    ruff=fur(lambda P: smin(.08,ell(P,(0,.14,-.07),(.215,.17,.17)),ell(mx(P),(.15,.24,-.04),(.07,.12,.09))),26,.022)
    eye=lambda P: ell(mx(P),(.072,.352,.190),(.028,.020,.018))
    teeth=lambda P: np.minimum(cone((.040,.245,.36),(.042,.185,.368),.012,.002)(mx(P)),cone((.030,.180,.34),(.031,.222,.348),.009,.002)(mx(P)))
    nose=lambda P: ell(P,(0,.272,.452),(.040,.028,.028))
    brow=lambda P: chain(mx(P),[(.03,.392,.190,.022),(.09,.412,.175,.026),(.15,.395,.12,.012)],.02)
    L=[(PELT(),head_),(PELT(),ears),(PELT(),ruff),(cols('skin',(150,100,10),(236,176,30),(255,226,110),edge=0),eye),(IVORY(),teeth),(BLACK(),nose),(PELT(),brow)]
    def paint(P,N,C,ms,top,v):
        C=C.copy(); d=np.linalg.norm((mx(P)-A(.072,.352,.208))[:,:2],axis=1); C[(top==3)&(d<.008)]=.04
        C[np.isin(top,[0])&(P[:,2]>.18)&(P[:,1]<.25)]*=.75; return C
    return Part('head',(-.30,-.06,-.30),(.30,.66,.52),.0070,2200,L,paint)
def wolf_body():
    chest=lambda P: smin(.09,lathe(P,TORSO)-(-.05),ell(P,(0,1.13,.02),(.34,.23,.25)),ell(mx(P),(.27,1.22,.11),(.16,.13,.15)),ell(P,(0,.86,.02),(.20,.22,.17)),ell(P,(0,1.32,.14),(.19,.14,.17)))
    hips=lambda P: ell(P,(0,.81,-.01),(.265,.19,.20))
    tail=lambda P: chain(P,[(0,.80,-.14,.06),(0,.70,-.34,.085),(0,.52,-.47,.070),(0,.36,-.52,.012)],.04)
    L=[(PELT(),fur(lambda P: smin(.06,chest(P),hips(P)),30,.016)),(PELT(),fur(tail,28,.022)),(DUSK(),fur(lambda P: ell(P,(0,1.12,.22),(.17,.20,.07)),34,.018))]
    cloth=lambda P: smax(.008,smax(.008,np.abs(lathe(P,TORSO)+.022)-.012,np.maximum(P[:,1]-.90,.55+ragged(np.arctan2(P[:,0],P[:,2]),4,.09)-P[:,1])),-.0*P[:,1]-1)
    L.append((cols('trouser',(26,20,16),(70,56,44),(116,96,76),edge=.8),cloth))       # what is left of their clothes
    return Part('body',(-.56,.28,-.62),(.56,1.54,.46),.0100,2600,L)
def claws(P): return np.min([cap(P,(x,-.355,z),(x-.014,-.455,z+.012),.015,.002) for x,z in ((-.006,.085),(.012,.045),(.022,.0),(.004,-.045))],0)
def wolf_arm(): return Part('arm',(-.18,-.46,-.18),(.18,.18,.18),.008,260,[(PELT(),fur(lambda P: chain(P,[(0,.01,0,.125),(0,-.15,.0,.105),(0,-.37,0,.078)],.04),30,.014))])
def wolf_fore():
    f=lambda P: chain(P,[(0,.02,0,.082),(0,-.10,0,.095),(0,-.25,.005,.060)],.03)
    hand_=lambda P: smin(.012,ell(P,(0,-.295,.01),(.052,.062,.078)),*[chain(P,[(x,-.31,z,.022),(x-.012,-.37,z+.010,.016)],.008) for x,z in ((-.006,.075),(.012,.035),(.022,-.010),(.004,-.050))])
    return Part('fore',(-.18,-.50,-.18),(.18,.12,.18),.006,520,[(PELT(),fur(f,34,.012)),(PELT(),hand_),(CLAW(),claws)])
def wolf_leg(): return Part('leg',(-.20,-.50,-.20),(.20,.16,.22),.009,240,[(PELT(),fur(lambda P: chain(P,[(0,.02,-.02,.135),(0,-.20,.04,.125),(0,-.37,.09,.078)],.05),30,.014))])
def wolf_shin():
    f=lambda P: chain(P,[(0,.03,.09,.082),(0,-.14,-.08,.068),(0,-.33,-.03,.046),(0,-.38,.02,.046)],.03)
    paw=lambda P: smax(.008,smin(.02,ell(P,(0,-.385,.085),(.092,.050,.120)),*[ell(P,(x,-.400,.185),(.030,.030,.040)) for x in (-.058,-.020,.020,.058)]),-.425-P[:,1])
    nails=lambda P: np.min([cap(P,(x,-.400,.205),(x,-.420,.252),.012,.002) for x in (-.058,-.020,.020,.058)],0)
    return Part('shin',(-.18,-.46,-.20),(.18,.14,.30),.006,480,[(PELT(),fur(f,34,.011)),(PELT(),paw),(CLAW(),nails)])
# ---- bears: on four legs, as tall at the hump as a man's chest
B=dict(w=.50,top=1.34,belly=.52,L=.86,lw=.14); BH=B['belly']+.14
def bear_body():
    f=lambda P: smin(.14,ell(P,(0,.94,-.42),(.43,.40,.50)),ell(P,(0,.95,.06),(.45,.40,.55)),ell(P,(0,1.07,.40),(.44,.43,.40)),ell(P,(0,1.02,.70),(.29,.29,.28)))
    tail=lambda P: ell(P,(0,1.06,-.93),(.09,.09,.10))
    return Part('body',(-.62,.38,-1.14),(.62,1.64,1.12),.016,2800,[(BEAR(),fur(f,19,.026)),(BEAR(),fur(tail,28,.016))],lambda P,N,C,ms,top,v: C*(1-.28*ss(.85,.55,P[:,1]))[:,None])
def bear_head():
    skull=lambda P: smin(.08,ell(P,(0,.0,.13),(.23,.21,.22)),ell(P,(0,.05,-.02),(.20,.20,.18)),ell(mx(P),(.12,-.06,.16),(.11,.10,.12)))
    snout=lambda P: chain(P,[(0,-.05,.28,.115),(0,-.09,.46,.076)],.04)
    jaw=lambda P: chain(P,[(0,-.19,.18,.095),(0,-.19,.40,.050)],.03)
    ears=lambda P: smax(.01,ell(mx(P),(.165,.20,.06),(.085,.085,.045)),-ell(mx(P),(.168,.205,.11),(.052,.052,.035)))
    eye=lambda P: ell(mx(P),(.098,.055,.318),(.026,.022,.018))
    nose=lambda P: ell(P,(0,-.062,.535),(.058,.040,.035))
    teeth=lambda P: cone((.046,-.135,.43),(.047,-.185,.436),.015,.003)(mx(P))
    L=[(BEAR(),fur(skull,24,.018)),(SNOUT(),fur(snout,44,.006)),(SNOUT(),fur(jaw,44,.006)),(BEAR(),fur(ears,34,.01)),(BLACK(),eye),(BLACK(),nose),(IVORY(),teeth)]
    def paint(P,N,C,ms,top,v): C=C.copy(); C[np.linalg.norm(mx(P)-A(.092,.066,.336),axis=1)<.008]=.9; return C
    return Part('head',(-.32,-.32,-.24),(.32,.34,.60),.008,2000,L,paint)
def bear_leg(front_): 
    z=.02 if front_ else -.03
    f=lambda P: chain(P,[(0,.10,z,.21),(0,-.12,z*2,.165),(0,-.5*BH,0,.135)],.06)
    return Part('leg',(-.28,-.52,-.30),(.28,.34,.30),.011,420,[(BEAR(),fur(f,26,.018))])
def bear_shin():
    h=.5*BH
    f=lambda P: chain(P,[(0,.02,0,.135),(0,-h+.14,-.01,.118),(0,-h+.08,.01,.115)],.03)
    paw=lambda P: smax(.01,smin(.03,ell(P,(0,-h+.06,.07),(.150,.080,.180)),*[ell(P,(x,-h+.045,.21),(.045,.045,.055)) for x in (-.095,-.032,.032,.095)]),-h-P[:,1])
    nails=lambda P: np.min([cap(P,(x,-h+.040,.245),(x,-h+.006,.312),.016,.003) for x in (-.095,-.032,.032,.095)],0)
    return Part('shin',(-.24,-.38,-.22),(.24,.20,.36),.008,520,[(BEAR(),fur(f,30,.015)),(BEAR(),fur(paw,40,.007)),(CLAW(),nails)])

# ---- putting them together
GOBLINS={'goblin':(3,False),'goblin_2':(8,False),'goblin_3':(5,True)}; VAMPS={'vampire':(11,False),'vampire_woman':(16,True)}
def jobs():
    J={}
    for n,(s,w) in GOBLINS.items():
        J[n+'/head']=lambda s=s,w=w: goblin_head(s,w); J[n+'/body']=lambda s=s,w=w: goblin_body(s,w)[0]; J[n+'/trim']=lambda s=s,w=w: goblin_body(s,w)[1]
    skin=lambda p: setattr(p,'layers',[(GOB(),p.layers[0][1])]+list(p.layers[1:])) or p
    J['gob/arm']=lambda: Part('arm',(-.16,-.44,-.16),(.16,.12,.16),.008,190,upper(BROWN(),6))
    J['gob/fore']=lambda: skin(Part('fore',(-.17,-.50,-.17),(.17,.10,.17),.0055,760,fore(BROWN(),6,True),handpaint))
    J['gob/leg']=lambda: limbs(BROWN(),BROWN(),6)[2]; J['gob/shin']=lambda: limbs(BROWN(),BROWN(),6)[3]
    for n,(s,w) in VAMPS.items():
        J[n+'/head']=lambda s=s,w=w: vamp_head(s,w); J[n+'/body']=lambda s=s,w=w: vamp_body(s,w)[0]; J[n+'/trim']=lambda s=s,w=w: vamp_body(s,w)[1]
    J['vamp/arm']=lambda: limbs(DYE(),GREY(),11,False)[0]
    def pale():
        p=limbs(DYE(),GREY(),11,False)[1]; p.paint=toward((214,208,214),.72,[0])(p.paint); return p
    J['vamp/fore']=pale; J['vamp/leg']=lambda: limbs(DYE(),GREY(),11)[2]; J['vamp/shin']=lambda: limbs(DYE(),GREY(),11)[3]
    for k,f in (('head',wolf_head),('body',wolf_body),('arm',wolf_arm),('fore',wolf_fore),('leg',wolf_leg),('shin',wolf_shin)): J['werewolf/'+k]=f
    for k,f in (('head',bear_head),('body',bear_body),('foreleg',lambda: bear_leg(True)),('hindleg',lambda: bear_leg(False)),('shin',bear_shin)): J['bear/'+k]=f
    return J
FAR=dict(body=420,head=380,trim=60,arm=50,fore=90,leg=50,shin=80,foreleg=70,hindleg=70)
DCACHE=os.environ.get('DARK_CACHE','/tmp/dark_cache'); _D=jobs()
def pk(j,far): return f"{DCACHE}/{j.replace('/','__')}{'~far' if far else ''}"
def build(a):
    j,far=a
    try:
        p=_D[j](); k=j.split('/')[1]; p.step*=1.25 if far else 1; d=make(p,FAR[k] if far else p.tris,DENS.get(k,150)*(.38 if far else 1)); pickle.dump(d,open(pk(j,far),'wb')); print(j,far,len(d['f']),flush=True)
    except Exception: import traceback; print('FAILED',j,traceback.format_exc()[-700:],flush=True)
def put(out,far):
    ds={j:pickle.load(open(pk(j,far),'rb')) for j in _D}
    for j in ds:
        if j.split('/')[0].startswith('vamp') and j.split('/')[1]!='head': ds[j]={**ds[j],'im':dark_coat(ds[j]['im'])}
    at,im=pack(ds,1024 if far else 2048); H,W=im.shape[:2]; os.makedirs(out,exist_ok=True)
    Image.fromarray(im[...,:3]).save(out+'/figures_atlas.webp',quality=93,method=5); m=np.dstack([im[...,3],im[...,4],im[...,4]*0]); Image.fromarray(m).resize((W//2,H//2),Image.BOX).save(out+'/figures_mask.png',optimize=True)
    def geo(j,mir=False,scale=1.):
        d=ds[j]; v,n,f=d['v']*scale,d['n'],d['f']
        if mir: v=v*A(-1,1,1); n=n*A(-1,1,1); f=f[:,::-1]
        return v,n,(d['uv']+A(*at[j]))/A(W,H),f
    def cat(*g):
        vs,ns,us,fs,b=[],[],[],[],0
        for v,n,u,f in g: vs.append(v); ns.append(n); us.append(u); fs.append(f+b); b+=len(v)
        return np.concatenate(vs),np.concatenate(ns),np.concatenate(us),np.concatenate(fs)
    def person(name,own,limb,T,c,hc,bc=None):
        N=[]
        for node,(par,piv,pt,mir) in T.items():
            g=cat(geo(own+'/body',scale=bc or c),geo(own+'/trim',scale=bc or c)) if pt=='body' and own+'/trim' in ds else geo(own+'/'+pt,mir,hc) if pt=='head' else geo(own+'/body',scale=bc or c) if pt=='body' else geo(limb+'/'+pt,mir,c)
            N.append((node,par,A(*piv)*c,g))
        print(name,write(f'{out}/figure_{name}.gltf',N))
    for n in GOBLINS:
        T=tree(.138,.29); T['head']=(None,(0,1.19,.30),'head',0); person(n,n,'gob',T,.68,.92)
    for n,(s,w) in VAMPS.items(): person(n,n,'vamp',tree(.138,.29) if w else tree(),1.02,1.0)
    T=tree(.138,.35); T['head']=(None,(0,1.27,.24),'head',0); person('werewolf','werewolf','werewolf',T,1.24,1.22)
    w,top,L,lw=B['w'],B['top'],B['L'],B['lw']; N=[('body',None,(0,0,0),geo('bear/body')),('head','body',(0,top-.16,L+.08),geo('bear/head'))]
    for nm,sx,sz in (('leg_fl',1,1),('leg_fr',-1,1),('leg_bl',1,-1),('leg_br',-1,-1)):
        N.append((nm,'body',(sx*(w-lw-.10),BH,sz*(L-lw-.20)),geo('bear/foreleg' if sz>0 else 'bear/hindleg',sx<0))); N.append(('shin'+nm[3:],nm,(0,-.5*BH,0),geo('bear/shin',sx<0)))
    print('bear',write(f'{out}/figure_bear.gltf',N))
if __name__=='__main__':
    os.makedirs(DCACHE,exist_ok=True); want=sys.argv[2].split(',') if len(sys.argv)>2 else []
    todo=[(j,far) for j in _D for far in (False,True) if 'all' in want or any(j.startswith(x) for x in want) or not os.path.exists(pk(j,far))]
    from multiprocessing import get_context
    with get_context('fork').Pool(4) as po: po.map(build,todo,chunksize=1)
    put(sys.argv[1]+'/folk_dark',False); put(sys.argv[1]+'/folk_dark_far',True)
