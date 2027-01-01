# Paints the whole look of Home, Battle and all other screens out of the pictures in art-src/units/menu.
#   LOOK_WORK=<folder> [LOOK_OUT=<folder>] python3 look.py [sheet.png]     sheet.png: only the ten portraits on three shapes of cards
# LOOK_WORK holds what cut.py made: hero_<unit>.png, the heroes without ground, and t030/u01.png, t030/u07.png, the battle figures of T-030.
# Needs numpy, scipy, opencv, pillow. No model is asked here: the paid pictures and their papers lie in art-src/units/menu.
import os
# Proposal A: black iron and gold round deep glowing enamel, cut corners, light of a forge at dusk.
import sys,io,subprocess,os;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from kit import *;import json,math
T=os.environ['LOOK_WORK'].rstrip('/')+'/';ROOT=os.path.abspath(os.path.dirname(os.path.abspath(__file__))+'/../../../../..')
OUT=os.environ.get('LOOK_OUT') or ROOT+'/client/Assets/Art/UiKit/Resources/Looks/Plain'
# the look of T-040, gray and drawn by code: its tokens and small signs are what this one starts from
def before(f): return subprocess.run(['git','lfs','smudge'],cwd=ROOT,input=subprocess.check_output(['git','show','6583951:client/Assets/Art/UiKit/Resources/Looks/Plain/'+f],cwd=ROOT),stdout=subprocess.PIPE,check=True).stdout
P=OUT+'/Pictures/';PAINTED=set()
def save(n,i): i.save(P+n+'.png');PAINTED.add(n)
# Every run starts from the pictures of T-040, never from what an earlier run has left: so a second run gives the same as the first.
FIRST='client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/'
FROM=[f[len(FIRST):] for f in subprocess.check_output(['git','ls-tree','-r','--name-only','6583951',FIRST],cwd=ROOT,text=True).split() if f.endswith('.png')]
if len(sys.argv)<2:
    for f in FROM: open(P+f,'wb').write(before('Pictures/'+f))
GOLD=[(0,'#FFF6C4'),(.18,'#FFD766'),(.45,'#D9942B'),(.6,'#8E4F16'),(.8,'#E3A33A'),(1,'#FFE79A')]
IRON=[(0,'#4A4260'),(.3,'#241C38'),(1,'#120C20')];INK='#0A0512'
ENAMEL=dict(button=('#5B6BFF','#2B2FA8','#12134F'),danger=('#FF5A4A','#B01530','#4A0420'),physical=('#FF6A45','#B3202A','#4C0720'),heal=('#2FE0A0','#07795F','#033A3C'),support=('#FFC247','#C4620F','#571C0C'),
 magic=('#B77BFF','#6223C0','#260A5C'),defense=('#4FB6FF','#1658C4','#0B1E63'),chosen=('#FFE58A','#E08A1C','#7A3208'),off=('#6E6A80','#454155','#282436'),tab=('#5A4BC8','#33227E','#170C42'),panel=('#4A3C96','#2B1D62','#170C3C'),
 raised=('#5746AE','#33237A','#1B0F48'),title=('#8A55E8','#4C1F9C','#220A55'),bar=('#3E3088','#24165A','#110730'),waiting=('#3A3450','#221C36','#120D20'),main=('#FFB04A','#F0541C','#8A1408'),edge=('#4A3C96','#2B1D62','#170C3C'),ready=('#FFD75A','#C4530F','#4C1008'))
def enamel(w,h,k,s=1):
    a,b,c=ENAMEL[k];o=grad(w,h,[(0,b),(.55,c),(.75,c),(1,b)]);o.alpha_composite(light(w,h,.5,1.0,.95,.95,a,1));o.alpha_composite(light(w,h,.5,-.1,1.1,.6,a,.8));o.alpha_composite(light(w,h,.5,.02,.8,.3,'#FFFFFF',.28))
    return o
corner=None
def corners():
    global corner
    f=trim(key(raw('frame_a_heavy')));q=int(f.height*.31);corner=f.crop((0,0,q,q));return f
FR=corners()
def frame(w,h,s=1,c=14,body=None,gem=26,thick=1.0,rim=GOLD,iron=IRON,gloss=True,flat=False,down=False,orn=True):
    """ s: 2 for a picture in double size. body: a picture as large as the plate """
    W,H=w*s,h*s;t=s*thick;o=Image.new('RGBA',(W,H));poly=lambda i:cutc(W,H,i,max(1,c*s-i*.59))
    lay(o,grad(W,H,[(0,INK),(1,INK)]),mask(W,H,poly(0)))
    g=rim[::-1] if down else rim
    lay(o,grad(W,H,g),mask(W,H,poly(1.6*t)));lay(o,grad(W,H,iron),mask(W,H,poly(4.2*t)));lay(o,grad(W,H,g[::-1]),mask(W,H,poly(7.6*t)));lay(o,grad(W,H,[(0,INK),(1,INK)]),mask(W,H,poly(9.4*t)))
    if body is not None:
        i=10.4*t;m=mask(W,H,poly(i));lay(o,body,m)
        # the shadow that the frame throws on what lies in it
        sh=ImageChops.subtract(m,mask(W,H,[(x,y+(5 if not down else 9)*t) for x,y in poly(i+3*t)],blur=4*t));d=Image.new('RGBA',(W,H),(8,2,20,255));lay(o,d,sh.point(lambda v:int(v*(.7 if not down else .95))))
        if gloss and not down:
            gl=Image.new('RGBA',(W,H),(255,255,255,255));e=ImageChops.subtract(mask(W,H,poly(i+1*t)),mask(W,H,[(x,y+1.6*t) for x,y in poly(i+1*t)]));lay(o,gl,e.point(lambda v:int(v*.65)))
    if orn and gem:
        z=round(gem*s);k=premul(corner,(z,z))
        if flat: k=shade(k,.55)
        for a,x,y in ((k,0,0),(k.transpose(0),W-z,0),(k.transpose(1),0,H-z),(k.transpose(0).transpose(1),W-z,H-z)): o.alpha_composite(a,(x,y))
    return o
