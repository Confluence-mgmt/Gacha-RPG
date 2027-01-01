"""Plays score sheets (scores/<unit>/*.json) into pictures.
  run.sh play.py sheet out.png skill 0 2.5 .07      small pictures side by side
  run.sh play.py part out.mkv skill 0 150 0         pictures 0 to 149, 60 a second; film.sh joins the parts
All places in shares of the field's width. x: 0 left, 1 right. y: height above the ground line. Times in seconds."""
import sys,os,json,math,subprocess,numpy as np,cv2
from PIL import Image,ImageDraw,ImageFont,ImageFilter
from pathlib import Path
cv2.setNumThreads(1); M=os.path.join(os.environ.get('MOTION_HOME') or '/tmp/gacha-motion','')   # the pictures and everything made: README.md
HERE=os.path.dirname(os.path.abspath(__file__))+'/'; UNIT=os.environ.get('MOTION_UNIT','u01'); SCORES=os.environ.get('MOTION_SCORES') or HERE+'scores/'+UNIT; FONT=HERE+'../../client/Assets/Art/UiKit/Resources/Looks/Plain/'
import links; from links import HOME,BOSS,PIXEL,TONES,ENEMY,ENEMY_SOLES; from towers import towers_drawing
ELEMENT=links.ELEMENT.get(UNIT,'fire'); WET=ELEMENT=='water'
W,H,GY,FPS=1080,1200,965,60
P=M+'pic/'; plate=np.load(P+'plate.npy'); giant=np.load(P+'giant.npy'); RAW=dict(np.load(P+'poses.npz')); _p={}; stones=list(np.load(P+'stones.npz').values())
RULES=json.loads(Path(HERE+'rules.json').read_text()); CAP_BIG,CAP_THIN=[np.float32([int(RULES[k+('_water' if WET else '')][i:i+2],16)/255 for i in(1,3,5)]) for k in('large_effect_lightest','thin_effect_lightest')]   # the lightest an effect may be: large ones deep yellow, thin ones pale yellow
DRAWN=os.path.exists(P+'painted.json') and 'pillar' in json.load(open(P+'painted.json'))   # a painted column of water
FX={n:np.load(P+n+'.npy',mmap_mode='r') for n in ('slash_a','slash_b','burst','pillar','comet','crack','aura')}
F1=FONT+'Grenze-800.ttf'
F2=FONT+'BarlowSemiCondensed-700.ttf'
def pose(n,state=0,T=0,sway=0,rows=256):
    """one drawing, premultiplied, enlarged by whole pixels. state: 0 whole weapon, 1 breaking, 2 freed. sway: cloth and hair still go on by so many pixels of the art.
    rows: stretched to so many rows of the art and as much narrower. Whole pixels are doubled or left out, so one pixel stays as large as any other (R75)"""
    k=f'{n}~{state}' if n.startswith('sm_') else n if not state else f'{n}~1{int(T*12)%2}' if state==1 else f'{n}~2{int(T*15)%3}'
    if k not in RAW: k=n
    q=(k,sway,rows)
    if q not in _p:
        if len(_p)>60: _p.pop(next(iter(_p)))
        a=RAW[k]
        if sway:   # what lies behind her body is drawn out or pushed together in whole pixels, most at its end
            y,x=np.mgrid[:256,:256]; x0=134; hair=np.clip((y-128)/10,0,1)*np.clip((172-y)/12,0,1); coat=np.clip((y-186)/8,0,1)*np.clip((222-y)/8,0,1); m=np.round(sway*np.clip((x-x0)/22,0,1)*np.maximum(hair*.75,coat)).astype(int); a=a[y,np.clip(x-m,0,255)]
        wide=2*round(128*(256/rows)**.5); a=cv2.resize(cv2.resize(a,(wide,rows),interpolation=cv2.INTER_NEAREST),(4*wide,4*rows),interpolation=cv2.INTER_NEAREST).astype('f4')/255; a[...,:3]*=a[...,3:]; _p[q]=a
    return _p[q]
def ease(t): t=min(max(t,0),1); return 1-(1-t)**3
def smooth(t): t=min(max(t,0),1); return t*t*(3-2*t)
def win(t,a,b,i=.06,o=.15): return smooth((t-a)/i)*(1-smooth((t-b)/o)) if a<=t<=b+o else 0
def plain_col(c): c=c.lstrip('#'); return np.float32([int(c[i:i+2],16)/255 for i in (0,2,4)])
def lit(*c): return np.float32(links.cold(c) if WET else c)   # every light in here is written for the fire
def col(c): return lit(*plain_col(c))
yy,xx=np.mgrid[0:H,0:W].astype('f4')
def giant_parts(giant):
    _a=giant[...,3].astype('f4'); h,w=_a.shape; q=200/max(h,w); _h=cv2.GaussianBlur(cv2.copyMakeBorder(cv2.resize(_a,(round(w*q),round(h*q)),interpolation=cv2.INTER_AREA),25,25,25,25,cv2.BORDER_CONSTANT),(0,0),7)
    _w=np.clip(cv2.GaussianBlur(cv2.dilate(_a,np.ones((11,11))),(0,0),2.2)*1.15,0,1); return dict(im=giant,halo=np.dstack([_h*.10,_h*.01,_h*.02,_h]).astype('f4')*np.float32([.1,3,5,1] if WET else [1,1,1,1]),rim=np.dstack([_w,_w*.93,_w*.55,_w]).astype('f4'),s=1/q)
