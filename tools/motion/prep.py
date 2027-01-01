"""Our own drawings -> ready parts in <home>/pic. run.sh prep.py [sources.json], default <home>/sources.json. What belongs in that list: README.md.
Maren's list lies in the project: run.sh prep.py tools/motion/sources_u02.json
Pixel figures are only enlarged by whole pixels, never softened."""
import sys,json,os,numpy as np,cv2
from PIL import Image
from scipy import ndimage as nd
from links import FIRE as STOPS
cv2.setNumThreads(1); M=os.path.join(os.environ.get('MOTION_HOME') or '/tmp/gacha-motion','')   # the pictures and everything made: README.md
os.makedirs(M+'pic',exist_ok=True); C=json.load(open(sys.argv[1] if len(sys.argv)>1 else M+'sources.json'))
if C.get('from_project'): M=os.path.join(os.path.abspath(M),''); os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../..'))   # its places count from the root of the project
def pre(im): a=np.asarray(im.convert('RGBA')).astype('f4')/255; a[...,:3]*=a[...,3:]; return a
def rs(a,w,h): return cv2.resize(a,(w,h),interpolation=cv2.INTER_AREA if w<a.shape[1] else cv2.INTER_CUBIC)
def green(path):   # takes the flat green away and what of it shines on the edges
    a=np.asarray(Image.open(path).convert('RGB')).astype('f4'); b=np.median(np.concatenate([a[:12].reshape(-1,3),a[-12:].reshape(-1,3)]),0)
    k=np.clip((a[...,1]-np.maximum(a[...,0],a[...,2]))/(b[1]-max(b[0],b[2])),0,1); k=np.clip((k-.12)/.68,0,1); al=1-k; c=(a-b*(1-al[...,None]))/np.maximum(al[...,None],.2); c[...,1]=np.minimum(c[...,1],np.maximum(c[...,0],c[...,2])*1.02+(k==0)*999)
    return Image.fromarray(np.dstack([np.clip(c,0,255),al*255]).astype('u1'))
def tight(im): return im.crop(im.getchannel('A').point(lambda v:255*(v>30)).getbbox())
def sized(im,s): return pre(im.convert('RGBa').resize((round(im.width*s),round(im.height*s)),Image.LANCZOS).convert('RGBA'))
def over(d,s,x,y):
    H,W=d.shape[:2]; h,w=s.shape[:2]; x0,y0,x1,y1=max(x,0),max(y,0),min(x+w,W),min(y+h,H); p=s[y0-y:y1-y,x0-x:x1-x]; d[y0:y1,x0:x1]=d[y0:y1,x0:x1]*(1-p[...,3:])+p[...,:3]
