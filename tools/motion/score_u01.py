"""Writes the eight score sheets of Kaeda into scores/u01: python3 -I tools/motion/score_u01.py
Order, holds and light follow hero_16 of docs/ABILITIES.md; names, figure and effects are ours. Times count from the end of the
showcase. The next hero: copy this file. What each field says: docs/MOTION.md."""
import json,os,sys; HERE=os.path.dirname(os.path.abspath(__file__))+'/'; sys.path.insert(0,HERE); import links; TIPS=links.tips('u01')
def B(*r): return [dict(at=a,pose=p,**k) for a,p,k in r]
def E(at,what,**k): return dict(at=at,what=what,**k)
D=dict
def save(n,**d): d['rules']='see rules.json'; links.link(d,TIPS); json.dump(d,open(HERE+f'scores/u01/{n}.json','w'),indent=1)
def emb(at,x,y,n,reach,life=.6,seed=7,**k): return E(at,'embers',x=x,y=y,n=n,reach=reach,seed=seed,**{'for':life},**k)
plain=D(look='plain')
save('attack',ability='Attack',length=1.75,start=.52,
 body=B((0,'idle',{}),(.30,'run',D(x=.72,go=.10,look='plain')),(.42,'run',D(x=.555,y=.02,go=.08,look='plain')),(.52,'wind_far',D(x=.55,go=.04,look='plain')),(.70,'sm_over',D(x=.53,go=.03,look='plain')),(.73,'sm_down',D(x=.51,go=.02,look='plain')),(.765,'hit',D(x=.505,flash=1)),(.90,'through',D(x=.505)),(1.12,'haul',D(x=.525)),(1.24,'rest',D(x=.68,y=.06,go=.09,look='plain')),(1.33,'rest',D(x=.8,go=.09,look='plain')),(1.45,'idle',{})),
 effects=[E(.32,'dust',x=.801,w=.202,**{'for':.3}),E(.72,'slash_a',x=.40,y=.33,w=.86,rot=-16,hot=.10,thin=.5,**{'for':.62}),emb(.76,.36,.24,26,.4,.45)],
 hits=[D(at=.76,push=.03,numbers=[2914],row=0,cut=-52)],freeze=[D(at=.78,**{'for':.04})],shake=[D(at=.76,much=.007,**{'for':.05})])
save('hurt',ability='Hurt',length=1.5,start=.54,
 body=B((0,'idle',{}),(.55,'hurt',D(x=.785,go=.10,look='plain',flash=1)),(.92,'press',D(x=.79,look='plain')),(1.08,'haul',D(x=.79,go=.05,look='plain')),(1.17,'idle',D(x=.80,go=.08,look='plain'))),
 effects=[E(.54,'burst',x=.881,y=.161,w=.5,hot=.03,layer='mid',**{'for':.34}),E(.54,'ring',x=.865,y=.145,w=.484,thick=14,layer='mid',**{'for':.25}),E(.58,'dust',x=.845,w=.323,**{'for':.4}),emb(.55,.797,.161,30,.4,.5)],
 hits=[D(at=.55,on=1,x=.74,y=.20,ny=.47,numbers=[1320],push=0)],freeze=[D(at=.57,**{'for':.06})],shake=[D(at=.55,much=.014,**{'for':.1})],
 giant=[D(at=.08,pose='windup'),D(at=.50,pose='punch'),D(at=.98,pose='stand')],stagger=[D(at=.10,rot=-4,x=-.05,**{'for':.26}),D(at=.42,rot=3,x=.13,**{'for':.42})])
