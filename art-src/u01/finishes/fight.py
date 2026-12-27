"""Puts the three finishes on the real fight picture of the build (run 52033097809, 1080 x 2340), where the red stand-in of Kaeda stood."""
import cv2, numpy as np
from PIL import Image, ImageDraw, ImageFont
S='/tmp/claude-0/s/676701432442/scratchpad/'; U='/home/user/Gacha-RPG-T-030/art-src/units/u01/still/'; W='/tmp/gacha-T-030-worker/'; K=S+'kaeda/'
base=np.asarray(Image.open(S+'pictures-52033097809/battle-fight/tall-normal/picture.png').convert('RGB')).copy()
# erase the stand-in and her shadow: each row takes the color right of the picture's left edge, where the ground is plain
x0,x1,y0,y1=130,364,860,1096
for y in range(y0,y1):
    row=base[y,x0:x1].astype(int); plain=np.median(base[y,20:100],axis=0)
    go=np.arange(x0,x1)<338
    if y>1040: go|=(np.abs(row[:,1]-row[:,0])<14)&(row.sum(axis=1)>110)  # the end of her shadow, not the stick of the green one
    base[y,x0:x1][go]=plain
FX,FY,H=270,1066,208
sh=np.zeros(base.shape[:2],np.float32); cv2.ellipse(sh,(FX+8,FY-2),(70,15),0,0,360,1,-1); sh=cv2.GaussianBlur(sh,(0,0),6)*.42
base=(base*(1-sh[...,None])).astype(np.uint8)
def key(im):  # smooth picture: clear behind, no blue at the rim
    a=np.asarray(im.convert('RGB')).astype(np.float32); r,g,b=a[...,0],a[...,1],a[...,2]
    k=np.median(a[:40,:40].reshape(-1,3),axis=0)
    over=np.clip(b-np.maximum(r,g),0,None); al=1-np.clip(over/(k[2]-max(k[0],k[1]))*1.0,0,1)
    al=np.where(al>.93,1,np.where(al<.12,0,al)); fg=(a-k*(1-al[...,None]))/np.maximum(al[...,None],.05); fg[...,2]=np.minimum(fg[...,2],np.maximum(np.maximum(fg[...,0],fg[...,1])+25,0))
    return np.dstack([np.clip(fg,0,255),al*255]).astype(np.uint8)
def load(n):
    if n=='smooth': return key(Image.open(U+'smooth/level-0-1/generated.png'))
    f={'ours':U+'pixels/pixels.png','coarse':W+'c1/still.png'}[n]; a=np.asarray(Image.open(f).convert('RGBA')); return a.repeat(16,0).repeat(16,1)
def put(n):
    a=load(n).astype(np.float32); al=a[...,3]>127
    # soles and hair: the sword lies below the hair top in all three
    ys=np.flatnonzero(al.sum(axis=1)>3); top,sole=ys[0],ys[-1]+1
    low=np.flatnonzero(al[sole-int((sole-top)*.04):sole].any(axis=0)); mid=(low[0]+low[-1]+1)/2
    k=H/(sole-top); m=np.float32([[k,0,FX-mid*k],[0,k,FY-sole*k]])
    pre=a.copy(); pre[...,:3]*=pre[...,3:]/255
    h,w=base.shape[:2]; ss=4  # drawn four times as large, then averaged: the soft edge of one screen pixel, as on the phone
    x,y,ww,hh=100,800,400,300; mm=m.copy(); mm[:,2]-=(x,y); mm*=ss
    k2=k*ss; p=cv2.warpAffine(pre,mm,(ww*ss,hh*ss),flags=cv2.INTER_AREA if k2>=1 else cv2.INTER_LINEAR) if n!='smooth' else cv2.warpAffine(cv2.GaussianBlur(pre,(0,0),max(.01,.35/k2)),mm,(ww*ss,hh*ss),flags=cv2.INTER_LINEAR)
    if n!='smooth': p=cv2.warpAffine(pre,mm,(ww*ss,hh*ss),flags=cv2.INTER_NEAREST)
    p=cv2.resize(p,(ww,hh),interpolation=cv2.INTER_AREA); out=base.copy(); part=out[y:y+hh,x:x+ww].astype(np.float32)
    out[y:y+hh,x:x+ww]=np.clip(part*(1-p[...,3:]/255)+p[...,:3],0,255); print(n,'k',round(float(k),3),'rows',sole-top); return Image.fromarray(out)
names=[('coarse','A  Coarse, 62 pixels high'),('ours','B  Ours, 104 pixels high'),('smooth','C  Smooth, no pixels')]
pics={n:put(n) for n,_ in names}
try: font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',44)
except OSError: font=ImageFont.load_default(44)
for (n,t),f in zip(names,'abc'): pics[n].save(K+f'finish_{f}_{n}.png')
o=Image.new('RGB',(3*1080+80,2340+90),'white'); z=Image.new('RGB',(3*900+80,900+90),'white')
for i,(n,t) in enumerate(names):
    o.paste(pics[n],(i*1120,90)); ImageDraw.Draw(o).text((i*1120+20,18),t,'black',font)
    z.paste(pics[n].crop((120,820,420,1120)).resize((900,900),0),(i*940,90)); ImageDraw.Draw(z).text((i*940+20,18),t,'black',font)
o.save(K+'finishes_side_by_side.png'); z.save(K+'finishes_close.png')
