# The calm finish of the kit (T-250): three tiers of frames, a hard band of light on buttons, quiet grounds, one color for each kind of page, four roles of letters.
#   python3 calm.py            paints over the plates that look.py has made, and writes colors, slices and letters into look.json
# look.py calls it at its end, so a full run gives the same. It needs what kit.py needs and the pictures of art-src/units/menu (Git LFS).
# No model is asked and nothing is fetched: plates are drawn here, signs, scenes and the two wings are cut out of pictures that are ours already.
# A second run gives the same files: nothing is read that it writes, but for look.json, whose values it sets and does not change step by step.
import io,json,math,os,subprocess,sys;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from kit import *
ROOT=os.path.abspath(os.path.dirname(os.path.abspath(__file__))+'/../../../../..')
OUT=os.environ.get('LOOK_OUT') or ROOT+'/client/Assets/Art/UiKit/Resources/Looks/Plain'
SL={}
def save(name,im,sl=None):
    im.save(f'{OUT}/Pictures/{name}.png',optimize=True)
    if sl is not None: SL[name]=sl if isinstance(sl,tuple) else (sl,sl)
INK='#07080D'
GOLD=[(0,'#FFF0B8'),(.25,'#F2C865'),(.6,'#B07A2C'),(1,'#DDAE55')];DIM=[(0,'#8D7A52'),(.5,'#5E5038'),(1,'#786743')]
hexs=lambda c:'#%02X%02X%02X'%tuple(int(round(min(255,max(0,v)))) for v in c)
def mix(a,b,k): return hexs(hexc(a)*(1-k)+hexc(b)*k)
def lum(c): v=hexc(c)/255;v=np.where(v<=.04045,v/12.92,((v+.055)/1.055)**2.4);return float(v@np.array([.2126,.7152,.0722]))
def toned(c,l):
    """The same color, as light as l (WCAG luminance): darker by black, lighter by white."""
    lo,hi=0,1;dark=lum(c)>l
    for _ in range(24):
        m=(lo+hi)/2;x=lum(mix(c,'#000000' if dark else '#FFFFFF',m));lo,hi=(m,hi) if (x>l)==dark else (lo,m)
    return mix(c,'#000000' if dark else '#FFFFFF',(lo+hi)/2)
# ---- one plate. Every edge is one line of metal; what differs is how much light it has
S=4
def shape(w,h,i,c,round_=False): return rnd(w,h,i,max(.5,c-i)) if round_ else cutc(w,h,i,max(.5,c-i*.59))
def rows(h,stops,lip=None):
    """A column of colors, one for each pixel row. Two stops at one place are a hard edge."""
    return grad(8,h,stops)
def plate(w,h,body,edge=GOLD,c=11,thick=2.4,out=1.6,round_=False,top=.5,foot=0,down=False,shade_=.0,poly=None,inner=.55):
    W,H=w*S,h*S;o=Image.new('RGBA',(W,H));q=(lambda i:[(x*S,y*S) for x,y in (poly(i) if poly else shape(w,h,i,c,round_))])
    M=lambda i,dy=0,blur=0:mask(W,H,[(x,y+dy*S) for x,y in q(i)],ss=1,blur=blur*S)
    lay(o,grad(W,H,[(0,INK),(1,INK)]),M(0))
    lay(o,grad(W,H,edge[::-1] if down else edge),M(out))
    i=out+thick;lay(o,grad(W,H,[(0,INK),(1,INK)]),M(i))
    i+=.9;m=M(i);b=body if isinstance(body,Image.Image) else grad(W,H,body);lay(o,b.resize((W,H),Image.LANCZOS),m)
    def add(color,alpha,where): lay(o,Image.new('RGBA',(W,H),tuple(int(v) for v in hexc(color))+(255,)),where.point(lambda v:int(v*alpha)))
    if foot: add('#000000',foot,ImageChops.subtract(m,M(i,-4.5)))            # the lower lip: the plate is thick
    if top and not down: add('#FFFFFF',top,ImageChops.subtract(M(i),M(i,1.3)))  # light caught by the upper edge
    if down: add('#000000',.6,ImageChops.subtract(m,M(i,7,2.2)))              # pressed: the frame throws its shadow on it
    if shade_: add('#000000',shade_,ImageChops.subtract(m,M(i,4,2.4)))
    return o.resize((w,h),Image.LANCZOS)