save('skill',ability='Skill',name='Kiln Breaker',length=2.75,start=.34,
 body=B((0,'idle',{}),(.12,'coil',plain),(.20,'run',D(x=.7,go=.08,look='plain')),(.29,'run',D(x=.555,y=.02,go=.07,look='plain')),(.37,'wind',D(x=.555,look='plain')),(.47,'wind_far',D(x=.555,look='plain')),
  (.58,'sm_over',D(x=.535,go=.02,look='plain')),(.61,'sm_down',D(x=.505,go=.02,look='plain')),(.645,'hit',D(x=.495,flash=1)),(.72,'back',D(x=.505)),(.86,'through',D(x=.515)),(.96,'lift',D(x=.515)),(1.02,'coil',D(x=.525)),(1.08,'wind',D(x=.535,go=.03,look='tense')),
  (1.38,'sm_over',D(x=.515,y=.05,go=.03,look='plain')),(1.42,'sm_down',D(x=.5,y=0,go=.02,look='plain')),(1.455,'hit',D(x=.495,flash=1)),(1.52,'press',D(x=.495)),(1.98,'haul',D(x=.515)),(2.10,'rest',D(x=.69,y=.07,go=.09,look='plain')),(2.19,'rest',D(x=.8,go=.09,look='plain')),(2.36,'idle',{})),
 effects=[E(.20,'dust',x=.797,w=.242,**{'for':.35}),E(.61,'slash_a',x=.40,y=.22,w=.80,rot=-14,**{'for':.36}),emb(.63,.34,.24,46,.5),
  E(1.06,'gather',x=.614,y=.097,w=.226,reach=.35,n=46,**{'for':.32}),E(1.32,'glint',w=.42,**{'for':.12}),
  E(1.40,'slash_b',x=.46,y=.33,w=.98,rot=-90,flip='h',**{'for':.45}),E(1.44,'burst',x=.36,y=.2,w=1.25,layer='under',hot=.05,**{'for':.55}),E(1.44,'crack',x=.38,w=1.1,layer='floor',**{'for':1.1}),E(1.44,'ring',x=.38,y=.02,w=1.5,flat=.22,thick=26,**{'for':.4}),E(1.45,'rocks',x=.38,n=14,reach=.9),emb(1.45,.36,.18,77,.8,1.0,11)],
 hits=[D(at=.64,push=.03,numbers=[8421],row=0,cut=-48),D(at=1.45,push=.08,big=1,numbers=[31870],ny=.72,cut=-74)],freeze=[D(at=.66,**{'for':.05}),D(at=1.47,**{'for':.10})],
 dark=[D(at=.25,much=.45,**{'for':1.5,'in':.2,'out':.35})],camera=[D(at=.45,zoom=1.10,x=.45,y=.25,go=.15,back=.35,**{'for':1.35})],shake=[D(at=.64,much=.010,**{'for':.08}),D(at=1.44,much=.026,**{'for':.22})],
 giant=[D(at=1.45,pose='hurt'),D(at=2.05,pose='stand')],stagger=[D(at=1.47,rot=-3,x=-.02,**{'for':.35})])
