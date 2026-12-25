bash server/install-postgres.sh >/dev/null 2>&1 || true
cat > /tmp/m.py <<'PY'
import subprocess,re
B='server/Game.Server/Battles/'; C='server/Game.Server/Configs/'; M='server/Game.Server/Migrations/0009_battles.sql'
muts=[
('believes the phone',B+'BattleChecker.cs','if (replayed.Outcome != BattleOutcome.Running && (won, replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Won, request.Ticks, request.EndHash, request.Taps.Length))','won = request.Won;\n        if (true)'),
('no hash compare',B+'BattleChecker.cs','(won, replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Won, request.Ticks, request.EndHash, request.Taps.Length)','won == request.Won'),
('live config for replay',B+'BattleChecker.cs','await configs.GetAsync(battle.Config, cancel)','await configs.GetAsync(new Game.Server.Configs.ContentHash(System.Security.Cryptography.SHA256.HashData([])), cancel)'),
('no window',B+'BattleService.cs','if (battle.Left == TimeSpan.Zero) throw','if (battle.Left < TimeSpan.Zero) throw'),
('no refund when late',B+'BattleService.cs','await EndWithoutResultAsync(change, request, open.Token, Ends.TooLate);','await store.EndAsync(change, request, open.Token, Ends.TooLate);'),
('loss refunds',B+'BattleService.cs','if (!won) return new() { Result = BattleResult.Lost };','if (!won) return new() { Result = BattleResult.Lost, CostBack = await cost.GiveBackAsync(change, battle.Token) };'),
('second end allowed',B+'BattleStore.cs','if (await update.ExecuteNonQueryAsync(change.Cancel) == 1) return;','await update.ExecuteNonQueryAsync(change.Cancel); return;'),
('new seed always',B+'BattleService.cs','await store.UnusedSeedAsync(change, stage.Id) ??','(ulong?)null ??'),
('no trailer',B+'BattleService.cs','Context.CallContext.ResponseTrailers.Add(BattleTrailers.OpenBattle, open.Token.ToString());',''),
('open battle not looked for',B+'BattleService.cs','if (open.Left > TimeSpan.Zero)','if (open.Left > TimeSpan.FromDays(9))'),
('rival config accepted',B+'BattleService.cs','if (request.ConfigHash != server.LiveHash.ToString())','if (request.ConfigHash is null)'),
('no order check',B+'Replay.cs','tap.Tick < last ||',''),
('no tick bound',B+'Replay.cs','tap.Tick > ticks ||',''),
('no unit bound',B+'Replay.cs','|| tap.UnitSlot >= units',''),
('continue allowed',B+'Replay.cs','> InputAction.SetAutoArts','> InputAction.Continue'),
('items not added',B+'Fighters.cs','(hp + adds.Hp, atk + adds.Atk, def + adds.Def)','(hp + adds.Hp, atk, def + adds.Def)'),
('items of all',B+'Fighters.cs','worn.Where(item => item.Worn?.Unit == unit.Id)','worn.Where(item => item.Worn is not null)'),
('xp to those gone',B+'BattleRewards.cs','units.Add((unit with { State = after }).ToInfo());','units.Add(unit.ToInfo());'),
('unknown gift stops all',B+'BattleRewards.cs','gifts.Remove(gift);',''),
('newest version answered',C+'ServerConfig.cs','Number = newest;','Number = newest + 1;'),
('content only with new version',C+'ServerConfig.cs',"VALUES (@hash, @content) ON CONFLICT DO NOTHING","SELECT @hash, @content WHERE NOT EXISTS (SELECT FROM config_versions) ON CONFLICT DO NOTHING"),
('hash not checked',C+'ConfigArchive.cs','if (new ContentHash(SHA256.HashData(content)) != hash)','if (content.Length == 0)'),
('newer one is gone',C+'ConfigArchive.cs','throw isNewer ?','throw false ?'),
('no place limit',B+'ReplayRoom.cs','_places = new(AtOnce(_settings.ReplaysAtOnce,','_places = new(AtOnce(_settings.ReplaysAtOnce + 3,'),
('no time limit',B+'ReplayRoom.cs','stop.CancelAfter(TimeSpan.FromSeconds(_settings.ReplaySeconds));','stop.CancelAfter(TimeSpan.FromSeconds(_settings.ReplaySeconds * 20));'),
('on the pool',B+'ReplayRoom.cs','TaskCreationOptions.LongRunning','TaskCreationOptions.None'),
('seed not guarded',M,'NEW.seed, ','OLD.seed, '),
('no unique open',M,'CREATE UNIQUE INDEX battles_one_open','CREATE INDEX battles_one_open'),
('logs without end',B+'BattleStore.cs','LogsKeptADay = 5','LogsKeptADay = 50'),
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
