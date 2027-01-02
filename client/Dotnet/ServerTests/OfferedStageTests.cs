using System.Diagnostics;
using Game.App;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Quests;
using Game.RoomScreens;
using Game.Server.Rooms;
using Game.Server.Tests;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Progress;
using Game.Strings;
using Game.UiKit;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;
using Element = Game.UiKit.Element;
using GameConfig = Game.Config.GameConfig;
using UnitTier = Game.Server.Growth.UnitTier;

namespace Game.Client.ServerTests;

/// <summary>
/// T-224: the pages of the app and the door of the server each have their own rule for which stages there are. Here somebody who has won and
/// opened everything taps through the real pages, and the real server has to let him into whatever they offer. With /config as it is.
/// </summary>
[Collection(RealServer.Name)]
public sealed class OfferedStageTests(PostgresFixture postgres)
{
    /// <summary>All seven days of a week, because each has its own daily stages. What the app never offers alone is told by name, so that none is forgotten.</summary>
    [Fact]
    public async Task EveryOfferedStageCanBeEntered()
    {
        await using var world = await UnlockWorld.StartAsync(postgres, TestConfig.Quiet);
        var config = BattleSamples.Load(world.Played);
        var stages = config.Tables.StageTable.All;
        using var player = await UnlockWorld.PlayerAsync(world, UnlockWorld.AllBut());
        await ReadyAsync(world.Server.Database, player, stages.Where(stage => stage.Story != null).Select(stage => stage.Id));

        var (open, now) = (QuestFight.Open, DateTimeOffset.UtcNow);
        var clock = world.Server.Services.GetRequiredService<DailyKnobs>();
        using var places = MenuPlaces.Only([new(MenuFrame.Home, () => new EmptyHome()), .. QuestPlaces.All(), .. RoomPlaces.All()]);
        var (entered, refused) = (new HashSet<string>(), new List<string>());
        try
        {
            await RealRoomTests.OneThread.RunAsync(async () =>
            {
                for (var day = 0; day < 7; day++)
                {
                    clock.Now = now.AddDays(day);
                    await using var app = await App.StartAsync(world.Address, player.Secret, config, () => clock.GetUtcNow());
                    if (day == 0) await app.WalkAsync(QuestPlaces.World, StageAsync);
                    await app.WalkAsync(QuestPlaces.Exploring, StageAsync);

                    async Task StageAsync(string stage)
                    {
                        // Those of every day once.
                        if (entered.Contains(stage)) return;
                        if (await app.FightAsync(stage) is { } why) refused.Add($"{stage}: {why}");
                        else entered.Add(stage);
                        await ExecuteAsync(world.Server.Database,
                            """
                            ALTER TABLE battles DISABLE TRIGGER guard_battle;
                            UPDATE battles SET started_at = started_at - interval '2 days', seed_since = seed_since - interval '2 days', finish_by = finish_by - interval '2 days', ended_at = ended_at - interval '2 days' WHERE player_id = @me;
                            ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle;
                            """, ("me", player.Id)); // else he has begun too many in this hour
                    }
                }
            });
        }
        finally
        {
            QuestFight.Open = open;
        }
        Assert.True(refused.Count == 0, "The app offers these, and the server lets nobody in:\n" + string.Join("\n", refused));
        // The levels of the Weekly Raid have a page of their own, which leads only into a room. Every other stage was tried.
        Assert.Equal(stages.Where(stage => !RoomDoor.IsWeekly(config, stage)).Select(stage => stage.Id).Order(), entered.Order());
    }

    /// <summary>Everything is won, one team stands ready, and the energy never ends.</summary>
    private static async Task ReadyAsync(string database, UnlockPlayer player, IEnumerable<string> story)
    {
        await ExecuteAsync(database, "INSERT INTO progress_stages (player_id, stage, won_at) SELECT @me, unnest(@stages), now()", ("me", player.Id), ("stages", story.ToArray()));
        var place = 0;
        foreach (var kind in new[] { "u01", "u02", "u04", "u05" })
            await ExecuteAsync(database, "INSERT INTO teams (player_id, team, place, unit_id) VALUES (@me, 1, @place, @unit)",
                ("me", player.Id), ("place", (short)++place), ("unit", await player.UnitAsync(UnitTier.Awakened, 90, kind)));
        await ExecuteAsync(database, "INSERT INTO energy (player_id, points, counted_at, regen_ms, cap, refills) VALUES (@me, 100000, now(), 180000, 60, 0) ON CONFLICT (player_id) DO UPDATE SET points = 100000", ("me", player.Id));
    }

