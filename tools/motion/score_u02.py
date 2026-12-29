"""Writes the eight score sheets of Maren into scores/u02: python3 -I tools/motion/score_u02.py
She is a caster: she stays where she stands, holds her signs long and lets the water do the way. Holds and build-up follow hero_06 of docs/ABILITIES.md
(staff, a column of water that stands, a wide jet, the last one from above on a dark stage); names, figure and water are ours. The hits lie where
config/skills.json has them, ticks of 1/30 s after the start of a sheet (R92). Arts goes forward (the jet), True Arts stands in one place (the column),
Super Arts takes the whole field (the sea). What each field says: docs/MOTION.md."""
import json,math,os,sys; HERE=os.path.dirname(os.path.abspath(__file__))+'/'; sys.path.insert(0,HERE); import links; TIPS=links.tips('u02')
def B(*r): return [dict(at=a,pose=p,**k) for a,p,k in r]
def E(at,what,**k): return dict(at=at,what=what,**k)
D=dict
def ticks(*n): return [round(k/30,3) for k in n]
# Shapes that are not painted yet and look worse by numbers than nothing. A name goes out of here when its picture is bought and chosen (shapes_water.json, "takes")
WAITING=tuple(os.environ.get('MOTION_WAITING','burst,wave').split(',')); OUT=os.environ.get('MOTION_SCORES') or HERE+'scores/u02'
def save(n,**d): d['effects']=[{**e,'what':WAVE if e['what']=='wave' else e['what']} for e in d['effects'] if e['what'] not in WAITING]; d['rules']='see rules.json'; links.link(d,TIPS); os.makedirs(OUT,exist_ok=True); json.dump(d,open(f'{OUT}/{n}.json','w'),indent=1)
def emb(at,x,y,n,reach,life=.6,seed=7,**k): return E(at,'embers',x=x,y=y,n=n,reach=reach,seed=seed,**{'for':life},**k)
def spray(at,x,y,n,seed,reach=.6,size=46): return E(at,'rocks',x=x,y=y,n=n,reach=reach,size=size,seed=seed)
WAVE='slash_b'   # the great wave lies in the place of the upright ribbon, which water does not need: no new name for the packer and the app
plain=D(look='plain'); PALE='#bfefff'; DARK='#04102a'; BLACK='#020818'
def lamp(pose,x,y=0): dx,dy=TIPS[pose]['tip']; k=links.PIXEL/links.W; return dict(x=round(x+dx*k,3),y=round(y+dy*k-18/links.W,3))   # where the lantern is
RISE=14   # degrees: the lantern hangs low, the jet goes up to him

h,=ticks(8)
save('attack',ability='Attack',length=1.6,
 body=B((0,'hip',D(x=.80,go=.05,look='plain')),(.17,'thrust',D(x=.775,go=.05,flash=1,look='plain')),(.98,'recoil',D(x=.79,go=.07,look='plain')),(1.20,'idle',D(x=.80,go=.08,look='plain'))),
 effects=[E(.02,'gather',w=.13,reach=.22,n=26,**lamp('hip',.80),**{'for':.15}),E(.18,'cone',w=.66,rot=RISE,tall=.60,hot=.12,thin=0,layer='mid',**lamp('thrust',.775),**{'for':.42}),E(h-.01,'burst',x=.36,y=.22,w=.62,layer='mid',thin=.6,**{'for':.42}),E(h+.02,'ring',x=.36,y=.22,w=.40,thick=12,**{'for':.26}),spray(h,.36,.22,7,3,.5,34),emb(h,.36,.22,26,.4,.5)],
 hits=[D(at=h,push=.03,numbers=[2214],row=0,cut=4)],freeze=[D(at=h+.02,**{'for':.05})],shake=[D(at=h,much=.007,**{'for':.05})])