TOP,LOW=.155,.072
BRONZE=[(0,'#E9C77C'),(.35,'#A97B38'),(.7,'#6E4A1E'),(1,'#A37637')]
def stuff(w,h,stops,sheen=.13,grain=2.2,seed=1):
    """Painted metal and not a flat color: a little uneven, lit from the upper left, darker to its edges. Soft enough to be stretched."""
    W,H=w*S,h*S;r=np.random.default_rng(seed);a=np.asarray(grad(W,H,stops)).astype('f4')[...,:3]
    n=cv2.resize(cv2.GaussianBlur(r.normal(0,1,(h,w)).astype('f4'),(0,0),sigmaX=9,sigmaY=7),(W,H),interpolation=cv2.INTER_CUBIC);n/=n.std()
    y,x=np.mgrid[0:H,0:W];u,v=x/W,y/H;lit=np.clip(1-np.hypot((u-.3)/.9,(v+.05)/.75),0,1)**1.3;edge=np.clip(np.minimum(np.minimum(u,1-u),np.minimum(v,1-v))/.16,0,1)
    a=a*(.80+.20*edge)[...,None]+255*sheen*lit[...,None]*(a/ (a.max()+1))+n[...,None]*grain*(a.mean()/90+.25)
    return Image.fromarray(np.clip(a,0,255).astype('u1')).convert('RGBA')
def engraved(im,i,c,alpha,cut=10):
    """A hairline inside the edge, as cut into the metal."""
    w,h=im.size;q=lambda k:mask(w,h,shape(w,h,k,cut));m=ImageChops.subtract(q(i),q(i+1.1));lay(im,Image.new('RGBA',(w,h),tuple(int(v) for v in hexc(c))+(255,)),m.point(lambda v:int(v*alpha)));return im
def glass(c,top=TOP,low=LOW):
    """A hard band of light across the upper half, a darker foot. So dark that white letters need no outline: 4.5 to 1 at the brightest row."""
    return [(0,toned(c,top)),(.495,toned(c,top*.80)),(.505,toned(c,low)),(.8,toned(c,low*.66)),(1,toned(c,low*.50))]
def pressed(c): return [(0,toned(c,LOW*.42)),(.495,toned(c,LOW*.58)),(.505,toned(c,LOW*.40)),(1,toned(c,LOW*.55))]
GLASS=dict(button='#4468D2',danger='#D0352C',physical='#CF4A26',heal='#1F9A6C',support='#B9741A')
PLATE={}
for n,c in GLASS.items():
    save('button-'+n,plate(96,96,glass(c),foot=.38,top=.6),20);save('button-'+n+'_down',plate(96,96,pressed(c),down=True,edge=DIM),20);PLATE[n]=toned(c,TOP)
# the one color of "press here": gold, with dark letters
MAIN=[(0,'#FFE79C'),(.495,'#FBCB58'),(.505,'#EDA52B'),(.8,'#E08F1E'),(1,'#C87414')]
save('main-main',plate(96,96,MAIN,edge=[(0,'#FFFBE4'),(.3,'#FFE7A0'),(1,'#9A5A14')],foot=.30,top=.85),20)
save('main-main_down',plate(96,96,[(0,'#9C6212'),(.495,'#B87A1E'),(.505,'#A76A16'),(1,'#B97B20')],edge=DIM,down=True),20);PLATE['main']='#D6851A'
# what is chosen is lit from inside and not one more gold bar
CHOSEN=[(0,'#8F6118'),(.495,'#7F500E'),(.505,'#653C06'),(1,'#7A4A0A')]
save('button-chosen',plate(96,96,CHOSEN,foot=.3),20);save('button-chosen_down',plate(96,96,CHOSEN[::-1] and [(0,'#2C1E08'),(1,'#443010')],edge=DIM,down=True),20)
save('tab_on',plate(96,96,CHOSEN,c=9),20);save('tab_on-chosen',plate(96,96,CHOSEN,c=9),20);PLATE['chosen']='#8F6118'
# gray ones, for a color of another look and for what is off
G=lambda a,b,c,d:[(0,a),(.495,b),(.505,c),(1,d)];SIL=[(0,'#F4F4F6'),(.5,'#B4B6BE'),(1,'#8A8C96')];FLAT=[(0,'#8C8E98'),(1,'#74767F')]
for n in ('button','main'):
    save(n,plate(96,96,G('#C7C7C7','#B8B8B8','#8F8F8F','#7C7C7C'),edge=SIL,foot=.3),20)
    save(n+'_down',plate(96,96,G('#5E5E5E','#6C6C6C','#5C5C5C','#707070'),edge=FLAT,down=True),20)
    save(n+'_flat',plate(96,96,[(0,'#A6A6A6'),(1,'#969696')],edge=FLAT,top=0),20)
