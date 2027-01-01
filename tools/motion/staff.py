"""The one right staff of Maren laid into every drawing, cut from her approved still and turned in whole pixels, colors kept. Free.
  run.sh staff.py weapon_u02.json <folder with the drawings> <folder for the ready ones>
The wood is stiff and turns round the hand; the lantern hangs from its hook and stays upright, or swings behind the movement.
For each drawing: `guard` the hand that holds it, `turn` degrees (0 upright, 90 its top to the left, -90 to the right), `swing` degrees of the lantern,
`level` {up, far} (a staff held level or pointing down: the bend rises that high and reaches that far ahead, the lantern hangs free from its tip), `front` (it lies on top of the body everywhere), `behind` (the body covers it), `hold` pixels of the shaft below the hand (left out: as long as it is), `floor` nothing below this row, `grip` how many pixels higher on the shaft the hand sits.
`cloth` an outline of cape that the old lantern hid.
`tip`, the middle of the lantern, is worked out here and written back: links.py asks for it."""
import sys,json,numpy as np
from pathlib import Path
from PIL import Image
from scipy import ndimage as nd
from scipy.interpolate import PchipInterpolator
HAND,HOOK,LAMP=(95.5,171),(70,85),(69.5,110)   # in the still: the grip, where the lantern hangs, its middle
def channels(a): return [a[...,i].astype(int) for i in range(4)]
def skin(a): r,g,b,al=channels(a); return (al>0)&(r>200)&(g>120)&(g<225)&(b>90)&(b<200)&(r-b>45)&(r-g>25)
def cut(still):
    """the still -> wood, lantern, body, each on its own 256 x 256"""
    a=np.array(still); al=a[...,3]>0; y,x=np.mgrid[:256,:256]; r,g,b,_=channels(a); violet=(b>r+8)&(r>g+10)
    lamp=al&(x<86)&(y>87)&(y<137); hook=al&(x<74)&(x>66)&(y>=80)&(y<89)&(r-b>70); wood=al&(x<np.where(y<142,108,104))&~lamp&~hook&~(violet&(y>150))&((y<163)|(x<100)); hand=nd.binary_dilation(skin(a),iterations=2)&(y>160)&(y<182); wood&=~hand; lamp|=hook
    one=lambda m: np.where(m[...,None],a,0).astype('u1'); w=one(wood); rows=np.where((w[...,3]>0).any(1)&(np.arange(256)>184))[0]
    for k,row in enumerate(range(160,185)): w[row]=np.where((x[row]<100)[:,None],w[186+k%24],w[row])   # the shaft below the hand is like the shaft above it
    return w,one(lamp),one(al&~wood&~lamp)
def scale2(p):
    q=np.pad(p,1,mode='edge'); c=q[1:-1,1:-1]; u,d,l,r=q[:-2,1:-1],q[2:,1:-1],q[1:-1,:-2],q[1:-1,2:]; o=np.repeat(np.repeat(c,2,0),2,1); ok=(u!=d)&(l!=r)
    o[::2,::2]=np.where(ok&(l==u),l,c); o[::2,1::2]=np.where(ok&(u==r),r,c); o[1::2,::2]=np.where(ok&(l==d),l,c); o[1::2,1::2]=np.where(ok&(d==r),r,c); return o
def darkest(a): c,n=np.unique(a[a[...,3]>0][:,:3],axis=0,return_counts=True); c=c[n>40].astype(int); return c[c.sum(1).argmin()]
def turned(a,pivot,to,deg,dark=None):
    """a drawing turned round a point and put elsewhere, in whole pixels and its own colors"""
    p=np.where(a[...,3]>0,(a[...,0].astype(np.int64)<<16)|(a[...,1].astype(np.int64)<<8)|a[...,2]|(1<<24),0)
    if deg%360==0: out=nd.shift(p,(round(to[1]-pivot[1]),round(to[0]-pivot[0])),order=0,cval=0)
    else:
        for _ in range(3): p=scale2(p)
        K=6; t=-np.radians(deg); c,s=np.cos(t),np.sin(t); y,x=np.mgrid[:256*K,:256*K]; X,Y=(x+.5)/K-.5-to[0],(y+.5)/K-.5-to[1]; u=np.round((c*X+s*Y+pivot[0]+.5)*8-.5).astype(int); v=np.round((-s*X+c*Y+pivot[1]+.5)*8-.5).astype(int); ok=(u>=0)&(v>=0)&(u<2048)&(v<2048); z=np.zeros(u.shape,np.int64); z[ok]=p[v[ok],u[ok]]
        z=np.sort(z.reshape(256,K,256,K).transpose(0,2,1,3).reshape(256,256,-1),2); out=z[...,0].copy(); run=np.ones((256,256),int); most=run.copy()
        for i in range(1,K*K): run=np.where(z[...,i]==z[...,i-1],run+1,1); w=run>most; out=np.where(w,z[...,i],out); most=np.maximum(most,run)
        on=out>0; edge=on&~nd.binary_erosion(on); d=darkest(a) if dark is None else dark; out[edge]=int(d[0])<<16|int(d[1])<<8|int(d[2])|1<<24
    return np.dstack([out>>16&255,out>>8&255,out&255,255*(out>0)]).astype('u1')
