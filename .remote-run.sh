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
python3 - <<'P'
p='tools/balance/Game.Balance/Program.cs';s=open(p).read()
s=s.replace("        problems.AddRange(report.Problems());","""        problems.AddRange(report.Problems());
        foreach (var r in report.Reports.Where(r => r.Style != Style.Auto)) foreach (var g in r.Fights.SelectMany(f => f.Taken).Where(t => t.Key.Skill.EndsWith("daybreak")).GroupBy(t => t.Key.Unit).OrderBy(g => g.Key)) Console.WriteLine($"ZZ {r.Stage.Id} {r.Style} {r.PartyLevel} unit {g.Key} hits {g.Sum(t => t.Value.Count)} share {g.Sum(t => t.Value.ShareBp) / Math.Max(1, g.Sum(t => t.Value.Count))} by fight {string.Join(" ", g.Select(t => t.Value.ShareBp / Math.Max(1, t.Value.Count)).GroupBy(x => x).OrderBy(x => x.Key).Select(x => x.Key + "x" + x.Count()).Take(12))}");""",1)
open(p,'w').write(s)
P
dotnet build -c Release tools/balance/Game.Balance -v q -nologo 2>&1 | tail -2
F='^ZZ'
play main1000 $w/old/config raid_dawn_herald_5 1000
play branch1000 config raid_dawn_herald_5 1000
play branch4000 config raid_dawn_herald_5 4000
exit 0
