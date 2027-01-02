# The calm finish of the kit (T-250): three tiers of frames in one family of metal (metal.py), one dark plate for all rows, a color of its own for each kind of page as an accent, four roles of letters.
#   python3 calm.py            paints over the plates that look.py has made, and writes colors, slices and letters into look.json
# look.py calls it at its end, so a full run gives the same. It needs what kit.py needs and the pictures of art-src/units/menu (Git LFS).
# No model is asked and nothing is fetched: plates are drawn here, signs, scenes, the ring and the stone are cut out of pictures that are ours already.
# A second run gives the same files: nothing is read that it writes, but for look.json, whose values it sets and does not change step by step.
import io,json,math,os,subprocess,sys;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from kit import *
ROOT=os.path.abspath(os.path.dirname(os.path.abspath(__file__))+'/../../../../..')
OUT=os.environ.get('LOOK_OUT') or ROOT+'/client/Assets/Art/UiKit/Resources/Looks/Plain'
SL={}
def save(name,im,sl=None):
    im.save(f'{OUT}/Pictures/{name}.png',optimize=True)
    if sl is not None: SL[name]=sl if isinstance(sl,tuple) else (sl,sl)
from metal import *
# Gold shines at one place of a page: where it says "press here", and round what is chosen. Everything else is steel, bronze or iron, and quiet.
PLATE={}
DARK=lambda c,k=1.0:[(0,mix(c,'#000000',.55*k)),(.5,mix(c,'#000000',.45*k)),(1,mix(c,'#000000',.30*k))]
GILT=.43 # gold has dark letters on it: pressed it may not get darker than they can stand (4.5 to 1)
def button(n,a,b_,c,rim,plate_=None,**k):
    """A painted surface without any cut across it, a bevelled rim, a shadow under it. Pressed: no shadow, darker, and it lies lower."""
    st=[(0,a),(.5,b_),(1,c)];k={'width':4.4,'drop':5,'c':11,**k};sl=k.pop('sl',24);dim=k.pop('dim',1.0);save(n,slab(96,96,st,rim,light_=.10,**k),sl)
    d=slab(96,92,DARK(b_,dim),rim,down=True,**{**k,'drop':0});o=Image.new('RGBA',(96,96));o.alpha_composite(d,(0,4));save(n+'_down',o,sl)
GLASS=dict(button=('#37507C','#2A3E63','#1D2C4A'),danger=('#A83229','#85231D','#5E1613'),physical=('#A1421F','#7E3016','#57200F'),heal=('#37507C','#2A3E63','#1D2C4A'),support=('#37507C','#2A3E63','#1D2C4A'))
for n,(a,b_,c) in GLASS.items(): button('button-'+n,a,b_,c,STEEL if n in('button','support','heal') else BRONZE)
button('button-chosen','#37507C','#2A3E63','#1D2C4A',GOLD)
button('main-main','#FFDC78','#F5B544','#DC8E22',GOLD,width=5,grain=3,sheen=.05,dim=GILT)
# The one main call: the same metal goes on into two end pieces. They are its frame, so nothing reaches over its place.
def ends(w,h): return [(25,0),(w-25,0),(w-9,h*.30),(w,h*.5),(w-9,h*.70),(w-25,h),(25,h),(9,h*.70),(0,h*.5),(9,h*.30)]
def call(down):
    w,h=240,132;drop=0 if down else 6;st=[(0,'#FFE08A'),(.45,'#F8BC4C'),(1,'#DA8A20')] if not down else DARK('#F0A838',GILT)
    o=slab(w,h-(4 if down else 0),st,GOLD,width=6.5,drop=drop,poly=ends,grain=3,light_=.16,down=down,sheen=.05);hh=h-drop-(4 if down else 0);W,H=w*S,o.height*S;p=Image.new('RGBA',(W,H))
    for side in (0,1):
        X=(lambda x:x*S) if not side else (lambda x:(w-x)*S);inner=[(X(x),y*S) for x,y in ((31,9),(50,9),(58,hh*.5),(50,hh-9),(31,hh-9),(16,hh*.68),(9.5,hh*.5),(16,hh*.32))]
        m=mask(W,H,inner,ss=2);lay(p,stuff(W,H,[(0,'#7A4A14'),(.5,'#5C340C'),(1,'#3E2207')],3,5),m);bevel(p,m,0,3.6*S,GOLD,down=down)
        leaf=[(X(x),y*S) for x,y in ((18,hh*.5),(36,hh*.24),(44,hh*.5),(36,hh*.76))];m=mask(W,H,leaf,ss=2);lay(p,solid(W,H,'#B57A28'),m);bevel(p,m,0,9*S,GOLD,down=down)
    o.alpha_composite(p.resize((w,o.height),Image.LANCZOS));r=Image.new('RGBA',(w,h));r.alpha_composite(o,(0,4 if down else 0));return r
