# Surfaces that shine (T-282): enamel in the color of its page, lit at its upper edge and dark at its foot; glossy buttons with a hard band of light; tags, marks and a shield; the light of an element.
#   SHINE=bold|bolder python3 shine.py      paints over what calm.py has made. Needs what kit.py needs; everything is drawn here by code, nothing is asked or fetched.
# calm.py calls it at its end. By itself it may run only once after that: it paints the bars and the six tabs over what is there.
import json,math,os,sys;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from kit import *
import metal
from metal import *
ROOT=os.path.abspath(os.path.dirname(os.path.abspath(__file__))+'/../../../../..')
OUT=os.environ.get('LOOK_OUT') or ROOT+'/client/Assets/Art/UiKit/Resources/Looks/Plain'
MORE=os.environ.get('SHINE','bolder')=='bolder'
pick=lambda bold,bolder: bolder if MORE else bold
HARD=os.environ.get('BAND','soft')=='hard' # the edge of the band of light: one line, or a short soft step
SL={}
def save(name,im,sl=None):
    im.save(f'{OUT}/Pictures/{name}.png',optimize=True)
    if sl is not None: SL[name]=sl if isinstance(sl,tuple) else (sl,sl)
HUE=dict(panel='#4563D2',hue_units='#0FA0B8',hue_equip='#4FA637',hue_shop='#D43C93',hue_summon='#8A4CF0',hue_quests='#2F6BF0',hue_fight='#B01424',hue_people='#14B08E')
STRIPS=dict(heal='#1FBF7A',title='#3550C4',button='#2F6BF0',danger='#F0382C',support='#F0A020',chosen='#FFC63A')
def vivid(c,l):
    """As light as l, and as strong as the color can be there: first brighter, and only then with white."""
    v=hexc(c);return toned(hexs(v*255/max(v.max(),1)),l)
# The bolder one falls from a neighbor of its color: blue from cyan, red from orange, violet from pink.
HOT={'#4563D2':'#6C9CFF','#0FA0B8':'#28F0C8','#4FA637':'#C8E020','#D43C93':'#FF7AA8','#8A4CF0':'#F05CFF','#2F6BF0':'#14C4FF','#B01424':'#E8301E','#DC6A08':'#FFB81E','#2450D8':'#3C90FF','#14B08E':'#5CF08A','#3550C4':'#3C9CFF',
 '#7A3CF0':'#F05CFF','#1F78F0':'#14D4FF','#E8332A':'#FF5A3C','#F0641E':'#FFC020','#14A868':'#9CF03C','#E8901C':'#FFE03C','#F0382C':'#FF5A3C','#1FBF7A':'#9CF03C','#F0A020':'#FFE03C','#F0281E':'#FF5A3C','#F08A10':'#FFE03C','#12A860':'#9CF03C',
 '#4A6AC8':'#3CB4FF','#1F7BEA':'#14D4FF','#2F7BFF':'#14D4FF','#5A4BC0':'#A05CFF','#3A55B8':'#3C9CFF','#4257A0':'#5C9CFF','#1FA83C':'#B4F03C','#F0401E':'#FFB020'}
hot=lambda c: HOT.get(c,c) if MORE else c
def rim(c,k=1.0):
    """A bevel in the color of its plate, up to nearly white where it catches the light."""
    return [(0,mix(c,'#000000',.82)),(.3,mix(c,'#000000',.45)),(.58,mix(c,'#FFFFFF',.12*k)),(.82,mix(c,'#FFFFFF',.55*k)),(1,mix(c,'#FFFFFF',.88*k))]
def enamel(w,h,c,top,mid,foot,band=0.0,at=.47,edge=.5,line=.25,strip=None,inset=0,floor=.35):
    """The surface: two falls of one color with a hard step between them (band: how much light the upper half has more), a lit upper edge, a dark foot and a thin line of light inside of the rim."""
    W,H=w*S,h*S;y=np.linspace(0,1,H);fall=lambda a,b,t:hexc(vivid(c,a))*(1-t)+hexc(vivid(c,b))*t
    a=np.stack([hexc(vivid(hot(c),top))*(1-min(1,v/at))+hexc(vivid(c,mid))*min(1,v/at) if v<at else fall(mid,foot,(v-at)/(1-at)) for v in y]);g=np.zeros((H,W,4),'f4');g[...,:3]=a[:,None];g[...,3]=255
    if band: # glass: light on the upper half, and the lower one begins darker. So the band is seen and no word loses its contrast
        t=(y>=at).astype('f4') if HARD else np.clip((y-at+.07)/.14,0,1);t=t*t*(3-2*t);k=(band*(.55+.45*np.clip(1-y/at,0,1)**1.3)*(1-t))[:,None,None];q=(.30*t*np.clip(1-(y-at)/(1-at),0,1)**.8)[:,None,None]
        g[...,:3]=(g[...,:3]*(1-k)+255*k)*(1-q)
    i=Image.fromarray(g.clip(0,255).astype('u1'))
    if strip: i.alpha_composite(grad(round(13*S),H,[(0,mix(strip,'#FFFFFF',.55)),(.46,mix(strip,'#FFFFFF',.18)),(.47,strip),(1,mix(strip,'#000000',.45))]));i.alpha_composite(solid(round(1.4*S),H,mix(c,'#000000',.85)),(round(13*S),0))
    i.info=dict(edge=edge,line=line,floor=floor,c=c);return i
