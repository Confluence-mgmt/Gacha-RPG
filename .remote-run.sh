bash server/install-postgres.sh >/dev/null 2>&1
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Growth/'
S,B,U=G+'GrowthService.cs',G+'GrowthBook.cs',G+'UnitGrowth.cs'
T=G+'GrowthTerms.cs'
MARK='request.Seen != Mark(unit, other)'
M=[
('no seen check',S,MARK,'request.Seen == "never"'),
('duplicate stays',S,'if (done.Used is { } used) await','if (done.Used is { Id: 0 } used) await'),
('not saved',S,'if (done.After != unit.State) await','if (done.After == unit.State) await'),
('only first cost',S,'box.ExchangeAsync(change, request, call, Amounts(done.Costs)','box.ExchangeAsync(change, request, call, Amounts(done.Costs.Take(1))'),
('gives dropped',S,'[.. done.Gives.Select(give','[.. done.Gives.Take(0).Select(give'),
('old unit in reply',S,'book.Show(unit with { State = done.After }, held)','book.Show(unit, held)'),
('missing not said',S,'throw Refused(CodeOf(answer.Refused!.Value), Counts(answer.Missing))','throw Refused(CodeOf(answer.Refused!.Value), [])'),
('codes swapped',S,'GrowthRefusal.Locked => BoxErrorCodes.UnitLocked','GrowthRefusal.Locked => BoxErrorCodes.UnitEquipped'),
('codes swapped 2',S,'GrowthRefusal.OnlyBattles => GrowthErrorCodes.OnlyBattles','GrowthRefusal.OnlyBattles => GrowthErrorCodes.LevelCap'),
('tokens for break',S,'Rules.LimitBreak(unit, duplicate!)','Rules.TradeDuplicate(unit, duplicate!)'),
('read committed',S,'IsolationLevel.RepeatableRead','IsolationLevel.ReadCommitted'),
('fuse adds only',B,'terms.Luck.Fuse)','(a, b, _, _) => a + b)'),
('before is after',S,'GrowthBook.Show(done.StatsBefore)','GrowthBook.Show(done.StatsAfter)'),
('huge count cut',S,'line.Count is > 0 and <= int.MaxValue ? (int)line.Count : 0','line.Count > 0 ? (int)Math.Min(int.MaxValue, line.Count) : 0'),
('held not read anew',S,'done, await box.HeldAsync(change), received)','done, held, received)'),
('max luck not farmed',B,'unit.Kind.Farmed)','false)'),
('way ignored',S,'Rules.Awaken(unit, held, request.Way)','Rules.Awaken(unit, held, 0)'),
('kept and lost swapped',S,'KeptLuck = done.Used.KeptLuck, LostLuck = done.Used.LostLuck','KeptLuck = done.Used.LostLuck, LostLuck = done.Used.KeptLuck'),
('mark without content',B,'unit.Id, unit.Kind, unit.State }','unit.Id, unit.State }'),
('mark without luck rules',B,'new { terms.Rules, terms.Luck }','new { terms.Rules }'),
('free crystals only',S,'goods.GetValueOrDefault(WalletItems.CrystalsPaid) + goods','goods'),
('stone with duplicate',S,'{ With: BreakWith.Stone, DuplicateId: 0 }','{ With: BreakWith.Stone }'),
('gone is not found',S,'when (e.Status == StatusCode.NotFound)','when (e.Status == StatusCode.Aborted)'),
('stars always 5',U,'Math.Min((int)tier + 3, 5)','5'),
('nobody elses',S,'Rows.Units + " AND id = ANY(@ids)"','Rows.Units.Replace("WHERE player_id = @me", "WHERE true") + " AND id = ANY(@ids)"'),
('lines unlimited',S,'{ Length: <= LevelUpRequest.MostLines }','{ }'),
('lost xp',S,'LostXp = done.LostXp','LostXp = 0'),
('used all costs',S,'Used = Counts(done.Costs)','Used = Counts(done.Gives)'),
('xp to cap',B,'Rules.XpTo(state, Rules.ItemLevelCapOf(state.Tier))','Rules.XpTo(state, cap)'),
('refusal shows no unit',S,'Missing = missing, Now = book.Show(unit, held)','Missing = missing'),
('mark without duplicate (old)',S,'duplicate is null ? book.Mark(','true ? book.Mark('),
('mark on wrong order',B,'JsonSerializer.SerializeToUtf8Bytes(units.Select(','JsonSerializer.SerializeToUtf8Bytes(units.OrderBy(u => u.Id).Select('),
('steps ignored (old)',T,'config.Tables.GrowthStepTable.Count > 0','config.Tables.GrowthStepTable.Count > 99'),
('fire fragment for all',T,'giant{Name(ElementOf(unit.Element))}_fragment','giant_fire_fragment'),
('featured is farmed',T,'banner.Featured == unit.Id || ',''),
('pool is farmed',T,' || banner.Pool.Contains(unit.Id)',''),
('starter is farmed',T,'!unit.Starter && ',''),
('evolve way ignored',S,'Rules.Evolve(unit, held, request.Way)','Rules.Evolve(unit, held, 0)'),
('ascend way ignored',S,'Rules.Ascend(unit, held, request.Way)','Rules.Ascend(unit, held, 0)'),
('preview keeps goods',S,'goods[line.Item] = goods.GetValueOrDefault(line.Item) + line.Count;','_ = line;'),
('preview hides refusal',S,'Refused = answer.Refused is { } reason ? CodeOf(reason) : null','Refused = null'),
('preview hides missing',S,'            Missing = Counts(answer.Missing),',''),
('preview without lines',S,'[.. gives.Select(give => new ReceivedLine','[.. gives.Take(0).Select(give => new ReceivedLine'),
('preview shows all balances',S,'moved.Contains(line.Key)','moved.Length > 0'),
('preview gives nothing back',S,', .. WalletRules.Give(gives)]',']'),
('null request',S,'(request ?? throw RefusedException.BadRequest()).UnitId','request!.UnitId'),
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
python3 -I /tmp/mut.py 3 4
