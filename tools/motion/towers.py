"""The eleven cities on the horizon of Kaeda's Super Arts, drawn by numbers: dark towers, burning at the top. Used by the player and by the packer."""
import numpy as np
from PIL import Image,ImageDraw
def towers_drawing():
    q=np.random.default_rng(11); im=Image.new('RGBA',(1500,560)); d=ImageDraw.Draw(im)
    for i in range(11):
        c=70+i*136; w=int(q.integers(30,46)); top=int((150,230,110,200,60,170,90,215,130,190,100)[i]); dark=(26,6,22,255); d.polygon([(c-w,560),(c-w+7,top),(c+w-7,top),(c+w,560)],fill=dark)
        for j in range(3): d.rectangle((c-w+5+j*(w-8)//1.35,top-18,c-w+5+j*(w-8)//1.35+w//3,top),fill=dark)
        d.line([(c+w-7,top),(c+w,560)],fill=(255,150,50,255),width=4); d.line([(c-w+5,top-18),(c+w-5,top-18)],fill=(255,190,90,255),width=3)
        for j in range(7): y=top+30+j*52+int(q.integers(0,14)); x=c-w//2+int(q.integers(0,w)); d.rectangle((x-3,y,x+3,y+13),fill=(255,150,40,255))
    a=np.asarray(im).astype('f4')/255; a[...,:3]*=a[...,3:]; return a
