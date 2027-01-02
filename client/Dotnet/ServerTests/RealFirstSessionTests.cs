using System.Collections.Concurrent;
using System.Globalization;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Boot;
using Game.Config;
using Game.Contracts;
using Game.FirstSession;
using Game.Home;
using Game.Menu;
using Game.Net;
using Game.Net.Tests;
using Game.Quests;
using Game.Results;
using Game.Server.Hosting;
using Game.Server.Tests;
using Game.Story;
using Game.Strings;
using Game.SummonScreens;
using Game.UiKit;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace Game.Client.ServerTests;

/// <summary>What SessionServer only claims: a new player walks through the whole first session on the real pages, against the real server with /config as it is.</summary>
[Collection(RealServer.Name)]
public sealed class RealFirstSessionTests(PostgresFixture postgres, ITestOutputHelper output)
{
    /// <summary>What a person needs before a tap, on top of what the app takes: reading and deciding. A guess, only 5 new people can measure it.</summary>
    private const float Reads = 4, Chooses = 25;

    [Fact]
    public async Task TheWholeWay()
    {
        var repo = Repo();
        var log = new Faults();
        var database = await postgres.NewDatabaseAsync();
        await using var server = ServerApp.Build([], builder =>
        {
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [ServerApp.DatabaseVariable] = database, ["Game:ConfigFolder"] = Path.Combine(repo, "config"), ["Game:CallsPerSecondPerPlayer"] = "1000" }); // eight minutes pass here in seconds
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Logging.AddProvider(log);
        });
        ServerApp.Migrate(server);
        await server.StartAsync();
        var address = server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        // One thread for the app, as Unity has it.
        try { await Task.Factory.StartNew(() => new Walk(repo, address, database, output).Go(), TaskCreationOptions.LongRunning); }
        finally
        {
            await server.StopAsync();
            foreach (var fault in log.Said) output.WriteLine(fault);
        }
        // What this test leaves out on purpose, it says at its start.
        Assert.DoesNotContain(log.Said, said => !said.Contains("The config does not have") && !said.Contains("CountryHeader"));
    }

    private static string Repo()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "strings/text.en.json"))) folder = folder.Parent!;
        return folder.FullName;
    }

    /// <summary>What the server writes down as an error.</summary>
    private sealed class Faults : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Said { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) Said.Enqueue(formatter(state, exception) + " " + exception);
        }

        public void Dispose() { }
    }

    private sealed class Walk(string repo, string address, string database, ITestOutputHelper output) : SynchronizationContext, IMenuGlass
    {
        private readonly BlockingCollection<(SendOrPostCallback, object?)> _queue = [];
        private readonly List<Screen> _screens = [];
        private readonly List<Exception> _faults = [];
        private readonly List<FightOrder> _opened = [];
        private readonly List<(string Step, float Seconds)> _times = [];
        private MenuDesk _desk = null!;
        private float _seconds;

        public Look Look { get; } = Look.Parse(Look.Plain, File.ReadAllText(Path.Combine(repo, "client/Assets/Art/UiKit/Resources/Looks/Plain/look.json")));

        public float Width => 1080;
        public float High => 2340;

        public override void Post(SendOrPostCallback d, object? state) => _queue.Add((d, state));

        IMenuScreen IMenuGlass.Open(ScreenLayout layout, Way way, int layer)
        {
            var screen = new Screen(layout, layer);
            _screens.Add(screen);
            return screen;
        }

        public void Go()
        {
            SetSynchronizationContext(this);
            var folder = Path.Combine(Path.GetTempPath(), "first-session-" + Guid.NewGuid().ToString("N"));
            var before = (QuestFight.Open, QuestFight.Result, MenuPlaces.First, AfterTheFight.Keeper, Opening.Open, Opening.Read, SessionPlaces.Memory);
            using var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
            var places = MenuPlaces.Only([.. HomePlaces.All(), .. QuestPlaces.All(), .. SessionPlaces.All()]);
            try
            {
                Func<long> now = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var net = new GameConnection(channel.CreateCallInvoker(), new WaitingRequests(Path.Combine(folder, "waiting"), "1.0", now, _ => { }), now, (_, _) => Task.CompletedTask);
                QuestFight.Open = Opening.Open = order => { _opened.Add(order); return true; };
                (QuestFight.Result, MenuPlaces.First) = (AfterTheFight.Waiting, AfterTheFight.First);
                AfterTheFight.Keeper = new ResultKeeper(Path.Combine(folder, "result"), _ => { });
                AfterTheFight.AppVersion = "1.0";
                SessionPlaces.Memory = new SessionMemory(Path.Combine(folder, "first-session"), () => SignIn.Player, _ => { });
                Opening.Read = () => File.ReadAllTextAsync(Path.Combine(repo, OpeningFile.Path));
                var scenes = new StageScenes(() => File.ReadAllTextAsync(Path.Combine(repo, StoryFile.Path)), new StoryMemory(Path.Combine(folder, "story"), () => SignIn.Player, _ => { }), _ => true, _faults.Add);
                (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = (scenes.Tick, scenes.ReadAgain);
                HomePage.Session = SessionPlaces.Runs;

                var flow = new StartFlow(new DeviceAccount(new FakeSecretStore(), Path.Combine(folder, "account.txt"), _ => { }), net, _faults.Add);
                Wait(flow.RunAsync());
                Assert.Equal(StartStep.AgeQuestion, flow.Step);
                foreach (var tap in new[] { "month-1", "next", "year-1", "year-9", "year-9", "year-8", "next", "send" }) Wait(flow.TapAgeAsync(tap));
                Assert.Equal(StartStep.Ready, flow.Step);
                Took("Start, age question", 20); // a person types it: a guess too

                var words = WordFiles.LoadAsync(WordFiles.In(repo), f => Task.FromResult(File.ReadAllText(Path.Combine(repo, f))), id => throw new InvalidOperationException(id)).Result;
                var config = ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(repo, "config")));
                var way = new MenuWay();
                MenuDesk Desk() => _desk = new MenuDesk(this, new PlayerStore(net), net, words, config, () => DateTimeOffset.UtcNow, way, _faults.Add);
                void Fight(string step)
                {
                    var order = _opened[^1];
                    _desk.End();
                    _screens.Clear();
                    var fight = order.Start(config);
                    var opening = order.Stage == "fire_giant_advanced";
                    var tally = new Tally(fight);
                    // Alone only the basic attack hits the giant: there the button of OpeningLessons helps. OpeningFightTests measures that fight, with its lessons: 35 to 65 s.
                    // The first three are led by hand (T-266): every half second he taps the next card. Whatever cannot be done the sim leaves.
                    for (var i = 0; i < 6000 && !fight.IsOver && !opening; i++)
                    {
                        if (i % 5 == 0)
                        {
                            var unit = fight.Figures[i / 5 % order.Party.Count].Unit;
                            fight.Press(new Sim.BattleInput(0, unit.Setup.PlayerSlot, unit.Setup.UnitSlot, Readiness.ArtsLevel(unit) > 0 ? Sim.InputAction.Arts : Sim.InputAction.Skill));
                        }
                        fight.Pass(.1f);
                        _seconds += .1f;
                    }
                    // Here it took a moment, and the server takes no end that comes sooner than the fight can have lasted: as if it had begun a minute earlier.
                    if (!opening) Wait(PostgresFixture.ExecuteAsync(database, "ALTER TABLE battles DISABLE TRIGGER guard_battle; UPDATE battles SET started_at = started_at - interval '60 seconds' WHERE ended_at IS NULL; ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle"));
                    Assert.True(opening || fight.State.Outcome == Sim.BattleOutcome.Victory, step + " is lost");
                    foreach (var phase in new[] { EndPhase.Standing, EndPhase.Results })
                        if (!Opening.Ended(order, fight, phase)) AfterTheFight.Ended(order, fight, tally, phase);
                    _seconds += (opening ? 45 : 0) + 7; // the last blow, the word, the dark: EndFlow
                    Desk().Start();
                    Until(() => _desk.Player.Loaded, "back from " + step);
                }
                void Result()
                {
                    for (var i = 0; i < 40 && _desk.Page is EndPage; i++)
                    {
                        Pass(2);
                        if (!TryTap("Ok") && !TryTap("Next")) TryTap(EndPage.Anywhere);
                        Pass(1);
                    }
                    Assert.True(_desk.Page is not EndPage, "the result stays: " + string.Join("; ", _faults.Select(f => f.Message)) + string.Join(", ", _screens.Where(s => !s.Gone).SelectMany(s => s.Said)));
                }

                Desk().Start();
                Until(() => _opened.Count == 1, "the first fight begins by itself");
                Fight("the first fight");
                Took("The first fight");
                Until(() => _desk.PopUp is ScenePopUp, "the scene");
                while (_desk.PopUp is ScenePopUp) { Pass(3); Tap("Anywhere"); }
                Took("The scene, read to its end");
                Until(() => Has("Hero/u08"), "three heroes");
                Tap("Hero/u08", Chooses / 2);
                Tap("Go", Chooses / 2);
                Tap("Yes", Reads);
                Until(() => Has("Portal"), "the portal");
                Took("The first hero");
                var crystals = _desk.Player.Crystals;
                Tap("Go", Reads);
                for (var draw = 0; draw < 2; draw++)
                {
                    Until(() => _desk.PopUp is RevealPopUp, "the portal");
                    Tap("Open", 1);
                    Until(() => _desk.PopUp == null, "eleven heroes", 120);
                    if (draw == 0) Tap("Again", Reads);
                }
                Assert.Equal(crystals, _desk.Player.Crystals);
                Tap("Go", Reads);
                Tap("Yes", Reads);
                Until(() => Has("Member/4"), "a team by itself");
                Assert.Equal(12, _desk.Player.Units.Count);
                Took("The free summon, drawn twice, nothing skipped");
                Battle("s1_1");
                Until(() => Has("Level/Now"), "books of the first battle");
                Tap("Go", Reads);
                Until(() => Has("Item/Name"), "an item that fits");
                Took("Level up");
                Tap("Go", Reads);
                Until(() => Has("Stage"), "the next battle");
                Took("One item");
                Battle("s1_2");
                Battle("s1_3");
                Until(() => _desk.Page is SessionPage && Has("Says"), "what Auto does");
                Tap("Go", Reads);
                Until(() => _desk.Page is HomePage && Has("Continue"), "Home");
                Assert.Equal(SessionStep.Finished, _desk.Player.Progress.Session.Step);
                Assert.Equal(NextKind.Story, _desk.Player.Progress.Next.Kind);
                Tap("Continue", Reads);
                Until(() => _desk.Page is PreparePage, "the stage that the server names");
                Took("Home, Continue");
                Assert.Empty(_faults);
                var sum = _times.Sum(t => t.Seconds);
                output.WriteLine($"All: {sum / 60:0.0} minutes");
                Assert.InRange(sum, 60, 12 * 60);

                void Battle(string stage)
                {
                    var count = _opened.Count;
                    Until(() => Has("Go"), "the page of " + stage);
                    Assert.Equal(stage, _desk.Player.Progress.Next.Stage); // at once: never the one that was just won
                    Pass(1);
                    Tap("Go", Reads);
                    Until(() => _opened.Count > count, "the fight " + stage);
                    Fight(stage);
                    Result();
                    Took("Battle " + stage + " with its result");
                }
            }
            finally
            {
                (QuestFight.Open, QuestFight.Result, MenuPlaces.First, AfterTheFight.Keeper, Opening.Open, Opening.Read, SessionPlaces.Memory) = before;
                HomePage.Session = null;
                places.Dispose();
                SetSynchronizationContext(null);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private void Took(string step, float more = 0)
        {
            _times.Add((step, _seconds + more));
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{step}: {_seconds + more:0} s"));
            _seconds = 0;
        }

        private void Pump(int milliseconds)
        {
            while (_queue.TryTake(out var one, milliseconds)) { one.Item1(one.Item2); milliseconds = 0; }
        }

        private void Wait(Task task)
        {
            while (!task.IsCompleted) Pump(5);
            task.GetAwaiter().GetResult();
        }

        /// <summary>Time on the clock of the app, in steps of a twentieth of a second.</summary>
        private void Pass(float seconds)
        {
            for (var t = 0f; t < seconds; t += .05f)
            {
                Pump(_desk.Busy ? 5 : 0);
                foreach (var screen in _screens.ToArray()) screen.Tick();
                _screens.RemoveAll(s => s.Gone);
                _desk.Tick(50);
                _seconds += .05f;
            }
        }

        private void Until(Func<bool> done, string what, float most = 30)
        {
            for (var t = 0f; !done(); t += .05f)
            {
                Assert.True(t < most && _faults.Count == 0, "it never came: " + what + "; there are " + string.Join(", ", _screens.SelectMany(s => s.Said)) + "; " + string.Join("\n", _faults));
                Pump(1);
                Pass(.05f);
            }
        }

        private Screen? Of(string id) => _screens.Where(s => !s.Gone && !s.Leaves).GroupBy(s => s.Layer).Select(layer => layer.Last()).Where(s => s.Ids.Contains(id)).OrderBy(s => s.Layer).LastOrDefault(); // the newer one of a layer (T-251)
        private bool Has(string id) => Of(id) != null;
        private bool TryTap(string id) => Of(id)?.Tap(id) == true;

        private void Tap(string id, float reads = 0)
        {
            Pass(reads);
            Until(() => Has(id), id);
            Assert.True(TryTap(id));
            Pass(.3f);
        }

        /// <summary>A screen that nobody draws.</summary>
        private sealed class Screen(ScreenLayout layout, int layer) : IMenuScreen
        {
            public event Action<string>? Tapped;
            public event Action<string, float>? Slid { add { } remove { } }
            public event Action<string, int>? Swiped { add { } remove { } }
            public event Action? Closed;
            public int Layer => layer;
            public IEnumerable<string> Ids => layout.Elements.Select(e => e.Id);
            public IEnumerable<string> Said => layout.Elements.Select(e => e.Id + "=" + e.Text + "/" + e.Text2);
            public bool Leaves { get; private set; }
            public bool Gone { get; private set; }
            public bool Ready => true;
            public float ListAt { get; set; }
            public void Change(string id, Action<Game.UiKit.Element> change) => change(layout.Elements.Single(e => e.Id == id));
            public void Roll(string id, long from, long to) { }
            public Func<string, Touching, bool>? MayPress { get; set; }
            public void HandTo(IMenuScreen next) { }
            public void Close() => Leaves = true;
            public void Drop() => Gone = true;

            public bool Tap(string id)
            {
                if (!Parts.Answers(layout.Elements.Single(e => e.Id == id))) return false;
                Tapped?.Invoke(id);
                return true;
            }

            public void Tick()
            {
                if (!Leaves || Gone) return;
                Gone = true;
                Closed?.Invoke();
            }
        }
    }
}
