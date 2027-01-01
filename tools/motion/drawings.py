"""Writes the job for a sheet of new drawings: four on one picture, two when they are tall, one when he is wider than a quarter (T-260: 128 pixels of the art). It buys nothing: tools/art/jobs/run.sh does.
  python3 drawings.py drawings_u01.json sheet_a [first good sheet.png] > job.json
  python3 drawings.py shapes_water.json water_pillar > job.json      one shape of an element
Why the words are as they are: docs/MOTION.md, "Buying"."""
import sys,json
SHEET="""Picture 1 is the finished figure, true pixel art. Draw %(many)s
%(plan)sThey are key drawings of one attack animation, so all of them show exactly the same person at exactly the same size: the same %(person)s.
%(holds)s
%(poses)s
Each drawing is seen from the side, strong clear silhouette, big readable pose, %(manner)s.
The same kind of square pixel grid as in picture 1 over the whole picture: every pixel is one flat square of the same size, hard edges, no blur, no half pixels, dark outline.
The background is the same flat plain color as in picture 1 everywhere, no lines, no frames.
No light and no effects: no glow, no slash, no trail, no smear, no sparks, no shadow, no ground, no text, no numbers."""
HOLDS="The weapon in every drawing is the same one: %(weapon)s. Same length and form each time, one single piece, one weapon only, two arms, two legs, the fingers close around the grip."   # another sentence, "holds", for who fights with his fists or a shield
FOUR="FOUR drawings of this one figure on one picture, two above and two below, each alone in its own quarter with empty background between them, nothing touches or crosses the middle lines."
TWO="TWO drawings of this one figure on one picture, one in the left half and one in the right half, with empty background between them, both standing at the same height low in the picture, a lot of free room above them for the weapon."
ONE="ONE drawing of this one figure alone on the picture, exactly as large as in picture 1, the soles at the same height as there. The build is that of picture 1: a large head, a compact trunk and short legs, the head as large against the body as there, trunk and legs never longer than there. Only the pose is quite another one than in picture 1, big and wild, the line of the whole body, arms, legs and cloth drawn anew for it. The squares of the pixel grid are exactly as small as in picture 1, never larger, so the head has just as many squares across as there. With empty background all around it."
PLAN="""Picture 2 is a rough plan of colored blocks for these poses. Copy from it only the pose, the outline of the limbs, the size and the place on the picture. The figure itself, her face, hair, clothes, staff, lantern and finish are those of picture 1. The blocks are no style: arms and legs taper and bend softly under cloth, no tubes, no joints, no flat areas.
"""   # words alone give a pose that looks like the still (art-src/worlds/README.md)
SIZE="""
Size is the most important thing. Picture %d shows other drawings of the figure in the right size. Draw it in exactly that size here: the head with hair is as large as there, a standing body would be two fifths of the height of the whole picture. Do not make the figure smaller to make room for the weapon; """
def said(p): return p if isinstance(p,str) else f"{p['where']}: {p['shows']} {p['weapon']} {p['stands']}"   # a drawing as one text, or in its parts, as the tool that buys wants them (R116)
def job(h,name,size=None):
    sheet=h['sheets'][name]; tall=len(sheet)==2; alone=len(sheet)==1; poses=[said(p) for p in sheet]; named=[{k:p[k] for k in('name','shows','weapon','stands')} for p in sheet if isinstance(p,dict)]
    plan=h.get('plans',{}).get(name); along=h['references']+([plan] if plan else [])
    words=SHEET%dict(h,many=ONE if alone else TWO if tall else FOUR,poses='\n'.join(poses),plan=PLAN if plan else '',holds=h.get('holds') or HOLDS%h)
    if alone: words=words.replace('They are key drawings of one attack animation, so all of them show','It is one key drawing of an attack animation and shows').replace('Each drawing is seen','The figure is seen').replace('in every drawing','here')
    if size: words+=SIZE%(len(along)+1)+('the weapon fits above it, the soles are near the lower edge.' if tall else 'let the weapon be shorter or let it come close to the edge instead.')
    return dict(kind='still',unit=h['unit'],name=name,prompt=words,references=along+([size] if size else []),model=h.get('model','google/nano-banana-3/edit'),resolution='2K',shape='1:1',trial='motion',level=0,**({'drawings':named} if named else {}))
def shape(h,name):
    s=h['shapes'][name]; return dict(kind='still',unit=h['unit'],name=name,prompt=s['prompt'],references=s['references'],model=s['model'],resolution='1K',shape=s['shape'],trial=h['trial'],level=0,drawings=[dict(name=name,shows=s['shows'])])
if __name__=='__main__': h=json.load(open(sys.argv[1])); print(json.dumps(shape(h,sys.argv[2]) if 'shapes' in h else job(h,*sys.argv[2:4]),indent=1))
