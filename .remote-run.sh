#!/bin/bash
cat > /tmp/m.py <<"EOPY"
import subprocess,re,sys
R='@@/server/Game.Server/'
D='Drops/'
M=[
('gone main used up',D+'StageLooter.cs','|| halved || mainIsGone','|| halved'),
('gone main told',D+'StageLooter.cs','givenOwn.Concat(givenLuck).Any(rules.IsMain)','own.Concat(shared.Rewards).Any(rules.IsMain)'),
('gone still given',D+'StageLooter.cs','stays?[slot] != false && IsThere(reward)','stays?[slot] != false'),
('halved moves',D+'StageLooter.cs','!rules.HasMain || halved ||','!rules.HasMain ||'),
('halved rolls sure',D+'StageLooter.cs','halved ? 0 : before.WithoutMain).Normal','before.WithoutMain).Normal'),
('luck slots not halved',D+'StageLooter.cs','Given(shared.Rewards, kept?[own.Count..])','Given(shared.Rewards, null)'),
('halved all',D+'StageLooter.cs','Single(seat => seat.Player == change.PlayerId).Halved','First().Halved'),
('halve chance',D+'StageLooter.cs','terms.HalvedKeepsBp)','5_000)'),
('halved not said',D+'StageLooter.cs','Halved = halved,',''),
('host is first',D+'StageLooter.cs','FindIndex(seat => seat.Player == won.Payer)','FindIndex(seat => true)'),
('payer unchecked',D+'StageLooter.cs','if (won.Seats.All(seat => seat.Player != won.Payer))','if (won.Seats.Count == 0)'),
('start luck live',D+'StageLooter.cs','() => terms.Luck.Start','() => book.TermsOf(live).Luck.Start'),
('story stage',D+'DropStore.cs','WHERE id = @fight AND stage = @stage AND','WHERE id = @fight AND'),
('story version',D+'DropStore.cs','AND config_version = @version AND','AND'),
('story payer',D+'DropStore.cs','AND payer = @payer AND','AND'),
('story players',D+'DropStore.cs','AND players = @players AND','AND'),
('story luck',D+'DropStore.cs','AND luck = @luck',''),
('kind',D+'DropBook.cs','(main.Kind, main.Id) == (entry.Reward.Kind, entry.Reward.Id)','main.Id == entry.Reward.Id'),
('no answer starts',D+'DropBook.cs','stage.Drops.Count > 0 && release.OutFrom','stage.Drops.Count > 99 && release.OutFrom'),
('bare event refused',D+'DropBook.cs','stage.Drops.Count > 0 && release.OutFrom','release.OutFrom'),
('page null out',D+'DropService.cs','!(clock.GetUtcNow() >= release.OutFrom(config, stage))','clock.GetUtcNow() < release.OutFrom(config, stage)'),
('events always out',D+'DropTerms.cs','? null : DateTimeOffset.MinValue','? DateTimeOffset.MinValue : DateTimeOffset.MinValue'),
('double step',D+'LuckRules.cs','!= value.Count ?','< 0 ?'),
('page start luck',D+'DropReplies.cs','shown.Slots.StartHighest','shown.Slots.StartLowest'),
('page version',D+'DropReplies.cs','            ConfigVersion = config.Version,\n',''),
('page halved',D+'DropReplies.cs','DropTable.Percent(terms.HalvedKeepsBp)','"50.00"'),
('page count',D+'DropReplies.cs','ClearsWithoutMain = counter.WithoutMain','ClearsWithoutMain = rules.HasMain ? counter.WithoutMain : 0'),
('kept history',D+'DropStore.cs','(object?)kept ?? DBNull.Value','DBNull.Value'),
('halved spec',D+'DropTerms.cs','HalvedKeepsBp = 5_000','HalvedKeepsBp = 5_001'),
]
import itertools
sql=open(R+'Migrations/0017_drops.sql').read()
S='Migrations/0017_drops.sql'
for a in re.findall(r'ALTER TABLE \w+ ENABLE ALWAYS TRIGGER \w+;',sql): M.append((a,S,a,''))
for a in re.findall(r' CHECK \((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)',sql):
    n=sql.count(a)
    k=a.strip()
    if n==1: M.append((k,S,a,' CHECK (true)'))
    else: print('several',n,k)
M+=[('unique number',S,'UNIQUE (player_id, stage, number) ','CHECK (true) '),('pk clears',S,'PRIMARY KEY (player_id, fight_id), ','UNIQUE (player_id, fight_id, number),'),
('fit stage',S,'AND stage = NEW.stage ',''),('fit player',S,' AND NEW.player_id = ANY (players)',''),('counter jump',S,'OLD.clears + 1','NEW.clears'),('counter move stage',S,'(NEW.player_id, NEW.stage, NEW.clears)','(NEW.player_id, OLD.stage, NEW.clears)'),('counter move player',S,'(NEW.player_id, NEW.stage, NEW.clears)','(OLD.player_id, NEW.stage, NEW.clears)')]
sel=sys.argv[1:]
for i,(n,f,a,b) in enumerate(M):
    if sel and str(i) not in sel: continue
    p=R+f; s=open(p).read(); assert s.count(a)>=1,(n,s.count(a))
    open(p,'w').write(s.replace(a,b,1))
    try:
        o=subprocess.run(['bash','-c','cd @@; export PATH=$PATH:/root/.dotnet TURN_SECONDS=900; dotnet test server/Game.Server.Tests --filter "FullyQualifiedName~Tests.Drops"'],capture_output=True,text=True); o=o.stdout+o.stderr; open('/tmp/last.log','w').write(o)
    finally: open(p,'w').write(s)
    fails=sorted(set(re.findall(r'(\w+)(?:\([^\n]*\))? \[FAIL\]',o))); err=re.findall(r'error CS[^\n]*',o)[:1]
    print(i,n,'->',fails or err or 'SURVIVED',flush=True)
EOPY
sed -i "s#@@#$PWD#g" /tmp/m.py; export PATH=$PATH:$HOME/.dotnet; bash scripts/setup.sh 2>&1 | tail -3; dotnet test server/Game.Server.Tests --filter FullyQualifiedName~Tests.Drops 2>&1 | tail -3; python3 -I /tmp/m.py 6 $(seq 12 90)