G={'stand':giant_parts(giant),**{n:giant_parts(np.load(P+f'giant_{n}.npy')) for n in('hurt','knee','windup','punch','struck','sink')}}
SC={n:np.load(P+f'{n}.npy') for n in (() if WET else ('arts_cut','true_layer_back','true_layer_fire','true_layer_figure','true_layer_blade','super_layer_back','super_layer_figure','super_layer_hand'))}
LEAD=dict(arts=1.55,true=1.0,super=1.38)
class Pic:
    def __init__(s,cam): s.f=np.zeros((H,W,3),'f4'); s.add=np.zeros((H,W,3),'f4'); s.lin=np.zeros((H,W,3),'f4'); s.z,s.cx,s.cy,s.dx,s.dy,s.r=cam; s.any=False; s.bm=s.hm=None; s.whole=1; s.veil=0; s.words=[]; s.cov=np.zeros((H,W),'f4')
    def at(s,x,y): c,k=math.cos(s.r),math.sin(s.r); u,v=(x-s.cx)*s.z,(y-s.cy)*s.z; return s.cx+c*u-k*v+s.dx,s.cy+k*u+c*v+s.dy
    def put(s,im,x,y,sx,sy=None,rot=0,ax=.5,ay=.5,alpha=1,tint=None,mix=0,screen=False,add=False,mul=1,own=False,fx=None,mask=False,ours=False):
        if ours: tint=lit(*tint)   # a tint written for the fire, in the element of the hero
        """im premultiplied, its point (ax,ay) at the world place x,y, one im pixel = sx world units"""
        if alpha<=.004: return
        sy=sx if sy is None else sy; h,w=im.shape[:2]; z=1 if screen else s.z; r=rot+(0 if screen else s.r); X,Y=(x,y) if screen else s.at(x,y)
        c,k=math.cos(r),math.sin(r); A=np.float32([[c*sx*z,-k*sy*z],[k*sx*z,c*sy*z]]); t=np.float32([X,Y])-A@np.float32([ax*w,ay*h])
        co=(A@np.float32([[0,w,0,w],[0,0,h,h]])).T+t; x0,y0=np.maximum(np.floor(co.min(0)).astype(int),0); x1,y1=np.minimum(np.ceil(co.max(0)).astype(int)+1,(W,H))
        if x1<=x0 or y1<=y0: return
        m=np.hstack([A,(t-(x0,y0))[:,None]]).astype('f4'); small=abs(sx*z)<.6
        if small:
            q=max(1,int(1/max(abs(sx*z),.05)))
            if q>1: im=cv2.resize(np.asarray(im),(w//q,h//q),interpolation=cv2.INTER_AREA); m[:,:2]*=np.float32([w/(w//q),h/(h//q)])
        q=cv2.warpAffine(np.asarray(im),m,(int(x1-x0),int(y1-y0)),flags=cv2.INTER_LINEAR)
        if q.dtype==np.uint8: q=q.astype('f4')/255
        if mask: s.bm=np.zeros((H,W),'f4'); s.bm[y0:y1,x0:x1]=q[...,3]; return
        if mul!=1: q[...,:3]=np.minimum(q[...,:3]*mul,q[...,3:])
        if tint is not None and mix>0: q[...,:3]=q[...,:3]*(1-mix)+q[...,3:]*tint*mix
        if fx:   # effect pictures: never white, and in front of the boss only as strong as allowed
            q[...,:3]=np.minimum(q[...,:3],q[...,3:]*fx['cap'])
            if s.bm is not None and fx.get('thin',0): b=s.bm[y0:y1,x0:x1,None]; lum=q[...,1:2]/np.maximum(q[...,3:],.05); core=np.clip((lum-.42)*5,0,1)*np.clip((cv2.GaussianBlur(np.ascontiguousarray(q[...,3]),(0,0),fx.get('slim',12))-.74)*6,0,1)[...,None]; q=q*(1-b*(1-core)*min(1,fx['thin']+.22)-b*core*fx['thin']*.25)   # over him only the bright heart stays, in its own color: no brown veil
        if alpha<1: q=q*alpha
        if add: s.add[y0:y1,x0:x1]+=q[...,:3]; s.any=True; return
        if s.bm is not None and not own: c=s.cov[y0:y1,x0:x1]; c+=(1-c)*q[...,3]
        b=s.f[y0:y1,x0:x1]; b*=1-q[...,3:]; b+=q[...,:3]
    def glow(s,x,y,r,c,a,screen=False,sq=1):
        if a<=.004: return
        X,Y=(x,y) if screen else s.at(x,y); R=r*(1 if screen else s.z); x0,x1=max(int(X-R),0),min(int(X+R),W); y0,y1=max(int(Y-R*sq),0),min(int(Y+R*sq),H)
        if x1<=x0 or y1<=y0: return
        d=np.clip(1-np.hypot(xx[y0:y1,x0:x1]-X,(yy[y0:y1,x0:x1]-Y)/sq)/R,0,1)**2; s.add[y0:y1,x0:x1]+=d[...,None]*col(c)*a
    def line(s,x0,y0,x1,y1,c,w,a):
        p,q=s.at(x0,y0),s.at(x1,y1); 
        if a>.01 and all(abs(v)<4000 for v in p+q): cv2.line(s.lin,tuple(int(v*16) for v in p),tuple(int(v*16) for v in q),tuple(float(v) for v in c*a),max(1,int(w*s.z)),cv2.LINE_AA,4)
    def ring(s,x,y,r,w,c,a,sq=1):
        if a<=.01 or r<2: return
        X,Y=s.at(x,y); cc=col(c)
        for k,(ww,aa) in enumerate(((w*2.6,.35),(w,1))): cv2.ellipse(s.lin,(int(X*16),int(Y*16)),(int(r*s.z*16),int(r*sq*s.z*16)),0,0,360,tuple(float(v) for v in (cc if k==0 else cc*.4+lit(.6,.5,.32))*a*aa),max(1,int(ww)),cv2.LINE_AA,4)
def noise1(seed,t): r=np.random.default_rng(seed).random(6)*6.28; return math.sin(t*53+r[0])*.6+math.sin(t*91+r[1])*.4
# ---- words and numbers
_t={}
def word(txt,size,top='#fff6c8',mid='#ffc43a',low='#ff6a12',edge='#3a0508',font=F1,track=0):
    k=(txt,size,top,mid,edge,font)
    if k in _t: return _t[k]
    f=ImageFont.truetype(font,size); b=f.getbbox(txt,stroke_width=int(size*.10)); p=int(size*.2); w,h=b[2]-b[0]+2*p,b[3]-b[1]+2*p; o=(p-b[0],p-b[1])
    m=Image.new('L',(w,h)); ImageDraw.Draw(m).text(o,txt,font=f,fill=255); e=Image.new('L',(w,h)); ImageDraw.Draw(e).text(o,txt,font=f,fill=255,stroke_width=int(size*.10)); e2=Image.new('L',(w,h)); ImageDraw.Draw(e2).text(o,txt,font=f,fill=255,stroke_width=max(1,int(size*.035)))
    m,e,e2=[np.asarray(v).astype('f4')/255 for v in (m,e,e2)]; v=np.clip((np.arange(h)-p)/(h-2*p),0,1); g=np.stack([np.interp(v,[0,.45,.5,1],[plain_col(top)[i],plain_col(mid)[i],plain_col(mid)[i]*.93,plain_col(low)[i]]) for i in range(3)],-1).astype('f4')[:,None]
    a=np.zeros((h,w,4),'f4'); a[...,:3]=plain_col(edge)*e[...,None]; a[...,3]=e; a[...,:3]=a[...,:3]*(1-e2[...,None])+np.float32([1,.93,.7])*e2[...,None]; a[...,:3]=a[...,:3]*(1-m[...,None])+g*m[...,None]; _t[k]=a; return a
# ---- score
EFFECTS='slash_a slash_b burst pillar cone crater towers comet crack aura gather glint ring embers rocks dust cut rays'.split()
KNOWN=dict(layer=('back','floor','under','mid','over'),tone=('','storm','deep'),look=('','plain','tense','white','fire'))
def refuse(d,name):   # a word that nobody reads would silently draw nothing
    def ask(what,v,all_): 
        if v not in all_: raise ValueError(f'{name}: {what} "{v}" is not known. Known: {" ".join(map(str,all_))}')
    for e in d.get('effects',[]): ask('effect',e['what'],EFFECTS); ask('layer',e.get('layer','over'),KNOWN['layer']); ask('tone',e.get('tone',''),KNOWN['tone'])
    for b in d['body']: ask('drawing',b['pose'],['idle','none']+sorted({k.split('~')[0] for k in RAW})); ask('look',b.get('look',''),KNOWN['look'])
    for g in d.get('giant',[]): ask('enemy',g['pose'],list(G))
    for w in d.get('weapon',[]): ask('state of the weapon',w['state'],(0,1,2))
    if d.get('showcase'): ask('showcase',d['showcase']['kind'],list(LEAD))
class Score:
    def __init__(s,name):
        s.name=name; s.d=json.loads(Path(f'{SCORES}/{name}.json').read_text()); refuse(s.d,name); s.show=s.d.get('showcase'); s.lead=LEAD[s.show['kind']] if s.show else 0; s.len=s.d['length']+s.lead; s.hits=s.d.get('hits',[]); s.fr=s.d.get('freeze',[])
    def local(s,t):
        """freezes stop everything but the shake"""
        for f in s.fr:
            if t<f['at']: break
            if t<f['at']+f['for']: return f['at']
            t-=0; 
        return t
def body(sc,t):
    ks=sc.d['body']; i=max([j for j,k in enumerate(ks) if k['at']<=t],default=0); k=ks[i]; p=ks[i-1] if i else k; g=k.get('go',0)
    q=(t-k['at'])/g if g else 1; e=ease(q) if k.get('ease','out')=='out' else min(max(q,0),1)**2
    x0,y0=p.get('x',HOME),p.get('y',0); x1,y1=k.get('x',x0),k.get('y',0); return k,x0+(x1-x0)*e,y0+(y1-y0)*e,q<1 and g>0,x0,y0
def draw_body(pc,sc,t,T,under):
    k,x,y,moving,x0,y0=body(sc,t)
    if k['pose']=='none': return
    n=k['pose']
    if n=='idle': n='idle'+str([0,1,2,3][int(T*24)%24*4//24])
    if n=='run': n=('run','run_b')[int(k.get('step',0)+(t-k['at'])*15)%2]
    st=0
    for w in sc.d.get('weapon',[]):
        if t>=w['at']: st=w['state']
    rest=t-k['at']-k.get('go',0); sway=0 if rest<0 or k.get('stiff') or not(k.get('go') or k.get('flash')) else 5 if rest<.05 else 3 if rest<.10 else -2 if rest<.15 else 0
    age=max(t-k['at'],0); rows=256+round(25.6*math.exp(-age*22)*k.get('punch',1)); im=pose(n,st,T,sway,rows); S=PIXEL/4; foot=round(232*rows/256)/rows; look=k.get('look',''); X,Y=round(x*W),GY+18-round(y*W)
    if y<.6: 
        d=np.clip(1-np.hypot((xx-pc.at(X+k.get('shade_x',0)*W,GY+18)[0])/(85*pc.z*k.get('shade',1)),(yy-pc.at(X,GY+18)[1])/(19*pc.z)),0,1)*.6*(1-min(y/.6,1)); pc.f*=(1-d[...,None])
    f=-1 if k.get('right') else 1; rot=math.radians(k.get('rot',0))
    if moving and look!='plain':
        for j in range(4,0,-1): u=j/5; pc.put(im,(x+(x0-x)*u)*W,GY+18-(y+(y0-y)*u)*W,S*f,S,rot,.5,foot,alpha=.34*(1-u),tint=np.float32([1,.42,.08]),mix=.85,add=True,ours=True)
    tint,mix=(np.float32([1,.45,.1]),.30) if look=='fire' else (None,0)   # she keeps her own colors at every blow
    pc.put(im,X+(2*round(1.25*noise1(3,T)) if look=='tense' else 0),Y,S*f,S,rot,.5,foot,tint=tint,mix=mix,ours=tint is not None)
    old=pc.bm; pc.put(im,X,Y,S*f,S,rot,.5,foot,mask=True); pc.hm=pc.bm if pc.bm is not old else None; pc.bm=old; pc.whole=float(im[...,3].sum())*(S*pc.z)**2
def giant_state(sc,t,T):
    x=r=0; fl=0; sag=0
    for h in sc.hits:
        a=t-h['at']
        if a<0: continue
        if h.get('on'): continue
        p=h.get('push',.03); d=math.exp(-a*(5 if p>.06 else 9)); x-=p*W*d*(1+.35*math.sin(a*48)); r-=p*1.6*d; fl=max(fl,1-a/.05 if a<.05 and h.get('flash',1) else 0,.5*math.exp(-a*9)); sag+=0
    return x,r,fl
def draw_giant(pc,sc,t,T,shade=0):
    x,r,fl=giant_state(sc,t,T); gp='stand'; ga=9
    for g in sc.d.get('giant',[]):
        if t>=g['at']: gp=g['pose']; ga=t-g['at']
    seq=sorted(sc.d.get('giant',[]),key=lambda g:g['at']); was=[g['pose'] for g in seq if g['at']<=t]; was=(was[-2] if len(was)>1 else 'stand')
    if gp=='hurt' and was in('stand','windup','punch') and ga<.05: gp='struck'
    if gp=='knee' and was!='knee' and ga<.10 and ga<t: gp='sink'
    if gp=='stand' and was=='hurt' and ga<.07: gp='struck'
    br=math.sin(T*2.1)*.006+(.03*math.exp(-ga*16)*(ga<t)); X=BOSS*W+x+(.035*W if gp=='hurt' else 0); s=ENEMY; giant,HALO,RIM,hs=[G[gp][k] for k in('im','halo','rim','s')]
    d=np.clip(1-np.hypot((xx-pc.at(X,GY)[0])/(400*pc.z),(yy-pc.at(X,GY)[1])/(52*pc.z)),0,1)*.75; pc.f*=(1-d[...,None])
    w=0; m=max([win(t,g['at'],g['at']+g['for'],.05,.2)*g.get('much',1) for g in sc.d.get('giant_dark',[])] or [0])
    for g in sc.d.get('stagger',[]):
        k=smooth((t-g['at'])/.12)*(1-smooth((t-g['at']-g['for'])/.45)); r+=math.radians(g.get('rot',0))*k; X+=g.get('x',0)*W*k; br-=g.get('sink',0)*k
    if shade:   # he stands dark before the fire: the light near his edge is taken back
        pc.put(HALO,X,GY+12,s*hs*1.06,s*hs*1.04,r,.5,.94,own=True,alpha=.92); return
    cold=max(fl,dk:=max([1-smooth((t-h['at']-(.30 if h.get('big') else .12))/.25) if t>=h['at'] else 0 for h in sc.hits if not h.get('on')] or [0])); pc.put(RIM*np.float32([.42,.72,1.12,1]),X,GY+12,s*(1-br),s*(1+br),r,.5,ENEMY_SOLES,alpha=.30+.65*cold)
    pc.put(giant,X,GY+12,s*(1-br),s*(1+br),r,.5,ENEMY_SOLES,tint=np.float32([.05,.03,.10]),mix=.46*dk,own=True)
    pc.put(giant,X,GY+12,s*(1-br),s*(1+br),r,.5,ENEMY_SOLES,mask=True)
    for h in [h for h in sc.hits if not h.get('on')]:   # chips of stone fly from the place that was struck
        rocks(pc,int(h['at']*100),(BOSS+.02)*W,GY-h.get('y',.42)*W,9 if h.get('big') else 4,h['at'],t,.75,38 if h.get('big') else 24)
def embers(pc,seed,x,y,n,t0,t,life,sp,up=.25,spread=6.28,ang=0,c0='#ffe9a0',c1='#ff4a10',w=5,g=0,suck=False,wide=0):
    a=t-t0
    if a<0 or a>life*1.4: return
    r=np.random.default_rng(seed); A=ang+(r.random(n)-.5)*spread; V=sp*W*(.25+r.random(n)**1.5); L=life*(.5+.8*r.random(n)); O=(r.random(n)-.5)*wide*W; D=r.random(n)*(life*.6 if suck else .3*life if wide else .03); C0,C1=col(c0),col(c1)
    for i in range(n):
        q=(a-D[i])/L[i]
        if not 0<=q<=1: continue
        def pos(q):
            e=1-(1-q)**2.4 if not suck else 1-q**1.7
            dd=V[i]*e; return x+O[i]+math.cos(A[i])*dd,y-math.sin(A[i])*dd-(up*W*q*q if not suck else 0)+g*W*q*q
        p,p2=pos(q),pos(max(q-.05,0)); f=(1-q) if not suck else min(q*3,1); pc.line(*p2,*p,C0*(1-q)+C1*q,w*(.5+.8*(1-q)),1.2*f)
def rocks(pc,seed,x,y,n,t0,t,sp,size=60):   # or flecks of foam
    a=t-t0
    if a<0 or a>1.5: return
    r=np.random.default_rng(seed)
    for i in range(n):
        A=r.uniform(.25,2.9); V=sp*W*r.uniform(.5,1.25); s=size*r.uniform(.35,1.2)/180; X=x+math.cos(A)*V*a; Y=y-math.sin(A)*V*a*1.25+1.5*W*a*a; R=r.uniform(-9,9)*a; k=int(r.integers(len(stones)))
        if Y<GY+60 or a<.2: pc.put(stones[k],X,Y,s*(1+a*.5),rot=R)
def streaks(pc,seed,T,y0,y1,c,a,n=26,left=True):
    r=np.random.default_rng(seed)
    for i in range(n):
        Y=r.uniform(y0,y1); L=r.uniform(.3,1.1)*W; v=r.uniform(3,7)*W; X=(r.random()*3*W+(-1 if left else 1)*v*T)%(3*W)-W; cv2.line(pc.lin,(int(X),int(Y)),(int(X+L),int(Y-L*.05)),tuple(float(q) for q in col(c)*a*r.uniform(.3,1)),int(r.uniform(2,9)),cv2.LINE_AA)
DR={'slash_a':[0,1,2,3,4,5,6,7,8,9,10,11,12],'pillar':list(range(13)),'burst':list(range(13)),'slash_b':list(range(13))}
_c={}; TONE=links.TONES_WATER if WET else TONES
def toned(name,i,tone):
    """the same drawing in another light. storm: dark fire with a thin edge of white gold. deep: red with a golden heart"""
    if not tone: return FX[name][i]
    k=(name,i,tone)
    if k not in _c:
        if len(_c)>60: _c.pop(next(iter(_c)))
        a=np.asarray(FX[name][i]); a=cv2.resize(a,(a.shape[1]//2,a.shape[0]//2),interpolation=cv2.INTER_AREA).astype('f4')/255; al=a[...,3]; L=(a[...,:3]@np.float32([.35,.45,.2]))/np.maximum(al,.05)
        if tone=='storm':
            L=np.clip(L*(1.0 if i>3 else .72+.09*i),0,1)*(.55+.45*np.clip(cv2.GaussianBlur(np.abs(L-cv2.GaussianBlur(L,(0,0),6)),(0,0),2)*6,0,1)) if i<4 else L; solid=np.clip((al-.42)*5,0,1); far=np.clip(cv2.GaussianBlur(solid,(0,0),3.2)*1.0,0,1); edge=np.clip(1-np.abs(far-.52)*4.2,0,1)*solid*(1 if i<5 else max(.15,1-(i-4)*.22)); st=TONE['storm']; c=np.stack([np.interp(L,[q for q,_ in st],[col(v)[j] for _,v in st]) for j in range(3)],-1); c=c*(1-edge[...,None])+lit(1,.86,.50)*edge[...,None]; al=np.clip(solid,0,1)
        else: st=TONE['deep']; c=np.stack([np.interp(L,[q for q,_ in st],[col(v)[j] for _,v in st]) for j in range(3)],-1)
        _c[k]=(np.dstack([c*al[...,None],al]).clip(0,1)*255).astype('u1')
    return _c[k]
def cone_of(i,tone):
    k=('cone',i,tone)
    if k not in _c:   # the column laid down and spread: its foot is the point of the cone. Water by numbers leaves the lantern as a full stream, painted water out of the glass itself: there the foam at the base of the column is left out, and its white heart is drawn narrow, so that the blue streams beside it carry the jet
        a=np.asarray(toned('pillar',i,tone)); h,w=a.shape[:2]; X,Y=np.meshgrid(np.arange(720,dtype='f4'),np.arange(620,dtype='f4')); u=(720-X)/720; v=(Y-310)/np.maximum(20+290*u**.72 if DRAWN else 95+215*u**.55 if WET else 26+284*u**.8,1); fade=np.clip((u-.02)/(.03 if WET else .08),0,1)[...,None]; _c[k]=cv2.remap(a,(.5+(np.sign(v)*np.abs(v)**.55 if DRAWN else v)*.42).astype('f4')*w,((.80-u*.79) if DRAWN else (.95-u*.93)).astype('f4')*h,cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT); _c[k]=(_c[k]*fade).astype('u1')
    return _c[k]
def towers():
    if 'tw' not in _c: _c['tw']=np.load(P+'towers.npy') if WET else towers_drawing()   # the sea that stands up at the horizon, or the burning cities
    return _c['tw']
def effect(pc,e,t,T):
    a=t-e['at']; n=e['what']
    if a<0: return
    x=e.get('x',BOSS)*W; y=GY-e.get('y',.30)*W; w=e.get('w',.6)*W; L=e.get('for',.45); q=a/L; rot=math.radians(e.get('rot',0))
    if n in ('slash_a','slash_b','burst','pillar'):
        if q>=1: return
        S=FX[n]; i=min(int(q**.8*13)+(3 if n in('burst','pillar') else 0),12); 
        if 'hot' in e and a<e['hot']: i=min(i,4 if n=='burst' else 3 if n=='pillar' else 1)
        im=toned(n,i,e.get('tone')); g=.72+.28*ease(a/.07)+e.get('grow',.12)*q
        if n.startswith('slash') and a<.055:  # it is drawn along its way in three pictures
            h,ww=im.shape[:2]; v,u=np.mgrid[0:h,0:ww].astype('f4'); c=(.62*ww,.5*h) if n=='slash_a' else (.45*ww,.52*h); an=np.arctan2(v-c[1],u-c[0]) if n=='slash_a' else np.arctan2(v-c[1],u-c[0])
            if n=='slash_a': an=(-an)%(2*np.pi); k=np.clip((.5+(a+.017)/.055*5.6-an)*3,0,1)
            else: an=(an+3.0)%(2*np.pi); k=np.clip(((a+.017)/.055*6.0-an)*3,0,1)
            im=(np.asarray(im)*k[...,None]).astype('u1')
        sx=w/im.shape[1]*g; pc.put(im,x,y,sx*(-1 if 'h' in e.get('flip','') else 1),sx*e.get('tall',1)*(-1 if 'v' in e.get('flip','') else 1),rot,.5,.955 if n=='pillar' else .5,mul=1.08,alpha=e.get('alpha',1),fx=dict(cap=CAP_THIN if n.startswith('slash') else CAP_BIG,thin=e.get('thin',.58 if n.startswith('slash') else .75),slim=e.get('slim',12)))
        lum=(1-q)**2*(.35 if e.get('tone')=='storm' else 1); pc.glow(x,y-(w*.4 if n=='pillar' else 0),w*.8,'#ff5a14',.24*lum); 
    elif n=='cone':   # forward: from her weapon through him and on
        if q<1:
            i=min(int(q**.9*9)+4,12); i=4 if a<e.get('hot',0) else i; im=cone_of(i,e.get('tone')); g=.55+.45*ease(a/.09); sx=w/im.shape[1]*g; pc.put(im,x,y,sx,sx*e.get('tall',1),rot,1.,.5,fx=dict(cap=CAP_BIG,thin=e.get('thin',.75)))
    elif n=='crater':
        if q<1:
            f=ease(a/.08)*(1 if q<.7 else 1-(q-.7)/.3); X,Y=pc.at(x,GY+22); R=w*.5*pc.z*ease(a/.10); d=np.hypot(xx-X,(yy-Y)/.24)/max(R,1); k=(np.clip((1-d)*7,0,1)*.88*f)[...,None]; pc.f=pc.f*(1-k)+lit(.05,.01,.02)*k; rim=np.exp(-((d-1)/.05)**2)*f+np.exp(-((d-.62)/.10)**2)*.5*f; pc.add+=rim[...,None]*lit(1,.42,.07)*(.9 if q<.5 else .9*(1-q)*2)
            for j in range(13): A=j/13*6.283+.2; bx,by=x+math.cos(A)*w*.5,GY+22+math.sin(A)*w*.12; pc.put(stones[j%len(stones)],bx,by-10*math.sin(min(a/.12,1)*3.14),(.36+.16*(j%3))*ease(a/.06)*(1 if q<.8 else (1-q)*5),rot=j*1.7,own=True)
    elif n=='towers':
        if q<1:
            f=ease(a/.25)*(1 if q<.86 else 1-(q-.86)/.14); im=towers(); pc.put(im,x,GY-.315*W+(1-ease(a/.3))*150,w/1500,ax=.5,ay=1,alpha=f,own=True)
            for j in range(0 if WET else 11): X=x+(70+j*136-750)*w/1500; top=(150,230,110,200,60,170,90,215,130,190,100)[j]; Y=GY-.315*W-(560-top+18)*w/1500; k=(j*3+int(T*9))%4+3; pc.put(FX['pillar'][k],X,Y+6,.085*(1+.12*math.sin(T*7+j)),rot=0,ax=.5,ay=.94,alpha=f,fx=dict(cap=CAP_BIG),own=True)
    elif n=='comet':
        if q<1: x1,y1=e['x1']*W,GY-e['y1']*W; u=q**1.4; X,Y=x+(x1-x)*u,y+(y1-y)*u; an=math.atan2(y-y1,x-x1); im=FX['comet'][min(int(a*30)%3,2)]; pc.put(im,X,Y,w/im.shape[1],rot=an,ax=.05,ay=.5,mul=1.1,fx=dict(cap=CAP_THIN,thin=.3)); pc.glow(X,Y,w*.5,'#ffb040',.7)
    elif n=='crack':
        if q<1: im=FX['crack'][0] if WET else _c.setdefault('crack',np.dstack([(lambda c:np.dstack([c[...,0],np.minimum(c[...,1],c[...,0]*.72),np.minimum(c[...,2],c[...,0]*.3)]))(np.asarray(FX['crack'][0])[...,:3].astype('f4')),np.asarray(FX['crack'][0])[...,3]]).astype('u1')); s=w/im.shape[1]*ease(a/.10); f=1 if q<.6 else 1-(q-.6)/.4; pc.put(im,x,GY+20,s,s*1.0,0,.5,.49,alpha=f*.9); pc.put(im,x,GY+20,s,s,0,.5,.49,alpha=f*(.5+.4*math.exp(-a*5)+.1*math.sin(T*19)),add=True)
    elif n=='aura':
        if q<1: im=FX['aura'][int(T*15)%2]; f=win(a,0,L-.15,.12,.15); s=w/im.shape[1]; pc.put(im,x,GY+30,s*(1 if int(T*7.5)%2 else -1),s*(.9+.12*math.sin(T*24)),0,.5,.93,alpha=f,fx=dict(cap=CAP_THIN))
        if q<1: pc.glow(x,y,w*.8,'#ff7a1e',.45*win(a,0,L-.15,.12,.15))
    elif n=='gather':
        embers(pc,e.get('seed',5),x,y,e.get('n',46),e['at'],t,L,e.get('reach',.45),0,suck=True,w=6); f=ease(q)*(q<1); pc.glow(x,y,w*(.25+.5*f),'#ffb84a',.9*f); pc.glow(x,y,w*(.08+.12*f),'#ffffff',1.1*f)
    elif n=='glint':
        if q<1:
            f=math.sin(min(q*1.15,1)*math.pi)**.6 if q<.87 else 0; l=w*(.5+.6*ease(q*2)); pc.glow(x,y,w*.34,'#ffb850',1.0*f); pc.glow(x,y,w*.11,'#ffffff',2*f)
            for A,k in ((.0,1),(math.pi/2,1),(math.pi/4,.45),(-math.pi/4,.45)):
                for ww,aa in ((9,.6),(4,1)): pc.line(x-math.cos(A+rot)*l*k*.6,y-math.sin(A+rot)*l*k*.6,x+math.cos(A+rot)*l*k*.6,y+math.sin(A+rot)*l*k*.6,lit(1,.86,.5) if ww>5 else lit(1,.95,.75)*f+np.float32([0,0,0]),ww,aa*f)
    elif n=='ring':
        if q<1: pc.ring(x,y,w*.5*ease(q),e.get('thick',16)*(1-q)+1,e.get('color','#ffd27a'),(1-q)**1.2*1.2,e.get('flat',1))
    elif n=='embers': embers(pc,e.get('seed',7),x,y,e.get('n',60),e['at'],t,L,e.get('reach',.5),e.get('up',.25),g=e.get('g',0),wide=e.get('wide',0),w=e.get('thick',6))
    elif n=='rocks': rocks(pc,e.get('seed',9),x,GY-10,e.get('n',14),e['at'],t,e.get('reach',.9),e.get('size',70))
    elif n=='dust':
        if q<1:
            r=np.random.default_rng(e.get('seed',1))
            for i in range(16): A=(i%2)*math.pi+r.uniform(-.3,.3); d=w*.5*ease(q)*r.uniform(.3,1); pc.glow(x+math.cos(A)*d,GY+16-abs(math.sin(A))*d*.4,60*r.uniform(.5,1.3)*(1+q),'#5a88a8' if WET else '#8a5a3a',.16*(1-q))
    elif n=='cut':  # thin white line that stays: the blade was faster than the eye
        if q<1: f=1 if q<.75 else 1-(q-.75)/.25; l=w*ease(a/.05)*.5; c,s=math.cos(rot),math.sin(rot); [pc.line(x-c*l,y-s*l,x+c*l,y+s*l,cc,ww*f+1,aa*f) for cc,ww,aa in ((lit(1,.35,.05),20,.45),(lit(1,.8,.4),9,.8),(np.float32([1,1,1]),4,1))]
    elif n=='rays':
        if q<1:
            r=np.random.default_rng(4); X,Y=pc.at(x,y); f=win(a,0,L-.12,.04,.12)
            for i in range(30): A=r.random()*6.28; b=r.uniform(.006,.03); R=1600; p=np.int32([[X+math.cos(A)*w*.3,Y+math.sin(A)*w*.3],[X+math.cos(A-b)*R,Y+math.sin(A-b)*R],[X+math.cos(A+b)*R,Y+math.sin(A+b)*R]]); cv2.fillPoly(pc.add,[p],tuple(float(v) for v in col(e.get('color','#ffb040'))*f*r.uniform(.08,.3)),cv2.LINE_AA)
def say(pc,im,size,x,y,s,alpha=1,ax=.5,**k):   # a word on the screen, and where it stands
    pc.put(im,x,y,s,screen=True,alpha=alpha,ax=ax,**k); p=int(size*.2); w,h=(im.shape[1]-2*p)*s,(im.shape[0]-2*p)*s
    if alpha>.3: pc.words.append((x-im.shape[1]*s*ax+p*s,y-h/2,x-im.shape[1]*s*ax+p*s+w,y+h/2))
def touching(boxes): return sum(a[0]<b[2] and b[0]<a[2] and a[1]<b[3] and b[1]<a[3] for i,a in enumerate(boxes) for b in boxes[:i])
def numbers(pc,sc,t):
    i=-1
    for h in sc.hits:
        for m,v in enumerate(h.get('numbers',[])):
            i+=1; a=t-h['at']-.03-.045*m
            if a<0 or a>h.get('life',1.25 if h.get('big') else .78)+.2: continue
            big=h.get('big',0) and m==0; r=np.random.default_rng(i*7+len(sc.name)); im=word(f'{v:,}',150 if big else 74,*(() if big else ('#ffffff','#fff0cf','#ffd9a0','#4a0a10')))
            life=h.get('life',1.25 if big else .78); s=(1+(.22 if big else .45)*(1-ease(a/.11)))*(1.12 if h.get('core') else 1); row=h.get('row',i%6); f=1 if a<life else max(0,1-(a-life)/.16)
            if big: x,y=.70*W,GY-h.get('ny',.72)*W
            else: x,y=((.60,.50),(.87,.53),(.63,.66),(.86,.73),(.88,.41),(.64,.80))[row%6]; x,y=x*W,GY-y*W-46*ease(a/.6)
            nb=[q['at'] for q in sc.hits if q.get('big') and q['at']>h['at']]; f*=1 if not nb or t<nb[0] else max(0,1-(t-nb[0]+.05)/.05)
            if sc.d.get('total'): f*=min(1,max(0,(sc.d['total']['at']-t)/.12))   # the sum stands alone
            if h.get('on'): x,y=h['x']*W,GY-h['ny']*W-70*a
            half=im.shape[1]*s/2; x=min(max(x,half-10),W-half+10); say(pc,im,150 if big else 74,x,max(y,210 if big else 90),s,alpha=f,tint=np.float32([1,1,1]),mix=.5 if a<.035 else 0)
            if big and f>0: im2=word('Critical',92,'#ffffff','#ffd0c0','#ff5a3a','#4a0410'); say(pc,im2,92,x,max(y,210)-128*s,s,alpha=f)
    tot=sc.d.get('total')
    if tot and t>tot['at']:
        a=t-tot['at']; f=1-smooth((a-tot['for'])/.25); u=ease(a/.35); v=int(tot['sum']*u); s=1+.5*(1-ease(a/.14))
        say(pc,word('Total',54,'#ffffff','#ffe2b0','#ffb060','#30060c'),54,W*.5,250-100*s,s,alpha=f); say(pc,word(f'{v:,}',150),150,W*.5,250,s,alpha=f)
# ---- cut-in
rn=np.random.default_rng(2); _s=cv2.resize(rn.random((150,8)).astype('f4'),(2400,900),interpolation=cv2.INTER_CUBIC); _s2=cv2.resize(rn.random((420,14)).astype('f4'),(2400,900),interpolation=cv2.INTER_LINEAR); BAND=np.clip(_s*.6+_s2*.5,0,1)
def fire_lines(T,speed,h,hot=1.):
    x=int(T*speed)%1200; b=BAND[:h,x:x+1200]; yv=np.abs(np.linspace(-1,1,h))[:,None]; L=np.clip((b-.28)*1.35+(.62-yv*.85)*hot,0,1); st=[(0,'#5a0410'),(.25,'#c01808'),(.5,'#ff7a10'),(.72,'#ffd23c'),(.9,'#ffdf70'),(1,'#ffe9a0')]
    return np.stack([np.interp(L,[s for s,_ in st],[col(c)[k] for _,c in st]) for k in range(3)],-1).astype('f4')
def bar(f,y0,h,k):
    m=np.clip((h*k-np.abs(yy-y0))/1.5,0,1)[...,None]*(.92*k); f[:]=f*(1-m)+np.float32([.05,.02,.05])*m; f+=np.exp(-((np.abs(yy-y0)-h*k)/2.2)**2)[...,None]*k*lit(1,.72,.3)
def ring_of_light(f,X,Y,q,much=.8):
    if 0<q<1: f+=(np.exp(-((np.hypot(xx-X,yy-Y)-q*1150)/(90*(1-q)+20))**2)*(1-q))[...,None]*lit(1,.6,.15)*much
def showcase(pc,c,t,T):
    {'arts':show_arts,'true':show_true,'super':show_super}[c['kind']](pc,c,t,T)
def show_arts(pc,c,a,T):   # calm: a band over the fight. She slides in as three shadows, a disc of light opens
    if a>1.6: return
    f=pc.f; i=ease((a-.08)/.07); o=smooth((a-1.50)/.10); tilt=.095; mid=600; half=300*i; d=(yy-mid)+(W/2-xx)*tilt; m=np.clip((half-np.abs(d))/1.5+.5,0,1)
    if a<.14: streaks(pc,3,T,250,950,'#ffcf70',.7*(1-abs(a/.07-1)),20)
    lines=fire_lines(T,4600,900); src=lines[np.clip((d/(half+1)*449+450).astype(int),0,899),xx.astype(int)]*.82; torn=np.clip((src.max(-1)-(o*1.25-.12))*8,0,1) if o>0 else 1; m=m*torn
    f*=1-.60*win(a,.02,1.40,.1,.18); f[:]=f*(1-m[...,None])+src*m[...,None]; f+=(np.exp(-((np.abs(d)-half)/5)**2)*i*(1-o))[...,None]*np.float32([1,.9,.6]); keep=f.copy()
    out=ease((a-1.30)/.09); px=W*.49-.02*W*(a-.5)-out*1500; s=1130/1500; im=SC['arts_cut']; top=mid-half-26
    def fig(dx,**k): pc.put(im,px+dx,top,s,ax=.5,ay=.02,screen=True,**k)
    sp=1-ease((a-.13)/.20)
    if a>.13:
        if sp>.02:   # she slides in from the side, her own colors drawn out behind her
            for j in range(7,0,-1): fig(sp*620+(j*95)*sp**.6,alpha=.30*(1-j/8))
        fig(sp*620,alpha=1 if sp<.6 else .75)
        r=ease((a-.33)/.13)*330 if a<.47 else 0
        if r>0: k=np.clip((r-np.hypot(xx-W*.47,yy-mid-60))/14,0,1)[...,None]*.16; f[:]=f*(1-k)+np.float32([1,.80,.36])*k
    below=np.clip((np.abs(d)-half)/1.5+.5,0,1)[...,None]*np.clip((yy-mid)/50,0,1)[...,None]; f[:]=f*(1-below)+keep*below
    ring_of_light(f,W*.47,mid+60,.22+(a-.47)/.15*.78 if a>.47 else 0)
    n=ease((a-.18)/.08)*(1-ease((a-1.30)/.09)); bar(f,mid+half+92,58,n)
    if a>.2: pc.put(word(c['name'],84),W*.5-(1-ease((a-.2)/.09))*800+ease((a-1.30)/.09)*1100,mid+half+92,1,screen=True)
def layers(pc,names,cx,cy,z,move,**k):
    for j,n in enumerate(names): pc.put(SC[n],cx+move[j][0]*z,cy+move[j][1]*z,z,ax=.5,ay=.5,screen=True,**k)
def show_true(pc,c,a,T):   # a step up: the whole picture, torn in from the left, red and too large, snaps to its place
    if a>1.12: return
    f=pc.f; keep=f.copy(); L=1.07; i=ease(a/.13); fade=smooth((a-.90)/.18); z=(1+.6*(1-ease(a/.40))+.03*a)*.90; q=min(a/.9,1); e=1-(1-q)**2
    cx,cy=W*.45,H*.50+20; layers(pc,('true_layer_back','true_layer_fire','true_layer_figure','true_layer_blade'),cx,cy,z,((10*(1-e),0),(16*(1-e)-16*e,-8*e),(20*(1-e)-4,0),(26*(1-e)-10,-6*e)))
    red=max(0,1-a/.42); f[:]=f*(1-red)+(f.mean(-1,keepdims=True)*1.15*(np.float32([1,.10,.05])*red+np.float32([1,.45,.12])*(1-red)))*red
    if a>.45: streaks(pc,8,T,40,H-60,'#ff8a30',.5*win(a,.47,.85,.08,.1),16); f+=pc.lin*.6; pc.lin[:]=0
    x=(xx+(H-yy)*.45); edge=np.clip((i*(W+H*.55)-x)/6,0,1)
    if a<.13: f+=np.exp(-((i*(W+H*.55)-x)/26)**2)[...,None]*np.float32([1,.5,.15])
    if fade>0: b=BAND[np.clip((yy*.75).astype(int),0,899),((xx+T*3000)%2300).astype(int)]; edge=edge*np.clip((b-(fade*1.3-.15))*7,0,1)
    f[:]=keep*(1-edge[...,None])+f*edge[...,None]; ring_of_light(f,W*.45,H*.45,(a-.16)/.26,.55)
    n=ease(a/.08)*(1-ease((a-.90)/.12)); bar(f,1062,60,n); s=1+1.0*(1-ease(a/.17)); pc.put(word(c['name'],100),W*.5,1062,s,screen=True,alpha=min(1,.4+a/.17*.6)*(1-smooth((a-.90)/.12)))
def show_super(pc,c,a,T):  # the last form: the whole painting in one color, then close, the look runs along her up to the face, jumps back, frame burns, bursts into light
    if a>=1.38: return   # it burns up and is gone at once: never the painting and the field through each other
    f=pc.f; o=smooth((a-1.27)/.11); al=ease(a/.05); keep=f.copy(); N=('super_layer_back','super_layer_figure','super_layer_hand')
    SEEN=.12   # who it is, at once: first the whole painting stands still, then the look jumps to the weapon and runs up to the face
    if a<SEEN:
        z=.875*(1.10-.4*a); layers(pc,N,W*.50-6,H*.485,z,((0,0),)*3); L=f@np.float32([.3,.5,.2]); k=.62; f[:]=f*(1-k)+(np.float32([.95,.13,.03])*(L*1.45+.05)[...,None])*k
    elif a<.43:
        u=smooth((a-SEEN)/.25); P=np.array([[.30,.62],[.36,.38],[.535,.215]]); v=u*2; k=int(min(v,1.999)); p=P[k]+(P[k+1]-P[k])*(v-k); z=2.35-.15*u; layers(pc,N,W*.5-(p[0]-.5)*1500*z,H*.46-(p[1]-.5)*1500*z,z,((0,0),)*3)
        d=np.array([-(P[k+1]-P[k])[0],-(P[k+1]-P[k])[1]])*1500*z*2*max(0,smooth((a-SEEN+.01)/.25)-smooth((a-SEEN-.01)/.25)); l=float(np.hypot(*d))   # as far as the look moves, the painting is drawn out along its way: no flicker
        if l>6: q=cv2.resize(f,(W//2,H//2),interpolation=cv2.INTER_AREA); m=max(3,int(l*1.1)|1); K=np.zeros((m,m),'f4'); mi=m//2; cv2.line(K,(int(mi-d[0]/l*mi),int(mi-d[1]/l*mi)),(int(mi+d[0]/l*mi),int(mi+d[1]/l*mi)),1.,1); f[:]=cv2.resize(cv2.filter2D(q,-1,K/K.sum(),borderType=cv2.BORDER_REPLICATE),(W,H),interpolation=cv2.INTER_LINEAR)
        L=f@np.float32([.3,.5,.2]); veil=(np.float32([.95,.13,.03])*(L*1.25+.10)[...,None]); k=.88*(1-.5*smooth((a-.22)/.2)); f[:]=f*(1-k)+veil*k
    else:
        b=a-.43; z=.875*(1+.05*b/.87)*(1+.35*(1-ease(b/.09)))*(1+.4*o); q=min(b/.9,1); layers(pc,N,W*.50-6,H*.485,z,((10*(1-q),0),(-12*q,6*(1-q)),(-22*q,8*q)))
        if b<.10: f[:]=f*(1-.55*(1-b/.10))+np.float32([1,.62,.18])*.55*(1-b/.10)
    # frame of light on both sides, it burns
    fr=np.exp(-np.minimum(xx,W-xx)/(26+22*BAND[np.clip((yy*.75).astype(int),0,899),int(T*900)%2300][...]))*(1-o*.6); f+=fr[...,None]*np.float32([1,.52,.12])*(1.1+.12*math.sin(T*9))
    embers(pc,77,W*.5,H*1.0,60,T-a+.40,T,1.0,.1,up=.9,wide=1.1,w=6); g=pc.lin.copy(); pc.lin[:]=0; f+=g
    f[:]=np.minimum(f,1); f[:]=keep*(1-al)+f*al
    if o>0: k=min(1,o*1.3)*.86*(np.clip(1.25-np.hypot(xx-W*.5,yy-H*.45)/900,.35,1))[...,None]; f[:]=f*(1-k)+np.float32([1,.62,.17])*k
    n=ease((a-.16)/.08)*(1-o); bar(f,1068,66,n)
    if a>.23: pc.put(word(c['name'],108),W*.5,1068,(1+1.2*(1-ease((a-.23)/.16)))*(1+.4*o),screen=True,alpha=1-o)
STAT={}
FRONT=[0]
def unlit(enemy,hero,covered):
    """where the glow of the picture stays off: on both figures, so that they keep their own light. Not on water in front of him, or his legs stand in the jet as a pale shape"""
    if enemy is not None and WET: enemy=enemy*(1-covered)
    return np.maximum(0 if enemy is None else enemy,0 if hero is None else hero)
def frame(sc,t,T):
    t0=t; t=t-sc.lead; lt=sc.local(t); d=sc.d; z=1; cx,cy=.5*W,GY-.30*W; r=0
    for c in d.get('camera',[]):
        k=smooth((lt-c['at'])/max(c.get('go',.2),.001))*(1-smooth((lt-c['at']-c['for'])/c.get('back',.3)))
        if k>0: z+=(c.get('zoom',1)-1)*k; cx+=(c.get('x',.5)*W-cx)*k; cy+=(GY-c.get('y',.3)*W-cy)*k
    for h in sc.hits:
        if h.get('on'): continue
        a=lt-h['at']; k=(.13 if h.get('big') else h.get('punch',.02))*min(max(a,0)/.03,1)*math.exp(-max(a,0)*6) if a>=0 else 0; z+=k; cx+=(BOSS*W-cx)*k*4; cy+=(GY-.32*W-cy)*k*4
    sh=0
    for h in d.get('shake',[]):
        a=t-h['at']
        if 0<=a<h['for']+.4: sh=max(sh,h['much']*(1 if a<h['for'] else math.exp(-(a-h['for'])*9)))
    st=math.floor(T*40)/40; pc=Pic((max(z,1),cx,cy,sh*W*noise1(1,st),sh*W*noise1(2,st)*1.1,sh*.12*noise1(5,st)))
    z=pc.z; ox,oy=-270,-300; A=np.float32([[z*math.cos(pc.r),-z*math.sin(pc.r),0],[z*math.sin(pc.r),z*math.cos(pc.r),0]]); X,Y=pc.at(ox,oy); A[:,2]=(X,Y); pc.f=cv2.warpAffine(plate,A,(W,H),flags=cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); plain=cv2.resize(pc.f,(W//6,H//6),interpolation=cv2.INTER_AREA)
    for k in d.get('dark',[]):
        w=win(lt,k['at'],k['at']+k['for'],k.get('in',.08),k.get('out',.25))
        if w>0: c=col(k.get('color','#0a0208')); m=k.get('much',.8)*w; pc.f=pc.f*(1-m)+c*m*(.75+.35*(yy/H)[...,None])
    for k in d.get('flood',[]):
        w=win(lt,k['at'],k['at']+k['for'],.03,.18)
        if w>0: m=k['much']*w; pc.veil=1-(1-pc.veil)*(1-m); pc.f=pc.f*(1-m)+fire_lines(T,4200,900,.55)[np.clip((yy*.75).astype(int),0,899),xx.astype(int)]*col(k.get('color','#ff8a20'))*m   # a veil: much 1 would hide everything behind it
    E=d.get('effects',[]); lay=lambda e:e.get('layer','over')
    for e in E:
        if lay(e)=='back': effect(pc,e,lt,T)
    for e in E:
        if lay(e)=='floor': effect(pc,e,lt,T)
    k,bx,by,*_=body(sc,lt); behind=k.get('behind',0)
    for e in E:
        if lay(e)=='under': effect(pc,e,lt,T)
    if behind: draw_body(pc,sc,lt,T,1)
    if any(lay(e)=='under' and e['what'] in('burst','pillar','cone') and 0<=lt-e['at']<e['for'] for e in E): draw_giant(pc,sc,lt,T,1)
    draw_giant(pc,sc,lt,T)
    for e in E:
        if lay(e)=='mid': effect(pc,e,lt,T)
    for e in E:
        if lay(e)=='over': effect(pc,e,lt,T)
    if not behind: draw_body(pc,sc,lt,T,0)
    if pc.hm is not None: k=1-.93*pc.hm[...,None]; pc.add*=k; pc.lin*=k
    if pc.bm is not None: k=1-.90*pc.bm[...,None]; pc.add*=k; pc.lin*=k
    B=pc.bm if pc.bm is not None else np.zeros((H,W),'f4'); light=(pc.add+pc.lin).mean(-1); cov=1-(1-pc.cov)*(1-np.clip(light/.9,0,1)); STAT.update(mask=B,boss=float((cov>.5)[B>.5].mean()) if (B>.5).any() else 0.,cut=int(sc.show is not None and t0<sc.lead))
    f=np.minimum(pc.f+pc.add+pc.lin,np.maximum(pc.f,CAP_THIN))   # light may brighten, never whiten
    for w in d.get('white',[]):
        a=t-w['at']; q=w.get('much',1)*(1 if a<w['for'] else 1-(a-w['for'])/w.get('out',.2)) if a>=0 else 0
        if q>0: f=f*(1-q)+col(w.get('color','#fffaf0'))*q; pc.veil=1-(1-pc.veil)*(1-q)
    s=cv2.resize(np.clip(f-.72,0,1.2),(W//6,H//6),interpolation=cv2.INTER_AREA); s=cv2.GaussianBlur(s,(0,0),7)+.6*cv2.GaussianBlur(s,(0,0),2); b=cv2.resize(s,(W,H)); who=unlit(pc.bm,pc.hm,pc.cov); b=b*(1-.85*who[...,None] if np.ndim(who) else 1); f+=b*lit(.62,.34,.14)*np.clip(1.25-f.max(-1,keepdims=True)*.6,.25,1); f=np.minimum(f,np.maximum(pc.f,CAP_THIN))
    for j,h in enumerate(sc.hits):   # the only white: a cut along the way of the weapon, a tenth of a second
        big=h.get('big') or h.get('core'); a=t-h['at']
        if 0<=a<.12 and not h.get('on'):
            X,Y=pc.at((BOSS+h.get('cx',.03))*W,GY-h.get('y',.42)*W); A=math.radians(h.get('cut',(-24,38,-62,12,71,-40)[j%6])); u,v=(xx-X)*math.cos(A)+(yy-Y)*math.sin(A),-(xx-X)*math.sin(A)+(yy-Y)*math.cos(A); L=(.34 if big else .22)*W*(.45+.55*ease(a/.04)); v=v-(u/L)**2*L*.10; k=1-smooth((a-.05)/.07); th=(.020 if big else .011)*W*k*np.clip(1-(u/L)**2,0,1)
            hot=np.clip((th-np.abs(v))/2,0,1)[...,None]*k; warm=np.clip((th*2.6+2-np.abs(v))/6,0,1)[...,None]*k*(np.abs(u)<L)[...,None]; f=f*(1-warm)+lit(1,.52,.10)*warm; f=f*(1-hot)+lit(1,.98,.88)*hot
    now,was=[np.clip(cv2.resize(v,(W//6,H//6),interpolation=cv2.INTER_AREA),0,1)@np.float32([.2126,.7152,.0722]) for v in (f,plain)]; hm=pc.hm
    if hm is not None and behind: hm=hm*(1-(pc.bm if pc.bm is not None else 0))*(1-pc.cov)
    come=np.maximum(now-was,0)/np.maximum(1-was,.02); h,w=come.shape
    STAT.update(veil=float(pc.veil),light=float(come.mean()),half=float(max(come[:,:w//2].mean(),come[:,w//2:].mean(),come[:h//2].mean(),come[h//2:].mean())),hero=min(1.,float(hm.sum())/max(pc.whole,1)) if hm is not None else 0.)
    pc.f=f
    numbers(pc,sc,t); STAT['touch']=touching(pc.words)
    if sc.show: showcase(pc,sc.show,t0,T)
    q=win(t0,max(sc.lead,.05),sc.len-.35,.12,.2)*.95; say(pc,word(d['ability'],50,'#ffffff','#ffe2b0','#ffb060','#30060c'),50,40,H-46,1,ax=0,alpha=q)
    if d.get('name') and not sc.show: say(pc,word(d['name'],64),64,W-40,H-50,1,ax=1,alpha=q)
    if not STAT['cut']: STAT['touch']=touching(pc.words)
    o=(np.clip(pc.f,0,1)*255+.5).astype('u1'); STAT['white']=float((o.min(-1)>=204).mean()); return o
if __name__=='__main__':
    if sys.argv[1]=='sheet':
        _,_,out,n,a,b,s=sys.argv[:7]; sc=Score(n); ts=np.arange(float(a),float(b),float(s)); im=[cv2.resize(frame(sc,t,t),(324,360),interpolation=cv2.INTER_AREA) for t in ts]
        for i,t in zip(im,ts): cv2.putText(i,f'{t:.2f}',(4,16),0,.5,(255,255,0),1,cv2.LINE_AA)
        c=6; im+= [np.zeros_like(im[0])]*(-len(im)%c); Image.fromarray(np.vstack([np.hstack(im[i:i+c]) for i in range(0,len(im),c)])).save(out)
    elif sys.argv[1]=='part':  # part out.rgb name first last T0
        _,_,out,n,a,b,T0=sys.argv; sc=Score(n); p=subprocess.Popen(['ffmpeg','-v','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r','60','-i','-','-threads','1','-c:v','libx264','-preset','veryfast','-crf','10','-pix_fmt','yuv444p',out],stdin=subprocess.PIPE)
        for i in range(int(a),int(b)): p.stdin.write(frame(sc,i/60,float(T0)+i/60).tobytes())
        p.stdin.close(); p.wait()
