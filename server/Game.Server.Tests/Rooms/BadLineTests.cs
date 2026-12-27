using Game.Contracts;
using Game.Server.Rooms;
using Game.Sim;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Server.Tests.Rooms;

/// <summary>
/// Spec 13.4 on a mobile line: a tunnel or a slow network ends no connection, and still nobody waits for a phone that is gone. With the shipped times, and both clocks, that of the
/// rooms and that of the questions, are turned by the test.
/// </summary>
[Collection(ServerTests.Name)]
public sealed class BadLineTests(PostgresFixture postgres)
{
    private const int Beat = 1_000;

    private static readonly (string Name, string Value)[] AsShipped =
        [(RoomKnobs.HandBeats, "yes"), ("Rooms:HeartbeatMs", $"{new RoomSettings().HeartbeatMs}"), ("Rooms:PhoneSilentMs", $"{new RoomSettings().PhoneSilentMs}")];

    [Fact]
    public async Task FiveSecondsOfSilenceKeepTheConnection()
    {
        await using var server = await RoomServer.StartAsync(postgres, AsShipped);
        var (ann, bob, tunnel) = await FightAsync(server);
        var phone = PhoneOf(server, ann);
        Assert.Equal(AutoMode.Off, ModeOf(bob, ann, AutoSlot.Skill));

        var from = await EnterAsync(server, ann, bob, tunnel);
        await BeatAsync(server, bob);
        await BeatAsync(server, bob);
        await server.PassAsync(900);
        Assert.DoesNotContain(bob.Inputs, input => input.PlayerSlot == ann.Room!.You && input.Tick > from);
        await server.PassAsync(200);
        var after3 = ModeOf(bob, ann, AutoSlot.Skill);
        server.Knobs.Beats.Advance(TimeSpan.FromMilliseconds(Beat));
        await server.UntilAsync(() => PhoneOf(server, bob)!.HeardAt == server.Knobs.Now, what: "bob is there");
        await server.PassAsync(900);
        await BeatAsync(server, bob);
        Assert.Equal((2, false), (server.Keeper.PhoneCount, phone!.IsGone));
        Assert.Equal((AutoMode.On, false), (after3, bob.Room!.Seats[0].Here)); // as long after the last sign of life as ever, although the connection is there

        // Out of the tunnel. The player taps before the loop of the server has come round again: nothing of it is lost, and the own settings are back before it.
        tunnel.IsDark = false;
        server.Phones[ann] = 0;
        await server.UntilAsync(() => ann.Tick >= bob.Tick, what: "what the tunnel held");
        var back = ann.Tick;
        await ann.TapAsync(InputAction.Skill);
        await ann.DoAsync(hub => hub.Tap(AutoTap(ann, AutoSlot.Arts, AutoMode.Off)));
        await server.PassAsync(300);
        var mine = bob.Inputs.Where(input => input.PlayerSlot == ann.Room!.You && input.Tick > back).ToArray();
        Assert.Equal((AutoMode.Off, AutoMode.Off), (ModeOf(bob, ann, AutoSlot.Skill), ModeOf(bob, ann, AutoSlot.Arts)));
        Assert.Single(mine, input => input.Action == (int)InputAction.Skill);
        Assert.Equal([(int)InputAction.Skill, (int)InputAction.SetAuto], mine[^2..].Select(input => input.Action)); // the way back comes before them
        Assert.Same(phone, PhoneOf(server, ann));
        Assert.Equal((null, null, null, false), (ann.Wrong, bob.Wrong, ann.Closed, phone.IsGone));
        Assert.True(bob.Room.Seats[0].Here);
        Assert.Equal(ann.Battle!.StateHash(), bob.Battle!.StateHash());
    }