save('hurt',ability='Hurt',length=1.5,start=.54,
 body=B((0,'idle',{}),(.55,'hurt',D(x=.785,go=.10,look='plain',flash=1)),(.92,'recoil',D(x=.79,look='plain')),(1.17,'idle',D(x=.80,go=.08,look='plain'))),
 effects=[E(.54,'burst',x=.881,y=.161,w=.5,hot=.03,layer='mid',**{'for':.34}),E(.54,'ring',x=.865,y=.145,w=.484,thick=14,layer='mid',**{'for':.25}),E(.58,'dust',x=.845,w=.323,**{'for':.4}),emb(.55,.797,.161,30,.4,.5)],
 hits=[D(at=.55,on=1,x=.74,y=.20,ny=.47,numbers=[1320],push=0)],freeze=[D(at=.57,**{'for':.06})],shake=[D(at=.55,much=.014,**{'for':.1})],
 giant=[D(at=.08,pose='windup'),D(at=.50,pose='punch'),D(at=.98,pose='stand')],stagger=[D(at=.10,rot=-4,x=-.05,**{'for':.26}),D(at=.42,rot=3,x=.13,**{'for':.42})])

# Skill: three waves, each led by another sign: low from the right, back from the left, and the last one out of the ground
a,b,c=ticks(14,23,32)
save('skill',ability='Skill',name='Lantern Tide',length=2.35,
 body=B((0,'hip',D(x=.81,go=.06,look='plain')),(.36,'sweep',D(x=.77,go=.05,flash=1)),(.64,'command',D(x=.785,go=.06,look='plain')),(.92,'raise',D(x=.79,go=.05,look='plain')),(1.02,'press',D(x=.78,go=.03,flash=1)),(1.90,'idle',D(x=.80,go=.08,look='plain'))),
 effects=[E(.02,'gather',w=.18,reach=.34,n=50,**lamp('hip',.81),**{'for':.32}),E(.30,'glint',w=.34,**lamp('hip',.81),**{'for':.08}),
  E(a-.05,'slash_a',x=.42,y=.20,w=.86,rot=-6,**{'for':.42}),E(a,'burst',x=.33,y=.16,w=.6,layer='under',**{'for':.4}),spray(a,.36,.2,6,11),emb(a,.34,.2,34,.5),
  E(b-.04,'slash_a',x=.36,y=.30,w=.80,rot=12,flip='h',**{'for':.42}),spray(b,.32,.3,6,12),emb(b,.32,.3,34,.5,.6,9),
  E(c-.16,'ring',x=.35,y=.0,w=.8,flat=.24,thick=14,**{'for':.15}),E(c-.03,'crack',x=.35,w=1.0,layer='floor',**{'for':1.1}),E(c-.02,'pillar',x=.35,y=-.05,w=.80,tall=1.15,layer='under',hot=.10,**{'for':.85}),E(c,'burst',x=.35,y=.10,w=1.0,layer='under',**{'for':.45}),E(c+.01,'ring',x=.35,y=.02,w=1.5,flat=.22,thick=26,**{'for':.4}),spray(c,.35,.1,14,13,.95,60),emb(c,.35,.12,70,.8,1.0,14)],
 hits=[D(at=a,push=.03,numbers=[6214],row=0,cut=-8),D(at=b,push=-.03,numbers=[9320],row=4,cut=24,y=.5),D(at=c,push=.07,big=1,numbers=[15540],ny=.72,cut=86)],freeze=[D(at=a+.02,**{'for':.04}),D(at=b+.02,**{'for':.04}),D(at=c+.02,**{'for':.09})],
 dark=[D(at=.05,much=.45,color='#06122c',**{'for':1.35,'in':.2,'out':.35})],camera=[D(at=.30,zoom=1.08,x=.45,y=.25,go=.15,back=.35,**{'for':1.1})],shake=[D(at=a,much=.008,**{'for':.07}),D(at=b,much=.008,**{'for':.07}),D(at=c,much=.022,**{'for':.2})],
 giant=[D(at=a,pose='hurt'),D(at=1.75,pose='stand')],stagger=[D(at=c+.02,rot=-3,x=-.02,**{'for':.35})])

