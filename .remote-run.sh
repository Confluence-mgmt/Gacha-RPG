bash server/install-postgres.sh >/dev/null 2>&1 || true
cat > /tmp/m.py <<'PY'
import subprocess,re
B='server/Game.Server/Battles/'; C='server/Game.Server/Configs/'; M='server/Game.Server/Migrations/0009_battles.sql'
muts=[
('seed_since new each time',B+'BattleStore.cs','coalesce(@since, begun)','coalesce(NULLIF(@since, @since), begun)'),
('closed not told',B+'BattleService.cs','(info.Energy, info.Closed) = (paid.Now, closed);','info.Energy = paid.Now;'),
('energy not told',B+'BattleService.cs','(info.Energy, info.Closed) = (paid.Now, closed);','info.Closed = closed;'),
('finish energy not told',B+'BattleService.cs','Result = verdict.Result, CostBack = back.Points, Energy = back.Now','Result = verdict.Result, CostBack = back.Points'),
('give up energy not told',B+'BattleService.cs','GiveUpBattleReply { CostBack = back.Points, Energy = back.Now }','GiveUpBattleReply { CostBack = back.Points }'),
('no cost back shown',B+'BattleStore.cs','CostBack = costBack,',''),
('sim fault thrown',B+'BattleChecker.cs','catch (Exception e) when (e is not (','catch (Exception e) when (e is not (Exception or '),
('ticks not checked',B+'BattleFeature.cs','return most >= limit','return most >= 0'),
('settings not at start',B+'BattleFeature.cs','.ValidateDataAnnotations().ValidateOnStart()','.ValidateDataAnnotations()'),
('other section',B+'BattleFeature.cs','BindConfiguration("Battles")','BindConfiguration("Battle")'),
('won time',B+'BattleService.cs','battle.Units, battle.StartedAt,','battle.Units, DateTimeOffset.UtcNow,'),
('won stage',B+'BattleService.cs','StageTable.FindById(battle.Stage)','StageTable.All[1]'),
('cost back on a win',B+'BattleService.cs','Result = BattleResult.Won, Received','Result = BattleResult.Won, CostBack = 1, Received'),
('empty log',B+'BattleService.cs','MessagePackSerializer.Serialize(request, Wire','MessagePackSerializer.Serialize(new FinishBattleRequest(), Wire'),
('start_request',B+'BattleStore.cs','AddWithValue("request", request.RequestId);\n            begin','AddWithValue("request", Guid.NewGuid());\n            begin'),
('end_request',B+'BattleStore.cs','update.Parameters.AddWithValue("request", request.RequestId)','update.Parameters.AddWithValue("request", Guid.NewGuid())'),
('many finishes at once',B+'BattleService.cs','using var place = await room.ForPlayerAsync(PlayerId, Cancel);','using var place = await room.ForPlayerAsync(Guid.NewGuid(), Cancel);'),
('xp order',B+'BattleRewards.cs','ORDER BY t.place','ORDER BY t.id'),
('falls of nobody',B+'Replay.cs','falls[died.Target]++','falls[died.Target] = 1'),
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

export F=sim/Game.Sim.FromConfig/BattleFingerprint.cs
python3 - <<'PY'
import subprocess,re
F='sim/Game.Sim.FromConfig/BattleFingerprint.cs'; s=open(F).read(); lines=s.split('\n')
for i,l in enumerate(lines):
    if i%12 or 'hash.Add(' not in l or 'foreach' in l: continue
for pick in ['hash.Add(unit.Attack);','hash.Add(unit.UnitSlot);','hash.Add((int)unit.Tier);','unit.Auto.Arts is','hash.Add(action.CooldownTicks);','hash.Add(effect.StackGroup);','hash.Add(setup.Waves.Length);']:
    j=next(i for i,l in enumerate(lines) if pick in l)
    open(F,'w').write('\n'.join(lines[:j]+lines[j+1:]))
    r=subprocess.run(['dotnet','test','sim/Game.Sim.Tests','--filter','FullyQualifiedName~BattleFingerprint'],capture_output=True,text=True).stdout
    print('RED  ' if 'Failed!' in r else 'GREEN!!!','fingerprint without',pick,flush=True)
open(F,'w').write(s)
PY
