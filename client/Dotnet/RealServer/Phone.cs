using System.Collections.Concurrent;
using System.Diagnostics;
using Game.App;
using Game.ArenaScreens;
using Game.AutoSettings;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Boot;
using Game.Comfort;
using Game.Config;
using Game.Contracts;
using Game.CutInOptions;
using Game.Equip;
using Game.FirstSession;
using Game.HandOver;
using Game.Home;
using Game.Impact;
using Game.Menu;
using Game.MenuPages;
using Game.MoneyPages;
using Game.MoneyShop;
using Game.MoveAccount;
using Game.Net;
using Game.Net.Tests;
using Game.News;
using Game.PlayerNameScreen;
using Game.Purchases;
using Game.Quests;
using Game.RaidScreens;
using Game.Results;
using Game.Resume;
using Game.RoomScreens;
using Game.ShopScreens;
using Game.Sim;
using Game.Story;
using Game.Strings;
using Game.SummonScreens;
using Game.Town;
using Game.UiKit;
using Game.Units;
using Grpc.Core;
using Grpc.Net.Client;
using Element = Game.UiKit.Element;
using Opening = Game.FirstSession.Opening;

namespace Game.Client.RealServer;

/// <summary>What stays on a phone when the app is closed: its files and its key.</summary>
public sealed class PhoneCase : IDisposable
{
    public string Folder { get; } = Path.Combine(Path.GetTempPath(), "robot-" + Guid.NewGuid().ToString("N"));

    public FakeSecretStore Key { get; } = new();

