# Takes the ten heroes off the light ground of their key pictures, so that no light edge is left on our dark pages (T-215).
#   HERO_WORK=<folder> python3 cut.py u02 ...      writes cut_<unit>.png there. isnet.onnx must lie there: isnet-anime.onnx of github.com/danielgatis/rembg
# Needs numpy, scipy, opencv, pillow, onnxruntime, pymatting. Nothing is painted: a pixel only gets less solid, or loses the light of the ground.
# 1. isnet-anime (SkyTNT, Apache-2.0) says roughly where the figure is, as in ../../UiKit/Paint~/cut.py.
# 2. The empty ground is a gentle slope of light, fitted to where nothing is. Calm pieces in its color inside the figure are holes: torn cloth, links of a chain, hair.
# 3. The rim is solved by closed form matting (Levin, Lischinski, Weiss, CVPR 2006), and its true color by multi level estimation (Germer and others, 2020), both from PyMatting (MIT).
import os, sys
import cv2, numpy as np, onnxruntime
from PIL import Image
from scipy import ndimage as nd
from pymatting import estimate_alpha_cf, estimate_foreground_ml
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(HERE + '/../../../../..'); WORK = os.environ['HERO_WORK'].rstrip('/') + '/'
KEYS = dict(u02='key_u02', u03='key_u03', u04='key_u04d', u05='key_u05b', u07='key_b4b', u08='key_u08c', u10='key_u10', u14='key_u14', u15='key_u15c')
# Places in pixels of the picture made 937 wide (u07: 1000), found by eye. KEEP: what is as light as the ground and still no hole. ONLY: holes are looked for nowhere else. SOLID: a blade or a boot that the net bit into.
KEEP=dict(u03=[(330,270,440,380),(800,0,937,200),(290,820,410,960)],u04=[(300,280,420,400),(330,360,540,520)],u08=[(390,170,510,270),(60,800,260,1000)],u15=[(400,190,520,310),(480,130,530,190),(200,220,270,310),(130,380,200,500),(650,140,740,300),(700,90,900,420)],
 u02=[(720,100,890,360),(380,230,510,360)],u05=[(0,0,380,300),(400,130,530,290)],u10=[],u14=[(415,160,560,300)],u07=[(540,100,680,260)])
ONLY=dict(u02=[(640,0,860,300),(255,300,345,400),(255,430,330,500),(500,860,620,960),(690,300,760,400)],
 u05=[(560,430,760,560),(500,440,560,600),(395,250,440,330),(330,900,370,960),(560,250,860,560)],
 u10=[(725,630,815,900),(130,780,230,860),(330,930,440,1010),(490,480,560,560),(640,280,780,450)],u14=[(570,290,790,520),(385,215,418,275)],u07=[(440,240,480,420),(560,520,960,900)])
SOLID=dict(u10=[[(490,36),(560,38),(640,66),(696,116),(740,175),(762,250),(760,325),(757,280),(728,203),(677,151),(648,124),(610,104),(578,72)],[(406,935),(420,912),(458,906),(470,940),(458,996),(428,1034),(396,1034),(403,1000)],[(622,1162),(640,1142),(720,1140),(737,1160),(738,1177),(733,1185),(722,1188),(718,1196),(716,1205),(706,1210),(696,1212),(650,1216),(640,1212),(630,1211),(621,1203),(620,1180)]],
 u15=[[(637,611),(647,612),(648,618),(641,627),(639,627),(639,622),(643,618),(641,613)],[(650,612),(655,613),(655,625),(648,635),(646,632),(649,624),(650,618)],[(656,611),(660,609),(661,613),(661,637),(658,636),(656,628)],[(650,592),(668,600),(676,617),(680,624),(677,624),(670,618),(663,605),(650,600)],[(640,602),(656,606),(657,610),(654,612),(642,609)]])

# OPEN: gone, whatever the net says: water that hangs on a boot. SPECKS: here every light spot is a hole in the cloth, also the smallest.
OPEN=dict(u10=[[(608,1096),(637,1096),(636,1122),(633,1143),(626,1151),(619,1160),(608,1160)]])
SPECKS=dict(u04=[(430,770,500,830),(740,740,800,800),(815,650,830,682),(832,704,856,720),(812,716,824,726)])
def net(u):
    im = Image.open(f'{ROOT}/art-src/units/u01/still/{KEYS[u]}/level-0-1/generated.png').convert('RGB')
    s = onnxruntime.InferenceSession(WORK + 'isnet.onnx'); a = np.asarray(im.resize((1024, 1024), Image.LANCZOS)).astype('f4'); a = a / a.max() - np.array([.485, .456, .406], 'f4')
    m = s.run(None, {s.get_inputs()[0].name: a.transpose(2, 0, 1)[None].astype('f4')})[0][0, 0]; m = (m - m.min()) / (m.max() - m.min())
    return np.asarray(im).astype('f4'), np.asarray(Image.fromarray((m * 255).astype('u1')).resize(im.size, Image.LANCZOS)).astype('f4') / 255
