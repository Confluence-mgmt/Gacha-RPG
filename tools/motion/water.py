"""Water by numbers: what the element needs besides its painted shapes, and a stand-in for each painted shape until it is bought.
Water has a body, a rim and foam. Body: flat bands of blue that run along the shape, dark in the middle. Rim: a thin pale line just inside the edge.
Foam: round white lobes with a blue shadow below. When it goes it tears into ribbons and drops with round edges, it does not burn away.
Everything gives colors multiplied with their alpha, 0 to 1. prep.py calls it."""
import numpy as np,cv2
from links import WATER as STOPS
DEEP,BODY,PALE,FOAM,SHADE=[np.float32(c) for c in((.02,.10,.34),(.05,.30,.72),(.55,.90,1),(.93,1,1),(.42,.72,.95))]
def noise(h,w,seed,fx=6,fy=6,n=3):
    r=np.random.default_rng(seed); o=np.zeros((h,w),'f4'); a=1
    for k in range(n): o+=a*cv2.resize(r.random((fy*2**k+1,fx*2**k+1)).astype('f4'),(w,h),interpolation=cv2.INTER_CUBIC); a*=.5
    o=cv2.equalizeHist(((o-o.min())/(o.max()-o.min())*255).astype('u1')); return o.astype('f4')/255
def sample(n,u,v):   # beyond its edge the pattern runs back, so there is no seam
    h,w=n.shape; back=lambda t:1-np.abs(np.mod(t,2)-1); return cv2.remap(n,(back(u)*(w-1)).astype('f4'),(back(v)*(h-1)).astype('f4'),cv2.INTER_LINEAR)
def step(a,b,v): v=np.clip((v-a)/(b-a),0,1); return v*v*(3-2*v)
def inside(m): return cv2.distanceTransform((m>.5).astype('u1'),cv2.DIST_L2,5).astype('f4')
def lobes(h,w,spots):
    """Many round patches: x, y, radius in pixels -> a mask, and the same a little higher, for the light on them."""
    m=np.zeros((h,w),'f4'); l=m.copy()
    for x,y,r in spots:
        if r>=1.2: cv2.circle(m,(int(x*16),int(y*16)),int(r*16),1.,-1,cv2.LINE_AA,4); cv2.circle(l,(int((x-r*.14)*16),int((y-r*.22)*16)),int(r*.78*16),1.,-1,cv2.LINE_AA,4)
    return m,l
def soft(m): return np.clip((cv2.GaussianBlur(m,(0,0),max(m.shape)*.006)-.5)*5+.5,0,1)   # corners become round, as water draws itself together
def paint(m,flow,foam=(),drops=(),rim=None):
    """m: where water is, 0 to 1. flow: the pattern along its way, 0 to 1. foam, drops: round patches."""
    h,w=m.shape; k=max(h,w); rim=rim or k*.006; d=inside(m); deep=step(rim*2,k*.05,d)
    v=.62*flow+.38*(1-deep*.8); c=DEEP+(BODY-DEEP)*step(.30,.36,v)[...,None]; c=c+(np.float32([.16,.58,.92])-c)*step(.60,.65,v)[...,None]; c=c+(PALE-c)*step(.84,.88,v)[...,None]
    edge=step(rim*.4,rim*.8,d)*(1-step(rim*1.6,rim*2.2,d)); c=c+(PALE*np.float32([1.1,1,1]).clip(0,1)-c)*edge[...,None]; c=np.where((d<rim*.6)[...,None],c*.45+DEEP*.4,c); a=m.copy()
    out=np.dstack([c*a[...,None],a]).astype('f4')
    for spots,white in((drops,False),(foam,True)):
        if not len(spots): continue
        b,l=lobes(h,w,spots); q=(SHADE if white else BODY)+((FOAM if white else PALE)-(SHADE if white else BODY))*l[...,None]; out=out*(1-b[...,None])+np.dstack([q*b[...,None],b])
    return out.clip(0,1)
def along(xy,n,seed,size,off=0.,spread=0.):
    """round patches along a line of points, of uneven size, moved off it"""
    r=np.random.default_rng(seed); t=np.sort(r.random(n)); i=t*(len(xy)-1); j=np.minimum(i.astype(int),len(xy)-2); f=(i-j)[:,None]; p=xy[j]*(1-f)+xy[j+1]*f; g=xy[j+1]-xy[j]; g=g/np.maximum(np.hypot(*g.T),1e-3)[:,None]; o=off+spread*r.random(n)
    return [(p[k,0]+g[k,1]*o[k],p[k,1]-g[k,0]*o[k],size[k] if np.ndim(size) else size*r.uniform(.35,1)) for k in range(n)]
