bash server/install-postgres.sh >/dev/null 2>&1
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Social/'

S,V,P,C,O,F,R,B,T,Q=[G+x+'.cs' for x in ('FriendStore','FriendService','FriendPair','FriendCode','SocialPeople','PlayerFriends','FriendReplies','FriendBook','FriendTerms','FirstBattles')]
Q='server/Game.Server/Migrations/0010_friends.sql'
M=[
('locks only me',V,'Guid[] both = before is { } one && one != me ? [me, one] : [me];\n        await store.LockAsync(change, both);','Guid[] both = before is { } one && one != me ? [me, one] : [me];\n        await store.LockAsync(change, me);'),
('no order of locks',S,'WHERE player_id = ANY(@players) ORDER BY player_id FOR NO KEY','WHERE player_id = ANY(@players) ORDER BY player_id <> @me FOR NO KEY'),
('not found again',V,'await find(now) == before ? before : null','before'),
('closed says already friends',P,'rows.FriendsOf(player).Where(friend => people.Open(player, friend))','rows.FriendsOf(player).Where(friend => true || people.Open(player, friend))'),
('closed can be asked',V,'pair.IsOpen, now)','other != null, now)'),
('closed request shown',V,'!ask.Hidden && known.Open(me, ask.From)','!ask.Hidden'),
('hidden request shown',V,'ask.To == me && !ask.Hidden && known','ask.To == me && known'),
('closed friend shown',V,'rows.Friends.Where(row => known.Open(me, row.Other(me)))','rows.Friends.Where(row => row.Low != row.High)'),
('closed entry not gone',V,'if (!pair.IsOpen && (','if (false && ('),
('closed cannot be unblocked',V,'(alwaysShown == null || await alwaysShown(now) != other)','other != Guid.Empty'),
('nobody code told',V,'if (other == null && code == null)','if (other == null)'),
('own code asked twice',V,'if (code != null && rows.Asks.Any','if (code == "" && rows.Asks.Any'),
('tag by code',R,'Tag = code == null ? Tag(to!.Value) : 0','Tag = to is { } t ? Tag(t) : 0'),
('seen code ignored',V,'!= request.SeenCode','== ""'),
('no room made for me',P,'await MakeRoomAsync(change, me, terms','await MakeRoomAsync(change, player, terms'),
('no room made for other',P,'await MakeRoomAsync(change, player, terms','await MakeRoomAsync(change, me, terms'),
('old friendship stays',P,'else await FriendStore.DropFriendAsync(change, me, player);','else if (Me.Friends.Contains(Other.Player)) await FriendStore.DropFriendAsync(change, me, player);'),
('no expiry',S,'AND asked_at > @oldest','AND asked_at > @oldest - interval \'9 days\''),
('old asks stay',V,'await store.DropOldAsksAsync(change, now);',''),
('online always',O,'seen.AddMinutes(terms.OnlineMinutes) > now','seen.AddMinutes(terms.OnlineMinutes) > now.AddYears(-1)'),
('stage not asked',O,'gates.Friends(people[one].Gate, people[other].Gate) == null','one != other'),
('access not asked',O,'terms.Access.AskWith(Feature.Friends, people[one].Who, people[other].Who, now).Allows(Feature.Friends) && ',''),
]

for name,f,a,b in M:
    s=open(f).read()
    if s.count(a)!=1: print('BAD PATCH',name,s.count(a)); continue
    open(f,'w').write(s.replace(a,b))
    try:
        r=subprocess.run('dotnet build server/Game.Server.Tests -v q -nologo -p:TreatWarningsAsErrors=false -p:EnforceCodeStyleInBuild=false 2>&1 | grep -E "error" | sort -u | head -3',shell=True,capture_output=True,text=True).stdout
        if r: print('NO BUILD',name,r[:300]); continue
        o=subprocess.run('dotnet test server/Game.Server.Tests --no-build --nologo --filter "FullyQualifiedName~Tests.Social.F"',shell=True,capture_output=True,text=True).stdout
        fails=sorted({l.split('Social.')[1].split(' [')[0][:70] for l in o.splitlines() if l.startswith('  Failed ') and 'Social.' in l})
        print('RED  ' if fails else 'GREEN',name,'->',', '.join(fails)[:300],flush=True)
    finally: open(f,'w').write(s)
PYEOF
python3 -I /tmp/mut.py
