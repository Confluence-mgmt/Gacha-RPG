"""The pictures of the portal and the stage, put together from our own painted sheets (art-src/units/menu/still, records beside them).
Nothing is fetched and no picture model runs here. The gray ones take the color of a tier from the look.
    python portal.py      needs Pillow and numpy, and the sheets themselves (git lfs pull). Run twice it writes the same files."""
import os, numpy as np
from PIL import Image, ImageDraw, ImageFilter
HERE=os.path.dirname(os.path.abspath(__file__)); ROOT=os.path.abspath(os.path.join(HERE,'../../../../..'))
OUT=os.path.join(HERE,'../Resources/Looks/Plain/Pictures')
still=lambda n:Image.open(f'{ROOT}/art-src/units/menu/still/{n}/level-0-1/generated.png').convert('RGB')
def save(im,name): im.save(f'{OUT}/{name}.png',optimize=True); print(name,im.size)
def disc(size,r,soft=1.5):
    y,x=np.mgrid[:size,:size]; d=np.hypot(x-(size-1)/2,y-(size-1)/2); return np.clip((r-d)/soft+.5,0,1)
def gray(light,alpha=None):
    v=(np.clip(light,0,1)*255).round().astype('uint8'); a=v if alpha is None else (np.clip(alpha,0,1)*255).round().astype('uint8')
    return Image.fromarray(np.dstack([v if alpha is not None else np.full_like(v,255)]*3+[a]),'RGBA')

# The sign of the portal: the green is no part of it, and its spill goes from the rim.
sheet=np.asarray(still('signs_4')).astype(float)[:1010,:1010]
r,g,b=sheet[...,0],sheet[...,1],sheet[...,2]; solid=(g-np.maximum(r,b))<60
rows=np.where(solid[:,300:600].sum(1)>40)[0]; cols=np.where(solid[300:600].sum(0)>40)[0]
cy,cx=(rows[0]+rows[-1])/2,(cols[0]+cols[-1])/2; half=int(max(rows[-1]-rows[0],cols[-1]-cols[0])/2+4); S=2*half
box=(int(cx-half),int(cy-half),int(cx-half)+S,int(cy-half)+S)
sign=still('signs_4').crop(box); px=np.asarray(sign).astype(float); r,g,b=px[...,0],px[...,1],px[...,2]
key=np.clip((90-(g-np.maximum(r,b)))/50,0,1); px[...,1]=np.minimum(g,np.maximum(r,b)*.6+np.minimum(np.maximum(r,b),g)*.4)
key=np.asarray(Image.fromarray((key*255).astype('uint8')).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(.7)))/255*disc(S,half-1)
INNER=.655 # of the half: where the stone ends and the light begins
hole=disc(S,half*INNER,10)
ring=Image.fromarray(np.dstack([px,(key*(1-hole))*255]).clip(0,255).round().astype('uint8'),'RGBA').resize((760,760),Image.LANCZOS)
save(ring,'portal_ring')
inside=int(half*INNER*1.06); lit=px[half-inside:half+inside,half-inside:half+inside]
soft=disc(2*inside,inside-3,16)
light=Image.fromarray(np.dstack([lit,soft*255]).clip(0,255).round().astype('uint8'),'RGBA').resize((520,520),Image.LANCZOS); save(light,'portal_light')
# Both in one, for the page of a banner: there the glass decides how large it is, and two pictures would not shrink alike.
whole=Image.new('RGBA',(760,760)); g=light.resize((528,528),Image.LANCZOS); whole.alpha_composite(g,(116,116)); whole.alpha_composite(ring); save(whole,'portal_lit')
lum=(lit@np.array([.35,.4,.25]))/255; n=2*inside; y,x=np.mgrid[:n,:n]; d=np.hypot(x-inside,y-inside)/inside
# Its shine lies over it: only the arms are lit, and the dark between them stays dark, so that it never becomes one bright disc (R87).
shine=np.clip((lum-.16)/.62,0,1)**.8
bright=gray(np.ones_like(shine),soft*np.clip(.12+.80*shine,0,.92)).resize((520,520),Image.LANCZOS); save(bright,'portal_shine')
# The same portal lying on the ground, seen from the side, with a rim of stone: what a hero stands on.
W,H=860,250; dark=Image.new('RGBA',(W,H+46)); stone=ring.resize((W,H),Image.LANCZOS)
for i in range(46,0,-2):
    side=np.asarray(stone).astype(float); side[...,:3]*=.30+.25*(1-i/46); dark.alpha_composite(Image.fromarray(side.astype('uint8'),'RGBA'),(0,i))
