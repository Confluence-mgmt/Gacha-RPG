#!/bin/bash
bash server/install-postgres.sh >/dev/null 2>&1
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Social/'
Q='server/Game.Server/Migrations/0018_guilds.sql'
N,S,V,P,H,K,M,F,T,R=[G+x+'.cs' for x in ('GuildNow','GuildStore','GuildService','PlayerGuild','GuildHall','GuildKeeper','GuildMail','NameFilter','GuildTerms','GuildReplies')]
O=G+'SocialPeople.cs'
X=G+'GuildsLeave.cs'; Y=G+'PlayerFriends.cs'; Z=G+'SocialFeature.cs'
L=[
('warning says nothing',X,'soFar.LeadsGuild || await guild.LeadsAsync(command, (Guid)asks.Parameters["me"].Value!, cancel)','soFar.LeadsGuild'),
('everybody is warned',X,'soFar.LeadsGuild || await guild.LeadsAsync(command, (Guid)asks.Parameters["me"].Value!, cancel)','true'),
('no locks before it goes',X,'=> GuildStore.LockAllOfAsync(command, cancel);','=> Task.CompletedTask;'),
('no lock of the player',S,'        await RunAsync(command, "SELECT 1 FROM friend_books WHERE player_id = @me FOR UPDATE", cancel);\n',''),
('stays in the guild',Y,'        await guild.LeaveAsync(change);\n',''),
('words of a closed guild stay',S,"closed_at = @now, name = '-', about = ''","closed_at = @now"),
('decline in the export',X,'Hide("hidden", "What the guild','Show("hidden", "What the guild'),
('unseen invitation in the export',X,'Hide("dead", "A mark','Show("dead", "A mark'),
('invitation is of the invited',X,'["by_id"],\n            Hide("id", Number),\n            Show("guild_id", Guild),\n            Hide("code"','["to_id"],\n            Hide("id", Number),\n            Show("guild_id", Guild),\n            Hide("code"'),
('typed code in the export',X,'Hide("code"','Show("code"'),
('reported words in the export',X,'Hide("name", ','Show("name", '),
('invitations to a gone one stay',X,'with { AlsoRemovedBy = ["to_id"] }','with { AlsoRemovedBy = [] }'),
('a column forgotten',X,'            Show("due_at", "When the guild reached the step."),\n',''),
('a table forgotten',X,'        PlayerTable.NotAboutPlayers("guild_names", "The names in use. They go with the guild.", "guild_id"),\n',''),
('a call that says nothing',V,'    [Asks(Feature.Guild)]\n    public async UnaryResult<GuildDoneReply> TakeBack','    public async UnaryResult<GuildDoneReply> TakeBack'),
('pays kept for ever',Q,'CREATE TRIGGER keep_pay BEFORE DELETE ON guild_pays FOR EACH ROW EXECUTE FUNCTION keep_friend_reward();','CREATE TRIGGER keep_pay BEFORE DELETE ON guild_pays FOR EACH ROW EXECUTE FUNCTION refuse_change();'),
]
L=[(n,f,a.replace('["by_id"],','["by_id"],'),b) for n,f,a,b in L]
for name,f,a,b in L:
    s=open(f).read()
    if s.count(a)!=1: print('BAD PATCH',name,s.count(a),flush=True); continue
    open(f,'w').write(s.replace(a,b))
    try:
        r=subprocess.run('dotnet build server/Game.Server.Tests -v q -nologo -p:TreatWarningsAsErrors=false -p:EnforceCodeStyleInBuild=false 2>&1 | grep -E "error" | sort -u | head -3',shell=True,capture_output=True,text=True).stdout
        if r: print('NO BUILD',name,r[:300],flush=True); continue
        r=subprocess.run('timeout 240 dotnet test server/Game.Server.Tests --no-build --filter "FullyQualifiedName~GuildLeaveTests|FullyQualifiedName~GuildTests.ADeletion|FullyQualifiedName~GuildTests.Deletions|FullyQualifiedName~EveryTable|FullyQualifiedName~AllAndOnlyMine|FullyQualifiedName~EveryCallAsks" 2>&1 | grep -E "^ *Failed |Passed!"',shell=True,capture_output=True,text=True).stdout
        fails=[l.split('Tests.',2)[-1].split(' [')[0] for l in r.splitlines() if 'Failed ' in l]
        print('GREEN!!' if 'Passed!' in r else 'red' if fails else 'TIMEOUT/none',name,fails[:3],flush=True)
    finally:
        open(f,'w').write(s)
PYEOF
python3 /tmp/mut.py
