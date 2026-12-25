set -e
bash server/install-postgres.sh
set +e
cat > /tmp/mut.py <<'EOP'
import subprocess,re,sys,os
W=os.getcwd()
P=W+'/server/Game.Server/Data/ChangeHandler.cs'
o=open('server/Game.Server/Data/ChangeHandler.cs').read()
Q='SELECT clock_timestamp() FROM (SELECT FROM players WHERE id = @me FOR NO KEY UPDATE) AS me'
M={
'features get the call token':('transaction, playerId, CancellationToken.None)','transaction, playerId, cancel)'),
'store can be cancelled':('remember.ExecuteNonQueryAsync(CancellationToken.None)','remember.ExecuteNonQueryAsync(cancel)'),
'serialize can be cancelled':('Serialize(answer, Wire.Options, CancellationToken.None)','Serialize(answer, Wire.Options, cancel)'),
'commit can be cancelled':('CommitAsync(CancellationToken.None)','CommitAsync(cancel)'),
'first answer read can be cancelled':('(first, Wire.Options, CancellationToken.None)','(first, Wire.Options, cancel)'),
'lookup cannot be cancelled':('find.ExecuteReaderAsync(cancel)','find.ExecuteReaderAsync()'),
'lock cannot be cancelled':('takeLock.ExecuteScalarAsync(cancel)','takeLock.ExecuteScalarAsync()'),
'clock read before the wait':(Q,'SELECT clock_timestamp() FROM players WHERE id = @me FOR NO KEY UPDATE'),
'only ahead':('(now - databaseNow).Duration()','(now - databaseNow)'),
'only behind':('(now - databaseNow).Duration()','(databaseNow - now)'),
'fixed looser limit':('> limits.Value.MostSecondsApart','> limits.Value.MostSecondsApart + 4'),
'fixed tighter limit':('> limits.Value.MostSecondsApart','> limits.Value.MostSecondsApart - 4'),
'no critical line':('log.LogCritical','log.LogError'),
'not checked at start':('.ValidateDataAnnotations().ValidateOnStart()',''),
'clock before first answer':None,
'job day before clock':None,
}
T=W+'/server/Game.Server.Tests/Data/ChangeHandlerTests.cs'
t=open('server/Game.Server.Tests/Data/ChangeHandlerTests.cs').read()
open(T,'w').write(t.replace('Soon = TimeSpan.FromSeconds(30)','Soon = TimeSpan.FromSeconds(8)'))
M={k:v for k,v in M.items() if k!='features get the call token'}
M=dict(list(M.items())[1::2])
only=['CONTROL nothing broken','first answer read can be cancelled']
M={'CONTROL nothing broken':0,**M}
for n,m in M.items():
    if only and n not in only: continue
    if m==0: s=o+' '
    elif n=='clock before first answer':
        a=o.index('        // A new statement after the wait for the lock, so'); b=o.index('        // One place for all:'); c=o.index('        // From here on nobody')
        s=o[:a]+o[b:c]+o[a:b]+o[c:]
    elif n=='job day before clock':
        s=o.replace('        var content = Encoding.UTF8.GetBytes($"{job}\\n','        if (Math.Abs(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).DayNumber - day.DayNumber) > 5) throw new ArgumentOutOfRangeException(nameof(day));\n        var content = Encoding.UTF8.GetBytes($"{job}\\n')
    else:
        assert m[0] in o,n
        s=o.replace(m[0],m[1])
    assert s!=o,n
    open(P,'w').write(s)
    r=subprocess.run('dotnet build server/Game.Server.Tests 2>&1 | grep -E " error " | head -2; dotnet test --no-build server/Game.Server.Tests --logger "console;verbosity=normal" --filter "FullyQualifiedName~Tests.Data.ChangeHandlerTests"',shell=True,cwd=W,capture_output=True,text=True).stdout
    f=sorted(set(re.findall(r'^\s+Failed Game\.Server\.Tests\.Data\.ChangeHandlerTests\.(\S+(?:\(.*?\))?)',r,re.M)))
    e=re.findall(r'error .*',r)[:1]
    print(('RED  ' if f else 'GREEN')+' '+n+': '+', '.join(x[:60] for x in f)+' '.join(e),flush=True)

EOP
python3 -I /tmp/mut.py