def torn(m,n,q,round_=.012):
    """opens the shape in round holes, more and more. The pattern is softened first: a straight or jagged edge would be broken glass"""
    if q<=0: return m
    n=cv2.GaussianBlur(n,(0,0),max(n.shape)*round_); n=(n-n.min())/max(float(np.ptp(n)),1e-3)
    return m*np.clip((n-q)*14+.5,0,1)
GO=[0,0,0,.02,.10,.20,.32,.44,.55,.66,.76,.86,.94]      # how far each of the thirteen drawings has come apart
def band(xy,wide,h,w,seed,q,crest,flow=2.2):
    """a ribbon along a line of points, wide at each of them; foam on its outer side"""
    m=np.zeros((h,w),'f4'); U=np.zeros((h,w),'f4'); V=np.zeros((h,w),'f4'); yy,xx=np.mgrid[0:h,0:w].astype('f4'); s=4; P=xy[::1]; t=np.linspace(0,1,len(P)); X=xx[::s,::s]; Y=yy[::s,::s]; D=np.full(X.shape,1e9,'f4'); T=np.zeros(X.shape,'f4'); S=T.copy(); Wd=T.copy()
    g=np.gradient(P,axis=0); g/=np.maximum(np.hypot(*g.T),1e-3)[:,None]
    for i in range(len(P)):
        dx,dy=X-P[i,0],Y-P[i,1]; d=np.hypot(dx,dy); k=d<D; D[k]=d[k]; T[k]=t[i]; S[k]=(dx*g[i,1]-dy*g[i,0])[k]; Wd[k]=wide[i]
    D,T,S,Wd=[cv2.resize(v,(w,h),interpolation=cv2.INTER_LINEAR) for v in(D,T,S,Wd)]; n=noise(256,256,seed,5,9); rough=(sample(n,T*2,S/w*3)-.5)*Wd*.35; m=np.clip((Wd+rough-D)*.7+.5,0,1)*(Wd>1.5)
    f=sample(noise(256,256,seed+1,3,12),T*flow*.35-q*.3,S/w*2.2+.5); hole=sample(noise(256,256,seed+2,7,7),T*1.6,S/w*2.5+.5); m=soft(torn(m,hole,q*1.05)) if q else m; r=np.random.default_rng(seed+3); N=len(P); I=(np.clip(r.beta(2.2,2.2,90),.04,.96)*(N-1)).astype(int); foam=[]; drops=[]
    for j,i in enumerate(I):
        o=wide[i]*(.72+.5*r.random())*crest; z=wide[i]*r.uniform(.16,.42)*(1-q)*(1+.4*(j%4==0)); fly=q*w*.10*r.random(); foam.append((P[i,0]+g[i,1]*(o+fly*np.sign(crest)),P[i,1]-g[i,0]*(o+fly*np.sign(crest))+q*q*h*.05,z))
        if j%2: o=wide[i]*crest*(1.3+1.1*r.random()+q*1.5); drops.append((P[i,0]+g[i,1]*o-g[i,0]*w*.03*r.random(),P[i,1]-g[i,0]*o+q*q*h*.06,w*r.uniform(.003,.009)*(1.2-q)))
    foam.sort(key=lambda p:p[2]); return paint(m,f,foam,drops)
def curve(p,n=160):
    """a smooth line through points, x y in shares"""
    p=np.float32(p); t=np.linspace(0,1,len(p)); u=np.linspace(0,1,n); from_=[np.polyfit(t,p[:,k],min(len(p)-1,5)) for k in(0,1)]; return np.stack([np.polyval(c,u) for c in from_],-1).astype('f4')
def slash_a(i,h=660,w=888):
    a=np.linspace(-1.12,1.18,160)*np.pi*.62; xy=np.stack([(.57-np.cos(a)*.33+.10*(np.abs(a)/2)**3)*w,(.5+np.sin(a)*.39)*h],-1).astype('f4'); u=np.linspace(0,1,160); wide=w*.082*np.sin(np.pi*u)**.8*(1-.35*GO[i]); return band(xy,wide,h,w,11,GO[i],-1)
