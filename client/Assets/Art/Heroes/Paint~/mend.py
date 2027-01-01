# How the cuts of nine heroes were cleaned in T-265. Done once, by code alone: no net, no model, nothing bought.
#   OLD=<folder> HERO_WORK=<folder> python3 mend.py u01 ...      writes ../alpha/<unit>.png beside this file and cut_<unit>.png into HERO_WORK, where frame.py reads it
#   HERO_WORK=<folder> python3 mend.py --cut u01 ...             only the second, from the alpha that lies here: what one needs to run frame.py again
# OLD holds figure_<unit>.png and story_u01.png as they were before T-265 (git show 58c5d047:<path> | git lfs smudge). Needs numpy, scipy, opencv, pillow, pymatting.
# 1. The old figure had three lights laid under the hero by known sums. Turned round they give back his approved edge, to one step of 255.
# 2. On that edge, in the size of the key picture, ground that was left between locks, in links and in torn cloth goes (GONE, PALE), and metal that an earlier pass had taken for ground comes back (BACK).
# 3. u01 had been cut without a look between her locks. Her hair is solved anew by closed form matting, her coat and boots get the edge of the large figure of the story.
import os, sys
os.environ.setdefault('HERO_WORK', '.')
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from frame import *
from PIL import ImageDraw
from pymatting import estimate_alpha_cf, estimate_foreground_ml
OLD = os.environ.get('OLD', '.'); STILL = os.path.abspath(HERE + '/../../../../../art-src/units/u01/still')
# where the middle of each hero stood in the old frame, for the widest of the three lights
X = dict(u01=532.8, u02=449.1, u03=424.3, u04=329.1, u05=522.2, u07=621.7, u08=489.9, u10=268.5, u15=466.5)
def under(u,al,x,y):
    ex,ey,_,k,sole,el=AT[u]; deep,bright=RIM.get(u,GLOW[el])
    o=light(W,1694,x/W*.4+.3,y/1694+.12,.5,.42,deep,.5)
    if u=='u01':
        a=np.asarray(raw('aura_fire')).astype('f4');m=np.clip((a.max(-1)-26)/200,0,1);fire=Image.fromarray(np.dstack([np.clip(a/np.maximum(m[...,None],.25),0,255),m*255]).astype('u1')).resize((1050,1400),Image.LANCZOS)
        put(o,fire,0,FOOT+40-1400)
    h=Image.new('RGBA',(W,1694)); h.putalpha(Image.fromarray((al*255).round().astype('u1')))
    for c,r,a in ((deep,36,.6),(bright,7,.4)): g,p=glow(h,c,r,a); o.alpha_composite(g.crop((p,p,p+W,p+1694)))
    return np.asarray(o).astype('f8')/255
def fadeone():
    return np.asarray(fade(Image.new('RGBA',(W,1694),(255,255,255,255)),36,36,10,40)).astype('f8')[...,3]/255
def bare(u,x):
    f=np.asarray(Image.open(f'{OLD}/figure_{u}.png')).astype('f8')/255; ex,ey,_,k,sole,el=AT[u]; y=FOOT-(sole-ey)*k
    fd=np.maximum(fadeone(),1/255); A=np.clip(f[...,3]/fd,0,1); al=(A>.97).astype('f8')
    for i in range(12):
        o=under(u,al,x,y); g=o[...,3]; new=np.clip(1-(1-A)/np.maximum(1-g,1e-3),0,1); d=np.abs(new-al).mean(); al=new
    o=under(u,al,x,y); g=o[...,3:]; c=(f[...,:3]*A[...,None]-o[...,:3]*g*(1-al[...,None]))/np.maximum(al[...,None],.02)
    return al,np.clip(c,0,1),d
