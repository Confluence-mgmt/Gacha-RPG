bash server/install-postgres.sh >/dev/null 2>&1 || true
cat > /tmp/m.py <<'PY'
import subprocess,re
B='server/Game.Server/Battles/'; C='server/Game.Server/Configs/'; M='server/Game.Server/Migrations/0009_battles.sql'
muts=[
('believes the phone',B+'BattleChecker.cs','if (replayed.Outcome != BattleOutcome.Running && (won, replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Won, request.Ticks, request.EndHash, request.Taps.Length))','won = request.Won;\n        if (request.Ticks > 0)'),
('second end allowed',B+'BattleStore.cs','if (await update.ExecuteNonQueryAsync(change.Cancel) == 1) return;','if (await update.ExecuteNonQueryAsync(change.Cancel) <= 1) return;'),
('items not added',B+'Fighters.cs','(hp + adds.Hp, atk + adds.Atk, def + adds.Def)','(hp + adds.Hp, atk + 0, def + adds.Def)'),
('no time limit',B+'ReplayRoom.cs','stop.CancelAfter(TimeSpan.FromSeconds(_settings.ReplaySeconds));','stop.CancelAfter(TimeSpan.FromSeconds(_settings.ReplaySeconds * 20));'),
('gate not asked',B+'BattleService.cs','await gate.EnterAsync(change, stage);',''),
('no refund when it differs',B+'BattleService.cs','return await cost.GiveBackAsync(change, token);','return end == Ends.Differs ? 0 : await cost.GiveBackAsync(change, token);'),
('foreign battle found',B+'BattleStore.cs','FROM battles WHERE player_id = @me\n','FROM battles WHERE (player_id = @me OR player_id <> @me)\n'),
]
for name,f,a,b in muts:
    s=open(f).read()
    if s.count(a)<1: print('NOT FOUND',name); continue
    open(f,'w').write(s.replace(a,b,1))
    r=subprocess.run(['timeout','400','dotnet','test','server/Game.Server.Tests','--filter','FullyQualifiedName~Battles|FullyQualifiedName~ConfigArchive|FullyQualifiedName~ServerConfig','--logger','console;verbosity=normal'],capture_output=True,text=True).stdout
    open(f,'w').write(s)
    failed=sorted(set(re.findall(r'^\s+Failed (?:Game\.Server\.Tests\.)?([^\s(]+)',r,re.M)))
    err=re.findall(r'error CS\d+: [^\[]*',r)[:1]
    print(('RED  ' if failed else 'BUILD' if err else 'GREEN!!!'),name,failed[:6],err,flush=True)
PY
python3 /tmp/m.py