    private sealed class EmptyHome : MenuPage
    {
        public override IEnumerable<Element> Parts() => [];
    }

    /// <summary>The menus of the app without Unity, on a real connection. A finger can tap only what stands there and is not dull.</summary>
    private sealed class App : IMenuGlass, IAsyncDisposable
    {
        private readonly GrpcChannel _channel;
        private readonly GameConnection _connection;
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "game-stages-" + Guid.NewGuid().ToString("N"));
        private readonly List<Screen> _screens = [];
        private readonly List<Exception> _faults = [];
        private readonly MenuDesk _desk;
        private bool _opened;

        private App(string address, GameConfig config, StringTable words, Func<DateTimeOffset> now)
        {
            _channel = GrpcChannel.ForAddress(address, new() { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
            long NowMs() => now().ToUnixTimeMilliseconds();
            _connection = new(_channel.CreateCallInvoker(), new(Path.Combine(_folder, "waiting"), "1.0", NowMs, _ => { }), NowMs);
            Look = Look.Parse(Look.Plain, File.ReadAllText(Path.Combine(Repo, "client/Assets/Art/UiKit/Resources/Looks", Look.Plain, "look.json")));
            _desk = new(this, new(_connection), _connection, words, config, now, new(), _faults.Add);
        }

        public static async Task<App> StartAsync(string address, byte[] secret, GameConfig config, Func<DateTimeOffset> now)
        {
            var words = await WordFiles.LoadAsync(WordFiles.In(Repo), file => Task.FromResult(File.ReadAllText(Path.Combine(Repo, file))));
            var app = new App(address, config, words, now);
            await app._connection.LoginAsync(secret);
            app._desk.Start();
            await app.UntilAsync(() => app._desk.Player.Loaded, "the player");
            return app;
        }

        /// <summary>Into every tab, banner and list of this place, and at each stage in them.</summary>
        public async Task WalkAsync(string place, Func<string, Task> stage)
        {
            _desk.Go(place);
            await StillAsync();
            var page = _desk.Page!;
            var tabs = Ids("Pages/");
            foreach (var tab in tabs.Length == 0 ? [""] : tabs)
            {
                if (tab != "") await TapAsync(tab);
                foreach (var banner in Ids("Chapter/", "Place/", "Giant/", "Daily/", "Event/")) await IntoAsync(banner);
            }
            Assert.Same(page, _desk.Page);

            async Task IntoAsync(string door)
            {
                var from = _desk.Page;
                await TapAsync(door);
                Assert.True(_desk.Page != from, $"{door} leads nowhere: {Said}");
                foreach (var inner in Ids("Place/")) await IntoAsync(inner);
                foreach (var row in Ids("Stage/")) await stage(row["Stage/".Length..]);
                await BackToAsync(from!);
            }
        }

        /// <summary>From its row to Battle, as a player who wants to be alone.</summary>
        /// <returns>Null: the fight is there. Else what the player reads instead.</returns>
        public async Task<string?> FightAsync(string stage)
        {
            var from = _desk.Page!;
            _opened = false;
            QuestFight.Open = _ => _opened = true;
            await TapAsync("Stage/" + stage);
            if (Has("Alone")) await TapAsync("Alone");
            if (_desk.Page is not PreparePage) return "no way to its team: " + Said;
            await UntilAsync(() => _desk.Page!.MainReady, "Battle at " + stage);
            await TapAsync(MenuFrame.Main);
            await UntilAsync(() => _opened || _desk.PopUp is { HasClose: true } or MessagePopUp, "an answer about " + stage);
            var why = _opened ? null : Said;
            if (_opened)
            {
                Assert.Equal(stage, QuestFight.Now!.Stage);
                var token = QuestFight.Now.Token;
                await _connection.Service<IBattleService>().GiveUpBattle(new() { RequestId = Guid.NewGuid(), Token = token });
                QuestFight.Ended(token);
            }
            while (_desk.PopUp is { } box) _desk.Close(box);
            await BackToAsync(from);
            return why;
        }

        private async Task BackToAsync(MenuPage page)
        {
            while (_desk.Page != page)
            {
                Assert.True(_desk.Back(), "no way back");
                await StillAsync();
            }
        }

        private string Said => _desk.PopUp is null ? "nothing is said" : string.Join(" ", _screens.Last(s => s.Has("Box")).Layout.Elements.Where(e => e.Id == "Box").Select(e => e.Text + ": " + e.Text2));

        /// <summary>Of two screens in one layer a finger reaches the newer one: what a tab took away leaves behind it (T-251).</summary>
        private IEnumerable<Screen> Reached => _screens.GroupBy(s => s.Layer).Select(layer => layer.Last());

        private string[] Ids(params string[] starts) => [.. Reached.SelectMany(s => s.Layout.Elements).Where(e => e.State != State.Loading && starts.Any(start => e.Id.StartsWith(start, StringComparison.Ordinal)) && e.Id.Count(c => c == '/') == 1).Select(e => e.Id)];

        private bool Has(string id) => Reached.Any(s => s.Has(id));

        private async Task TapAsync(string id)
        {
            var screen = Reached.Last(s => s.Has(id));
            Assert.NotEqual(State.Disabled, screen.Layout.Elements.Single(e => e.Id == id).State);
            screen.Tap(id);
            await StillAsync();
        }

        /// <summary>The page has come, and no answer is on its way to it.</summary>
        private async Task StillAsync()
        {
            Picture();
            await UntilAsync(() => !_desk.Busy && !_screens.Any(s => s.Layout.Elements.Any(e => e.State == State.Loading)), "the page");
        }

        private async Task UntilAsync(Func<bool> done, string what)
        {
            for (var began = Stopwatch.GetTimestamp(); !done(); await Task.Delay(1))
            {
                Picture();
                Assert.Empty(_faults);
                if (Stopwatch.GetElapsedTime(began) > TimeSpan.FromSeconds(30)) Assert.Fail($"It never came: {what}. {_desk.Page} {Said}");
            }
        }

        private void Picture()
        {
            foreach (var screen in _screens.ToArray()) screen.Update();
            _desk.Tick(16);
            _screens.RemoveAll(s => s.Gone);
        }

        public Look Look { get; }
        public float Width => 1080;
        public float High => 2100;

        IMenuScreen IMenuGlass.Open(ScreenLayout layout, Way way, int layer)
        {
            var screen = new Screen(layout, layer);
            _screens.Add(screen);
            return screen;
        }

        public ValueTask DisposeAsync()
        {
            _desk.End();
            _channel.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            Assert.Empty(_faults);
            return ValueTask.CompletedTask;
        }

        private static string Repo { get; } = FindRepo();

        private static string FindRepo()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "strings/text.en.json"))) return d.FullName;
            throw new InvalidOperationException("no repo");
        }

        /// <summary>What was laid out, without a picture of it. Nothing takes time.</summary>
        private sealed class Screen(ScreenLayout layout, int layer) : IMenuScreen
        {
            private bool _closes;

            public event Action<string>? Tapped;
            public event Action<string, float>? Slid { add { } remove { } }
            public event Action<string, int>? Swiped { add { } remove { } }
            public event Action? Closed;

            public ScreenLayout Layout => layout;
            public int Layer => layer;
            public bool Gone { get; private set; }
            public bool Ready => true;
            public float ListAt { get; set; }

            public bool Has(string id) => layout.Elements.Any(e => e.Id == id);
            public void Tap(string id) => Tapped?.Invoke(id);
            public void Change(string id, Action<Element> change) => change(layout.Elements.Single(e => e.Id == id));
            public void Roll(string id, long from, long to) { }
            public Func<string, Touching, bool>? MayPress { get; set; }
            public void HandTo(IMenuScreen next) { }
            public void Close() => _closes = true;
            public void Drop() => Gone = true;

            public void Update()
            {
                if (!_closes || Gone) return;
                Gone = true;
                Closed?.Invoke();
            }
        }
    }
}