save('call-main',call(False),(62,0));save('call-main_down',call(True),(62,0))
# gray ones, for a color of another look and for what is off
SIL=[(0,'#2A2A2E'),(.4,'#6A6A72'),(.7,'#A6A6AE'),(1,'#E4E4EA')]
for n in ('button','main'):
    button(n,'#B8B8B8','#A2A2A2','#868686',SIL,sl=20);save(n+'_flat',slab(96,96,[(0,'#A0A0A0'),(1,'#8C8C8C')],SIL,width=2.4,grain=1,well=.2),20)
# ---- rows, boxes, tabs. One dark and slightly warm plate for all pages: the color of a page is the strip at the left end of a row, and its title
HUE=dict(panel='#7E879C',hue_units='#1F93A3',hue_equip='#5A9C4A',hue_shop='#BC4C8C',hue_summon='#8B5CE6',hue_quests='#4A78E0',hue_fight='#CC4036',hue_people='#35AC94')
ROW=[(0,'#3F3733'),(.5,'#2F2926'),(1,'#1F1B18')]
def row(strip,dim=1.0):
    def between(b):
        if strip is None: return
        W,H=b.size;c=toned(strip,min(lum(strip),.36)*dim);b.alpha_composite(grad(round(11.5*S),H,[(0,mix(c,'#FFFFFF',.22)),(.5,c),(1,mix(c,'#000000',.42))]));b.alpha_composite(solid(round(1.2*S),H,'#0B0908'),(round(11.5*S),0))
        g=np.zeros((H,W,4),'u1');g[...,:3]=rgb(c);x=np.linspace(0,1,W)[None];g[...,3]=(8+84*np.clip(1-x*1.35,0,1)**1.7)*dim;b.alpha_composite(Image.fromarray(g),(0,0));b.alpha_composite(grad(round(11.5*S),H,[(0,mix(c,'#FFFFFF',.22)),(.5,c),(1,mix(c,'#000000',.42))]))
    return slab(192,160,[(s,mix(c,'#000000',1-dim if dim<1 else 0)) for s,c in ROW],IRON,width=2.2,c=9,between=between,grain=.7,light_=.10,well=.42,sheen=.16)
STRIPS=dict(heal='#2FB47E',title='#7E879C',button='#4A78E0',danger='#E0463A',support='#E8A62E',chosen='#FFD460')
for n,c in {**HUE,**STRIPS}.items(): save('row-'+n,row(c),24)
save('row',row(HUE['panel']),24);save('row-bar',row(None),24);save('row-off',row('#5C5F68',.72),24)
WELL=[(0,'#211D1A'),(1,'#161311')]
pane=slab(128,128,WELL,IRON,width=2.2,c=10,grain=.7,well=.7)
for n in ('panel','panel-bar',*['panel-'+k for k in HUE],*['panel-'+k for k in STRIPS]): save(n,pane,24)
# In these two colors it is another plate and no tint (T-272): a tint on a plate that is dark already leaves plain black. Sunk in, for the drawer of a room, and dull, for what cannot be used.
DULL=[(0,'#15161A'),(.4,'#33363D'),(.7,'#5A5E68'),(1,'#7E838E')]
save('panel-well',slab(128,128,[(0,'#0C0A09'),(.45,'#181411'),(1,'#201B18')],IRON,width=2.2,c=10,grain=1.6,well=.9,sheen=0,light_=.10),24)
save('panel-off',slab(128,128,[(0,'#202227'),(1,'#1A1C20')],DULL,width=2.2,c=10,grain=.7,well=.5),24)
# The frame of a window and of a large panel: two bars of gold with engraved iron between them.
def window(w,h,a_=4.6,b_=7,c_=2.6):
    """a_, b_, c_: how wide the outer gold, the iron and the inner gold are."""
    W,H=w*S,h*S;o=Image.new('RGBA',(W,H));m=mask(W,H,cutc(w*S,h*S,0,20*S),ss=2);lay(o,solid(W,H,INK),m);lay(o,stuff(W,H,[(0,'#40372F'),(1,'#1E1916')],3,4),inside(m,1.5*S))
    i=1.5+a_;bevel(o,m,1.5*S,a_*S,GOLD);bevel(o,m,i*S,b_*S,IRON,flat=.55);i+=b_
    d=depth(m)[0];cut=np.clip(1-np.abs(d-(i-b_*.5)*S)/(.8*S),0,1);lay(o,solid(W,H,'#000000'),Image.fromarray((cut*150).astype('u1')));cut=np.clip(1-np.abs(d-(i-b_*.5+1.3)*S)/(.7*S),0,1);lay(o,solid(W,H,'#D9B36A'),Image.fromarray((cut*90).astype('u1')))
    bevel(o,m,(i-.1)*S,c_*S,GOLD);n=inside(m,(i+c_+.3)*S);lay(o,stuff(W,H,[(0,'#332C27'),(.35,'#272220'),(1,'#1A1715')],2.6,6),n);a=np.asarray(n).astype('f4')
    for dy,bl,k in ((6,5,.75),(-2,3,.35)):
        up=cv2.GaussianBlur(cv2.warpAffine(a,np.float32([[1,0,0],[0,1,dy*S]]),(W,H)),(0,0),bl*S);lay(o,solid(W,H,'#000000'),Image.fromarray((a*(255-up)/255*k).clip(0,255).astype('u1')))
    return o.resize((w,h),Image.LANCZOS)