K=dict(u01='key_2b',u02='key_u02',u03='key_u03',u04='key_u04d',u05='key_u05b',u07='key_b4b',u08='key_u08c',u10='key_u10',u15='key_u15c')
LT=dict(u01=(-18,213),u02=(-16,205),u03=(-23,162),u04=(-90,119),u05=(-34,146),u07=(-77,478),u08=(-21,156),u10=(-57,166),u15=(-73,126))
def keyed(u, was):
    key=Image.open(f'{STILL}/{K[u]}/level-0-1/generated.png').convert('RGB'); s=AT[u][3]*1400/key.height; sw,sh=round(key.width*s),round(key.height*s); l,t=LT[u]
    al=Image.fromarray((was*255).round().astype('u1')); pad=Image.new('L',(sw,sh)); pad.paste(al,(-l,-t)); return np.asarray(key).astype('f4'),np.asarray(pad.resize(key.size,Image.BICUBIC)).astype('f4')/255
def ground(a,M):
    H,Wd=M.shape; Y,X=np.mgrid[0:H,0:Wd]; X=X/Wd-.5; Y=Y/H-.5; F=np.stack([X**i*Y**j for i in range(6) for j in range(6-i)],-1)
    far=nd.distance_transform_edt(M<.03)>8; ok=far.copy()
    for t in (30,20,14,10,8,8):
        bg=np.stack([F@np.linalg.lstsq(F[ok][::61],a[...,c][ok][::61],rcond=None)[0] for c in range(3)],-1); ok=far&(np.abs(a-bg).max(-1)<t)
    return bg.astype('f4')
# boxes in pixels of the key picture. GONE: ground that stood between locks and in water. BACK: what an earlier pass took for ground.
GONE=dict(u03=[(522,668,552,698),(1445,1630,1478,1660)],u07=[(1438,344,1492,382)],u08=[(865,1060,905,1098)],u02=[(500,200,740,330),(280,740,400,830),(1085,640,1200,765),(1420,770,1560,803),(70,1095,100,1130),(160,1080,262,1200)],u05=[(760,380,795,460),(1300,870,1335,920)],u10=[(1340,640,1375,685),(575,1290,620,1350),(1395,800,1450,850),(1225,885,1290,915)],u15=[(605,400,665,435),(1262,490,1290,530),(1055,490,1085,515)])
R=lambda a,b,c,d:[(a,b),(c,b),(c,d),(a,d)]
EDGE_BACK=dict(u10=[[(1306,636),(1319,638),(1348,697),(1332,697)]])  # the light strip of the shaft, up to its dark line
BACK=dict(u15=[[(452,573),(457,580),(450,592),(437,612),(436,632),(441,655),(428,662),(421,640),(419,620),(432,596)]],u03=[R(606,824,624,852),R(780,940,832,984),R(905,1018,930,1040),R(840,1395,860,1425),R(868,1350,884,1372)],u10=[[(1352,812),(1372,812),(1387,850),(1380,864),(1360,852)],[(1402,1465),(1414,1465),(1416,1482),(1402,1482)]],u02=[[(1290,1364),(1330,1372),(1342,1390),(1300,1400),(1284,1384)]])
# u01, hair only, in pixels of the key picture: everything but face, earring, collar and coat
# holes so small, in dark cloth or a chain, that everything pale in the box is ground
PALE=dict(u02=[(1533,42,1563,68),(440,680,478,732)],u03=[(1445,1630,1478,1660)],u05=[(664,664,688,710),(782,478,800,508),(1273,668,1302,690),(1168,540,1202,578)],u08=[(1462,366,1488,396)],u10=[(1322,628,1340,656),(1326,650,1366,682),(1546,1462,1566,1494),(1596,1494,1624,1522),(1392,690,1428,722),(1430,716,1462,752),(1408,812,1428,832),(590,1300,612,1350)],u15=[(612,404,662,432),(1055,490,1085,515)])
# What is darker than the ground here is solid: thin chains and single locks had become half clear, and without the old line of light round them they vanished
DARK=dict(u01=[(500,1095,780,1560)],u05=[(1100,200,1752,900)],u08=[(1180,250,1640,1100),(60,965,330,1500)],u10=[(1320,560,1410,668),(1320,668,1490,862),(1540,1440,1640,1516)])
# Here a pale pixel on the outline takes the color of the dark line beside it: the painter's edge had half the ground in it
EDGE=dict(u05=[(1100,200,1752,900)],u08=[(0,0,1752,2336)],u10=[(1290,560,1410,668),(1290,668,1776,1760)])
# Red threads before the light ground: as clear as they are little red
THREADS=dict(u03=(975,770,1040,880))
# u01: round her burning sword the ground stood between flames and stones, mixed with orange. Inside BLADE all is solid; in the rest of FLAMES a pixel is as solid as it differs from the ground
BLADE=[(143,28),(230,122),(296,220),(344,314),(400,421),(461,550),(540,723),(610,880),(415,950),(372,800),(312,605),(266,447),(214,225),(152,62)]
FLAMES=[(0,0),(600,0),(600,800),(612,878),(412,952),(375,985),(350,1113),(0,1113)]
def hair(shape):
    m=Image.new('L',(shape[1],shape[0])); d=ImageDraw.Draw(m); d.rectangle((600,20,1230,560),fill=255)
    q=lambda p:[(600+x*.6,20+y*.6) for x,y in p]
    d.polygon(q([(395,400),(470,280),(560,250),(650,320),(690,350),(735,380),(720,440),(680,470),(670,560),(790,560),(800,600),(880,615),(1060,600),(1060,1000),(240,1000),(250,830),(340,780),(365,645),(440,610),(450,540),(400,470)]),fill=0); return np.asarray(m)>0
