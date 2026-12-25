#!/bin/bash
bash server/install-postgres.sh >/dev/null 2>&1
cat > /tmp/mut.py <<'PYEOF'
import subprocess,sys
G='server/Game.Server/Social/'
S,V,P,C,F,R=[G+x+'.cs' for x in ('FriendStore','FriendService','FriendPair','FriendPlaces','PlayerFriends','FriendReplies')]
O=G+'SocialPeople.cs'
L=[
('block does not hide',P,'            await FriendStore.HideAsksAsync(change, player);\n',''),
('block hides one way',S,'IN ((@me, @other), (@other, @me))','IN ((@me, @other))'),
('block leaves own alive',S,'hidden = true, dead = dead OR from_id = @me WHERE (from_id','hidden = true WHERE (from_id'),
('place by player for a code',V,'places.TakeForCode(code))','places.Take(before ?? Guid.NewGuid()))'),
('no code lock',V,'if (code != null) await FriendStore.LockCodeAsync(change, code);',''),
('code lock only when real',V,'if (code != null) await FriendStore.LockCode','if (code != null && before != null) await FriendStore.LockCode'),
('sent count without taken back',V,'rows.Asks.Where(ask => ask.From == me)','rows.SentBy(me)'),
('next is the newest',V,'counting[^terms.Friends.MostSent]','counting[^1]'),
('next always',V,'counting.Length < terms.Friends.MostSent ? 0','counting.Length < 1 ? 0'),
('blocked in another order',S,'ORDER BY blocked_at, id','ORDER BY blocked_at DESC, id'),
('answer: since',V,'FriendReplies.Friend(made, other!.Value, now, known)','FriendReplies.Friend(made, other!.Value, now.AddDays(1), known)'),
('answer: rank and online',V,'FriendReplies.Friend(made, other!.Value, now, known)','FriendReplies.Friend(made, change.PlayerId, now, known)'),
('tag in sent',V,'FriendReplies.Sent(ask.Id, ask.To, ask.Code,','FriendReplies.Sent(ask.Id, ask.To, ask.Code ?? "x",'),
('hidden friend goes at once',P,'Take(friends.Length + 1 - most)','Take(friends.Length)'),
('permit lost',V,'using (code == null ? places.Take(before ?? Guid.NewGuid()) : places.TakeForCode(code))','var lost = code == null ? places.Take(before ?? Guid.NewGuid()) : places.TakeForCode(code);'),
('no lock when leaving',F,'        await store.LockAsync(change, change.PlayerId);\n',''),
('not one moment',V,'IsolationLevel.RepeatableRead','IsolationLevel.ReadCommitted'),
('closed friends for rooms',F,'rows.Friends.Where(row => known.Open(me, row.Other(me))).ToDictionary','rows.Friends.ToDictionary'),
]
for name,f,a,b in L:
    s=open(f).read()
    if s.count(a)!=1: print('BAD PATCH',name,s.count(a),flush=True); continue
    open(f,'w').write(s.replace(a,b))
    try:
        r=subprocess.run('dotnet build server/Game.Server.Tests -v q -nologo -p:TreatWarningsAsErrors=false -p:EnforceCodeStyleInBuild=false 2>&1 | grep -E "error" | sort -u | head -3',shell=True,capture_output=True,text=True).stdout
        if r: print('NO BUILD',name,r[:300],flush=True); continue
        r=subprocess.run('timeout 240 dotnet test server/Game.Server.Tests --no-build --filter "FullyQualifiedName~Social.Friend" 2>&1 | grep -E "^ *Failed |Passed!"',shell=True,capture_output=True,text=True).stdout
        fails=[l.split('Social.')[1].split(' [')[0] for l in r.splitlines() if 'Failed ' in l and 'Social.' in l]
        print('GREEN!!' if 'Passed!' in r else 'red' if fails else 'TIMEOUT/none',name,fails[:3],flush=True)
    finally:
        open(f,'w').write(s)
PYEOF
python3 /tmp/mut.py