def plate(w,h,body,r,width,c=10,drop=0,poly=None,down=False,out=1.3,well=.12):
    """slab() with that surface, and on it what follows the edge: light under the upper rim, dark over the lower one, a thin line."""
    f=body.info
    def between(b):
        W,H=b.size;q=[(x*S,y*S) for x,y in (poly(w,h-drop) if poly else cutc(w,h-drop,0,c))];m=mask(W,H,q,ss=2);d,ox,oy=depth(m);i=(out+width+.7)*S
        small=poly is not None and h<60 or c==16;rim_,wide_=(.7,.8) if small else (1.1,1.5)
        def put(k,col): b.alpha_composite(Image.fromarray(np.dstack([np.full(d.shape+(3,),hexc(col),'f4'),k*255]).clip(0,255).astype('u1')))
        up=np.clip(-oy,0,1);low=np.clip(oy,0,1);t=(d-i)/S
        put(f['floor']*low*np.clip(1-t/9,0,1)**1.2,'#000000')
        if f.get('metal'): put(.80*(oy<-.5)*np.clip(1-np.abs(t+.4)/1.0,0,1),'#D6E6FA') # the line of metal over the whole width
        if not down: put(f['edge']*up*np.clip(1-np.abs(t-rim_)/wide_,0,1),'#FFFFFF')
        put(f['line']*np.clip(1-np.abs(t-5.2)/.75,0,1)*(.45+.55*up),mix(f['c'],'#FFFFFF',.7))
    return slab(w,h,None,r,body=body,width=width,c=c,drop=drop,poly=poly,down=down,out=out,well=.8 if down else well,between=between)
# slab() resizes the body first: the facts about it are kept by plate()
# ---- buttons
BUTTON=dict(magic='#7A3CF0',orange='#DC6A08',button='#2450D8',back=pick('#2E6FD0','#1F78F0'),danger='#E8332A',defense='#1F6CF0',physical='#F0641E',heal='#14A868',support='#DC6A08',chosen=pick('#2E6FD0','#1F78F0'),tab='#3A4E8C')
LT=(.36,.150,.27);BAND=pick(.05,.055)
GLOW=(.56,.285,.42) # orange is brown when it is darker. It is for what is special; an ordinary button is blue, quieter than the way back, so that the one of gold is found first. Words on a button are large letters, which 3 to 1 is enough for, and they have an outline
def button(name,c,r,w=96,h=96,sl=24,width=4.6,cut=11,poly=None,lights=LT,band=BAND,drop=6,frame=None):
    save(name,plate(w,h,glass(w,h,c,*lights),r,width,c=cut,drop=drop,poly=poly),sl)
    d=plate(w,h-4,enamel(w,h-4,c,.030,.040,.085,edge=0,line=0),r,width,c=cut,poly=poly,down=True);o=Image.new('RGBA',(w,h));o.alpha_composite(d,(0,4));save(name+'_down',o,sl)
EDGE=lambda c: PALE if MORE else rim(c)
BRIGHT=[(0,'#20304E'),(.3,'#6C86B4'),(.55,'#B9CCE8'),(.8,'#F1F6FF'),(1,'#FFFFFF')] # polished steel
RIM=pick(STEEL,BRIGHT)
PALE=[(0,'#4A2C08'),(.26,'#B98A3A'),(.5,'#F0D080'),(.75,'#FFF2C4'),(1,'#FFFFFF')] # lit gold: the rim of what can be pressed
def glass(w,h,c,top=.36,mid=.150,foot=.27,at=.40):
    """A button glows at its upper third and at its foot. Where the letters stand it is as dark as they need it (4.5 to 1)."""
    W,H=w*S,h*S;y=np.linspace(0,1,H);step=(lambda t:(t>=.5).astype('f4')) if HARD else (lambda t:np.clip(t,0,1)**2*(3-2*np.clip(t,0,1)))
    a=np.clip(y/(at-.10),0,1)[:,None];g=hexc(vivid(hot(c),top))*(1-a)+hexc(vivid(hot(c),top*.66))*a;k=step((y-at+.13)/.13)[:,None];m=np.clip((y-at)/(.84-at),0,1)[:,None];g=g*(1-k)+(hexc(vivid(c,mid))*(1-m)+hexc(vivid(c,mid*.80))*m)*k
    f=(np.clip((y-.86)/.10,0,1)**1.4)[:,None];g=g*(1-f)+hexc(vivid(hot(c),foot))*f
    b=np.zeros((H,W,4),'f4');b[...,:3]=g[:,None];b[...,3]=255;i=Image.fromarray(b.clip(0,255).astype('u1'));i.info=dict(edge=.95,line=0,floor=0,c=c);return i
for k in ('button','danger','physical','heal','support','magic','defense'): button('button-'+k,BUTTON[k],EDGE(BUTTON[k]),width=4.2,lights=GLOW if k=='support' else (.25,.118,.18) if k=='button' else LT)
button('button-chosen',BUTTON['chosen'],GOLD)
arrow=lambda w,h:[(46,0),(w,0),(w,h),(46,h),(0,h/2)]
for n in ('back','back-button'): button(n,BUTTON['back'],EDGE(BUTTON['back']),156,110,(52,0),4.2,poly=arrow)
# the one call: gold as before, with the same hard band
AMBER=pick(('#FFE99A','#FFCB52','#F0A02A','#D9831A'),('#FFF2B0','#FFC93C','#FF9A1C','#E06A0A'))
def gold(w,h,at=.48):
    a=grad(w*S,h*S,[(0,AMBER[0]),(at-(.004 if HARD else .07),AMBER[1]),(at+(.004 if HARD else .07),AMBER[2]),(.86,AMBER[3]),(1,mix(AMBER[3],AMBER[1],.5))]);a.info=dict(edge=.9,line=.5,floor=.25,c='#FFE08A');return a
