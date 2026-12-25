bash server/install-postgres.sh >/dev/null 2>&1
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Social/'

S,V,P,C,O,F,R,B,T=[G+x+'.cs' for x in ('FriendStore','FriendService','FriendPair','FriendCode','SocialPeople','PlayerFriends','FriendReplies','FriendBook','FriendTerms')]
M=[
('not found again',V,'await find(now) == before ? before : null','before'),
('hidden request shown',S,'(to_id = ANY(@players) AND NOT hidden)','to_id = ANY(@players)'),
('met of others',S,'FROM friend_met WHERE id = @what AND player_id = @me','FROM friend_met WHERE id = @what AND @me = @me'),
('hidden accepted',S,'to_id = @me AND NOT hidden"','to_id = @me"'),
('closed friend in a battle',F,'friends.Contains(row.Other) && known.Open(me, row.Other)','friends.Contains(row.Other)'),
('no retry of codes',S,'WHERE player_id = @me AND NOT EXISTS (SELECT FROM friend_books WHERE code = @code)','WHERE player_id = @me'),
('view not one moment',V,'IsolationLevel.RepeatableRead','IsolationLevel.ReadCommitted'),
('online for all minutes',O,'terms.Ages.AdultFrom','terms.Ages.YoungTeenFrom'),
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
