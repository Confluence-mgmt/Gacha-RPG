# The signs of what works in a fight that T-135 added: nine plates in the frame and enamel of look.py's tile(), each with a white shape drawn here.
#   python3 signs.py [out folder]     needs what kit.py needs. No model, no paid picture, nothing fetched
# In three of them the shape stands up and to the left: BattleOverlay writes a number over the lower right corner.
import os,sys;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from kit import *
OUT=sys.argv[1] if len(sys.argv)>1 else os.path.abspath(os.path.dirname(os.path.abspath(__file__))+'/../Resources/Looks/Plain/Pictures')
# As in look.py, which cannot be imported: it paints the whole look when it starts.
GOLD=[(0,'#FFF6C4'),(.18,'#FFD766'),(.45,'#D9942B'),(.6,'#8E4F16'),(.8,'#E3A33A'),(1,'#FFE79A')];INK='#0A0512'
ENAMEL=dict(wound=('#FF5A7A','#8E0F3A','#33031C'),down=('#5B6BFF','#2B2FA8','#12134F'),state=('#FFB04A','#F0541C','#8A1408'),guard=('#4FB6FF','#1658C4','#0B1E63'),stop=('#B77BFF','#6223C0','#260A5C'),barrier=('#8CFFF4','#12A5B4','#06424F'),items=('#FFC247','#C4620F','#571C0C'))
def enamel(w,h,k):
    a,b,c=ENAMEL[k];o=grad(w,h,[(0,b),(.55,c),(.75,c),(1,b)]);o.alpha_composite(light(w,h,.5,1.0,.95,.95,a,1));o.alpha_composite(light(w,h,.5,-.1,1.1,.6,a,.8));o.alpha_composite(light(w,h,.5,.02,.8,.3,'#FFFFFF',.28));return o
W,S=144,8
class Shape:
    """White on a grid of 64 with a dark rim, as the signs of UiKit/Preview~/pictures.mjs"""
    def __init__(s): s.m=Image.new('L',(W*S,W*S));s.d=ImageDraw.Draw(s.m);s.k=(1.62,0,0)
    def at(s,k,x=0,y=0): s.k=(1.62*k,x*1.62,y*1.62);return s
    def p(s,x,y): k,dx,dy=s.k;return ((W/2+(x-32)*k+dx)*S,(W/2+(y-32)*k+dy)*S)
    def poly(s,*q,on=255): s.d.polygon([s.p(x,y) for x,y in q],fill=on);return s
    def dot(s,x,y,r,on=255,ry=None):
        a=s.p(x-r,y-(ry or r));b=s.p(x+r,y+(ry or r));s.d.ellipse([a,b],fill=on);return s
    def line(s,wide,*q,on=255):
        t=[s.p(x,y) for x,y in q];r=wide*s.k[0]*S/2;s.d.line(t,fill=on,width=round(r*2),joint='curve')
        for x,y in t: s.d.ellipse([x-r,y-r,x+r,y+r],fill=on)
        return s
    def gap(s,rim=3.4):
        """What stands there so far steps back from what comes next, by a dark rim."""
        s.under=s.m.copy();s.rim=rim;s.m=Image.new('L',s.m.size);s.d=ImageDraw.Draw(s.m);return s
    def done(s):
        m=s.m
        if hasattr(s,'under'): m=ImageChops.lighter(ImageChops.subtract(s.under,grow(m,s.rim*1.62)),m)
        return m
def grow(m,r):
    q=m.resize((W*4,W*4),Image.LANCZOS);z=int(r*4)*2+1;return Image.fromarray(cv2.dilate(np.asarray(q),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(z,z)))).resize(m.size,Image.LANCZOS)
def plate(name,k,shape):
    o=Image.new('RGBA',(W,W));q=lambda i:cutc(W,W,i,24-i*.6)
    for i,g in ((0,[(0,INK),(1,INK)]),(5,GOLD),(13,[(0,INK),(1,INK)])): lay(o,grad(W,W,g),mask(W,W,q(i)))
    lay(o,enamel(W,W,k),mask(W,W,q(17)));m=shape.done()
    lay(o,grad(W,W,[(0,INK),(1,INK)]),ImageChops.multiply(grow(m,4.6).resize((W,W),Image.LANCZOS),mask(W,W,q(15))))
    lay(o,grad(W,W,[(0,'#FFFFFF'),(.55,'#F0F0F0'),(1,'#BDBDBD')]),m.resize((W,W),Image.LANCZOS));o.save(f'{OUT}/{name}.png')