# Arts: quick cuts through him, then one slam with a column of fire
ar=[];ah=[]
cuts=[(1.02,'hit',.455,0,0,'slash_a',-10,''),(1.15,'back',.575,.10,0,'slash_b',12,'h'),(1.28,'through',.265,.07,1,'slash_a',35,'h'),(1.40,'wind_far',.505,.24,0,'slash_b',-90,'h'),(1.51,'hit',.305,.22,1,'slash_a',-40,''),(1.61,'back',.455,.05,0,'slash_b',20,'')]
bd=[(0,'idle',{}),(.10,'coil',D(x=.8,look='tense')),(.62,'wind',D(x=.78,go=.05,look='tense')),(.86,'wind_far',D(x=.75,go=.04,look='plain'))]
for i,(t,p,x,y,r,s,ro,fl) in enumerate(cuts): bd.append((t,p,D(x=x,y=y,go=.03,look='white',**(D(right=1) if r else {})))); ar+=[E(t,s,x=.36,y=.30,w=.95+.03*i,rot=ro,flip=fl,layer='mid',slim=31,thin=.72,**{'for':.30}),emb(t+.01,.36,.3,30,.62,.5,20+i)]; ah.append(D(at=t+.02,push=.02*(-1)**i,numbers=[7204+401*i+7*i*i],flash=1 if i%3==0 else 0,cut=(-38,28,-70,55,8,-20)[i],y=.34+.05*(i%3),life=.5))
bd+=[(1.74,'rest',D(x=.7,y=.10,go=.06)),(1.82,'wind_far',D(x=.74,y=0,go=.05,look='tense')),(2.10,'run',D(x=.66,go=.04,look='')),(2.14,'lunge',D(x=.555,go=.03,look='',flash=1)),(2.95,'haul',D(x=.525)),(3.08,'rest',D(x=.69,y=.07,go=.09,look='plain')),(3.17,'rest',D(x=.8,go=.09,look='plain')),(3.34,'idle',{})]
save('arts',ability='Arts',showcase=D(kind='arts',name='First Through the Gate'),length=3.7,body=B(*bd),
 effects=[E(.08,'aura',x=.8,w=.339,layer='mid',**{'for':.80}),E(.10,'gather',x=.848,y=.129,w=.323,reach=.5,n=80,**{'for':.55}),E(.62,'ring',x=.812,y=.145,w=.605,thick=18,**{'for':.24}),E(.80,'glint',w=.6,**{'for':.16}),E(.98,'comet',x=1.0,y=.12,x1=.3,y1=.12,w=1.0,**{'for':.09})]+ar+
 [E(1.84,'gather',x=.788,y=.04,w=.242,reach=.4,n=50,**{'for':.26}),E(1.98,'glint',w=.6,**{'for':.14}),E(2.14,'dust',x=.636,w=.484,**{'for':.5}),
  E(2.15,'cone',x=.555,y=.137,w=1.25,rot=34,tall=1.15,hot=.10,layer='under',**{'for':1.0}),E(2.15,'cone',x=.555,y=.121,w=1.35,rot=-9,tall=1.0,hot=.10,layer='under',**{'for':.9}),E(2.15,'cone',x=.555,y=.129,w=1.55,rot=13,tall=1.75,hot=.10,layer='under',**{'for':1.15}),E(2.15,'cone',x=.474,y=.121,w=1.0,rot=12,tall=.95,hot=.05,thin=.62,**{'for':.45}),E(2.19,'ring',x=.44,y=.16,w=.9,thick=26,**{'for':.35}),E(2.17,'rocks',x=.26,n=18,reach=1.0,size=80),emb(2.17,.50,.16,130,1.25,1.1,31,up=.05,spread=1.1,ang=3.0),emb(2.35,.30,.2,60,.7,1.3,32,up=.3,spread=1.6,ang=2.7)],
 hits=ah+[D(at=2.17,push=.11,big=1,numbers=[128450],ny=.72,cut=8)],freeze=[D(at=2.19,**{'for':.14})],
 dark=[D(at=-.2,much=.90,**{'for':2.35,'in':.05,'out':.05}),D(at=2.16,much=.72,color='#24060e',**{'for':.6,'in':.02,'out':.45})],flood=[D(at=1.0,color='#ff8a2c',much=.34,**{'for':.66})],
 camera=[D(at=0,zoom=1.18,x=.79,y=.20,go=.30,back=.08,**{'for':.95}),D(at=1.76,zoom=1.10,x=.45,y=.28,go=.25,back=.1,**{'for':.38})],shake=[D(at=1.02,much=.010,**{'for':.62}),D(at=2.16,much=.034,**{'for':.42})],
 giant=[D(at=1.03,pose='hurt'),D(at=2.95,pose='stand')],stagger=[D(at=2.19,rot=-5,x=-.03,sink=.03,**{'for':.6})])