def main_(name,w,h,sl,width,poly=None,c=11):
    save(name,plate(w,h,gold(w,h),GOLD,width,c=c,drop=6,poly=poly),sl);b=shade(gold(w,h-4),.72);b.info=dict(edge=0,line=.2,floor=.1,c='#FFE08A')
    d=plate(w,h-4,b,GOLD,width,c=c,poly=poly,down=True);o=Image.new('RGBA',(w,h));o.alpha_composite(d,(0,4));save(name+'_down',o,sl)
main_('main-main',96,96,24,5)
def ends(w,h): return [(25,0),(w-25,0),(w-9,h*.30),(w,h*.5),(w-9,h*.70),(w-25,h),(25,h),(9,h*.70),(0,h*.5),(9,h*.30)]
def call(down):
    w,h=240,132;main_('call-main',w,h,(62,0),6.5,poly=ends)
    for n in ('call-main','call-main_down'):
        o=Image.open(f'{OUT}/Pictures/{n}.png').convert('RGBA');dn=n.endswith('_down');y0=4 if dn else 0;hh=h-(4 if dn else 6);W,H=w*S,h*S;p=Image.new('RGBA',(W,H))
        for side in (0,1):
            X=(lambda x:x*S) if not side else (lambda x:(w-x)*S);inner=[(X(x),(y+y0)*S) for x,y in ((31,9),(50,9),(58,hh*.5),(50,hh-9),(31,hh-9),(16,hh*.68),(9.5,hh*.5),(16,hh*.32))]
            m=mask(W,H,inner,ss=2);lay(p,stuff(W,H,[(0,'#B0281C'),(.5,'#7E140E'),(1,'#4A0806')],2,5),m);bevel(p,m,0,3.6*S,GOLD,down=dn)
            leaf=[(X(x),(y+y0)*S) for x,y in ((18,hh*.5),(36,hh*.24),(44,hh*.5),(36,hh*.76))];m=mask(W,H,leaf,ss=2);lay(p,solid(W,H,'#E8A838'),m);bevel(p,m,0,9*S,GOLD,down=dn)
        o.alpha_composite(p.resize((w,h),Image.LANCZOS));save(n,o,(62,0))
call(False)
# ---- rows and boxes. A row has a head in the strong color with the relief of our own stone in it, and under it a darker field that lets a little through, for what is small
def dull(c,k): v=hexc(c);return hexs(v*(1-k)+np.full(3,float(v@np.array([.2126,.7152,.0722])))*k)
sky=np.asarray(raw('home_heroes').convert('L')).astype('f4')
def relief(W,H,wide,high):
    """The stones of Home without their light: how much brighter or darker each point is, -1 to 1. wide, high: how large it stands on the screen."""
    h_,w_=sky.shape;k=min(w_/wide,h_*.5/high);p=sky[int(h_*.98-high*k):int(h_*.98),int((w_-wide*k)/2):int((w_+wide*k)/2)];p=cv2.resize(p,(W,H),interpolation=cv2.INTER_AREA);p=p-cv2.GaussianBlur(p,(0,0),W/24);return np.clip(p/(2.2*p.std()+1e-3),-1,1)
STEEL_='#24406C' # one family for bodies, frames, heads, feet and grounds: dark blue steel. The color of a page stands only in the bands and in the title
LINE=[(0,'#060A12'),(.32,'#16233A'),(.55,'#3E5C86'),(.78,'#9DB6D6'),(1,'#EAF3FF')] # the one edge of everything that is no button: a thin light line above, dark below
BEVEL=[(0,'#4A2A12'),(.3,'#8E5C2E'),(.5,'#B98E5E'),(.66,'#D9D3CC'),(.82,'#F4F8FF'),(1,'#FFFFFF')] # the edge of a card and a row: nearly white above, bronze below
SILVER=[(0,'#1A2230'),(.3,'#5C6A80'),(.55,'#A9B7CA'),(.8,'#E4EDF8'),(1,'#FFFFFF')];COPPER=[(0,'#2A1208'),(.3,'#7A3C1C'),(.55,'#C47A48'),(.8,'#F2B98C'),(1,'#FFE9D6')]
def facets(W,H,wide,high,a=62,b=42):
    """Cut like a stone: a lattice of diamonds, each with four sides, and each side with its own light. -1 to 1."""
    x=np.linspace(0,wide,W)[None]/a;y=np.linspace(0,high,H)[:,None]/b;u,v=x+y,x-y;i,j=np.floor(u),np.floor(v);p,q=u-i-.5,v-j-.5;side=np.where(np.abs(p)>np.abs(q),np.where(p>0,-.55,.75),np.where(q>0,.15,-.35))
    n=np.sin(i*12.9898+j*78.233)*43758.5453;k=side+.5*((n-np.floor(n))-.5);return cv2.GaussianBlur(k.astype('f4'),(0,0),.9)
