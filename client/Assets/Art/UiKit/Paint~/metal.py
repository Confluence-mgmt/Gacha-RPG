# One family of metal for every frame of the game (T-250): a bevel that is lit from above left, and painted plates in it. Used by calm.py, by ../../Banners/Paint~/console.py and by
# ../../../Game/RaidScreens/Paint~/raid.py, so that no page shows two kinds of frames beside each other. Drawn by code alone.
import os,sys;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from kit import *
INK='#0B0908'
# From the side that lies in the shade to the one that catches the light.
GOLD=[(0,'#3A1E07'),(.3,'#8E5817'),(.55,'#DB9F3E'),(.8,'#FFDC7E'),(1,'#FFFAE0')]
BRONZE=[(0,'#1C120A'),(.35,'#57401F'),(.6,'#8C6C38'),(.85,'#C9A667'),(1,'#F0DDB0')]
STEEL=[(0,'#0C121C'),(.35,'#2E3E58'),(.6,'#566D92'),(.85,'#91A8CA'),(1,'#CFDDF0')]
IRON=[(0,'#0F0C0A'),(.4,'#39312A'),(.65,'#655848'),(.88,'#9A8A6E'),(1,'#C6B692')]
S=4
def rgb(c): return tuple(int(v) for v in hexc(c))
def hexs(c): return '#%02X%02X%02X'%tuple(int(round(min(255,max(0,v)))) for v in c)
def mix(a,b,k): return hexs(hexc(a)*(1-k)+hexc(b)*k)
def lum(c): v=hexc(c)/255;v=np.where(v<=.04045,v/12.92,((v+.055)/1.055)**2.4);return float(v@np.array([.2126,.7152,.0722]))
def toned(c,l):
    """The same color, as light as l (WCAG luminance): darker by black, lighter by white."""
    dark=lum(c)>l;lo,hi=0,1
    for _ in range(24):
        m=(lo+hi)/2;x=lum(mix(c,'#000000' if dark else '#FFFFFF',m));lo,hi=(m,hi) if (x>l)==dark else (lo,m)
    return mix(c,'#000000' if dark else '#FFFFFF',(lo+hi)/2)
def solid(w,h,c): return Image.new('RGBA',(w,h),rgb(c)+(255,))
def depth(m):
    """How far each point lies inside, and which way is out."""
    a=np.pad(np.asarray(m),2);d=cv2.distanceTransform((a>127).astype('u1'),cv2.DIST_L2,5);e=cv2.GaussianBlur(d,(0,0),1.6);gy,gx=np.gradient(e);n=np.hypot(gx,gy)+1e-6
    return tuple(v[2:-2,2:-2] for v in (d,-gx/n,-gy/n))
def bevel(o,m,start,width,pal,lit=(-.42,-.91),down=False,flat=.0):
    """A round bar of metal along the edge, from start to start + width inside of m (all in pixels of o)."""
    d,ox,oy=depth(m);t=np.clip((d-start)/width,0,1);k=.5+.5*(ox*lit[0]+oy*lit[1])*np.cos(np.pi*t)*(1-flat);k=np.clip(k,0,1)**(1.9 if down else 1.0)
    a=np.stack([np.interp(k,[s for s,_ in pal],[hexc(c)[j] for _,c in pal]) for j in range(3)],-1);al=np.clip(d-start+.5,0,1)*np.clip(start+width-d+.5,0,1)*(np.asarray(m)>0)
    o.alpha_composite(Image.fromarray(np.dstack([a,al*255]).clip(0,255).astype('u1')))
def inside(m,i): d=depth(m)[0];return Image.fromarray((np.clip(d-i+.5,0,1)*255).astype('u1'))
def stuff(w,h,stops,grain=2.4,seed=1,sheen=.10):
    """A painted surface: grain in three sizes, a soft light from above. w and h are pixels."""
    a=np.asarray(grad(w,h,stops)).astype('f4')[...,:3];r=np.random.default_rng(seed);n=0
    for s,k in ((1.1*S/2,.5),(3.2*S/2,.8),(9*S/2,1.0)):
        q=cv2.GaussianBlur(r.normal(0,1,(h,w)).astype('f4'),(0,0),s);n=n+k*q/q.std()
    y,x=np.mgrid[0:h,0:w];lit=np.clip(1-np.hypot((x/w-.5)/.9,(y/h+.1)/.8),0,1)**1.4
    a=a*(1+sheen*2.2*lit)[...,None]+n[...,None]*grain*(a.mean()/110+.22);return Image.fromarray(a.clip(0,255).astype('u1')).convert('RGBA')
def slab(w,h,stops,rim=STEEL,width=4,c=11,drop=0,poly=None,body=None,down=False,grain=2.4,seed=1,out=1.3,well=.5,light_=.0,between=None,sheen=.10):
    """One plate: a shadow under it, a dark line, the bevelled rim, and the surface, on which the rim throws a shadow. between: what is painted on the surface before that. w and h are units of the screen."""
    W,H=w*S,h*S;o=Image.new('RGBA',(W,H));q=[(x*S,y*S) for x,y in (poly(w,h-drop) if poly else cutc(w,h-drop,0,c))];m=mask(W,H,q,ss=2)
    if drop:
        sh=mask(W,H,[(x,y+drop*S*.9) for x,y in q],ss=1,blur=drop*S*.34);lay(o,solid(W,H,'#000000'),sh.point(lambda v:int(v*.72)))
    lay(o,solid(W,H,INK),m);i=(out+width+.7)*S;n=inside(m,i)
    b=body.resize((W,H),Image.LANCZOS) if body is not None else stuff(W,H,stops,grain,seed,sheen)
    if between: between(b)
    lay(o,b,n);a=np.asarray(n).astype('f4')
    up=cv2.warpAffine(a,np.float32([[1,0,0],[0,1,(7 if down else 3.2)*S]]),(W,H));up=cv2.GaussianBlur(up,(0,0),(3.2 if down else 1.7)*S);lay(o,solid(W,H,'#000000'),Image.fromarray(((a*(255-up)/255)*(.85 if down else well)).clip(0,255).astype('u1')))
    if light_ and not down: # the lower inner edge gives a little light back
        lo=cv2.warpAffine(a,np.float32([[1,0,0],[0,1,-1.4*S]]),(W,H));lay(o,solid(W,H,'#FFFFFF'),Image.fromarray(((a*(255-lo)/255)*light_).clip(0,255).astype('u1')))
    bevel(o,m,out*S,width*S,rim,down=down);return o.resize((w,h),Image.LANCZOS)