# ---- rows, boxes, tabs: one thin line in their own color, no gold
HUE=dict(panel='#303A54',hue_units='#123F49',hue_equip='#1E4A35',hue_shop='#5A2A4C',hue_summon='#4C2C78',hue_quests='#2A3C80',hue_fight='#6A222E',hue_people='#40336F')
def line(c): return [(0,mix(c,'#FFFFFF',.44)),(.5,mix(c,'#FFFFFF',.24)),(1,mix(c,'#FFFFFF',.16))]
for n,c in HUE.items():
    save('row-'+n,plate(192,160,stuff(192,160,[(0,mix(c,'#000000',.04)),(.5,mix(c,'#000000',.20)),(1,mix(c,'#000000',.48))]),edge=BRONZE,thick=1.8,out=1.3,c=10,top=.30,foot=.25),24)
    save('panel-'+n,engraved(plate(224,224,stuff(224,224,[(0,mix(c,'#07080D',.40)),(1,mix(c,'#07080D',.68))],grain=2,seed=2),edge=BRONZE,thick=1.9,out=1.4,c=14,top=.14),8,mix(c,'#FFFFFF',.35),.28,14),32)
T='#2A303E'
for a in ('row','panel'): save(a,Image.open(f'{OUT}/Pictures/{a}-panel.png'),24 if a=='row' else 32)
save('row-bar',plate(96,96,[(0,'#1B1F2A'),(1,'#141720')],edge=line('#242938'),thick=1.7,out=1.3,c=9,top=.05),20);save('panel-bar',plate(96,96,[(0,'#161922'),(1,'#101219')],edge=line('#1E222E'),thick=1.7,out=1.3,c=10,top=.05),20)
for n in ('tab','tab-tab'): save(n,plate(96,96,[(0,'#39435F'),(.495,'#303850'),(.505,'#222940'),(1,'#1A2032')],edge=BRONZE,thick=1.8,out=1.3,c=9,top=.3,foot=.25),20)
save('tab-tab_down',plate(96,96,[(0,'#14171F'),(1,'#20242F')],edge=line('#242A3A'),thick=1.7,out=1.3,c=9,down=True),20)
for n in ('popup','popup-raised'): save(n,engraved(plate(256,256,stuff(256,256,[(0,'#333B55'),(.3,'#22283C'),(1,'#12151F')],seed=3),c=20,thick=3.2,out=1.8,top=.4),10,'#F2C865',.50,20),44)
EL=dict(fire='#FF5A36',water='#3FA0FF',earth='#3CCB6C',light='#FFCF4A',dark='#AE66FF')
CELL=[(0,'#262A36'),(1,'#12141B')]
for n,c in EL.items(): save('card-element_'+n,plate(96,96,CELL,edge=[(0,mix(c,'#FFFFFF',.45)),(.4,c),(1,mix(c,'#000000',.35))],thick=3,c=9,top=0),20)
save('card',plate(96,96,CELL,edge=line('#5A6274'),thick=2,c=9,top=0),20);save('card-waiting',plate(96,96,CELL,edge=line('#2E3340'),thick=2,c=9,top=0),20)
for n,c in dict(GLASS,magic='#8A4BE0',defense='#2F7FD6').items():
    if n in ('physical','magic','defense','heal','support'): save('item-'+n,plate(96,96,[(0,toned(c,.10)),(1,toned(c,.022))],edge=line(toned(c,.16)),thick=2,c=9,top=.2),20);PLATE[n]=PLATE.get(n,toned(c,TOP))