    /// <summary>
    /// The app is in the background and its main thread stands still, but MagicOnion's client goes on sending its own beat. The line is alive, so the connection stays. The app is not, so auto plays:
    /// it takes over once and does not go off and on with each beat.
    /// </summary>
    [Fact]
    public async Task AnAppThatStandsStillIsNotThereAlthoughItsLineIs()
    {
        await using var server = await RoomServer.StartAsync(postgres, AsShipped);
        var app = new AppThread();
        var ann = await (await server.PlayerAsync(connected: false)).ConnectAsync(app: app);
        var bob = await server.PlayerAsync();
        await PlayAsync(server, ann, bob);
        var phone = PhoneOf(server, ann)!;
        await BeatAsync(server, ann, bob);
        app.Freeze();
        server.Phones.TryRemove(ann, out _);
        var (from, last) = (server.Room(bob)!.Fight!.Tick, phone.HeardAt);
        for (var i = 1; i <= 25; i++)
        {
            await BeatAsync(server, bob);
            await server.UntilAsync(() => phone.LineAt == server.Knobs.Now || phone.IsGone, what: "the own beat of the phone");
            Assert.False(phone.IsGone, $"cut after {i} seconds");
        }
        await server.PassAsync(100);
        var mine = bob.Inputs.Where(input => input.PlayerSlot == ann.Room!.You && input.Tick > from).ToArray();
        Assert.InRange(Assert.Single(mine.Select(input => input.Tick).Distinct()) - from, 85, 97); // once, whatever was off
        Assert.Equal((AutoMode.On, false, last), (ModeOf(bob, ann, AutoSlot.Skill), bob.Room!.Seats[0].Here, phone.HeardAt));

        // The app goes on, and its answers with it.
        app.Thaw();
        await server.UntilAsync(() => phone.HeardAt == server.Knobs.Now, what: "the answers");
        server.Phones[ann] = 0;
        await server.PassAsync(100);
        Assert.Equal((AutoMode.Off, true), (ModeOf(bob, ann, AutoSlot.Skill), bob.Room.Seats[0].Here));
        Assert.Equal(2 * mine.Length, bob.Inputs.Count(input => input.PlayerSlot == ann.Room!.You && input.Tick > from));
        Assert.Equal((null, null, false), (ann.Wrong, ann.Closed, phone.IsGone));
    }

    /// <summary>Slower than the server asks, so the answer to its newest question is never there. That is no reason to end anything, for ever.</summary>
    [Fact]
    public async Task ASteadyLineOfOneAndAHalfSecondsIsNeverCut()
    {
        await using var server = await RoomServer.StartAsync(postgres, AsShipped);
        var ann = await server.PlayerAsync(connected: false);
        var tunnel = new Tunnel(() => server.Knobs.Now, upMs: 1_500);
        await PassUntilAsync(ann.ConnectAsync(tunnel));
        await PassUntilAsync(ann.AskAsync(hub => hub.Leave(RoomPlayer.Plain))); // whatever it says: from now on the server listens and asks
        var phone = Assert.Single(server.Keeper.Phones);
        for (var i = 1; i <= 30; i++)
        {
            var entered = tunnel.Entered;
            server.Knobs.Beats.Advance(TimeSpan.FromMilliseconds(Beat));
            await server.UntilAsync(() => tunnel.Entered > entered || server.Keeper.PhoneCount == 0, what: "the answer on its way");
            server.Knobs.Move(Beat);
            if (i > 1) await server.UntilAsync(() => phone.HeardAt == server.Knobs.Now || server.Keeper.PhoneCount == 0, what: "the answer before it");
            Assert.True(server.Keeper.PhoneCount == 1, $"cut after {i} questions");
        }
        Assert.Same(phone, Assert.Single(server.Keeper.Phones));
        Assert.Equal((false, null), (phone.IsGone, phone.ClosedFor));

        async Task PassUntilAsync(Task what)
        {
            await server.UntilAsync(() =>
            {
                server.Knobs.Move(10);
                return what.IsCompleted;
            }, what: "the way there and back");
            await what;
        }
    }

