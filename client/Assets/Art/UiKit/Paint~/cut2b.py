#   LOOK_WORK=<folder> python3 cut2b.py <key picture of u01>     u01 again: the net lost her sword
import numpy as np,cv2,sys
import os,sys;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));from cut import *
from scipy import ndimage as nd
im,m=cut(sys.argv[1])
a=np.asarray(im).astype('f4');H,Wd=a.shape[:2];M=np.asarray(m).astype('f4')/255;print(im.size)
y,x=np.mgrid[0:H,0:Wd];x=x/Wd;y=y/H;F=np.stack([np.ones_like(x),x,y,x*x,y*y,x*y,x**3,y**3,x*x*y,x*y*y],-1)
ok=(M<.02)&((x>.42)|(y>.55)|(x<.03))
for it in range(4):
    bg=np.stack([F@np.linalg.lstsq(F[ok][::97],a[...,c][ok][::97],rcond=None)[0] for c in range(3)],-1);d=np.abs(a-bg).max(-1)
    ok=(M<.02)&(d<14 if it else ok)
d=cv2.GaussianBlur(d.astype('f4'),(0,0),1.2)
al=np.clip((d-14)/24,0,1)
solid=nd.binary_fill_holes(nd.binary_closing(d>20,iterations=6)); solid=nd.binary_opening(solid,iterations=2)
sm=cv2.GaussianBlur(nd.binary_erosion(solid,iterations=3).astype('f4'),(0,0),1.5)
region=((x<.34)&(y<.47))|((x>.72)&(y<.4))
A2=np.maximum(al,sm)*cv2.GaussianBlur(region.astype('f4'),(0,0),12)
A=np.maximum(np.clip(M*1.25,0,1),A2)
# unmix the gray ground out of half-clear pixels
C=np.clip((a-bg*(1-A[...,None]))/np.maximum(A[...,None],.15),0,255)
out=np.dstack([C,A*255]).astype('u1');Image.fromarray(out).save(os.environ['LOOK_WORK']+'/hero_2b.png')

