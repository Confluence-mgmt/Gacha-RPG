using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Game.BattleView;
using Game.Contracts;
using Game.Net;
using Game.RoomScreens;
using Game.Server.Rooms;
using Game.Server.Tests;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Rooms;
using Game.Sim;
using Game.Sim.FromConfig;
using Grpc.Core;
using Grpc.Net.Client;
using Npgsql;

namespace Game.Client.ServerTests;

/// <summary>What FakeRooms only claims: the rooms of the app against the real server, over a real connection.</summary>
[Collection(RealServer.Name)]
public sealed partial class RealRoomTests(PostgresFixture postgres)
{
    /// <summary>Two players, one room, one fight to its result. One of them leaves the lobby and comes back, and loses the line in the fight.</summary>
    [Fact]
    public async Task TwoPlayersFightTogether()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false));
        await OneThread.RunAsync(async () =>
        {
            await using var one = await App.StartAsync(server, ann);
            await using var two = await App.StartAsync(server, bob);
            Assert.False(await one.Session.OpenAsync());
            Assert.False(await two.Session.OpenAsync());

            await one.DoAsync(s => s.CreateAsync("r_rats", RoomKind.Code));
            await one.UntilAsync(() => one.Session.Room != null, "the room");
            var code = one.Session.Room!.Code;
            Assert.True(one.Session.IsHost);
            Assert.Equal(RoomsErrorCodes.NoRoom, (await two.Session.JoinAsync(code == "222222" ? "333333" : "222222"))!.Refused);
            await two.DoAsync(s => s.JoinAsync(code));
            await one.UntilAsync(() => one.Session.Room!.Seats.Length == 2, "both sit there", two);

            // He goes for good, and the code lets him in again: with a new session, as the page does it.
            await two.Session.LeaveAsync();
            await one.UntilAsync(() => one.Session.Room!.Seats.Length == 1, "he is gone");
            two.Anew();
            Assert.False(await two.Session.OpenAsync());
            await two.DoAsync(s => s.JoinAsync(code.ToLowerInvariant()));
            await one.UntilAsync(() => one.Session.Room!.Seats.Length == 2 && two.Session.Room != null, "he is back", two);
            Assert.False(two.Session.IsHost);

            await two.DoAsync(s => s.SayAsync(12));
            await one.UntilAsync(() => one.Session.Phrases.Any(p => p.Phrase == 12 && p.Seat == two.Session.Room!.You), "the word", two);

            await one.DoAsync(s => s.ChooseAsync(ann.Units));
            await two.DoAsync(s => s.ChooseAsync(bob.Units));
            await ReadyAsync(one, two);
            await ReadyAsync(two, one);
            await one.UntilAsync(() => one.Session.Room!.Stage == RoomStage.Countdown, "the countdown", two);
            Assert.True(one.Session.StartsInMs > 0);
            await one.UntilAsync(() => one.Session.Fight != null && two.Session.Fight != null, "the fight", two, playing: true);
            Assert.Equal(RoomServer.FullEnergy - RoomServer.Energy, await ann.EnergyAsync());
            Assert.Equal(RoomServer.FullEnergy, await bob.EnergyAsync());

            // The line breaks. The fight goes on, and he finds his seat and the whole fight from its beginning.
            await one.UntilAsync(() => two.Session.Fight!.Tick > 30, "the first second", two, playing: true);
            await AwayAndBackAsync(one, two);

            RoomFight? last = null;
            await one.UntilAsync(() =>
            {
                last = two.Session.Fight ?? last;
                return one.Session.Reward != null && two.Session.Reward != null;
            }, "the rewards", two, playing: true);
            Assert.All(new[] { one, two }, app =>
            {
                Assert.Equal((RoomOutcome.Won, last!.Info.Fight), (app.Session.Result!.Outcome, app.Session.Result.Fight));
                Assert.Equal(RoomOutcome.Won, app.Session.Reward!.Outcome);
                Assert.Contains(app.Session.Reward.Loot!.Own, drop => drop.Id == "ma_tooth");
            });
            Assert.Equal((last!.Hash!.Value.Hash, true), Played(server, last));

            await one.DoAsync(s => s.AgainAsync());
            await one.UntilAsync(() => two.Session.Room!.Stage == RoomStage.Lobby, "the lobby again", two);
            Assert.Null(two.Session.Fight);
            Assert.NotNull(two.Session.Reward); // he still reads
        });
    }

    /// <summary>What the player sees is the server's fight, to its last blow: with taps, over a line that breaks, and without a word about a difference.</summary>
    [Fact]
    public async Task TheViewPlaysTheFightOfTheServer()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false));
        var reports = new List<Exception>();
        await OneThread.RunAsync(async () =>
        {
            await using var one = await App.StartAsync(server, ann);
            await using var two = await App.StartAsync(server, bob);
            await one.Session.OpenAsync();
            await two.Session.OpenAsync();
            await one.DoAsync(s => s.CreateAsync("r_rats", RoomKind.Code));
            await one.UntilAsync(() => one.Session.Room != null, "the room");
            await two.DoAsync(s => s.JoinAsync(one.Session.Room!.Code));
            await one.UntilAsync(() => one.Session.Room!.Seats.Length == 2 && two.Session.Room != null, "both sit there", two);
            await one.DoAsync(s => s.ChooseAsync(ann.Units));
            await two.DoAsync(s => s.ChooseAsync(bob.Units));
            await ReadyAsync(one, two);
            await ReadyAsync(two, one);
            await one.UntilAsync(() => one.Session.Fight != null && two.Session.Fight != null, "the fight", two, playing: true);

            var config = BattleSamples.Load(server.Played);
            if (RoomFights.Order(two.Session, config, reports.Add) is not { } made) throw new InvalidOperationException("another start: " + string.Join("\n", reports));
            var fight = two.Shows = made.Order.Start(config);
            var me = two.Session.Room!.You;
            Assert.Equal(me, made.Order.Player);
            fight.Press(BattleInput.SetAuto(0, me, 0, AutoSlot.Skill, AutoMode.Off));
            await one.UntilAsync(() => fight.Inputs.Any(i => i.Action == InputAction.SetAuto && i.PlayerSlot == me), "the tap", two, playing: true);

            await AwayAndBackAsync(one, two);
            var last = two.Session.Fight!;
            await one.UntilAsync(() =>
            {
                last = two.Session.Fight ?? last;
                return fight.IsOver && one.Session.Reward != null;
            }, "the last blow", two, playing: true);
            two.Shows = null;
            Assert.Empty(reports);
            Assert.Null(made.Source.WrongSince);
            Assert.Equal((last.Hash!.Value.Tick, last.Hash.Value.Hash), (fight.State.Tick, fight.Hash));
            Assert.Equal(BattleOutcome.Victory, fight.State.Outcome);
            await one.UntilAsync(() => two.Session.Reward != null, "his reward", two, playing: true);
        });
    }

    /// <summary>
    /// He comes back when the last blow has fallen. Before the end is saved he gets the whole fight, and no hash with it: he sees it to its end,
    /// and hears the rest. After that nobody tells him the fight again: the view leads back to the room, and the server says what he got.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhoComesBackAfterTheLastBlowMissesNothing(bool isSaved)
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false));
        var reports = new List<Exception>();
        await OneThread.RunAsync(async () =>
        {
            await using var one = await App.StartAsync(server, ann);
            await using var two = await App.StartAsync(server, bob);
            await one.Session.OpenAsync();
            await two.Session.OpenAsync();
            await one.DoAsync(s => s.CreateAsync("r_rats", RoomKind.Code));
            await one.UntilAsync(() => one.Session.Room != null, "the room");
            await two.DoAsync(s => s.JoinAsync(one.Session.Room!.Code));
            await one.UntilAsync(() => one.Session.Room!.Seats.Length == 2 && two.Session.Room != null, "both sit there", two);
            await one.DoAsync(s => s.ChooseAsync(ann.Units));
            await two.DoAsync(s => s.ChooseAsync(bob.Units));
            await ReadyAsync(one, two);
            await ReadyAsync(two, one);
            await one.UntilAsync(() => one.Session.Fight != null && two.Session.Fight != null, "the fight", two, playing: true);

            var config = BattleSamples.Load(server.Played);
            var (order, source) = RoomFights.Order(two.Session, config, reports.Add)!.Value;
            var isLedAway = false;
            source.Over += () => isLedAway = true;
            var fight = two.Shows = order.Start(config);

            await using var database = new NpgsqlConnection(server.Server.Database);
            await database.OpenAsync();
            await using var held = await database.BeginTransactionAsync();
            if (!isSaved)
            {
                // Whoever saves the end has to wait for this one.
                await using var hold = new NpgsqlCommand("SELECT 1 FROM room_fights FOR UPDATE", database, held);
                Assert.Equal(1, await hold.ExecuteScalarAsync());
            }
            var before = two.Session.Fight!;
            two.Session.HangUp();
            var room = server.Room(ann)!;
            // No picture of his meanwhile, so he does not come back sooner.
            await one.UntilAsync(() =>
            {
                lock (room.Gate) return room.Fight is not { IsOver: false };
            }, "the last blow at the server", playing: true);
            if (isSaved) await one.UntilAsync(() => one.Session.Reward != null, "it is saved");
            await one.UntilAsync(() => two.Session.Line == RoomLine.Open && (isSaved ? two.Session.Room!.Stage == RoomStage.Results : two.Session.Fight != before), "he is back", two);

            var end = one.Session.Fight!.Hash!.Value;
            if (isSaved)
            {
                await one.UntilAsync(() => isLedAway, "the way to the room", two);
                Assert.Null(two.Session.Result);
                LastRoomFight? last = null;
                await one.UntilAsync(() => last is { RewardComes: false }, "what he got", two, ask: async () => last = (await two.Connection.Service<IRoomService>().GetLastRoomFight()).Last);
                Assert.Equal((before.Info.Fight, RoomOutcome.Won), (last!.Fight, last.Outcome));
                Assert.Contains(last.Reward!.Loot!.Own, drop => drop.Id == "ma_tooth");
            }
            else
            {
                Assert.Equal((before.Info.Fight, end.Tick, null), (two.Session.Fight!.Info.Fight, two.Session.Fight.Tick, two.Session.Fight.Hash));
                Assert.Null(two.Session.Result);
                await held.CommitAsync();
                await one.UntilAsync(() => fight.IsOver && two.Session.Reward != null, "the last blow and the reward", two, playing: true);
                Assert.Equal(end, (fight.State.Tick, fight.Hash));
                Assert.NotNull(two.Session.Result);
                Assert.Equal((before.Info.Fight, RoomOutcome.Won), (two.Session.Result.Fight, two.Session.Result.Outcome));
                Assert.False(isLedAway); // the view ends by itself
            }
            Assert.Empty(reports);
        });
    }

    /// <summary>The session of the app is over, as after hours. Before a live connection it is renewed, and the seat is still his.</summary>
    [Fact]
    public async Task AnOldSessionFindsItsRoomAgain()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync(connected: false);
        await OneThread.RunAsync(async () =>
        {
            await using var one = await App.StartAsync(server, ann);
            Assert.False(await one.Session.OpenAsync());
            await one.DoAsync(s => s.CreateAsync("r_rats", RoomKind.Friends));
            await one.UntilAsync(() => one.Session.Room != null, "the room");
            var code = one.Session.Room!.Code;

            await using var other = await App.StartAsync(server, ann); // signs in, and that ends the session of the first
            await server.RunJobAsync();
            await one.UntilAsync(() => one.Session.Line == RoomLine.Closed, "it is told");
            Assert.Contains(one.Session.Closed, new[] { RoomsErrorCodes.OtherPhone, ErrorCodes.NotLoggedIn });
            one.Session.TryNow();
            await one.UntilAsync(() => one.Session.Line == RoomLine.Open, "it goes on here");
            Assert.Equal(code, one.Session.Room!.Code);
            Assert.True(one.Session.You!.Here);
        });
    }

    /// <summary>He leaves a fight while his line is gone. The server hears it as soon as there is one again, and no door leads him back.</summary>
    [Fact]
    public async Task ALeaveWithoutALineArrives()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var (ann, bob) = (await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false));
        await OneThread.RunAsync(async () =>
        {
            await using var one = await App.StartAsync(server, ann);
            await using var two = await App.StartAsync(server, bob);
            await one.Session.OpenAsync();
            await two.Session.OpenAsync();
            await one.DoAsync(s => s.CreateAsync("r_tough", RoomKind.Code));
            await one.UntilAsync(() => one.Session.Room != null, "the room");
            await two.DoAsync(s => s.JoinAsync(one.Session.Room!.Code));
            await one.UntilAsync(() => one.Session.Room!.Seats.Length == 2 && two.Session.Room != null, "both sit there", two);
            await one.DoAsync(s => s.ChooseAsync(ann.Units));
            await two.DoAsync(s => s.ChooseAsync(bob.Units));
            await ReadyAsync(one, two);
            await ReadyAsync(two, one);
            await one.UntilAsync(() => one.Session.Fight != null && two.Session.Fight != null, "the fight", two, playing: true);

            two.Session.HangUp();
            await two.Session.LeaveAsync();
            Assert.True(Goodbye.IsOpen);
            await one.UntilAsync(() => !Goodbye.IsOpen, "it is said", playing: true);
            two.Anew();
            Assert.False(await two.Session.OpenAsync());
            // The server's rule: no other room before that fight is over.
            Assert.Equal(RoomsErrorCodes.InAnotherRoom, (await two.Session.CreateAsync("r_rats", RoomKind.Code))!.Refused);
            var room = server.Room(ann)!;
            lock (room.Gate) Assert.True(room.SeatOf(bob.Id)!.Left);
            Assert.Equal(RoomStage.Fighting, one.Session.Room!.Stage);
        });
    }

    /// <summary>
    /// Not a word comes any more, and nobody hangs up: a tunnel. The phone has to find it out by itself. With the times of the app that is its
    /// connection, after about 7 seconds (NetTimes), sooner than the server gives the seat's line up. Without them it is the room's own
    /// question (Hubs.Patience). In real time.
    /// </summary>
    [Theory]
    [InlineData(true, 3, 9.5)]
    [InlineData(false, 9, 30)]
    public async Task ASilentLineIsFoundOut(bool asTheApp, double from, double to)
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync(connected: false);
        using var tunnel = new Tunnel(new Uri(server.Address));
        await OneThread.RunAsync(async () =>
        {
            await using var one = await App.StartAsync(server, ann, tunnel.Address, asTheApp);
            await one.Session.OpenAsync();
            await one.DoAsync(s => s.CreateAsync("r_rats", RoomKind.Code));
            await one.UntilAsync(() => one.Session.Room != null, "the room");
            tunnel.IsShut = true;
            var began = Stopwatch.GetTimestamp();
            await one.UntilAsync(() => one.Session.Line == RoomLine.Lost, "the phone finds out");
            var took = Stopwatch.GetElapsedTime(began);
            Assert.InRange(took.TotalSeconds, from, to);
        });
    }

    /// <summary>Everything between phone and server goes through here, until it is shut. Both keep their connection.</summary>
    private sealed class Tunnel : IDisposable
    {
        private readonly TcpListener _in = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();

        public Tunnel(Uri to)
        {
            _in.Start();
            Address = $"http://127.0.0.1:{((IPEndPoint)_in.LocalEndpoint).Port}";
            _ = TakeAsync(to);
        }

        public string Address { get; }
        public volatile bool IsShut;

        private async Task TakeAsync(Uri to)
        {
            while (!_stop.IsCancellationRequested)
            {
                var phone = await _in.AcceptTcpClientAsync(_stop.Token);
                var server = new TcpClient();
                await server.ConnectAsync(to.Host, to.Port, _stop.Token);
                _ = PumpAsync(phone, server);
                _ = PumpAsync(server, phone);
            }
        }

        private async Task PumpAsync(TcpClient from, TcpClient to)
        {
            using (from)
            {
                var bytes = new byte[16_384];
                while (await from.GetStream().ReadAsync(bytes, _stop.Token) is > 0 and var count)
                    if (!IsShut) await to.GetStream().WriteAsync(bytes.AsMemory(0, count), _stop.Token);
            }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _in.Stop();
            _stop.Dispose();
        }
    }

    /// <summary>
    /// His line breaks, the fight goes on for a second without him, and he comes back into the middle of it. The way back takes real time, so the
    /// clock of the rooms stands meanwhile: else the fight could be over first (WhoComesBackAfterTheLastBlowMissesNothing).
    /// </summary>
    private static async Task AwayAndBackAsync(App one, App two)
    {
        var before = two.Session.Fight!;
        two.Session.HangUp();
        Assert.Equal(RoomLine.Lost, two.Session.Line);
        await one.UntilAsync(() => one.Session.Fight!.Tick > before.Tick + 30, "a second without him", playing: true);
        await one.UntilAsync(() => two.Session.Line == RoomLine.Open && two.Session.Fight != before, "back in the fight", two);
        Assert.Equal(before.Info.Fight, two.Session.Fight!.Info.Fight);
        Assert.True(two.Session.Fight.Info.Tick > before.Tick + 30);
        Assert.Null(one.Session.Result);
    }

    private static async Task ReadyAsync(App app, App other)
    {
        // Who has not seen the newest room is asked again, as a player would be.
        await app.UntilAsync(() => app.Session.Room!.Version == other.Session.Room!.Version && app.Session.You!.Units.Length > 0, "the same room", other);
        await app.DoAsync(s => s.ReadyAsync(true));
    }

    /// <summary>All that a view needs is in the session: the fight played from it alone has the server's own fingerprint.</summary>
    private static (ulong Hash, bool SameBeginning) Played(RoomServer server, RoomFight fight)
    {
        var info = fight.Info;
        var rules = RulesFromConfig.Make(BattleSamples.Load(server.Played));
        rules = rules with { Flow = rules.Flow with { ArtsChainTicks = info.ArtsChain.Ticks, ArtsChainStepBp = info.ArtsChain.StepBp, ArtsChainMaxBp = info.ArtsChain.MostBp } };
        var setup = BattleSamples.Begin(server.Played, new() { Stage = info.Stage, Seed = info.Seed, Units = info.Units }).Setup;
        var battle = Battle.Create(rules, setup, info.Seed);
        // A battle that is over does not go on: with another end than the server's this has to be red, and not to wait for ever.
        while (battle.State.Tick < fight.Hash!.Value.Tick && battle.State.Outcome == BattleOutcome.Running)
            battle.Step([.. fight.Inputs.Where(i => i.Tick == battle.State.Tick + 1).Select(i => new BattleInput(i.Tick, i.PlayerSlot, i.UnitSlot, (InputAction)i.Action, i.Target))]);
        return (battle.StateHash(), BattleFingerprint.Of(rules, setup, info.Seed) == info.StartHash);
    }

    /// <summary>One phone with the net code of the app, signed in.</summary>
    private sealed class App : IAsyncDisposable
    {
        private readonly RoomServer _server;
        private readonly RoomPlayer _player;
        private readonly GrpcChannel _channel;
        private readonly GameConnection _connection;
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "game-rooms-" + Guid.NewGuid().ToString("N"));
        private long _ticked = Stopwatch.GetTimestamp();

        private App(RoomServer server, RoomPlayer player, string address, bool pings)
        {
            (_server, _player) = (server, player);
            var handler = new SocketsHttpHandler { UseProxy = false };
            if (pings) (handler.KeepAlivePingDelay, handler.KeepAlivePingTimeout) = (NetTimes.Ping, NetTimes.PingAnswer); // as GameNet does it
            _channel = GrpcChannel.ForAddress(address, new() { HttpHandler = handler, DisposeHttpClient = true });
            static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            _connection = new(_channel.CreateCallInvoker(), new(Path.Combine(_folder, "waiting"), "1.0", NowMs, _ => { }), NowMs);
            Session = new(_connection);
        }

        public RoomSession Session { get; private set; }

        public GameConnection Connection => _connection;

        /// <summary>The Battle scene is open with this.</summary>
        public Fight? Shows { get; set; }

        public static async Task<App> StartAsync(RoomServer server, RoomPlayer player, string? address = null, bool pings = false)
        {
            var app = new App(server, player, address ?? server.Address, pings);
            await app._connection.LoginAsync(player.Account.Secret);
            return app;
        }

        public void Anew() => Session = new(_connection);

        /// <summary>Must work. On a busy machine the line may break in between; then the session comes back by itself, and it is asked again.</summary>
        public async Task DoAsync(Func<RoomSession, Task<RoomAnswer?>> ask)
        {
            for (var tries = 0; tries < 5; tries++)
            {
                await UntilAsync(() => Session.Line == RoomLine.Open, "a line");
                if (await ask(Session) is not { } answer) continue;
                Assert.Null(answer.Refused);
                return;
            }
            Assert.Fail("The line broke five times.");
        }

        /// <summary>The pictures of the app go on, and the clock of the rooms if something is to be played.</summary>
        /// <param name="ask">Each time anew, before it looks.</param>
        public async Task UntilAsync(Func<bool> done, string what, App? other = null, bool playing = false, Func<Task>? ask = null)
        {
            var began = Stopwatch.GetTimestamp();
            while (true)
            {
                Picture();
                other?.Picture();
                if (ask != null) await ask();
                if (done()) return;
                if (Stopwatch.GetElapsedTime(began) > TimeSpan.FromSeconds(60)) Assert.Fail($"It never came: {what}. Line {Session.Line} {Session.Closed}, room {Session.Room?.Stage}");
                if (playing && !HoldsTheClock() && other?.HoldsTheClock() != true) await _server.PassAsync(99);
                else _server.Knobs.Loop.Tick();
                await Task.Delay(2);
            }
        }

        /// <summary>
        /// As RoomServer.PassAsync and UntilAsync do it: the clock waits until whoever has a line has heard the newest ticks, and stands when the
        /// end is saved. How fast this machine is must not decide how far the fight is, nor whose seat runs out.
        /// </summary>
        private bool HoldsTheClock()
        {
            if (Session.Line != RoomLine.Open || _server.Room(_player) is not { } room) return false;
            lock (room.Gate)
            {
                if (room.Phase == RoomPhase.Results) return true;
                if (room.Phase != RoomPhase.Fighting || room.Fight is not { IsOver: false } fight) return false;
                return !(Session.Fight is { } mine && mine.Info.Fight == room.Order!.FightId && mine.Tick >= fight.Tick - 2); // the server may keep two for the next message
            }
        }

        private void Picture()
        {
            var now = Stopwatch.GetTimestamp();
            var ms = (float)Stopwatch.GetElapsedTime(_ticked, now).TotalMilliseconds;
            if (Shows != null) Shows.Pass(.1f); // it takes the session along. The clock of the rooms goes 99 ms for each picture
            else Session.Tick(ms);
            _ticked = now;
        }

        public async ValueTask DisposeAsync()
        {
            await Session.LeaveAsync(gives: false);
            _channel.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }
    }

    /// <summary>Unity's main thread: everything of the app comes back to it.</summary>
    internal sealed class OneThread : SynchronizationContext
    {
        private readonly BlockingCollection<(SendOrPostCallback What, object? With)> _next = [];

        public override void Post(SendOrPostCallback d, object? state) => _next.Add((d, state));

        public static Task RunAsync(Func<Task> work) => Task.Factory.StartNew(() =>
        {
            var one = new OneThread();
            SetSynchronizationContext(one);
            var all = work();
            all.ContinueWith(_ => one.Post(_ => { }, null), TaskScheduler.Default);
            while (!all.IsCompleted)
            {
                var (what, with) = one._next.Take();
                what(with);
            }
            all.GetAwaiter().GetResult();
        }, default, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }
}