# ---- plates that stretch. One for each color, so that gold stays gold
SL={}
def nine(name,w,h,sl,**k): save(name,frame(w,h,**k));SL[name]=sl
GRAY=lambda w,h:grad(w,h,[(0,'#E4E0F0'),(.45,'#A8A2BC'),(.6,'#8C86A2'),(1,'#C4BED6')])
SILVER=[(0,'#FFFFFF'),(.3,'#D8D4E4'),(.6,'#8A849C'),(1,'#E4E0F0')]
for k in ('button','danger','physical','heal','support','chosen'): nine('button-'+k,96,96,34,body=enamel(96,96,k))
nine('button',96,96,20,body=GRAY(96,96),gem=0,rim=SILVER);nine('button_down',96,96,20,body=shade(GRAY(96,96),.6),gem=0,rim=SILVER,down=True);nine('button_flat',96,96,20,body=GRAY(96,96),gem=0,rim=[(0,'#8A849C'),(1,'#8A849C')],gloss=False)
nine('main-main',96,96,36,body=enamel(96,96,'main'),gem=32,thick=1.15);nine('main',96,96,20,body=GRAY(96,96),gem=0,rim=SILVER);nine('main_down',96,96,20,body=shade(GRAY(96,96),.6),gem=0,rim=SILVER,down=True);nine('main_flat',96,96,20,body=GRAY(96,96),gem=0,rim=[(0,'#8A849C'),(1,'#8A849C')],gloss=False)
IRONRIM=[(0,'#C9C2E8'),(.3,'#6F6796'),(.6,'#2F2850'),(1,'#8E86B8')]
nine('panel',96,96,30,body=enamel(96,96,'panel'));nine('popup',128,128,40,body=enamel(128,128,'raised'),gem=38,thick=1.3,c=18)
nine('row',96,96,28,body=enamel(96,96,'panel'),gem=0,rim=IRONRIM,c=16);nine('tab',96,96,26,body=enamel(96,96,'tab'),gem=0,rim=IRONRIM,c=10);nine('tab_on',96,96,28,body=enamel(96,96,'chosen'),c=10)
EL=dict(fire='#FF4A2E',water='#38A0FF',earth='#38D06A',light='#FFD24A',dark='#A855FF')
def tone(c,lite=.55): h=hexc(c);f=lambda k:'#%02X%02X%02X'%tuple(int(min(255,v)) for v in k);return [(0,f(h+(255-h)*lite)),(.3,f(h)),(.62,f(h*.35)),(1,f(h+(255-h)*.25))]
for n,c in EL.items(): nine('card-element_'+n,96,96,26,body=enamel(96,96,'waiting'),gem=0,rim=tone(c),thick=1.1)
nine('card',96,96,26,body=enamel(96,96,'waiting'),gem=0,rim=IRONRIM);nine('card-waiting',96,96,26,body=enamel(96,96,'waiting'),gem=0,rim=[(0,'#7E769C'),(.4,'#3A3352'),(1,'#5A527A')],c=18,gloss=False)

W1=[(0,'#FFFFFF'),(.5,'#F4F0FF'),(1,'#FFFFFF')]
def ready():
    w,h=516,536;o=frame(258,268,2,14,Image.new('RGBA',(w,h),(0,0,0,0)),0,1.25,rim=[(0,'#FFFFFF'),(.5,'#F4F0FF'),(1,'#FFFFFF')],iron=[(0,'#FFFFFF'),(1,'#D8D0F0')],gloss=False)
    b=Image.new('RGBA',(w,h));lay(b,enamel(w,h,'waiting'),mask(w,h,cutc(w,h,20,26)))
    # CardPanel lays this same picture over the face as the flare: open where the face is, solid below it
    n=np.asarray(b).copy();yy=np.arange(h)[:,None];n[...,3]=(n[...,3]*np.clip((yy-296)/24,0,1)).astype('u1');b=Image.fromarray(n);b.alpha_composite(o)
    n=np.asarray(b).copy();hole=np.asarray(mask(w,h,cutc(w,h,22,26)))/255.*np.clip((320-yy)/24,0,1);n[...,3]=(n[...,3]*(1-hole)).astype('u1');b=Image.fromarray(n)
    f=np.asarray(raw('aura_fire').resize((900,1200),Image.LANCZOS)).astype('f4').max(-1)
    strip=lambda x,y,ww,hh:f[y:y+hh,x:x+ww]
    g=np.zeros((h,w),'f4');a=np.linspace(0,1,70)
    side=np.asarray(raw('aura_fire').convert('L').crop((60,560,330,1180)).resize((104,h),Image.LANCZOS)).astype('f4')*1.6
    fall=np.clip(1-np.linspace(0,1,104),0,1);g[:,:104]=side*fall;g[:,-104:]=np.maximum(g[:,-104:],side[:, ::-1][::1]*fall[::-1])
    low=np.linspace(0,1,130)[:,None]**1.2;g[-150:-20]=np.maximum(g[-150:-20],low*150)
    g[:20]=0;g*=np.asarray(mask(w,h,cutc(w,h,18,26)))/255.;fl=np.dstack([np.full((h,w,3),255,'f4'),np.clip(g,0,235)]).astype('u1');b.alpha_composite(Image.fromarray(fl));return b
save('card_ready',ready());SL['card_ready']=0
for k in ('physical','magic','defense','heal','support'): nine('item-'+k,96,96,28,body=enamel(96,96,k),c=18,gem=0)
nine('item',96,96,28,body=enamel(96,96,'button'),c=18,gem=0)
# back: an arrow of metal
def arrow(i): return [(50+i*.5,i),(156-i,i),(156-i,110-i),(50+i*.5,110-i),(i*1.45,55)]
def sunk():
    o=Image.new('RGBA',(96,96));m=mask(96,96,cutc(96,96,1,12));a=np.zeros((96,96,4),'u1');a[...,:3]=255;a[...,3]=np.clip(150-np.linspace(0,1,96)[:,None]*260,95,255);lay(o,Image.fromarray(a),m);return o
save('edge_down',sunk());SL['edge_down']=24
def shaped(w,h,poly,body,s=1,rim=GOLD,down=False,t=1.0):
    W,H=w*s,h*s;o=Image.new('RGBA',(W,H));q=lambda i:[(x*s,y*s) for x,y in poly(i)]
    for i,g in ((0,[(0,INK),(1,INK)]),(1.6*t,rim[::-1] if down else rim),(4.2*t,IRON),(7.4*t,rim if down else rim[::-1]),(9*t,[(0,INK),(1,INK)])): lay(o,grad(W,H,g),mask(W,H,q(i)))
    m=mask(W,H,q(10*t));lay(o,body.resize((W,H)),m);lay(o,Image.new('RGBA',(W,H),(8,2,20,255)),ImageChops.subtract(m,mask(W,H,[(x,y+5*t*s) for x,y in q(12*t)],blur=4*s)).point(lambda v:int(v*.7)));return o