def slash_b(i,n=760):
    xy=curve([(.16,.22),(.42,.07),(.72,.10),(.86,.32),(.70,.62),(.38,.84),(.04,.95)])*n; u=np.linspace(0,1,160); wide=n*.062*np.sin(np.pi*u**.9)**.8*(1-.35*GO[i]); return band(xy,wide,n,n,21,GO[i],1)
def splash(i,n=760):
    q=GO[i]; open_=min(1,.72+.10*i); yy,xx=np.mgrid[0:n,0:n].astype('f4'); X,Y=(xx/n-.5),(yy/n-.5); R=np.hypot(X,Y); A=np.arctan2(Y,X); r=np.random.default_rng(31); m=np.zeros((n,n),'f4'); foam=[]; drops=[]; N=15
    for j in range(N):
        c=j/N*2*np.pi+r.uniform(-.12,.12); L=(.30+.18*r.random()+(.05 if j%3==0 else 0))*open_; bend=r.uniform(-.35,.35); d=(A-c-bend*(R/.5)**1.5+np.pi)%(2*np.pi)-np.pi; s=np.clip(R/L,0,1); wide=(.050+.02*r.random())*(1-s**1.7)**.7*(1-.4*q)+.004; m=np.maximum(m,np.clip((wide-np.abs(d)*R)*n*.6+.5,0,1)*(R<L)); e=c+bend*(L/.5)**1.5; drops.append(((.5+np.cos(e)*L)*n,(.5+np.sin(e)*L+q*q*.04)*n,n*.017*(1.1-q*.7)))
        for k in range(3): z=L*(1.05+.35*r.random()+.25*q); e2=e+r.uniform(-.2,.2); drops.append(((.5+np.cos(e2)*z)*n,(.5+np.sin(e2)*z+q*q*.06)*n,n*r.uniform(.003,.009)*(1.2-q)))
    f=sample(noise(256,256,33,12,4),A/(2*np.pi),R*1.3-q*.4); m=torn(m*(R>.30*q*1.1),sample(noise(256,256,34,14,5),A/(2*np.pi),R*1.6),q); m=soft(m) if q else m
    for k in range(int(46*(1-q)**.7)): a=r.random()*6.28; z=(.02+.10*r.random()**.6)*(1+1.3*q); foam.append(((.5+np.cos(a)*z)*n,(.5+np.sin(a)*z)*n,n*r.uniform(.02,.055)*(1-q)))
    return paint(m,f,foam,drops)
def pillar(i,h=888,w=660):
    q=GO[i]; up=min(1,.70+.12*i); yy,xx=np.mgrid[0:h,0:w].astype('f4'); y=1-yy/h; top=.90*up; s=np.clip(y/top,0,1); n=noise(256,256,41,4,6); half=.150+.20*np.exp(-y*16)+.085*step(.72,1.,s)-.02*np.sin(s*3.1); half=half*(1-.45*q)+(sample(n,yy/h*.9,yy*0+.3)-.5)*.045; mid=.5+.012*np.sin(y*9+q*4); u=(xx/w-mid)/np.maximum(half,.02); cap=(1-np.clip(np.abs(u),0,1)**2)*.05
    m=np.clip((1-np.abs(u))*half*w*.6+.5,0,1)*np.clip((top+cap-y)*h*.5,0,1)*(y>.012); f=sample(noise(256,256,42,12,3),u*.33+y*.38+q*.5,y*.8-i*.07); m=torn(m,sample(noise(256,256,43,16,4),u*.4+y*.3,y*1.1-i*.05),q*1.02,.004); m=soft(m) if q>.4 else m; r=np.random.default_rng(44); foam=[]; drops=[]
    for k in range(70):   # the crown falls over to both sides
        side=r.choice([-1,1]); t=r.random(); x=.5+side*(.03+.30*t)*(1+.2*q); yk=top+.045-.30*t**2.2-.10*q*r.random()+.02*r.normal(); foam.append((x*w,(1-yk)*h,w*(.066-.034*t)*r.uniform(.5,1)*(1-q)**.8))
    for k in range(60): x=.5+r.uniform(-1,1)*(.40+.09*q); foam.append((x*w,(1-.022-.05*(1-abs(x-.5)*2)*r.random())*h,w*r.uniform(.018,.05)*(1-.8*q)))
    for k in range(46): side=r.choice([-1,1]); drops.append(((.5+side*(.18+.28*r.random()*(1+.4*q)))*w,(1-top*(r.random()*.95+.08)+q*q*.10)*h,w*r.uniform(.004,.013)*(1.2-q)))
    return paint(m,f,foam,drops,rim=5)
