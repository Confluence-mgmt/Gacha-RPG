bash server/install-postgres.sh >/dev/null 2>&1
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Social/'

S,V,P,C,O,F,R,B,T=[G+x+'.cs' for x in ('FriendStore','FriendService','FriendPair','FriendCode','SocialPeople','PlayerFriends','FriendReplies','FriendBook','FriendTerms')]
M=[
('leaving friends open',O,'AccessRefusal.AccountLeaves => SocialErrorCodes.AccountLeaves','AccessRefusal.AccountLeaves => SocialErrorCodes.TooYoung'),
('paid taken back',S,'paid = m.paid OR excluded.paid','paid = excluded.paid'),
('paid cleaned',S,'AND NOT paid AND met_at','AND met_at'),
('unpaid stays',S,'DELETE FROM friend_met WHERE player_id = @me AND NOT paid','DELETE FROM friend_met WHERE player_id = @me AND NOT paid AND false'),
('total lost',S,'SET total = excluded.total','SET total = friend_rewards.total'),
('met after its time',S,'AND player_id = @me AND met_at > @oldest";','AND player_id = @me AND @oldest < now()";'),
('met of others',S,'FROM friend_met WHERE id = @what AND player_id = @me','FROM friend_met WHERE id = @what AND @me = @me'),
('request of others',S,'FROM friend_requests WHERE id = @what AND to_id = @me AND','FROM friend_requests WHERE id = @what AND to_id <> from_id AND'),
('friend of others',S,'WHERE id = @what AND @me IN (low, high)','WHERE id = @what'),
('block of others',S,'FROM friend_blocks WHERE id = @what AND player_id = @me','FROM friend_blocks WHERE id = @what'),
('hidden accepted',S,'to_id = @me AND NOT hidden"','to_id = @me"'),
('child gets paid',F,'if (known.Closed(me) != null || others.Count == 0)','if (others.Count == 0)'),
('closed friend in a battle',F,'friends.Contains(row.Other) && known.Open(me, row.Other)','friends.Contains(row.Other)'),
('closed friend in a room',F,'.Open(one, other);','.Open(one, one);'),
('block one way',F,'IN ((@one, @other), (@other, @one))','IN ((@one, @other), (@one, @one))'),
('all met listed',S,'only?.Count ?? terms.MostMet','only?.Count ?? 100'),
('battle list cut',S,'only?.Count ?? terms.MostMet','terms.MostMet'),
('full is told',B,'FriendRefusal.OtherFull or FriendRefusal.OtherHasTooMany)) return','FriendRefusal.OtherHasTooMany)) return'),
('too many is told',B,'FriendRefusal.OtherFull or FriendRefusal.OtherHasTooMany)) return','FriendRefusal.OtherFull)) return'),
('block forgotten when closed',B,'Dead: other.Blocked.Contains(me.Player)','Dead: false'),
('no retry of codes',S,'WHERE player_id = @me AND NOT EXISTS (SELECT FROM friend_books WHERE code = @code)','WHERE player_id = @me'),
('here is not saved',V,'await FriendStore.SeenAsync(change, now);',''),
('repeat after',V,'TimeSpan.TicksPerMillisecond / 2','TimeSpan.TicksPerMillisecond'),
('declined not saved',S,'SET hidden = @hidden, dead = @dead WHERE','SET hidden = hidden, dead = @dead WHERE'),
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