def banded(w,h,c,cut,wide,high,band=(.101,.058),body=(.0125,.0070),far=.06,soft=False):
    """A nearly black body, and over its upper part a band in the strong color: strongest at the left and above, and it runs out into the dark to the right. cut: where it ends, in shares of the height. 0: body alone, 1: all of it."""
    W,H=w*S,h*S;y=np.linspace(0,1,H)[:,None];x=np.linspace(0,1,W)[None];g=np.zeros((H,W,4),'f4');g[...,3]=255;f=np.clip((y-cut)/(1-cut+1e-6),0,1) if cut<1 else y
    low=hexc(vivid(STEEL_,body[0]))*(1-f[...,None])+hexc(vivid(STEEL_,body[1]))*f[...,None];g[...,:3]=low
    if cut>0:
        t=np.clip(y/cut,0,1)[...,None];a=hexc(vivid(hot(c),band[0]))*(1-t)+hexc(vivid(c,band[1]))*t;glow=(np.maximum(np.clip(1-y/.125,0,1),np.clip(1-x*w/30,0,1)*np.clip(1-y/max(cut,.01),0,1)**.5)*(1 if band[0]>.08 else 0))[...,None]**.9;a=a*(1-glow)+hexc(vivid(hot(c),.34))*glow;k=np.clip((1.06-x)/.34,0,1) if soft else np.clip((.98-x)/.68,0,1);k=(far+(1-far)*k**1.15)*(np.clip((cut-y)/(cut*.42),0,1)**.8 if soft else y<cut);a=a*(1+(.13*relief(W,H,wide,high) if soft else .24*facets(W,H,wide,high))[...,None])
        g[...,:3]=low*(1-k[...,None])+a*k[...,None]
        if cut<1 and not soft: # soft: a name without a line of its own stands across its end, so nothing may be drawn there
            d=(y-cut)*h;l=(np.exp(-(d/1.0)**2)*(.10+.75*np.clip((.97-x)/.9,0,1)))[...,None];g[...,:3]=g[...,:3]*(1-l)+hexc(vivid(hot(c),.118))*l;q=np.clip(1-(d-1.2)/9,0,1)*(d>1.2)*.45;g[...,:3]*=1-q[...,None]
    i=Image.fromarray(g.clip(0,255).astype('u1'));i.info=dict(edge=.34,line=0,floor=.35,c=STEEL_,metal=cut<1 or soft or h>=100);return i
STATE=dict(heal='#12A060',title='#2F62D8',button='#1F6CF8',danger='#E0202C',support='#2F62D8',chosen='#2F62D8',gold='#E0A018',silver='#8FA6C4',bronze='#C0683A',rank='#128C94')
ELEMENT=dict(fire='#C81824',water='#1650E0',earth='#1C9A4A',light='#C08A20',dark='#7A34E0')
OWN={'element_'+k:v for k,v in ELEMENT.items()};ALL={**HUE,**STATE,**OWN,'off':'#5C6676'}
EDGE_OF=dict(gold=GOLD,chosen=GOLD,support=GOLD,silver=SILVER,bronze=COPPER) # the metal of a place, and of what is reached
RIMW=3.4
DULL_=dict(band=(.060,.030))
for n,c in ALL.items():
    k=DULL_ if n=='off' else {};e=EDGE_OF.get(n,BEVEL);w_=3.8 if n in EDGE_OF else RIMW
    save('row-'+n,plate(512,160,banded(512,160,c,.62,1040,160,soft=True,**k),e,w_,c=12),24)
    save('single-'+n,plate(512,120,banded(512,120,c,1,1040,120,**{'band':(.105,.040),**k}),e,w_,c=12),24)
    save('head-'+n,plate(512,84,banded(512,84,c,1,1028,84,**k),[(s_,STEEL_) for s_,_ in LINE],.01,c=8,out=.01),(24,12))
    save('field-'+n,plate(128,160,banded(128,160,c,0,128,160),e,w_,c=12),24)
    save('panel-'+n,plate(128,128,banded(128,128,c,0,128,128,body=(.0150,.0080)),BEVEL,RIMW,c=12),24)
for n,m in (('row','row-panel'),('single','single-panel'),('head','head-panel'),('field','field-panel'),('panel','panel-panel'),('panel-bar','panel-panel'),('row-bar','field-panel')):
    save(n,Image.open(f'{OUT}/Pictures/{m}.png'),(24,12) if n=='head' else 24)
save('inset',plate(96,96,banded(96,96,STEEL_,0,96,96,body=(.0035,.0055)),[(0,'#5A7396'),(.5,'#22344F'),(1,'#060A12')],1.6,c=8,out=.6,well=.5),20) # a third depth, for the longer text
# ---- the one cell for a thing in a row: round corners, a lit rim, a ground in the color of its kind
round_=lambda w,h:[(x+a*math.cos(t),y+a*math.sin(t)) for a in (17,) for x,y,s in ((w-a,a,-90),(w-a,h-a,0),(a,h-a,90),(a,a,180)) for t in (math.radians(s+k*7.5) for k in range(13))]
for n,c in {'':'#2A46B0','-physical':'#C04418','-magic':'#7A3CF0','-defense':'#1F6CF0','-heal':'#14A868','-support':'#C8861C'}.items():
    save('cell'+n,plate(112,112,enamel(112,112,c,.085,.050,.022,edge=.45,line=0),PALE,3.6,poly=round_),36)