win=window(256,256)
for n in ('popup','popup-raised'): save(n,win,44)
save('window',window(256,256,3.4,2.6,1.7),40) # round a large panel, whose rows begin close to its edge
TAB=[(0,'#333D50'),(.5,'#28303F'),(1,'#1D2330')]
for n in ('tab','tab-tab'): save(n,slab(96,96,TAB,STEEL,width=2.4,c=9,drop=3,grain=2),24)
save('tab-tab_down',slab(96,96,DARK('#28303F'),STEEL,width=2.4,c=9,down=True,grain=2),24)
LIT=[(0,'#38568B'),(.5,'#2F4A77'),(1,'#243C66')]
def lit_(b): # the rim of gold shines into it, strongest along the edge
    W,H=b.size;y,x=np.mgrid[0:H,0:W];e=np.minimum(np.minimum(x,W-x),np.minimum(y,H-y))/(S*17);a=np.zeros((H,W,4),'u1');a[...,:3]=rgb('#FFC24A');a[...,3]=np.clip(1-e,0,1)**1.5*150;b.alpha_composite(Image.fromarray(a))
for n in ('tab_on','tab_on-chosen'): save(n,slab(96,96,LIT,GOLD,width=2.2,c=9,grain=1,light_=.2,between=lit_),30)
EL=dict(fire='#FF5A36',water='#3FA0FF',earth='#3CCB6C',light='#FFCF4A',dark='#AE66FF')
def tint(c): return [(0,mix(c,'#000000',.86)),(.35,mix(c,'#000000',.52)),(.6,c),(.85,mix(c,'#FFFFFF',.45)),(1,mix(c,'#FFFFFF',.8))]
CELL=[(0,'#2C2623'),(1,'#151210')]
for n,c in EL.items(): save('card-element_'+n,slab(96,96,CELL,tint(c),width=3.6,c=9,grain=2),24)
save('card',slab(96,96,CELL,IRON,width=2.6,c=9,grain=2),24);save('card-waiting',slab(96,96,CELL,[(s,mix(c,'#000000',.45)) for s,c in IRON],width=2.4,c=9,grain=2),24)
for n,c in dict(physical='#B5411F',magic='#6E3AC0',defense='#2A68B4',heal='#1F8560',support='#B57A1E').items():
    save('item-'+n,slab(96,96,[(0,toned(c,.095)),(.5,toned(c,.055)),(1,toned(c,.028))],tint(toned(c,.20)),width=2.8,c=9,light_=.08),24)
save('item',slab(96,96,[(0,'#37507C'),(1,'#1D2C4A')],STEEL,width=2.8,c=9),24)
def ring_of_gold():
    w=112;W=w*S;o=Image.new('RGBA',(W,W));m=mask(W,W,cutc(W,W,0,16*S),ss=2);lay(o,solid(W,W,INK),m);bevel(o,m,1*S,5.6*S,GOLD);a=np.asarray(o).copy();a[...,3]=np.minimum(a[...,3],255-np.asarray(inside(m,7.4*S)));return Image.fromarray(a).resize((w,w),Image.LANCZOS)
save('edge_chosen',ring_of_gold(),26)
# ---- names, titles, flags
arrow=lambda w,h:[(46,0),(w,0),(w,h),(46,h),(0,h/2)]
for n in ('back','back-button'):
    save(n,slab(156,110,[(0,'#37507C'),(.5,'#2A3E63'),(1,'#1D2C4A')],STEEL,width=4.4,drop=5,poly=arrow,light_=.10),(52,0));d=slab(156,106,DARK('#2A3E63'),STEEL,width=4.4,poly=arrow,down=True);o=Image.new('RGBA',(156,110));o.alpha_composite(d,(0,4));save(n+'_down',o,(52,0))
    save(n+'_flat',slab(156,110,[(0,'#55575E'),(1,'#43454C')],SIL,width=2.4,poly=arrow),(52,0))