def mask(shape,boxes,k):
    m=np.zeros(shape,bool)
    for x0,y0,x1,y1 in boxes: m[int(y0*k):int(y1*k),int(x0*k):int(x1*k)]=True
    return m
def find(u,a,M,bg):
    k=a.shape[1]/(1000 if u=='u07' else 937)
    g=cv2.GaussianBlur(a,(0,0),.7); d=np.abs(g-bg).max(-1); ch=(g-bg); ch=ch.max(-1)-ch.min(-1)
    c=(d<20)&(ch<9)&(M>.05)&~mask(M.shape,KEEP.get(u,[]),k)
    if u in ONLY: c&=mask(M.shape,ONLY[u],k)
    L,n=nd.label(c); s=np.bincount(L.ravel()); keep=s>=16; keep[0]=False; return keep[L]
def ground(a,M):
    H,Wd=M.shape; Y,X=np.mgrid[0:H,0:Wd]; X=X/Wd-.5; Y=Y/H-.5; F=np.stack([X**i*Y**j for i in range(6) for j in range(6-i)],-1)
    far=nd.distance_transform_edt(M<.03)>8; ok=far.copy()
    for t in (30,20,14,10,8,8):
        bg=np.stack([F@np.linalg.lstsq(F[ok][::61],a[...,c][ok][::61],rcond=None)[0] for c in range(3)],-1); ok=far&(np.abs(a-bg).max(-1)<t)
    return bg.astype('f4'),ok
def cut(u):
    a,M=net(u); H,W=M.shape; k=W/(1000 if u=='u07' else 937); r=W/1250
    bg,ok=ground(a,M); d=cv2.GaussianBlur(np.abs(a-bg).max(-1),(0,0),1.2); hol=find(u,a,M,bg)
    solid=np.zeros((H,W),'u1')
    for p in SOLID.get(u,[]): cv2.fillPoly(solid,[np.round(np.array(p)*k).astype('i4')],1)
    solid=solid>0; prot=mask(M.shape,KEEP.get(u,[]),k); hol&=~solid
    near=nd.binary_dilation(M>.5,iterations=round(9*r)); inside=nd.binary_erosion(M>.93,iterations=round(5*r))
    out=(~near)&(M<.2)|((d<9)&(M<.6)&~prot)
    tri=np.full(M.shape,.5); tri[inside&~nd.binary_dilation(hol,iterations=round(4*r))]=1; tri[nd.binary_erosion(out)|nd.binary_erosion(hol)|(hol&(d<10))]=0; tri[solid]=1
    if u in SOLID: tri[nd.binary_dilation(solid,iterations=round(7*r))&(tri==0)&~hol&(d>=7)]=.5  # the net may have cut a finger off: its rim is solved too
    if u=='u15':
        m=mask(M.shape,[(655,150,730,290)],k)&(d>70); m=nd.binary_fill_holes(nd.binary_closing(m,iterations=2)); tri[nd.binary_erosion(m,iterations=2)]=1
        m=mask(M.shape,[(205,225,270,308),(135,385,200,498)],k)&(np.ptp(a,-1)>60); m=nd.binary_fill_holes(nd.binary_closing(m,iterations=3)); tri[nd.binary_erosion(m,iterations=3)]=1
    al=np.clip((estimate_alpha_cf((a/255.).astype('f8'),tri,laplacian_kwargs={'epsilon':1e-6},cg_kwargs={'maxiter':400,'rtol':1e-5})-.05)/.9,0,1)
    if u=='u03': al[mask(M.shape,[(540,240,720,375)],k)&(a.min(-1)>165)&(np.ptp(a,-1)<40)]=0
    if u=='u15': al[cv2.dilate((al>.02).astype('u1'),np.ones((3,3)))*(a.min(-1)>205)*(np.ptp(a,-1)<8)*mask(M.shape,[(240,140,370,250),(530,240,680,300)],k)>0]=0
    if u in SPECKS: al[cv2.dilate(((a.min(-1)>190)&(np.ptp(a,-1)<45)&mask(M.shape,SPECKS[u],k)).astype('u1'),np.ones((3,3)))>0]=0
    for p in OPEN.get(u,[]):
        gone=np.zeros((H,W),'f4'); cv2.fillPoly(gone,[np.round(np.array(p)*k).astype('i4')],1); al=al*(1-cv2.GaussianBlur(gone,(0,0),1.2))
    fg=estimate_foreground_ml((a/255.).astype('f8'),al)
    Image.fromarray((np.dstack([np.clip(fg,0,1),al])*255).round().astype('u1')).save(WORK + f'cut_{u}.png')
if __name__ == '__main__':
    for u in sys.argv[1:]: cut(u)
