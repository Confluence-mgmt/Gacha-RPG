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
F='as a new unit comes +[0-9]+ s|plays well +[0-9]+ s|problem'
sed 's#dotnet run --no-build -c Release --project tools/balance/Game.Balance -- $2#& --write#' <<< "" >/dev/null
for c in 2750 2800 2850 2900 2950 3000 3100; do
 cp -r config $w/k$c; sed -i "/\"level\": 15,/s/\"contentBp\": 2750/\"contentBp\": $c/" $w/k$c/stages.json; grep -c "\"contentBp\": $c" $w/k$c/stages.json
 dotnet run --no-build -c Release --project tools/balance/Game.Balance -- $w/k$c --write --fights 5 --only s1_10 | grep -E 'wrote|problem'
 for s in d_xp_1 d_gold_1 d_gear_1 d_evolve_earth_1 d_evolve_water_1 s1_10; do play "$c $s" $w/k$c $s 1000; done
done
exit 0
