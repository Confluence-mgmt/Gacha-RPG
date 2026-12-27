"""Everything the small figure needs beyond the bought drawings, by code, in whole pixels of the art, free:
the weapon in three states (whole, breaking, freed) and the smears of a swing with a bent blade. prep.py calls it; the points stand under "weapon" in sources.json, see README.md"""
import numpy as np
from PIL import Image
from scipy import ndimage as nd
rn=np.random.default_rng(4); N1=nd.gaussian_filter1d(rn.random(400),.9); N1=(N1-N1.min())/np.ptp(N1); HX=lambda c:np.array([int(c[i:i+2],16) for i in(1,3,5)])
yy,xx=np.mgrid[:256,:256]
def axes(g,t): d=np.array(t,float)-g; n=np.hypot(*d); d/=n; return (xx-g[0])*d[0]+(yy-g[1])*d[1],-(xx-g[0])*d[1]+(yy-g[1])*d[0],n
def parts(a):
    r,g,b=[a[...,i].astype(int) for i in range(3)]; on=a[...,3]>0
    return on,on&(r>110)&(g<88)&(b<62)&(r-g>60),on&(r>225)&(g>140)&(g<215)&(b>100)&(b<190)&(r-b>45),(r,g,b)
def blade(a,g,t):
    along,side,n=axes(g,t); on,hair,skin,_=parts(a); m=on&(along>4)&(along<n+4)&(np.abs(side)<14)&~hair&~skin; return nd.binary_opening(m,np.ones((2,2))),along,side,n
def breaking(a,g,t,k):   # the cracks in the shell are wide open and burn
    m,al,si,n=blade(a,g,t); o=a.copy(); r,gg,b=parts(a)[3]; shell=m&(r-b>22)&(r+gg+b>230); crack=m&(r-b>140)&(gg<165)&(r>190)&(gg>70)
    p=(np.sin(al*.55+si*.9+np.sin(si*.7+al*.21)*2)>.94)&shell&(al>8); hot=crack|p; wide=nd.binary_dilation(hot)&(shell|crack); o[wide,:3]=HX('#ff7a14'); o[hot,:3]=HX('#ffd24a' if k%2 else '#ffbe30'); o[hot&((xx+yy+k)%5==0),:3]=HX('#fff0b0'); return o
def freed(a,g,t,k):   # no shell any more: a blade of fire, tongues lick back from its edges
    m,al,si,n=blade(a,g,t); o=a.copy(); on=a[...,3]>0; body=on&~nd.binary_dilation(m); o[m]=0; free=~body&(al>2)
    end=n+3; q=np.clip(al/end,0,1); half=np.where(q<.72,9.5,9.5*(1-q)/.28); tongue=9*N1[(np.clip(al*1.0+si.clip(-1,1)*37-k*7,-90,300).astype(int)+90)%400]*np.clip(q*4,0,1)*(1-q*.5); w=np.abs(si)
    for c,lim in (('#7a1208',half+tongue+1.2),('#e8400e',half+tongue),('#ff8c1c',half+tongue*.45),('#ffc63a',half-1.5),('#fff0b4',half-5)): z=free&(al<end)&(w<lim); o[z,:3]=HX(c); o[z,3]=255
    return o
def smear(a,g,t,came,state,C):   # the swing that led into this drawing: the blade bent, its tip behind, long strokes after it
    m,al,si,n=blade(a,g,t); o=a.copy(); body=(a[...,3]>0)&~nd.binary_dilation(m); o[m]=0; tone={0:('#f4f1ea','#ffe2a0','#f0a040','#b8481c'),1:('#fff2c0','#ffcf55','#ff8a1e','#b02a0c'),2:('#fff6cc','#ffc83c','#ff6e14','#8e1408')}[state]
    a1=np.arctan2(t[1]-g[1],t[0]-g[0]); sw=np.radians(came); r=np.hypot(xx-g[0],yy-g[1]); ph=np.arctan2(yy-g[1],xx-g[0]); sg=np.sign(sw); R=n*1.04; bend=.32*(np.clip(r/R,0,1.2))**2; d=(sg*(ph-a1)-bend)%(2*np.pi); long=abs(sw)*(.35+.65*N1[(r*1.0).astype(int)%400])*np.clip(r/R*1.4,0,1); q=d/np.maximum(long,17/np.maximum(r,2))
    ok=(r>4)&(r<R)&(q<1)&~body; ok&=~((q>.62)&((xx+yy)%2==0)&(q>.62))
    lead=d*r<15; mast=C['_m']; L=np.hypot(C['tip'][0]-C['guard'][0],C['tip'][1]-C['guard'][1]); am=(np.clip(r*L/R,0,L)); u=np.clip(d*r-10,-10,10); gx,gy=C['guard']; dx,dy=(C['tip'][0]-gx)/L,(C['tip'][1]-gy)/L; sx=np.round(gx+am*dx-u*dy).astype(int).clip(0,255); sy=np.round(gy+am*dy+u*dx).astype(int).clip(0,255); v=mast[sy,sx]
    for lim,c in ((1,tone[3]),(.72,tone[2]),(.45,tone[1]),(.24,tone[0])): z=ok&(q<lim); o[z,:3]=HX(c); o[z,3]=255
    if state==0: z=ok&lead&(v[...,3]>0); o[z]=v[z]
    return o
def clean(a): l,k=nd.label(a[...,3]>0,np.ones((3,3))); z=nd.sum(a[...,3]>0,l,range(1,k+1)); a=a.copy(); a[~np.isin(l,1+np.where(z>=14)[0])]=0; return a
def make(D,C):
    """D: name -> drawing of 256 x 256. C: from (name of the drawing with the best weapon), guard, tip, drawings {name: guard, tip, smears {new name: degrees it came}}"""
    C=dict(C,_m=D[C['from']]); out=dict(D)
    for n,v in C['drawings'].items():
        a,g,t=D[n],v['guard'],v['tip']
        for k in range(2): out[f'{n}~1{k}']=breaking(a,g,t,k)
        for k in range(3): out[f'{n}~2{k}']=freed(a,g,t,k)
        for s,came in v.get('smears',{}).items():
            for st in range(3): out[f'{s}~{st}']=smear(a,g,t,came,st,C)
    return {k:clean(v) for k,v in out.items()}