save('item',plate(96,96,[(0,'#33405F'),(1,'#1A2133')],edge=line('#46547A'),thick=2,c=9,top=.2),20)
save('edge_chosen',(lambda o:o)(plate(112,112,[(0,'#000000'),(1,'#000000')],edge=[(0,'#FFFBE0'),(.5,'#FFD75E'),(1,'#F0B53C')],thick=2.8,c=15,top=0)),26)
e=np.asarray(Image.open(f'{OUT}/Pictures/edge_chosen.png')).copy();hole=np.asarray(mask(112,112,shape(112,112,5,15)));e[...,3]=np.minimum(e[...,3],255-hole);save('edge_chosen',Image.fromarray(e),26)
# ---- the buttons of the team page (T-218 drew them with gems: Units/Preview~/team.mjs). Three kinds: what one does most, what one does, where one only looks
for n,b,b2,e_ in (('_main',glass('#4468D2'),pressed('#4468D2'),GOLD),('',glass('#4468D2',.085,.045),pressed('#33509E'),GOLD),('_quiet',[(0,'#3A4256'),(.495,'#323A4C'),(.505,'#262C3A'),(1,'#1F2430')],[(0,'#14171F'),(1,'#20242F')],line('#39415A'))):
    save('button-console'+n,plate(140,120,b,edge=e_,foot=.3,top=.4),30);save('button-console'+n+'_down',plate(140,120,b2,edge=DIM,down=True),30)
# ---- names, titles, flags
arrow=lambda i:[(46+i*.5,i),(156-i,i),(156-i,110-i),(46+i*.5,110-i),(i*1.45,55)]
for n in ('back','back-button'):
    save(n,plate(156,110,glass(GLASS['button']),poly=arrow,foot=.38,top=.6),(52,0));save(n+'_down',plate(156,110,pressed(GLASS['button']),poly=arrow,edge=DIM,down=True),(52,0));save(n+'_flat',plate(156,110,[(0,'#5A5D68'),(1,'#4A4D57')],poly=arrow,edge=FLAT,top=0),(52,0))
slant=lambda i:[(-6,i),(160-i*1.6,i),(118-i*.4,84-i),(-6,84-i)]
for n in ('title','title-title'):
    save(n,plate(160,84,[(0,'#3B4565'),(.495,'#2F3852'),(.505,'#20273B'),(1,'#171C2C')],poly=slant,foot=.35,top=.45),(60,0));save(n+'_down',plate(160,84,[(0,'#14171F'),(1,'#232836')],poly=slant,edge=DIM,down=True),(60,0))
points=lambda i:[(20+i*.5,i),(100-i*.5,i),(120-i*1.4,26),(100-i*.5,52-i),(20+i*.5,52-i),(i*1.4,26)]
save('band_points',plate(120,52,[(0,'#FFFFFF'),(.49,'#E6E6E6'),(.51,'#C4C4C4'),(1,'#A8A8A8')],poly=points,edge=[(0,'#FFFFFF'),(1,'#D0D0D0')],thick=1.5,out=1.3,top=0),(34,0))
for n,b,e_ in (('pill-well',[(0,'#090A0F'),(1,'#171A23')],line('#4A5064')),('pill-title',[(0,'#343A4C'),(1,'#20242F')],GOLD),('pill-chosen',CHOSEN,GOLD),('pill',[(0,'#C4C4C4'),(1,'#8E8E8E')],SIL),('pill_down',[(0,'#6E6E6E'),(1,'#8A8A8A')],FLAT)):
    save(n,plate(72,72,b,edge=e_,c=17,thick=1.7,out=1.3,top=0 if n=='pill-well' else .15),24)
save('bar',plate(40,28,[(0,'#07080C'),(1,'#1A1D27')],edge=line('#3C4254'),c=6,thick=1.3,out=1.1,top=0),(12,0))
r=plate(64,44,[(0,'#FFFFFF'),(.49,'#E4E4E4'),(.51,'#C2C2C2'),(1,'#A6A6A6')],edge=[(0,'#FFFFFF'),(1,'#D4D4D4')],c=9,thick=1.4,out=1.3,top=0);save('ribbon',r,16)
# ---- round buttons: one ring of metal, glass inside
def ringed(w,body,edge=GOLD,thick=5,out=3,top=.5,down=False):
    circle=lambda i:[(w/2+(w/2-i)*math.cos(a*math.pi/90),w/2+(w/2-i)*math.sin(a*math.pi/90)) for a in range(180)]
    return plate(w,w,body,edge=edge,thick=thick,out=out,top=top,down=down,poly=circle)
def orb(c,dark=.5):
    """Glass: the light ends hard, in a bow."""
    w=400;t=toned(c,.15*dark);o=grad(w,w,[(0,toned(c,.055*dark)),(1,toned(c,.022*dark))]);o.alpha_composite(light(w,w,.5,.95,.7,.5,t,.8))
    y,x=np.mgrid[0:w,0:w];bow=np.clip((w*.47+((x-w/2)/w)**2*-130-y)*.5+.5,0,1);a=np.zeros((w,w,4),'u1');a[...,:3]=hexc(toned(c,.20*dark));a[...,3]=bow*(200-y/w*210).clip(0,255);o.alpha_composite(Image.fromarray(a));return o
