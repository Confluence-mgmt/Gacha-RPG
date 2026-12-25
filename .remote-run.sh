bash server/install-postgres.sh >/dev/null 2>&1 || true
cat > /tmp/m.py <<'PY'
import subprocess,re
B='server/Game.Server/Battles/'; C='server/Game.Server/Configs/'; M='server/Game.Server/Migrations/0009_battles.sql'
muts=[
('no early check',B+'BattleChecker.cs','if (request.Ticks > terms.MostTicksAfter(battle.Age))','if (request.Ticks > terms.MostTicksAfter(battle.Age) + 1_000_000)'),
('speed one',B+'BattleSettings.cs','* FastestSpeed /','* Math.Min(1, FastestSpeed) /'),
('known id not looked up',B+'BattleService.cs','&& !await store.IsKnownAsync(PlayerId, request.RequestId, Cancel)',''),
('no joining',B+'ChecksUnderWay.cs','if (other.Finish == finish && !other.Verdict.IsFaulted)','if (other.Finish == finish + "x")'),
('replay ends with the call',B+'BattleChecker.cs','() => ReplayAsync(player, battle, config, terms, request), cancel)','() => ReplayAsync(player, battle, config, terms, request).WaitAsync(cancel), cancel)'),
('replays not limited',B+'BattleStore.cs','AND replays < @most','AND @most > 0'),
('replays not counted',B+'BattleStore.cs','SET replays = replays + 1','SET replays = replays'),
('refunds without end',B+'BattleService.cs','(!counts || facts.CheckedRefunds <','(facts.Replays >= 0 || facts.CheckedRefunds <'),
('give up after replay free',B+'BattleService.cs','counts = facts.Replays > 0 ||','counts ='),
('starts without end',B+'BattleService.cs','StartsWithoutResultAsync(change) >= BattleTerms','StartsWithoutResultAsync(change) - 999 >= BattleTerms'),
('lost starts count',B+'BattleStore.cs',"interval '1 hour' AND result NOT IN ('won', 'lost')","interval '1 hour'"),
('old payment asked for',B+'BattleService.cs','comesBack = isKnown &&','comesBack ='),
('time before the lock',B+'BattleStore.cs','FROM clock_timestamp() AS begun','FROM now() AS begun'),
('cleanup takes the seed',B+'BattleCleanup.cs',"result IN ('won', 'lost')","result IS NOT NULL"),
('delete unguarded',M,"IF EXISTS (SELECT FROM gone WHERE ended_at IS NULL","IF false AND EXISTS (SELECT FROM gone WHERE ended_at IS NULL"),
('seed unguarded',M,"IF EXISTS (SELECT FROM gone g","IF false AND EXISTS (SELECT FROM gone g"),
('truncate allowed',M,"ALTER TABLE battles ENABLE ALWAYS TRIGGER never_all;","DROP TRIGGER never_all ON battles;"),
('gate not asked',B+'BattleService.cs','await gate.EnterAsync(change, stage);','_ = gate;'),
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