slant=lambda w,h:[(-12,0),(w,0),(w-42,h),(-12,h)]
def ribbon_of(c): return [(0,toned(c,.124)),(.5,toned(c,.086)),(1,toned(c,.046))]
for n,c in {'title':HUE['panel'],**{'title-'+k:v for k,v in HUE.items()},'title-title':HUE['panel']}.items():
    save(n,slab(160,84,ribbon_of(c),BRONZE,width=3.6,poly=slant,grain=3),(60,0))
for n in ('title_down','title-title_down'): save(n,slab(160,84,DARK('#3E4658'),BRONZE,width=3.6,poly=slant,down=True),(60,0))
points=lambda w,h:[(20,0),(w-20,0),(w,h/2),(w-20,h),(20,h),(0,h/2)]
save('band_points',slab(120,52,[(0,'#F4F4F4'),(1,'#B0B0B0')],SIL,width=2,poly=points,grain=1,well=.15),(34,0))
FLAG=dict(danger='#C2382E',support='#8A5A10',heal='#1F8560',title='#4B5570',off='#4A4D56',physical='#B5411F',defense='#2A68B4',magic='#6E3AC0')
for k,c in FLAG.items():
    st=[(0,toned(c,min(lum(c),.13))),(1,toned(c,.05))];save('band_points-'+k,slab(120,52,st,BRONZE,width=2.2,poly=points,grain=2,well=.3),(34,0))
    if k not in ('title','off'): save('ribbon-'+k,slab(64,44,st,BRONZE,width=2,c=8,grain=2,well=.3),16)
save('ribbon',slab(64,44,[(0,'#F4F4F4'),(1,'#B0B0B0')],SIL,width=2,c=8,grain=1,well=.15),16)
for n,st,rim,k in (('pill-well',[(0,'#0D0B0A'),(1,'#1D1917')],IRON,{}),('pill-title',ribbon_of(HUE['panel']),BRONZE,{}),('pill-chosen',LIT,GOLD,{}),('pill',[(0,'#B4B4B4'),(1,'#929292')],SIL,dict(grain=1)),('pill_down',[(0,'#6A6A6A'),(1,'#848484')],SIL,dict(grain=1,down=True))): save(n,slab(72,72,st,rim,width=2.4,c=16,**k),24)
for k in ('physical','support','defense','heal','magic'): c=FLAG[k];save('pill-'+k,slab(72,72,[(0,toned(c,min(lum(c),.13))),(1,toned(c,.05))],BRONZE,width=2.2,c=16),24)
save('bar',slab(40,28,[(0,'#080706'),(1,'#1C1816')],IRON,width=1.8,c=6,out=1,grain=1),(12,0))
# the buttons of the team page (T-218): the same three steps as everywhere
for n,st,rim in (('_main',('#37507C','#2A3E63','#1D2C4A'),STEEL),('',('#37507C','#2A3E63','#1D2C4A'),STEEL),('_quiet',('#333D50','#28303F','#1D2330'),STEEL)):
    st=[(0,st[0]),(.5,st[1]),(1,st[2])];w_=4.4 if n!='_quiet' else 2.4;save('button-console'+n,slab(140,120,st,rim,width=w_,drop=5,light_=.1),30);d=slab(140,116,DARK(st[1][1]),rim,width=w_,down=True);o=Image.new('RGBA',(140,120));o.alpha_composite(d,(0,4));save('button-console'+n+'_down',o,30)
# ---- round buttons
circle=lambda w,h:[(w/2+w/2*math.cos(a*math.pi/90),h/2+h/2*math.sin(a*math.pi/90)) for a in range(180)]
def ring2(o,k,drop,rim,down=False):
    """Round the iron a bar of brighter metal, and a thin one of bronze inside, with four rivets: a ring that holds a glass."""
    S_=3;W,H=k*S_,o.height*S_;p=Image.new('RGBA',(W,H));m=mask(W,H,circle(W,H-drop*S_),ss=1);bevel(p,m,2.4*S_,k/46*S_,rim,down=down);bevel(p,m,(2.4+k/46+k/17-.5)*S_,k/78*S_,BRONZE if rim is not SIL else SIL,down=down)
    r=k/2-2.4-k/46-k/34;q=ImageDraw.Draw(p)
    for a in (45,135,225,315):
        x,y=(k/2+r*math.cos(math.radians(a)))*S_,((o.height-drop)/2+r*math.sin(math.radians(a)))*S_;z=k/62*S_
        for f,c in ((1.25,'#0B0908'),(1,rim[2][1]),(.55,rim[3][1])): q.ellipse((x-z*f,y-z*f-(1-f)*z*.5,x+z*f,y+z*f-(1-f)*z*.5),fill=c)
    o.alpha_composite(p.resize((k,o.height),Image.LANCZOS));return o
