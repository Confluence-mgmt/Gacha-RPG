"""How often a large part of the field gets lighter and darker again: relative luminance change of .1 or more, darker side under .8, in one second. run.sh flash.py film.mp4"""
import sys,cv2,numpy as np
c=cv2.VideoCapture(sys.argv[1]); L=[]
while 1:
    k,f=c.read()
    if not k: break
    f=cv2.resize(f,(54,60),interpolation=cv2.INTER_AREA)[...,::-1]/255.; f=np.where(f<=.04045,f/12.92,((f+.055)/1.055)**2.4); L.append(f@[.2126,.7152,.0722])
L=np.array(L); n=len(L); ref=L[0].copy(); d=np.zeros(ref.shape,int); turn=np.zeros(L.shape,int)
hi=L[0].copy(); lo=L[0].copy()
for i in range(1,n):
    x=L[i]; hi=np.maximum(hi,x); lo=np.minimum(lo,x)
    up=(x-lo>=.1)&(lo<.8)&(d!=1); dn=(hi-x>=.1)&(x<.8)&(d!=-1); turn[i][up]=1; turn[i][dn]=-1; hi[up]=x[up]; d[up]=1; lo[dn]=x[dn]; d[dn]=-1
big=[(i/60,round((turn[i]==1).mean(),2),round((turn[i]==-1).mean(),2)) for i in range(n) if max((turn[i]==1).mean(),(turn[i]==-1).mean())>.25]
print('changes over a quarter of the field',big)
f=np.cumsum((turn!=0),0); w=np.array([f[min(i+60,n-1)]-f[i] for i in range(n)]); a=[(w[i]>6).mean() for i in range(n)]; j=int(np.argmax(a)); print('most of the field with more than 3 flashes in a second',round(max(a),3),'at',j/60)
