"""What each line of a sheet hangs on. The film plays a sheet by its places on the field; the app has other places, other enemies and hits that
may miss. So every effect says from where it is meant (enemy, hero, weapon, field) and to which hit it belongs. A sheet may say it itself; what
it leaves open is filled in here, by what the effect is, when it comes and where it stands. The packer refuses a sheet in which it is missing."""
import json
from pathlib import Path
W,PIXEL,FEET=1080,2,(128,232)   # PIXEL: screen pixels for one pixel of the art, on a field 1080 wide (R75)
HOME,BOSS,EDGE=.80,.335,.52        # the hero's place, the middle of the enemy, and where a hero stands who strikes him
ENEMY,ENEMY_SOLES=.93,.985        # his drawings are 800 wide or so: shown by this factor, his soles at this share of their height
FIRE=[(0,(0,0,0)),(.10,(.16,0,.03)),(.33,(.86,.10,.03)),(.55,(1,.46,.06)),(.78,(1,.87,.22)),(.93,(1,1,.92)),(1,(1,1,1))]   # how light -> its color, of our own fire
WATER=[(0,(0,0,0)),(.10,(.01,.05,.16)),(.33,(.04,.24,.60)),(.55,(.10,.52,.90)),(.78,(.45,.86,1)),(.93,(.90,1,1)),(1,(1,1,1))]   # the same for water
TONES=dict(storm=[(0,'#0d0210'),(.35,'#26040f'),(.6,'#5c0a0c'),(.82,'#8f1a0a'),(.95,'#c22c0a'),(1,'#d8400c')],
 deep=[(0,'#1c0206'),(.3,'#7a0a08'),(.55,'#c8240a'),(.78,'#f06a10'),(1,'#ffc040')])   # the same effect in another light: how light it was -> its color
TONES_WATER=dict(storm=[(0,'#020818'),(.35,'#061a40'),(.6,'#0c3f86'),(.82,'#1660ae'),(.95,'#2590dc'),(1,'#48aeea')],
 deep=[(0,'#030a22'),(.3,'#0a2f78'),(.55,'#1a6fc4'),(.78,'#3fa4e6'),(1,'#9be4f6')])
ELEMENT=dict(u02='water')            # who does not burn. Everybody else is shown with fire
def cold(c):
    """a warm light of the fire -> the light of water that is about as light. A cold one stays"""
    r,g,b=[float(v) for v in c]; return (r,g,b) if b>=r else (b+.12*(r-b),g*.62+r*.38,r)
LEAD=.07                           # so long before the blow its cut may begin, and still belongs to it
CHARGE=('gather','glint','aura','rays','comet')   # comes before a blow, whether it strikes or not
def tips(unit):
    """guard and tip of each drawing in pixels of the art, counted from the soles: left is less, up is more"""
    d=json.loads((Path(__file__).with_name(f'weapon_{unit}.json')).read_text())
    out={n:{k:[round(v[k][0]-FEET[0],1),round(FEET[1]-v[k][1],1)] for k in('guard','tip')} for n,v in d['drawings'].items()}
    out['idle']=out['idle0']; return out
def spot(sheet,t):
    """the line of the body at t and where he stands when he has arrived"""
    x,y,line=HOME,0,sheet['body'][0]
    for b in sheet['body']:
        if b['at']>t+1e-6: break
        x,y,line=b.get('x',x),b.get('y',0),b
    return line,x,y
def tip(sheet,t,points):
    """where the point of the weapon is on the field"""
    line,x,y=spot(sheet,t)
    if line['pose'] not in points: raise ValueError(f'the drawing "{line["pose"]}" at {t} has no point of the weapon')
    dx,dy=points[line['pose']]['tip']; k=PIXEL/W; return x+dx*k*(-1 if line.get('right') else 1),y+dy*k-18/W
def link(s,points=None):
    hits=[h['at'] for h in s.get('hits',[]) if not h.get('on')]
    def near(t): return next((i for i,h in enumerate(hits) if abs(h-t)<=LEAD),None)
    def last(t): i=[i for i,h in enumerate(hits) if h<=t+LEAD+1e-6]; return i[-1] if i else None
    for e in s.get('effects',[]):
        n,x=e['what'],e.get('x')
        if 'from' not in e:
            e['from']='weapon' if n in('glint','rays') else 'field' if n=='towers' else 'hero' if n in('gather','aura','dust','cone') else 'enemy' if n in('slash_a','slash_b','pillar','comet','crater') or x<=EDGE else 'hero'
        if e['from']=='weapon' and x is None: e['x'],e['y']=[round(v,4) for v in tip(s,e['at'],points)]
        if 'hit' not in e and n not in CHARGE:
            i=last(e['at']) if e['from']=='enemy' else near(e['at'])
            if i is not None: e['hit']=i
    for k in s.get('dark',[])+s.get('flood',[]):
        i=near(k['at'])
        if 'hit' not in k and i is not None: k['hit']=i
    for g in s.get('giant',[]):
        i=last(g['at'])
        if 'hit' not in g and i is not None and g['pose']!='stand': g['hit']=i
    for c in s.get('camera',[]): c.setdefault('from','hero' if c['x']>EDGE+.05 else 'enemy')
    return s
