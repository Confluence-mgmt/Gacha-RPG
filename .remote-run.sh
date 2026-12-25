#!/bin/bash
bash server/install-postgres.sh >/dev/null 2>&1
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Social/'
Q='server/Game.Server/Migrations/0018_guilds.sql'
N,S,V,P,H,K,M,F,T,R=[G+x+'.cs' for x in ('GuildNow','GuildStore','GuildService','PlayerGuild','GuildHall','GuildKeeper','GuildMail','NameFilter','GuildTerms','GuildReplies')]
O=G+'SocialPeople.cs'
A=[
('no guild lock',S,'closed_at IS NULL FOR NO KEY UPDATE','closed_at IS NULL'),
('no wait limit for a guild',V,'using (places.Take(id)) there','there'),
('mark not looked at in join',V,'if (guild.Row.Mark != request.Mark) throw Refused(SocialErrorCodes.GuildChanged);\n        Do(','Do('),
('mark not looked at in edit',V,'if (guild.Row.Mark != request.Mark) throw Refused(SocialErrorCodes.GuildChanged);\n        var same','var same'),
('mark not looked at in report',V,'if (guild.Row.Mark != request.Mark) throw Refused(SocialErrorCodes.GuildChanged);\n        if (!await','if (!await'),
('leave without what was seen',V,'if ((request.SeenRole, request.Closes) != ','if (false && (request.SeenRole, request.Closes) != '),
('gate gone',V,'if (known.GuildClosed(me) is { } closed) throw Refused(closed);',''),
('gate of the item gone',V,'if (terms.Unknown(config).Any()) throw Refused(SocialErrorCodes.GuildsClosed);',''),
('closed ones stay',N,'if (!people.GuildsAreOff)','if (false)'),
('switch off empties guilds',N,'if (!people.GuildsAreOff)','if (true)'),
('closed ones must wait',N,'now), wait: false)','now))'),
('late win lost',N,'if (answer.Refused == GuildRefusal.WeekOver) answer = hall.Win(Guild, numbers.Of(win.Player), at = now);',''),
('win for the wrong week',N,'var at = clock.At(win.At);','var at = now;'),
('wins not marked',N,'if (row.Wins.Count > 0) await GuildStore.CountedAsync','if (row.Wins.Count > 999) await GuildStore.CountedAsync'),
('old invite kept',N,' && saved.At == invite.At)',')'),
('old request kept',N,'saved.Player == player && saved.At == request.At)','saved.Player == player)'),
('two raids told',S,'fight_id = @fight AND won_at IS NULL','fight_id = @fight'),
('wins deleted while waiting',S,'(w.won_at IS NULL OR w.counted_at IS NOT NULL OR g.closed_at IS NOT NULL)','true'),
('closed guild for ever',S,'counted_at IS NULL AND closed_at IS NULL AND guild_id > @after','counted_at IS NULL AND guild_id > @after'),
('mailed twice',S,'step = @step AND mailed_at IS NULL RETURNING','step = @step RETURNING'),
('block after invitation',S,' AND NOT EXISTS (SELECT FROM friend_blocks b WHERE b.player_id = i.player_id AND b.other_id = i.by_id)',''),
('invite blocked shows',V,'step.People.GuildClosed(other) == null, blocked, step.Now)','step.People.GuildClosed(other) == null, false, step.Now)'),
('code gives a tag',R,'Tag = code == null ? ','Tag = player != null ? '),
('request of closed shows',V,'player.Guild == null && known.GuildClosed(player.Player) == null && ','player.Guild == null && '),
('request of a leaver shows',V,' && !(player.LeftAt?.AddHours(terms.Guild.LeaveWaitHours) > now.Now)',''),
]
B=[
('typed code of nobody forgotten',V,'if (code != null && guild.Row.Invites.Any(','if (code == null && guild.Row.Invites.Any('),
('member can be invited',V,'if (step.Other is { } here && guild.Find(here) != null) throw','if (step.Other is { } here && here == Guid.Empty) throw'),
('friend closed can be invited',V,').Open(me, friend) ? friend : null',') != null ? friend : null'),
('plain member sees requests',V,'var asking = !officer ? []','var asking = false ? []'),
('plain member sees invitations',V,'Invited = !officer ? []','Invited = false ? []'),
('edit wait',V,'if (!same && guild.Row.EditFrom > step.Now.Now)','if (false)'),
('name taken',S,'!= guild) return false;','== Guid.Empty) return false;'),
('old name kept',S,'WHERE guild_id = @guild AND key <> @key','WHERE guild_id = @guild AND key = @key AND false'),
('closed guild keeps its name',S,'new[] { "guild_names", "guild_invites"','new[] { "guild_invites"'),
('last login does not count',S,"(SELECT max(l.session_expires_at) FROM logins l WHERE l.player_id = m.player_id) - make_interval(hours => @hours)","m.joined_at - make_interval(hours => @hours)"),
('search without a limit',S,"ORDER BY key LIMIT @most","ORDER BY key LIMIT 1000 + @most"),
('search shows closed to join',S,'(SELECT id FROM guilds g WHERE open AND closed_at IS NULL AND id >= @from','(SELECT id FROM guilds g WHERE closed_at IS NULL AND id >= @from'),
('new entry when back',S,'coalesce(m.entry_id, excluded.entry_id)','coalesce(m.entry_id, m.player_id)'),
('account leaves stays',P,'if (guild.Find(me) != null) guild.Apply(','if (guild.Find(me) == null) guild.Apply('),
('account leaves keeps letters',P,'        await GuildStore.HideLettersAsync(command, me, cancel);\n',''),
('room of a closed one',P,'.GuildClosed(player) == null ? await','.GuildClosed(player) != "x" ? await'),
('reset without mark',P,'if (row.Mark != seen) return false;',''),
('job stops at one error',M,'catch (Exception e) when (e is not OperationCanceledException)\n                {\n                    // Also','catch (Exception e) when (e is TimeoutException)\n                {\n                    // Also'),
('no nightly leader',K,'        guild.ReplaceLeader();\n',''),
('reports without a limit',S,'>= terms.Reports.MostPerDay) return false','>= 1000) return false'),
('same words reported twice',S,'new("mark", guild.Mark)) != null) return true;','new("mark", guild.Mark)) != null) return false;'),
('db two leaders',Q,'CREATE UNIQUE INDEX guild_members_one_leader','CREATE INDEX guild_members_one_leader'),
('db pay deleted',Q,'CREATE TRIGGER keep_pay BEFORE DELETE ON guild_pays FOR EACH ROW EXECUTE','CREATE TRIGGER keep_pay BEFORE DELETE ON guild_pays FOR EACH ROW WHEN (false) EXECUTE'),
('db pay opened again',Q,'WHEN (OLD.mailed_at IS NOT NULL OR ','WHEN ('),
('hour of the week',T,'new(rules.DayStartsAtUtcHour, rules.WeekStartsOn)','new(0, rules.WeekStartsOn)'),
('rank asked',O,'gates.Guild(people[me].Gate) switch','gates.Guild(people[me].Gate with { Rank = 999 }) switch'),
]
L=[m for m in A if m[0] in ('old request kept','closed guild for ever','invite blocked shows')]+[
('place by player for a code',V,'places.TakeForCode(code))','places.Take(before ?? Guid.NewGuid()))'),
('not one moment',V,'IsolationLevel.RepeatableRead','IsolationLevel.ReadCommitted'),
('no code lock when nobody',V,'if (code != null) await FriendStore.LockCode','if (code != null && before != null) await FriendStore.LockCode'),
]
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
