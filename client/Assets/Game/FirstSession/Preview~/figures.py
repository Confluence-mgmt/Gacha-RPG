# The heroes of the first session as they stand in a fight, enlarged by whole pixels out of our own battle stills in art-src, the face of Rusk on
# a ground like that of the other faces, Tamsin as a shadow, and the soft light behind the one place to tap. Nothing is bought or fetched.
#   python3 -I client/Assets/Game/FirstSession/Preview~/figures.py      from the root of the repo; needs Pillow and numpy
import numpy as np
from PIL import Image,ImageDraw
MENU,HOME=(f'client/Assets/Game/{f}/Resources/Looks/Plain/Pictures/' for f in ('Menu','Home'))
WIDE,HIGH=180,216   # pixels of the art that everybody has around him: so all stand on one line, nobody is larger than he is, and the shape is that of the other fighters
TIMES=4
def hero(unit):
    a=Image.open(f'art-src/units/{unit}/still/pixels/pixels.png').convert('RGBA');return a.crop(a.getbbox())
for unit in ('u01','u02','u04','u05'):
    a=hero(unit);sheet=Image.new('RGBA',(WIDE,HIGH));sheet.paste(a,((WIDE-a.width)//2,HIGH-a.height))
    sheet.resize((WIDE*TIMES,HIGH*TIMES),Image.NEAREST).save(MENU+f'hero_{unit}.png',optimize=True)
# Rays as behind the painted faces, in the green of Earth. Head and shoulders, the middle of the head at 49 of 100 from the top (UiKit/README.md).
S=640;ground=Image.new('RGB',(S*2,S*2),(24,140,92));d=ImageDraw.Draw(ground)
for i in range(0,36,2):d.pieslice((-S,-S,S*3,S*3),i*10,i*10+10,fill=(86,190,132))
ground=ground.resize((S,S),Image.LANCZOS).convert('RGBA');a=hero('u04');head=a.crop((38,0,118,72)).resize((80*7,72*7),Image.NEAREST)
ground.alpha_composite(head,(40,S-72*7));ground.convert('RGB').save(MENU+'face_u04.png',optimize=True)
# Tamsin is not painted yet: she stands there as her own shadow out of art-src/outlines, in the light of her fire, in pixels like the others.
def shadow(high):
    a=Image.open('art-src/outlines/shapes/u06.png').convert('L').point(lambda v:255-v);a=a.resize((round(a.width*high/a.height),high),Image.LANCZOS)
    inside=np.pad(np.asarray(a)>127,2);near=inside.copy()
    for dy,dx in ((0,1),(0,-1),(1,0),(-1,0)):near&=np.roll(inside,(dy,dx),(0,1))
    down=np.linspace(0,1,inside.shape[0])[:,None,None];body=np.array([78,16,48])*(1-down)+np.array([34,8,42])*down
    rim=np.array([255,196,92])*(1-down)+np.array([232,84,48])*down;color=np.where((inside&~near)[...,None],rim,body)
    return Image.fromarray(np.dstack([color.round().astype('u1'),inside.astype('u1')*255]))
a=shadow(128);a=a.crop(a.getbbox());sheet=Image.new('RGBA',(WIDE,HIGH));sheet.paste(a,((WIDE-a.width)//2,HIGH-a.height));sheet.resize((WIDE*TIMES,HIGH*TIMES),Image.NEAREST).save(MENU+'hero_u06.png',optimize=True)
ground=Image.new('RGB',(S*2,S*2),(150,28,44));d=ImageDraw.Draw(ground)
for i in range(0,36,2):d.pieslice((-S,-S,S*3,S*3),i*10,i*10+10,fill=(230,120,92))
ground=ground.resize((S,S),Image.LANCZOS).convert('RGBA');head=a.crop((26,0,117,76)).resize((91*7,76*7),Image.NEAREST);ground.alpha_composite(head,(0,S-76*7));ground.convert('RGB').save(MENU+'face_u06.png',optimize=True)
# A light that is strongest where the edge of the button is, and nothing in the middle, so that the words stay as they are.
w,h=640,300;x=np.abs(np.arange(w)-(w-1)/2)-(w/2-90);y=np.abs(np.arange(h)[:,None]-(h-1)/2)-(h/2-90)
far=np.hypot(np.maximum(x,0),np.maximum(y,0))+np.minimum(np.maximum(x,y),0);light=np.where(far>0,np.clip(1-far/80,0,1)**3,np.clip(1+far/30,0,1))
Image.fromarray(np.dstack([np.full((h,w,3),255,'u1'),(light*255).round().astype('u1')])).save(HOME+'glow.png',optimize=True)