for n,k,d in (('back','button',0),('back_down','button',1),('back_flat','off',0)): save(n,shaped(156,110,arrow,shade(enamel(156,110,k),.65 if d else 1),down=bool(d)))
tt=lambda i:[(i,i),(160-i*1.6,i),(118-i*.4,84-i),(i,84-i)]
save('title',shaped(160,84,tt,enamel(160,84,'title')));save('title_down',shaped(160,84,tt,shade(enamel(160,84,'title'),.6),down=True))
pt=lambda i:[(22+i*.5,i),(98-i*.5,i),(120-i*1.4,26),(98-i*.5,52-i),(22+i*.5,52-i),(i*1.4,26)]
PALE=grad(120,52,[(0,'#FFFFFF'),(.3,'#D8D4E4'),(.5,'#A8A0BC'),(1,'#E8E4F2')])
save('band_points',shaped(120,52,pt,PALE,t=.62,rim=[(0,'#FFFFFF'),(.5,'#C8C0D8'),(1,'#FFFFFF')]));SL['band_points']=(34,0)
SL.update({'back':(52,0),'back_down':(52,0),'back_flat':(52,0),'title':(60,0),'title_down':(60,0)})
pl=grad(72,72,[(0,'#0A0518'),(.5,'#150C30'),(1,'#2A1D5C')]);o=Image.new('RGBA',(72,72))
for i,g in ((0,[(0,INK),(1,INK)]),(2,GOLD),(4.6,[(0,INK),(1,INK)])): lay(o,grad(72,72,g),mask(72,72,cutc(72,72,i,20-i*.6)))
lay(o,pl,mask(72,72,cutc(72,72,6,17)));save('pill-well',o);SL['pill-well']=(24,24)
def pill(n,body,rim):
    o=Image.new('RGBA',(72,72))
    for i,g in ((0,[(0,INK),(1,INK)]),(2,rim),(4.6,[(0,INK),(1,INK)])): lay(o,grad(72,72,g),mask(72,72,cutc(72,72,i,20-i*.6)))
    lay(o,body,mask(72,72,cutc(72,72,6,17)));save(n,o);SL[n]=(24,24)
pill('pill',GRAY(72,72),SILVER);pill('pill_down',shade(GRAY(72,72),.7),SILVER)
pill('pill-title',enamel(72,72,'title'),GOLD);pill('pill-chosen',enamel(72,72,'chosen'),GOLD)
o=Image.new('RGBA',(40,28))
for i,g in ((0,[(0,INK),(1,INK)]),(1.4,GOLD),(3.4,[(0,'#05020C'),(1,'#1E1440')])): lay(o,grad(40,28,g),mask(40,28,cutc(40,28,i,8-i*.6)))
save('bar',o);SL['bar']=(12,0)
o=Image.new('RGBA',(24,20));lay(o,grad(24,20,[(0,'#FFFFFF'),(.16,'#FFFFFF'),(.42,'#D2D2D2'),(.5,'#8E8E8E'),(.8,'#B4B4B4'),(1,'#E8E8E8')]),mask(24,20,cutc(24,20,0,4)));save('bar_fill',o)
for i,on in ((0,0),(1,1)):
    o=Image.new('RGBA',(64,64));c=lambda r:[(32+r*math.cos(a*math.pi/20),32+r*math.sin(a*math.pi/20)) for a in range(40)]
    for r,g in ((32,[(0,INK),(1,INK)]),(29,GOLD),(22,[(0,INK),(1,INK)])): lay(o,grad(64,64,g),mask(64,64,c(r)))
    lay(o,grad(64,64,[(0,'#2A1D50'),(1,'#0A0518')] if not on else [(0,'#FFFFFF'),(.4,'#FFE8B0'),(.7,'#D86A2C'),(1,'#FFE8B0')]),mask(64,64,c(20)));
    if on: lay(o,Image.new('RGBA',(64,64),(255,255,255,235)),mask(64,64,[(25+6*math.cos(a/3),23+4*math.sin(a/3)) for a in range(19)]))
    save('orb_on' if on else 'orb',o)
