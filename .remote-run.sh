bash server/install-postgres.sh >/dev/null 2>&1 || true
cat > /tmp/m.py <<'PY'
import subprocess,re
B='server/Game.Server/Battles/'; C='server/Game.Server/Configs/'; M='server/Game.Server/Migrations/0009_battles.sql'
muts=[
('end not needed',B+'BattleChecker.cs','if (replayed.Outcome != BattleOutcome.Running && ','if ('),
]
for name,f,a,b in muts:
    s=open(f).read()
    if s.count(a)<1: print('NOT FOUND',name); continue
    open(f,'w').write(s.replace(a,b,1))
    r=subprocess.run(['timeout','400','dotnet','test','server/Game.Server.Tests','--filter','FullyQualifiedName~Battles|FullyQualifiedName~ConfigArchive|FullyQualifiedName~ServerConfig','--logger','console;verbosity=normal'],capture_output=True,text=True).stdout
    open(f,'w').write(s)
    failed=sorted(set(re.findall(r'^\s+Failed (?:Game\.Server\.Tests\.)?(.+?) \[',r,re.M)))
    err=re.findall(r'error CS\d+: [^\[]*',r)[:1]
    print(('RED  ' if failed else 'BUILD' if err else 'GREEN!!!'),name,failed[:14],err,flush=True)
PY
python3 /tmp/m.py
