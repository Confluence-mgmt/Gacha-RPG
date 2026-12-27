"""Holds new drawings against the approved still, for a hero with red hair. run.sh lineup.py out.png still.png new.png [new.png ...]
Shows them side by side and prints: size of the hair, first and last row of the figure, number of colors. Other hair: change the line "hair"."""
import sys,numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage as nd
out,*P=sys.argv[1:]; S=Image.new('RGB',(7*300,((len(P)+6)//7)*300),(70,74,84)); d=ImageDraw.Draw(S)
for i,p in enumerate(P):
    im=Image.open(p).convert('RGBA'); a=np.array(im).astype(int); r,g,b,al=[a[...,k] for k in range(4)]; big=im.resize((300,300),0); S.paste(big,(i%7*300,i//7*300),big)
    hair=(al>0)&(r>130)&(g<90)&(b<60)&(r-g>90); L,k=nd.label(nd.binary_dilation(nd.binary_opening(hair,np.ones((3,3))))); hh=(0,0)
    if k: ys,xs=np.where(L==1+np.argmax(nd.sum(hair,L,range(1,k+1)))); hh=(int(np.ptp(xs))+1,int(np.ptp(ys))+1)
    rows=np.where(al>0)[0]; t=f'hair {hh[0]}x{hh[1]} rows {rows.min()}-{rows.max()} colors {len(np.unique(a[al>0],axis=0))}'; d.text((i%7*300+4,i//7*300+4),t,fill='white'); print(p,t)
S.save(out)
