# The large figures of the scenes, cut out of the key pictures in art-src. Nothing is bought or drawn anew.
#   1. LOOK_WORK=<folder> python3 client/Assets/Art/UiKit/Paint~/cut.py u01=art-src/units/u01/still/key_2b/level-0-1/generated.png u07=art-src/units/menu/still/tank_key/tank_key.png
#   2. LOOK_WORK=<folder> python3 client/Assets/Game/Story/Preview~/figures.py      from the root of the repo; needs Pillow and numpy
import os
import numpy as np
from PIL import Image,ImageDraw
OUT='client/Assets/Game/Story/Resources/Looks/Plain/Pictures/'
# low and high: how sure the net has to be that something is the figure. whole: what it saw through though it is solid, here the shield.
FIGURES={
    'story_u01':dict(cut='u01',low=.3,high=.9,box=(90,40,1776,2330),height=1240,soft=1,whole=None),
    'story_u07':dict(cut='u07',low=.75,high=.97,box=(110,130,1960,1950),height=1240,soft=260,whole=[(190,450),(900,330),(945,1480),(900,1560),(560,1780),(250,1540)]),
}
for name,f in FIGURES.items() if os.environ.get('LOOK_WORK') else ():
    a=np.asarray(Image.open(f"{os.environ['LOOK_WORK']}/hero_{f['cut']}.png").convert('RGBA')).astype('f4')
    alpha=np.clip((a[...,3]/255-f['low'])/(f['high']-f['low']),0,1)*255
    if f['whole']:
        m=Image.new('L',(a.shape[1],a.shape[0]));ImageDraw.Draw(m).polygon(f['whole'],fill=255);alpha=np.maximum(alpha,np.asarray(m))
    # Rocks and dust that the key picture cuts off at its foot end softly: on a tablet that edge stands beside the box.
    x0,y0,x1,y1=f['box'];alpha=alpha*np.clip((y1-np.arange(a.shape[0]))/f['soft'],0,1)[:,None]
    # Color times alpha while it is made smaller: otherwise the ground of the key picture comes back as a pale rim.
    a[...,:3]*=alpha[...,None]/255;a[...,3]=alpha
    high=f['height'];wide=round((x1-x0)*high/(y1-y0))
    b=np.dstack([np.asarray(Image.fromarray(a[y0:y1,x0:x1,c]).resize((wide,high),Image.LANCZOS)) for c in range(4)]).clip(0,255)
    b[...,:3]=np.where(b[...,3:]>0,b[...,:3]*255/np.maximum(b[...,3:],1),0).clip(0,255)
    Image.fromarray(b.round().astype('u1')).save(OUT+name+'.png',optimize=True);print(name,wide,high)
# T-265: ground had been left between the locks of u01. Outside the blade, which this figure never showed, she gets the cleaned alpha of Art/Heroes/Paint~/alpha.
#   HERO_WORK=<folder with cut_u01.png of Heroes/Paint~/mend.py --cut u01>
if os.environ.get('HERO_WORK'):
    f=FIGURES['story_u01'];x0,y0,x1,y1=f['box'];a=np.asarray(Image.open(os.environ['HERO_WORK']+'/cut_u01.png').convert('RGBa').crop((x0,y0,x1,y1)).resize((913,1240),Image.LANCZOS).convert('RGBA'));old=np.asarray(Image.open(OUT+'story_u01.png').convert('RGBA'));y,x=np.mgrid[0:1240,0:913]
    Image.fromarray(np.where(((x<285)&(y<585))[...,None],old,a)).save(OUT+'story_u01.png',optimize=True)