def disc(name,size,body,edge=GOLD,**k):
    k=round(size*.91) # a little air round it: the ring of the one main call lies there
    def put_(i): o=Image.new('RGBA',(size,size));o.alpha_composite(i,((size-k)//2,(size-k)//2));return o
    save(name,put_(ringed(k,body,edge,thick=k/56,out=k/100)),0);save(name+'_down',put_(ringed(k,shade(body,.5),DIM,thick=k/56,out=k/100,down=True)),0)
for k,c in dict(GLASS,main='#E0951F').items():
    if k in('button','support','heal','main'): disc('disc-'+k,400,orb(c))
gray=grad(400,400,[(0,'#C4C4C4'),(.47,'#B0B0B0'),(.48,'#8C8C8C'),(1,'#7E7E7E')]);disc('disc',360,gray,SIL);disc('disc_flat',360,grad(400,400,[(0,'#9C9C9C'),(1,'#8C8C8C')]),FLAT);os.remove(OUT+'/Pictures/disc_flat_down.png');SL.pop('disc_flat_down')
q=shade(cover(raw('scene_quests'),692,692,.5,.42,1.30).convert('RGBA'),1.12);q.alpha_composite(light(692,692,.5,.67,.42,.17,'#0A0B12',.75));disc('disc-map',692,q)
# The ring of the one main call, when it is round: the painted ring with its four gems, thinner, open in its middle.
def thin(im,keep):
    a=np.asarray(im.convert('RGBa'));n=a.shape[0];y,x=np.mgrid[0:n,0:n].astype('f4');dx,dy=x-n/2+.5,y-n/2+.5;r=np.hypot(dx,dy)/(n/2);src=np.where(r>keep,1-(1-r)*((1-.555)/(1-keep)),r*.555/keep);k=src/np.maximum(r,1e-6)
    return Image.fromarray(cv2.remap(a,n/2-.5+dx*k,n/2-.5+dy*k,cv2.INTER_AREA),'RGBa').convert('RGBA')
save('jewel_round',premul(thin(premul(trim(key(raw('frame_a_round'))),(1000,1000)),.80),(760,760)),0)
# ---- the wings of the one main call, from our own emblem: what stands left of its shield
def wing():
    a=np.asarray(key(raw('emblem_hero'))).copy();h,w=a.shape[:2];y,x=np.mgrid[0:h,0:w]
    shield=Image.new('L',(w,h));ImageDraw.Draw(shield).polygon([(int(px*w),int(py*h)) for px,py in ((.262,.375),(.262,.45),(.285,.56),(.33,.68),(.30,.72),(1,.9),(1,0),(.30,0),(.275,.36))],fill=255)
    a[...,3]=np.where(np.asarray(shield)>0,0,a[...,3]);a[:, int(w*.5):,3]=0;return trim(parts(Image.fromarray(a),join=3)[0])
def stone():
    """The red stone with its gold setting, from the top of the painted square frame."""
    f=key(raw('frame_a_square'));w,h=f.size;c=np.asarray(f.crop((int(w*.445),0,int(w*.555),int(h*.20)))).copy();H,W=c.shape[:2];y,x=np.mgrid[0:H,0:W]
    c[...,3]=np.where(np.abs(x-W/2)/(W*.5)+np.abs(y-H*.52)/(H*.48)>1.02,0,c[...,3]);return trim(Image.fromarray(c))
save('jewel_stone',fit(stone(),120,160),0)
W_=wing();W_=fit(W_,186,300);a=np.asarray(W_).copy().astype('f4');g=a[...,:3]@np.array([.3,.59,.11],'f4');cold=np.clip((a[...,2]-a[...,0]*.62)/40,0,1)[...,None];a[...,:3]=a[...,:3]*(1-cold)+g[...,None]*np.array([1.35,.85,.35],'f4')*cold;W_=Image.fromarray(np.clip(a,0,255).astype('u1')) # its shadows were violet;save('wing_left',W_,0);save('wing_right',W_.transpose(0),0)
# ---- painted buttons: the scene stays, the frame is one line
def scene(n,w,h,cx,cy,z,dark,up):
    i=shade(cover(no_bell(raw('scene_town')) if n=='town' else raw('scene_'+n),w,h,cx,cy,z).convert('RGBA'),up);i.alpha_composite(light(w,h,.5,.5,.62,.5,'#07080D',min(1,dark+.25)))
    y=np.linspace(0,1,h)[:,None];a=np.zeros((h,w,4),'u1');a[...,:3]=255;a[...,3]=30*(y<.5);i.alpha_composite(Image.fromarray(a));a[...,:3]=(6,7,12);a[...,3]=150*np.clip((y-.5)/.5,0,1);i.alpha_composite(Image.fromarray(a));return i
def big(name,sc,w,h,cx,cy,z,dark,up):
    b=scene(sc,w*2,h*2,cx,cy,z,dark,up);f=lambda b,**k:plate(w*2,h*2,b,c=22,thick=4.8,out=3.2,**k)
    save(name,f(b,top=.45,foot=.3),0);save(name+'_down',f(shade(b,.5),edge=DIM,down=True),0)
big('button-check','missions',290,126,.5,.35,1.0,.05,2.0);big('button-arena','arena',353,160,.5,.0,1.12,.30,1.7);big('button-boots','exploring',360,160,.9,.12,1.25,.30,1.6);big('button-home','town',353,162,.5,.12,1.18,.30,1.7);big('button-friend','join',360,162,.5,.25,1.15,.40,1.15)
def archp(i):
    o=[]
    for t in np.linspace(0,1,40): a=math.pi*(1-t);o.append((446+(434-i*1.05)*math.cos(a),298-i-(292-1.9*i)*math.sin(a)**.62))
    return o
b=shade(cover(raw('scene_raid'),892,300,.95,.22,1.12).convert('RGBA'),1.5);b.alpha_composite(light(892,300,.44,.55,.34,.42,'#07080D',.7))
ar=lambda b,**k:plate(892,300,b,poly=archp,thick=5,out=3.4,**k)
for n,b_,k in (('arch-danger',b,{}),('arch',gray,dict(edge=SIL))): save(n,ar(b_,**k),0);save(n+'_down',ar(shade(b_,.5),edge=DIM,down=True),0)
save('arch_flat',ar(shade(gray,.8),edge=FLAT,top=0),0)
# ---- the six tabs: a dark cell with the painted sign, lit from behind in a whisper of its color
S1=parts(key(raw('signs_1')));S4=parts(key(raw('signs_4')));A=dict(zip('house helmet swords chest bell book gift scroll bag'.split(),S1));A.update(dict(zip('portal house coin helmet'.split(),S4)))
def tab(name,sign,c,on=False):
    w,h=352,368;e=grad(w,h,[(0,mix(c,'#0B0D18',.45)),(.5,mix(c,'#0B0D18',.62)),(1,'#0E101A')] if not on else [(0,'#A8741C'),(.5,'#7A4E10'),(1,'#2E1C05')])
    e.alpha_composite(light(w,h,.5,.42,.62,.5,c if not on else '#FFC85A',.75 if not on else 1));s=fit(A[sign],300,272);t=Image.new('RGBA',(w,h));shadow(t,s,26,20,9,.9,8);e.alpha_composite(t)
    y=np.linspace(0,1,h)[:,None];a=np.zeros((h,w,4),'u1');a[...,:3]=(7,8,13);a[...,3]=225*np.clip((y-.58)/.30,0,1);e.alpha_composite(Image.fromarray(a))
    k=dict(c=20,thick=3.4 if not on else 6,out=2.6);save(name,plate(w,h,e,edge=BRONZE if not on else GOLD,top=.3 if not on else .5,**k),0)
    if not on: save(name+'_down',plate(w,h,shade(e,.55),edge=line('#2E3444'),down=True,**k),0)
for n,s,c in (('home','house','#2F8F78'),('units','helmet','#3E7EA8'),('equip','swords','#B07A40'),('shop','chest','#4F9A5E'),('summon','portal','#8A5AD8'),('book','book','#7C86A8')):
    tab('tab-'+n,s,c);tab('tab_on-'+n,s,c,True)
tab('tab_on-target_all','house','#2F8F78',True)
# ---- the bars at the top and the foot: nearly black, one line of gold
sky=raw('home_heroes')
def still(im,k): a=np.asarray(im.convert('RGB')).astype('f4');g=a@np.array([.3,.59,.11],'f4');a=g[...,None]*.45+a*.55;return Image.fromarray(np.clip(a*k+np.array([2,3,7]),0,255).astype('u1')).convert('RGBA')
def bartop(name,E,lines):
    W,H=2160,730;o=grad(W,H,[(0,'#0A0C16'),(.6,'#161C34'),(1,'#222B4C')]);t=still(cover(sky.crop((0,0,1536,620)),W,H),.8);t.putalpha(135);o.alpha_composite(t)
    a=np.zeros((H,W,4),'u1');a[...,:3]=(7,8,13);a[...,3]=np.clip(1-np.linspace(0,1,H)[:,None]*2.0,0,1)*190;o.alpha_composite(Image.fromarray(a));o.alpha_composite(light(W,H,.5,.72,.2,.42,'#C8803A',.30))
    out=Image.new('RGBA',(W,H));low=lambda i:[(-9,-9),(W+9,-9),(W+9,E-i),(1400+i*.4,E-i),(1310+i*.2,730-i),(850-i*.2,730-i),(760-i*.4,E-i),(-9,E-i)]
    for i,g in ((0,[(0,INK),(1,INK)]),(3,[(0,'#F2C865'),(.94,'#F2C865'),(1,'#A06E28')]),(8.5,[(0,INK),(1,INK)])): lay(out,grad(W,H,g),mask(W,H,low(i),2))
    lay(out,o,mask(W,H,low(11),2));d=ImageDraw.Draw(out)
    for x0,x1 in ((0,850),(1300,W)) if lines else ():
        for y,c in ((485,'#07080D'),(487,'#4A4536'),(489,'#07080D')): d.line([(x0,y),(x1,y)],fill=c,width=2)
    save(name,out,0)
bartop('bar_top',690,True);bartop('bar_top-bar',690,True);bartop('bar_top-panel',720,False)
w,h=1080,592;o=grad(w,h,[(0,'#202845'),(.3,'#151A2E'),(1,'#0B0D16')]);t=still(cover(sky.crop((0,0,1536,560)),w,h),.7);t.putalpha(60);o.alpha_composite(t);d=ImageDraw.Draw(o)
for y0,cs in ((0,[INK,INK,'#FFE9A8','#E0B256','#A06E28',INK,INK]),(h-5,[INK,'#4A4536','#4A4536',INK,INK])):
    for k,c in enumerate(cs): d.line([(0,y0+k),(w,y0+k)],fill=c)
a=np.zeros((h,w,4),'u1');a[7:30,:,3]=np.linspace(150,0,23)[:,None];o.alpha_composite(Image.fromarray(a));save('bar_bottom',o,20);save('bar_bottom-bar',o,20)
# ---- the ground behind everything that is to be read: the stones of Home, out of focus, nearly black and nearly without color, lit a little from above
W,H=720,1283;g=still(cover(sky,W,H),1).convert('RGB').filter(ImageFilter.GaussianBlur(5));a=np.asarray(g).astype('f4');l=a@np.array([.3,.59,.11],'f4');l=(l-cv2.GaussianBlur(l,(0,0),60))/46 # only its relief, no bright sky
y,x=np.mgrid[0:H,0:W];fall=.55+.45*np.exp(-((y/H-.22)/.30)**2)*np.exp(-((x/W-.5)/.55)**2);v=np.clip(22+10*np.clip(l,-1.4,1.8),6,46)*fall
a=v[...,None]*np.array([.90,.97,1.20],'f4')+np.random.default_rng(250).uniform(-.5,.5,(H,W,1));save('place_calm',Image.fromarray(np.clip(a,0,255).round().astype('u1')))
# ---- the color that words on a plate are reckoned against: the brightest one that is really painted there (KitTests.NoPlateIsBrighterThanItsColorSays)
def brightest(name):
    a=np.asarray(Image.open(f'{OUT}/Pictures/{name}.png').convert('RGB'));h,w=a.shape[:2];q=a[h//8:h*7//8,w//3:w*2//3].reshape(-1,3);v=q/255;v=np.where(v<=.04045,v/12.92,((v+.055)/1.055)**2.4)@np.array([.2126,.7152,.0722]);return hexs(q[v.argmax()])
for n in HUE: PLATE[n]=max((brightest('row-'+n),brightest('panel-'+n)),key=lum)
PLATE.update(raised=brightest('popup-raised'),title=max((brightest('title-title'),brightest('pill-title')),key=lum),tab=brightest('tab-tab'),card=brightest('card-waiting'),well=brightest('pill-well'),bar=brightest('row-bar'))
# ---- colors and letters
F=OUT+'/look.json';L=json.load(open(F));C=L['color']
def col(n,h,alpha=None):
    alpha=alpha if alpha is not None else (C.get(n,{}).get('$value') or {}).get('alpha') if isinstance(C.get(n,{}).get('$value'),dict) else alpha
    C[n]={'$value':{'colorSpace':'srgb','components':[round(float(x),4) for x in hexc(h)/255],'hex':h,**({'alpha':alpha} if alpha is not None else {})}}
for n,h in dict(HUE,night='#0F1118',well='#12141C',bar_ground='#13161E',raised='#333B55',title='#3B4565',tab='#39435F',button='#4468D2',edge='#8B90A2',off='#6E717D',offText='#D9DBE3',quiet='#D5D9E4',bone='#565B6C',faded='#B4B8C6',
    outline='#0B0A12',shade='#0B0A12',onMain='#2A1405',onChosen='#FFE9A8',gain='#7DF0A8',hp='#8BE79A',atk='#FF9A86',**{'def':'#8CC6FF'},**{'plate_'+k:v for k,v in PLATE.items()}).items(): col(n,h)
col('scrim','#07080D',.78)
PAGE=dict(units='UnitsPage UnitListPage GridPage GrowPage UnitGrowPage UnitPage EnhancePage EvolvePage BreakPage MaterialPage AutoSettingsPage ColumnPage AutoSellPage',
 equip='EquipPage ColumnsPage ItemPage ItemGridPage ItemListPage ItemGrowPage ItemEnhancePage ItemBreakPage SellPage WearPage ForgePage ExchangePage TownPage ItemsPage',
 shop='ShopPage MoneyShopPage MyPurchasesPage OnePurchasePage SpendingLimitPage',
 summon='SummonPage BannerView StagePage PosterPage MovesPage ValuesPage',
 quests='HomePage MapPage ChapterPage ExploringPage StageListPage StoryListPage DailyListPage EventListPage GiantListPage ModePage PreparePage MissionsPage LoginRewardsPage AfterPage EndPage ResultPage DropsPage SumPage SessionPage',
 fight='RaidPage LevelsPage ArenaPage ArenaEndPage ArenaRankingPage ArenaTeamPage',
 people='SocialPage FriendsPage GuildPlacePage RoomPage DoorPage JoinPage OpenPage StrangerPage NewsPage StoryPage',
 panel='OptionsPage HelpPage SupportPage LicencesPage LicencePage PersonalDataPage DeletionPage PlayerPage LoginPage MoveAccountPage TwoAccountsPage EndLinksPage')
L['page']={'$description':'The color of the rows and boxes of each page, by the name of its class: one for each kind of page. KitTests.EachKindOfPageHasAColor',**{p:{'$value':'{color.%s}'%('panel' if k=='panel' else 'hue_'+k)} for k,ps in PAGE.items() for p in ps.split()}}
for n,(a,b) in SL.items():
    L['slice'][n]={'$value':{'value':a,'unit':'px'}};L['sliceDown'].pop(n,None)
    if b!=a: L['sliceDown'][n]={'$value':{'value':b,'unit':'px'}}
# Four roles: title 64 and 54, button 44, text 38, small 32 and 30 (30 goes when the pages are laid out again, point 4 of T-250). What is to be read has the lighter weight, 600; a value is as large as the text and stronger, 700.
Z=L['size']
for n,v in dict(title=64,section=54,big=54,button=44,tab=44,number=38,body=38,label=32,smallest=30).items(): Z[n]['$value']['value']=v
R=L['role']
for n in 'body label quiet small smallQuiet mainSmall buttonSmall onStar rule'.split(): R[n]['$value']['fontWeight']=600
for n in 'number low gain full'.split(): R[n]['$value']['fontWeight']=700
for n in ('main','mainSmall'): R[n]['$extensions']['game.uikit']={'color':'onMain'} # dark on gold, in a fight too, whose words have no boxes
R['label']['$extensions']['game.uikit']['color']='quiet';R['tabOn']['$extensions']['game.uikit']['color']='chosen'
for n in ('hp','atk','def'): R[n]=json.loads(json.dumps(R['number']));R[n]['$extensions']['game.uikit']['color']=n
for n,v in dict(text=3,word=5,shadow=3).items(): L['outline'][n]['$value']['value']=v
json.dump(L,open(F,'w'),indent=1)