    /// <summary>
    /// The app stood still in the lobby for 70 seconds, longer than a seat waits, and its line was alive. Now the player comes with another phone and we cut the old one: the seat counts from the line, or it
    /// would be gone at once. Auto would count from the app.
    /// </summary>
    [Fact]
    public async Task TheSeatCountsFromTheLineAndAutoFromTheApp()
    {
        await using var server = await RoomServer.StartAsync(postgres, AsShipped);
        var app = new AppThread();
        var ann = await (await server.PlayerAsync(connected: false)).ConnectAsync(app: app);
        var bob = await server.PlayerAsync();
        await server.RoomAsync("r_tough", bob, ann);
        await BeatAsync(server, ann, bob);
        app.Freeze();
        var (phone, last) = (PhoneOf(server, ann)!, server.Knobs.Now);
        for (var i = 0; i < 70; i++)
        {
            await BeatAsync(server, bob);
            await server.UntilAsync(() => phone.LineAt == server.Knobs.Now || phone.IsGone, what: "the own beat of the phone");
        }
        var line = server.Knobs.Now;
        await using var _ = new Closing(await ann.OtherPhone().ConnectAsync());
        await server.UntilAsync(() => phone.IsGone && bob.Room!.Seats.Any(seat => !seat.Here), what: "the old connection is ended");
        Assert.Equal((RoomsErrorCodes.OtherPhone, line, last), (phone.ClosedFor, phone.GoneAt, phone.AppGoneAt));
        await server.PassAsync(50_000);
        Assert.Equal(2, server.Room(bob)!.Seats.Count);
        await server.PassAsync(10_100);
        Assert.Single(server.Room(bob)!.Seats);
    }

    /// <summary>It is given up after 10 seconds, and not before. Its seat runs out as long after its last sign of life as that of one that hangs up.</summary>
    [Fact]
    public async Task APhoneThatIsReallyGoneFreesItsSeat()
    {
        await using var server = await RoomServer.StartAsync(postgres, AsShipped);
        var bob = await server.PlayerAsync();
        var (ann, tunnel) = await InTunnelAsync(server);
        await server.RoomAsync("r_tough", bob, ann);
        await BeatAsync(server, ann, bob);
        var (phone, last) = (PhoneOf(server, ann)!, server.Knobs.Now);
        tunnel.IsDark = true;
        server.Phones.TryRemove(ann, out _);
        for (var i = 0; i < 9; i++) await BeatAsync(server, bob);
        Assert.Equal((2, false), (server.Keeper.PhoneCount, phone.IsGone));
        Assert.All(bob.Room!.Seats, seat => Assert.True(seat.Here));
        await BeatAsync(server, bob);
        await server.UntilAsync(() => server.IsAfterOneMore(() => server.Keeper.PhoneCount == 1) && bob.Room!.Seats.Any(seat => !seat.Here), what: "it is given up");
        Assert.Equal((true, last, null), (phone.IsGone, phone.GoneAt, phone.ClosedFor));
        for (var i = 10; i < 59; i++) await BeatAsync(server, bob);
        Assert.Equal(2, server.Room(bob)!.Seats.Count);
        await BeatAsync(server, bob);
        await server.PassAsync(100);
        Assert.Single(server.Room(bob)!.Seats);
        Assert.Null(server.Room(ann));
    }

    /// <summary>A phone that lost patience first comes over a new connection. The old one does not give it more time than its last sign of life.</summary>
    [Fact]
    public async Task ANewConnectionDoesNotBeginTheThreeSecondsAnew()
    {
        await using var server = await RoomServer.StartAsync(postgres, AsShipped);
        var (ann, bob, tunnel) = await FightAsync(server);
        var from = await EnterAsync(server, ann, bob, tunnel);
        await BeatAsync(server, bob);
        await BeatAsync(server, bob);
        await using var _ = new Closing(await ann.OtherPhone().ConnectAsync()); // it never joins
        server.Phones.Clear();
        server.Phones[bob] = 0;
        await server.UntilAsync(() => !bob.Room!.Seats[0].Here, what: "the old connection is ended");
        await server.PassAsync(1_100);
        Assert.InRange(bob.Inputs.First(input => input.PlayerSlot == ann.Room!.You && input.Tick > from).Tick - from, 85, 97);
    }

