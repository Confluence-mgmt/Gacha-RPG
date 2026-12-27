set -uo pipefail
w=$(mktemp -d)
git fetch -q --depth 1 https://github.com/Confluence-mgmt/Gacha-RPG main && mkdir $w/old && git archive FETCH_HEAD config | tar x -C $w/old || { echo no main; exit 1; }
dotnet build -c Release tools/balance/Game.Balance -v q -nologo 2>&1 | tail -3
cat > $w/mk.py <<'P'
import sys,re,shutil
# mk.py base other dst ids: base config with the rows of the ids taken from the other one
base,other,dst,*ids=sys.argv[1:]
shutil.copytree(base,dst); s=open(dst+'/skills.json').read(); o=open(other+'/skills.json').read()
def span(t,i):
    a=t.index('"id": "%s"'%i); return a,t.index('\n    }',a)
for i in ids:
    a,b=span(s,i); c,d=span(o,i); s=s[:a]+o[c:d]+s[b:]
open(dst+'/skills.json','w').write(s)
P
n=0
# play <name> <config> <only> <fights>
play() { echo "#### $1"; dotnet run --no-build -c Release --project tools/balance/Game.Balance -- $2 --uses --fights $4 --only $3 > $w/o.txt 2>&1
 grep -E "$F" $w/o.txt; }
swap() { n=$((n+1)); python3 $w/mk.py config $w/old/config $w/c$n $2; play "$1" $w/c$n $3 $4; }
F='as a new unit comes +[0-9]+ s|plays well +[0-9]+ s|lower +[0-9]+ s|problem|Careful'
s=raid_dawn_herald_5
play main $w/old/config $s 4000
play branch config $s 4000
cd_() { cp -r config $w/$1; python3 - $w/$1/skills.json $2 <<'P'
import sys,re
p,*c=sys.argv[1:]; s=open(p).read()
for x in c[0].split(','):
    k,v=x.split('='); i=0; r=re.compile(r'("id": "en_dawn_herald_l\d+_%s"(?:(?!"id":)[\s\S])*?"cooldownMs": )\d+'%k); s,n=r.subn(lambda m:m.group(1)+v,s); print(k,v,n)
open(p,'w').write(s)
P
play "$1 $2" $w/$1 $s 4000; }
cd_ d1 ray=9000
cd_ d2 halo_ring=11000
exit 0
