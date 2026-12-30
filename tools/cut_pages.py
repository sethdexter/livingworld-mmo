from PIL import Image
import numpy as np
src='assets/v1/ui/'; out='godot/ui/'
def key(n,green):
    a=np.asarray(Image.open(src+n+'.png').convert('RGB')).astype(float); r,g,b=a[...,0],a[...,1],a[...,2]
    if green: k=np.clip((g-np.maximum(r,b)-10)/70,0,1); a[...,1]=np.minimum(g,np.maximum(r,b))
    else:
        ex=np.clip(np.minimum(r,b)-g,0,None); k=np.clip((ex-10)/70,0,1); a[...,0]-=ex; a[...,2]-=ex
    al=1-k; ys,xs=np.where(al>.5); s=np.s_[ys.min():ys.max()+1,xs.min():xs.max()+1]; return a[s],al[s]
def save(n,c,al,scale,inner=None):
    if inner: t,l,b,r=inner; al=al.copy(); al[t:-b,l:-r]=.88
    # colour is weighed by what is there, so the edge keeps no dark or coloured rim
    im=Image.fromarray(np.dstack([c,al*255]).clip(0,255).astype('uint8'),'RGBA'); im=im.resize((round(im.width*scale),round(im.height*scale)),Image.LANCZOS); im.save(out+n+'.png'); print(n,im.size)
c,al=key('page_folder',True); print(c.shape)
ys,xs=np.where(al>.5); top=np.where(al[:,300]>.5)[0].min()                      # the buckle sticks out above the edge
H,W=al.shape; band=slice(0,230); mid=slice(W//2-85,W//2+85); w=170; frm=slice(W//2-85-190,W//2-85-20)
c[band,mid]=c[band,frm]; al[band,mid]=al[band,frm]; c,al=c[top:],al[top:]
save('page_folder',c,al,.25,(95,95,95,95))
c,al=key('page_tray',False); print(c.shape); save('page_tray',c,al,.25,(75,75,75,75))
c,al=key('page_notebook',True); print(c.shape); save('page_notebook',c,al,.25,(75,110,75,75))
c,al=key('page_board',False); print(c.shape); save('page_board',c,al,.3,(150,120,130,120))
c,al=key('strap',True); print(c.shape); H,W=al.shape
for x in (30,W-190): c[H//2-75:H//2+75,x+25:x+135]=c[H//2+75:H//2+225,x+25:x+135]
save('strap',c,al,.1)
