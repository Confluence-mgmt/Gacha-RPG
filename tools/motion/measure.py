"""Takes one ability apart. The clip is only looked at and measured: nothing of it goes into our pictures.
  tools/motion/run.sh measure.py clip.mp4 out_folder [--from 12.3 --to 15.0] [--crop w:h:x:y] [--ground 0.82]
Writes: strip.png (every picture with its number, half white marks), curve.png (cover, white, dark, camera over time),
        measure.json (numbers), draft.json (a score sheet to fill in: times are measured, names of poses and effects are guesses)."""
import sys,json,subprocess,argparse,os,re,numpy as np,cv2
from PIL import Image,ImageDraw
cv2.setNumThreads(1)
p=argparse.ArgumentParser(); p.add_argument('clip'); p.add_argument('out'); p.add_argument('--from',dest='a',type=float,default=0); p.add_argument('--to',dest='b',type=float); p.add_argument('--crop'); p.add_argument('--ground',type=float,default=.82); p.add_argument('--wide',type=int,default=360); p.add_argument('--name',default='ability'); o=p.parse_args(); os.makedirs(o.out,exist_ok=True)
v=json.loads(subprocess.run(['ffprobe','-v','error','-select_streams','v','-show_entries','stream=width,height,avg_frame_rate','-show_entries','format=duration','-of','json',o.clip],capture_output=True,text=True).stdout); s=v['streams'][0]; n,d=map(int,s['avg_frame_rate'].split('/')); fps=n/d; end=o.b or float(v['format']['duration'])
cw,ch=(map(int,o.crop.split(':')[:2]) if o.crop else (s['width'],s['height'])); W=o.wide; H=round(W*ch/cw/2)*2; vf=(f'crop={o.crop},' if o.crop else '')+f'scale={W}:{H}:flags=area'
raw=subprocess.run(['ffmpeg','-v','error','-threads','1','-ss',str(o.a),'-i',o.clip,'-t',str(end-o.a),'-vf',vf,'-f','rawvideo','-pix_fmt','rgb24','-'],capture_output=True).stdout; F=np.frombuffer(raw,np.uint8).reshape(-1,H,W,3); N=len(F); t=lambda i:round(float(i)/fps,3)
G=np.stack([cv2.cvtColor(f,cv2.COLOR_RGB2GRAY) for f in F]).astype('f4')/255
back=np.median(F[:max(3,N)],0).astype('f4')                               # what stands still is the background
D=np.stack([np.abs(f.astype('f4')-back).max(-1) for f in F]); cover=(D>42).mean((1,2)); white=(F.min(-1)>232).mean((1,2)); light=G.mean((1,2)); base=float(np.median(light))
step=np.array([0]+[float(np.abs(G[i]-G[i-1]).mean()) for i in range(1,N)])
still=step<.0022                                                          # the same picture shown again: how long a drawing is held
change=np.flatnonzero(~still); holds=np.diff(change) if len(change)>1 else np.array([1])
# camera: only pictures in which most of the background is free
cam=[]; hann=cv2.createHanningWindow((W,H),cv2.CV_32F); b=cv2.cvtColor(back.astype('u1'),cv2.COLOR_RGB2GRAY).astype('f4')/255
for i in range(N):
    if cover[i]<.45: (x,y),r=cv2.phaseCorrelate(b,G[i],hann); cam.append((x/W,y/W) if r>.12 and abs(x)<W*.2 and abs(y)<W*.2 else (0,0))
    else: cam.append((None,None))
def runs(m,least=1):
    out=[];i=0
    while i<N:
        if m[i]:
            j=i
            while j<N and m[j]: j+=1
            if j-i>=least: out.append((i,j))
            i=j
        else: i+=1
    return out
flash=[dict(at=t(a),**{'for':t(b-a)},share=round(float(white[a:b].max()),2)) for a,b in runs(white>max(.12,float(np.median(white))+.08))]
dark=[dict(at=t(a),**{'for':t(b-a)},much=round(1-float(light[a:b].mean())/max(base,.01),2)) for a,b in runs((light<base*.7)&(cover>.3),3)]
rise=np.diff(cover,prepend=cover[0]); hits=[]
for i in np.argsort(-rise):
    if rise[i]<.07: break
    if all(abs(i-h)>.08*fps for h in hits): hits.append(int(i))
