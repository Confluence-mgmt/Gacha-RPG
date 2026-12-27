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
F='as a new unit comes +[0-9]+ s|plays well +[0-9]+ s|problem|NewUnits|wave [0-9]'
play main $w/old/config d_gold_1 1000
play branch config d_gold_1 1000
F='as a new unit comes +[0-9]+ s|plays well +[0-9]+ s|problem'
play branch config d_ 1000
play main $w/old/config d_ 1000
for u in u01 u04 u05 u06; do for a in basic skill arts; do swap "${u}_$a as on main" ${u}_$a d_gold_1 1000; done; done
swap "all basics" "u01_basic u04_basic u05_basic u06_basic" d_gold_1 1000
swap "all skills" "u01_skill u04_skill u05_skill u06_skill" d_gold_1 1000
swap "all arts" "u01_arts u04_arts u05_arts u06_arts" d_gold_1 1000
exit 0