# True Arts: the leap out of the picture and the fall
save('true',weapon=[D(at=.10,state=1),D(at=2.78,state=0)],ability='True Arts',showcase=D(kind='true',name='The Ninth Gate Falls'),length=3.85,
 body=B((0,'idle',{}),(.06,'press',D(x=.8,look='tense')),(.56,'leap',D(x=.77,y=.36,go=.09,look='')),(.66,'leap',D(x=.75,y=.58,go=.08,look='')),(.75,'tuck',D(x=.73,y=.74,go=.08,look='')),(.86,'tuck',D(x=.72,y=1.02,go=.08,ease='in',look='')),(.95,'none',D(x=.8,y=1.2)),
  (1.14,'tuck',D(x=.8,y=.50,go=.10,look='')),(1.27,'leap',D(x=.79,y=.40,go=.05,look='tense')),(1.60,'fall',D(x=.74,y=.42,go=.03,look='fire')),(1.65,'fall',D(x=.515,y=.13,go=.05,ease='in',look='white')),(1.71,'plant',D(x=.555,y=0,go=.02,flash=1)),(2.78,'haul',D(x=.535)),(2.92,'rest',D(x=.69,y=.07,go=.09,look='plain')),(3.01,'rest',D(x=.8,go=.09,look='plain')),(3.20,'idle',{})),
 effects=[E(.06,'gather',x=.687,y=.032,w=.194,reach=.55,n=90,**{'for':.46}),emb(.10,.8,0,50,.05,.6,5,up=.5,wide=.35),
  E(.55,'ring',x=.792,y=-.008,w=.806,flat=.25,thick=30,**{'for':.42}),E(.55,'burst',x=.792,y=.016,w=.5,hot=.04,tone='deep',layer='mid',**{'for':.30}),E(.55,'dust',x=.792,w=.645,**{'for':.5}),E(.55,'rocks',x=.792,n=7,reach=.6,size=42),emb(.56,.77,0,60,.3,.7,3,up=.7),
  E(1.24,'ring',x=.792,y=.597,w=.726,thick=20,**{'for':.3}),E(1.30,'gather',x=.79,y=.723,w=.242,reach=.4,n=60,**{'for':.26}),E(1.44,'glint',w=.8,**{'for':.18}),
  E(1.58,'comet',x=.95,y=.72,x1=.40,y1=.12,w=1.35,**{'for':.14}),
  E(1.71,'crater',x=.40,w=1.02,layer='floor',**{'for':1.75}),E(1.71,'crack',x=.40,w=1.5,layer='floor',**{'for':1.7}),
  E(1.71,'pillar',x=.35,y=-.05,w=1.05,tall=1.5,tone='deep',layer='under',hot=.12,**{'for':1.35}),E(1.76,'pillar',x=.35,y=-.05,w=.62,tall=2.1,layer='under',thin=.8,**{'for':1.0}),
  E(1.73,'ring',x=.40,y=.0,w=2.3,flat=.22,thick=40,**{'for':.5}),E(1.90,'ring',hit=0,x=.40,y=.0,w=1.7,flat=.22,thick=22,**{'for':.5}),E(1.72,'rocks',x=.40,n=30,reach=1.2,size=110),emb(1.74,.37,.0,120,.10,1.5,41,up=1.0,wide=.6)],
 hits=[D(at=1.72,push=.10,big=1,numbers=[214900],ny=.72,cut=88),D(at=1.96,push=.03,numbers=[18420],row=1,life=.5,flash=0,cut=80,y=.5),D(at=2.06,push=-.03,numbers=[19105],row=4,life=.5,flash=0,cut=96,y=.36),D(at=2.17,push=.03,numbers=[20377],row=0,life=.5,flash=0,cut=74,y=.55)],
 freeze=[D(at=1.74,**{'for':.15})],dark=[D(at=-.2,much=.55,**{'for':.85,'in':.05,'out':.1}),D(at=.56,much=.90,color='#1c0208',**{'for':1.16,'in':.15,'out':.02}),D(at=1.71,much=.86,color='#170620',**{'for':1.15,'in':.02,'out':.6})],
 camera=[D(at=0,zoom=1.22,x=.76,y=.14,go=.35,back=.10,**{'for':.48}),D(at=1.10,zoom=1.06,x=.55,y=.50,go=.15,back=.06,**{'for':.46}),D(at=1.95,zoom=1.08,x=.48,y=.24,go=.4,back=.3,**{'for':.6})],
 shake=[D(at=.55,much=.012,**{'for':.08}),D(at=1.71,much=.036,**{'for':.40})],giant=[D(at=1.72,pose='hurt'),D(at=2.85,pose='stand')],stagger=[D(at=1.74,rot=-7,x=-.04,sink=.05,**{'for':.8})])
