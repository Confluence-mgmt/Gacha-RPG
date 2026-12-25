bash server/install-postgres.sh >/dev/null 2>&1 || true
cat > /tmp/m.py <<'PY'
import subprocess,re
B='server/Game.Server/Battles/'; C='server/Game.Server/Configs/'; M='server/Game.Server/Migrations/0009_battles.sql'
muts=[
('nothing compared',B+'BattleChecker.cs','(won, replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Won, request.Ticks, request.EndHash, request.Taps.Length)','won'),
('hash not compared',B+'BattleChecker.cs','(won, replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Won, request.Ticks, request.EndHash, request.Taps.Length)','(won, replayed.Ticks, replayed.Taps) == (request.Won, request.Ticks, request.Taps.Length)'),
('ticks not compared',B+'BattleChecker.cs','(won, replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Won, request.Ticks, request.EndHash, request.Taps.Length)','(won, replayed.Hash, replayed.Taps) == (request.Won, request.EndHash, request.Taps.Length)'),
('won not compared',B+'BattleChecker.cs','(won, replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Won, request.Ticks, request.EndHash, request.Taps.Length)','(replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Ticks, request.EndHash, request.Taps.Length)'),
('end not needed',B+'BattleChecker.cs','if (replayed.Outcome != BattleOutcome.Running && ','if ('),
('taps not played',B+'BattleChecker.cs','BattleInput[] inputs = [.. request.Taps.Select(tap => Replay.ToSim(tap, 0))]','BattleInput[] inputs = []'),
('tier not passed on',B+'Fighters.cs','        Tier = (Tier)unit.Tier,\n',''),
('sample with the auto of the game','server/Game.Server.Tests/Battles/BattleSamples.cs','["skill"] = "boss_only"','["skill"] = "on"'),
('start_request',B+'BattleStore.cs','AddWithValue("request", request.RequestId);\n            begin','AddWithValue("request", Guid.NewGuid());\n            begin'),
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
