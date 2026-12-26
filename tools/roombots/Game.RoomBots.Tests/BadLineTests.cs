using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Game.RoomBots.Tests;

public sealed class BadLineTests
{
    [Fact]
    public void LossIsATimeThatTheSeedDecides()
    {
        var line = new LinePlan(50, 20, 500, 7);
        var delays = Enumerable.Range(0, 100_000).Select(slot => line.DelayAt(slot, up: true)).ToArray();
        Assert.Equal(delays, Enumerable.Range(0, 100_000).Select(slot => line.DelayAt(slot, up: true)));
        Assert.InRange(delays.Min(), 50, 51);
        Assert.InRange(delays.Count(delay => delay > 70) / 100_000.0, 0.045, 0.055);
        Assert.All(delays.Where(delay => delay > 70), delay => Assert.True(delay >= 50 + 300)); // 200 ms and the way there and back
        Assert.Contains(delays, delay => delay >= 50 + 300 + 600); // lost twice
        Assert.NotEqual(delays, Enumerable.Range(0, 100_000).Select(slot => line.DelayAt(slot, up: false)));
    }

    [Fact]
    public async Task EverythingArrivesInOrderAndLate()
    {
        using var ends = await Ends.OpenAsync(new(40, 30, 500, 3));
        var began = Stopwatch.GetTimestamp();
        var sent = Enumerable.Range(0, 5_000).Select(i => (byte)(i * 31)).ToArray();
        var got = new byte[sent.Length];
        var reading = ends.Far.ReadExactlyAsync(got).AsTask();
        for (var i = 0; i < sent.Length; i += 100)
        {
            await ends.Line.WriteAsync(sent.AsMemory(i, 100));
            if (i % 1_000 == 0) await Task.Delay(5);
        }
        await reading.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(sent, got);
        Assert.True(Stopwatch.GetElapsedTime(began).TotalMilliseconds >= 40);

        await ends.Far.WriteAsync(sent);
        Array.Clear(got);
        await ends.Line.ReadExactlyAsync(got).AsTask().WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(sent, got);
    }

    /// <summary>The other side sees a connection that is there and says nothing. That is what a tunnel does to a phone.</summary>
    [Fact]
    public async Task WhoFallsSilentIsStillConnected()
    {
        using var ends = await Ends.OpenAsync(new(1, 0, 0, 3));
        ends.Line.FallSilent();
        await ends.Line.WriteAsync(new byte[10]);
        var buffer = new byte[10];
        var read = ends.Far.ReadAsync(buffer).AsTask();
        await Task.Delay(200);
        Assert.False(read.IsCompleted);
        ends.Line.HangUp();
        Assert.Equal(0, await read.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    /// <summary>What the judge takes as a reason for auto: silence alone is none, and neither is a loss alone.</summary>
    [Fact]
    public async Task AHoleIsAnswersThatCameLateBecausePacketsWereLost()
    {
        var (lossy, clean, late) = (new ConcurrentQueue<Hole>(), new ConcurrentQueue<Hole>(), new ConcurrentQueue<Hole>());
        using var one = await Ends.OpenAsync(new(1, 0, 10_000, 3), () => 7, lossy.Enqueue); // each packet is lost five times: 6 seconds
        using var two = await Ends.OpenAsync(new(1, 0, 0, 3), () => 7, clean.Enqueue);
        using var three = await Ends.OpenAsync(new(1_000, 0, 0, 3), () => 7, late.Enqueue);
        await one.Line.WriteAsync(new byte[10]);
        await three.Line.WriteAsync(new byte[10]);
        await Task.Delay(3_000);
        await two.Line.WriteAsync(new byte[10]);
        foreach (var ends in new[] { one, two, three }) await ends.Far.ReadExactlyAsync(new byte[10]).AsTask().WaitAsync(TimeSpan.FromSeconds(60));
        var hole = Assert.Single(lossy);
        Assert.Equal((7, 7), (hole.From, hole.To));
        Assert.InRange(hole.Ms, 6_000, 60_000);
        Assert.Empty(clean);
        Assert.Empty(late);
    }

    private sealed class Ends(TcpListener door, NetworkStream far, BadLine line) : IDisposable
    {
        public NetworkStream Far => far;

        public BadLine Line => line;

        public static async Task<Ends> OpenAsync(LinePlan plan, Func<int>? screen = null, Action<Hole>? found = null)
        {
            var door = new TcpListener(IPAddress.Loopback, 0);
            door.Start();
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(door.LocalEndpoint);
            return new(door, new(await door.AcceptSocketAsync(), ownsSocket: true), new(socket, plan, screen, found));
        }

        public void Dispose()
        {
            line.Dispose();
            far.Dispose();
            door.Dispose();
        }
    }
}