# Super Arts: one great cut, the long charge, the slam, the storm, the second eruption
pil=[(3.42,.10,.80),(3.52,.64,.72),(3.62,.34,.90),(3.72,.92,.70),(3.81,None,0),(3.90,None,0),(3.99,None,0),(4.07,None,0)]
save('super',weapon=[D(at=1.20,state=1),D(at=1.86,state=2),D(at=5.62,state=0)],ability='Super Arts',showcase=D(kind='super',name='Eleven Cities Burn'),length=6.9,
 body=B((0,'idle',{}),(.08,'coil',D(x=.78,go=.05,look='plain')),(.17,'wind',D(x=.72,go=.08,look='plain')),(.34,'wind_far',D(x=.68,go=.05,look='tense')),(.52,'sm_over',D(x=.555,go=.02,look='plain')),(.55,'sm_down',D(x=.535,go=.02,look='plain')),(.585,'hit',D(x=.525,flash=1)),(.67,'back',D(x=.525)),(.83,'through',D(x=.545)),(.97,'lift',D(x=.595,y=.04,go=.06,look='plain')),
  (1.07,'coil',D(x=.72,go=.07,look='plain')),(1.20,'coil',D(x=.74,look='tense')),(1.62,'wind',D(x=.74,look='tense')),(1.95,'wind_far',D(x=.74,look='tense')),(2.30,'lift',D(x=.7,y=.10,go=.10,look='plain')),(2.42,'leap',D(x=.66,y=.22,go=.12,look='tense')),
  (2.82,'sm_over',D(x=.555,y=.12,go=.02,look='plain')),(2.86,'sm_down',D(x=.535,y=0,go=.02,look='plain')),(2.895,'hit',D(x=.525,flash=1)),(2.98,'press',D(x=.525)),(4.12,'lift',D(x=.555,y=.06,go=.05,look='tense')),(4.22,'sm_over',D(x=.535,y=.05,go=.02,look='plain')),(4.255,'sm_down',D(x=.52,y=0,go=.02,look='plain')),(4.29,'hit',D(x=.515,flash=1)),(4.95,'free',D(x=.66,go=.10,look='plain')),(5.62,'haul',D(x=.535)),(5.76,'rest',D(x=.69,y=.07,go=.09,look='plain')),(5.85,'rest',D(x=.8,go=.09,look='plain')),(6.05,'idle',{})),
 effects=[E(.36,'gather',x=.753,y=.04,w=.242,reach=.35,n=40,**{'for':.18}),E(.55,'slash_a',x=.40,y=.24,w=1.05,slim=23,rot=-12,**{'for':.42}),emb(.57,.34,.26,60,.6),E(.57,'dust',x=.551,w=.403,**{'for':.4}),
  E(1.12,'aura',x=.736,w=.468,layer='mid',**{'for':1.30}),emb(1.12,.736,0,80,.05,1.2,15,up=.6,wide=.5),E(1.20,'gather',x=.821,y=.113,w=.363,reach=.65,n=120,**{'for':.60}),E(1.80,'ring',x=.74,y=.145,w=.726,thick=26,**{'for':.32}),E(1.86,'ring',x=.74,y=-.008,w=1.048,flat=.25,thick=30,**{'for':.4}),E(1.88,'gather',x=.788,y=.081,w=.403,reach=.7,n=110,seed=15,**{'for':.45}),
  E(2.52,'glint',w=.95,**{'for':.30}),E(2.40,'rays',w=.12,layer='under',color='#ff7a20',**{'for':.44}),
  E(2.90,'towers',x=.50,w=1.18,layer='back',**{'for':3.0}),
  E(2.83,'slash_b',x=.47,y=.40,w=1.15,rot=-90,flip='h',tone='storm',**{'for':.42}),E(2.88,'pillar',x=.36,y=-.05,w=1.30,layer='under',tone='storm',hot=.10,**{'for':1.0}),E(2.88,'burst',x=.37,y=.18,w=1.7,hot=.10,layer='under',tone='storm',**{'for':.75}),E(2.88,'crack',x=.38,w=1.75,layer='floor',**{'for':3.2}),E(2.90,'ring',x=.38,y=.02,w=2.6,flat=.22,thick=40,**{'for':.6}),E(2.89,'rocks',x=.38,n=28,reach=1.2,size=110),emb(2.90,.38,.1,110,1.1,1.4,41)]
  +[E(t,'pillar',x=x,y=-.05,w=w,layer='under',tone='storm',flip='h' if i%2 else '',**{'for':1.05}) for i,(t,x,w) in enumerate(pil) if x is not None]
  +[E(4.10,'gather',x=.549,y=.363,w=.323,reach=.6,n=60,seed=33,**{'for':.14}),E(4.24,'slash_a',x=.40,y=.32,w=1.08,thin=.6,slim=36,rot=-20,**{'for':.40}),E(4.28,'pillar',x=.12,y=-.06,w=1.1,tall=1.2,layer='under',tone='storm',hot=.10,**{'for':1.5}),E(4.30,'pillar',x=.70,y=-.06,w=1.1,tall=1.25,layer='under',flip='h',tone='storm',hot=.10,**{'for':1.5}),E(4.28,'burst',x=.37,y=.30,w=2.1,hot=.12,layer='under',tone='storm',**{'for':1.1}),E(4.30,'ring',x=.37,y=.3,w=2.4,thick=34,color='#ffe9b0',**{'for':.45}),E(4.30,'ring',x=.38,y=.02,w=3.0,flat=.22,thick=40,**{'for':.6}),E(4.29,'rocks',x=.38,n=34,reach=1.3,size=120,seed=77),emb(4.29,.38,.2,120,1.1,1.9,51),emb(4.4,.45,0,130,.05,2.2,61,up=.8,wide=1.2)],
 hits=[D(at=.58,push=.05,numbers=[24115],row=0,cut=-50),D(at=2.89,push=.10,numbers=[88340],core=1,row=3,life=.5,cut=-72)]+[D(at=t+.01,push=.012*(-1)**i,numbers=[22015+1043*i+i*i*37],flash=0,row=(0,1,2,3,4,5,1,2)[i],life=.20,punch=0,cut=(-30,60,15,-65,40,-10,75,-45)[i],y=.30+.07*(i%4)) for i,(t,x,w) in enumerate(pil)]+[D(at=4.29,push=.09,big=1,numbers=[486200],ny=.72,cut=-36)],
 freeze=[D(at=.60,**{'for':.06}),D(at=2.91,**{'for':.12}),D(at=4.31,**{'for':.18})],
 dark=[D(at=-.3,much=.72,**{'for':1.35,'in':.05,'out':.1}),D(at=1.0,much=.93,color='#1c0208',**{'for':1.88,'in':.15,'out':.02}),D(at=2.88,much=.90,color='#1a0612',**{'for':2.4,'in':.02,'out':.7})],
 camera=[D(at=1.12,zoom=1.30,x=.74,y=.17,go=.5,back=.12,**{'for':1.18}),D(at=2.40,zoom=1.12,x=.56,y=.40,go=.15,back=.08,**{'for':.42}),D(at=4.62,zoom=1.10,x=.52,y=.24,go=.6,back=.4,**{'for':.8})],
 shake=[D(at=.57,much=.014,**{'for':.1}),D(at=2.88,much=.026,**{'for':.22}),D(at=4.28,much=.030,**{'for':.30})],
 giant=[D(at=.58,pose='hurt'),D(at=1.05,pose='stand'),D(at=2.89,pose='hurt'),D(at=5.10,pose='knee')],total=D(at=5.42,sum=809159,**{'for':1.25}),stagger=[D(at=2.91,rot=-4,x=-.02,sink=.03,**{'for':1.1}),D(at=4.33,rot=-6,x=-.02,sink=.06,**{'for':.7})])
