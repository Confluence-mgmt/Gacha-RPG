using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.App;
using Game.Config;
using Game.Net;
using Game.Net.Tests;
using Game.Strings;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using Element = Game.UiKit.Element;

namespace Game.Menu.Tests
{
    /// <summary>
    /// The menus without Unity: the real pages, frame, parts, times and net code. Only the glass and the wire are stand-ins. A test
    /// of a screen opens it, taps, lets time pass and reads what stands there:
    /// <code>
    /// using var menu = new PaperMenu(new MenuPlace("Units", () => new UnitsPage()));
    /// menu.Start();
    /// menu.Tap("Tabs/Units");
    /// menu.Pass(500);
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
            ("high", new Glass(1080, 2400, 90, 60)), // many phones, and the robot that plays the real app
        };

        private readonly IDisposable _places;
        private readonly string _folder;
        private readonly List<PaperScreen> _screens = new List<PaperScreen>();
        private readonly List<string> _problems = new List<string>();
        private readonly GameConnection _connection;
        private readonly Glass _glass;
        private readonly SynchronizationContext? _before;
        private readonly Queue<TaskCompletionSource<bool>> _held = new Queue<TaskCompletionSource<bool>>();
        private bool _hold;

        /// <param name="places">Those of the frame and of the feature that is tested. A Home without anything is there if none is given.</param>
        public PaperMenu(params MenuPlace[] places) : this(Glasses[0].Glass, places) { }

        public PaperMenu(Glass glass, params MenuPlace[] places)
        {
            _glass = glass;
            High = glass.Safe.Height;
            _places = MenuPlaces.Only(places.Any(p => p.Id == MenuFrame.Home) ? places : places.Prepend(new MenuPlace(MenuFrame.Home, () => new EmptyHome())).ToArray());
            _folder = Path.Combine(Path.GetTempPath(), "paper-menu-" + Guid.NewGuid().ToString("N"));
            // Unity has one that puts everything off to the next picture.
            _before = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            Server = new FakeServer { Slow = Answer };
            Player = new FakePlayer(Server);
            _connection = Server.Connect(new WaitingRequests(_folder, "1.0", () => Server.TimeMs, _problems.Add));
            Desk = MakeDesk(new MenuWay());
        }

        public float Width => _glass.Width;
        public FakeServer Server { get; }
        public FakePlayer Player { get; }
        public MenuDesk Desk { get; private set; }

        /// <summary>For whoever asks the server beside the pages.</summary>
        public GameConnection Connection => _connection;

        /// <summary>A test may make it another glass while a page stands, as the pictures of Unity do.</summary>
        public float High { get; set; }

        public Look Look { get; } = KitFiles.Plain();

        /// <summary>What a page told as a fault. A test that expects one empties it.</summary>
        public List<Exception> Faults { get; } = new List<Exception>();

        /// <summary>Every layout that was opened, in order.</summary>
        public List<ScreenLayout> Opened { get; } = new List<ScreenLayout>();

        public static string Repo { get; } = FindRepo();

        public static StringTable Words { get; } = WordFiles.LoadAsync(WordFiles.In(Repo), f => Task.FromResult(File.ReadAllText(Path.Combine(Repo, f))), id => throw new AssertionException("no words: " + id)).Result;

        public static GameConfig Config { get; } = ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(Repo, "config")));

        /// <summary>
        /// Everything happens in turn on one thread, and an answer is there at once: so a test sees the same on every machine. While
        /// this is on, answers wait. What a page shows meanwhile, and what comes after it is gone, is seen that way.
        /// </summary>
        public bool Hold
        {
            get => _hold;
            set
            {
                _hold = value;
                while (!_hold && _held.Count > 0) _held.Dequeue().SetResult(true);
            }
        }

        /// <summary>So many milliseconds each answer takes from now on, as on a real line: a page that draws itself right after it has sent something does so before the answer. 0: it is there at once.</summary>
        public float Late { get; set; }

        private readonly Queue<(float At, TaskCompletionSource<bool> Turn)> _late = new Queue<(float, TaskCompletionSource<bool>)>();

        /// <summary>The oldest answer that waits (Hold) comes, and no other.</summary>
        public void LetOneCome() => _held.Dequeue().SetResult(true);

        /// <summary>Signs in and opens Home.</summary>
        public void Start()
        {
            var login = _connection.LoginAsync(new byte[32]);
            if (!login.IsCompleted) throw new AssertionException("the stand-in did not answer in turn");
            login.GetAwaiter().GetResult();
            Server.Arrived.Clear();
            Desk.Start();
            Pass(1000);
        }

        /// <summary>Another scene, and back from it: the way is the same.</summary>
        public void ComeBack()
        {
            Desk.End();
            Assert.IsEmpty(_screens.Where(s => !s.Gone).Select(s => s.Layer + " " + s.Layout.Name), "a screen was left behind");
            Desk = MakeDesk(Desk.Way);
            Desk.Start();
            Pass(1000);
        }

        /// <summary>Time passes, picture by picture. The clock of the server goes on too.</summary>
        public void Pass(float milliseconds)
        {
            for (var left = milliseconds; left > .01f; left -= Picture)
            {
                var step = Math.Min(left, Picture);
                Time += step;
                while (_late.Count > 0 && _late.Peek().At <= Time) _late.Dequeue().Turn.SetResult(true);
                foreach (var s in _screens.ToArray()) s.Update(step);
                _screens.RemoveAll(s => s.Gone);
                Desk.Tick(step);
                if (Twice != null) Watch();
                if (!BuildsLater) continue;
                _screens.RemoveAll(s => s.Gone);
                foreach (var s in _screens) s.Build();
            }
        }

        public float Time { get; private set; }

        /// <summary>A finger goes down and up. False when nothing there takes it: it is dull, still loading, or something lies over it.</summary>
        public bool Tap(string id)
        {
            // Whoever taps here has looked first. Hurry is the one who has not.
            for (var waited = 0f; waited < 1000 && Over(id)?.Live is { IsClosing: false } live && live.MayPress?.Invoke(id, Touching.None) == false; waited += Picture) Pass(Picture);
            return Hurry(id);
        }

        /// <summary>A finger that comes down now, whatever has just come to lie there (Haste). False: it has pressed nothing.</summary>
        public bool Hurry(string id)
        {
            if (LastsMs > 0)
            {
                var counts = Over(id)?.Live.MayPress?.Invoke(id, Touching.None) != false;
                if (!Down(id)) return false;
                var held = Over(id);
                var (place, layout, part) = (held?.Paint.Places.TryGetValue(id, out var box) == true ? box : default, held?.Layout.Name ?? "", held?.Live.Part(id));
                Pass(LastsMs);
                if (Twice != null && counts && part != null) _watched = (place, layout, part, Time);
                Lift();
                return counts;
            }
            var screen = Over(id);
            if (screen == null || !screen.Live.Press(id)) return false;
            if (Twice != null && screen.Paint.Places.TryGetValue(id, out var at)) _watched = (at, screen.Layout.Name, screen.Live.Part(id), Time);
            screen.Live.LetGo(id, true);
            return true;
        }

        /// <summary>After each tap, for as long as a second one of a quick finger can follow: what it would press there that the first did not mean, and no rule keeps it from.</summary>
        public static Action<string>? Twice { get; set; }
        private (Box At, string Page, Element Was, float Time)? _watched;

        /// <summary>So long each tap presses. 0: no time at all, as most tests have it.</summary>
        public static float LastsMs { get; set; }

        private void Watch()
        {
            if (!(_watched is { } w)) return;
            if (Time - w.Time > 300)
            {
                _watched = null;
                return;
            }
            foreach (var s in _screens.Where(s => !s.Gone && !s.Live.IsClosing).OrderByDescending(s => s.Layer).ThenByDescending(s => _screens.IndexOf(s)))
                foreach (var id in s.Layout.Elements.Select(e => e.Id).Reverse())
                {
                    if (!s.Paint.Places.TryGetValue(id, out var box) || box.X > w.At.MiddleX || box.Right < w.At.MiddleX || box.Y > w.At.MiddleY || box.Bottom < w.At.MiddleY) continue;
                    var e = s.Live.Part(id);
                    if (!Parts.Answers(e) || e.Id == "Shade") return;
                    var same = s.Layout.Name == w.Page && id == w.Was.Id && e.Means == w.Was.Means && (e.Text == w.Was.Text || e.Means != null);
                    if (!same && id != MenuFrame.Back && s.Live.MayPress?.Invoke(id, Touching.None) != false) Twice!($"{w.Page}/{w.Was.Id}'{w.Was.Text}' => {s.Layout.Name}/{id}'{e.Text}' after {Time - w.Time:0}");
                    return;
                }
        }

        /// <summary>As in Unity: a screen that is opened is built at the end of the same picture, and not at once. So two can be opened before one is there.</summary>
        public bool BuildsLater { get; set; }

        /// <summary>Each time a screen takes the place of another: the one before, and the next one.</summary>
        public static Action<ScreenLayout, ScreenLayout>? Handed { get; set; }

        /// <summary>Each screen that is opened.</summary>
        public static Action<ScreenLayout>? Drawn { get; set; }

        /// <summary>A finger goes down on a part and stays there, whatever the page does. Lift and Slip say what it does next. False: nothing there takes it.</summary>
        public bool Down(string id)
        {
            // The one that is about to take its place is not built yet: then the finger comes down on the one before, as on the glass.
            if (Over(id) is not { } screen) return false;
            if (!screen.Live.Built) screen = _screens.LastOrDefault(s => s.Layer == screen.Layer && !s.Gone && !s.Live.IsClosing && s.Paint.Hands.ContainsKey(id)) ?? screen;
            if (!screen.Paint.Hands.TryGetValue(id, out var hand)) return false;
            screen.Paint.Held = id;
            hand.Down(FingerX, FingerY);
            return true;
        }

        private const float FingerX = 500, FingerY = 800;

        /// <summary>The finger goes so far aside and down, and stays.</summary>
        public void Slip(float aside, float down) => Holding()?.Move(FingerX + aside, FingerY + down);

        /// <summary>The finger leaves the glass. inside: as the glass sees it, the part is still under it.</summary>
        public void Lift(bool inside = true)
        {
            var hand = Holding();
            foreach (var s in _screens) s.Paint.Held = null;
            hand?.Up(inside);
        }

        /// <summary>Who holds the finger. What is gone from the glass holds nothing.</summary>
        private Hand? Holding() => _screens.Where(s => !s.Gone && s.Paint.Held != null).Select(s => s.Paint.Hands[s.Paint.Held!]).SingleOrDefault();

        /// <summary>In this very picture a screen stands there that gives this part to a finger.</summary>
        public bool IsFelt(string id) => _screens.Any(s => !s.Gone && !s.Live.IsClosing && s.Paint.Hands.ContainsKey(id));

        /// <summary>Where a finger is felt. The glass lays that out when the page is built: a button that is built beside the glass and comes in later is seen, and dead. Tap does not ask for it.</summary>
        public Box Finger(string id) => Over(id)!.Paint.Places[id];

        public void Swipe(string id, int way)
        {
            var hand = Over(id)!.Paint.Hands[id];
            hand.Down(500, 800);
            hand.Move(500 - 200 * way, 800);
            hand.Up(true);
        }

        /// <summary>A finger pulls a part down (Element.Pull), step by step, and stays there. letGo: and then it goes.</summary>
        public void Pull(string id, float down, bool letGo = false)
        {
            var hand = Over(id)!.Paint.Hands[id];
            hand.Down(540, 800);
            for (var y = 0f; y < down; y += 40) hand.Move(540, 800 + y);
            hand.Move(540, 800 + down);
            if (letGo) hand.Up(true);
        }

        public bool Has(string id) => Find(id) != null;

        /// <summary>What a part says now, as the player sees it.</summary>
        public Element Part(string id) => (Find(id) ?? throw new AssertionException("there is no " + id + " but " + string.Join(", ", Ids))).Live.Part(id);

        /// <summary>Its place on the glass, with everything that moves it now. As drawn, also with the largest words: those are held against the reference, and Pieces says where all is.</summary>
        public Box Place(string id)
        {
            var screen = Find(id)!;
            var pose = screen.Paint.Poses[id];
            var box = screen.Placing.With(1).Rect(screen.Live.Part(id));
            return new Box(box.X + pose.Side, box.Y + pose.Move, box.Width, box.Height);
        }

        public Pose Pose(string id) => Find(id)!.Paint.Poses[id];

        /// <summary>How far beside its place a part is seen, and how much of it. Two screens may have it for a moment, and then only one of them shows it.</summary>
        public (float Side, float Move, float Alpha) Shown(string id)
        {
            var seen = _screens.Where(s => s.Layout.Elements.Any(e => e.Id == id)).Select(s => s.Paint.Poses[id]).Where(p => p.Alpha > 0).ToArray();
            if (seen.Length != 1) throw new AssertionException(id + " is seen " + seen.Length + " times");
            return (seen[0].Side, seen[0].Move, seen[0].Alpha);
        }

        public IEnumerable<string> Ids => _screens.OrderBy(s => s.Layer).SelectMany(s => s.Layout.Elements).Select(e => e.Id);

        /// <summary>Everything that is drawn, from the back to the front: for a preview, and to check that nothing lies over another.</summary>
        public IEnumerable<Piece> Pieces => _screens.OrderBy(s => s.Layer).SelectMany(s => s.Live.Pieces);

        /// <summary>Writes what stands there now to client/Build, which is not in the repo. UiKit/Preview~/preview.mjs makes a picture of it.</summary>
        public void WritePieces(string page, string glass) =>
            PreviewFile.Write(Path.Combine(Repo, "client/Build"), page, glass, Moved().ToArray(), Look, _glass);

        /// <summary>The pieces where they are now, in a list that was pushed up and while they come in.</summary>
        public IEnumerable<Piece> Moved()
        {
            foreach (var screen in _screens.OrderBy(s => s.Layer))
            {
                var pieces = screen.Live.Pieces.ToLookup(p => Owner(screen.Layout, p)); // once for a screen: a long list has hundreds of parts
                foreach (var e in Composer.Order(screen.Layout.Elements))
                {
                    var pose = screen.Paint.Poses[e.Id];
                    if (pose.Alpha <= 0) continue;
                    var up = e.At == Placing.List ? screen.Live.ListAt * screen.Placing.ListTaller : 0;
                    foreach (var p in pieces[e.Id])
                        yield return new Piece(p.Id, p.Kind, new Box(p.Box.X + pose.Side, p.Box.Y + pose.Move - up, p.Box.Width, p.Box.Height))
                        {
                            Picture = p.Picture,
                            Tint = p.Tint,
                            Cover = p.Cover,
                            Share = p.Share,
                            Turn = p.Turn,
                            Text = p.Text,
                            Scale = p.Scale,
                            Role = p.Role,
                            WordColor = p.WordColor,
                            Bare = p.Bare,
                            Align = p.Align,
                            Lines = p.Lines,
                            Counts = p.Counts,
                            Hit = p.Hit,
                            Part = p.Part,
                            Window = p.Window,
                        };
                }
            }
        }

        /// <summary>Top/Gold/Icon belongs to Top/Gold and not to Top, which is a part of its own.</summary>
        private static string Owner(ScreenLayout layout, Piece piece) =>
            layout.Elements.Select(e => e.Id).Where(id => piece.Id == id || piece.Id.StartsWith(id + "/", StringComparison.Ordinal)).OrderByDescending(id => id.Length).First();

        public void Scroll(float to) => _screens.Last(s => s.Layout.Elements.Any(e => e.At == Placing.List)).Live.ListAt = to;
        /// <summary>How often a part was built since the last question. A list that a finger moves builds nothing.</summary>
        public int Built() => _screens.Sum(s => s.Paint.TakeBuilt());

        public float ListAt => _screens.Last(s => s.Layout.Elements.Any(e => e.At == Placing.List)).Live.ListAt;
        public int Screens => _screens.Count;

        IMenuScreen IMenuGlass.Open(ScreenLayout layout, Way way, int layer)
        {
            Opened.Add(layout);
            Drawn?.Invoke(layout);
            var screen = new PaperScreen(layout, way, layer, Look, _glass, BuildsLater);
            _screens.Add(screen);
            return screen;
        }

        public void Dispose()
        {
            Desk.End();
            SynchronizationContext.SetSynchronizationContext(_before);
            _places.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            Assert.IsEmpty(Faults, "a page failed");
        }

        private Task Answer()
        {
            if (!_hold && Late <= 0) return Task.CompletedTask;
            var turn = new TaskCompletionSource<bool>();
            if (!_hold)
            {
                _late.Enqueue((Time + Late, turn));
                return turn.Task;
            }
            _held.Enqueue(turn);
            return turn.Task;
        }

        private MenuDesk MakeDesk(MenuWay way) =>
            new MenuDesk(this, new PlayerStore(_connection), _connection, Words, Config, () => DateTimeOffset.FromUnixTimeMilliseconds(Server.TimeMs + (long)Time), way, Faults.Add);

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

            public PaperScreen(ScreenLayout layout, Way way, int layer, Look look, Glass glass, bool later)
            {
                (Layout, Layer, _look, _glass) = (layout, layer, look, glass);
                Placing = new Placing(glass, layout, look.LetterScale);
                Live = new LiveScreen(layout, way);
                Live.Tapped += id => Tapped?.Invoke(id);
                Live.Slid += (id, value) => Slid?.Invoke(id, value);
                Live.Swiped += (name, step) => Swiped?.Invoke(name, step);
                Live.Closed += () => Closed?.Invoke();
                if (!later) Build();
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

            /// <summary>Right before the first picture of it, as KitScreen does it.</summary>
            public void Build()
            {
                if (!Live.Built) Live.Build(Paint, _look, _glass);
            }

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

            public Func<string, Touching, bool>? MayPress { set => Live.MayPress = value; }
            public void Change(string id, Action<Element> change) => Live.Change(id, change);
            public void Roll(string id, long from, long to) => Live.Roll(id, from, to);
            public void HandTo(IMenuScreen next)
            {
                Handed?.Invoke(Layout, ((PaperScreen)next).Layout);
                Live.HandTo(((PaperScreen)next).Live);
            }

            public void Close() => Live.Close();
            public void Drop() => Gone = true;
        }

        private sealed class Paper : IKitSurface
        {
            public Dictionary<string, Hand> Hands { get; } = new Dictionary<string, Hand>();
            public Dictionary<string, Pose> Poses { get; } = new Dictionary<string, Pose>();
            public float ListAt { get; set; }
            public void List(Box window, float height) { }
            private readonly Dictionary<string, Box> _boxes = new Dictionary<string, Box>();
            private int _built;

            public int TakeBuilt()
            {
                var built = _built;
                _built = 0;
                return built;
            }

            public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList) => (_built, _boxes[part]) = (_built + 1, box);

            /// <summary>The place of the finger goes along: it lies in the part.</summary>
            public void Move(string part, Box box)
            {
                if (Places.TryGetValue(part, out var place)) Places[part] = place.Moved(box.X - _boxes[part].X, box.Y - _boxes[part].Y);
                _boxes[part] = box;
            }
            public void Alter(string part, Piece piece) { }
            /// <summary>The part that holds the finger (CapturePointer): all that the finger does goes there, wherever it is.</summary>
            public string? Held { get; set; }
            public void Hold(string part, IKitSurface before)
            {
                Assert.AreEqual(part, ((Paper)before).Held);
                (Held, ((Paper)before).Held) = (part, null);
            }

            /// <summary>Where a finger can go down. The glass lays it out once, when the screen is built, and only what moves by Move takes it along: the rows of a list, and a banner.</summary>
            public Dictionary<string, Box> Places { get; } = new Dictionary<string, Box>();

            public void Touch(string part, Box place, Hand hand)
            {
                Hands.Add(part, hand);
                Places.Add(part, place);
            }
            public void Pose(string part, Pose pose) => Poses[part] = pose;
            public void LetThrough() => Assert.Fail("a page of the menus lets a finger through: what lies behind it may buy, pull or spend (T-270)");
            public void Vanish() { }
            public void Light(string part, Box place) { }
            public IReadOnlyList<Box> InkOf(Piece piece) => Array.Empty<Box>();
            public void ShowWords(bool on) { }
            public void Dispose() { }
        }
    }
}