    /// <summary>The same phone once more, for another world that began in the same way.</summary>
    public PhoneCase Copy()
    {
        var copy = new PhoneCase();
        foreach (var file in Directory.GetFiles(Folder, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(copy.Folder, Path.GetRelativePath(Folder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }
        copy.Key.Secret = Key.Secret;
        return copy;
    }

    public void Dispose()
    {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
    }
}

/// <summary>
/// The app as it runs on a phone, without Unity: every feature that MenuPlaces knows in the real app is here, wired as its own "...Feature.cs" does it
/// (WiringTests watches that none is forgotten). Nothing is a stand-in but the glass, the keyboard, the clipboard and the secret store.
/// What the app keeps in memory is there once for a program, so only one of these can run at a time.
/// </summary>
public sealed class Phone : IMenuGlass, IDisposable
{
    /// <summary>One picture.</summary>
    private const float Step = .05f;

    private readonly World _world;
    private readonly OneThread _thread = OneThread.Now;
    private readonly GrpcChannel _channel;
    private readonly List<Screen> _screens = [];
    private readonly NewsWatch _news;
    private readonly LinkWatch _links;
    private readonly PurchaseFlow _purchases;
    private readonly FileHandOver _files;
    private readonly MoneyWatch _money = new();
    private readonly Here _here = new();
    private readonly ComfortSettings _comfort;
    private readonly OpenFights _fights;
    private readonly Func<FightOrder, Overlay, EndPhase, bool> _ended;
    private readonly Func<BattleView.Fight, Tally?> _tallyOf;
    private readonly MenuWay _way = new();
    private readonly PlayerStore _player;
    private FightOrder? _order;
    private float _owed;
    private int _begun;

    public Phone(World world, PhoneCase box)
    {
        _world = world;
        var folder = box.Folder;
        Directory.CreateDirectory(folder);
        string In(string name) => Path.Combine(folder, name);
        void Report(string problem) => Problems.Add(problem);
        long NowMs() => world.Now.ToUnixTimeMilliseconds();

        _channel = GrpcChannel.ForAddress(world.Address, new() { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        Wire = new(_channel.CreateCallInvoker());
        Net = new(Wire, new(In("waiting"), "1.0", NowMs, Report), NowMs, (_, _) => Task.CompletedTask);
        var account = new DeviceAccount(box.Key, In("account.txt"), Report);
        Words = WordFiles.LoadAsync(WordFiles.In(World.Repo), file => Task.FromResult(Text(file)), id => throw new InvalidOperationException(id)).Result;
        Config = ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(World.Repo, "config")));

        // As each ...Feature.cs does it, by the names of the features.
        MenuPlaces.Only();
        SignIn.Leave();
        MenuPlaces.Add(ArenaPlaces.Arena());
        ArenaFights.Forget();
        ArenaFights.Files = new(In("arena-taps"), Report);
        ArenaPlaces.Notes = new(In("arena-taps"), Report);
        ArenaFights.AppVersion = AfterTheFight.AppVersion = "1.0";
        ArenaFights.Report = Opening.Report = RoomPlaces.Report = Faults.Add;
        ArenaFights.Aside = work => Task.FromResult(work());
        MenuPlaces.Add(UnitAutos.Place());
        QuestFight.Settings = new KeptAutos();
        var cutIns = new SeenCutIns(In("cut-ins.json"), Report);
        OptionsPage.CutIns = new CutInChoice(() => cutIns);
        SessionPlaces.Memory = new(In("first-session"), () => SignIn.Player, Report);
        HomePage.Session = SessionPlaces.Runs;
        MenuPlaces.Corner = () => new WayOut();
        WayOut.Anew = WayOut.ToStart = () => _anew = true;
        LoginPopUp.Notes = new(In("home"), Report);
        Opening.Read = () => Task.FromResult(Text(OpeningFile.Path));
        QuestFight.Open = Opening.Open = order =>
        {
            if (_order != null) return false; // another scene is loading already: FightDoor
            _order = order;
            return true;
        };
        _files = new(new FileWindow(In("export")), () => SignIn.IsIn ? SignIn.Player : null, Report);
        PersonalDataPage.HandOver = () => _files;
        _comfort = new(In("comfort.json"), Report);
        OptionsPage.Settings = () => _comfort;
        HomePage.Still = MenuDesk.Still = Units.GrowPage.Still = Units.TeamLife.Still = TownPage.Still = SessionPage.Still = RevealPopUp.Still = () => _comfort.ReducedShake;
        RevealPopUp.Calm = Units.GrowPage.Calm = () => _comfort.ReducedFlashes;
        LicencesPage.Read = Resource;
        SupportPage.Copy = RoomPlaces.Copy = text => Clipboard = text;
        RoomPlaces.Paste = () => Clipboard;
        MenuPages.Typing.Start = (_, _, most, kind) => new Typed(Typing(kind, most));
        Units.Typing.Start = _ => new Typed("a");
        Units.TeamStrip.Read(Text("client/Assets/Game/Units/Resources/" + Units.TeamStrip.Figures + ".txt"));
        _purchases = new(Net, null, () => Task.FromResult(Config), new(In("purchases"), Report), Report, () => TimeSpan.FromMilliseconds(NowMs()), _ => Task.CompletedTask);
        MoneyPlaces.Flow = () => _purchases;
        MoneyPlaces.OpenAddress = address => Web.Add(address);
        MoneyBook.Forget();
        BannerView.Beside = new DirectDoor();
        _links = new(() => account, new(In("move-account"), Report));
        _news = new(new(In("news"), Report), () => .5f);
        NewsPlaces.Bring(_news);
        _fights = new(new(In("taps"), Report), "1.0", work => Task.FromResult(work()));
        QuestFight.GoOn = (desk, battle, order) => _fights.GoOnAsync(desk, battle, order);
        QuestFight.Over = _fights.Over;
        AfterTheFight.Keeper = new(In("result"), Report);
        LostFights.Use(In("result"), Report);
        ByItself.Keeper = new(In("result"), Report);
        QuickAnswer.Server = () => Net;
        QuestFight.Result = AfterTheFight.Waiting;
        MenuPlaces.First = ArenaFights.FirstAfter(AfterTheFight.First);
        RoomPlaces.ShowFight = RoomFights.Show;
        RoomFights.Forget();
        RoomFights.Leave = () => _left = true;
        var scenes = new StageScenes(() => Task.FromResult(Text(StoryFile.Path)), new(In("story"), () => SignIn.Player, Report), HasPicture, Faults.Add);
        (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = (scenes.Tick, scenes.ReadAgain);
        foreach (var place in new[]
        {
            EquipPlaces.All(), HomePlaces.All(), MenuPagesPlaces.All(), MoneyPlaces.All(), [MoneyShopPlaces.Place()], MoveAccountPage.Places(_links), [NamePopUp.Place()], QuestPlaces.All(), [RaidPlaces.Raid()],
            RoomPlaces.All(), SessionPlaces.All(), [ShopPlaces.Shop()], SummonPlaces.All(new(SummonPlaces.Folder(folder), Report)), TownPlaces.All(), UnitPlaces.All(),
        }.SelectMany(places => places)) MenuPlaces.Add(place);
        _ended = RoomFights.EndedBefore(ArenaFights.EndedBefore((order, overlay, phase) => Opening.Ended(order, overlay.Fight, phase) || AfterTheFight.Ended(order, overlay, phase)));
        _tallyOf = fight => RoomFights.TallyOf(fight) ?? ArenaFights.TallyOf(fight) ?? _fights.TallyOf(fight);

        _player = new(Net);
        Flow = new(account, Net, Faults.Add, new PhoneNotes(In("start"), Report), NowMs);
        Look = Look.Parse(Look.Plain, Text($"client/Assets/Art/UiKit/Resources/Looks/{Look.Plain}/look.json"));
    }

    private bool _left, _anew;

    public StartFlow Flow { get; }
    public Wire Wire { get; }
    public GameConnection Net { get; }
    public StringTable Words { get; }
    public Config.GameConfig Config { get; }
    public MenuDesk Desk { get; private set; } = null!;

    /// <summary>What the app would have written down as an error. A player reads "something went wrong", or nothing.</summary>
    public List<Exception> Faults { get; } = [];

    /// <summary>What the app would have written down as a warning.</summary>
    public List<string> Problems { get; } = [];

    /// <summary>Pages of the web that it opened.</summary>
    public List<string> Web { get; } = [];

    public string Clipboard { get; private set; } = "";

    /// <summary>How long the player has looked at the app, in seconds.</summary>
    public float Seconds { get; private set; }

    /// <summary>Somebody else with a phone of his own, who lives as long as this one draws pictures.</summary>
    public Action<float>? Beside { get; set; }

    /// <summary>The fight that stood on the screen last, as this phone has shown it.</summary>
    public BattleView.Fight? Last { get; private set; }

    /// <summary>Every kind of page and window that any phone of this run has shown.</summary>
    public static HashSet<string> Opened { get; } = [];

    private void See()
    {
        foreach (var it in new[] { Desk?.Page, Desk?.PopUp }) if (it != null) Opened.Add(it.GetType().FullName!);
    }

    /// <summary>
    /// Draws pictures as fast as it can while nothing is on its way. For one who plays alone. Not where the server goes on in real time, as in the rooms: there the
    /// pictures would run away from it.
    /// </summary>
    public bool IsQuick { get; init; }

    /// <summary>A planted fault, to see that the robot notices it: these buttons take a tap and do nothing.</summary>
    public Func<string, bool>? Deaf { get; set; }

    /// <summary>A fight is about to open: <see cref="Fight"/>.</summary>
    public bool HasFight => _order != null;

    public FightOrder? Order => _order;

    /// <summary>The stage of the last fight that was played here.</summary>
    public string Fought { get; private set; } = "";

    /// <summary>What a person types when nobody says something else.</summary>
    public Func<TypingKind, int, string> Typing { get; set; } = (kind, most) => (kind switch { TypingKind.Number => "1", TypingKind.Code => "ABC234", _ => "Robot" }) is var text && text.Length > most ? text[..most] : text;

    /// <summary>The start of the app, up to the menus. The first time it asks for the month and the year of birth.</summary>
    public void Start(int year = 1998)
    {
        Wait(Flow.RunAsync());
        if (Flow.Step == StartStep.AgeQuestion)
            foreach (var tap in new[] { "month-1", "next" }.Concat($"{year}".Select(digit => "year-" + digit)).Concat(["next", "send"])) Wait(Flow.TapAgeAsync(tap));
        Assert.Equal(StartStep.Ready, Flow.Step);
        SignIn.Enter(Flow.State!.PlayerId, () => _world.Now);
        Menus();
    }

    /// <summary>The scene of the menus comes: MenuRoot.</summary>
    private void Menus()
    {
        _screens.Clear();
        Desk = new(this, _player, Net, Words, Config, () => _world.Now, _way, Faults.Add);
        Desk.Start();
        Until(() => Desk.Player.Loaded, "the menus");
    }

    /// <summary>Plays the fight that has opened, on auto unless somebody taps, up to its last page, and comes back to the menus.</summary>
    /// <param name="until">Stops there: the app is closed in the middle of it. The scene is gone, and so is this phone: make a new one.</param>
    /// <param name="taps">What a player does, with every picture.</param>
    /// <returns>How it ended.</returns>
    public BattleOutcome Fight(Func<BattleView.Fight, bool>? until = null, Action<Overlay>? taps = null)
    {
        var order = _order!;
        See(); // the sheet that takes the taps while the fight loads
        Fought = order.Stage;
        Desk.End();
        _screens.Clear();
        _left = false;
        var fight = Last = order.Start(Config);
        _order = null;
        var opening = Opening.Now is { } first && ReferenceEquals(first.Order, order);
        FightWords words = new(Words, Config);
        ScreenLayout Layout(string name) => ScreenLayout.Parse(Text($"client/Assets/Game/BattleOverlay/Resources/BattleOverlay/{name}.layout.json"), words.Say);
        var overlay = new Overlay(fight, words, Layout("fight"), Look, (text, _) => text.Length * 20, words.NameOfStage(order.Stage), order.Player, _tallyOf(fight));
        overlay.Fit(new(Width, High, 140, 100), new(Width, High, 100, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
        overlay.End.Changed += phase =>
        {
            var elsewhere = phase != EndPhase.Fighting && _ended(order, overlay, phase);
            if (phase != EndPhase.Results) return;
            Assert.True(elsewhere, $"nobody takes the end of the fight on {order.Stage}");
            _left = true;
        };
        using var arena = ArenaFights.Began(order, fight);
        using var recorder = _fights.Began(order, fight);
        // Alone, on auto, the first fight takes its lessons to be won: OpeningFightTests plays and measures it, 35 to 65 seconds.
        if (opening)
        {
            Owe(45);
            _ended(order, overlay, EndPhase.Results);
            _left = true;
        }
        if (recorder != null) fight.Clock.Set(Hold.Player, false); // the page "Paused", and Go on
        // In his first battles he does what the light on a card says, as in the app (CoachScreen).
        var hints = !opening && Config.Story?.FirstSession is { } rules && FirstFightHints.IsFor(order, SessionPlaces.Memory.Mine(), rules.FirstStages.Concat(rules.LaterStages)) ? new FirstFightHints(overlay, Words) : null;
        var together = fight.Source != null; // the server plays it, in its own time
        var (began, last) = (Stopwatch.GetTimestamp(), Stopwatch.GetTimestamp());
        for (var pictures = 0; !_left; pictures++)
        {
            Assert.True(together ? Stopwatch.GetElapsedTime(began) < TimeSpan.FromSeconds(20) : pictures < 40_000, $"the fight on {order.Stage} has no end: {fight.State.Outcome}, {overlay.End.Phase}, tick {fight.State.Tick} of {fight.Source?.Tick}, {string.Join(" ", fight.State.Units.Select(u => $"{u.Setup.PlayerSlot}:{u.Health}"))}, {string.Join("; ", Faults)}");
            var picture = .1f;
            if (together)
            {
                _thread.Pump(4);
                picture = Live(ref last);
                Beside?.Invoke(picture);
            }
            taps?.Invoke(overlay);
            fight.Pass(picture);
            if ((fight.Clock.Holds & Hold.Saving) != 0) (recorder ?? arena)?.Settle(5000);
            overlay.Draw(picture);
            hints?.Pass(picture);
            if (hints is { Column: >= 0 and var column } && pictures % 5 == 0)
            {
                if (hints.IsArts) overlay.Hands.Flicked(column);
                else overlay.Hands.Tapped(new TouchPlace(PlaceKind.Card, column));
            }
            Owe(picture);
            if (until?.Invoke(fight) != true) continue;
            (recorder ?? arena)?.Settle(5000);
            overlay.Stop();
            Flush();
            return fight.State.Outcome;
        }
        overlay.Stop();
        Flush();
        Menus();
        return fight.State.Outcome;
    }

    /// <summary>The app is closed for so long, or lies there.</summary>
    public void Away(TimeSpan time)
    {
        Flush();
        Wait(_world.PassAsync(time));
    }

    private void Owe(float seconds)
    {
        Seconds += seconds;
        _owed += seconds;
    }

    private void Flush()
    {
        if (_owed == 0) return;
        Wait(_world.PassAsync(TimeSpan.FromSeconds(_owed)));
        _owed = 0;
    }

    public void Wait(Task task)
    {
        while (!task.IsCompleted) _thread.Pump(5);
        task.GetAwaiter().GetResult();
    }

    /// <summary>A question to the server that no page asks.</summary>
    public T Ask<T>(Task<T> task)
    {
        Wait(task);
        return task.Result;
    }

    /// <summary>One picture of the menus.</summary>
    private void Picture(float seconds = Step)
    {
        if (_anew)
        {
            // The scene that WayOut asked for, with nothing of this one.
            _anew = false;
            Desk.End();
            Menus();
            return;
        }
        if (_begun != Wire.Begun) _thread.Stir();
        _begun = Wire.Begun;
        if (Wire.Open > 0) _thread.Pump(1);
        else _thread.CatchUp(IsQuick);
        See();
        Beside?.Invoke(seconds);
        foreach (var screen in _screens.ToArray()) screen.Tick(seconds);
        _screens.RemoveAll(s => s.Gone);
        var ms = seconds * 1000;
        _purchases.Tick(SignIn.IsIn ? SignIn.Player : null);
        _files.Tick();
        _comfort.Tick(seconds);
        if (SignIn.IsIn)
        {
            _here.Tick(ms, SignIn.Player, Net);
            Desk.Tick(ms);
            _money.Tick(ms, Desk);
            _links.Tick(ms, Desk);
            _news.Tick(ms, Desk);
        }
        Owe(seconds);
        if (_owed >= 5) Flush();
    }

    public void Pass(float seconds)
    {
        for (var t = 0f; t < seconds; t += Step) Picture();
    }

    public void Until(Func<bool> done, string what, float most = 30)
    {
        var began = Stopwatch.GetTimestamp();
        for (var t = 0f; !done(); t += Step)
        {
            // The pictures of half a minute are drawn in a moment. An answer that is still between two threads then is late in the robot, not in the app.
            Assert.True(t < most || Stopwatch.GetElapsedTime(began) < TimeSpan.FromSeconds(5), $"It never came: {what}. {Where}\n{string.Join("\n", Faults)}");
            if (Wire.Open > 0 || Desk.Busy) _thread.Pump(5);
            Picture();
        }
    }

    /// <summary>What was tapped in a room is answered over the live line, and nobody sees that on the wire. So it gets a moment.</summary>
    public void AnswersLive(Func<bool> done)
    {
        for (var (began, last) = (Stopwatch.GetTimestamp(), Stopwatch.GetTimestamp()); !done() && !HasFight && Stopwatch.GetElapsedTime(began) < TimeSpan.FromSeconds(2);)
        {
            _thread.Pump(2);
            Picture(Live(ref last));
        }
    }

    /// <summary>How long the last picture stood, at the pace of the rooms. Never more than a second: a machine that was busy for a moment is no line that has gone silent.</summary>
    private static float Live(ref long last)
    {
        var passed = Stopwatch.GetElapsedTime(last).TotalSeconds * global::Robot.WorldClockFeature.RoomSpeed;
        last = Stopwatch.GetTimestamp();
        return (float)Math.Min(1, passed);
    }

    /// <summary>The same where the server goes on by itself, as in a room: at its pace, not faster.</summary>
    public void UntilLive(Func<bool> done, string what, float most = 30)
    {
        for (var (began, last) = (Seconds, Stopwatch.GetTimestamp()); !done();)
        {
            Assert.True(Seconds - began < most, $"It never came: {what}. {Where}\n{string.Join("\n", Faults)}");
            _thread.Pump(2);
            Picture(Live(ref last));
        }
    }

    /// <summary>The page has come, everything it asked for is there, and nothing moves on its own any more.</summary>
    public void Settle()
    {
        for (int still = 0, pictures = 0; still < 3; pictures++)
        {
            Assert.True(pictures < 2000, "it never stands still: " + Where);
            var isAway = Wire.Open > 0 || Desk.Busy;
            _thread.Pump(isAway ? 5 : IsQuick && !_thread.IsFresh ? 0 : 1);
            if (HasFight) return;
            Picture();
            still = isAway || _thread.HasWork || IsQuick && _thread.IsFresh || _screens.Any(s => s.Leaves && !s.Gone) || Shown.Any(e => e.State == State.Loading) ? 0 : still + 1;
        }
    }

    // What a finger can reach.

    /// <summary>The screens that a finger reaches now, the front first: a pop-up lies over all else, and its dark sheet takes the taps beside it.</summary>
    private IEnumerable<Screen> Reached
    {
        get
        {
            // Of two screens in one layer a finger reaches the newer one: what a tab took away leaves behind it (T-251).
            var there = _screens.Where(s => !s.Gone && !s.Leaves && s.Layer != Corner).GroupBy(s => s.Layer).Select(layer => layer.Last()).OrderByDescending(s => s.Layer).ToArray();
            return Desk.PopUp == null ? there : there.Where(s => s.Layer >= PopUps && s.Layer != Flight).Take(1);
        }
    }

    private const int PopUps = 20, Flight = 40; // what was claimed flies up over everything, and no finger touches it

    /// <summary>The way out of the first session lies over every pop-up and stops no finger beside it. The robot has to get through without it.</summary>
    private const int Corner = 60;

    public IEnumerable<Element> Shown => Reached.SelectMany(s => s.Layout.Elements);

    /// <summary>The bars at the head and at the foot, which every page has.</summary>
    public IEnumerable<Element> Frame => Reached.Where(s => s.Layout.Name == "frame").SelectMany(s => s.Layout.Elements);

    /// <summary>What the page or the pop-up in front brings itself.</summary>
    public IEnumerable<Element> Own => Reached.Where(s => s.Layout.Name != "frame" && s.Layout.Name != "plate").SelectMany(s => s.Layout.Elements);

    public string Where => $"{Desk.Page?.GetType().Name}{(Desk.PopUp is { } box ? " under " + box.GetType().Name : "")}: {string.Join(", ", Shown.Where(e => e.Text != null || Parts.CanBeTouched(e)).Select(e => $"{e.Id}={e.Text}/{e.Text2}"))}";

    public bool Has(string id) => Reached.Any(s => s.Find(id) is { } e && Parts.Answers(e));

    /// <summary>It stands there, whether a finger can do something with it or not.</summary>
    public bool Sees(string id) => Reached.Any(s => s.Find(id) != null);

    public void Tap(string id)
    {
        Settle();
        var screen = Reached.FirstOrDefault(s => s.Find(id) is { } e && Parts.Answers(e));
        Assert.True(screen != null, $"there is no {id} to tap. {Where}");
        if (Deaf?.Invoke(id) != true) Wire.Because(() => screen.Tap(id));
        Settle();
    }

    /// <summary>A finger pushes the list so far up.</summary>
    public void Push(float at)
    {
        Reached.First(s => s.Layout.Elements.Any(e => e.At == Placing.List)).ListAt = at;
        Settle();
    }

    public void Swipe(string name, int way)
    {
        Reached.First(s => s.Layout.Elements.Any(e => e.Swipe == name)).Swipe(name, way);
        Settle();
    }

    public void Slide(string id, float value)
    {
        Reached.First(s => s.Find(id) != null).Slide(id, value);
        Settle();
    }

    public Look Look { get; }
    public float Width => 1080;
    public float High => 2340;

    IMenuScreen IMenuGlass.Open(ScreenLayout layout, Way way, int layer)
    {
        var screen = new Screen(layout, layer);
        _screens.Add(screen);
        return screen;
    }

    /// <summary>The app is closed.</summary>
    public void Dispose()
    {
        if (Desk != null) Desk.End();
        _money.Drop();
        SignIn.Leave();
        _channel.Dispose();
    }

    private static string Text(string file) => File.ReadAllText(Path.Combine(World.Repo, file));

    private static readonly string[] Resources = [.. Directory.GetDirectories(Path.Combine(World.Repo, "client/Assets"), "Resources", SearchOption.AllDirectories)];

    private static string Resource(string path) => File.ReadAllText(Resources.SelectMany(folder => new[] { ".txt", ".json", ".md" }.Select(end => Path.Combine(folder, path + end))).First(File.Exists));

    private static bool HasPicture(string id) => Resources.Any(folder => File.Exists(Path.Combine(folder, "Looks/Plain/Pictures", id + ".png")));

    private sealed class Typed(string text) : MenuPages.ITyping, Units.ITyping
    {
        public string Text => text;
        public bool Open => false;
        public void Close() { }
    }

    private sealed class FileWindow(string folder) : IPhoneWindow
    {
        public string Folder => folder;
        public WindowSays Says { get; private set; }
        public void Open(string file) => Says = WindowSays.Kept;
        public void Close() { }
    }

    /// <summary>What was laid out, without a picture of it.</summary>
    private sealed class Screen(ScreenLayout layout, int layer) : IMenuScreen
    {
        public event Action<string>? Tapped;
        public event Action<string, float>? Slid;
        public event Action<string, int>? Swiped;
        public event Action? Closed;

        public ScreenLayout Layout => layout;
        public int Layer => layer;
        public bool Leaves { get; private set; }
        public bool Gone { get; private set; }
        public bool Ready => true;
        public float ListAt { get; set; }

        public Element? Find(string id) => layout.Elements.FirstOrDefault(e => e.Id == id);
        public void Tap(string id) => Tapped?.Invoke(id);
        public void Swipe(string name, int way) => Swiped?.Invoke(name, way);
        public void Slide(string id, float value) => Slid?.Invoke(id, value);
        public void Change(string id, Action<Element> change) => change(layout.Elements.Single(e => e.Id == id));
        public void Roll(string id, long from, long to) { }
        public Func<string, Touching, bool>? MayPress { get; set; }
        public void HandTo(IMenuScreen next) { }
        public void Close() => Leaves = true;
        public void Drop() => Gone = true;

        private float _leaves;

        /// <summary>It takes as long to leave as on a phone: the next page asks the server meanwhile (T-251).</summary>
        public void Tick(float seconds)
        {
            if (!Leaves || Gone || (_leaves += seconds) < .199f) return;
            Gone = true;
            Closed?.Invoke();
        }
    }
}

/// <summary>Unity's main thread: whatever the app waits for comes back to it.</summary>
public sealed class OneThread : SynchronizationContext
{
    private readonly BlockingCollection<(SendOrPostCallback What, object? With)> _next = [];

    public static OneThread Now => Current as OneThread ?? throw new InvalidOperationException("use OneThread.RunAsync");

    public bool HasWork => _next.Count > 0;

    public override void Post(SendOrPostCallback d, object? state) => _next.Add((d, state));

    public void Pump(int milliseconds)
    {
        while (_next.TryTake(out var one, milliseconds))
        {
            Stir();
            one.What(one.With);
            milliseconds = 0;
        }
    }

    /// <summary>Something has run here since the last look at the other threads, so it can have handed on more.</summary>
    private bool _stirred = true;

    /// <summary>A call has gone out. One that fails at once is back on another thread before anything has run here.</summary>
    public void Stir() => (_stirred, _last) = (true, Stopwatch.GetTimestamp());

    private long _last;

    /// <summary>
    /// Something has run here in the last few milliseconds. The turn that <see cref="CatchUp"/> waits for says that an answer was taken by another thread, but on a
    /// busy machine that thread can be held up before it is through. So whoever wants to know that all is still gives it this time.
    /// </summary>
    public bool IsFresh => Stopwatch.GetElapsedTime(_last) < TimeSpan.FromMilliseconds(4);

    /// <summary>
    /// An answer that is back from the wire goes over another thread once more before the page has it (whatever awaits with ConfigureAwait(false) does), and
    /// nothing counts it there. Work for those threads is taken in turn, so when something handed in now is done, that has been taken too.
    /// </summary>
    /// <param name="onlyWhenStirred">Where nothing has run here, nothing can be on such a way: then it costs no time.</param>
    public void CatchUp(bool onlyWhenStirred)
    {
        Pump(0);
        for (var quiet = 0; (onlyWhenStirred ? _stirred || quiet == 1 : quiet < 2); quiet = onlyWhenStirred && _stirred ? 0 : quiet + 1)
        {
            _stirred = false;
            var done = new ManualResetEventSlim();
            ThreadPool.UnsafeQueueUserWorkItem(_ => done.Set(), null);
            done.Wait();
            Pump(0);
        }
    }

    public static Task RunAsync(Action work) => Task.Factory.StartNew(() =>
    {
        SetSynchronizationContext(new OneThread());
        work();
    }, default, TaskCreationOptions.LongRunning, TaskScheduler.Default);
}

/// <summary>How a line breaks: before the server has heard anything, or after it has done it and before the phone knows.</summary>
public enum Loss { None, OfTheRequest, OfTheAnswer }

/// <summary>The network, which counts what is on its way and remembers what the server refused.</summary>
public sealed class Wire(CallInvoker wire) : CallInvoker
{
    private readonly AsyncLocal<bool> _isOfATap = new();
    private int _open;

    private Func<string, Loss>? _lose;

    /// <summary>Which calls get no answer. Null: all of them do. The app tries four times by itself, so it takes more than one.</summary>
    public Func<string, Loss>? Lose
    {
        get => _lose;
        set => (_lose, Lost) = (value, 0);
    }

    /// <summary>So many calls have gone out.</summary>
    public int Begun { get; private set; }

    /// <summary>So many got none since Lose was set.</summary>
    public int Lost { get; private set; }

    /// <summary>Each answer takes so much longer, in real milliseconds: for a line that is slow.</summary>
    public int Late { get; set; }

    /// <summary>Whatever this sends, at once or after an answer that it waits for, counts as sent by a tap. What the app asks for by itself meanwhile does not.</summary>
    public void Because(Action tap)
    {
        _isOfATap.Value = true;
        try { tap(); }
        finally { _isOfATap.Value = false; }
    }

    public int Open => Volatile.Read(ref _open);

    /// <summary>Each call, what came of it ("" or the code of the refusal), and whether a tap sent it.</summary>
    public ConcurrentQueue<(string Call, string Code, bool OfATap)> Calls { get; } = [];

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
    {
        var loss = Lose?.Invoke(method.Name) ?? Loss.None;
        if (loss != Loss.None) Lost++;
        Interlocked.Increment(ref _open);
        Begun++;
        if (loss == Loss.OfTheRequest) return new(Heard(method.Name, Task.FromException<TResponse>(Cut())), Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });
        var call = wire.AsyncUnaryCall(method, host, options, request);
        return new(Heard(method.Name, call.ResponseAsync, loss == Loss.OfTheAnswer), call.ResponseHeadersAsync, call.GetStatus, call.GetTrailers, call.Dispose);
    }

    private static RpcException Cut() => new(new Status(StatusCode.Unavailable, "the line is cut"));

    private Task<T> Heard<T>(string name, Task<T> answer, bool isLost = false)
    {
        var (heard, isOfATap) = (new TaskCompletionSource<T>(), _isOfATap.Value);
        _ = PassOnAsync();
        return heard.Task;

        // It counts as on its way until the app has it on its own thread: whoever waits is told inside of SetResult.
        async Task PassOnAsync()
        {
            try
            {
                var given = await answer.ConfigureAwait(false);
                if (isLost) throw Cut();
                if (Late > 0) await Task.Delay(Late).ConfigureAwait(false);
                Calls.Enqueue((name, "", isOfATap));
                heard.SetResult(given);
            }
            catch (RpcException e)
            {
                Calls.Enqueue((name, e.StatusCode + " " + e.Status.Detail, isOfATap));
                heard.SetException(e);
            }
            catch (Exception e) { heard.SetException(e); }
            finally { Interlocked.Decrement(ref _open); }
        }
    }

    public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();
    public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => wire.AsyncServerStreamingCall(method, host, options, request);
    public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => wire.AsyncClientStreamingCall(method, host, options);
    public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => wire.AsyncDuplexStreamingCall(method, host, options);
}