save('win',ability='Win',length=1.8,body=B((0,'idle',{}),(.22,'lift',plain),(.32,'win',D(look='plain',punch=.6))),giant=[D(at=0,pose='knee')],
 effects=[E(.34,'ring',x=.8,y=.242,w=.645,thick=14,**{'for':.35}),E(.42,'glint',w=.55,**{'for':.30}),emb(.34,.8,.081,50,.4,1.2,4,up=.4)],dark=[D(at=.3,much=.35,**{'for':1.4,'in':.3,'out':.3})])
save('fall',ability='Beaten',length=3.0,start=.44,
 body=B((0,'idle',{}),(.45,'hurt',D(x=.76,go=.12,look='plain',flash=1)),(.80,'kneel',D(x=.78,look='plain',shade=1.2)),(1.72,'lying',D(x=.70,look='plain',shade=1.7,shade_x=.03,punch=.8))),
 effects=[E(.44,'burst',x=.865,y=.161,w=.581,hot=.03,layer='mid',**{'for':.36}),E(.44,'ring',x=.848,y=.145,w=.565,thick=16,layer='mid',**{'for':.25}),emb(.45,.744,.161,36,.45,.6),E(.81,'crack',x=.725,w=.145,layer='floor',**{'for':1.1}),E(.81,'rocks',x=.724,n=5,reach=.3,size=26),E(.82,'dust',x=.72,w=.202,**{'for':.4}),E(1.74,'dust',x=.732,w=.403,**{'for':.55})],
 hits=[D(at=.45,on=1,x=.74,y=.20,ny=.47,numbers=[4870],push=0,big=0)],freeze=[D(at=.47,**{'for':.08})],shake=[D(at=.45,much=.018,**{'for':.12}),D(at=1.73,much=.006,**{'for':.06})],
 giant=[D(at=.04,pose='windup'),D(at=.40,pose='punch'),D(at=.95,pose='stand')],stagger=[D(at=.05,rot=-4,x=-.05,**{'for':.22}),D(at=.32,rot=3,x=.12,**{'for':.45})],dark=[D(at=1.75,much=.45,**{'for':1.3,'in':.5,'out':.1})])
