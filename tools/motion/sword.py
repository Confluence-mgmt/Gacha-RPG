"""The one right weapon laid into every drawing: cut from an approved drawing, turned in whole pixels, colors kept. Free.
  run.sh sword.py weapon.json     what is in it: README.md. The colors of skin, hair and gold are those of Kaeda."""
import sys,json,numpy as np
from PIL import Image
from scipy import ndimage as nd
C=json.load(open(sys.argv[1])); B=C['from']; MG,MT=C['guard'],C['tip']; L=float(np.hypot(MT[0]-MG[0],MT[1]-MG[1]))
def scale2(a):
    p=np.pad(a,((1,1),(1,1)),mode='edge'); c=p[1:-1,1:-1]; u,d,l,r=p[:-2,1:-1],p[2:,1:-1],p[1:-1,:-2],p[1:-1,2:]; o=np.repeat(np.repeat(c,2,0),2,1); ok=(u!=d)&(l!=r)
    o[::2,::2]=np.where(ok&(l==u),l,c); o[::2,1::2]=np.where(ok&(u==r),r,c); o[1::2,::2]=np.where(ok&(l==d),l,c); o[1::2,1::2]=np.where(ok&(d==r),r,c); return o
def pack(a): a=a.astype(np.int64); return np.where(a[...,3]>0,(a[...,0]<<16)|(a[...,1]<<8)|a[...,2]|(1<<24),0)
def axes(g,t,shape):
    d=np.array(t,float)-g; d/=np.hypot(*d); y,x=np.mgrid[:shape[0],:shape[1]]; return (x-g[0])*d[0]+(y-g[1])*d[1],-(x-g[0])*d[1]+(y-g[1])*d[0],d
def master():
    a=np.array(Image.open(B).convert('RGBA')); t,u,_=axes(MG,MT,a.shape); r,g,b=[a[...,i].astype(int) for i in range(3)]
    skin=(r>225)&(g>140)&(g<215)&(b>100)&(b<190)&(r-b>45); hair=(r>110)&(g<75)&(b<60)
    gold=(r>150)&(g>90)&(b<90)&(r-b>90)
    m=(a[...,3]>0)&(t>1)&(np.abs(u)<17.5)&~(gold&(t<7))&~(skin&(t<3))&~(hair&(t<14)); lab,n=nd.label(m,np.ones((3,3))); m=lab==1+np.argmax(nd.sum(m,lab,range(1,n+1))); a[~m]=0; good=m&(t>8)&nd.binary_erosion(m,iterations=2); ix=nd.distance_transform_edt(~good,return_distances=False,return_indices=True); f=(t>1)&(t<9)&(np.abs(u)<12.6)&(~m|gold); a[f]=a[ix[0][f],ix[1][f]]; dk=(a[...,3]>0)&(a[...,:3].astype(int).sum(2)<230)&(t>1)&(t<16)&(np.abs(u)<11); ok=(a[...,3]>0)&~dk&(t>4); jx=nd.distance_transform_edt(~ok,return_distances=False,return_indices=True); a[dk]=a[jx[0][dk],jx[1][dk]]; return a
M=master(); _o=np.array(Image.open(B).convert('RGBA')); _c,_n=np.unique(pack(_o)[_o[...,3]>0],return_counts=True); DARK=min((c for c,n in zip(_c,_n) if n>120),key=lambda c:(c>>16&255)+(c>>8&255)+(c&255))
def turned(g,t,shape=(256,256),K=8):
    p=pack(M); 
    for _ in range(3): p=scale2(p)
    d0=np.array(MT)-MG; d1=np.array(t,float)-g; th=np.arctan2(d1[1],d1[0])-np.arctan2(d0[1],d0[0]); c,s=np.cos(th),np.sin(th)
    y,x=np.mgrid[:shape[0]*K,:shape[1]*K]; X=(x+.5)/K-.5-g[0]; Y=(y+.5)/K-.5-g[1]; sx=c*X+s*Y+MG[0]; sy=-s*X+c*Y+MG[1]
    ix=np.round((sx+.5)*8-.5).astype(int); iy=np.round((sy+.5)*8-.5).astype(int); ok=(ix>=0)&(iy>=0)&(ix<2048)&(iy<2048); v=np.zeros(ix.shape,np.int64); v[ok]=p[iy[ok],ix[ok]]
    v=v.reshape(shape[0],K,shape[1],K).transpose(0,2,1,3).reshape(shape[0],shape[1],-1); s_=np.sort(v,2); best=np.zeros(shape,np.int64); n=np.zeros(shape,int); run=np.ones(shape,int); cnt=run.copy(); best=s_[...,0].copy()
    for i in range(1,K*K):
        same=s_[...,i]==s_[...,i-1]; run=np.where(same,run+1,1); w=run>cnt; best=np.where(w,s_[...,i],best); cnt=np.maximum(cnt,run)
    # an outline that lost to the air stays one pixel wide
    w=nd.binary_opening(best>0,np.ones((2,2))); best=np.where(w,best,0); e=w&~nd.binary_erosion(w); best[e]=DARK; return best
if __name__=='__main__':
    for n,o in C['drawings'].items():
        g,t=o['guard'],o['tip']; a=np.array(Image.open(o['in']).convert('RGBA')); p=pack(a); tt,uu,d=axes(g,t,p.shape); far=np.hypot(t[0]-g[0],t[1]-g[1]); r,gg,b=[a[...,i].astype(int) for i in range(3)]
        skin=(r>225)&(gg>140)&(gg<215)&(b>100)&(b<190)&(r-b>45)
        old=((tt>o.get('start',2))&(tt<far+4)&(np.abs(uu)<11.5)) if not o.get('above') else ((tt>2)&(np.abs(uu)<13)); 
        gold=(r>120)&(b<100)&(r-b>60)&(np.abs(tt)<=3.6)&(np.abs(uu)<17); edge=nd.binary_dilation(gold)&(np.abs(tt)<=3.6)&(p>0); hand=skin&(tt<8); old&=~(gold|edge|hand)
        if o.get('behind'): gold=edge=hand=np.zeros_like(old)
        q=np.where(old,0,p); to=o.get('to') or (g[0]+d[0]*L,g[1]+d[1]*L); w=turned(np.array(g,float),to)
        if o.get('floor'): w[o['floor']:]=0
        q=np.where((w>0)&(tt>0)&((q==0)|(not o.get('behind')))&~(gold|edge|hand),w,q)
        lab,k=nd.label(q>0,np.ones((3,3))); z=nd.sum(q>0,lab,range(1,k+1)); q[~np.isin(lab,1+np.where(z>=12)[0])]=0
        out=np.zeros((256,256,4),np.uint8); out[...,0]=q>>16&255; out[...,1]=q>>8&255; out[...,2]=q&255; out[...,3]=255*(q>0); Image.fromarray(out).save(o['out']); print(n,'colors',len(np.unique(q))-1)
