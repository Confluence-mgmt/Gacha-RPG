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

    /// <summary>What the judge takes as a reason for auto: silence alone is none, and neither is a line that is only slow.</summary>
    [Fact]
    public async Task AHoleIsAMessageThatCameLateBecausePacketsWereLost()
    {
        var (lossy, clean, late) = (new ConcurrentQueue<Hole>(), new ConcurrentQueue<Hole>(), new ConcurrentQueue<Hole>());
        using var one = await Ends.OpenAsync(new(1, 0, 10_000, 3), () => 7, lossy.Enqueue); // each packet is lost five times: 6 seconds
        using var two = await Ends.OpenAsync(new(1, 0, 0, 3), () => 7, clean.Enqueue);
        using var three = await Ends.OpenAsync(new(3_200, 0, 0, 3), () => 7, late.Enqueue);
        byte[] message = [.. Preface, .. Frame(Data, 10)];
        await one.Line.WriteAsync(message);
        await three.Line.WriteAsync(message);
        await Task.Delay(3_200);
        await two.Line.WriteAsync(message);
        foreach (var ends in new[] { one, two, three }) await ends.Far.ReadExactlyAsync(new byte[message.Length]).AsTask().WaitAsync(TimeSpan.FromSeconds(60));
        var hole = Assert.Single(lossy);
        Assert.Equal((7, 7), (hole.From, hole.To));
        Assert.InRange(hole.Ms, 6_000, 60_000);
        Assert.Empty(clean);
        Assert.Empty(late);
    }

    /// <summary>The server hears only messages, so what HTTP/2 says by itself does not end a hole.</summary>
    [Fact]
    public async Task PingsDoNotEndAHole()
    {
        var found = new ConcurrentQueue<Hole>();
        using var ends = await Ends.OpenAsync(new(1, 0, 10_000, 3), () => 7, found.Enqueue);
        byte[] first = [.. Preface, .. Frame(Ping, 8), .. Frame(WindowUpdate, 4)];
        await ends.Line.WriteAsync(first);
        await ends.Far.ReadExactlyAsync(new byte[first.Length]).AsTask().WaitAsync(TimeSpan.FromSeconds(60));
        Assert.Empty(found);
        await ends.Line.WriteAsync(Frame(Data, 10));
        await ends.Far.ReadExactlyAsync(new byte[19]).AsTask().WaitAsync(TimeSpan.FromSeconds(60));
        Assert.InRange(Assert.Single(found).Ms, 12_000, 120_000); // both of them, not the second alone
    }

    [Fact]
    public void OnlyDataWithSomethingInItIsAMessage()
    {
        var frames = new Frames();
        Assert.False(frames.Read(Preface));
        foreach (var other in new[] { Frame(Data, 0), Frame(1, 40), Frame(3, 4), Frame(4, 18), Frame(Ping, 8), Frame(WindowUpdate, 4) }) Assert.False(frames.Read(other));
        Assert.True(frames.Read(Frame(Data, 1)));
        Assert.True(frames.Read([.. Frame(WindowUpdate, 4), .. Frame(Data, 70_000), .. Frame(Ping, 8)]));

        // In pieces it is there with its last byte.
        var bytes = Frame(Data, 300);
        frames = new();
        foreach (var one in Preface) Assert.False(frames.Read([one]));
        for (var i = 0; i < bytes.Length; i++) Assert.Equal(i == bytes.Length - 1, frames.Read(bytes.AsSpan(i, 1)));
    }

    [Fact]
    public void AHoleIsAlmostThreeSecondsLongAndHasALoss()
    {
        foreach (var (ms, sent, due, isHole) in new[] { (2_800, 500, 1_500, true), (2_799, 500, 1_500, false), (4_000, -900, 0, false), (4_000, -900, 1, true), (4_000, 4_000, 5_000, false) })
        {
            var found = new List<Hole>();
            var signs = new LifeSigns(found.Add, 3);
            signs.Heard(1_000, 5);
            signs.Held(1_000 + sent, 1_000 + due);
            signs.Heard(1_000 + ms, 9);
            Assert.Equal(isHole ? [new Hole(5, 9, ms)] : [], found);
            Assert.Equal(9, signs.LastTick);
        }
    }

    /// <summary>The player falls silent in a hole: it is told, and what comes later is the plan.</summary>
    [Fact]
    public void AHoleEndsWithTheLine()
    {
        var found = new List<Hole>();
        var signs = new LifeSigns(found.Add, 3);
        signs.Held(100, 1_500);
        signs.End(2_900);
        signs.End(9_000);
        signs.Heard(9_000, 50);
        Assert.Equal([new Hole(3, null, 2_900)], found);
        Assert.Equal(3, signs.LastTick);
    }

    private const byte Data = 0, Ping = 6, WindowUpdate = 8;

    private static byte[] Preface => "PRI * HTTP/2.0\r\n\r\nSM\r\n\r\n"u8.ToArray();

    private static byte[] Frame(byte type, int length) => [(byte)(length >> 16), (byte)(length >> 8), (byte)length, type, 0, 0, 0, 0, 1, .. new byte[length]];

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
