#!/bin/bash
bash server/install-postgres.sh >/dev/null 2>&1
echo 3 > /tmp/part
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Social/'
Q='server/Game.Server/Migrations/0018_guilds.sql'
N,S,V,P,H,K,M,F,T,R=[G+x+'.cs' for x in ('GuildNow','GuildStore','GuildService','PlayerGuild','GuildHall','GuildKeeper','GuildMail','NameFilter','GuildTerms','GuildReplies')]
O=G+'SocialPeople.cs'
L=[
('rank throws out',N,'people.GuildEnds(member.Player) != null','people.GuildClosed(member.Player) != null'),
('rank closes the page',V,' && await GuildStore.GuildOfAsync(command, me, cancel) == null) throw',') throw'),
('rank not asked at all',V,'if (known.GuildClosed(me) is { } closed && await','if (false && known.GuildClosed(me) is { } closed && await'),
('rank closes the shop',P,'.GuildEnds(player) == null ? await','.GuildClosed(player) == null ? await'),
('one loop',K,'Task.WhenAll(LoopAsync(() => RunOnceAsync(false, stop), stop), LoopAsync(NightAsync, stop))','LoopAsync(async () => { await RunOnceAsync(false, stop); await NightAsync(); }, stop)'),
('night never runs',K,'LoopAsync(NightAsync, stop))','Task.CompletedTask)'),
('counting never runs',K,'LoopAsync(() => RunOnceAsync(false, stop), stop), ',''),
('mail never runs',M,'                    await RunOnceAsync(stop);\n',''),
('date of the night',K,'return today > now ?','return today >= now ?'),
('night of tomorrow',K,'today : today.AddDays(1)','today : today.AddDays(2)'),
('one guild stops all',K,'catch (Exception e) when (e is not OperationCanceledException)\n        {','catch (Exception e) when (e is TimeoutException)\n        {'),
('broken guild at every look',K,'!waits || !retries.Waits(guild)','true'),
('closed member not looked for',K,'changed = await TakeOutAsync(services, cancel)','changed = 0'),
('night locks everybody',S,"m.role = 2 AND m.guild_id > @after AND {SeenLast(\"m\", \"b\")} <= @gone AND EXISTS (","m.role = 2 AND m.guild_id > @after AND @gone = @gone AND EXISTS ("),
('night locks dead guilds',S,'AND {SeenLast("o", "c")} > @gone)','AND @gone = @gone)'),
('mail retried at once',M,'next.Where(due => !retries.Waits(due))','next'),
('used id with a trace',M,'when (e.Message == ErrorCodes.RequestIdReused)','when (e.Message == "x")'),
('search shows full ones',S,'generate_series(1, @places - 1)','generate_series(1, @places)'),
('search by counting',S,"AND members = n.members AND id >= @from","AND (SELECT count(*) FROM guild_members m WHERE m.guild_id = guilds.id) = n.members AND id >= @from"),
('members not counted in',Q,'SET members = members + 1','SET members = members + 0'),
('members not counted out',Q,'SET members = members - 1','SET members = members - 0'),
('code of a member told',V,'if (code == null) throw Check','if (code != "") throw Check'),
('asks ignored',V,'if (!asks && code != null && live','if (code != null && live'),
('old requests stay on joining',N,'        foreach (var came in Guild.Members.Where(member => RowOf(member) == null)) await GuildStore.DropRequestsOfAsync(command, Player(came), cancel);\n',''),
('old requests stay on founding',V,'        await GuildStore.DropRequestsOfAsync(change.Command, change.PlayerId, change.Cancel);\n',''),
('no forgotten when asked again',H,', Hidden: old?.Hidden == true)',')'),
('taken one still asks',H,'!request.Hidden && !request.Taken);','!request.Hidden);'),
('taken one lets in',H,'request.Player == player.Player && !request.Taken))\n            return CannotJoin','request.Player == player.Player))\n            return CannotJoin'),
('taken counts as sent',S,'r.asked_at > @oldest AND NOT r.taken)','r.asked_at > @oldest)'),
('take back of others',S,'WHERE id = @id AND player_id = @player AND asked_at > @oldest AND NOT taken','WHERE id = @id AND @player = @player AND asked_at > @oldest AND NOT taken'),
('take back an old one',S,'WHERE id = @id AND player_id = @player AND asked_at > @oldest AND NOT taken','WHERE id = @id AND player_id = @player AND @oldest = @oldest AND NOT taken'),
('raids never tidied',K,'raids = await TidyAsync(store, time, cancel)','raids = 0L'),
('tidies waiting raids',S,'"(w.won_at IS NULL OR w.counted_at IS NOT NULL OR g.closed_at IS NOT NULL)"','"(w.won_at IS NULL OR w.won_at IS NOT NULL OR g.closed_at IS NOT NULL)"'),
('longest leads',H,'.ThenByDescending(member => member.LastSeen).ThenBy(member => member.JoinedAt)','.ThenBy(member => member.JoinedAt)'),
('guild not read again',V,'there = there && await findGuild(now.Now) == target;',''),
('other not read again',V,'await findOther(now.Now) == before ? before : null','true ? before : null'),
]
import sys
k=int(open('/tmp/part').read()); L=[m for m in L if m[0].startswith('night locks')]
for name,f,a,b in L:
    s=open(f).read()
    if s.count(a)!=1: print('BAD PATCH',name,s.count(a),flush=True); continue
    open(f,'w').write(s.replace(a,b))
    try:
        r=subprocess.run('dotnet build server/Game.Server.Tests -v q -nologo -p:TreatWarningsAsErrors=false -p:EnforceCodeStyleInBuild=false 2>&1 | grep -E "error" | sort -u | head -3',shell=True,capture_output=True,text=True).stdout
        if r: print('NO BUILD',name,r[:300],flush=True); continue
        r=subprocess.run('timeout 240 dotnet test server/Game.Server.Tests --no-build --filter "FullyQualifiedName~Social.Guild|FullyQualifiedName~Social.FriendStart|FullyQualifiedName~Social.SocialTests" 2>&1 | grep -E "^ *Failed |Passed!"',shell=True,capture_output=True,text=True).stdout
        fails=[l.split('Social.')[1].split(' [')[0] for l in r.splitlines() if 'Failed ' in l and 'Social.' in l]
        print('GREEN!!' if 'Passed!' in r else 'red' if fails else 'TIMEOUT/none',name,fails[:3],flush=True)
    finally:
        open(f,'w').write(s)
PYEOF
python3 /tmp/mut.py
