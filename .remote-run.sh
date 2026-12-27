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
F='as a new unit comes +[0-9]+ s|plays well +[0-9]+ s|lower +[0-9]+ s|problem|daybreak'
# t <name> <glow> <orb> <content> <physical 0/1> <stage>
t() { d=$w/t$1; [ -d $d ] || { cp -r config $d; sed -i "/wr_bright_plate_glow/s/\"amountBp\": 500/\"amountBp\": $2/" $d/effects.json; sed -i "/dawn_herald_l/s/\"orbMs\": 6500/\"orbMs\": $3/" $d/bosses.json
 [ $4 = 0 ] || { sed -i "/\"id\": \"raid_dawn_herald/s/\"unitXp\"/\"contentBp\": $4, \"unitXp\"/" $d/stages.json; }
 [ $5 = 0 ] || sed -i '/en_dawn_herald_l.._daybreak/s/"damageType": "magic"/"damageType": "physical"/' $d/skills.json
 dotnet run --no-build -c Release --project tools/balance/Game.Balance -- $d --write --fights 4 --only raid_dawn_herald_1 | grep wrote; diff -rq config $d; }
 play "$1 glow $2 orb $3 content $4 physical $5 $6" $d $6 4000; }
t F 250 6400 10500 0 raid_dawn_herald_5;t G 250 6400 11000 0 raid_dawn_herald_5
exit 0
