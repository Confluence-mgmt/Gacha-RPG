using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime;
using System.Threading;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// ItLeavesNoGarbage was red by itself (T-236): 34 bytes for each of 213 pictures, and nobody had made any. .NET gives each thread 8 KB at a time. When a collection beside the work ("concurrent")
    /// falls between two looks at GC.GetAllocatedBytesForCurrentThread, what was left of those 8 KB counts as made, although another test caused it. A thread that had made nothing
    /// before never showed it. Without that kind of collection the count is exact: 429 false jumps in 9,779 collections with it, none in 4,657 without.
    /// </summary>
    public sealed class GarbageCountTests
    {
        [Test]
        public void ACollectionOfSomebodyElseIsNotCounted()
        {
            Assert.AreEqual(GCLatencyMode.Batch, GCSettings.LatencyMode, "Game.Client.Tests.csproj: ConcurrentGarbageCollection");
            var stop = false;
            var others = new Thread[2];
            for (var i = 0; i < others.Length; i++)
            {
                others[i] = new Thread(() =>
                {
                    var keep = new List<byte[]>();
                    while (!Volatile.Read(ref stop))
                    {
                        keep.Add(new byte[2000]);
                        if (keep.Count > 2000) keep.Clear();
                    }
                });
                others[i].Start();
            }
            var (jumps, from, clock, work) = (0, GC.CollectionCount(0), Stopwatch.StartNew(), 0);
            object own = "";
            try
            {
                while (clock.ElapsedMilliseconds < 1500)
                {
                    own = new byte[100 + work % 700]; // as a test does: it makes something of its own, and then measures
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    for (var i = 0; i < 20_000; i++) work = (work + i) & 0xFFFF;
                    if (GC.GetAllocatedBytesForCurrentThread() != before) jumps++;
                }
            }
            finally
            {
                Volatile.Write(ref stop, true);
                foreach (var other in others) other.Join();
            }
            GC.KeepAlive(own);
            Assert.Greater(GC.CollectionCount(0) - from, 20, "without collections this proves nothing");
            Assert.AreEqual(0, jumps);
        }
    }
}