o=Image.new('RGBA',(64,64));c=lambda r:[(32+r*math.cos(a*math.pi/20),32+r*math.sin(a*math.pi/20)) for a in range(40)]
for r,g in ((32,[(0,INK),(1,INK)]),(29,[(0,'#FFFFFF'),(1,'#FFFFFF')]),(24.5,[(0,INK),(1,INK)]),(23.5,[(0,'#FFFFFF'),(.4,'#D8D0D8'),(1,'#8A8490')])): lay(o,grad(64,64,g),mask(64,64,c(r)))
save('mark',o)
r=Image.new('RGBA',(64,44))
for i,g in ((0,[(0,INK),(1,INK)]),(2,[(0,'#FFFFFF'),(1,'#FFFFFF')]),(4.6,[(0,'#FFFFFF'),(.5,'#C4BECC'),(1,'#908A9C')])): lay(r,grad(64,44,g),mask(64,44,cutc(64,44,i,12-i*.6)))
save('ribbon',r);SL['ribbon']=(16,16)
o=Image.new('RGBA',(112,112));
for i,g in ((1,[(0,INK),(1,INK)]),(3,[(0,'#FFFDE0'),(.5,'#FFD24A'),(1,'#FFF3B0')])): lay(o,grad(112,112,g),mask(112,112,cutc(112,112,i,20-i*.6)))
a=np.asarray(o).copy();a[...,3]=np.minimum(a[...,3],255-np.asarray(mask(112,112,cutc(112,112,9.5,14))));save('edge_chosen',Image.fromarray(a))
b=np.zeros((52,192,4),'u1');b[...,:3]=255;xx=np.linspace(0,1,192);b[...,3]=(238*np.clip(np.minimum(xx,1-xx)*6,0,1))[None]*np.clip(np.minimum(np.linspace(0,1,52),1-np.linspace(0,1,52))*9+.12,0,1)[:,None];save('band',Image.fromarray(b));SL['band']=(40,0)
# ---- signs
S1=parts(key(raw('signs_1')));S2=parts(key(raw('signs_2')));S3=parts(key(raw('signs_3')));G=parts(white(raw('gems')));S4=parts(key(raw('signs_4')))
print(len(S1),len(S2),len(S3),len(G))
N1=dict(zip('house helmet swords chest bell book gift scroll bag'.split(),S1));N2=dict(zip('belltwo crystal star board ticket lock tick bolt bang'.split(),S2));N3=dict(zip('blade staff bow shield potion tome lantern horn ring boots heart armour'.split(),S3));A={**N1,**N2,**N3,**dict(zip('portal house coin helmet'.split(),S4))}
for n,s in dict(home='house',units='helmet',equip='swords',shop='chest',summon='portal',book='book',gift='gift',news='scroll',chest='chest',gold='coin',crystal='crystal',star='star',mission='board',lock='lock',tick='tick',energy='bolt',new='bang',blade='blade',staff='staff',bow='bow',shield='shield',potion='potion',lantern='lantern',horn='horn',ring_item='ring',boots='boots',heart='heart').items(): save('icon_'+n,fit(A[s],192,192,.98))
for n,g in zip(EL,(G[0],G[1],G[2],G[3],G[4])): save('element_'+n,fit(g,192,192,.99))
yy,xx=np.mgrid[0:512,0:512];q=np.hypot(xx-255.5,yy-255.5);k=np.clip((q-190)/60,0,1);v=np.interp(k,[0,.08,.12,.3,.6,.86,.9,1],[20,20,150,255,215,130,20,20]);al=np.clip(q-189,0,1)*np.clip(251-q,0,1);save('ring',Image.fromarray(np.dstack([v,v,v,al*255]).astype('u1')).resize((256,256),Image.LANCZOS))
em=trim(key(raw('emblem_shard')));o=light(464,440,.5,.52,.36,.36,'#7A4CFF',.75);e=fit(em,464,440,.97);shadow(o,e,0,0,9,.9,6);save('icon_arena-skill',o);SL['icon_arena-skill']=0;save('icon_arena',fit(A['swords'],192,192,.98))
def tile(n,k,round_=False):
    o=Image.new('RGBA',(144,144));w=144;q=(lambda i:[(72+(72-i)*math.cos(a*math.pi/30),72+(72-i)*math.sin(a*math.pi/30)) for a in range(60)]) if round_ else (lambda i:cutc(w,w,i,24-i*.6))
    for i,g in ((0,[(0,INK),(1,INK)]),(5,GOLD),(13,[(0,INK),(1,INK)])): lay(o,grad(w,w,g),mask(w,w,q(i)))
    lay(o,enamel(w,w,k),mask(w,w,q(17)));
    g=Image.open(io.BytesIO(before('Pictures/icon_%s.png'%n))).convert('RGBA');z=104 if not round_ else 96
    o.alpha_composite(premul(g,(z,z)),(72-z//2,72-z//2));save('icon_'+n,o)
for n,k in dict(up='support',down='button',burn='danger',guard='defense',heal='heal',stun='magic').items(): tile(n,k)
for n in ('target_foe','target_self','target_all'): tile(n,'waiting' if 0 else 'title',True)
# ---- painted buttons in double size
def scene(n,w,h,cx,cy,z,dark,up=1.5):
    i=shade(cover(no_bell(raw('scene_town')) if n=='town' else raw('scene_'+n),w,h,cx,cy,z).convert('RGBA'),up);i.alpha_composite(light(w,h,.5,.5,.55,.42,'#0A0418',dark));return i
def grad2(w,h): y=np.linspace(0,1,h)[:,None];a=np.zeros((h,w,4),'u1');a[...,:3]=(10,3,26);a[...,3]=(210*np.clip((y-.45)/.55,0,1)**1.3);return Image.fromarray(a)
def big(name,sc,w,h,cx,cy,z,dark,up):
    m=5;b=scene(sc,(w-2*m)*2,(h-2*m)*2,cx,cy,z,dark,up);f=frame(w-2*m,h-2*m,2,18,b,38,1.25);o=Image.new('RGBA',(w*2,h*2));o.alpha_composite(f,(2*m,2*m));save(name,o);SL[name]=0
big('button-check','missions',290,126,.5,.35,1.0,.05,2.2);big('button-arena','arena',353,160,.5,.0,1.12,.30,1.9);big('button-boots','exploring',360,160,.9,.12,1.25,.30,1.75);big('button-home','town',353,162,.5,.12,1.18,.30,1.9);big('button-friend','join',360,162,.5,.25,1.15,.40,1.25)
sky=raw('home_heroes')
RD=trim(key(raw('frame_a_round')))
def disc(name,inside,size,inner,scale=1.0,halo=None,down=True):
    w=size*2;o=Image.new('RGBA',(w,w));r=w*scale*inner/2
    if halo: o.alpha_composite(light(w,w,.5,.5,.5,.5,halo,1));o.alpha_composite(light(w,w,.5,.5,.5,.5,'#FFE9A0',.9))
    m=mask(w,w,[(w/2+r*math.cos(a*math.pi/60),w/2+r*math.sin(a*math.pi/60)) for a in range(120)]);lay(o,inside.resize((w,w)),m)
    y,x=np.mgrid[0:w,0:w];d=np.hypot(x-w/2,y-w/2+w*.012)/r;s=np.zeros((w,w,4),'u1');s[...,:3]=(8,2,20);s[...,3]=(np.clip((d-.78)/.22,0,1)**1.5*190*(d<1.04));lay(o,Image.fromarray(s),m)
    z=round(w*scale);t=Image.new('RGBA',(w,w));t.alpha_composite(premul(RD,(z,z)),((w-z)//2,(w-z)//2));t=shade(t,1.22);o.alpha_composite(t);save(name,o);SL[name]=0
    if down: save(name+'_down',shade(o,.62));SL[name+'_down']=0
# the ring of the big one is made thinner: the painted ring, pushed outwards
def thin(im,keep):
    a=np.asarray(im.convert('RGBa'));n=a.shape[0];y,x=np.mgrid[0:n,0:n].astype('f4');dx,dy=x-n/2+.5,y-n/2+.5;r=np.hypot(dx,dy)/(n/2);r0=.0;src=np.where(r>keep,1-(1-r)*((1-.555)/(1-keep)),r*.555/keep);k=src/np.maximum(r,1e-6)
    return Image.fromarray(cv2.remap(a,n/2-.5+dx*k,n/2-.5+dy*k,cv2.INTER_AREA),'RGBa').convert('RGBA')
FULL=RD
RD=thin(premul(FULL,(1000,1000)),.68)
q=shade(cover(raw('scene_quests'),692,692,.5,.42,1.30).convert('RGBA'),1.12);q.alpha_composite(light(692,692,.5,.67,.42,.17,'#0A0418',.75))
disc('disc-map',q,346,.70,.90,'#FF8A1E')
for k in ('button','support','heal','main'):
    e=enamel(400,400,k);e.alpha_composite(light(400,400,.5,.45,.45,.45,ENAMEL[k][0],1));t=shade(cover(sky.crop((300,60,1236,700)),400,400).convert('RGBA'),1.9);t.putalpha(95);e.alpha_composite(t);yy,xx=np.mgrid[0:400,0:400];an=np.arctan2(yy-180,xx-200);ra=np.zeros((400,400,4),'u1');ra[...,:3]=255;ra[...,3]=(np.cos(an*14)>.25)*np.clip(1-np.hypot(xx-200,yy-180)/170,0,1)*95;e.alpha_composite(Image.fromarray(ra));e.alpha_composite(light(400,400,.5,.45,.3,.3,'#FFFFFF',.55));disc('disc-'+k,e,200,.68)
RD=Image.fromarray(np.dstack([np.repeat((np.asarray(RD)[...,:3].mean(-1,keepdims=True)*1.35).clip(0,255),3,-1),np.asarray(RD)[...,3:]]).astype('u1'))
disc('disc',GRAY(400,400),180,.68);disc('disc_flat',shade(GRAY(400,400),.8),180,.68,down=False)
# arch of the raid: horns of metal over the big button
def archp(i):
    o=[];
    for t in np.linspace(0,1,40):
        a=math.pi*(1-t);o.append((223+(217-i*1.05)*math.cos(a),149-i-(146-1.9*i)*math.sin(a)**.62))
    return o
b=cover(raw('scene_raid'),892,300,.95,.22,1.12).convert('RGBA');b=shade(b,1.7);b.alpha_composite(light(892,300,.44,.55,.34,.42,'#0A0208',.6))
def arch(n,b,**k): save(n,shaped(446,150,archp,b,2,**k));SL[n]=0
arch('arch',GRAY(892,300),t=1.6,rim=SILVER);arch('arch_down',shade(GRAY(892,300),.6),down=True,t=1.6,rim=SILVER);arch('arch_flat',shade(GRAY(892,300),.8),t=1.6,rim=SILVER);arch('arch-danger',b,t=1.6);arch('arch-danger_down',shade(b,.6),down=True,t=1.6)
# tabs: a painted tile each
def tab(name,sign,col,on=False,z=.88):
    w,h=176*2,184*2;e=enamel(w,h,col);t=cover(sky.crop((300,100,1236,1000)),w,h).convert('RGBA');t.putalpha(70);e.alpha_composite(t);e.alpha_composite(light(w,h,.5,.42,.55,.5,ENAMEL[col][0],.95))
    if on:
        y,x=np.mgrid[0:h,0:w];an=np.arctan2(y-h*.42,x-w*.5);ray=(np.cos(an*16)>.1)*np.clip(1-np.hypot(x-w*.5,y-h*.42)/(w*.7),0,1);a=np.zeros((h,w,4),'u1');a[...,:3]=(255,246,200);a[...,3]=ray*150;e.alpha_composite(Image.fromarray(a))
    o=frame(176,184,2,14,e,30,1.25);s=fit(A[sign],round(w*z),round(h*z*.86));shadow(o,s,(w-s.width)/2,14,9,.95,8)
    m=mask(w,h,cutc(w,h,21,20));g=grad2(w,h);lay(o,g,m)
    save(name,o);SL[name]=0
for n,s,c in (('home','house','heal'),('units','helmet','physical'),('equip','swords','defense'),('shop','chest','support'),('summon','portal','magic'),('book','book','heal')): tab('tab-'+n,s,c)
tab('tab_on-target_all','house','chosen',True);tab('tab_on-home','house','chosen',True)
for n,q in (('units','helmet'),('equip','swords'),('shop','chest'),('summon','portal'),('book','book')): tab('tab_on-'+n,q,'chosen',True)
# ---- the bars
def bartop(name,E,lines):
    W,H=2160,730;o=enamel(W,H,'bar');t=cover(sky.crop((0,0,1536,620)),W,H).convert('RGBA');t=shade(t,1.5);t.putalpha(120);o.alpha_composite(t)
    o.alpha_composite(light(W,H,.5,.72,.32,.5,'#FF8A3A',.55));a=np.zeros((H,W,4),'u1');a[...,:3]=(10,4,30);a[...,3]=np.clip(1-np.linspace(0,1,H)[:,None]*2.4,0,1)*200;o.alpha_composite(Image.fromarray(a))
    out=Image.new('RGBA',(W,H))
    low=lambda i:[(-9,-9),(W+9,-9),(W+9,E-i),(1400+i*.4,E-i),(1310+i*.2,730-i),(850-i*.2,730-i),(760-i*.4,E-i),(-9,E-i)]
    for i,g in ((0,[(0,INK),(1,INK)]),(4,[(0,'#FFE79A'),(.93,'#FFE79A'),(.955,'#D9942B'),(1,'#8E4F16')]),(12,IRON),(22,[(0,'#FFE79A'),(.95,'#8E4F16'),(1,'#FFD766')]),(28,[(0,INK),(1,INK)])): lay(out,grad(W,H,g),mask(W,H,low(i),2))
    lay(out,o,mask(W,H,low(31),2));d=ImageDraw.Draw(out)
    for x0,x1 in ((0,850),(1300,W)) if lines else ():
        for y,c in ((484,INK),(486,'#8E4F16'),(488,'#FFD766'),(490,'#D9942B'),(492,INK)): d.line([(x0,y),(x1,y)],fill=c,width=2)
    save(name,out);SL[name]=0
bartop('bar_top',690,True);bartop('bar_top-panel',720,False) # the second one for the Shop, whose two lines of text lie lower
w,h=1080,592;o=grad(w,h,[(0,'#2C1F6E'),(.35,'#1B1048'),(1,'#120930')]);o.alpha_composite(light(w,h,.5,0,.7,.55,'#6A4CE0',.7));o.alpha_composite(light(w,h,.5,1.05,.6,.35,'#7A3CC8',.45))
t=shade(cover(sky.crop((0,0,1536,560)),w,h).convert('RGBA'),1.4);t.putalpha(70);o.alpha_composite(t)
p=Image.new('RGBA',(w*2,h*2));d=ImageDraw.Draw(p)
for x in range(-h*2,w*2+h*2,96):
    for a,b in ((x,x+h*2),(x+h*2,x)): d.line([(a+3,0),(b+3,h*2)],fill=(6,2,20,90),width=4);d.line([(a,0),(b,h*2)],fill=(190,150,255,30),width=3)
o.alpha_composite(p.resize((w,h),Image.LANCZOS));d=ImageDraw.Draw(o)
def trimline(y0,up=False):
    L=[INK,INK]+['#FFF6C4','#FFD766','#FFD766','#D9942B','#8E4F16']+['#4A4260','#3A3252','#2A2240','#241C38','#1C142E','#120C20']+['#8E4F16','#FFD766',INK,INK]
    for k,c in enumerate(L[::-1] if up else L): d.line([(0,y0+k),(w,y0+k)],fill=c)
trimline(0);trimline(h-17,True)
a=np.zeros((h,w,4),'u1');a[17:50,:,:3]=(6,2,16);a[17:50,:,3]=np.linspace(200,0,33)[:,None];o.alpha_composite(Image.fromarray(a));save('bar_bottom',o);SL['bar_bottom']=20
# ---- pictures
g=raw('home_heroes');W,H=g.size;save('place-banner',shade(g.crop((round(W*.30),round(H*.43),round(W*.73),round(H*.68))).convert('RGBA'),1.1).convert('RGB').resize((1040,round(1040*.25*H/(.43*W))),Image.LANCZOS));SL['place-banner']=0
# the map of the world: a torn off island for each of the chapters 1 to 3, with its empty place, where the emblem stands, at the same point of each picture
def pink(im): # the flat ground of these three is pink, because a wood is green. Violet rock is nearly as pink, so it begins late
    a=np.asarray(im).astype('f4');b=np.median(np.concatenate([a[:12].reshape(-1,3),a[-12:].reshape(-1,3)]),0);g=np.minimum(a[...,0],a[...,2])-a[...,1];k=np.clip((g/(min(b[0],b[2])-b[1])-.42)/.42,0,1);k*=a[...,0]>a[...,2]*.8;al=1-k
    c=np.clip((a-b*(1-al[...,None]))/np.maximum(al[...,None],.25),0,255);near=cv2.GaussianBlur((al<.5).astype('f4'),(0,0),2.5)>.02;m=c[...,1]+np.minimum(np.abs(c[...,0]-c[...,2]),60)*.5
    for i in (0,2): c[...,i]=np.where(near&(c[...,0]>c[...,1])&(c[...,2]>c[...,1]),np.minimum(c[...,i],np.maximum(m,c[...,1])+30),c[...,i])
    return Image.fromarray(np.dstack([c,al*255]).astype('u1'))
for n,k,x,y in (('land','land_1',.5,.515),('land2','land_2',.5,.545),('land3','land_3',.518,.575)):
    i=pink(raw(k));o=Image.new('RGBA',(1024,736));i=premul(i,(1024,round(i.height*1024/i.width)));put(o,i,512-x*i.width,412-y*i.height);save(n,o)
save('cloud',fit(trim(key(raw('cloud_bank'))),864,468));g=key(raw('sign_guild'));save('icon_guild',fit(trim(g.crop((0,0,g.width,round(g.height*.93)))),192,192,.98)) # the pole ends below the cloth
save('clear',Image.new('RGBA',(4,4))) # nothing to see: what only takes the finger
# below them the sea of clouds, deep and dark: the same clouds twice, the second time mirrored
g=raw('field_a_far2').crop((0,1250,1776,2368));u=np.asarray(g.crop((0,0,960,1118))).astype('f4');v=np.asarray(g.crop((816,0,1776,1118)).transpose(Image.FLIP_LEFT_RIGHT)).astype('f4');r=np.linspace(0,1,160)[:,None,None]
a=np.concatenate([u[:-160],u[-160:]*(1-r)+v[:160]*r,v[160:]]);a=np.asarray(Image.fromarray(a.astype('u1')).filter(ImageFilter.GaussianBlur(2)).resize((720,1557),Image.LANCZOS)).astype('f4');a=a*.5+np.array([14,8,44])*.5+np.array([6,2,14]);save('sea',Image.fromarray(np.clip(a,0,255).astype('u1')))
# the three ways to open a room: what stands on them lies at the left, so it is darker there
for n,k,y in (('land','scene_join',10),('land2','scene_town',70),('land3','scene_exploring',46)):
    a=np.asarray(raw(k).convert('RGB').crop((0,y,1440,y+324)).resize((1040,234),Image.LANCZOS)).astype('f4');x=np.linspace(0,1,1040)[None,:,None];a*=1-.62*np.clip(1-x/.62,0,1)**.8;save(n+'-banner',Image.fromarray(a.round().astype('u1')));SL[n+'-banner']=0
g=raw('home_heroes');W,H=g.size;n=round(H*.058);t=g.crop((0,0,W,round(H*.05))).resize((W,round(H*.05)+n),Image.LANCZOS);u=Image.new('RGB',(W,H));u.paste(g,(0,n));u.paste(t,(0,0));g=shade(u.convert('RGBA'),.9);W,H=g.size;a=np.zeros((H,W,4),'u1');a[...,:3]=(14,5,34);a[...,3]=np.clip((np.linspace(0,1,H)[:,None]-.66)/.12,0,1)*150;g.alpha_composite(Image.fromarray(a));g=g.resize((1080,1924),Image.LANCZOS);save('place',g.convert('RGB'))
def hero():
    FW,FH=1500,2420;o=Image.new('RGBA',(FW,FH));au=raw('aura_fire');a=np.asarray(au).astype('f4');m=a.max(-1);m=np.clip((m-26)/200,0,1);A2=np.dstack([np.clip(a/np.maximum(m[...,None],.25),0,255),m*255]).astype('u1');au=Image.fromarray(A2).resize((1500,2000),Image.LANCZOS)
    h=trim(Image.open(T+'hero_2b.png'));s=FW*1.0/h.width;h=premul(h,(round(FW*1.0),round(h.height*s)));x=round((FW-h.width)*.5);y=235
    o.alpha_composite(light(FW,FH,.5,.48,.5,.5,'#FF6A1E',.55));put(o,au,0,290)
    for c,r,al in (('#FF5A10',40,.75),('#FFD27A',12,.85)): gl,p=glow(h,c,r,al);put(o,gl,x-p,y-p)
    put(o,h,x,y)
    e=np.asarray(o).copy();xx=np.linspace(0,1,FW)[None];yy=np.linspace(0,1,FH)[:,None];e[...,3]=(e[...,3]*np.clip(np.minimum(xx,1-xx)/.035,0,1)*np.clip(np.minimum(yy,1-yy)/.03,0,1)).astype('u1')
    save('figure',premul(Image.fromarray(e),(1050,1694)))
hero()
import json
FACES=json.load(open(os.path.dirname(os.path.abspath(__file__))+'/faces.json'))
def face(n,u):
    # the head of each hero stands at the same place and in the same size: 34 of 100 high, its middle at 49 of 100
    f=FACES[u];x,y,z=f['x'],f['y'],f['size'];im=Image.open(T+'hero_%s.png'%u).convert('RGBA');W,H=im.size;S=640;k=S*.34/(z*H);c=im.resize((round(W*k),round(H*k)),Image.LANCZOS)
    o=enamel(S,S,f['color']);yy,xx=np.mgrid[0:S,0:S];an=np.arctan2(yy-S*.49,xx-S/2);a=np.zeros((S,S,4),'u1');a[...,:3]=255;a[...,3]=(np.cos(an*18)>.2)*70;o.alpha_composite(Image.fromarray(a));o.alpha_composite(light(S,S,.5,.5,.4,.4,'#FFFFFF',.35))
    t=Image.new('RGBA',(S,S));ox,oy=round(S/2-x*W*k),round(S*.49-y*H*k);t.paste(c,(ox,oy));assert oy+(y-z/2)*H*k>S*.3,u
    gl,p=glow(t,'#FFFFFF',10,.55);o.alpha_composite(gl.crop((p,p,p+S,p+S)));o.alpha_composite(t);save(n,o)
for n,u in dict(face='u01',face2='u02',face3='u07',face4='u05',face5='u15').items(): face(n,u)
if len(sys.argv)>1:
    SV=save;ALL={}
    def save(n,i): ALL[n]=i
    for u in FACES: face(u,u)
    sheet=Image.new('RGB',(10*250,146+20+262+20+190),(30,16,60))
    for i,(u,p) in enumerate(ALL.items()):
        def cov(w,h): z=max(w,h);q=p.resize((z,z),Image.LANCZOS);return q.crop(((z-w)//2,(z-h)//2,(z-w)//2+w,(z-h)//2+h))
        b=cov(238,146);d=ImageDraw.Draw(b);d.rectangle((0,0,238,32),fill=(255,205,70));sheet.paste(b,(i*250,0));sheet.paste(cov(170,262),(i*250,166));sheet.paste(cov(190,190),(i*250,448))
    sheet.save(sys.argv[1]);sys.exit()
def field():
    W,H=1080,1474;o=cover(raw('field_a_far2'),W,round(W*4/3),.5,.0).convert('RGBA');b=Image.new('RGBA',(W,H));hz=660;b.paste(o,(0,hz-round(o.height*.52)));b2=o.crop((0,0,W,80));
    g=key(raw('field_a_ground'));g=trim(g);k=W*1.35/g.width;g=premul(g,(round(g.width*k),round((H-hz)*1.0)));b.alpha_composite(g,(0,hz),(round((g.width-W)/2),0,round((g.width-W)/2)+W,g.height))
    m=key(raw('field_a_mid2'));al=np.asarray(m)[...,3].mean(1);m=m.crop((0,0,m.width,int(np.where(al>235)[0].max())-4));m=trim(m);k=W*1.04/m.width;m=premul(m,(round(m.width*k),round(m.height*k)));t=Image.new('RGBA',(W,H));t.paste(m,(-round(W*.02),hz+14-m.height));sh=Image.new('RGBA',(W,H));sh.alpha_composite(light(W,H,.5,(hz+20)/H,.7,.05,'#0A0418',.8));b.alpha_composite(t);b.alpha_composite(light(W,H,.5,(hz+16)/H,.9,.035,'#0A0418',.95))
    b.alpha_composite(light(W,H,.5,hz/H,.5,.22,'#FF9A4A',.45));v=np.zeros((H,W,4),'u1');v[...,:3]=(12,4,34);v[...,3]=np.clip((np.linspace(0,1,H)[:,None]-.8)/.2,0,1)*170;b.alpha_composite(Image.fromarray(v));save('place_field',b.convert('RGB'))
field()
def sprite(n,k,flip=False):
    if k=='2b':
        im=Image.open(T+'t030/u01.png').convert('RGB');a=np.asarray(im).astype('f4');bg=a[4,4];d=np.abs(a-bg).max(-1);im=Image.fromarray(np.dstack([a,(d>60)*255]).astype('u1'))
    else: im=Image.open(T+'hero_%s.png'%k).convert('RGBA')
    im=trim(im)
    if k=='t':
        a=np.asarray(im).copy();yy=np.linspace(0,1,a.shape[0])[:,None];lum=a[...,:3].min(-1);a[...,3]=np.where((yy>.55)&(lum>105),0,a[...,3]);im=trim(Image.fromarray(a).crop((0,0,im.width,round(im.height*.955))))
    h=104;s=h/im.height;w=round(im.width*s)
    if k=='2b': s=h/im.height
    q=im.convert('RGBa').resize((w,h),Image.BOX if k!='2b' else Image.NEAREST).convert('RGBA');a=np.asarray(q).copy();a[...,3]=(a[...,3]>120)*255
    if k!='2b':
        p=Image.fromarray(a).convert('RGB').quantize(40,dither=0).convert('RGB');a[...,:3]=np.clip(np.asarray(p).astype('f4')*1.12,0,255)
        z=a[...,3]>0;e=nd.binary_dilation(z)&~z;a[e]=(16,8,28,255)
    q=Image.fromarray(a);q=q.transpose(0) if flip else q
    if q.width>100: q=q.crop(((q.width-100)//2,0,(q.width-100)//2+100,112))
    o=Image.new('RGBA',(100,120));o.alpha_composite(q,((100-q.width)//2,118-q.height));o=o.resize((400,480),Image.NEAREST);g=Image.new('RGBA',(400,480));g.alpha_composite(light(400,480,.5,.955,.42,.05,'#0A0214',1.0));g.alpha_composite(o);save(n,g)
sprite('fighter','2b');sprite('fighter2','u02');sprite('fighter4','u05');sprite('fighter5','d')
def tank():
    im=Image.open(T+'t030/u07.png').convert('RGBA');x0,y0,x1,y1=im.getbbox();print('tank',im.getbbox());assert x1-x0<=180 and y1-y0<=156
    o=Image.new('RGBA',(180,160));c=(x0+x1)//2;o.alpha_composite(im.crop((x0,y0,x1,y1)),(90-(x1-x0)//2,158-(y1-y0)));o=o.resize((720,640),Image.NEAREST);g=Image.new('RGBA',(720,640));g.alpha_composite(light(720,640,.5,.965,.46,.05,'#0A0214',1.0));g.alpha_composite(o);save('fighter3',g)
tank()
def boss():
    b=trim(key(raw('boss_giant2')));b=fit(b,1080,1080,.92);o=Image.new('RGBA',(1200,1200));o.alpha_composite(light(1200,1200,.5,.94,.5,.06,'#0A0214',1));gl,p=glow(b,'#FF5A10',34,.6);put(o,gl,60-p,100-p);put(o,b,60,100);save('boss',o)
boss()
# ---- tokens
L=json.loads(before('look.json'));C=L['color']
def col(n,h): 
    v=C[n]['$value'] if n in C else None;c=hexc(h)/255;C[n]={'$value':{'colorSpace':'srgb','components':[round(float(x),4) for x in c],'hex':h,**({'alpha':v['alpha']} if isinstance(v,dict) and 'alpha' in v else {})}}
for n in C:
    if n.startswith(('element_','sign_')) or n in ('$type',): continue
for n in ('sign','buttonIcon','sign_up','sign_down','sign_burn','sign_guard','sign_heal','sign_stun'): col(n,'#FFFFFF')
# The colors that the light of the hits, the cut-ins and other pages use too are real ones. A picture that is painted in its own colors
# stands beside the plain one under the name of the color it is drawn in, or it is divided by that color where a screen tints it itself.
ELEMENT=dict(fire='#E8452F',water='#3C8CE8',earth='#3FA85A',light='#E0A83A',dark='#9A5CE0')
REAL=dict(panel='#3A2A78',raised='#4A3894',title='#5A3AA8',button='#3E55C8',bar='#FFFFFF',tab='#43328A',edge='#D8CEF6',chosen='#FFEBA8',new='#FFE27A',gold='#FFE08A',star='#FFE08A',energy='#FFE08A',crystal='#BFEFFF',**{'element_'+k:v for k,v in ELEMENT.items()})
for n,h in REAL.items(): col(n,h)
OUTP=OUT+'/Pictures/'
def twin(p,t):
    # Only what this run has painted in its own colors. A gray one lives from its tint: speech, ribbon, flag, line, button. So those have none.
    assert p in PAINTED,p
    for d in ('','_down','_flat'):
        a=p+d;b=p+'-'+t+d
        if a in PAINTED: save(b,Image.open(OUTP+a+'.png').convert('RGBA'));SL[b]=SL.get(a,L['slice'].get(a,{}).get('$value',{}).get('value',0))
for t,ps in dict(bar='bar_bottom bar_top panel row',button='back',tab='tab',panel='panel row',raised='popup',title='title',chosen='tab_on').items():
    for q in ps.split(): twin(q,t)
for k,h in ELEMENT.items():
    f=OUTP+'element_'+k+'.png';i=Image.open(f).convert('RGBA');save('element_%s-element_%s'%(k,k),i);SL['element_%s-element_%s'%(k,k)]=0
    a=np.asarray(i).astype('f4');c=np.array([int(h[j:j+2],16)/255 for j in (1,3,5)],'f4');a[...,:3]=np.clip(a[...,:3]/c,0,255);save('element_'+k,Image.fromarray(a.astype('u1')))
for n,h in dict(night='#1A0D3A',well='#1A1036',text='#FFFFFF',quiet='#D6CCF5',outline='#12061F',shade='#12061F',scrim='#0C0420',onMain='#FFFFFF',mainIcon='#FFFFFF',main='#FFC24A',alarm='#FF8A6E',progress='#4FF0C0',health='#4BE36A',skill='#FFB02E',skillText='#FFE27A',ready='#FFD24A',lost='#FFF0D0',gain='#8CFFC4',off='#787290',offText='#D8D2EA',faded='#C8C0E0',bone='#6A5AAE',knob='#FFFFFF',waiting='#FFFFFF',danger='#FF3A34',physical='#FF5A3C',magic='#B070FF',defense='#48A8FF',heal='#3CE0A0',support='#FFB43A').items(): col(n,h)
C['low']={'$value':'{color.alarm}'};C['mainIcon']={'$value':'{color.text}'}
for n,v in SL.items():
    v=v if isinstance(v,tuple) else (v,v);L['slice'][n]={'$value':{'value':v[0],'unit':'px'}};L['sliceDown'].pop(n,None)
    if v[1]!=v[0]: L['sliceDown'][n]={'$value':{'value':v[1],'unit':'px'}}
L['slice']['ribbon']={'$value':{'value':16,'unit':'px'}}
L['font']['heading']={'$value':['Grenze','serif']}
for r in ('title','section','mainBig','main','button','tab','tabOn','ready','battle','hit','hitSmall','healed'):
    v=L['role'][r];v['$value']['fontFamily']='{font.heading}';v['$value']['fontWeight']=800;x=v['$extensions']['game.uikit'];x['outline']='outline'
    if r in('main','ready','tabOn'): x['color']='text'
for r in ('title','section','battle','ready'): L['role'][r]['$extensions']['game.uikit']['width']='word'
L['role']['mainSmall']['$extensions']['game.uikit'].update(color='text',outline='outline');L['role']['full']['$extensions']['game.uikit']['color']='skillText'
Z=L['size'];Z['button']['$value']['value']=44;Z['play']['$value']['value']=90;Z['ready']={'$value':{'value':52,'unit':'px'}};L['role']['ready']['$value']['fontSize']='{size.ready}';Z['section']['$value']['value']=54;Z['title']['$value']['value']=64;Z['tab']={'$value':{'value':42,'unit':'px'}};L['role']['tab']['$value']['fontSize']=L['role']['tabOn']['$value']['fontSize']='{size.tab}'
L['role']['onStar']['$extensions']['game.uikit'].update(color='text',outline='outline');L['outline']['text']['$value']['value']=4;L['outline']['word']['$value']['value']=7;L['outline']['shadow']['$value']['value']=4
json.dump(L,open(OUT+'/look.json','w'),indent=1)
left=sorted({f[:-4] for f in os.listdir(P) if f.endswith('.png')}-PAINTED-{f[:-4] for f in FROM})
if left: print('from an earlier run, nobody paints them any more:',*left)
# The finish of T-250 lies over all of it: thin edges, light on buttons, colors for each kind of page.
subprocess.run([sys.executable,os.path.join(os.path.dirname(os.path.abspath(__file__)),'calm.py')],env={**os.environ,'LOOK_OUT':OUT},check=True)