def make(u):
    a,M=keyed(u,bare(u,X[u])[0]); H_,W_=M.shape; k=H_/2368; g=cv2.GaussianBlur(a,(0,0),.7); hol=np.zeros(M.shape,bool)
    bg=ground(a,M) if u!='u01' else None
    if u=='u01':
        bg=ground(a,cv2.GaussianBlur((M>.03).astype('f4'),(0,0),4)>.02)
    e=g-bg; d=np.abs(e).max(-1); ch=e.max(-1)-e.min(-1)
    def grown(m,n=1): return nd.binary_dilation(m,iterations=n)
    def shrunk(m,n=1): return nd.binary_erosion(m,iterations=n,border_value=1)
    if u=='u01':
        L,_=nd.label(cv2.GaussianBlur(d,(0,0),1.)<12); edge=set(np.unique(np.concatenate([L[0],L[-1],L[:,0],L[:,-1]])))-{0}; out=np.isin(L,list(edge))
        hr=hair(M.shape); loose=hr&(g.min(-1)>150)&(g.max(-1)-g.min(-1)<62); L,_=nd.label(loose); s=np.bincount(L.ravel()); ok=s>=10; ok[0]=False; hol=ok[L]
        # feet: the fire of the old picture lay there; what is as the ground is ground
        fg=(M>.985)&~grown(out,7)&~grown(hol,3); tri=np.full(M.shape,.5); tri[shrunk(fg,3)]=1; tri[shrunk(out,1)]=0; tri[shrunk(hol,1)|(hol&(d<10))]=0
        # only the hair is solved anew: everything else is so far away that it need not be
        hz=np.zeros(M.shape,bool); hz[0:600,560:1270]=True
    else:
        box=np.zeros(M.shape,bool)
        for x0,y0,x1,y1 in GONE.get(u,[]): box[y0:y1,x0:x1]=True
        c=box&(d<30)&(ch<16); L,_=nd.label(c); s=np.bincount(L.ravel()); ok=s>=12; ok[0]=False; hol=ok[L]
        for x0,y0,x1,y1 in PALE.get(u,[]):
            L,_=nd.label(g[y0:y1,x0:x1].min(-1)>150); s=np.bincount(L.ravel()); ok=s>=24; ok[0]=False; hol[y0:y1,x0:x1]|=ok[L]  # a smaller one is a light on metal
        tri=np.full(M.shape,.5); tri[shrunk(M>.985,2)&~grown(hol,4)]=1; tri[shrunk(M<.015,2)]=0; tri[hol]=0
    back=np.zeros(M.shape,'u1')
    for p in BACK.get(u,[]): cv2.fillPoly(back,[np.array(p)],1)
    tri[back>0]=1
    sub=(slice(0,620),slice(540,1290)) if u=='u01' else (slice(None),slice(None)); al=np.zeros(M.shape)
    al[sub]=np.clip((estimate_alpha_cf((a[sub]/255.).astype('f8'),tri[sub],laplacian_kwargs={'epsilon':1e-6},cg_kwargs={'maxiter':300,'rtol':1e-5})-.05)/.9,0,1)
    if u!='u01':
        # where nothing was wrong the approved edge stays; only near a leftover the new one counts
        near=cv2.GaussianBlur(grown(hol|(back>0),round(9*k)).astype('f4'),(0,0),3); al=al*near+np.minimum(np.maximum(M,0),1)*(1-near)
    if u=='u01':
        # hair() without its sharp border to the coat: there both say the same
        w=cv2.GaussianBlur(nd.binary_dilation(hair(M.shape),iterations=4).astype('f4'),(0,0),3); body=M*(1-np.clip((14-cv2.GaussianBlur(d,(0,0),1.))/5,0,1)*grown(out,2))
        st=Image.open(f'{OLD}/story_u01.png').getchannel('A').resize((1776-90,2330-40),Image.BICUBIC); net=np.zeros(M.shape,'f4'); net[40:2330,90:1776]=np.asarray(st)/255.
        y,x=np.mgrid[0:H_,0:W_]; sword=cv2.GaussianBlur(((x<.34*W_)&(y<.47*H_)).astype('f4'),(0,0),12); body=np.maximum(net,body*np.maximum(sword,np.clip((cv2.GaussianBlur(d,(0,0),.8)-60)/30,0,1))); al=al*w+body*(1-w)
    under=np.maximum(bg-a,0).max(-1)
    for x0,y0,x1,y1 in DARK.get(u,[]):
        q=slice(y0,y1),slice(x0,x1); un=under[q]; air=(un<22)|hol[q]; L,_=nd.label(nd.binary_opening(air,iterations=1)); n=np.bincount(L.ravel()); n[0]=0; air=(n>=(1 if u=='u05' else 90))[L]|hol[q]; deep=nd.distance_transform_edt(~air)
        # A small bright place in a chain is a light on the metal, between locks it is a gap. Solid only behind the outline. At the edge a pixel is as solid as it is dark, so the ground can be taken out of its color: else a pale line stays
        al[q]=np.maximum(al[q],np.where(deep>2.6,np.clip((un-22)/30,0,1) if u=='u05' else 1,np.clip((un-14)/110,0,1))*(~hol[q]))
    if u in THREADS:
        x0,y0,x1,y1=THREADS[u]; q=slice(y0,y1),slice(x0,x1); al[q]=np.minimum(al[q],np.clip((bg[q][...,1]-a[q][...,1])/(bg[q][...,1]-45)*1.1-.05,0,1))
    if u=='u01':
        zone,blade=(np.asarray(mask(W_,H_,p,2,1.5)).astype('f4')/255 for p in (FLAMES,BLADE)); less=np.clip((bg-a)/(bg*.5),0,1).max(-1)
        # a flame is solid where it is warm, also where it is pale: half clear it turned olive on the violet of the pages. Only the gray between the tongues is ground
        warm=(a[...,0]-a[...,2])-(bg[...,0]-bg[...,2]); free=np.minimum(np.clip(al*1.7,0,1),np.maximum(np.clip((warm-25)/15,0,1),np.clip((less-.12)/.5,0,1))); w=zone*(1-blade)
        L,_=nd.label(less>.5); s=np.bincount(L.ravel()); ok=(s>=12)&(s<20000); ok[np.unique(L[nd.binary_dilation(blade>.5,iterations=3)])]=False; ok[0]=False  # the flying stones, whole
        stones=np.zeros(M.shape,'u1')
        for i,q in enumerate(nd.find_objects(L),1):
            if ok[i]: y,x=np.nonzero(L[q]==i); cv2.fillConvexPoly(stones,cv2.convexHull(np.stack([x+q[1].start,y+q[0].start],1).astype('i4')),1)  # their pale faces look like the ground
        free=np.maximum(free,cv2.GaussianBlur(stones.astype('f4'),(0,0),.8)*np.clip((d-11)/12,0,1)); al=al*(1-w)+free*w
    # a rim of the ground, 2 to 10 pixels wide, round hand, guard and boots: what is as the ground and hangs together with the open air goes
    dd=cv2.GaussianBlur(d,(0,0),.6); L,_=nd.label((dd<17)|(al<.03)); air=np.unique(L[al<.01]); rim=np.isin(L,air[air>0])&(nd.distance_transform_edt(al>.03)<=round(11*k))&(al>.03)
    if u=='u01':
        # there the ground shines up beside the dark outline: also what is lighter than it, without color, is ground
        q=slice(880,1180),slice(330,800); e1=cv2.GaussianBlur(a-bg,(0,0),.6)[q]; lit=(e1.min(-1)>-14)&(e1.max(-1)-e1.min(-1)<26); L,_=nd.label(lit|(al[q]<.03)); air=np.unique(L[al[q]<.01]); gone=np.isin(L,air[air>0]); al[q]=np.where(gone,0,np.minimum(al[q],np.where(nd.binary_dilation(gone,iterations=1),.55,1)))
        al[948:980,566:594]*=1-nd.binary_dilation(a[948:980,566:594].min(-1)>185)  # between thumb and guard
    if u not in ('u02','u10'): al=np.where(rim,al*np.clip((dd-7)/10,0,1),al)
    for p in EDGE_BACK.get(u,[]): m=np.asarray(mask(W_,H_,p,4,.5)).astype('f4')/255; al=np.maximum(al,m)
    os.makedirs(HERE+'/alpha',exist_ok=True); Image.fromarray((np.clip(al,0,1)*255).round().astype('u1')).save(f'{HERE}/alpha/{u}.png',optimize=True)