    [Theory]
    [InlineData("Rooms:PhoneSilentMs", "2999")]
    [InlineData("Rooms:HeartbeatMs", "3334")]
    public async Task ALimitThatNoPhoneCanKeepStopsTheStart(string name, string value)
    {
        var database = await postgres.NewDatabaseAsync();
        var why = await Assert.ThrowsAnyAsync<Exception>(() => TestServer.StartAsync(database, RoomServer.Content, (name, value)));
        Assert.Contains("Rooms:PhoneSilentMs must be", why.GetBaseException().Message, StringComparison.Ordinal);
    }

    /// <summary>In a fight that does not end, and ann plays skills by hand.</summary>
    private static async Task<(RoomPlayer Ann, RoomPlayer Bob, Tunnel Tunnel)> FightAsync(RoomServer server)
    {
        var (ann, tunnel) = await InTunnelAsync(server);
        var bob = await server.PlayerAsync();
        await PlayAsync(server, ann, bob);
        return (ann, bob, tunnel);
    }

    private static async Task PlayAsync(RoomServer server, RoomPlayer ann, RoomPlayer bob)
    {
        await server.RoomAsync("r_tough", ann, bob);
        await server.ReadyAsync(ann, bob);
        for (var i = 0; i < 3; i++) await BeatAsync(server, ann, bob);
        await server.PassAsync(100);
        await server.UntilAsync(() => ann.Fight is not null && bob.Fight is not null, what: "the fight");
        await ann.DoAsync(hub => hub.Tap(AutoTap(ann, AutoSlot.Skill, AutoMode.Off)));
        await server.PassAsync(200);
    }

    private static async Task<(RoomPlayer Player, Tunnel Tunnel)> InTunnelAsync(RoomServer server)
    {
        var tunnel = new Tunnel(() => server.Knobs.Now);
        return (await (await server.PlayerAsync(connected: false)).ConnectAsync(tunnel), tunnel);
    }

    /// <summary>Right after both were heard.</summary>
    /// <returns>The tick of this moment.</returns>
    private static async Task<int> EnterAsync(RoomServer server, RoomPlayer ann, RoomPlayer bob, Tunnel tunnel)
    {
        await BeatAsync(server, ann, bob);
        tunnel.IsDark = true;
        server.Phones.TryRemove(ann, out _); // nobody waits for what it shows
        return server.Room(bob)!.Fight!.Tick;
    }

    /// <summary>A second goes by, the server asks everybody, and those who can answer have done so.</summary>
    private static async Task BeatAsync(RoomServer server, params RoomPlayer[] there)
    {
        await server.PassAsync(Beat);
        server.Knobs.Beats.Advance(TimeSpan.FromMilliseconds(Beat));
        await server.UntilAsync(() => there.All(one => PhoneOf(server, one)?.HeardAt == server.Knobs.Now), what: "the answers");
    }

    private static RoomPhone? PhoneOf(RoomServer server, RoomPlayer player) => server.Keeper.Phones.SingleOrDefault(phone => phone.Player == player.Id);

    private static AutoMode ModeOf(RoomPlayer on, RoomPlayer of, AutoSlot slot) =>
        on.Battle!.State.Units.First(unit => unit.Setup.PlayerSlot == of.Room!.You).Auto[slot];

    private static RoomTapRequest AutoTap(RoomPlayer player, AutoSlot slot, AutoMode mode) => player.NewTap(InputAction.SetAuto, target: BattleInput.SetAuto(0, 0, 0, slot, mode).TargetSlot);

    private sealed class Closing(RoomPlayer phone) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() => await phone.Hub.DisposeAsync();
    }
}
