bash server/install-postgres.sh >/dev/null 2>&1
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Growth/'
S,B,U=G+'GrowthService.cs',G+'GrowthBook.cs',G+'UnitGrowth.cs'
M=[
('no seen check',S,'if (request.Seen != book.Mark(book.Owned(unit))) throw','if (request.Seen == "never") throw'),
('duplicate stays',S,'if (done.Used is { } used) await','if (done.Used is { Id: 0 } used) await'),
('not saved',S,'if (done.After != unit.State) await','if (done.After == unit.State) await'),
('only first cost',S,'[.. done.Costs.Select(cost => new Amount','[.. done.Costs.Take(1).Select(cost => new Amount'),
('gives dropped',S,'[.. done.Gives.Select(give','[.. done.Gives.Take(0).Select(give'),
('old unit in reply',S,'book.Show(unit with { State = done.After }','book.Show(unit'),
('missing not said',S,'throw Refused(CodeOf(answer.Refused!.Value), Counts(answer.Missing))','throw Refused(CodeOf(answer.Refused!.Value), [])'),
('codes swapped',S,'GrowthRefusal.Locked => BoxErrorCodes.UnitLocked','GrowthRefusal.Locked => BoxErrorCodes.UnitEquipped'),
('codes swapped 2',S,'GrowthRefusal.OnlyBattles => GrowthErrorCodes.OnlyBattles','GrowthRefusal.OnlyBattles => GrowthErrorCodes.LevelCap'),
('tokens for break',S,'(BreakWith.Duplicate, { } other) => Rules.LimitBreak','(BreakWith.Duplicate, { } other) => Rules.TradeDuplicate'),
('read committed',S,'IsolationLevel.RepeatableRead','IsolationLevel.ReadCommitted'),
('fuse adds only',B,'terms.Luck.Fuse)','(a, b, _, _) => a + b)'),
('before is after',S,'GrowthBook.Show(done.StatsBefore)','GrowthBook.Show(done.StatsAfter)'),
('huge count cut',S,'line.Count is > 0 and <= int.MaxValue ? (int)line.Count : 0','line.Count > 0 ? (int)Math.Min(int.MaxValue, line.Count) : 0'),
('held not read anew',S,'await box.HeldAsync(change)),\n                StatsBefore','held),\n                StatsBefore'),
('max luck not farmed',B,'unit.Kind.Farmed)','false)'),
('way ignored',S,'Rules.Awaken(unit, held, request.Way)','Rules.Awaken(unit, held, 0)'),
('kept and lost swapped',S,'KeptLuck = done.Used.KeptLuck, LostLuck = done.Used.LostLuck','KeptLuck = done.Used.LostLuck, LostLuck = done.Used.KeptLuck'),
('mark without content',B,'unit.Id, unit.Kind, unit.State }','unit.Id, unit.State }'),
('mark without luck rules',B,'new { terms.Rules, terms.Luck }','new { terms.Rules }'),
('free crystals only',S,'held.GetValueOrDefault(WalletItems.CrystalsPaid) + ',''),
('stone with duplicate',S,'(BreakWith.Stone, null)','(BreakWith.Stone, _)'),
('duplicate first',S,'            // Before the duplicate','            if (duplicate != 0) await box.UnitsAsync(change, [duplicate]);\n            // Before the duplicate'),
('stars always 5',U,'Math.Min((int)tier + 3, 5)','5'),
('nobody elses',S,'Rows.Units + " AND id = @id"','Rows.Units.Replace("WHERE player_id = @me", "WHERE true") + " AND id = @id"'),
('lines unlimited',S,'{ Length: <= LevelUpRequest.MostLines }','{ }'),
('lost xp',S,'LostXp = done.LostXp','LostXp = 0'),
('used all costs',S,'Used = Counts(done.Costs)','Used = Counts(done.Gives)'),
('xp to cap',B,'Rules.XpTo(state, Rules.ItemLevelCapOf(state.Tier))','Rules.XpTo(state, cap)'),
('refusal shows no unit',S,'Missing = missing, Now = book.Show(unit, held)','Missing = missing'),
]
part=int(sys.argv[1]); n=int(sys.argv[2])
for name,f,a,b in M[part::n]:
    s=open(f).read()
    if s.count(a)!=1: print('BAD PATCH',name,s.count(a)); continue
    open(f,'w').write(s.replace(a,b))
    try:
        r=subprocess.run('dotnet build server/Game.Server.Tests -v q -nologo -p:TreatWarningsAsErrors=false -p:EnforceCodeStyleInBuild=false 2>&1 | grep -E "error" | sort -u | head -3',shell=True,capture_output=True,text=True).stdout
        if r: print('NO BUILD',name,r[:300]); continue
        o=subprocess.run('dotnet test server/Game.Server.Tests --no-build --nologo --filter "FullyQualifiedName~Tests.Growth.GrowthTests"',shell=True,capture_output=True,text=True).stdout
        fails=sorted({l.split('GrowthTests.')[1].split(' [')[0][:60] for l in o.splitlines() if l.startswith('  Failed ') and 'GrowthTests.' in l})
        print('RED  ' if fails else 'GREEN',name,'->',', '.join(fails)[:400],flush=True)
    finally: open(f,'w').write(s)
PYEOF
python3 -I /tmp/mut.py 0 3