def colored(u):
    """The key picture with this alpha: at the edge the light of the ground is taken out of the color."""
    a=np.asarray(Image.open(f'{STILL}/{K[u]}/level-0-1/generated.png').convert('RGB')).astype('f8')/255; al=np.asarray(Image.open(f'{HERE}/alpha/{u}.png')).astype('f8')/255
    fg=np.clip(estimate_foreground_ml(a,al),0,1)
    if u=='u01':
        # at the rim of a flame the key picture is half gray: the color is that of the nearest place where the flame is whole
        h,w=al.shape; zone,blade=(np.asarray(mask(w,h,p,2,1.5)).astype('f4')/255 for p in (FLAMES,BLADE)); free=(zone>.5)&(blade<.5); q=slice(0,1120),slice(0,620)
        warm=fg[...,0]-fg[...,2]; whole=(al>.97)&(warm>.22); iy,ix=nd.distance_transform_edt(~whole[q],return_distances=False,return_indices=True); near=fg[q][iy,ix]; weak=(free&(al>.01)&(al<.97)&(a[...,0]-a[...,2]>.07))[q][...,None]
        fg[q]=np.where(weak,near,fg[q])
    for x0,y0,x1,y1 in EDGE.get(u,[]):
        q=slice(y0,y1),slice(x0,x1); c=fg[q].copy(); lum=c@np.array([.2126,.7152,.0722]); deep=nd.distance_transform_edt(al[q]>.1); L9=np.where(al[q]>.4,lum,9); low=nd.minimum_filter(L9,11)
        y,x=np.nonzero((al[q]>.02)&(deep<2.5)&(c.max(-1)-c.min(-1)<.2)&(lum>.3)&(lum-low>.16)&(low<.45)); best=np.full(len(y),9.); col=c[y,x]
        for dy in range(-5,6):
            for dx in range(-5,6): yy,xx=np.clip(y+dy,0,L9.shape[0]-1),np.clip(x+dx,0,L9.shape[1]-1); v=L9[yy,xx]; m=v<best; best[m]=v[m]; col[m]=c[yy,xx][m]
        fg[q][y,x]=col
    Image.fromarray((np.dstack([fg,al])*255).round().astype('u1')).save(WORK+f'cut_{u}.png')
if __name__ == '__main__':
    only = '--cut' in sys.argv
    for u in [v for v in sys.argv[1:] if v != '--cut'] or K:
        if not only: make(u)
        colored(u)
