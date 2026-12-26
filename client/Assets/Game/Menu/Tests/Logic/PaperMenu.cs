using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Net;
using Game.Net.Tests;
using Game.Strings;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>
    /// The menus without Unity: the real pages, frame, parts, times and net code. Only the glass and the wire are stand-ins. A test
    /// of a screen opens it, taps, lets time pass and reads what stands there:
    /// <code>
    /// using var menu = new PaperMenu(new MenuPlace("Units", () => new UnitsPage()));
    /// await menu.StartAsync();
    /// menu.Tap("Tabs/Units");
    /// await menu.PassAsync(500);
    /// Assert.AreEqual("4/1000", menu.Part("Title").Text2);
    /// </code>
    /// </summary>
    public sealed class PaperMenu : IMenuGlass, IDisposable
    {
        /// <summary>One picture, at 60 in a second.</summary>
        public const float Picture = 1000f / 60;

        public static readonly (string Name, Glass Glass)[] Glasses =
        {
            ("tall", new Glass(1080, 2340, 140, 100)),
            ("small", new Glass(1080, 1920, 48, 24)),
            ("tablet", new Glass(1440, 1920, 48, 24)),
        };

        private readonly IDisposable _places;
        private readonly string _folder;
        private readonly List<PaperScreen> _screens = new List<PaperScreen>();
        private readonly List<string> _problems = new List<string>();
        private readonly GameConnection _connection;
        private readonly Glass _glass;

        /// <param name="places">Those of the frame and of the feature that is tested. A Home without anything is there if none is given.</param>
        public PaperMenu(params MenuPlace[] places) : this(Glasses[0].Glass, places) { }

        public PaperMenu(Glass glass, params MenuPlace[] places)
        {
            _glass = glass;
            _places = MenuPlaces.Only(places.Any(p => p.Id == MenuFrame.Home) ? places : places.Prepend(new MenuPlace(MenuFrame.Home, () => new EmptyHome())).ToArray());
            _folder = Path.Combine(Path.GetTempPath(), "paper-menu-" + Guid.NewGuid().ToString("N"));
            Server = new FakeServer();
            Player = new FakePlayer(Server);
            _connection = Server.Connect(new WaitingRequests(_folder, "1.0", () => Server.TimeMs, _problems.Add));
            Desk = MakeDesk(new MenuWay());
        }

        public FakeServer Server { get; }
        public FakePlayer Player { get; }
        public MenuDesk Desk { get; private set; }
        public Look Look { get; } = Look.Parse(Look.Plain, File.ReadAllText(Path.Combine(Repo, "client/Assets/Art/UiKit/Resources/Looks/Plain/look.json")));

        /// <summary>What a page told as a fault. A test that expects one empties it.</summary>
        public List<Exception> Faults { get; } = new List<Exception>();

        /// <summary>Every layout that was opened, in order.</summary>
        public List<ScreenLayout> Opened { get; } = new List<ScreenLayout>();

        public static string Repo { get; } = FindRepo();

        public static StringTable Words { get; } = WordFiles.LoadAsync(WordFiles.In(Repo), f => Task.FromResult(File.ReadAllText(Path.Combine(Repo, f))), id => throw new AssertionException("no words: " + id)).Result;

        /// <summary>Signs in and waits until Home stands there with everything on it.</summary>
        public async Task StartAsync()
        {
            await _connection.LoginAsync(new byte[32]);
            Server.Arrived.Clear();
            Desk.Start();
            await PassAsync(1000);
        }

        /// <summary>Another scene, and back from it: the way is the same.</summary>
        public async Task ComeBackAsync()
        {
            Desk.End();
            Assert.IsEmpty(_screens.Where(s => !s.Gone), "a screen was left behind");
            Desk = MakeDesk(Desk.Way);
            Desk.Start();
            await PassAsync(1000);
        }

        /// <summary>Time passes, picture by picture. The clock of the server goes on too.</summary>
        public void Pass(float milliseconds)
        {
            for (var left = milliseconds; left > .01f; left -= Picture)
            {
                var step = Math.Min(left, Picture);
                Time += step;
                foreach (var s in _screens.ToArray()) s.Update(step);
                _screens.RemoveAll(s => s.Gone);
                Desk.Tick(step);
            }
        }

        /// <summary>The same, and answers of the server arrive meanwhile.</summary>
        public async Task PassAsync(float milliseconds)
        {
            for (var i = 0; i < 10; i++)
            {
                await SettleAsync();
                Pass(milliseconds / 10);
            }
            await SettleAsync();
        }

        /// <summary>Waits for the net code, without time passing in the menus.</summary>
        public static async Task SettleAsync()
        {
            for (var i = 0; i < 30; i++) await Task.Yield();
            await Task.Delay(2);
        }

        public float Time { get; private set; }

        /// <summary>A finger goes down and up. False when nothing there takes it: it is dull, still loading, or something lies over it.</summary>
        public bool Tap(string id)
        {
            var screen = Over(id);
            if (screen == null || !screen.Live.Press(id)) return false;
            screen.Live.LetGo(id, true);
            return true;
        }

        public void Swipe(string id, int way)
        {
            var hand = Over(id)!.Paint.Hands[id];
            hand.Down(500, 800);
            hand.Move(500 - 200 * way, 800);
            hand.Up(true);
        }

        public bool Has(string id) => Find(id) != null;

        /// <summary>What a part says now, as the player sees it.</summary>
        public Element Part(string id) => (Find(id) ?? throw new AssertionException("there is no " + id + " but " + string.Join(", ", Ids))).Live.Part(id);

        /// <summary>Its place on the glass, with everything that moves it now.</summary>
        public Box Place(string id)
        {
            var screen = Find(id)!;
            var pose = screen.Paint.Poses[id];
            var box = screen.Placing.Rect(screen.Live.Part(id));
            return new Box(box.X + pose.Side, box.Y + pose.Move, box.Width, box.Height);
        }

        public Pose Pose(string id) => Find(id)!.Paint.Poses[id];

        public IEnumerable<string> Ids => _screens.OrderBy(s => s.Layer).SelectMany(s => s.Layout.Elements).Select(e => e.Id);

        /// <summary>Everything that is drawn, from the back to the front: for a preview, and to check that nothing lies over another.</summary>
        public IEnumerable<Piece> Pieces => _screens.OrderBy(s => s.Layer).SelectMany(s => s.Live.Pieces);

        public void Scroll(float to) => _screens.Last(s => s.Layout.Elements.Any(e => e.At == Placing.List)).Live.ListAt = to;
        public float ListAt => _screens.Last(s => s.Layout.Elements.Any(e => e.At == Placing.List)).Live.ListAt;
        public int Screens => _screens.Count;

        IMenuScreen IMenuGlass.Open(ScreenLayout layout, Way way, int layer)
        {
            Opened.Add(layout);
            var screen = new PaperScreen(layout, way, layer, Look, _glass);
            _screens.Add(screen);
            return screen;
        }

        public void Dispose()
        {
            Desk.End();
            _places.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            Assert.IsEmpty(Faults, "a page failed");
        }

        private MenuDesk MakeDesk(MenuWay way) =>
            new MenuDesk(this, new PlayerStore(_connection), _connection, Words, () => DateTimeOffset.FromUnixTimeMilliseconds(Server.TimeMs + (long)Time), way, Faults.Add);

        private PaperScreen? Find(string id) => _screens.Where(s => s.Layout.Elements.Any(e => e.Id == id)).OrderBy(s => s.Layer).LastOrDefault();

        /// <summary>The screen of a part, when no dark sheet lies over it.</summary>
        private PaperScreen? Over(string id)
        {
            var it = Find(id);
            return it == null || _screens.Any(s => s.Layer > it.Layer && s.Layout.Elements.Any(e => e.Part == "scrim")) ? null : it;
        }

        private static string FindRepo()
        {
            for (var d = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "strings/text.en.json"))) return d.FullName;
            return Path.GetFullPath(".."); // inside Unity the test runs from the project folder
        }

        private sealed class EmptyHome : MenuPage
        {
            public override bool HasBack => false;
            public override Way Way => Way.Fade;
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

        /// <summary>What KitScreen does around a LiveScreen.</summary>
        private sealed class PaperScreen : IMenuScreen
        {
            private readonly Look _look;
            private readonly Glass _glass;

            public PaperScreen(ScreenLayout layout, Way way, int layer, Look look, Glass glass)
            {
                (Layout, Layer, _look, _glass) = (layout, layer, look, glass);
                Placing = new Placing(glass, layout);
                Live = new LiveScreen(layout, way);
                Live.Tapped += id => Tapped?.Invoke(id);
                Live.Slid += (id, value) => Slid?.Invoke(id, value);
                Live.Swiped += (name, step) => Swiped?.Invoke(name, step);
                Live.Closed += () => Closed?.Invoke();
                Live.Build(Paint, look, glass);
            }

            public event Action<string>? Tapped;
            public event Action<string, float>? Slid;
            public event Action<string, int>? Swiped;
            public event Action? Closed;
            public ScreenLayout Layout { get; }
            public int Layer { get; }
            public Placing Placing { get; }
            public LiveScreen Live { get; }
            public Paper Paint { get; } = new Paper();
            public bool Gone { get; private set; }
            public bool Ready => Live.Built;

            public float ListAt
            {
                get => Live.ListAt;
                set => Live.ListAt = value;
            }

            public void Update(float milliseconds)
            {
                if (Gone) return;
                if (Live.Over()) Gone = true;
                else Live.Now += milliseconds;
            }

            public void Change(string id, Action<Element> change) => Live.Change(id, change);
            public void Roll(string id, long from, long to) => Live.Roll(id, from, to);
            public void Close() => Live.Close();
            public void Drop() => Gone = true;
        }

        private sealed class Paper : IKitSurface
        {
            public Dictionary<string, Hand> Hands { get; } = new Dictionary<string, Hand>();
            public Dictionary<string, Pose> Poses { get; } = new Dictionary<string, Pose>();
            public float ListAt { get; set; }
            public void List(Box window, float height) { }
            public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList) { }
            public void Alter(string part, Piece piece) { }
            public void Touch(string part, Box place, Hand hand) => Hands.Add(part, hand);
            public void Pose(string part, Pose pose) => Poses[part] = pose;
            public void Light(string part, Box place) { }
            public IReadOnlyList<Box> InkOf(Piece piece) => Array.Empty<Box>();
            public void ShowWords(bool on) { }
            public void Dispose() { }
        }
    }
}
