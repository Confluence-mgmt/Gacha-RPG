"""Holds the score sheets against rules.json (rulings R87, R91), every second picture. run.sh check.py out.json [ability ...]
Writes the numbers of every picture and check_<ability>.png with every tenth picture. Ends with 1 when a limit is broken.
run.sh check.py --giant film7_giant.json     writes the outline of the enemy as he stands: the app is measured by it (ruling R105)."""
import sys,os,json,numpy as np,cv2; import play as p; from PIL import Image,ImageDraw
L=p.RULES; STEP=2; ALL=['attack','hurt','skill','arts','true','super','win','fall']
def white(f): return float((f.min(-1)>=204).mean())
def outline(f,mask,reach=5):
    """Share of the outline of the enemy that differs from what is around it: in CIE Lab, and in lightness alone. Two points for each place, inside and outside."""
    m=(mask>.5).astype('u1')
    if not 0<m.sum()<m.size: return 0.,0.   # no enemy to be seen is the worst case, not the best
    far=cv2.GaussianBlur(cv2.distanceTransform(m,cv2.DIST_L2,5)-cv2.distanceTransform(1-m,cv2.DIST_L2,5),(0,0),2); gy,gx=np.gradient(far); y,x=np.where(np.abs(far)<.7); h,w=m.shape
    k=(y>12)&(y<h-13)&(x>12)&(x<w-13); y,x=y[k],x[k]
    if len(y)<50: return 0.,0.
    lab=cv2.blur(cv2.cvtColor(f.astype('f4')/255,cv2.COLOR_RGB2LAB),(3,3)); n=np.hypot(gx[y,x],gy[y,x])+1e-6; dx,dy=gx[y,x]/n*reach,gy[y,x]/n*reach
    d=lab[np.round(y+dy).astype(int),np.round(x+dx).astype(int)]-lab[np.round(y-dy).astype(int),np.round(x-dx).astype(int)]; return float((np.sqrt((d**2).sum(1))>=L['outline_lab_step']).mean()),float((np.abs(d[:,0])>=L['outline_light_step']).mean())
def measure(s,t,T):
    """One picture and its numbers."""
    f=p.frame(s,t,T); q=p.STAT; cut=q['cut']; a,b=(1.,1.) if cut else outline(f,q['mask'])
    return f,dict(t=round(t,3),white=round(white(f),4),light=round(q['light'],3),half=round(q['half'],3),veil=round(q['veil'],3),covered=round(q['boss'],3),lab=round(a,3),lightness=round(b,3),hero=round(q['hero'],3),touch=q['touch'],cut=cut)
def judge(rows):
    free=[r for r in rows if not r['cut']]; sec=lambda n: round(n*STEP/60,2); most=lambda k: max([r[k] for r in free] or [0]); least=lambda k: min([r[k] for r in free] or [1]); away=run=0
    for r in free: run=run+1 if r['hero']<L['hero_seen_least'] else 0; away=max(away,run)
    o=dict(white=max(r['white'] for r in rows),white_s=sec(sum(r['white']>L['white_share_most'] for r in rows)),light=most('light'),half=most('half'),veil=most('veil'),covered=most('covered'),lab=least('lab'),lightness=least('lightness'),hero_away_s=sec(away),words_touch=most('touch'))
    o['broken']=[k for k,bad in dict(white=o['white_s']>L['white_seconds_most'],light=max(o['light'],o['half'])>L['light_over_field_most'],veil=o['veil']>L['veil_most'],covered=o['covered']>L['boss_covered_most'],lab=o['lab']<L['outline_lab_least'],lightness=o['lightness']<L['outline_light_least'],hero=o['hero_away_s']>L['hero_hidden_seconds_most'],words=o['words_touch']>L['words_that_touch_most']).items() if bad]; return o
def look(name,small=None):
    s=p.Score(name); rows=[]
    for i in range(0,int(s.len*60),STEP):
        f,r=measure(s,i/60,3+i/60); rows.append(r)
        if small is not None and i%10==0: q=Image.fromarray(f).resize((270,300),Image.BILINEAR); ImageDraw.Draw(q).text((3,2),f"{r['t']:.2f} w{r['white']*100:.0f} l{r['light']*100:.0f} b{r['covered']*100:.0f} o{r['lab']*100:.0f}/{r['lightness']*100:.0f}",fill='cyan'); small.append(q)
    return rows
GRID=24
def giant():
    """His box from the middle of the field he stands on, in shares of its width, and how much of each of the 24 x 24 places of it he fills, 0 to 9, row by row from above."""
    a=p.G['stand']['im'][...,3].astype('f4'); a=a/255 if a.max()>1.5 else a; h,w=a.shape; y,x=np.where(a>.5); x0,x1,y0,y1=x.min(),x.max()+1,y.min(),y.max()+1; k=p.ENEMY/p.W
    cells=cv2.resize(a[y0:y1,x0:x1],(GRID,GRID),interpolation=cv2.INTER_AREA); at=lambda v,o:round(float((v-o)*k),4)
    return dict(left=at(x0,w*.5),right=at(x1,w*.5),top=at(y0,h*p.ENEMY_SOLES),bottom=at(y1,h*p.ENEMY_SOLES),rows=[''.join(str(int(min(9,v*10))) for v in row) for row in cells])
def write_giant(path):
    g=giant(); rows=g.pop('rows'); note='Written by tools/motion/check.py --giant. The giant of film 7 as it stands (ruling R105): its box in shares of the width of the field, from the middle of its feet, down is more, and how much of each of 24 x 24 places of the box it fills, 0 to 9, from the upper left on.'
    open(path,'w').write(json.dumps(dict(note=note,**g,rows=rows),indent=2)+'\n')
def main(out,names):
    if out=='--giant': write_giant(names[0]); return 0
    R={}; bad=False
    for n in names or ALL:
        small=[]; R[n]=look(n,small); S=Image.new('RGB',(8*270,-(-len(small)//8)*300)); [S.paste(q,(k%8*270,k//8*300)) for k,q in enumerate(small)]; S.save(p.M+f'check_{n}.png'); j=judge(R[n]); broken=j.pop('broken'); bad|=bool(broken)
        print(n,'BROKEN: '+', '.join(broken) if broken else 'ok',' '.join(f'{k} {v}' for k,v in j.items()),flush=True); worst=[r['t'] for r in R[n] if not r['cut'] and (max(r['light'],r['half'])>L['light_over_field_most'] or r['covered']>L['boss_covered_most'] or r['lab']<L['outline_lab_least'] or r['lightness']<L['outline_light_least'] or r['touch']>L['words_that_touch_most'] or r['hero']<L['hero_seen_least'])]
        if broken: print('  at',worst,flush=True)
    json.dump(R,open(out,'w')); return int(bad)
if __name__=='__main__': sys.exit(main(sys.argv[1],sys.argv[2:]))