hits.sort(); cuts=[t(i) for i in range(1,N) if step[i]>.22 and cover[max(i-1,0)]>.5 and cover[i]>.5]
big=[]                                                                    # each loud stretch: when, how much, where, how wide
for a,b in runs(cover>max(.14,float(np.percentile(cover,25))+.06),2):
    k=a+int(cover[a:b].argmax()); ys,xs=np.where(D[k]>42); big.append(dict(at=t(a),**{'for':t(b-a)},peak=t(k),cover=round(float(cover[k]),2),x=round(float(np.median(xs))/W,2),y=round((o.ground*H-float(np.median(ys)))/W,2),w=round(float(np.percentile(xs,97)-np.percentile(xs,3))/W,2),h=round(float(np.percentile(ys,97)-np.percentile(ys,3))/W,2),color='#%02x%02x%02x'%tuple(int(q) for q in np.median(F[k][ys,xs],0))))
sh=[abs(x)+abs(y) if x is not None else 0 for x,y in cam]; shake=[dict(at=t(a),**{'for':t(b-a)},much=round(float(max(sh[a:b])),3)) for a,b in runs(np.array(sh)>.006,2)]
quiet=[i for i in change if cover[i]<.2]
R=dict(length=t(N),pictures_a_second=round(fps,2),longest_still=t(int(holds.max())),usual_hold=t(int(np.median(holds))),cover_most=round(float(cover.max()),2),cover_over_30_percent=t(int((cover>.3).sum())),white_most=round(float(white.max()),2),changes_while_quiet=len(quiet),loud=big,white=flash,dark=dark,hits=[t(h) for h in hits],cuts=cuts,camera=shake)
json.dump(R,open(o.out+'/measure.json','w'),indent=1)
draft=dict(ability='FILL IN',name=o.name,length=t(N),body=[dict(at=0,pose='idle')]+[dict(at=max(0,round(q['at']-.4,2)),pose='FILL IN: wind') for q in big[:1]]+[dict(at=t(h),pose='FILL IN: hit') for h in hits],effects=[dict(at=q['at'],what='FILL IN',x=q['x'],y=q['y'],w=q['w'],**{'for':q['for']}) for q in big],hits=[dict(at=t(h),push=round(.02+.1*float(rise[h]),3),numbers=[1000]) for h in hits],dark=dark,white=[dict(at=q['at'],**{'for':min(q['for'],.1)},much=min(1,q['share']*1.5)) for q in flash if q['share']>.5],shake=shake,camera=[],freeze=[])
json.dump(draft,open(o.out+'/draft.json','w'),indent=1)
c=10; tw=180; th=round(tw*H/W); im=Image.new('RGB',(c*tw,-(-N//c)*th)); q=ImageDraw.Draw(im)
for i,f in enumerate(F):
    x,y=i%c*tw,i//c*th; im.paste(Image.fromarray(f).resize((tw,th)),(x,y)); q.rectangle((x,y,x+46,y+12),fill='black'); q.text((x+2,y),f'{t(i):.2f}',fill='yellow')
    if i in hits: q.rectangle((x,y,x+tw-1,y+th-1),outline='#00ff66',width=3)
im.save(o.out+'/strip.png')
cu=Image.new('RGB',(1200,300),(20,20,28)); q=ImageDraw.Draw(cu); X=lambda i:20+1160*i/max(N-1,1)
for s_,col in ((cover,'#ff9a3c'),(white,'#ffffff'),(light,'#6aa0ff'),(np.array(sh)*8,'#5aff9a')): q.line([(X(i),280-250*min(float(s_[i]),1)) for i in range(N)],fill=col,width=2)
for h in hits: q.line((X(h),20,X(h),280),fill='#00ff66')
for k in range(int(t(N))+1): q.text((X(k*fps),284),str(k),fill='#aaa')
q.text((24,4),'cover orange, white white, brightness blue, camera green, hits: green lines',fill='#ccc'); cu.save(o.out+'/curve.png'); print(json.dumps(R)[:1500])