# Arts, forward: she draws the water in, then one jet that does not end, five times through him, the last one twice as thick
H=ticks(24,33,42,51,64); jet=[]
for i,t in enumerate(H[:4]): jet+=[E(t-.07,'cone',w=1.02+.05*i,rot=RISE+(0,2,-2,1)[i],tall=.72+.06*i,hot=.16,thin=0,layer='mid',**lamp('thrust',.775 if i==0 else .78),**{'for':(.80,.80,.56,.26)[i]}),E(t,'burst',x=.37+.01*(i%2),y=(.20,.26,.17,.24)[i],w=.34+.04*i,layer='mid',thin=.62,**{'for':.34}),spray(t,.36,.2,6,30+i),emb(t,.36,.2,32,.6,.55,20+i)]
z=H[4]
save('arts',ability='Arts',name='The Harbor Lamp',length=3.6,
 body=B((0,'raise',D(x=.80,go=.06,look='tense')),(.46,'hip',D(x=.82,go=.06,look='tense')),(.71,'thrust',D(x=.775,go=.05,flash=1,look='')),(.90,'thrust',D(x=.78,look='tense')),(1.89,'recoil',D(x=.80,go=.05,look='tense')),(2.05,'thrust',D(x=.745,go=.05,flash=1,look='')),(2.98,'recoil',D(x=.79,go=.06,look='plain')),(3.20,'idle',D(x=.80,go=.09,look='plain'))),
 effects=[E(.04,'aura',x=.80,w=.40,layer='mid',**{'for':.62}),E(.04,'gather',w=.30,reach=.52,n=80,**lamp('raise',.80),**{'for':.44}),E(.50,'ring',x=.81,y=.0,w=.7,flat=.24,thick=20,**{'for':.24}),E(.56,'glint',w=.6,**lamp('hip',.82),**{'for':.14})]+jet+
 [E(1.90,'gather',w=.26,reach=.42,n=60,seed=9,**lamp('recoil',.80),**{'for':.16}),E(1.94,'glint',w=.6,**lamp('recoil',.80),**{'for':.11}),
  E(z-.05,'cone',**lamp('thrust',.745),w=1.42,rot=RISE,tall=1.45,hot=.18,layer='under',**{'for':.90}),E(z-.05,'cone',**lamp('thrust',.745),w=1.30,rot=RISE,tall=.75,hot=.14,thin=0,layer='mid',**{'for':.8}),E(z-.05,'cone',**lamp('thrust',.745),w=1.30,rot=RISE+9,tall=.62,hot=.10,layer='under',**{'for':.85}),E(z-.05,'cone',**lamp('thrust',.745),w=1.30,rot=RISE-8,tall=.62,hot=.10,layer='under',**{'for':.85}),
  E(z,'burst',x=.30,y=.22,w=.95,layer='under',**{'for':.6}),E(z,'crack',x=.34,w=1.2,layer='floor',**{'for':1.2}),E(z+.02,'ring',x=.36,y=.2,w=1.0,thick=26,**{'for':.35}),E(z,'dust',x=.70,w=.5,**{'for':.5}),spray(z,.28,.2,18,35,1.0,70),emb(z,.45,.16,120,1.2,1.1,31,up=.05,spread=1.1,ang=3.0),emb(z+.2,.30,.2,60,.7,1.3,32,up=.2,spread=1.6,ang=2.7)],
 hits=[D(at=t,push=.02*(-1)**i,numbers=[(8160,8840,10200,12240)[i]],row=(0,1,2,0)[i],flash=1 if i%2==0 else 0,cut=(4,-6,8,-3)[i],y=.34+.05*(i%3),life=.42) for i,t in enumerate(H[:4])]+[D(at=z,push=.10,big=1,numbers=[88400],ny=.72,cut=2)],freeze=[D(at=z+.02,**{'for':.13})],
 dark=[D(at=.0,much=.80,color=DARK,**{'for':2.12,'in':.15,'out':.03}),D(at=z-.01,much=.68,color='#061c40',**{'for':.7,'in':.02,'out':.45})],
 camera=[D(at=.02,zoom=1.16,x=.78,y=.20,go=.30,back=.10,**{'for':.62}),D(at=1.80,zoom=1.08,x=.50,y=.26,go=.22,back=.1,**{'for':.28})],shake=[D(at=H[0],much=.007,**{'for':1.0}),D(at=z-.01,much=.030,**{'for':.38})],
 giant=[D(at=H[0],pose='hurt'),D(at=2.95,pose='stand')],stagger=[D(at=z+.02,rot=-5,x=-.03,sink=.03,**{'for':.6})])

