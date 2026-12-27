"""Holds the score sheets against rules.json (rulings R87, R91), every second picture. run.sh check.py out.json [ability ...]
Writes the numbers of every picture and check_<ability>.png with every tenth picture. Ends with 1 when a limit is broken."""
import sys,os,json,numpy as np,cv2; import play as p; from PIL import Image,ImageDraw
L=json.load(open(p.HERE+'rules.json')); STEP=2; ALL=['attack','hurt','skill','arts','true','super','win','fall']
def white(f): return float((f.min(-1)>=204).mean())
def outline(f,mask,reach=5):
    """Share of the outline of the enemy that differs from what is around it: by 10 in CIE Lab, by 5 in lightness alone. Two points for each place, inside and outside."""
    m=(mask>.5).astype('u1'); far=cv2.GaussianBlur(cv2.distanceTransform(m,cv2.DIST_L2,5)-cv2.distanceTransform(1-m,cv2.DIST_L2,5),(0,0),2); gy,gx=np.gradient(far); y,x=np.where(np.abs(far)<.7); h,w=m.shape
    k=(y>12)&(y<h-13)&(x>12)&(x<w-13); y,x=y[k],x[k]
    if len(y)<50: return 1.,1.
    lab=cv2.blur(cv2.cvtColor(f.astype('f4')/255,cv2.COLOR_RGB2LAB),(3,3)); n=np.hypot(gx[y,x],gy[y,x])+1e-6; dx,dy=gx[y,x]/n*reach,gy[y,x]/n*reach
    d=lab[np.round(y+dy).astype(int),np.round(x+dx).astype(int)]-lab[np.round(y-dy).astype(int),np.round(x-dx).astype(int)]; return float((np.sqrt((d**2).sum(1))>=10).mean()),float((np.abs(d[:,0])>=5).mean())
def seconds(bad): return round(sum(bad)*STEP/60,2)
def judge(rows):   # rows: time, white, enemy covered, outline by colour, outline by lightness, showcase or not
    free=[r for r in rows if not r[5]]; out=dict(white=max(r[1] for r in rows),too_white=seconds(r[1]>L['white_share_most'] for r in rows),covered=max([r[2] for r in free] or [0]),too_covered=seconds(r[2]>L['boss_covered_most'] for r in free),outline=min([r[3] for r in free] or [1]),lost_in_colour=seconds(r[3]<L['outline_lab_least'] for r in free),lost_in_light=seconds(r[4]<L['outline_light_least'] for r in free))
    out['ok']=out['too_white']<=L['white_seconds_most'] and not (out['too_covered'] or out['lost_in_colour'] or out['lost_in_light']); return out
def look(name,small=None):
    s=p.Score(name); rows=[]
    for i in range(0,int(s.len*60),STEP):
        f=p.frame(s,i/60,3+i/60); a,b=outline(f,p.STAT['mask']) if not p.STAT['cut'] else (1.,1.); rows.append([round(i/60,3),round(white(f),4),round(p.STAT['boss'],3),round(a,3),round(b,3),p.STAT['cut']])
        if small is not None and i%10==0: q=Image.fromarray(f).resize((270,300),Image.BILINEAR); ImageDraw.Draw(q).text((3,2),f'{i/60:.2f} w{rows[-1][1]*100:.0f} b{rows[-1][2]*100:.0f} o{a*100:.0f}/{b*100:.0f}',fill='cyan'); small.append(q)
    return rows
if __name__=='__main__':
    R={}; bad=False
    for n in sys.argv[2:] or ALL:
        small=[]; R[n]=look(n,small); S=Image.new('RGB',(8*270,-(-len(small)//8)*300)); [S.paste(q,(k%8*270,k//8*300)) for k,q in enumerate(small)]; S.save(p.M+f'check_{n}.png'); j=judge(R[n]); bad|=not j['ok']; print(n,' '.join(f'{k} {v}' for k,v in j.items()),flush=True)
    json.dump(R,open(sys.argv[1],'w')); sys.exit(int(bad))