def comet(i,h=432,w=768):
    q=(0,.06,.42,.72)[i]; yy,xx=np.mgrid[0:h,0:w].astype('f4'); x=xx/w; half=.115*np.clip((1-x)/.9,0,1)**.55*np.clip(x/.05,0,1)**.5; y=(yy/h-.5)*h/w; m=np.clip((half-np.abs(y))*w*.6+.5,0,1); f=sample(noise(256,256,51,3,12),x*.5-q*.4,y*5); r=np.random.default_rng(52)
    for s in(1,-1): t=.118*np.clip(1-x,0,1)**.4*np.cos(x*15+(0 if s>0 else np.pi)); m=np.maximum(m,np.clip((.013*np.clip(1-x,0,1)-np.abs(y-t))*w+.5,0,1)*(x>.08))
    m=torn(m,sample(noise(256,256,53,6,12),x*.8,y*5),q); foam=[((.045+.075*r.random()+.04*q)*w,(.5+r.uniform(-1,1)*.155)*h,w*r.uniform(.012,.034)*(1-q)) for _ in range(40)]; drops=[(r.random()*w,(.5+r.choice([-1,1])*r.uniform(.18,.36))*h,w*r.uniform(.002,.007)) for _ in range(46)]
    return paint(m,f,foam,drops,rim=4)
def aura(i,h=888,w=660):
    """two ribbons of water that turn round her and rise"""
    out=np.zeros((h,w,4),'f4')
    for s in(0,1):
        t=np.linspace(0,1,200); a=t*2*np.pi*1.25+s*np.pi+i*.35; xy=np.stack([(.5+np.cos(a)*(.40-.16*t))*w,(.93-.80*t+np.sin(a)*.055)*h],-1).astype('f4'); p=band(xy,w*.036*np.sin(np.pi*t)**.6*(.75+.25*np.sin(a)),h,w,61+s,.05,1 if s else -1); out=out*(1-p[...,3:])+p
    return out
def ripples(h=432,w=768):
    """a flat pool on the ground, with rings that run out"""
    yy,xx=np.mgrid[0:h,0:w].astype('f4'); X,Y=(xx/w-.5)*2,(yy/h-.5)*2/.62; A=np.arctan2(Y,X); R=np.hypot(X,Y)*(1+.09*(sample(noise(256,256,71,7,3),np.abs(A)/np.pi,A*0+.4)-.5)); m=np.clip((.94-R)*w*.14,0,1); f=.28+.18*sample(noise(256,256,72,8,8),xx/w,yy/h*1.7); a=m*.62; c=DEEP+(BODY-DEEP)*step(.32,.40,f)[...,None]; out=np.dstack([c*a[...,None],a])
    for r,t in((.90,.020),(.66,.016),(.45,.014),(.25,.012)): k=np.exp(-((R-r)/t)**2)*(.55+.45*step(.3,.5,sample(noise(256,256,73,9,3),np.abs(A)/np.pi+r,A*0+r))); out=out*(1-k[...,None])+np.dstack([PALE*k[...,None],k])
    return out.astype('f4')
def drop(k,n=180):
    """a heavy round drop, drawn out in its flight"""
    r=np.random.default_rng(80+k); yy,xx=np.mgrid[0:n,0:n].astype('f4'); X,Y=(xx/n-.5)*2,(yy/n-.5)*2; R=r.uniform(.40,.54); long=r.uniform(.55,1.1)
    m=np.zeros((n,n),'f4')   # balls that get smaller, one behind the other: a round drop with a round tail. A long point reads as a splinter
    for t in np.linspace(0,1,24): m=np.maximum(m,np.clip((R*(1-.80*t**.8)-np.hypot(X,Y-.30+long*t))*n*.5+.5,0,1))
    return paint(soft(m),.35+.3*step(-.2,.6,Y),[(n*(.5-R*.18),n*(.5+.12),n*.05)],rim=7)
