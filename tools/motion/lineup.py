"""Holds new drawings against the approved still, run.sh lineup.py [--hair violet] out.png still.png new.png [new.png ...]
Shows them side by side and prints: size of the hair, first and last row of the figure, number of colors. Another color of hair: one more line in HAIR."""
import sys,numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage as nd
HAIR={'red': lambda r,g,b: (r>130)&(g<90)&(b<60)&(r-g>90),
      'violet': lambda r,g,b: (b>125)&(b-g>45)&(r-g>15)&(b-r>10)&(r>110)}  # u02: the light violet of the hair, not the deep violet of hood and cape
def hair(a,color='red'):
    """Width and height of the largest patch of hair in a figure of whole numbers, RGBA."""
    r,g,b,al=[a[...,k] for k in range(4)]; L,k=nd.label(nd.binary_dilation(nd.binary_opening((al>0)&HAIR[color](r,g,b),np.ones((3,3)))))
    if not k: return 0,0
    ys,xs=np.where(L==1+np.argmax(nd.sum(L>0,L,range(1,k+1)))); return int(np.ptp(xs))+1,int(np.ptp(ys))+1
def main(argv):
    color='red'
    if argv[0]=='--hair': color,argv=argv[1],argv[2:]
    out,*P=argv; S=Image.new('RGB',(7*300,((len(P)+6)//7)*300),(70,74,84)); d=ImageDraw.Draw(S)
    for i,p in enumerate(P):
        im=Image.open(p).convert('RGBA'); a=np.array(im).astype(int); al=a[...,3]; big=im.resize((300,300),0); S.paste(big,(i%7*300,i//7*300),big); hh=hair(a,color)
        rows=np.where(al>0)[0]; t=f'hair {hh[0]}x{hh[1]} rows {rows.min()}-{rows.max()} colors {len(np.unique(a[al>0],axis=0))}'; d.text((i%7*300+4,i//7*300+4),t,fill='white'); print(p,t)
    S.save(out)
if __name__=='__main__': main(sys.argv[1:])