def spin(p,pivot,to,deg): t=np.radians(deg); x,y=p[0]-pivot[0],p[1]-pivot[1]; return to[0]+np.cos(t)*x+np.sin(t)*y,to[1]-np.sin(t)*x+np.cos(t)*y
CROOK=112   # above this row the wood of the still bends to its hook
def crook(a,wood,end,deg,o):
    """a staff held level: the bend rises out of the shaft and reaches ahead, so that the lantern hangs free from its tip. Drawn into a, in the colors of the wood; gives the place of the hook."""
    ahead=-np.sign(np.sin(np.radians(deg))); c=np.float64(end); u=np.array([-np.sin(np.radians(deg)),-np.cos(np.radians(deg))]); up,far=o.get('up',15),o.get('far',32)
    P=np.array([c-u*3,c+u*6,c+[ahead*far*.38,-up*.75],c+[ahead*far*.68,-up-2],c+[ahead*far,-up],c+[ahead*(far+5),-up+4]]); T=np.linspace(0,len(P)-1,240); Q=np.stack([PchipInterpolator(np.arange(len(P)),P[:,k])(T) for k in (0,1)],1)
    if o.get('low'): Q=np.stack([np.interp(T,np.arange(len(P)),P[:,k]) for k in (0,1)],1)
    y,x=np.mgrid[:256,:256]; dist=np.full((256,256),99.); r=np.interp(np.linspace(0,1,240),[0,.3,.85,1],[3.6,3.1,2.6,1.6])
    for q,rad in zip(Q,r): dist=np.minimum(dist,np.hypot(x-q[0],y-q[1])-rad)
    i=round(240*.33); twig=Q[i]+np.outer(np.linspace(0,1,20),[-ahead*5,-8])
    for q in twig: dist=np.minimum(dist,np.hypot(x-q[0],y-q[1])-1.4)
    p=wood[wood[...,3]>0][:,:3]; seen,n=np.unique(p,axis=0,return_counts=True); near=lambda c: (*seen[np.where(n>20,np.abs(seen.astype(int)-c).sum(1),9999).argmin()],255)
    m=dist<=0; core=dist<=-1; low=core&~np.roll(core,-1,0); high=core&~np.roll(core,1,0); a[m]=near(darkest(wood)); a[core]=near((106,78,59)); a[low|(core&~np.roll(core,-2,0))]=near((73,51,47)); a[high&((x+y)%5>1)]=near((138,100,78)); return c+[ahead*far,-up+1]
def staff(parts,o):
    """the staff as this drawing holds it, and where the middle of its lantern is"""
    wood,lamp,_=parts; wood=wood.copy()
    if 'hold' in o: wood[round(HAND[1])-o.get('grip',0)+o['hold']:]=0
    g,at,deg=o['guard'],(HAND[0],HAND[1]-o.get('grip',0)),o.get('turn',0)
    if 'level' in o: wood[:CROOK]=0
    w=turned(wood,at,g,deg)
    if 'level' in o: h=crook(w,wood,spin((HAND[0],CROOK),at,g,deg),deg,o['level'])
    else: h=spin(HOOK,at,g,deg)
    if o.get('bare'): return w,h   # the wood alone, for the tests
    l=turned(lamp,HOOK,h,o.get('swing',0)); out=np.where(l[...,3:]>0,l,w)
    if 'floor' in o: out[o['floor']:]=0
    return out,tuple(round(float(v),1) for v in spin(LAMP,HOOK,h,o.get('swing',0)))
