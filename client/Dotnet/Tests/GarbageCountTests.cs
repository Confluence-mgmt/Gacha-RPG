using System;
using System.Collections.Generic;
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
        private const int Moments = 50;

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
                        for (var n = 0; n < 200; n++) keep.Add(new byte[2000]);
                        if (keep.Count > 2000) keep.Clear();
                        GC.Collect(2, GCCollectionMode.Forced, false, false); // beside the work, if that is allowed. Not left to chance: a slow machine would make too few
                    }
                });
                others[i].Start();
            }
            // Without the setting at least a third of them jump. Each lasts until a collection has fallen into it, so a slow machine needs longer and proves as much.
            var (jumps, work) = (0, 0);
            object own = "";
            try
            {
                for (var moment = 0; moment < Moments; moment++)
                {
                    own = new byte[100 + moment % 700]; // as a test does: it makes something of its own, and then measures
                    var (before, collected) = (GC.GetAllocatedBytesForCurrentThread(), GC.CollectionCount(2));
                    while (GC.CollectionCount(2) == collected)
                    {
                        for (var i = 0; i < 1000; i++) work = (work + i) & 0xFFFF;
                        Thread.Yield();
                    }
                    if (GC.GetAllocatedBytesForCurrentThread() != before) jumps++;
                }
            }
            finally
            {
                Volatile.Write(ref stop, true);
                foreach (var other in others) other.Join();
            }
            GC.KeepAlive(own);
            TestContext.Out.WriteLine(jumps + " jumps in " + Moments + " moments with a collection, " + work);
            Assert.AreEqual(0, jumps);
        }
    }
}