def great_wave(wave,h=560,w=1500,turn=True):
    """The sea stands up at the horizon: breakers behind each other over a dark swell. wave: the crescent, painted or by numbers. In place of the cities of the fire.
    Every crest stays clear of the upper edge, and its back runs down into the swell: the painted wave goes on to the edge of its picture and would stand there cut off straight."""
    if not turn: n,m=wave.shape[:2]; v,u=np.mgrid[0:n,0:m].astype('f4'); wave=wave*step(-.012,.012,v/n-np.clip((u/m-.60)/.37,0,1)**1.7-.05*(noise(n,m,97,18,12)-.5)*step(.60,.70,u/m)+.02)[...,None]
    out=np.zeros((h,w,4),'f4'); yy,xx=np.mgrid[0:h,0:w].astype('f4')
    def lay(p): nonlocal out; out=out*(1-p[...,3:])+p
    for j,(line,swell,row) in enumerate(((.42,26,((.10,.42,.60),(.44,.40,.58),(.80,.43,.62))),(.66,20,((.26,.62,.44),(.62,.60,.50),(.97,.63,.42))),(.84,12,()))):
        for cx,cy,z in row:   # the crescent turned over, so that it breaks to the left. A painted wave does so by itself
            hh,ww=wave.shape[:2]; k=z*h*1.15/hh; t=np.radians(-26); c,q=np.cos(t),np.sin(t); A=np.float32([[-c*k,-q*k,0],[-q*k,c*k,0]] if turn else [[k,0,0],[0,k,0]]); A[:,2]=np.float32([cx*w,cy*h])-A[:,:2]@np.float32([ww/2,hh/2]); p=cv2.warpAffine(wave.astype('f4'),A,(w,h),flags=cv2.INTER_AREA); lay(p*np.float32([(.50,.72)[j]]*3+[1]))
        top=line*h+swell*np.sin(xx/w*(9+5*j)+j*2)+swell*.5*np.sin(xx/w*(23+7*j)+j); d=yy-top; m=np.clip(d,0,1); f=sample(noise(256,256,95+j,3,14),xx/w*2+j*.3,d/h*2.2); p=paint(m,f*.78,rim=3); p[...,:3]*=(.42,.60,.80)[j]; lay(p)
    return (out*np.clip((h-yy)/(h*.14),0,1)[...,None]).clip(0,1)
MADE=dict(slash_a=(slash_a,13),slash_b=(slash_b,13),burst=(splash,13),pillar=(pillar,13),comet=(comet,4),aura=(aura,2))
# painted pictures on black -> the thirteen drawings: which one shows, and how far it has come apart
PLAN=[(0,0),(0,0),(0,.02),(0,.12),(0,.30),(0,.55),(1,0),(1,.20),(1,.45),(2,0),(2,.30),(2,.60),(2,.82)]
def from_black(a):
    """black is nothing: the darkest blue of a body stays whole, as a floor below its color"""
    k=step(.05,.22,a.max(-1)); return np.dstack([np.maximum(a*k[...,None],DEEP*k[...,None]*.8),k]).astype('f4')