def disc(name,size,body,rim=STEEL,down=True):
    k=round(size*.92)
    def put_(i,y=0): o=Image.new('RGBA',(size,size));o.alpha_composite(i,((size-k)//2,(size-k)//2+y));return o
    global S
    import metal;keep=metal.S;metal.S=2
    try:
        save(name,put_(ring2(slab(k,k,None,IRON,width=k/17,drop=round(k/40),poly=circle,body=body,out=2.4+k/46,well=.75),k,round(k/40),rim)),0)
        if down: save(name+'_down',put_(ring2(slab(k,k-round(k/40),None,IRON,width=k/17,poly=circle,body=shade(body,.5),out=2.4+k/46,down=True),k,0,rim,True),round(k/40)),0)
    finally: metal.S=keep
def orb(a,b_,c): w=400;o=stuff(w,w,[(0,a),(.5,b_),(1,c)],2.5,9);o.alpha_composite(light(w,w,.5,.36,.5,.42,mix(a,'#FFFFFF',.3),.42));return o
for k in ('button','support','heal','main'): disc('disc-'+k,400,orb(*(GLASS[k] if k!='main' else ('#FFDC78','#F5B544','#DC8E22'))),STEEL if k!='main' else GOLD)
gray=grad(400,400,[(0,'#BDBDBD'),(1,'#868686')]);disc('disc',360,gray,SIL);disc('disc_flat',360,grad(400,400,[(0,'#9C9C9C'),(1,'#8C8C8C')]),SIL,down=False)
q=shade(cover(raw('scene_quests'),692,692,.5,.42,1.30).convert('RGBA'),1.12);q.alpha_composite(light(692,692,.5,.67,.42,.17,'#0A0B12',.75));disc('disc-map',692,q,GOLD)
# The ring of the one main call, when it is round: the painted ring with its four gems, thinner, open in its middle.
def thin(im,keep):
    a=np.asarray(im.convert('RGBa'));n=a.shape[0];y,x=np.mgrid[0:n,0:n].astype('f4');dx,dy=x-n/2+.5,y-n/2+.5;r=np.hypot(dx,dy)/(n/2);src=np.where(r>keep,1-(1-r)*((1-.555)/(1-keep)),r*.555/keep);k=src/np.maximum(r,1e-6)
    return Image.fromarray(cv2.remap(a,n/2-.5+dx*k,n/2-.5+dy*k,cv2.INTER_AREA),'RGBa').convert('RGBA')
save('jewel_round',premul(thin(premul(trim(key(raw('frame_a_round'))),(1000,1000)),.80),(760,760)),0)
# ---- the stone at the top of a window, from the painted square frame
def stone():
    f=key(raw('frame_a_square'));w,h=f.size;c=np.asarray(f.crop((int(w*.445),0,int(w*.555),int(h*.20)))).copy();H,W=c.shape[:2];y,x=np.mgrid[0:H,0:W]
    c[...,3]=np.where(np.abs(x-W/2)/(W*.5)+np.abs(y-H*.52)/(H*.48)>1.02,0,c[...,3]);return trim(Image.fromarray(c))
save('jewel_stone',fit(stone(),120,160),0)
# ---- painted buttons: the scene stays, the frame is one line
def scene(n,w,h,cx,cy,z,dark,up):
    i=shade(cover(no_bell(raw('scene_town')) if n=='town' else raw('scene_'+n),w,h,cx,cy,z).convert('RGBA'),up);i.alpha_composite(light(w,h,.5,.5,.62,.5,'#07080D',min(1,dark+.25)))
    y=np.linspace(0,1,h)[:,None];a=np.zeros((h,w,4),'u1');a[...,:3]=(12,9,8);a[...,3]=150*np.clip((y-.5)/.5,0,1);i.alpha_composite(Image.fromarray(a));return i
def big(name,sc,w,h,cx,cy,z,dark,up):
    b=scene(sc,w*2,h*2,cx,cy,z,dark,up);import metal;keep=metal.S;metal.S=2
    try:
        k=dict(width=8.4,c=20,out=2.4);save(name,slab(w*2,h*2,None,BRONZE,body=b,drop=8,well=.7,**k),0);d=slab(w*2,h*2-8,None,BRONZE,body=shade(b,.5),down=True,**k);o=Image.new('RGBA',(w*2,h*2));o.alpha_composite(d,(0,8));save(name+'_down',o,0)
    finally: metal.S=keep
big('button-check','missions',290,126,.5,.35,1.0,.05,2.0);big('button-arena','arena',353,160,.5,.0,1.12,.30,1.7);big('button-boots','exploring',360,160,.9,.12,1.25,.30,1.6);big('button-home','town',353,162,.5,.12,1.18,.30,1.7);big('button-friend','join',360,162,.5,.25,1.15,.40,1.15)
def archp(i):
    o=[]
    for t in np.linspace(0,1,40): a=math.pi*(1-t);o.append((446+(434-i*1.05)*math.cos(a),298-i-(292-1.9*i)*math.sin(a)**.62))
    return o
b=shade(cover(raw('scene_raid'),892,300,.95,.22,1.12).convert('RGBA'),1.5);b.alpha_composite(light(892,300,.44,.55,.34,.42,'#07080D',.7))
import metal;metal.S=2
arp=lambda w,h:[(x,y*h/300) for x,y in archp(0)]
for n,b_,r_ in (('arch-danger',b,BRONZE),('arch',gray,SIL)): save(n,slab(892,300,None,r_,body=b_,poly=arp,width=8.4,out=2.4,well=.7),0);save(n+'_down',slab(892,300,None,r_,body=shade(b_,.5),poly=arp,width=8.4,out=2.4,down=True),0)
save('arch_flat',slab(892,300,None,SIL,body=shade(gray,.8),poly=arp,width=5,out=2.4),0)
# ---- the six tabs: a dark cell with the painted sign, lit from behind in a whisper of its color
S1=parts(key(raw('signs_1')));S4=parts(key(raw('signs_4')));A=dict(zip('house helmet swords chest bell book gift scroll bag'.split(),S1));A.update(dict(zip('portal house coin helmet'.split(),S4)))
def tab(name,sign,c,on=False):
    w,h=352,368;e=stuff(w,h,[(0,mix(c,'#12100E',.50)),(.55,mix(c,'#12100E',.70)),(1,'#14110F')] if not on else LIT,3,8);e.alpha_composite(light(w,h,.5,.42,.62,.5,c if not on else '#FFE2A0',.65 if not on else .7));s=fit(A[sign],300,272);t=Image.new('RGBA',(w,h));shadow(t,s,26,20,9,.9,8);e.alpha_composite(t)
    y=np.linspace(0,1,h)[:,None];a=np.zeros((h,w,4),'u1');a[...,:3]=(12,9,8);a[...,3]=225*np.clip((y-.58)/.30,0,1);e.alpha_composite(Image.fromarray(a));k=dict(c=18,out=2.4,width=6 if not on else 3.4,well=.6)
    save(name,slab(w,h,None,BRONZE if not on else STEEL,body=e,**k),0)
    if not on: save(name+'_down',slab(w,h,None,BRONZE,body=shade(e,.55),down=True,**k),0)
for n,s,c in (('home','house','#2F8F78'),('units','helmet','#3E7EA8'),('equip','swords','#A04444'),('shop','chest','#4F9A5E'),('summon','portal','#8A5AD8'),('book','book','#7C86A8')):
    tab('tab-'+n,s,c);tab('tab_on-'+n,s,c,True)
tab('tab_on-target_all','house','#2F8F78',True)
# ---- the bars at the top and the foot: nearly black, one line of gold
sky=raw('home_heroes')
def still(im,k): a=np.asarray(im.convert('RGB')).astype('f4');g=a@np.array([.3,.59,.11],'f4');a=g[...,None]*.35+a*.65;return Image.fromarray(np.clip(a*k+np.array([5,3,2]),0,255).astype('u1')).convert('RGBA')
def bartop(name,E,lines):
    W,H=2160,730;o=grad(W,H,[(0,'#0E0C0B'),(.6,'#1D1916'),(1,'#2A2420')]);t=still(cover(sky.crop((0,0,1536,620)),W,H),.8);t.putalpha(125);o.alpha_composite(t)
    a=np.zeros((H,W,4),'u1');a[...,:3]=(7,8,13);a[...,3]=np.clip(1-np.linspace(0,1,H)[:,None]*2.0,0,1)*190;o.alpha_composite(Image.fromarray(a));o.alpha_composite(light(W,H,.5,.72,.2,.42,'#C8803A',.30))
    out=Image.new('RGBA',(W,H));low=lambda i:[(-9,-9),(W+9,-9),(W+9,E-i),(1400+i*.4,E-i),(1310+i*.2,730-i),(850-i*.2,730-i),(760-i*.4,E-i),(-9,E-i)]
    for i,g in ((0,[(0,INK),(1,INK)]),(3,[(0,'#F2C865'),(.94,'#F2C865'),(1,'#A06E28')]),(8.5,[(0,INK),(1,INK)])): lay(out,grad(W,H,g),mask(W,H,low(i),2))
    lay(out,o,mask(W,H,low(11),2));d=ImageDraw.Draw(out)
    for x0,x1 in ((0,850),(1300,W)) if lines else ():
        for y,c in ((485,'#07080D'),(487,'#4A4536'),(489,'#07080D')): d.line([(x0,y),(x1,y)],fill=c,width=2)
    save(name,out,0)
bartop('bar_top',690,True);bartop('bar_top-bar',690,True);bartop('bar_top-panel',720,False)
w,h=1080,592;o=grad(w,h,[(0,'#2A2420'),(.3,'#1D1916'),(1,'#100E0C')]);t=still(cover(sky.crop((0,0,1536,560)),w,h),.7);t.putalpha(60);o.alpha_composite(t);d=ImageDraw.Draw(o)
for y0,cs in ((0,[INK,INK,'#FFE9A8','#E0B256','#A06E28',INK,INK]),(h-5,[INK,'#4A4536','#4A4536',INK,INK])):
    for k,c in enumerate(cs): d.line([(0,y0+k),(w,y0+k)],fill=c)
a=np.zeros((h,w,4),'u1');a[7:30,:,3]=np.linspace(150,0,23)[:,None];o.alpha_composite(Image.fromarray(a));metal.S=4;save('bar_bottom',o,20);save('bar_bottom-bar',o,20)
# ---- the ground behind everything that is to be read: the stones of Home, out of focus, nearly black and nearly without color, lit a little from above
W,H=720,1283;g=still(cover(sky,W,H),1).convert('RGB').filter(ImageFilter.GaussianBlur(5));a=np.asarray(g).astype('f4');l=a@np.array([.3,.59,.11],'f4');l=(l-cv2.GaussianBlur(l,(0,0),60))/46 # only its relief, no bright sky
y,x=np.mgrid[0:H,0:W];fall=.55+.45*np.exp(-((y/H-.22)/.30)**2)*np.exp(-((x/W-.5)/.55)**2);v=np.clip(22+10*np.clip(l,-1.4,1.8),6,46)*fall
a=v[...,None]*np.array([1.06,.98,.92],'f4')+np.random.default_rng(250).uniform(-.5,.5,(H,W,1));save('place_calm',Image.fromarray(np.clip(a,0,255).round().astype('u1')))
# ---- the color that words on a plate are reckoned against: the brightest one that is really painted there (KitTests.NoPlateIsBrighterThanItsColorSays)
def brightest(name):
    a=np.asarray(Image.open(f'{OUT}/Pictures/{name}.png').convert('RGB'));h,w=a.shape[:2];q=a[h//8:h*7//8,w//3:w*2//3].reshape(-1,3);v=q/255;v=np.where(v<=.04045,v/12.92,((v+.055)/1.055)**2.4)@np.array([.2126,.7152,.0722]);return hexs(q[v.argmax()])
PLATE.update(row=max((brightest('row-'+n) for n in HUE),key=lum),panel_=brightest('panel'),raised=brightest('popup-raised'),window=brightest('window'),tab=brightest('tab-tab'),card=brightest('card-waiting'),well=brightest('pill-well'),chosen=brightest('tab_on-chosen'),bar=max((brightest('bar_top-bar'),brightest('bar_bottom-bar')),key=lum))
for n in HUE: PLATE[n]=brightest('title-'+n)
PLATE['title']=max((brightest('title-title'),brightest('pill-title'),brightest('band_points-title')),key=lum)
for n in ('button','danger','physical','heal','support','defense','magic','off'): PLATE[n]=max((brightest(p+'-'+n) for p in ('button','band_points','ribbon','pill') if os.path.exists(f'{OUT}/Pictures/{p}-{n}.png')),key=lum)
# A pressed one has the shadow of its rim in its upper quarter, and its letters begin below that.
def darkest(name): a=np.asarray(Image.open(f'{OUT}/Pictures/{name}.png').convert('RGB'));h,w=a.shape[:2];return min((hexs(v) for v in np.unique(a[h//4 if name.endswith('_down') else h//8:h*7//8,w//3:w*2//3].reshape(-1,3),axis=0)),key=lum)
for k in ('main','main_down'): PLATE[k]=min(darkest('main-'+k),darkest('call-'+k),key=lum)
# ---- colors and letters
F=OUT+'/look.json';L=json.load(open(F));C=L['color']
def col(n,h,alpha=None):
    alpha=alpha if alpha is not None else (C.get(n,{}).get('$value') or {}).get('alpha') if isinstance(C.get(n,{}).get('$value'),dict) else alpha
    C[n]={'$value':{'colorSpace':'srgb','components':[round(float(x),4) for x in hexc(h)/255],'hex':h,**({'alpha':alpha} if alpha is not None else {})}}
for n,h in dict(HUE,night='#12100E',well='#151210',bar_ground='#171412',raised='#332C27',title='#5A6378',tab='#333D50',button='#4A78E0',edge='#8E8474',off='#6E717D',offText='#DDDAD4',quiet='#DAD4C8',bone='#5C544B',faded='#BDB5A6',
    outline='#0D0A09',shade='#0D0A09',onMain='#2A1405',onChosen='#FFF0C0',gain='#7DF0A8',hp='#8BE79A',atk='#FF9A86',**{'def':'#8CC6FF'},**{'plate_'+k:v for k,v in PLATE.items()}).items(): col(n,h)
col('scrim','#090706',.78)
PAGE=dict(units='UnitsPage UnitListPage GridPage GrowPage UnitGrowPage UnitPage EnhancePage EvolvePage BreakPage MaterialPage AutoSettingsPage ColumnPage AutoSellPage',
 equip='EquipPage ColumnsPage ItemPage ItemGridPage ItemListPage ItemGrowPage ItemEnhancePage ItemBreakPage SellPage WearPage ForgePage ExchangePage TownPage ItemsPage',
 shop='ShopPage MoneyShopPage MyPurchasesPage OnePurchasePage SpendingLimitPage',
 summon='SummonPage BannerView StagePage PosterPage MovesPage ValuesPage',
 quests='HomePage MapPage ChapterPage ExploringPage StageListPage StoryListPage DailyListPage EventListPage GiantListPage ModePage PreparePage MissionsPage LoginRewardsPage AfterPage EndPage ResultPage DropsPage SumPage SessionPage',
 fight='RaidPage LevelsPage ArenaPage ArenaEndPage ArenaRankingPage ArenaTeamPage',
 people='SocialPage FriendsPage GuildPlacePage RoomPage DoorPage JoinPage OpenPage StrangerPage NewsPage StoryPage',
 panel='OptionsPage HelpPage SupportPage LicencesPage LicencePage PersonalDataPage DeletionPage PlayerPage LoginPage MoveAccountPage TwoAccountsPage EndLinksPage')
L['page']={'$description':'The color of the rows and boxes of each page, by the name of its class: one for each kind of page. KitTests.EachKindOfPageHasAColor',**{p:{'$value':'{color.%s}'%('panel' if k=='panel' else 'hue_'+k)} for k,ps in PAGE.items() for p in ps.split()}}
for g in ('slice','sliceDown'): # a picture that is gone has no line
    for n in [n for n in L[g] if not n.startswith('$') and not os.path.exists(f'{OUT}/Pictures/{n}.png')]: L[g].pop(n)
for n,(a,b) in SL.items():
    L['slice'][n]={'$value':{'value':a,'unit':'px'}};L['sliceDown'].pop(n,None)
    if b!=a: L['sliceDown'][n]={'$value':{'value':b,'unit':'px'}}
# Four roles: title 64 and 54, button 44, text 38, small 32, which is 11 points on a phone 375 wide. What is to be read has the lighter weight, 600; a value is as large as the text and stronger, 700.
Z=L['size']
for n,v in dict(title=64,section=54,big=54,button=44,tab=44,number=38,body=38,label=32,smallest=32).items(): Z[n]['$value']['value']=v
R=L['role']
for n in 'body label quiet small smallQuiet mainSmall buttonSmall onStar rule'.split(): R[n]['$value']['fontWeight']=600
for n in 'number low gain full'.split(): R[n]['$value']['fontWeight']=700
for n in ('main','mainSmall'): R[n]['$extensions']['game.uikit']={'color':'onMain'} # dark on gold, in a fight too, whose words have no boxes
R['label']['$extensions']['game.uikit']['color']='quiet';R['tabOn']['$extensions']['game.uikit']['color']='chosen'
for n in ('hp','atk','def'): R[n]=json.loads(json.dumps(R['label']));R[n]['$extensions']['game.uikit']['color']=n
for n,v in dict(text=3,word=5,shadow=3).items(): L['outline'][n]['$value']['value']=v
json.dump(L,open(F,'w'),indent=1)
subprocess.run([sys.executable,os.path.join(os.path.dirname(os.path.abspath(__file__)),'shine.py')],env={**os.environ,'LOOK_OUT':OUT},check=True) # the surfaces of T-282 over it