inner=np.asarray(light.resize((int(W*INNER*1.05),int(H*INNER*1.05)),Image.LANCZOS)).astype(float); inner[...,:3]*=.55
dark.alpha_composite(Image.fromarray(inner.astype('uint8'),'RGBA'),((W-inner.shape[1])//2,(H-inner.shape[0])//2)); dark.alpha_composite(stone); save(dark,'portal_floor')

# What the finger pulls: the crystal of our emblem, cut along its own edges, with the fire downwards.
K=4; shard=still('emblem_shard'); mask=Image.new('L',(1024*K,1024*K)); ImageDraw.Draw(mask).polygon([(X*K,Y*K) for X,Y in((512,42),(560,160),(627,578),(512,923),(397,612),(461,160))],fill=255)
shard.putalpha(mask.resize((1024,1024),Image.LANCZOS)); save(shard.crop((392,36,632,930)).rotate(180).resize((120,447),Image.LANCZOS),'portal_key')

# Light: white with an edge that fades, so that it takes any color.
def grained(im):
    """A soft light without steps: a grain of one step of 255 breaks them (T-265)."""
    a=np.asarray(im).astype(float).copy(); g=np.random.default_rng(265); a[...,3]=np.where(a[...,3]>0,(a[...,3]+g.random(a.shape[:2])-g.random(a.shape[:2])+.5).clip(0,255),0); return Image.fromarray(a.astype('uint8'))
n=512; y,x=np.mgrid[:n,:n]; d=np.hypot(x-255.5,y-255.5)/256; a=np.arctan2(y-255.5,x-255.5)
save(grained(gray(np.clip(np.exp(-((d-.90)/.012)**2)+.55*np.exp(-((d-.90)/.035)**2)+.10*np.exp(-((.9-d).clip(0)/.10))*(d<.9),0,1)*(d<.995))),'light_ring')
m=96; yy,xx=np.mgrid[:m,:m]; dd=np.hypot(xx-47.5,yy-47.5)/48; save(gray(np.clip(np.exp(-(dd/.16)**2)+.75*np.exp(-(dd/.42)**2),0,1)*np.clip((1-dd)*4,0,1)),'rune')
rays=(np.abs(np.cos(a*6+.4))**18*.8+np.abs(np.cos(a*7.5-.7))**40*.6)*np.clip(1-d,0,1)**.8
save(grained(gray(np.clip(np.exp(-(d/.20)**2)*1.2+rays+.35*np.exp(-(d/.45)**2),0,1)*np.clip((1-d)*5,0,1))),'burst')
# The air tears open to both sides of the portal: only for an Ascended one, so it has a shape of its own and not only a color.
W,H=1080,560; dice=np.random.default_rng(136); tear=Image.new('L',(W*2,H*2)); draw=ImageDraw.Draw(tear)
N=34; xs=np.linspace(0,W*2,N); mid=H+dice.uniform(-66,66,N); wide=34*np.sin(np.linspace(0.25,np.pi-.25,N))+4
draw.polygon([(X,m-w-q) for X,m,w,q in zip(xs,mid,wide,dice.uniform(0,16,N))]+[(X,m+w+q) for X,m,w,q in list(zip(xs,mid,wide,dice.uniform(0,16,N)))[::-1]],fill=255)
def branch(X,Y,ang,long,thick):
    p=[(X,Y)]
    for _ in range(7): ang+=dice.uniform(-.7,.7); X+=np.cos(ang)*long/7; Y+=np.sin(ang)*long/7; p.append((X,Y))
    for i in range(7): draw.line([p[i],p[i+1]],fill=255,width=max(2,int(thick*(1-i/7.5))))
for i in range(2,N-2,3): branch(xs[i],mid[i],(-1 if i%2 else 1)*(np.pi/2+dice.uniform(-.8,.8)),dice.uniform(200,470),13)
tear=tear.resize((W,H),Image.LANCZOS); core=np.asarray(tear)/255.
glow=sum(np.asarray(tear.filter(ImageFilter.GaussianBlur(s)))/255.*k for s,k in((6,.5),(24,.8)))
save(gray(np.clip(core+glow,0,1)*np.clip(np.minimum(np.arange(H),H-1-np.arange(H))/40,0,1)[:,None]),'tear')

# The stage of a banner: the dusk over the islands. Alone for the page, which hangs the portal into it in its own shape on every glass, and with the portal at the side for the list.
sky=still('field_a_far2')
def stage(name,size,at,big,crop):
    im=sky.crop(crop).resize(size,Image.LANCZOS).convert('RGBA'); shade=Image.new('RGBA',size,(18,8,44,96)); im.alpha_composite(shade)
    if not big: save(im.convert('RGB'),name); return
    halo=np.asarray(gray(np.exp(-(np.hypot(x-255.5,y-255.5)/256/.55)**2)*.75*np.clip((1-d)*3,0,1)).resize((int(big*1.9),)*2,Image.LANCZOS)).astype(float); halo[...,:3]*=np.array([.62,.40,1.])
    paste=lambda p:im.alpha_composite(p,(max(0,int(at[0]-p.width/2)),max(0,int(at[1]-p.height/2))),(max(0,int(p.width/2-at[0])),max(0,int(p.height/2-at[1]))))
    paste(Image.fromarray(halo.astype('uint8'),'RGBA')); paste(light.resize((int(big*INNER*1.06),)*2,Image.LANCZOS)); paste(ring.resize((big,big),Image.LANCZOS))
    save(im.convert('RGB'),name)
stage('stage_poster',(1080,738),None,0,(0,900,1776,2113))
stage('stage_gate',(1080,738),(850,369),420,(0,900,1776,2113))
# The end of a poster: nothing at its first row, dark enough for words from two fifths on, and all of it at its last. White: the look gives it the color of the page.
t=np.linspace(0,1,240); soft_=lambda a,b:np.clip((t-a)/(b-a),0,1)**2*(3-2*np.clip((t-a)/(b-a),0,1))
save(gray(np.ones((240,48)),np.repeat((.8*soft_(0,.45)+.2*soft_(.4,1))[:,None],48,1)),'stage_fade')
field=Image.open(f'{ROOT}/client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/place_field.png').convert('RGB')
save(field.crop((0,420,1080,1158)),'stage_floor')