def column(p):
    """one painted column -> the thirteen drawings: it shoots up out of its base, stands, and tears along its streams into threads and drops"""
    a=from_black(p); h,w=a.shape[:2]; rows=np.flatnonzero(a[...,3].max(1)>.5); base=rows[-1]+1; n=noise(h,w,47,34,5,3); m=noise(h,w,48,26,34,3); yy,xx=np.mgrid[0:h,0:w].astype('f4'); out=[]
    for i,q in enumerate(GO):
        tall=(.62,.84,.96)[i] if i<3 else 1+.05*q; y=base-(base-yy)/tall; b=cv2.remap(a,.5*w+(xx-.5*w)*(1+.05*q),np.where(yy>base,yy,y).astype('f4'),cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
        if q>0:
            up=np.clip((base-yy)/max(base-rows[0],1),0,1); low=step(.30,.05,up); v=(n*(1-low)+m*low)*.80+.20*(1-up); lo,hi=np.quantile(v[a[...,3]>.5],[q*.98,min(q*.98+.02,1)]); k=np.clip((v-lo)/max(hi-lo,1e-3),0,1); rim=np.clip(1-np.abs(v-hi)*40,0,1)*k; b=np.dstack([b[...,:3]*(1-.6*rim[...,None])+PALE*.6*rim[...,None]*b[...,3:],b[...,3]])*k[...,None]
        cool=(1,1,1,1,.86,.80,.76,.73,.70,.68,.66,.64,.62)[i]; b[...,:3]*=np.float32([cool**1.5,cool**1.1,cool**.6])   # bright for its first moment, then the blue takes over: the light of a picture has a limit
        out.append(b)
    return np.stack(out).clip(0,1)
def going(p,out_of=None):
    """one painted shape -> the thirteen drawings: it opens along its own light and dark, so that streams become threads. out_of: the point it bursts out of, in shares"""
    a=from_black(p); h,w=a.shape[:2]; yy,xx=np.mgrid[0:h,0:w].astype('f4'); L=cv2.GaussianBlur(a[...,:3].max(-1),(0,0),max(h,w)*.004); v=.60*noise(h,w,57,22,22,3)+.40*L; out=[]
    if out_of is not None: e=np.minimum(np.minimum(xx,w-1-xx),np.minimum(yy,h-1-yy))/max(h,w); a=a*step(0,.05,e-.05*noise(h,w,58,30,30,2))[...,None]   # a jet that runs over the edge of the picture ends ragged, not cut
    for i,q in enumerate(GO):
        k=1 if out_of is None else (.66,.86,.97)[i] if i<3 else 1+.06*q
        b=a if k==1 else cv2.remap(a,(xx-out_of[0]*w)/k+out_of[0]*w,(yy-out_of[1]*h)/k+out_of[1]*h,cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
        if q>0: lo,hi=np.quantile(v[a[...,3]>.5],[q*.97,min(q*.97+.03,1)]); b=b*np.clip((v-lo)/max(hi-lo,1e-3),0,1)[...,None]
        cool=(1,1,1,1,.92,.86,.82,.78,.74,.71,.68,.66,.64)[i]; out.append(b*np.float32([cool**1.5,cool**1.1,cool**.6,1]))
    return np.stack(out).clip(0,1)
def pool(p):
    """the painted pool for the floor, a little darker: the players lay its light over it a second time"""
    return from_black(p)*np.float32([.72,.72,.72,.92])
def flecks(p,many=12,n=180):
    """the spray that flies free of a painted shape, one fleck on each picture: drops in the hand of the painter"""
    a=from_black(p); k,lab,box,_=cv2.connectedComponentsWithStats((a[...,3]>.35).astype('u1'),connectivity=8); own=[j for j in range(1,k) if 25<=box[j,4]<1500 and max(box[j,2:4])<2.6*min(box[j,2:4])]; out=[]
    for j in sorted(own,key=lambda j:(-box[j,4],j))[:many]:
        x,y,w,h=box[j,:4]; q=a[y:y+h,x:x+w]*(lab[y:y+h,x:x+w]==j)[...,None]; z=.42*n/max(w,h); q=cv2.resize(q,(max(1,round(w*z)),max(1,round(h*z))),interpolation=cv2.INTER_CUBIC).clip(0,1); hard=step(.35,.65,q[...,3])[...,None]; q=np.dstack([np.minimum(q[...,:3]/np.maximum(q[...,3:],.2),1)*hard,hard]); o=np.zeros((n,n,4),'f4'); t,l=(n-q.shape[0])//2,(n-q.shape[1])//2; o[t:t+q.shape[0],l:l+q.shape[1]]=q; out.append(o)
    return out
def sequence(name,painted):
    if name=='pillar' and len(painted)==1: return column(painted[0])
    if name in('burst','slash_a','slash_b') and len(painted)==1: return going(painted[0],(.54,.60) if name=='burst' else None)
    h,w=painted[0].shape[:2]; D=[from_black(cv2.resize(p,(w,h),interpolation=cv2.INTER_AREA)) for p in painted]; n=noise(h,w,len(name)*7+3,7,7,2); out=[]
    if len(D)==1: plan=[(0,q) for q in((0,0) if name=='aura' else (0,.06,.42,.72))]
    else: plan=PLAN
    for i,q in plan:
        a=D[i]; k=np.clip((n-q)*14+.5,0,1) if q>0 else np.ones((h,w),'f4')
        if q>0: rim=np.clip(1-np.abs(n-q-.03)*26,0,1)*(a[...,3]>.5); a=np.dstack([a[...,:3]*(1-rim[...,None])+PALE*rim[...,None]*a[...,3:],a[...,3]])*k[...,None]   # where it opens it gets a pale rim, as water does
        if q>0 and i+1<len(D): a=a+D[i+1]*(1-a[...,3:])
        out.append(a)
    return np.stack(out)
