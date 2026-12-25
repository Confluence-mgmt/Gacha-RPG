cd tools/art/post
bash run.sh --test tests.test_limits tests.test_post 2>&1 | grep -E "^FAIL|Error|^Ran|^OK"
V=$(ls -d ~/.cache/gacha-rpg-art-post/*/bin/python | head -1); cp "$P" . 2>/dev/null
cat > /tmp/probe.py <<'PY'
import itertools,sys
import numpy as np
from pathlib import Path
from tests import draw
from artpost.run import Unit
T=Path('/tmp/probe'); T.mkdir(exist_ok=True)
sys.stdout.reconfigure(line_buffering=True)
tm=eval(open('/tmp/calm').read()) if 0 else None
calm=[dict(arm=v) for v in (30,-30,-80,-120,-60,30,60,60,55,45,38,32)]
miss=[];n=0
for act,l in (("basic_1",12),("guard",8)):
  for name,w in (("x40",dict(dx=40)),("x-40",dict(dx=-40)),("x60",dict(dx=60)),("x56",dict(dx=56)),("x-56",dict(dx=-56)),("x80",dict(dx=80)),("y-20",dict(dy=-20)),("y-40",dict(dy=-40)),("y-80",dict(dy=-80)),("nofeet",dict(no_feet=True)),("none",{})):
    for k in (1,2,3):
      if name=="none" and k>1: continue
      s=5 if act=="basic_1" else 3
      base=calm if act=="basic_1" else [{}]*8
      ps=[{**p,**(w if s<=i<s+k else {})} for i,p in enumerate(base)]
      try:
        r=Unit(draw.write_unit(T/"j",{act:(ps,{"hit":5}) if act=="basic_1" else ps})).action(act)[1]; bad=[(c["check"],c["value"]) for c in r["checks"] if not c["ok"]]
      except Exception as e: bad=[repr(e)[:80]]
      n+=1
      if (not bad)!=(name=="none"): miss.append((act,name,k)); print("MISS",act,name,k,bad)
print("jumps",n,"missed",len(miss))
rng=np.random.default_rng(5)
for i in range(40):
  c=tuple(int(v) for v in rng.integers(10,250,3))
  try:
    u=Unit(draw.write_unit(T/"c",{"hit":[{}]*6},master=dict(coat=c)))
  except Exception as e: print("refused",c[::-1],c[1]-max(c[0],c[2]),str(e)[:50]); continue
  d,r=u.action("hit"); m=np.median(d[-1][172:194,166:182].reshape(-1,4),axis=0)
  off=np.abs(m[:3]-c).max(); bad=[(x["check"],x["value"]) for x in r["checks"] if not x["ok"]]
  print("ok " if off<12 and not bad and m[3]==255 else "BAD",c[::-1],"->",m[:3][::-1],m[3],bad)
PY
PYTHONPATH=. $V /tmp/probe.py
