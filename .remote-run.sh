bash server/install-postgres.sh >/dev/null 2>&1 || true
nproc
cat > server/Game.Server.Tests/ZzSampler.cs <<'CS'
using System.Diagnostics;
using System.Runtime.CompilerServices;
namespace Game.Server.Tests;
internal static class ZzSampler
{
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Go()
    {
        var file = Environment.GetEnvironmentVariable("SAMPLES");
        if (file is null) return;
        var thread = new Thread(() =>
        {
            using var to = new StreamWriter(file) { AutoFlush = true };
            var me = Process.GetCurrentProcess();
            var cpu = me.TotalProcessorTime; var gc = GC.GetTotalPauseDuration();
            var clock = Stopwatch.StartNew();
            while (true)
            {
                var asked = Stopwatch.StartNew();
                using var ran = new ManualResetEventSlim();
                ThreadPool.UnsafeQueueUserWorkItem(_ => ran.Set(), null);
                ran.Wait(60_000);
                var late = asked.ElapsedMilliseconds;
                Thread.Sleep(Math.Max(0, 500 - (int)late));
                me.Refresh();
                var (now, pause) = (me.TotalProcessorTime, GC.GetTotalPauseDuration());
                to.WriteLine(FormattableString.Invariant($"{DateTime.UtcNow:HH:mm:ss.f} poolLateMs={late} threads={ThreadPool.ThreadCount} pending={ThreadPool.PendingWorkItemCount} cpu={(now - cpu) / clock.Elapsed:F2} gcMs={(pause - gc).TotalMilliseconds:F0} load={File.ReadAllText("/proc/loadavg").Split(' ')[0]} heapMb={GC.GetTotalMemory(false) >> 20}"));
                (cpu, gc) = (now, pause); clock.Restart();
            }
        }) { IsBackground = true, Priority = ThreadPriority.Highest };
        thread.Start();
    }
}
CS
dotnet build server/Game.Server.Tests 2>&1 | grep -E "error|Elapsed"
cat > /tmp/look.py <<'PY'
import sys,re,glob,datetime as D,xml.etree.ElementTree as E
run=sys.argv[1]; ns='{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}'
t=E.parse(f'/tmp/res/{run}.trx').getroot(); tests=[]
for r in t.iter(ns+'UnitTestResult'):
    d=r.get('duration') or '0:0:0'; h,m,s=d.split(':'); dur=int(h)*3600+int(m)*60+float(s)
    end=D.datetime.fromisoformat(re.sub(r'(\.\d{6})\d*','\\1',r.get('endTime'))).astimezone(D.timezone.utc).replace(tzinfo=None)
    tests.append((end-D.timedelta(seconds=dur),end,dur,r.get('testName').replace('Game.Server.Tests.','')[:90],r.get('outcome')))
print('FAILED',[x[3] for x in tests if x[4]=='Failed'])
S=[]
for l in open(f'/tmp/res/{run}.samples'):
    S.append((l,int(re.search(r'poolLateMs=(\d+)',l)[1])))
print('samples',len(S),'worst pool delays:')
day=tests[0][0].date()
for l,late in sorted(S,key=lambda x:-x[1])[:6]:
    print(' ',l.strip())
    at=D.datetime.combine(day,D.time.fromisoformat(l[:10]+'00000'))
    for x in sorted(tests,key=lambda x:-x[2]):
        if x[2]>1 and x[0]<=at and x[1]>=at-D.timedelta(milliseconds=late+500): print('      beside:',f'{x[2]:.1f}s',x[3])
print('longest tests:')
for x in sorted(tests,key=lambda x:-x[2])[:14]: print('  ',f'{x[2]:.1f}s',x[0].time(),x[3])
PY
mkdir -p /tmp/res
one() { # name, filter
  SAMPLES=/tmp/res/$1.samples dotnet test server/Game.Server.Tests --no-build --filter "$2" --logger "trx;LogFileName=/tmp/res/$1.trx" 2>&1 | grep -E "Passed!|Failed!|^  Failed "
  python3 - "$1" <<'PY'
import sys,re
late=sorted((int(re.search(r'poolLateMs=(\d+)',l)[1]) for l in open(f'/tmp/res/{sys.argv[1]}.samples')),reverse=True)
print('VARIANT',sys.argv[1],'worst five ms',late[:5],'sum over 300 ms:',sum(x for x in late if x>300),flush=True)
PY
}
for round in 1 2 3; do
  one all$round "FullyQualifiedName~Game"
  one noMatch$round "FullyQualifiedName!~MatchRulesTests.NobodyForgotten"
  one noReplay$round "FullyQualifiedName!~Battles.ReplayTests"
  one noCrowd$round "FullyQualifiedName!~ACrowdHoldsUpNobody"
done