# True Arts, one place: she strikes the ground and floats, and under him the sea stands up as a column that does not fall
H=ticks(26,35,44,53,62); col=[]
for i,t in enumerate(H): 
    big=i==4; col+=[E(t-.03,'pillar',x=.35,y=-.05,w=(.62,.74,.86,.96,1.04)[i],tall=(1.05,1.15,1.25,1.35,1.42)[i],layer='under',flip='h' if i%2 else '',hot=.10,**{'for':1.5 if big else .72}),E(t+.01,'ring',x=.35,y=.0,w=(.9,1.0,1.1,1.2,2.2)[i],flat=.22,thick=36 if big else 14,**{'for':.5 if big else .3}),spray(t,.35,.05,24 if big else 6,40+i,1.15 if big else .7,90 if big else 44),emb(t,.35,.02,110 if big else 34,.14,1.4 if big else .8,41+i,up=.9,wide=.55)]
z=H[4]
save('true',ability='True Arts',name='Where the Sea Stands',length=3.75,
 body=B((0,'raise',D(x=.80,go=.05,look='tense')),(.24,'press',D(x=.80,go=.03,flash=1,look='')),(.62,'float',D(x=.79,y=.09,go=.16,look='')),(1.70,'high',D(x=.785,y=.17,go=.12,look='tense')),(2.00,'bring',D(x=.77,y=.11,go=.05,flash=1,look='')),(2.62,'sink',D(x=.785,y=.05,go=.14,look='plain')),(2.86,'press',D(x=.79,y=0,go=.08,look='plain')),(3.30,'idle',D(x=.80,go=.08,look='plain'))),
 effects=[E(.02,'gather',w=.24,reach=.46,n=60,**lamp('raise',.80),**{'for':.20}),E(.26,'ring',x=.78,y=-.005,w=.9,flat=.25,thick=26,**{'for':.36}),E(.26,'burst',x=.76,y=.01,w=.42,layer='mid',tone='deep',**{'for':.30}),spray(.27,.76,.01,6,39,.5,36),
  E(.42,'crack',x=.35,w=1.25,layer='floor',**{'for':2.7}),E(.50,'gather',x=.35,y=.02,w=.34,reach=.55,n=80,seed=6,**{'for':.34}),E(.60,'aura',x=.79,w=.40,layer='mid',**{'for':1.36})]+col+
  [E(1.78,'glint',w=.7,**lamp('high',.785,.17),**{'for':.16}),E(z-.02,'burst',x=.35,y=.10,w=1.10,layer='under',tone='deep',**{'for':.5}),E(z+.16,'ring',hit=4,x=.35,y=.0,w=1.6,flat=.22,thick=20,**{'for':.5})],
 hits=[D(at=t,push=.015*(-1)**i,numbers=[(20100,30150,40200,50250)[i]],row=(0,4,1,3)[i],life=.42,flash=1 if i%2==0 else 0,cut=(88,82,95,86)[i],y=.30+.07*i) for i,t in enumerate(H[:4])]+[D(at=z,push=.08,big=1,numbers=[160300],ny=.72,cut=90)],freeze=[D(at=z+.02,**{'for':.15})],
 dark=[D(at=.0,much=.55,color='#06122c',**{'for':.24,'in':.10,'out':.1}),D(at=.30,much=.86,color=DARK,**{'for':1.70,'in':.15,'out':.03}),D(at=z-.01,much=.80,color='#07244c',**{'for':1.15,'in':.02,'out':.6})],
 camera=[D(at=0,zoom=1.20,x=.77,y=.16,go=.25,back=.14,**{'for':.34}),D(at=.70,zoom=1.06,x=.46,y=.34,go=.4,back=.1,**{'for':1.2}),D(at=z+.22,zoom=1.07,x=.48,y=.26,go=.4,back=.3,**{'for':.6})],
 shake=[D(at=.25,much=.012,**{'for':.08}),D(at=H[0],much=.006,**{'for':1.1}),D(at=z-.01,much=.034,**{'for':.40})],giant=[D(at=H[0],pose='hurt'),D(at=2.95,pose='stand')],stagger=[D(at=z+.02,rot=-6,x=-.03,sink=.04,**{'for':.8})])

