git grep -n "TestConfig.With(\|Shipped.Text" -- server/Game.Server.Tests | grep -i "static\|Shipped { get" | head
python3 - <<'P'
import json,re
p='config/combat.json';c=json.load(open(p));a=c['rules']['actions'];a.pop('basic')
for k in('skill','arts','trueArts','superArts'):
    a[k].pop('durationTicks');a[k].pop('hits')
json.dump(c,open(p,'w'),indent=2)
P
CHECK_PART=server-2 bash scripts/check.d/40-server.sh > o.txt 2>&1; grep -E "^\s+Failed |Failed!|Passed!|FAILED" o.txt | head -40
CHECK_PART=server-1 bash scripts/check.d/40-server.sh > o.txt 2>&1; grep -E "^\s+Failed |Failed!|Passed!|FAILED" o.txt | head -40