# ---- the frame of a window: as before, its ground is dusk and no longer brown
def window(w,h,a_,b_,c_):
    W,H=w*S,h*S;o=Image.new('RGBA',(W,H));m=mask(W,H,cutc(w*S,h*S,0,20*S),ss=2);lay(o,solid(W,H,INK),m);i=1.5+a_;bevel(o,m,1.5*S,a_*S,GOLD);bevel(o,m,i*S,b_*S,LINE,flat=.35);i+=b_;bevel(o,m,(i-.1)*S,c_*S,GOLD)
    n=inside(m,(i+c_+.3)*S);b=enamel(w,h,STEEL_,.0150,.0105,.0065,at=.35);lay(o,b,n);a=np.asarray(n).astype('f4');up=cv2.GaussianBlur(cv2.warpAffine(a,np.float32([[1,0,0],[0,1,5*S]]),(W,H)),(0,0),4*S);lay(o,solid(W,H,'#000000'),Image.fromarray((a*(255-up)/255*.6).clip(0,255).astype('u1')))
    d=depth(m)[0]/S;e=np.zeros((H,W,4),'f4');e[...,:3]=hexc('#9DB6D6');e[...,3]=255*.20*np.clip(1-np.abs(d-(i+c_+6))/.8,0,1);o.alpha_composite(Image.fromarray(e.astype('u1')));return o.resize((w,h),Image.LANCZOS)
for n in ('popup','popup-raised'): save(n,window(256,256,4.6,7,2.6),44)
save('window',window(256,256,3.4,2.6,1.7),40)
# ---- tabs
for n in ('tab-tab',): button(n,'#34568C',LINE,width=2.4,cut=9,lights=(.12,.055,.080),drop=3)
for n in ('tab_on','tab_on-chosen'): save(n,plate(96,96,glass(96,96,'#1F6CF0',.42,.128,.32),PALE,3.4,c=9),30)
# ---- titles
slant=lambda w,h:[(-12,0),(w,0),(w-42,h),(-12,h)]
for n,c in {'title':HUE['panel'],**{'title-'+k:v for k,v in {**HUE,**OWN,'hue_fight':'#D0243A'}.items()},'title-title':HUE['panel']}.items():
    save(n,plate(160,84,enamel(160,84,c,*pick((.15,.11,.045),(.105,.099,.05)),band=.015,edge=.7,line=0),pick(BRONZE,GOLD),4.2,poly=slant),(60,0))
# ---- tags: a band with a folded end, lit like a button. It hangs over the edge of its part.
tag=lambda w,h:[(0,0),(w,0),(w-15,h/2),(w,h),(0,h)]
points=lambda w,h:[(20,0),(w-20,0),(w,h/2),(w-20,h),(20,h),(0,h/2)]
FLAG=dict(danger='#F0281E',support='#F08A10',heal='#12A860',title='#4A6AC8',off='#6A6E7A',physical='#F0641E',defense='#1F7BEA',magic='#8A4CF0')
GRAYS=[(0,'#FFFFFF'),(.47,'#DCDCDC'),(.48,'#B8B8B8'),(1,'#8E8E8E')];LIGHT=[(0,'#8A8A8A'),(.4,'#C8C8C8'),(.7,'#F4F4F4'),(1,'#FFFFFF')]
def gray(w,h): b=grad(w*S,h*S,GRAYS);b.info=dict(edge=.8,line=.2,floor=.2,c='#FFFFFF');return b
TAGL=(.105,.100,.06)
save('ribbon',plate(88,52,gray(88,52),LIGHT,2.4,poly=tag,drop=4),(22,0));save('band_points',plate(120,56,gray(120,56),LIGHT,2.6,poly=points,drop=4),(34,0))
for k,c in FLAG.items():
    e=lambda w,h: enamel(w,h,c,*TAGL,band=.02,edge=.55,line=0)
    save('band_points-'+k,plate(120,56,e(120,56),GOLD,2.6,poly=points,drop=4),(34,0))
    if k not in ('title','off'): save('ribbon-'+k,plate(88,52,e(88,52),GOLD,2.6,poly=tag,drop=4),(22,0))
    if k not in('off',): save('pill-'+k,plate(72,72,enamel(72,72,c,*pick((.14,.105,.05),(.098,.091,.055)),band=.02,edge=.5,line=0),pick(rim(c),GOLD),2.6,c=16),24)
for k,c in ELEMENT.items():
    save('pill-element_'+k,plate(72,72,enamel(72,72,c,.165,.11,.05,band=.02,edge=.5,line=0),rim(hot(c)),2.6,c=16),24)
    save('pill-deep_'+k,plate(512,80,banded(512,80,c,1,1040,86,band=(.070,.030)),LINE,2.0,c=16),24)
save('pill-well',plate(72,72,enamel(72,72,STEEL_,.022,.015,.008,edge=.2,line=0),LINE,2.0,c=16),24)
save('pill-chosen',plate(72,72,enamel(72,72,'#2F7BFF',.122,.108,.06,band=.03,edge=.5,line=0),GOLD,2.6,c=16),24)
# ---- marks behind labels
lean=lambda w,h:[(6,0),(w,0),(w-6,h),(0,h)]
MARK=dict(hp='#1FA83C',atk='#F0401E',**{'def':'#1F7BEA'},count='#1C3A66',players='#2C5FA8')
for k,c in MARK.items(): save('mark-'+k,plate(72,44,enamel(72,44,c,*((.13,.11,.06) if k!='count' else (.030,.020,.012)),band=.02,edge=.35,line=0),pick(rim(c),BRIGHT if k!='count' else GOLD),2.0,poly=lean),(18,0))
# ---- the shield of everybody from the fourth place on
def shield(w,h):
    o=[(w*.5,0),(w*.99,h*.10)];o+=[(w*(.99-.49*t**2.4),h*(.10+.90*t)) for t in np.linspace(.35,1,14)];return o+[(w-x,y) for x,y in o[::-1]]
