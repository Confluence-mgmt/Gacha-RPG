bash server/install-postgres.sh >/dev/null 2>&1 || true
cat > /tmp/m.py <<'PY'
import subprocess,re
B='server/Game.Server/Battles/'; C='server/Game.Server/Configs/'; M='server/Game.Server/Migrations/0009_battles.sql'
muts=[
('no early check',B+'BattleChecker.cs','if (request.Ticks > terms.MostTicksAfter(battle.Age))','if (request.Ticks > terms.MostTicksAfter(battle.Age) + 1_000_000)'),
('known id not looked up',B+'BattleService.cs','&& !await store.IsKnownAsync(PlayerId, request.RequestId, Cancel)',''),
('no joining',B+'ChecksUnderWay.cs','if (other.Finish == finish && !other.Verdict.IsFaulted)','if (other.Finish == finish + "x")'),
('replay ends with the call',B+'BattleChecker.cs','() => ReplayAsync(player, battle, config, terms, request), cancel)','() => ReplayAsync(player, battle, config, terms, request).WaitAsync(cancel), cancel)'),
('replays not limited',B+'BattleStore.cs','AND replays < @most','AND @most > 0'),
('replays not counted',B+'BattleStore.cs','SET replays = replays + 1','SET replays = replays'),
('time before the lock',B+'BattleStore.cs','FROM clock_timestamp() AS begun','FROM now() AS begun'),
('delete unguarded',M,"IF EXISTS (SELECT FROM gone WHERE ended_at IS NULL","IF false AND EXISTS (SELECT FROM gone WHERE ended_at IS NULL"),
('refunds without end',B+'BattleService.cs','open.CheckedRefunds < BattleTerms','open.CheckedRefunds - 999 < BattleTerms'),
('give up after replay free',B+'BattleService.cs','=> open.Replays > 0 || end is','=> end is'),
('old payment asked for',B+'BattleService.cs','open.Age < TimeSpan.FromDays(','open.Age < 99 * TimeSpan.FromDays('),
('items not in the fight',B+'Fighters.cs','Equipment = unit.Items','Equipment = []'),
('items worth dropped',B+'Fighters.cs','abilities[item.Worn.Slot] = new()','_ = new BattleItem()'),
('tier forgotten',B+'Fighters.cs','Tier = (int)unit.State.Tier,',''),
('any condition',B+'Fighters.cs','== rule.Condition)','== rule.Condition || true)'),
('loss keeps seed',B+'BattleStore.cs',"NOT IN ('won', 'lost', 'cannot_check')","NOT IN ('won', 'cannot_check')"),
('fault keeps seed',B+'BattleStore.cs',"NOT IN ('won', 'lost', 'cannot_check')","NOT IN ('won', 'lost')"),
('burned replays free seed',B+'BattleStore.cs',"NOT IN ('won', 'lost', 'cannot_check')","NOT IN ('won', 'lost', 'cannot_check', 'too_many_replays')"),
('seed of any config',B+'BattleStore.cs','AND config_hash = @config AND seed_since','AND @config IS NOT NULL AND seed_since'),
('seed for ever',B+'BattleStore.cs',"seed_since > clock_timestamp() - interval '1 day'","seed_since > clock_timestamp() - interval '9 days'"),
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
