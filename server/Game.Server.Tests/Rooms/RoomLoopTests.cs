using System.Buffers;
using Cysharp.Threading;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Rooms;
using MagicOnion.Client;
using MagicOnion.Serialization;
using MagicOnion.Serialization.MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Grpc.Core;
using Grpc.Net.Client;

namespace Game.Server.Tests.Rooms;

/// <summary>What one room or one phone can do to the others and to the server: nothing.</summary>
[Collection(ServerTests.Name)]
public sealed class RoomLoopTests(PostgresFixture postgres)
{
    [Fact]
    public async Task ARoomThatThrowsHarmsNoOther()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log);
        var players = await server.PlayersAsync(3);
        var (ann, bob, cid) = (players[0], players[1], players[2]);
        await server.RoomAsync("r_rats", ann, bob);
        await server.RoomAsync("r_rats", cid);
        await server.FightAsync(ann, bob);
        await server.FightAsync(cid);
        Array.Clear(server.Room(ann)!.Fight!.State.Units); // whatever a bug could do
        await server.UntilAsync(() => ann.Closed is not null && bob.Closed is not null && cid.Reward is not null, 66);
        Assert.Equal((RoomsErrorCodes.Broken, false, RoomOutcome.Cancelled, RoomServer.FullEnergy), (ann.Closed!.Code, ann.Closed.Ends, ann.Result!.Outcome, await ann.EnergyAfterAsync()));
        Assert.Equal((RoomOutcome.Won, null, 1), (cid.Reward!.Outcome, cid.Wrong, server.Keeper.RoomCount));
        Assert.Single(log.Lines, line => line.StartsWith("Error A raid room broke", StringComparison.Ordinal));
        // Both are free again.
        await server.RoomAsync("r_rats", ann, bob);
    }

    /// <summary>The average counts: one slow tick is nothing, and it ends when they stay slow.</summary>
    [Fact]
    public async Task ARoomThatIsTooSlowIsEnded()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        server.Knobs.TickMs = 1_000;
        await server.PassAsync(33);
        server.Knobs.TickMs = 4;
        await server.PassAsync(3_000);
        var tick = players[1].Tick;
        await server.UntilAsync(() => players[1].Tick > tick, 33); // a fight that was ended has no more steps
        Assert.Null(players[1].Result);
        server.Knobs.TickMs = 7;
        await server.UntilAsync(() => players.All(player => player.Result is not null), 33);
        Assert.Equal((RoomOutcome.Cancelled, RoomServer.FullEnergy, "cancelled none f"), (players[1].Result!.Outcome, await players[0].EnergyAfterAsync(), await server.FightRowAsync(players[1].Id)));
        await server.UntilAsync(() => players[1].Room!.Stage == RoomStage.Results);
    }

    [Fact]
    public async Task AFullServerOpensNoMoreRooms()
    {
        await using var server = await RoomServer.StartAsync(postgres, ("Rooms:Loops", "1"), ("Rooms:RoomsPerLoop", "2"), ("Rooms:MostPhones", "4"));
        var players = await server.PlayersAsync(4);
        var code = await server.RoomAsync("r_rats", players[0]);
        await server.RoomAsync("r_rats", players[1]);
        Assert.Equal(RoomsErrorCodes.ServerFull, await players[2].AskAsync(hub => hub.Create(players[2].NewRoom("r_rats"))));
        await players[2].DoAsync(hub => hub.Join(players[2].Code(code))); // the rooms that are open go on
        await players[0].DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await players[2].DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await players[2].DoAsync(hub => hub.Create(players[2].NewRoom("r_rats")));

        var late = await server.PlayerAsync();
        await server.UntilAsync(() => late.Closed is not null);
        Assert.Equal((RoomsErrorCodes.ServerFull, true), (late.Closed!.Code, late.Closed.Ends));
        // Another phone of somebody who is there is not one more.
        var tablet = await players[1].OtherPhone().ConnectAsync();
        await tablet.DoAsync(hub => hub.Join(tablet.Code("")));
    }

    /// <summary>Before the loops are late for those who play, nobody can open another room.</summary>
    [Fact]
    public async Task ABusyServerOpensNoMoreRooms()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        server.Knobs.LoopMs = 16;
        var code = await server.RoomAsync("r_rats", ann);
        server.Knobs.LoopMs = 16.1;
        Assert.Equal(RoomsErrorCodes.ServerFull, await bob.AskAsync(hub => hub.Create(bob.NewRoom("r_rats"))));
        await bob.DoAsync(hub => hub.Join(bob.Code(code)));
    }

    /// <summary>The threads that the real server has, only their clock is that of the test. And they say how busy they are.</summary>
    [Fact]
    public async Task TheRealLoopPlays()
    {
        await using var server = await RoomServer.StartAsync(postgres, (RoomKnobs.RealLoop, "yes"));
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_tough", players);
        await server.FightAsync(players);
        while (players[1].Tick < 300)
        {
            server.Knobs.Move(33);
            await Task.Delay(1);
        }
        Assert.All(players, player => Assert.Null(player.Wrong));

        var pool = server.Server.Services.GetRequiredService<ILogicLooperPool>();
        var isSlow = true;
        var slow = pool.Loopers.Select(loop => loop.RegisterActionAsync((in LogicLooperActionContext _) =>
        {
            Thread.Sleep(20);
            return Volatile.Read(ref isSlow);
        })).ToArray();
        await server.UntilAsync(() => RoomLoad.Of(pool).Ms() >= 19, what: "they are busy");
        Volatile.Write(ref isSlow, false);
        await Task.WhenAll(slow);
    }

    /// <summary>A session ends with the next login and after some hours, for a live connection too. The fight goes on as after a hang-up.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnOldSessionIsClosed(bool byLogin)
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_tough", players);
        await server.FightAsync(players);
        await server.RunJobAsync();
        var tick = ann.Tick;
        await server.PassAsync(300);
        await server.UntilAsync(() => ann.Tick > tick, 33); // it still plays
        Assert.Null(ann.Closed);

        if (byLogin)
        {
            using var phone = server.Server.Connect();
            await phone.Account.Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = ann.Account.Secret });
        }
        else await PostgresFixture.ExecuteAsync(server.Server.Database, "UPDATE logins SET session_expires_at = now() WHERE player_id = @me", ("me", ann.Id));
        await server.RunJobAsync();
        await server.UntilAsync(() => ann.Closed is not null && !bob.Room!.Seats[0].Here);
        Assert.Equal((ErrorCodes.NotLoggedIn, true, null), (ann.Closed!.Code, ann.Closed.Ends, bob.Closed));
        await server.PassAsync(3_100);
        Assert.Equal(RoomPhase.Fighting, server.Room(bob)!.Phase);
        await server.UntilAsync(() => bob.Inputs.Any(input => input.PlayerSlot == 0), 33, "auto plays for her");
    }

    /// <summary>A phone that says nothing any more, without hanging up, and does not even answer.</summary>
    [Fact]
    public async Task ASilentPhoneIsGoneSinceItsLastSign()
    {
        await using var server = await RoomServer.StartAsync(postgres, (RoomKnobs.HandBeats, "yes"), ("Rooms:HeartbeatMs", "200"), ("Rooms:PhoneSilentMs", "600"));
        var all = server.Server.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<MagicOnion.Server.MagicOnionOptions>>().Value;
        Assert.Equal((200.0, null), (all.StreamingHubHeartbeatInterval!.Value.TotalMilliseconds, all.StreamingHubHeartbeatTimeout)); // MagicOnion only asks: BadLineTests

        var ann = await server.PlayerAsync(connected: false);
        using var channel = GrpcChannel.ForAddress(server.Address, new() { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        var bytes = new Marshaller<byte[]>(one => one, one => one);
        var method = new Method<byte[], byte[]>(MethodType.DuplexStreaming, nameof(IRoomHub), "Connect", bytes, bytes);
        using var call = channel.CreateCallInvoker().AsyncDuplexStreamingCall(method, null, new(new() { { "authorization", "Bearer " + ann.Account.Token }, { "x-magiconion-streaminghub-version", "2" } }));
        await server.UntilAsync(() => server.Keeper.PhoneCount == 1);
        var phone = server.Keeper.Phones.Single();
        Assert.Equal(server.Knobs.Now, phone.HeardAt);
        server.Knobs.Move(2_000);
        server.Knobs.Beats.Advance(TimeSpan.FromMilliseconds(599));
        await Task.Delay(50);
        Assert.False(phone.IsGone);
        await server.UntilAsync(() =>
        {
            server.Knobs.Beats.Advance(TimeSpan.FromMilliseconds(1)); // again and again: the server may have begun to listen only after the first step
            return server.Keeper.PhoneCount == 0;
        }, what: "it is given up");
        Assert.Equal((true, server.Knobs.Now - 2_000), (phone.IsGone, phone.GoneAt));
    }

    /// <summary>The shipped numbers: silent for two of them and noticed, there is a rest of the three seconds of 13.4.</summary>
    [Fact]
    public void TheHeartbeatFitsIntoTheThreeSeconds() => Assert.InRange(3 * new RoomSettings().HeartbeatMs, 0, RoomSamples.Spec.AutoAfterMs);

    /// <summary>MagicOnion says each message for a method that is not there as Information. A phone could fill the disk with that.</summary>
    [Fact]
    public void TheShippedLogLeavesOutWhatAPhoneCanRepeat()
    {
        var shipped = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(FeatureTests.ServerSource(), "appsettings.json")));
        Assert.Equal("Warning", shipped.RootElement.GetProperty("Logging").GetProperty("LogLevel").GetProperty("MagicOnion").GetString());
    }

    [Fact]
    public async Task APhoneInNoRoomIsHungUpAfterAWhile()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await server.RoomAsync("r_rats", ann);
        server.Keeper.LookForIdlePhones();
        server.Knobs.Move(299_000);
        server.Keeper.LookForIdlePhones();
        server.Knobs.Move(1_000);
        Assert.All(server.Keeper.Phones, phone => Assert.Null(phone.ClosedFor));
        server.Keeper.LookForIdlePhones();
        await server.UntilAsync(() => bob.Closed is not null && server.Keeper.PhoneCount == 1);
        Assert.Equal((true, ann.Id, null), (bob.Closed!.Ends, server.Keeper.Phones.Single().Player, server.Keeper.Phones.Single().ClosedFor));
    }

    /// <summary>13.4: everybody leaves during the countdown.</summary>
    [Fact]
    public async Task EverybodyLeavesInTheCountdown()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        await server.RoomAsync("r_rats", players);
        await server.ReadyAsync(players);
        await server.PassAsync(2_900);
        await Task.WhenAll(players.Select(player => player.AskAsync(hub => hub.Leave(RoomPlayer.Plain))));
        await server.PassAsync(500);
        await server.UntilAsync(() => server.Keeper.RoomCount == 0);
        Assert.Equal((RoomServer.FullEnergy, null), (await players[0].EnergyAsync(), await players[0].LastAsync()));
    }

    /// <summary>Bytes that nobody can read. They change nothing, end nothing, and do not fill the log.</summary>
    [Fact]
    public async Task BrokenBytesAreRefusedWithoutNoise()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log);
        var ann = await server.PlayerAsync(connected: false);
        using var channel = GrpcChannel.ForAddress(server.Address, new() { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        var broken = new BrokenSerializer();
        var options = StreamingHubClientOptions.CreateWithDefault(callOptions: new(new() { { "authorization", "Bearer " + ann.Account.Token } }), serializerProvider: broken);
        var hub = await StreamingHubClient.ConnectAsync<IRoomHub, IRoomHubReceiver>(channel, ann, options);
        var before = log.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal));
        foreach (var bytes in new byte[][] { [0xc1], [], [0xdd, 0xff, 0xff, 0xff, 0xff], [0x91], [.. Enumerable.Repeat((byte)0x91, 5_000)] })
        {
            broken.Bytes = bytes;
            var error = await Assert.ThrowsAsync<RpcException>(() => hub.Create(ann.NewRoom("r_rats")));
            Assert.Equal((StatusCode.InvalidArgument, ErrorCodes.BadRequest), (error.StatusCode, error.Status.Detail));
        }
        broken.Bytes = null;
        Assert.Null((await hub.Create(ann.NewRoom("r_rats"))).Refused);
        Assert.Equal(before, log.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal)));
        // A flood of them is cut off like any other.
        broken.Bytes = [0xc1];
        for (var i = 0; i < 400 && ann.Closed is null; i++) await Assert.ThrowsAnyAsync<Exception>(() => hub.Create(ann.NewRoom("r_rats")));
        Assert.Equal((ErrorCodes.TooManyRequests, true), (ann.Closed?.Code, ann.Closed?.Ends));
        await hub.DisposeAsync();
    }

    [Fact]
    public async Task NobodyConnectsWithoutLoggingIn()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync(connected: false);
        using var channel = GrpcChannel.ForAddress(server.Address, new() { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        var error = await Assert.ThrowsAsync<RpcException>(() => StreamingHubClient.ConnectAsync<IRoomHub, IRoomHubReceiver>(channel, ann));
        Assert.Equal((StatusCode.Unauthenticated, 0), (error.StatusCode, server.Keeper.PhoneCount));
    }

    /// <summary>What the config will say one day is what counts, not what the spec says today.</summary>
    [Fact]
    public async Task TheRulesComeFromTheTerms()
    {
        await using var server = await RoomServer.StartAsync(postgres, (RoomKnobs.OddTerms, "yes"));
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_tough", players);
        await server.ReadyAsync(players);
        await server.UntilAsync(() => players[1].Room!.Stage == RoomStage.Countdown);
        Assert.Equal(2_000, players[1].Room!.StartsInMs);
        await server.PassAsync(2_000);
        await server.UntilAsync(() => players[1].Fight is not null);
        Assert.Equal((42, 700, 1_300), (players[1].Fight!.ArtsChain.Ticks, players[1].Fight!.ArtsChain.StepBp, players[1].Fight!.ArtsChain.MostBp));
        Assert.Null(players[1].Wrong);
    }

    internal sealed class BrokenSerializer : IMagicOnionSerializerProvider
    {
        private readonly IMagicOnionSerializerProvider _real = MessagePackMagicOnionSerializerProvider.Default;

        public byte[]? Bytes { get; set; }

        public IMagicOnionSerializer Create(MethodType type, System.Reflection.MethodInfo? method) => new One(this, _real.Create(type, method));

        private sealed class One(BrokenSerializer owner, IMagicOnionSerializer real) : IMagicOnionSerializer
        {
            public void Serialize<T>(IBufferWriter<byte> writer, in T value)
            {
                if (owner.Bytes is { } bytes) writer.Write(bytes);
                else real.Serialize(writer, value);
            }

            public T Deserialize<T>(in ReadOnlySequence<byte> bytes) => real.Deserialize<T>(bytes);
        }
    }
}