# Super Arts, the whole field: she rises over the dark stage, the sea stands up at the horizon, lances of water fall, then the sea itself
H=ticks(30,42,54,66,78,90,102,114,128); fall=[]; spots=(.34,.24,.44,.30,.40,.20,.36,.28); came=(-.22,.28,-.12,.34,-.30,.16,.30,-.20)
for i,t in enumerate(H[:8]):
    x=spots[i]; g=i/7   # every blow is larger than the one before, so that the last one is the release
    fall+=[E(t-.12,'cone',x=round(x+came[i]*.6,3),y=1.08,w=1.12,rot=round(math.degrees(math.atan2(-1.05,came[i]*.6)),1),tall=.13+.09*g,hot=.24,thin=0,layer='mid',**{'for':.26}),E(t,'pillar',x=x,y=-.05,w=.26+.22*g,tall=.8+.40*g,layer='under',flip='h' if i%2 else '',**{'for':round(min(.60+.35*g,H[8]-.04-t),3)}),E(t+.01,'ring',x=x,y=.0,w=.6+1.2*g,flat=.22,thick=10+18*g,**{'for':.34})]+([E(t,'burst',x=x,y=.10,w=.46+.10*g,layer='mid',thin=.7,**{'for':.30})] if i in(0,3,6) else [])+[spray(t,x,.1,3+round(9*g),60+i,.5+.5*g,36+30*g),emb(t,x,.08,14+round(40*g),.4+.4*g,.6,60+i)]
z=H[8]
# The last beat is one picture over the whole field. With the wave: she draws the sea back, for a third of a second nothing falls, then it breaks over him from
# behind her, and one low column stands where it broke. Until the wave is painted the column says it three times, side by side, as wide as the field.
if 'wave' in WAITING: last=[E(z-.05+.03*k,'pillar',x=x,y=-.06,w=w,tall=tall,layer='under',flip=flip,hot=.12,**({'tone':'deep'} if k else {}),**{'for':1.25}) for k,(x,w,tall,flip) in enumerate(((.33,.76,1.62,''),(.0,.58,1.40,'h'),(.71,.58,1.40,'')))]
else: last=[E(z-.12,'wave',x=.46,y=.44,w=1.62,hot=.20,thin=.6,layer='under',**{'for':1.35}),E(z,'pillar',x=.30,y=-.06,w=.62,tall=.62,layer='under',tone='deep',hot=.05,**{'for':1.0})]
save('super',ability='Super Arts',name='All the Water There Is',length=6.7,
 body=B((0,'press',D(x=.80,go=.04,look='tense')),(.26,'raise',D(x=.79,y=.04,go=.07,look='plain')),(.38,'high',D(x=.775,y=.30,go=.26,look='')),(1.00,'command',D(x=.775,y=.30,flash=1,look='tense')),(1.80,'high',D(x=.77,y=.31,go=.08,look='tense')),(2.60,'command',D(x=.775,y=.31,flash=1,look='tense')),(3.40,'float',D(x=.775,y=.32,go=.08,look='tense')),(3.86,'high',D(x=.77,y=.36,go=.12,look='tense')),(4.19,'bring',D(x=.74,y=.24,go=.06,flash=1,look='')),(4.82,'sink',D(x=.77,y=.08,go=.26,look='plain')),(5.12,'calm',D(x=.80,y=0,go=.10,look='plain')),(6.28,'idle',D(x=.80,look='plain'))),
 effects=[E(.02,'gather',w=.24,reach=.5,n=70,**lamp('press',.80),**{'for':.26}),E(.26,'ring',x=.79,y=-.005,w=1.0,flat=.25,thick=28,**{'for':.38}),E(.27,'pillar',x=.79,y=-.05,w=.34,tall=1.0,layer='under',**{'for':.62}),spray(.27,.79,.0,8,58,.6,40),
  E(.44,'towers',x=.50,w=1.02,layer='back',**{'for':1.62}),E(1.80,'towers',x=.47,w=1.30,layer='back',**{'for':1.50}),E(3.00,'towers',x=.53,w=1.66,layer='back',**{'for':1.40}),E(.62,'aura',x=.775,w=.36,layer='mid',**{'for':.5}),E(.74,'glint',w=.8,**lamp('high',.775,.30),**{'for':.22}),E(.90,'crack',x=.36,w=1.7,layer='floor',**{'for':4.2})]+fall+
  [E(3.88,'gather',w=.34,reach=.7,n=110,seed=15,**lamp('high',.77,.36),**{'for':.30}),E(4.02,'glint',w=1.0,**lamp('high',.77,.36),**{'for':.18}),
  *last,
  E(z,'ring',x=.36,y=.26,w=2.2,thick=9,color=PALE,**{'for':.40}),E(z+.01,'ring',x=.37,y=.02,w=3.0,flat=.22,thick=14,**{'for':.6}),spray(z,.37,.1,40,77,1.3,62),emb(z,.37,.2,120,1.1,1.9,51),emb(z+.12,.45,.9,150,.05,2.3,61,up=-.9,wide=1.3)],
 hits=[D(at=t,push=.012*(-1)**i,numbers=[(12060,15075,18090,24120,30150,36180,45225,54270)[i]],flash=1 if i==0 else 0,row=(0,1,2,3,1,5,2,0)[i],life=.26,punch=0,cut=(74,-70,82,-66,64,-80,-68,72)[i],y=.24+.05*(i%4)) for i,t in enumerate(H[:8])]+[D(at=z,push=.09,big=1,numbers=[266330],ny=.72,cut=-28)],
 freeze=[D(at=H[0]+.02,**{'for':.06}),D(at=z+.02,**{'for':.18})],
 dark=[D(at=.0,much=.70,color=DARK,**{'for':.50,'in':.10,'out':.2}),D(at=.40,much=.90,color=BLACK,**{'for':3.84,'in':.35,'out':.03}),D(at=z-.02,much=.84,color='#041a3c',**{'for':1.9,'in':.02,'out':.7})],
 camera=[D(at=.10,zoom=1.18,x=.74,y=.30,go=.4,back=.16,**{'for':.62}),D(at=3.86,zoom=1.12,x=.60,y=.44,go=.2,back=.08,**{'for':.32}),D(at=z+.5,zoom=1.08,x=.52,y=.24,go=.6,back=.4,**{'for':.9})],
 shake=[D(at=H[0],much=.007,**{'for':2.7}),D(at=z-.01,much=.034,**{'for':.42})],
 giant=[D(at=H[0],pose='hurt'),D(at=5.0,pose='knee')],total=D(at=5.40,sum=501500,**{'for':1.05}),stagger=[D(at=z+.04,rot=-6,x=-.02,sink=.06,**{'for':.7})])

