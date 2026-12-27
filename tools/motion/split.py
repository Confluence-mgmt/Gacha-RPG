"""A sheet of two or four drawings -> single pictures of 2048, in the same phase of the pixel grid.
  run.sh split.py sheet.png out_folder name name [name name]     upper left, upper right, lower left, lower right; - leaves one out"""
import sys,numpy as np
from PIL import Image
from scipy import ndimage as nd
sheet,out,*names=sys.argv[1:]
a=np.array(Image.open(sheet).convert('RGB')).astype(int); bg=a[4,4]
m=np.abs(a-bg).sum(2)>90; lab,n=nd.label(nd.binary_dilation(m,iterations=6)); 
q=[[],[],[],[]]
for i,s in enumerate(nd.find_objects(lab),1):
    k=(lab[s]==i)&m[s]
    if k.sum()<300: continue
    cy,cx=nd.center_of_mass(k); cy+=s[0].start; cx+=s[1].start; q[(0 if len(names)==2 else (cy>1024)*2)+(cx>1024)].append(i)
for j,nm in enumerate(names):
    if nm=='-': continue
    M=np.isin(lab,q[j]); y,x=np.where(M&m); o=np.full((2048,2048,3),bg,np.uint8); dy=(1024-(y.min()+y.max())//2)//8*8; dx=(1024-(x.min()+x.max())//2)//8*8
    yy,xx=np.where(M); o[yy+dy,xx+dx]=a[yy,xx]; Image.fromarray(o).save(f'{out}/{nm}_big.png'); print(nm,len(q[j]),'px h',y.max()-y.min(),'cells/8',(y.max()-y.min())/8)
