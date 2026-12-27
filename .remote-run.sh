git fetch -q --depth 1 https://github.com/Confluence-mgmt/Gacha-RPG main; git show FETCH_HEAD:config/skills.json > /tmp/old.json; cp config/skills.json /tmp/new.json
run() { python3 - "$2" "$3" <<'P'
import json,sys
o={x['id']:x for x in json.load(open('/tmp/old.json'))['skills']}; n=json.load(open('/tmp/new.json'))
c=0
for i,x in enumerate(n['skills']):
    if x['id'].startswith('u0') and x['kind'] in sys.argv[1].split(','):
        c+=1
        if sys.argv[2]=='row': n['skills'][i]=o[x['id']]
json.dump(n,open('config/skills.json','w'),indent=2); print(c)
P
echo "#### $1"; dotnet test client/Dotnet/Tests --filter "Name~ItStaysCheap|Name~SixLayers|Name~ComfortSettings|Name~TheBossStandsOut|FullyQualifiedName~UnitPageTests.Kit" 2>&1 | grep -E "Failed |But was|outline stands|Passed!|Failed!" | cut -c1-260; }
run "true arts as on main" true_arts row
run "super arts as on main" super_arts row
run "true and super arts as on main" true_arts,super_arts row
run "all abilities of heroes as on main" basic,skill,arts,true_arts,super_arts row