save('win',ability='Win',length=1.8,body=B((0,'idle',{}),(.22,'raise',plain),(.36,'win',D(look='plain',punch=.6))),giant=[D(at=0,pose='knee')],
 effects=[E(.24,'gather',w=.12,reach=.2,n=24,**lamp('win',.80),**{'for':.14}),E(.42,'glint',w=.40,**lamp('win',.80),**{'for':.30}),emb(.40,.8,.081,40,.35,1.2,4,up=.4)],dark=[D(at=.3,much=.35,color='#06122c',**{'for':1.4,'in':.3,'out':.3})])
save('fall',ability='Beaten',length=3.0,start=.44,
 body=B((0,'idle',{}),(.45,'hurt',D(x=.76,go=.12,look='plain',flash=1)),(.80,'kneel',D(x=.78,look='plain',shade=1.2)),(1.72,'lying',D(x=.70,look='plain',shade=1.7,shade_x=.03,punch=.8))),
 effects=[E(.44,'burst',x=.865,y=.161,w=.581,hot=.03,layer='mid',**{'for':.36}),E(.44,'ring',x=.848,y=.145,w=.565,thick=16,layer='mid',**{'for':.25}),emb(.45,.744,.161,36,.45,.6),E(.82,'dust',x=.72,w=.202,**{'for':.4}),E(1.74,'dust',x=.732,w=.403,**{'for':.55})],
 hits=[D(at=.45,on=1,x=.74,y=.20,ny=.47,numbers=[4870],push=0,big=0)],freeze=[D(at=.47,**{'for':.08})],shake=[D(at=.45,much=.018,**{'for':.12}),D(at=1.73,much=.006,**{'for':.06})],
 giant=[D(at=.04,pose='windup'),D(at=.40,pose='punch'),D(at=.95,pose='stand')],stagger=[D(at=.05,rot=-4,x=-.05,**{'for':.22}),D(at=.32,rot=3,x=.12,**{'for':.45})],dark=[D(at=1.75,much=.45,color='#06122c',**{'for':1.3,'in':.5,'out':.1})])
