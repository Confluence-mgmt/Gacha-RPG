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
F='as a new unit comes +[0-9]+ s|plays well +[0-9]+ s|lower +[0-9]+ s|problem'
cd_() { n=$((n+1)); cp -r config $w/v$n; python3 - $w/v$n/skills.json $1 <<'P'
import sys,re
p,*c=sys.argv[1:]; s=open(p).read()
for x in c[0].split(','):
    k,v=x.split('='); r=re.compile(r'("id": "en_dawn_herald_l\d+_%s"(?:(?!"id":)[\s\S])*?"cooldownMs": )\d+'%k); s,m=r.subn(lambda q:q.group(1)+v,s); print(k,v,m)
open(p,'w').write(s)
P
play "$1 $2" $w/v$n $2 4000; }
for i in 1 3 5; do play "main $i" $w/old/config raid_hollow_mountain_$i 4000; play "branch $i" config raid_hollow_mountain_$i 4000; done
exit 0