keep=metal.S;metal.S=S=2

for n,c in (('shield','#12929A'),('shield-button','#2F6BF0')): save(n,plate(212,212,enamel(212,212,c,.20,.12,.035,band=.28,edge=.8,line=.4),BRIGHT,13,poly=shield,out=3),0)
for n,c in (('shield','#12929A'),('shield-button','#2F6BF0')): # a second edge inside of the rim, in its color, and a hard light across
    o=Image.open(f'{OUT}/Pictures/{n}.png').convert('RGBA');W,H=212*S,212*S;p=Image.new('RGBA',(W,H));m=mask(W,H,[((106+(x-106)*.80)*S,(16+y*.80)*S) for x,y in shield(212,212)],ss=2)
    g=mask(W,H,[(x*S,y*S) for x,y in ((20,112),(20,10),(150,10),(64,150))],ss=2);g=Image.fromarray((np.asarray(m).astype('f4')*np.asarray(g)/255*.20).astype('u1'));lay(p,solid(W,H,'#FFFFFF'),g)
    bevel(p,m,0,6*S,rim(hot(c),1.0));o.alpha_composite(p.resize((212,212),Image.LANCZOS));save(n,o,0)
star=lambda w,h:[(w/2+w/2*k*math.cos(t),h/2+h/2*k*math.sin(t)) for i in range(32) for k,t in ((1 if i%4==0 else .90 if i%2==0 else .80,math.radians(i*11.25-90)),)]
ring=lambda w,h:[(w/2+w/2*math.cos(a*math.pi/60),h/2+h/2*math.sin(a*math.pi/60)) for a in range(120)]
def coin(n,c,r):
    """The medal of a place: a star of metal, a thick ring on it, and a dark middle for the number."""
    w=240;o=plate(w,w,enamel(w,w,c,.50,.26,.10,edge=.6,line=0),r,20,poly=star,out=3)
    for k,wd,b in ((178,15,enamel(178,178,c,.16,.09,.04,edge=.5,line=0)),(138,5,enamel(138,138,c,.050,.022,.010,edge=.6,line=0))): o.alpha_composite(plate(k,k,b,r,wd,poly=ring,out=2.5),((w-k)//2,(w-k)//2))
    save(n,o,0)
coin('medal-silver','#8FA6C4',SILVER);coin('medal-bronze','#C0683A',COPPER);coin('medal-title','#3E5C96',BRIGHT)
metal.S=S=keep
# ---- round buttons
circle=lambda w,h:[(w/2+w/2*math.cos(a*math.pi/90),h/2+h/2*math.sin(a*math.pi/90)) for a in range(180)]
def disc(name,c,r,size=400):
    global S
    metal.S=S=2;k=round(size*.92)
    try:
        for dn in (False,True):
            kk=k-(10 if dn else 0);b=gold(k,kk) if c is None else enamel(k,kk,c,*((.50,.26,.16) if c==BUTTON['orange'] else (.34,.16,.09)),band=0,edge=.8,line=0);b=shade(b,.5) if dn else b;b.info=dict(edge=0 if dn else .9,line=.3,floor=.5,c=c or '#FFE08A')
            if not dn: # the band of light is a cap here, as on a glass ball
                a=Image.new('RGBA',b.size);m=mask(*b.size,[((k/2+k*.39*math.cos(t*math.pi/90))*S,(k*.30+k*.21*math.sin(t*math.pi/90))*S) for t in range(180)],ss=1);g=np.zeros((b.size[1],b.size[0],4),'u1');g[...,:3]=255;g[...,3]=(np.clip(1-np.linspace(0,1,b.size[1])/.5,0,1)*255*pick(.45,.75))[:,None];lay(a,Image.fromarray(g),m);b.alpha_composite(a)
            p=plate(k,kk,b,r,k/17,poly=circle,drop=0 if dn else 10,down=dn,out=3);o=Image.new('RGBA',(size,size));o.alpha_composite(p,((size-k)//2,(size-k)//2+(10 if dn else 0)));save(name+('_down' if dn else ''),o,0)
    finally: metal.S=S=keep
for k in ('button','support','heal'): disc('disc-'+k,BUTTON[{'heal':'heal'}.get(k,'button')],EDGE(0))
disc('disc-main',None,GOLD)
# ---- the light of an element behind what is shown: nearly white in its middle, then its color, and it ends in steps too small to see (R120).
n=640;y,x=np.mgrid[0:n,0:n].astype('f4');r=np.hypot(x-n/2+.5,y-n/2+.5)/(n/2);t=np.arctan2(y-n/2,x-n/2);rays=.5+.5*np.cos(t*14+.6*np.cos(t*3))
fall=np.clip(1-r,0,1);a=fall**1.15*(1-pick(.30,.45)*rays*np.clip(r*2.2,0,1))*pick(.62,.74);hot_=np.clip(fall*1.5-.35,0,1)[...,None]**1.5*pick(.55,.75);dust=np.random.default_rng(282).uniform(-.5,.5,(n,n))
for k,c in dict(fire='#FF6A2A',water='#38C0FF',earth='#4CE070',light='#FFD040',dark='#C070FF').items():
    o=np.zeros((n,n,4),'f4');o[...,:3]=hexc(c)*(1-hot_)+255*hot_;o[...,3]=a*255+dust*(a>0);save('shine-element_'+k,Image.fromarray(o.clip(0,255).round().astype('u1')),0)
if MORE: # the ground of the pages without a painting: dusk instead of soot, as quiet as before
    a=np.asarray(Image.open(f'{OUT}/Pictures/place_calm.png').convert('RGB')).astype('f4');l=a.mean(-1,keepdims=True);save('place_calm',Image.fromarray((l*np.array([.62,.84,1.42],'f4')).clip(0,255).round().astype('u1')))
# ---- the head and the foot of every page: enamel like the night, violet. Its lines of gold stay.
def dusk(f,c,light=1.0,up=0.0):
    """What is brown or black in a picture of a page gets this color, as dark as it was and a little lighter; gold stays. Once: what has the color already is left alone."""
    im=Image.open(f);a=np.asarray(im.convert('RGBA')).astype('f4');q=a[...,:3];m=a[...,3]>60;l=q@np.array([.3,.59,.11],'f4');dark=m&(l<90)
    if q[dark][:,2].mean()>q[dark][:,0].mean()*1.15: return
    sat=(q.max(-1)-q.min(-1));gold=(np.clip((sat-38)/30,0,1)*np.clip((l-62)/40,0,1))[...,None];t=hexc(c)/max(1,float(hexc(c)@np.array([.3,.59,.11])));v=((l*light+up)[...,None]*t);a[...,:3]=q*gold+v*(1-gold);Image.fromarray(a.clip(0,255).round().astype('u1')).save(f,optimize=True)
if not os.environ.get('LOOK_ONLY'):
    A_=ROOT+'/client/Assets/';U_=A_+'Game/Units/Resources/Looks/Plain/Pictures/'
    for f,c,k,u in ((U_+'grow_panel.png',STEEL_,.9,4),(U_+'console.png',STEEL_,.9,4),(U_+'columns_ground.png',STEEL_,.9,4),(U_+'platform_plate.png','#3A4CB0',1.0,10),(A_+'Art/Banners/Resources/Looks/Plain/Pictures/home_console.png',STEEL_,.9,4)): dusk(f,c,k,u)
for n in ('card','card-waiting'): dusk(f'{OUT}/Pictures/{n}.png',STEEL_,1.0,4)
save('panel-well',plate(128,128,enamel(128,128,STEEL_,.004,.006,.009,edge=0,line=0,at=.5),LINE,2.0,c=10),24)
def console(w,h):
    """A glossy blue plate with a metal rim behind the name, the rank and what one has: one at each side, from the edge of the page to the crest. The picture is twice as large as it stands there."""
    o=Image.new('RGBA',(w*S,h*S));W,H=w*S,h*S;y0,y1,x1,x0=330,676,900,800
    for side in (0,1):
        q=[((x if not side else w-x)*S,y*S) for x,y in ((-60,y0),(x1-40,y0),(x1,y0+40),(x1,y0+150),(x0,y1),(-60,y1))];at=lambda t:(y0+t*(y1-y0))/h
        m=mask(W,H,q,ss=1);b=grad(W,H,[(0,vivid('#2F6BF0',.16)),(at(0),vivid('#2F8BFF',.17)),(at(.34),vivid('#2450D8',.085)),(at(.42),vivid('#1F48C0',.050)),(at(.88),vivid('#1F48C0',.040)),(at(1),vivid('#2F8BFF',.085)),(1,'#000000')]);lay(o,b,m);bevel(o,m,0,7*S,BEVEL)
    return o.resize((w,h),Image.LANCZOS)
def night(n):
    a=np.asarray(Image.open(f'{OUT}/Pictures/{n}.png').convert('RGBA')).astype('f4');c=a[...,:3];l=c@np.array([.3,.59,.11],'f4');gold=np.clip((c[...,0]-c[...,2]-42)/40,0,1)[...,None]*np.clip((l-70)/50,0,1)[...,None]
    h=a.shape[0];y=np.linspace(0,1,h)[:,None];v=(l*.95+23+7*np.clip(y*1.25,0,1) if 'top' in n else l*.95+29-4*y)[...,None]*np.array([.52,.86,1.66],'f4');a[...,:3]=c*gold+v*(1-gold);im=Image.fromarray(a.clip(0,255).round().astype('u1'));im.save(f'{OUT}/Pictures/{n}.png',optimize=True)
# ---- the six tabs: the same pictures, a little brighter at their edge, with a lit rim
def tile(n,on):
    im=Image.open(f'{OUT}/Pictures/{n}.png').convert('RGBA');w,h=im.size;m=mask(w,h,cutc(w,h,2.4,18),ss=2);a=np.asarray(im).astype('f4');d=depth(m)[0];k=np.clip(1-d/70,0,1)[...,None]**1.5
    if not n.endswith('_down'): a[...,:3]=a[...,:3]*(1.06+.75*k)+np.array([30,20,46],'f4')*k
    o=Image.fromarray(a.clip(0,255).astype('u1'));bevel(o,m,0,7.5,[(s,mix(c,'#000000',.5)) for s,c in PALE] if n.endswith('_down') else PALE);o.save(f'{OUT}/Pictures/{n}.png',optimize=True)
for n in ('home','units','equip','shop','summon','book'):
    for k in ('tab-'+n,'tab-'+n+'_down','tab_on-'+n): tile(k,'_on' in k)
tile('tab_on-target_all',True)
# ---- the buttons of the team pages (T-218)
button('button-console_main',BUTTON['back'],EDGE(0),140,120,30,4.2,drop=5);button('button-console','#3A5CC0',EDGE(0),140,120,30,3.6,lights=(.24,.11,.17),drop=5);button('button-console_quiet','#4257A0',RIM,140,120,30,2.6,lights=(.13,.062,.09),drop=5)
for n in ('bar_top','bar_top-bar','bar_top-panel','bar_bottom','bar_bottom-bar'): night(n)
for n in ('bar_top','bar_top-bar'): o=Image.open(f'{OUT}/Pictures/{n}.png').convert('RGBA');o.alpha_composite(console(*o.size));save(n,o)
# ---- colors, letters
for g in ('button-tab','button-tab_down','tab_down','ribbon-title','ribbon-off'): # gray ones, which live from their tint
    if os.path.exists(f'{OUT}/Pictures/{g}.png'): os.remove(f'{OUT}/Pictures/{g}.png')
F=OUT+'/look.json';L=json.load(open(F));C=L['color']
def col(n,h): C[n]={'$value':{'colorSpace':'srgb','components':[round(float(v),4) for v in hexc(h)/255],'hex':h}}
def brightest(name): # what hangs has a shadow under it, and its lower rim is no place for words
    a=np.asarray(Image.open(f'{OUT}/Pictures/{name}.png').convert('RGBA')).astype('f4');h,w=a.shape[:2];glows=name.startswith(('button-','back-','tab-tab','tab_on-chosen'));left=name.split('-')[0] in ('row','single','head');q=a[int(h*.42) if glows else h//8:int(h*(.80 if glows else .75 if name.split('-')[0] in ('ribbon','band_points') else .875)),30 if left else w//3:w*2//3].reshape(-1,4);q=q[:,:3]*q[:,3:]/255+hexc('#9080B0')*(1-q[:,3:]/255);v=q/255;v=np.where(v<=.04045,v/12.92,((v+.055)/1.055)**2.4)@np.array([.2126,.7152,.0722]);return hexs(q[v.argmax()])
top=lambda *ns: max((brightest(k) for k in ns),key=lum)
P=dict(card=brightest('card-waiting'),row=top(*[p+'-'+k for p in ('row','single','head') for k in ALL]),panel_=top(*['panel-'+k for k in HUE]),raised=brightest('popup-raised'),window=brightest('window'),tab=brightest('tab-tab'),well=brightest('pill-well'),chosen=top('tab_on-chosen','pill-chosen'),title=top('title-title','pill-title','band_points-title'),**{k:brightest('title-'+k) for k in HUE},**{k:top('title-'+k,'pill-'+k) for k in OWN},**{'deep_'+k:brightest('pill-deep_'+k) for k in ELEMENT},bar=top('bar_top-bar','bar_bottom-bar'))
for k in ('danger','physical','heal','support','defense','magic','button','off'): P[k]=top(*[p+'-'+k for p in ('button','band_points','ribbon','pill') if os.path.exists(f'{OUT}/Pictures/{p}-{k}.png')])
for k in MARK: P[k]=brightest('mark-'+k)
P['button']=max(P['button'],brightest('back-button'),key=lum)
for k,h in dict(HUE,count='#1C3A66',players='#2C5FA8',rank='#128C94',**{'deep_'+k:v for k,v in ELEMENT.items()},**{'plate_'+k:v for k,v in P.items()},quiet=pick('#E6E0D6','#F7F3EB'),raised='#16243C',night='#0C1018',bar_ground='#0C1119',well='#11131C',title='#3E5CB6',onMain='#2A1405',fallCream='#FFD27A',fallCool='#A9C8FF',fallPale='#D3DEEE',fallGold='#FF9A1C',gain='#94FABA',fallGain='#22D46A',fallMain='#7A2A00',edge='#7C90AC').items(): col(k,h)
def grow(a,b,**v): R[a]=json.loads(json.dumps(R.get(a) or R[b]));R[a]['$extensions']['game.uikit'].update(v)
R=L['role'];own=lambda n,**v:R[n]['$extensions']['game.uikit'].update(v)
for n in ('title','section'): own(n,firm=True,fall='fallCream',width='word')
for n in ('button','tab'): own(n,firm=True,fall='fallCream' if MORE else 'text')
own('tabOn',firm=True,fall='fallGold')
for n in ('number','numberBig'): own(n,firm=True,slant=True,fall='fallPale',outline='outline')
own('number',flat=True) # no shadow under its outline: in a ranking each digit is a word, and each layer of it costs
own('gain',firm=True,slant=True,fall='fallGain')
if MORE:
    own('main',color='text',outline='outline',width='word',firm=True,fall='fallCream');own('mainSmall',color='text',outline='outline')
    for n in ('body',): own(n,firm=True,outline='outline')
for n in ('hp','atk','def'): own(n,color='text',mark=n)
grow('flag','number',color='text',slant=False,firm=True,fall='text');grow('count','label',color='text',mark='count');grow('players','label',color='text',mark='players')
for g,d in (('slice',0),('sliceDown',1)):
    for n,v in SL.items():
        if g=='slice' or v[0]!=v[1]: L[g][n]={'$value':{'value':v[d],'unit':'px'}}
        else: L[g].pop(n,None)
P_=max(('main-main','call-main'),key=lambda n:lum(brightest(n)));col('plate_main',brightest(P_));col('plate_main_down',brightest('main-main_down'))
for g in ('slice','sliceDown'):
    for n in [n for n in L[g] if not n.startswith('$') and not os.path.exists(f'{OUT}/Pictures/{n}.png')]: L[g].pop(n)
json.dump(L,open(F,'w'),indent=1)