# the field: x -270..1350, y -300..1500
d=np.zeros((1800,1620,3),'f4'); g=C['field']; over(d,rs(pre(Image.open(g['far'])),1620,2160),0,-60); over(d,rs(pre(green(g['middle'])),1620,1215),0,-190); over(d,rs(pre(green(g['ground'])),1860,1483),-120,370); np.save(M+'pic/plate.npy',np.clip(d,0,1))
# the enemy: standing alone, struck (left) and on his knee (right) on one picture
b=tight(green(C['enemy'])); np.save(M+'pic/giant.npy',sized(b,800/b.width))
a=np.array(green(C['enemy_hurt'])); lab,k=nd.label(nd.binary_dilation(a[...,3]>30,iterations=3)); left=[(o[1].start+o[1].stop)/2<a.shape[1]*C.get('enemy_hurt_split',.527) for o in nd.find_objects(lab)]
for n,side in (('hurt',True),('knee',False)): q=a.copy(); q[~np.isin(lab,[i for i,l in enumerate(left,1) if l==side])]=0; np.save(M+f'pic/giant_{n}.npy',sized(tight(Image.fromarray(q)),.62))
# four more on one picture, in quarters: wind-up, strike, the first moment of a blow, sinking to the knee
if 'enemy_fight' in C:
    a=np.array(green(C['enemy_fight'])); H,W=a.shape[:2]; lab,k=nd.label(nd.binary_dilation(a[...,3]>30,iterations=3)); O=nd.find_objects(lab); size=nd.sum(a[...,3]>30,lab,range(1,k+1)); big=[j for j in range(k) if size[j]>.012*H*W]
    far=lambda j,b: np.hypot(max(O[b][0].start-(O[j][0].start+O[j][0].stop)/2,0,(O[j][0].start+O[j][0].stop)/2-O[b][0].stop),max(O[b][1].start-(O[j][1].start+O[j][1].stop)/2,0,(O[j][1].start+O[j][1].stop)/2-O[b][1].stop))
    for i,n in enumerate(('windup','punch','struck','sink')):
        m=min(big,key=lambda j:abs((O[j][0].start+O[j][0].stop)/2-H*(.25+.5*(i//2)))+abs((O[j][1].start+O[j][1].stop)/2-W*(.25+.5*(i%2)))); keep=[j+1 for j in range(k) if j==m or (j not in big and size[j]>30 and min(big,key=lambda b:far(j,b))==m)]; q=a.copy(); q[~np.isin(lab,keep)]=0; np.save(M+f'pic/giant_{n}.npy',sized(tight(Image.fromarray(q)),.86))
# drawings of the hero, 256 x 256 each: a file, or [pack folder, action, number of the picture]
def drawing(v):
    if isinstance(v,str): return Image.open(v).convert('RGBA')
    A=json.load(open(v[0]+'/animation.json')); s=A['actions'][v[1]]['sprites'][v[2]]; r=s['rect']; im=Image.new('RGBA',(256,256)); im.paste(Image.open(v[0]+'/atlas_0.png').convert('RGBA').crop((r[0],r[1],r[0]+r[2],r[1]+r[3])),tuple(s['offset'])); return im
poses={n:np.array(drawing(v)) for n,v in C['poses'].items()}
if 'staff' in C:   # the one right staff into every drawing (staff.py)
    import staff; w=json.load(open(C['staff'])); parts=staff.cut(Image.open(w['still']).convert('RGBA')); poses={n:staff.lay(a,parts,w['drawings'][n])[0] for n,a in poses.items()}
if 'weapon' in C: import states; poses=states.make(poses,C['weapon'])
np.savez_compressed(M+'pic/poses.npz',**poses); print('drawings',len(poses))
# showcases: layers of 1500 x 1500. A hero without showcases has none to give
for n in (() if 'showcase' not in C else ('arts_cut','true_layer_back','true_layer_fire','true_layer_figure','true_layer_blade','super_layer_back','super_layer_figure','super_layer_hand')):
    np.save(M+f'pic/{n}.npy',(cv2.resize(pre(Image.open(C['showcase'].replace('*',n))),(1500,1500),interpolation=cv2.INTER_AREA)*255+.5).astype('u1'))
# water: by numbers where nothing is painted yet, from the painted pictures where they are there (T-240)
if C.get('element')=='water':
    import water; drawn=[]
    for n in C.get('painted',{}):
        if n not in ('slash_a','slash_b','burst','pillar','crack'): sys.exit(f'painted: {n} is no shape that a painted picture can take')
    for n,(make,many) in water.MADE.items():
        painted=[C['effects']+f'/water_{n}{k}/level-0-1/generated.png' for k in(('',) if n in('comet','aura') else ('','_2','_3'))]
        if n in C.get('painted',{}): painted=[C['painted'][n]]   # one picture, any try of it
        if all(map(os.path.exists,painted)): drawn.append(n)
        if all(map(os.path.exists,painted)): q=water.sequence(n,[np.asarray(Image.open(p).convert('RGB')).astype('f4')/255 for p in painted])
        else: q=np.stack([make(i) for i in range(many)])
        np.save(M+f'pic/{n}.npy',(np.clip(q,0,1)*255).astype('u1')); print(n,q.shape,'painted' if all(map(os.path.exists,painted)) else 'by numbers',flush=True)
    drops=water.flecks(np.asarray(Image.open(C['painted']['pillar']).convert('RGB')).astype('f4')/255) if 'pillar' in drawn and 'pillar' in C.get('painted',{}) else []; drops=drops or [water.drop(k) for k in range(12)]
    json.dump(drawn,open(M+'pic/painted.json','w')); own=C.get('painted',{}); ground=water.pool(np.asarray(Image.open(own['crack']).convert('RGB')).astype('f4')/255) if 'crack' in own else water.ripples(); np.save(M+'pic/crack.npy',(ground*255).astype('u1')[None]); np.save(M+'pic/towers.npy',water.great_wave(np.load(M+f"pic/{'slash_b' if 'slash_b' in own else 'slash_a'}.npy")[3 if 'slash_b' in own else 1].astype('f4')/255,turn='slash_b' not in own)); np.savez_compressed(M+'pic/stones.npz',**{f's{k}':v for k,v in enumerate(drops)}); sys.exit()
# effects: three drawings of each, torn into one another by noise
S=C['effects']+'/'
def noise(h,w,seed,f=6):
    r=np.random.default_rng(seed); o=np.zeros((h,w),'f4'); a=1
    for k in range(4): o+=a*cv2.resize(r.random((f*2**k+1,f*2**k+1)).astype('f4'),(w,h),interpolation=cv2.INTER_CUBIC); a*=.55
    o=cv2.equalizeHist(((o-o.min())/(o.max()-o.min())*255).astype('u1')); return o.astype('f4')/255
ramp=np.stack([np.interp(np.linspace(0,1,256),[s for s,_ in STOPS],[c[k] for _,c in STOPS]) for k in range(3)],-1).astype('f4')
def load(n):
    a=np.asarray(Image.open(S+n+'/level-0-1/generated.png').convert('RGB')).astype('f4')/255; return a
def rgba(a,gain=0):
    if gain:
        L=a@np.float32([.35,.45,.2]); mix=np.clip(gain*2,0,1); hot=ramp[(np.clip(L*(1+gain*1.6),0,1)*255).astype(int)]; a=a*(1-mix)+hot*mix
    al=np.clip((a.max(-1)-.03)*3.2,0,1); al=al*al*(3-2*al); return np.dstack([a*np.clip(al*1.2,0,1)[...,None],al])
def tear(a,n,e): k=np.clip((n-e)/.10+.5,0,1) if e>0 else 1; return a*(k[...,None] if e>0 else 1)
def cool(a,k):
    if k>=1: return a
    L=a[...,:3]@np.float32([.35,.45,.2]); c=ramp[(np.clip(L*k,0,1)*255).astype(int)]; return np.dstack([c*(a[...,3:]>0),a[...,3]])
def seq(name,plan):
    out=[]; D=[load(name),load(name+'_2'),load(name+'_3')]; h,w=D[0].shape[:2]; D=[D[0]]+[cv2.resize(x,(w,h)) for x in D[1:]]; n=noise(h,w,len(name)*7+3)
    for (i,gain,e) in plan:
        a=tear(rgba(D[i],gain),n,e)
        if e>0 and i<2: q=rgba(D[i+1],max(gain-.1,0)); a=a+q*(1-a[...,3:])
        if name=='pillar': a=cool(a,[1,1,1,1,.95,.88,.82,.72,.62,1,1,1,1][len(out)])
        out.append((np.clip(a,0,1)*255).astype('u1'))
    return np.stack(out)
PLAN=[(0,.9,0),(0,.55,0),(0,.25,0),(0,.1,0),(0,0,.3),(0,0,.6),(1,.15,0),(1,0,.3),(1,0,.6),(2,.2,0),(2,0,.35),(2,0,.6),(2,0,.82)]
for n in ('slash_a','slash_b','burst','pillar'): q=seq(n,PLAN); np.save(M+f'pic/{n}.npy',q); print(n,q.shape)
n0=noise(*load('comet').shape[:2],5)
np.save(M+'pic/comet.npy',np.stack([(np.clip(tear(rgba(load('comet'),g),n0,e),0,1)*255).astype('u1') for g,e in ((.4,0),(.2,0),(.0,.35),(0,.7))]))
c=load('crack'); np.save(M+'pic/crack.npy',np.stack([(np.clip(np.dstack([c*g,np.clip(c.max(-1)*3,0,1)*g]),0,1)*255).astype('u1') for g in (1,)]))
im=Image.open(C['aura']).convert('RGB'); np.save(M+'pic/aura.npy',np.stack([(np.clip(rgba(np.asarray(im).astype('f4')/255,g),0,1)*255).astype('u1') for g in (.3,.05)]))
# stones
s=load('stones'); bg=s[:8].mean((0,1)); al=np.clip((np.abs(s-bg).max(-1)-.05)*9,0,1)
al=nd.binary_fill_holes(al>.4); al=nd.binary_opening(al,iterations=2); l,k=nd.label(al); out={}
for i,o in enumerate(nd.find_objects(l)):
    m=(l[o]==i+1)
    if m.sum()<900: continue
    q=np.zeros((180,180,4),'f4'); h,w=m.shape; z=170/max(h,w); a=np.dstack([s[o]*m[...,None]*1.25,m]).astype('f4'); a=cv2.resize(a,(max(1,int(w*z)),max(1,int(h*z))),interpolation=cv2.INTER_AREA); y,x=(180-a.shape[0])//2,(180-a.shape[1])//2; q[y:y+a.shape[0],x:x+a.shape[1]]=np.clip(a,0,1); out[f's{len(out)}']=q
np.savez_compressed(M+'pic/stones.npz',**out); print('stones',len(out))
