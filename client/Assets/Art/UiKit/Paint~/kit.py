# Shared tools: cut painted parts out of the sheets, build plates of enamel and metal.
import numpy as np,cv2,os
from PIL import Image,ImageDraw,ImageFilter,ImageChops
from scipy import ndimage as nd
import os
SRC=os.path.abspath(os.path.dirname(os.path.abspath(__file__))+'/../../../../../art-src/units/menu/still')
def raw(n,t=1): return Image.open(f'{SRC}/{n}/level-0-{t}/generated.png').convert('RGB')
def key(im):
    a=np.asarray(im).astype('f4');b=np.median(np.concatenate([a[:12].reshape(-1,3),a[-12:].reshape(-1,3)]),0)
    g=a[...,1]-np.maximum(a[...,0],a[...,2]);k=np.clip(g/(b[1]-max(b[0],b[2])),0,1);k=np.clip((k-.12)/.68,0,1);al=1-k
    c=(a-b*(1-al[...,None]))/np.maximum(al[...,None],.2);c[...,1]=np.minimum(c[...,1],np.maximum(c[...,0],c[...,2])*1.02+ (k==0)*999)
    return Image.fromarray(np.dstack([np.clip(c,0,255),al*255]).astype('u1'))
def white(im):
    a=np.asarray(im).astype('f4');d=255-a.min(-1);bg=nd.label(d<26)[0];edge=set(np.unique(np.concatenate([bg[0],bg[-1],bg[:,0],bg[:,-1]])))-{0};m=np.isin(bg,list(edge))
    al=cv2.GaussianBlur((~nd.binary_dilation(m,iterations=2)).astype('f4'),(0,0),1.2);return Image.fromarray(np.dstack([a,al*255]).astype('u1'))
def parts(im,least=3000,join=14):
    al=np.asarray(im)[...,3]>40;l,n=nd.label(nd.binary_dilation(al,iterations=join));out=[]
    for i,s in enumerate(nd.find_objects(l)):
        if (al[s]&(l[s]==i+1)).sum()<least: continue
        a=np.asarray(im)[s].copy();a[...,3]=np.where(l[s]==i+1,a[...,3],0);out.append((s,Image.fromarray(a)))
    rows=[];out.sort(key=lambda q:q[0][0].start+q[0][0].stop)
    for q in out:
        c=(q[0][0].start+q[0][0].stop)/2
        if rows and abs(rows[-1][0]-c)<im.height*.12: rows[-1][1].append(q)
        else: rows.append([c,[q]])
    return [trim(q[1]) for r in rows for q in sorted(r[1],key=lambda q:q[0][1].start)]
def trim(i): return i.crop(i.getchannel('A').point(lambda v:255*(v>24)).getbbox())
def fit(i,w,h,k=1.0):
    s=min(w*k/i.width,h*k/i.height);i=premul(i,(max(1,round(i.width*s)),max(1,round(i.height*s))));o=Image.new('RGBA',(w,h));o.alpha_composite(i,((w-i.width)//2,(h-i.height)//2));return o
def premul(i,size): return i.convert('RGBa').resize(size,Image.LANCZOS).convert('RGBA')
def cover(i,w,h,cx=.5,cy=.5,z=1.0):
    s=max(w/i.width,h/i.height)*z;j=i.resize((round(i.width*s),round(i.height*s)),Image.LANCZOS);x=round((j.width-w)*cx);y=round((j.height-h)*cy);return j.crop((x,y,x+w,y+h))
def hexc(h): h=h.lstrip('#');return np.array([int(h[k:k+2],16) for k in (0,2,4)],'f4')
def grad(w,h,stops):
    y=np.linspace(0,1,h);a=np.stack([np.interp(y,[s for s,_ in stops],[hexc(c)[k] for _,c in stops]) for k in range(3)],-1);return Image.fromarray(np.broadcast_to(a[:,None],(h,w,3)).astype('u1')).convert('RGBA')
def mask(w,h,poly,ss=4,blur=0):
    m=Image.new('L',(w*ss,h*ss));ImageDraw.Draw(m).polygon([(x*ss,y*ss) for x,y in poly],fill=255);m=m.resize((w,h),Image.LANCZOS);return m.filter(ImageFilter.GaussianBlur(blur)) if blur else m
def cutc(w,h,i,c): return [(i+c,i),(w-i-c,i),(w-i,i+c),(w-i,h-i-c),(w-i-c,h-i),(i+c,h-i),(i,h-i-c),(i,i+c)]
def rnd(w,h,i,r,n=10):
    r=max(.5,r);o=[]
    for cx,cy,a in ((w-i-r,i+r,-90),(w-i-r,h-i-r,0),(i+r,h-i-r,90),(i+r,i+r,180)): o+=[(cx+r*np.cos(np.radians(a+90*k/n)),cy+r*np.sin(np.radians(a+90*k/n))) for k in range(n+1)]
    return o
def lay(o,im,m): t=im.copy();t.putalpha(ImageChops.multiply(m,im.getchannel('A')));o.alpha_composite(t)
def shade(im,k,al=1): a=np.asarray(im).astype('f4');a[...,:3]=np.clip(a[...,:3]*k,0,255);return Image.fromarray(a.astype('u1'))
def light(w,h,cx,cy,rx,ry,c,a):
    y,x=np.mgrid[0:h,0:w];d=np.clip(1-np.hypot((x-cx*w)/(rx*w),(y-cy*h)/(ry*h)),0,1)**1.6;return Image.fromarray(np.dstack([np.broadcast_to(hexc(c),(h,w,3)),d*255*a]).astype('u1'))
def glow(im,c,r,a=1.0,grow=0):
    p=r*3+grow;m=Image.new('L',(im.width+2*p,im.height+2*p));m.paste(im.getchannel('A'),(p,p))
    if grow: m=m.filter(ImageFilter.MaxFilter(2*grow+1))
    m=m.filter(ImageFilter.GaussianBlur(r)).point(lambda v:min(255,int(v*a)));o=Image.new('RGBA',m.size,tuple(int(v) for v in hexc(c))+(0,));o.putalpha(m);return o,p
def put(o,i,x,y): 
    x,y=round(x),round(y);t=Image.new('RGBA',o.size);t.paste(i,(x,y));o.alpha_composite(t)
def shadow(o,i,x,y,r=6,a=.75,dy=5):
    g,p=glow(i,'#080312',r,a);put(o,g,x-p,y-p+dy);put(o,i,x,y)
def no_bell(im):
    """scene_town without the bell in its tower (R74): the night behind it, and the lantern of signs_3 in its place."""
    a=np.asarray(im.convert('RGB')).copy();m=np.zeros(a.shape[:2],'u1');cv2.fillPoly(m,[np.array([(1010,102),(1028,102),(1042,142),(1042,155),(998,155),(998,142)])],255)
    o=Image.fromarray(cv2.inpaint(a,m,5,cv2.INPAINT_TELEA)).convert('RGBA');l=premul(parts(key(raw('signs_3')))[6],(26,40));o.alpha_composite(light(o.width,o.height,1020/o.width,128/o.height,.03,.06,'#FFB040',.6));o.alpha_composite(l,(1007,108));return o.convert('RGB')
