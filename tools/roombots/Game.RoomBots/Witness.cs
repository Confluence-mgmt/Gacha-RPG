using System.Diagnostics;
using System.Text.Json;
using Game.Contracts;
using Grpc.Core;
using Grpc.Net.Client;
using MagicOnion.Client;

namespace Game.RoomBots;

/// <summary>
/// One phone with a perfect line in a process that does nothing else. Ten times a second it asks something that costs the server nothing, "leave" without a room, and measures from the moment when
/// it should have asked. So it feels what a player feels of the server, and not how busy the bots are.
/// </summary>
public static class Witness
{
    public const string Argument = "witness", TokenVariable = "ROOMBOTS_TOKEN";

    private const int EveryMs = 100;

    public static async Task<int> RunAsync(string address)
    {
        var options = new CallOptions(new() { { "authorization", "Bearer " + Environment.GetEnvironmentVariable(TokenVariable) } });
        using var channel = GrpcChannel.ForAddress(address, new() { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        var took = new List<double>();
        using var stop = new CancellationTokenSource();
        var asking = Task.Run(async () =>
        {
            IRoomHub? hub = null;
            var began = Stopwatch.GetTimestamp();
            for (var i = 1L; !stop.IsCancellationRequested; i++)
            {
                if (Due(i) is > 0 and var ms) await Task.Delay((int)ms);
                try
                {
                    // The server ends a connection that is in no room for some minutes, and then it is a new one.
                    hub ??= await StreamingHubClient.ConnectAsync<IRoomHub, IRoomHubReceiver>(channel, new Deaf(), option: options);
                    await hub.Leave(new() { RequestId = Guid.NewGuid() }).WaitAsync(TimeSpan.FromSeconds(30));
                    lock (took) took.Add(-Due(i));
                }
                catch (Exception e) when (e is RpcException or IOException or OperationCanceledException or ObjectDisposedException or TimeoutException)
                {
                    hub = null;
                }
            }
            if (hub is not null) await hub.DisposeAsync();

            double Due(long turn) => (turn * EveryMs) - Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        });
        while (await Console.In.ReadLineAsync() is not null)
        {
            lock (took)
            {
                Console.WriteLine(JsonSerializer.Serialize(Spread.Of(took)));
                took.Clear();
            }
        }
        await stop.CancelAsync();
        await asking;
        return 0;
    }

    private sealed class Deaf : IRoomHubReceiver
    {
        public void OnRoom(RoomInfo room) { }

        public void OnFight(RoomFightInfo fight) { }

        public void OnSteps(RoomSteps steps) { }

        public void OnResult(RoomResult result) { }

        public void OnReward(RoomReward reward) { }

        public void OnPhrase(RoomPhrase phrase) { }

        public void OnClosed(RoomClosed closed) { }
    }
}

/// <summary>Milliseconds: the middle, the worst hundredth, the worst thousandth and the worst.</summary>
public sealed record Spread(int Count, double Middle, double P99, double P999, double Most)
{
    public static Spread Of(IEnumerable<double> all)
    {
        var sorted = all.Order().ToArray();
        return sorted.Length == 0 ? new(0, 0, 0, 0, 0) : new(sorted.Length, At(0.5), At(0.99), At(0.999), sorted[^1]);

        double At(double share) => sorted[Math.Min(sorted.Length - 1, (int)(share * sorted.Length))];
    }

    /// <param name="counts">How many had the value of their place.</param>
    public static Spread Of(int[] counts)
    {
        var all = counts.Sum();
        return all == 0 ? new(0, 0, 0, 0, 0) : new(all, At(0.5), At(0.99), At(0.999), Array.FindLastIndex(counts, count => count > 0));

        double At(double share)
        {
            var left = (int)(share * all);
            return Array.FindIndex(counts, count => (left -= count) < 0);
        }
    }

    public override string ToString() => $"middle {Middle:F1}, 99% {P99:F1}, 99.9% {P999:F1}, worst {Most:F0} ms";
}
