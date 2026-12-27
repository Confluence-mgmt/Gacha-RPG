"""Plain sounds of our own, made by numbers from the same score sheets. run.sh sound.py out.wav skill arts super"""
import sys,os,json,numpy as np,wave
R=44100; HERE=os.path.dirname(os.path.abspath(__file__))+'/'; SCORES=os.environ.get('MOTION_SCORES') or HERE+'scores/'+os.environ.get('MOTION_UNIT','u01'); rn=np.random.default_rng(1)
def lp(x,f0,f1=None):  # one pole low pass whose edge slides
    f=np.geomspace(f0,f1 or f0,len(x)); a=1-np.exp(-2*np.pi*f/R); y=np.empty_like(x); v=0.
    for i in range(len(x)): v+=a[i]*(x[i]-v); y[i]=v
    return y
def n(s): return rn.standard_normal(int(s*R))
def env(s,a,p=3): t=np.linspace(0,1,int(s*R)); return np.minimum(t/a,1)*(1-t)**p
def boom(s=1.3,f=58): t=np.arange(int(s*R))/R; ph=np.cumsum(f*(1+2.6*np.exp(-t*22)))/R; return np.tanh((np.sin(2*np.pi*ph)*1.5+lp(n(s),5200,160)*2.6)*env(s,.004,2.4)*1.5)
def whoosh(s=.24): x=n(s); y=lp(x,900,6500)-lp(x,500,1800); return y*np.sin(np.linspace(0,np.pi,len(y)))**1.4*1.5
def clash(s=.35): t=np.arange(int(s*R))/R; return (sum(np.sin(2*np.pi*f*t)*np.exp(-t*k) for f,k in ((2140,16),(3370,20),(5210,26),(760,14)))*.16+lp(n(s),9000,900)*np.exp(-t*24)*1.1)
def rise(s): t=np.linspace(0,1,int(s*R)); return (lp(n(s),300,5200)*.8+np.sin(2*np.pi*np.cumsum(np.geomspace(140,900,len(t)))/R)*.12)*t**2
def ping(s=.7): t=np.arange(int(s*R))/R; return sum(np.sin(2*np.pi*f*t)*np.exp(-t*k)*a for f,k,a in ((1760,6,.3),(2637,7,.22),(3520,9,.14)))
def fire(s): return lp(n(s),900,500)*env(s,.05,1.2)*(.8+.4*lp(n(s),14)/.02*.02)*1.4
names=sys.argv[2:]; S=[json.load(open(f'{SCORES}/{k}.json')) for k in names]; out=np.zeros(int((sum(s['length']+1.6 for s in S)+.5)*R)); T=0
def put(t,x,g=1):
    i=int(max(t,0)*R); k=min(len(x),len(out)-i); out[i:i+k]+=x[:k]*g
LEAD=dict(arts=1.55,true=1.0,super=1.38)
for s in S:
    k=(s.get('showcase') or {}).get('kind'); T1=T
    if k: put(T,whoosh(.35),1.1); at={'arts':.40,'true':.10,'super':.43}[k]; put(T+at,boom({'arts':.6,'true':.9,'super':1.5}[k],{'arts':85,'true':70,'super':50}[k]),{'arts':.4,'true':.8,'super':1.2}[k]); put(T+at,ping(1),.6); put(T+LEAD[k]-.2,whoosh(.3),.9); T+=LEAD[k]
    if k=='super': put(T1,rise(.42),.9)
    for e in s['effects']:
        t,w=T+e['at'],e['what']
        if w=='gather': put(t,rise(e['for']+.05),.7)
        elif w=='glint': put(t,ping(),.55)
        elif w.startswith('slash'): put(t-.05,whoosh(),1.0)
        elif w=='comet': put(t-.05,whoosh(e['for']+.15),1.2)
        elif w=='pillar': put(t,fire(e['for']+.5),.5); put(t,boom(.6,70),.4)
        elif w=='aura': put(t,fire(e['for']),.5)
        elif w=='rocks' and e.get('n',0)>10: put(t+.02,lp(n(1.1),1400,250)*env(1.1,.01,2),1.2)
    for h in s.get('hits',[]):
        t=T+h['at']
        if h.get('big'): put(t,boom(1.9,46),1.5); put(t,clash(.5),.8)
        else: put(t,clash(),.75); put(t,boom(.35,90),.5)
    T+=s['length']
out=np.tanh(out*.55)*.85; w=wave.open(sys.argv[1],'wb'); w.setparams((1,2,R,0,'NONE','')); w.writeframes((out[:int(T*R)]*32767).astype('<i2').tobytes()); w.close()