def hands(o): return [o['guard'],*o.get('hands',[])]
def close(shape,points,r): y,x=np.mgrid[:shape[0],:shape[1]]; return np.min([np.hypot(x-p[0],y-p[1]) for p in points],0)<r
LINING=(128,145,204),(95,108,160)
def without(a,o):
    """a bought drawing without the staff the seller drew: `old` = outlines of it, wood first, then the lantern. Behind it lies the nearest color of the body where the body goes on, else nothing."""
    from PIL import ImageDraw
    def area(ps,wide): m=Image.new('L',(256,256)); d=ImageDraw.Draw(m); [d.polygon([tuple(q) for q in p],fill=1) for p in ps]; m=np.array(m)>0; return nd.binary_dilation(m,np.ones((3,3)),iterations=wide) if wide else m   # 0 would mean: until nothing changes
    r,g,b,al=channels(a); brown=(r>=g+8)&(g>=b-2)&(r<190); dark=(r+g+b<130); gold=(r>g+20)&(g>b+20)
    gone=(al>0)&~(skin(a)&close(al.shape,hands(o),9))&(area(o['old']['lantern'],4)&~((b>r+20)&(r>g+20))|area(o['old']['wood'],3)&(brown|dark)|area(o['old']['wood'][1:],7)&brown&~gold)
    left=(al>0)&~gone; inside=np.any([nd.binary_closing(np.pad(left,12),k)[12:-12,12:-12] for k in (nd.iterate_structure(nd.generate_binary_structure(2,1),6),np.ones((13,1)),np.ones((1,13)))],0)&gone; far,(y,x)=nd.distance_transform_edt(~left|dark|skin(a),return_indices=True); out=np.where((gone&inside)[...,None],a[y,x],a); out[gone&~inside]=0
    if 'cloth' in o:   # the old lantern hid the end of the cape: its lining goes on in this outline
        m=area([o['cloth']],0); new=m&(gone|(al==0)); edge=new&~nd.binary_erosion(m|((al>0)&~gone)); lit=nd.distance_transform_edt(m)>5; light,shade=LINING; out[new]=(*shade,255); out[new&lit]=(*light,255); out[edge]=(*darkest(a),255); out[gone&~m&(area([o['cloth']],6))]=0
        hole=nd.binary_closing(out[...,3]>0,np.ones((3,3)))&(out[...,3]==0)&area([o['cloth']],3); out[hole]=(*shade,255)
    bits,n=nd.label(out[...,3]>0,np.ones((3,3))); size=np.bincount(bits.ravel()); size[0]=0; held=np.isin(bits,bits[close(al.shape,hands(o),9)]); out[(size<400)[bits]&(bits>0)&~held]=0; return out.astype('u1'),gone
def lay(body,parts,o):
    """the staff in the hand of a drawing. It passes behind the body wherever the seller's staff did; the lantern hangs in front."""
    gone=np.zeros((256,256),bool)
    if 'old' in o: body,gone=without(body,o)
    s,tip=staff(parts,o); near=nd.binary_dilation(nd.binary_closing(skin(body)&close((256,256),hands(o),9),iterations=2))&(body[...,3]>0); on=s[...,3]>0; free=body[...,3]==0
    if 'old' in o: lamp=close((256,256),[tip],30)&on; m=on&~near&(bool(o.get('front'))|free|nd.binary_dilation(gone,iterations=2)|lamp)
    else: m=on&(free if o.get('behind') else ~near)
    return np.where(m[...,None],s,body).astype('u1'),tip
if __name__=='__main__':
    path,src,dst=map(Path,sys.argv[1:4]); C=json.loads(path.read_text()); parts=cut(Image.open(Path(__file__).resolve().parents[2]/C['still']).convert('RGBA')); dst.mkdir(parents=True,exist_ok=True)
    for n,o in C['drawings'].items():
        a,o['tip']=lay(np.array(Image.open(src/f'{n}.png').convert('RGBA')),parts,o); Image.fromarray(a).save(dst/f'{n}.png'); print(n,'lantern at',o['tip'],'colors',len(np.unique(a[a[...,3]>0],axis=0)))
    path.write_text('{ "about": '+json.dumps(C['about'])+',\n "still": '+json.dumps(C['still'])+',\n "drawings": {\n'+',\n'.join(f'  {json.dumps(n)}: {json.dumps(o)}' for n,o in C['drawings'].items())+'\n }\n}\n')