SHIELD=[(32,6),(43,11),(54,13),(54,30),(51,42),(44,51),(32,58),(20,51),(13,42),(10,30),(10,13),(21,11)]
def bust(s,x,y,k):
    f=lambda a,b:(x+(a-32)*k,y+(b-32)*k);s.dot(*f(32,19),12*k);s.poly(*[f(a,b) for a,b in ((26,30),(38,30),(40,36),(50,41),(56,56),(8,56),(14,41),(24,36))]);return s
def wound():
    s=Shape().at(.98,-6,-6)
    for x in (0,19,38): s.poly((20+x,3),(26+x,7),(20+x*.86,34),(3+x*.7,60-x*.2),(0+x*.7,57-x*.2),(8+x*.86,30))
    return s
def resist_down():
    s=Shape().at(.86,-8,-7)
    s.poly((29,7),(24,18),(35,27),(25,42),(30,57),(20,51),(13,42),(10,30),(10,13),(21,11));s.k=(s.k[0],s.k[1]+12,s.k[2]+3)
    s.poly((33,7),(43,11),(54,13),(54,30),(51,42),(44,51),(34,57),(29,42),(39,27),(28,18));return s
def state():
    s=Shape().at(1.0,-3,-1)
    # The flame leans back from a blade that points up to the right, so the corner of the number stays empty.
    s.poly((2,46),(0,32),(5,20),(9,26),(13,10),(20,18),(28,-1),(35,8),(43,2),(46,16),(20,48));s.gap(3.2)
    s.poly((59,3),(56,15),(24,45),(16,37),(47,6));s.poly((9,30),(14,26),(35,47),(30,52));s.poly((15,40),(21,46),(9,59),(2,52));return s
def barrier():
    # A dome over him, on a colour of its own: with a ring round him a judge took it for a target, and in blue for the cover.
    s=Shape();s.dot(32,43,30,ry=37);s.dot(32,43,23.5,0,ry=30.5);s.poly((0,50),(64,50),(64,90),(0,90),on=0);bust(s,32,38,.5);s.poly((0,50),(64,50),(64,57),(0,57));return s
def cover():
    s=Shape();bust(s,24,26,.86);s.gap();s.k=(1.62*.68,1.62*10,1.62*9);s.poly(*SHIELD);return s
def taunt():
    # Two arrows that end before the shield: one that ran into it was read as "goes through".
    s=Shape();s.k=(1.62*.74,1.62*14,0);s.poly(*SHIELD);s.k=(1.62,0,0)
    for y in (18,46): s.poly((-1,y-4),(9,y-4),(9,y-11),(24,y),(9,y+11),(9,y+4),(-1,y+4))
    return s
def items():
    s=Shape();s.k=(1.62*.92,1.62*-9,0);s.poly((24,4),(40,4),(40,10),(37,10),(37,22),(50,42),(50,54),(44,60),(20,60),(14,54),(14,42),(27,22),(27,10),(24,10));s.gap(3);s.k=(1.62,0,0)
    for x in (30,44): s.poly((x,20),(x+7,20),(x+18,36),(x+7,52),(x,52),(x+10,36))
    return s
def dazed():
    # Somebody with stars round his head. The star alone, as it was, said nothing to two judges.
    s=Shape();bust(s,32,42,.74)
    for x,y,r in ((10,20,10),(32,8,10),(54,20,10)): s.poly(*[(x+(r if i%2==0 else r*.45)*np.sin(i*np.pi/5),y-(r if i%2==0 else r*.45)*np.cos(i*np.pi/5)) for i in range(10)])
    return s
def sealed():
    s=Shape();s.dot(32,22,16);s.dot(32,22,9,0);s.poly((16,22),(23,22),(23,32),(16,32));s.poly((41,22),(48,22),(48,32),(41,32));s.poly((23,22),(41,22),(41,32),(23,32),on=0)
    s.poly((9,30),(55,30),(55,59),(9,59));s.dot(32,41,5,0);s.poly((29.5,42),(34.5,42),(36,52),(28,52),on=0);return s
if __name__=='__main__':
    for n,k,f in (('dazed','stop',dazed),('sealed','stop',sealed),('wound','wound',wound),('resist_down','down',resist_down),('state','state',state),('barrier','barrier',barrier),('cover','guard',cover),('taunt','guard',taunt),('item_speed','items',items)): plate('icon_'+n,k,f())
