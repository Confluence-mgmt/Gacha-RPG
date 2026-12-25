bash server/install-postgres.sh >/dev/null 2>&1
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Social/'

G2='server/Game.Server/Migrations/0010_friends.sql'
S,V,P,C,O,F,R,B,T=[G+x+'.cs' for x in ('FriendStore','FriendService','FriendPair','FriendCode','SocialPeople','PlayerFriends','FriendReplies','FriendBook','FriendTerms')]
M=[
('receiver block kills',B,'(request.From, request.To) == (other.Player, me.Player) ? request with { Hidden = true } : request','(request.From, request.To) == (other.Player, me.Player) ? request with { Hidden = true, Dead = true } : request'),
('sender block is a yes',B,'(me.Player, other.Player) ? request with { Hidden = true, Dead = true }','(me.Player, other.Player) ? request with { Hidden = true }'),
('dead one stays',B,'if (!blocked) (me, other)','if (blocked && !blocked) (me, other)'),
('both lists in rules',B,'.Except(asked)]','.Except([])]'),
('both lists in service',S,' && !SentBy(player).Any(sent => sent.To == ask.From)',''),
('taken back is seen, rules',B,'.Where(request => !request.Taken)',''),
('taken back is seen, service',S,'ask.From == player && !ask.Taken','ask.From == player'),
('taken back can be a yes',S,'hidden = true, dead = true, taken = true WHERE','hidden = true, dead = false, taken = false WHERE'),
('taken back of others',S,'SentBy(me)','SentBy(me)') if False else ('take back drops the row',V,'await FriendStore.TakeBackAsync(change, sent.Id)','await FriendStore.DropAskAsync(change, sent.Id)'),
('own typed code first',V,' && (seen.Other == null || ask.To != seen.Other))',')'),
('no limit of waiting',G+'FriendPlaces.cs','PermitLimit = ForEachPlayer','PermitLimit = 1000'),
('no look before the lock',V,'first?.Invoke(await ReadAsync(start, before));',''),
('fewer statements for nobody',P,'var player = other ?? Guid.Empty;','if (other is not { } player) return made;'),
('leaving keeps requests of the player',S,'dead = dead OR from_id = @me, taken = taken OR from_id = @me','dead = dead, taken = taken'),
('leaving keeps requests to the player',S,'@me IN (from_id, to_id) AND asked_at','from_id = @me AND asked_at'),
('leaving keeps friends',S,'WHERE @me IN (low, high) ORDER BY id FOR UPDATE)','WHERE false)'),
('leaving keeps the code',F,'        await store.NewCodeAsync(change);\n',''),
('no place for a friend',P,'await FriendStore.DropFriendsAsync(change, [.. Hidden(me','if (me == default) await FriendStore.DropFriendsAsync(change, [.. Hidden(me'),
('db paid delete',G2,'WHEN (OLD.paid) EXECUTE','WHEN (false) EXECUTE'),
('db paid update',G2,'WHEN (OLD.paid AND (NEW.player_id, NEW.other_id, NEW.paid) IS DISTINCT FROM (OLD.player_id, OLD.other_id, true))','WHEN (false)'),
('db total',G2,'OR NEW.total < OLD.total',''),
('db alive',G2,'IF EXISTS (SELECT FROM logins WHERE player_id = OLD.player_id)','IF true'),
('db block side',G2,'IN ((one, other), (other, one)))','IN ((other, other)))'),
('db friend side',G2,'low = least(one, other)','low = one AND false'),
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
