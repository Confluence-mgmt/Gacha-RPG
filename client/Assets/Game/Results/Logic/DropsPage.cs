using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>The second page: chests fall one after the other and open into what dropped (ChestShow), below them the Luck bonus and what the player holds now.</summary>
    public sealed class DropsPage : EndPage
    {
        /// <summary>Unity paints the show. Null, as in a test: nobody does.</summary>
        public static Func<IChestCanvas>? Canvas { get; set; }

        /// <summary>Unity says it: this player wants fewer flashes, or less movement.</summary>
        public static Func<bool>? Calm { get; set; }
        public static Func<bool>? Still { get; set; }

        private const int Row = 5;

        /// <summary>What is rare has an edge of gold, in the show and after it.</summary>
        internal const string RareEdge = "edge_chosen", RareTint = "star";
        private const float OwnAt = 520, CardsAt = 606, LuckHead = 104;
        private const string Scene = "Show";

        private readonly FinishBattleReply _reply;

        /// <summary>
        /// As large as there is room for (T-274): so many beside each other, how large each one is, and whether its name stands under it. The first that fits between the heading and the foot is taken, so a
        /// few things fill the page and fifteen still find room.
        /// </summary>
        private static readonly (int Row, float Size, float Apart, bool Names)[] Sizes =
        {
            (1, 380, 0, true), (2, 360, 460, true), (3, 290, 335, true), (3, 290, 335, false), (4, 224, 252, true), (4, 224, 252, false), (Row, 176, 198, true), (Row, 176, 196, false), (Row, 168, 184, false),
        };

        private (int Row, float Size, float Apart, bool Names) _fit = Sizes[Sizes.Length - 1];
        private float _ownAt = CardsAt, _luckAt;
        private bool _isLarge;
        private DropThing[] _own = Array.Empty<DropThing>(), _luck = Array.Empty<DropThing>(), _beside = Array.Empty<DropThing>();
        private (string Id, long Came)[] _counted = Array.Empty<(string, long)>();
        private string[] _counts = Array.Empty<string>();
        private bool[] _isShown = Array.Empty<bool>();
        private ChestShow? _show;
        private IChestCanvas? _canvas;
        private float _high;
        private bool _known, _open;

        public DropsPage(FightResult fight, FinishBattleReply reply) : base(fight) => _reply = reply;

        /// <summary>While it runs: for tests. Null: everything is open.</summary>
        public ChestShow? Now => _open ? null : _show;

        public override Task LoadAsync() => LoadConfigAsync();

        /// <summary>With the first question, for before that the page knows no config and no glass.</summary>
        private void Know()
        {
            if (_known) return;
            _known = true;
            _own = Fit(Drops.Own(_reply, Desk.Config), 3);
            _luck = Fit(_reply.Loot?.Luck ?? Array.Empty<DropThing>(), 2);
            var (first, goals) = Drops.Groups(Drops.Beside(_reply, Desk.Config), Desk.Config, Fight.Stage);
            _beside = first.Concat(goals).Take(4).ToArray();
            _firsts = Math.Min(first.Length, _beside.Length);
            // Of everything that came, also of what had no chest of its own.
            _counted = Drops.Own(_reply, Desk.Config).Concat(_reply.Loot?.Luck ?? Array.Empty<DropThing>()).Where(t => t.Kind == DropKind.Currency || t.Kind == DropKind.Material).GroupBy(t => t.Id).Take(5)
                .Select(g => (g.Key, g.Sum(t => (long)t.Count))).ToArray();
            _open = _own.Length + _luck.Length == 0;
            FitTheGlass();
            if (_open) return;
            // The foot of the page hangs at the foot of the glass, and the show is measured from the top.
            var down = _high > 0 ? _high - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow) : 0;
            (DropThing, Box, bool)[] InRow(DropThing[] things, float y) => things.Select((t, i) => (t, CardAt(y, i, things.Length), Drops.IsRare(t, Desk.Config))).ToArray();
            _show = new ChestShow(Desk.Look, InRow(_own, _ownAt), InRow(_luck, _luckAt), _counted.Select((c, i) => (c.Id, IconAt(i).Moved(0, down))).ToArray(), Calm?.Invoke() == true, Still?.Invoke() == true, 1893 + down);
            _counts = _own.Concat(_luck).Select(CountOf).ToArray();
            _isShown = new bool[_counts.Length];
            _canvas = Canvas?.Invoke();
        }

        /// <summary>Once more when the glass is another one: a phone that is unfolded, a tablet that is turned. The show has ended by then (Tick).</summary>
        private void FitTheGlass()
        {
            _high = Desk.GlassHigh;
            FitIn((_high > 0 ? _high - 2100 : 0) + 1893 - 30 - (_beside.Length > 0 ? BesideHigh : 0) - (_reply.Sold != null ? SoldHigh : 0));
        }

        /// <param name="foot">Where the cards have to end.</param>
        private void FitIn(float foot)
        {
            if (_own.Length + _luck.Length == 0) return;
            int RowsOf(int many, int row) => (many + row - 1) / row;
            float High((int Row, float Size, float Apart, bool Names) s) => s.Size + (s.Names ? 104 : Math.Max(16, s.Apart - s.Size));
            float All((int Row, float Size, float Apart, bool Names) s) => (RowsOf(_own.Length, s.Row) + RowsOf(_luck.Length, s.Row)) * High(s) + (_luck.Length > 0 ? LuckHead : 0);
            // Not wider than there are things: two stand as two, and not at the left of three.
            _fit = Sizes.Where(s => All(s) <= foot - CardsAt).DefaultIfEmpty(Sizes[Sizes.Length - 1]).First();
            _isLarge = _fit.Names;
            // What is left over goes above and below, a little more below: the eye takes that for the middle.
            _ownAt = CardsAt + Math.Max(0, (foot - CardsAt - All(_fit)) * .4f);
            _luckAt = _ownAt + RowsOf(_own.Length, _fit.Row) * High(_fit) + LuckHead;
        }

        public override IEnumerable<Element> Parts()
        {
            Know();
            if (_open && !Desk.GlassHigh.Equals(_high)) FitTheGlass();
            var words = Desk.Words;
            var ground = Place(false);
            Scenery.Lay(ground);
            yield return ground;
            foreach (var e in Scenery.Air()) yield return e;
            // The name makes room for the button that goes on with this stage or the next.
            var keeps = Desk.Player.Loaded && Quests.ByItself.IsOffered(Desk);
            foreach (var e in Strip("Stage", 392, 60, Quests.Stages.Name(Desk, Fight.Stage), x: keeps ? 10 : 150)) yield return e;
            if (keeps) yield return Make.Part("Keep", "second-button", "top", 744, 374, 320, 96, e => (e.Icon, e.Text) = ("auto", words.Text(Quests.TextIds.KeepGoing)));
            foreach (var e in Things("Drop", TextIds.Drops, TextIds.DropsNone, OwnAt, _ownAt, _own)) yield return e;
            // What he did not get is no news: no heading over nothing.
            if (_luck.Length > 0) foreach (var e in Things("Luck", TextIds.Luck, TextIds.LuckNone, _luckAt - LuckHead + 8, _luckAt, _luck)) yield return e;
            // A tap up here ends the show. The buttons at the foot work all the time.
            if (!_open) yield return Make.Part(Anywhere + "/Up", "art", "top", 0, 600, 1, 1, e => (e.Art, e.HitNumbers) = ("line", new[] { 0f, 500, 1080, 1050 }));
            if (_isLarge)
                for (var i = 0; i < _counts.Length; i++) yield return NameUnder(i);
            foreach (var e in Besides()) yield return e;
            foreach (var e in Sold()) yield return e;
            foreach (var e in Totals()) yield return e;
            foreach (var e in Buttons()) yield return e;
            if (_open) yield break;
            yield return Make.Part(Scene, "art", "top", 0, 600, 1, 1, e => e.Art = "line");
            // Over the cards that spring up, where a card has its own words later: so nothing moves when it takes their place.
            for (var i = 0; i < _counts.Length; i++) yield return CountPart(i);
            for (var i = 0; i < _counted.Length; i++) yield return CamePart(i);
            for (var i = 0; i < _counts.Length; i++)
                if (_show!.IsRare(i)) yield return NamePart(i);
        }

        private WonGround? _ground;
        private WonGround Scenery => _ground ??= new WonGround(Desk.Config, Fight.Stage);

        /// <summary>What is rare goes on shining: its edge breathes.</summary>
        private Element EdgeOf(int i)
        {
            var edge = CardOf(i).Grown(10 + 8 * (1 - (float)Math.Cos(Scenery.Here * Math.PI * 2 / 1900)) / 2);
            var (row, at) = i < _own.Length ? ("Drop", i) : ("Luck", i - _own.Length);
            return Make.Part(row + "/" + at + "/Edge", "art", "top", edge.X, edge.Y, edge.Width, edge.Height, e => (e.Art, e.Tint) = (RareEdge, RareTint));
        }

        private bool IsRareAt(int i) => Drops.IsRare(i < _own.Length ? _own[i] : _luck[i - _own.Length], Desk.Config);

        public override void Tick(float milliseconds)
        {
            if (Scenery.Passes(milliseconds))
            {
                for (var i = 0; i < WonGround.Count; i++) Change(Scenery.Spark(i));
                for (var i = 0; _open && i < _counts.Length; i++)
                    if (IsRareAt(i)) Change(EdgeOf(i));
            }
            if (_open || _show == null) return;
            // Nothing goes on behind a window, and on another glass everything stands elsewhere.
            if (Desk.PopUp != null || !Desk.GlassHigh.Equals(_high))
            {
                End();
                return;
            }
            var (landed, opened) = (_show.Landed, Opened());
            _show.Advance(milliseconds);
            if (_show.Over)
            {
                End();
                return;
            }
            if (_show.Landed > landed) Cues.Say(Cue.Chest);
            if (Opened() > opened) Cues.Say(Cue.ChestOpen);
            _canvas?.Draw(Scene, 600, _show.Spots);
            for (var i = 0; i < _isShown.Length; i++)
            {
                if (_isShown[i] || !_show.IsInPlace(i)) continue;
                _isShown[i] = true;
                Change(CountPart(i));
                if (_isLarge) Change(NameUnder(i));
            }
            for (var i = 0; i < _counted.Length; i++)
            {
                if (_show.Arrived(i) == _arrived[i]) continue;
                _arrived[i] = _show.Arrived(i);
                Cues.Say(Cue.Count);
                Change(TotalPart(i));
                Change(CamePart(i));
            }
            if (_show.Covers != _covers)
            {
                _covers = _show.Covers;
                for (var i = 0; i < _counts.Length; i++)
                {
                    Change(CountPart(i));
                    if (_isLarge) Change(NameUnder(i));
                }
            }
            if (_show.Large == _large) return;
            var before = _large;
            _large = _show.Large;
            if (before >= 0) Change(NamePart(before));
            if (_large >= 0) Change(NamePart(_large));
        }

        private readonly long[] _arrived = new long[5];
        private int _large = -1;
        private bool _covers;

        /// <summary>The common chests open as one wave, which is heard once, and the rare ones after them once more.</summary>
        private int Opened()
        {
            bool common = false, rare = false;
            for (var i = 0; i < _show!.Chests; i++)
            {
                if (_show.Now < _show.OpensAt(i)) continue;
                if (_show.IsRare(i)) rare = true;
                else common = true;
            }
            return (common ? 1 : 0) + (rare ? 1 : 0);
        }

        /// <summary>Everything is there at once.</summary>
        private void End()
        {
            if (_open) return;
            _open = true;
            Show(); // what the canvas drew goes with the parts that are no more
            _canvas?.Drop();
            _canvas = null;
        }

        public override void Left()
        {
            _canvas?.Drop();
            _canvas = null;
        }

        public override void Tapped(string id)
        {
            if (id == Anywhere + "/Up")
            {
                Cues.Say(Cue.ChestOpen);
                End();
            }
            else if (id == "Keep") AskToKeepGoing(Fight.Stage, Fight.Team);
            else if (id.StartsWith("Drop/", StringComparison.Ordinal)) Tell(_own, id);
            else if (id.StartsWith("Luck/", StringComparison.Ordinal)) Tell(_luck, id);
            else if (id.StartsWith("More/", StringComparison.Ordinal)) Tell(_beside, id);
            else base.Tapped(id);
        }

        /// <summary>Pictures alone do not say what a thing is, and its name does not say what it is for: that is said as on the page Items.</summary>
        private void Tell(DropThing[] things, string id)
        {
            var thing = things[int.Parse(id.Substring(5))];
            Desk.Open(new MessagePopUp(Game.Menu.Things.Name(Desk.Words, thing.Id), Game.Menu.Things.About(Desk.Words, Desk.Config, thing.Id) is { } about ? CountOf(thing) + "\n" + about : CountOf(thing), Desk.Words.Text(Menu.TextIds.Close)));
        }

        private string CountOf(DropThing thing) => Desk.Words.Text(TextIds.Count, ("count", Written.Number(thing.Count)));

        /// <param name="y">Where the first row begins.</param>
        private Box CardAt(float y, int i, int count)
        {
            var row = (count + Rows(count) - 1) / Rows(count); // as many in each row as in the others: four are two and two
            var here = Math.Min(row, count - i / row * row); // the last row stands in the middle
            return new Box(540 + _fit.Apart * (i % row - (here - 1) / 2f) - _fit.Size / 2, y + (_fit.Size + (_fit.Names ? 104 : Math.Max(16, _fit.Apart - _fit.Size))) * (i / row), _fit.Size, _fit.Size);
        }

        private int Rows(int many) => Math.Max(1, (many + _fit.Row - 1) / _fit.Row);

        private Box CardOf(int i) => i < _own.Length ? CardAt(_ownAt, i, _own.Length) : CardAt(_luckAt, i - _own.Length, _luck.Length);

        /// <summary>What it is, in words under it: a player who sees a thing for the first time knows no picture yet.</summary>
        private Element NameUnder(int i)
        {
            var card = CardOf(i);
            var wide = Math.Min(320, Math.Max(_fit.Size, _fit.Apart - 12));
            var thing = i < _own.Length ? _own[i] : _luck[i - _own.Length];
            return Make.Text("Name/" + i, "top", card.MiddleX - wide / 2, card.Bottom + 8, wide, 88, _open || (_isShown[i] && !_covers) ? Game.Menu.Things.Name(Desk.Words, thing.Id) : "", _fit.Size < 250 ? "small" : "label", "center", true);
        }

        /// <summary>The name of the piece that shows the thing itself: it rises out of the chest, and flies.</summary>
        internal const string ThingEnd = "/Icon";

        /// <summary>
        /// The pictures of a card, here and in the show: the plate of the kit and its thing, as large as the plate has room for (T-274: the kit made it half as wide, high up over an empty half). Equipment is
        /// painted one by one for the buttons of the fight, and the plain sign for all of it is a sword: a hammer would stand there as one.
        /// </summary>
        internal static Piece[] Pictures(string id, DropThing thing, Box at, Look look)
        {
            var card = Make.Part(id, "item-card", "top", at.X, at.Y, at.Width, at.Height, e => (e.Icon, e.Tint) = (Game.Menu.Things.Icon(thing.Id), Game.Menu.Things.Card(thing.Id)));
            var high = CountHigh(at);
            var size = Math.Min(at.Width * .78f, at.Height - high - 20);
            var itself = new Box(at.MiddleX - size / 2, at.Y + (at.Height - high - size) / 2 + 2, size, size);
            return UiKit.Parts.Build(card, at, look).Where(p => p.Kind == PieceKind.Picture)
                .Select(p => p.Id != id + ThingEnd ? p : new Piece(p.Id, p.Kind, itself) { Picture = thing.Kind == DropKind.Equipment ? BattleOverlay.FightWords.PictureOf(thing.Id) : p.Picture, Tint = thing.Kind == DropKind.Equipment ? "" : p.Tint }).ToArray();
        }

        private static float CountHigh(Box card) => card.Width < 220 ? 46 : card.Width < 300 ? 56 : 74;

        /// <summary>How many of it: as large as its card allows, at its foot.</summary>
        private static Element CountOn(string id, Box card, string text) => Make.Text(id, "top", card.X + 8, card.Bottom - CountHigh(card) - 6, card.Width - 16, CountHigh(card), text, card.Width < 220 ? "number" : card.Width < 300 ? "button" : "section", "center");

        private IEnumerable<Element> Card(string id, DropThing thing, Box at)
        {
            foreach (var p in Pictures(id, thing, at, Desk.Look))
                yield return Make.Part(p.Id, "art", "top", p.Box.X, p.Box.Y, p.Box.Width, p.Box.Height, e =>
                {
                    (e.Art, e.Tint) = (p.Picture, p.Tint == "" ? null : p.Tint);
                    if (p.Id == id) (e.Means, e.HitNumbers) = (thing.Kind + " " + thing.Id, new[] { at.X, at.Y, at.Width, at.Height });
                });
            yield return CountOn(id + "/Count", at, CountOf(thing));
        }

        /// <summary>Words lie over everything that moves, so they are gone while a rare thing stands before them.</summary>
        private Element CountPart(int i)
        {
            var (row, at) = i < _own.Length ? ("Drop", i) : ("Luck", i - _own.Length);
            var card = CardOf(i);
            return CountOn("Count/" + row + "/" + at, card, _isShown[i] && !_covers ? _counts[i] : "");
        }

        /// <summary>A rare thing says its name while it stands there large.</summary>
        private Element NamePart(int i)
        {
            var thing = i < _own.Length ? _own[i] : _luck[i - _own.Length];
            return Make.Text("Rare/" + i, "top", 90, ChestShow.NameY, 900, 70, _large == i ? Game.Menu.Things.Name(Desk.Words, thing.Id) : "", "section", "center");
        }

        /// <summary>How much has come down to a counter, over it: of a large number nobody sees that it grows.</summary>
        private Element CamePart(int i) => Make.Text("Came/" + _counted[i].Id, "bottom", 290 + 154 * i, 1842, 152, 50, _arrived[i] > 0 ? Desk.Words.Text(TextIds.More, ("count", Written.Number(_arrived[i], 100_000))) : "", "number", "center");

        private IEnumerable<Element> Things(string id, string title, string none, float head, float y, DropThing[] things)
        {
            foreach (var e in Strip(id, head, 68, Desk.Words.Text(title), "section")) yield return e;
            if (things.Length == 0) yield return Make.Text(id + "/None", "top", 90, y + 100, 900, 60, Desk.Words.Text(none), "quiet", "center");
            if (_open)
                for (var i = 0; i < things.Length; i++)
                {
                    foreach (var e in Card(id + "/" + i, things[i], CardAt(y, i, things.Length))) yield return e;
                    if (Drops.IsRare(things[i], Desk.Config)) yield return EdgeOf(id == "Drop" ? i : i + _own.Length);
                }
        }

        private int _firsts;
        private const float BesideHigh = 150, BesideAt = 1730, SoldHigh = 72;

        /// <summary>
        /// What came for the first win, and beside it what came for the goals: two groups, each with its name. It is no drop and has no chest, but it is his all the same, and the page before has counted it.
        /// </summary>
        private IEnumerable<Element> Besides()
        {
            if (_beside.Length == 0) yield break;
            const float FirstName = 196, GoalsName = 136, Gap = 12, Edge = 24;
            var goals = _beside.Length - _firsts;
            var names = (_firsts > 0 ? FirstName + Edge : 0) + (goals > 0 ? GoalsName + Edge : 0) + (_firsts > 0 && goals > 0 ? Gap : 0);
            var each = Math.Min(198, (1060 - names) / _beside.Length);
            var x = 10f;
            foreach (var (id, text, name, from, many) in new[] { ("More", TextIds.Beside, FirstName, 0, _firsts), ("Goals", TextIds.BesideGoals, GoalsName, _firsts, goals) })
            {
                if (many == 0) continue;
                // The last group goes on to the edge of the page.
                var wide = from + many == _beside.Length ? 1070 - x : Edge + name + each * many;
                yield return Make.Part(id + "/Band", "panel", "bottom", x, BesideAt, wide, 104);
                yield return Make.Text(id, "bottom", x + Edge, BesideAt + 8, name, 88, Desk.Words.Text(text), "body", "left");
                for (var i = from; i < from + many; i++)
                {
                    var (thing, at) = (_beside[i], x + Edge + name + each * (i - from));
                    yield return Make.Part("More/" + i, "art", "bottom", at, BesideAt + 16, 72, 72, e =>
                        (e.Means, e.Art, e.Tint, e.HitNumbers) = (thing.Id, "icon_" + Game.Menu.Things.Icon(thing.Id), Game.Menu.Things.Tint(thing.Id), new[] { at, BesideAt, each - 2, 104 }));
                    yield return Make.Text("More/" + i + "/Count", "bottom", at + 78, BesideAt + 20, each - 80, 64, Desk.Words.Text(TextIds.Count, ("count", Written.Number(thing.Count, 100_000))), "number");
                }
                x += wide + Gap;
            }
        }

        /// <summary>The gold of copies that were sold. It is neither a drop nor a reward, and the page before has counted it into its gold and says so.</summary>
        private IEnumerable<Element> Sold()
        {
            if (_reply.Sold == null) yield break;
            var at = BesideAt - (_beside.Length > 0 ? SoldHigh : -BesideHigh + SoldHigh);
            yield return Make.Part("Sold/Band", "panel", "bottom", 10, at, 1060, SoldHigh - 8);
            yield return Make.Text("Sold", "bottom", 40, at + 3, 1000, SoldHigh - 14, Desk.Words.Text(TextIds.SoldGold, ("count", Written.Number(_reply.Sold.Items.Sum(i => i.Count))), ("gold", Written.Number(_reply.Sold.Gold))), "body", "center");
        }

        /// <summary>What the player holds of each thing that is counted: before it has flown down without what is in the chests.</summary>
        private IEnumerable<Element> Totals()
        {
            yield return Make.Part("Total/Band", "panel", "bottom", 10, 1893, 1060, 172);
            yield return Make.Part("Total", "name-plate", "bottom", 40, 1934, 226, 90, e => (e.Text, e.Role, e.Tint) = (Desk.Words.Text(TextIds.Total), "section", "title"));
            for (var i = 0; i < _counted.Length; i++)
            {
                var (thing, at) = (_counted[i].Id, IconAt(i));
                yield return Make.Part("Total/" + thing + "/Icon", "art", "bottom", at.X, at.Y, at.Width, at.Height, e => (e.Art, e.Tint) = ("icon_" + Game.Menu.Things.Icon(thing), Game.Menu.Things.Tint(thing)));
                yield return TotalPart(i);
            }
        }

        private static Box IconAt(int i) => new Box(290 + 154 * i + 34, 1908, 84, 84);

        private Element TotalPart(int i) => Make.Text("Total/" + _counted[i].Id, "bottom", 290 + 154 * i, 1996, 152, 50, TotalOf(i), "number", "center");

        /// <summary>Empty as long as he has none of it: "x0" says that something is missing, and it is only still on its way.</summary>
        private string TotalOf(int i)
        {
            var now = Desk.Player.Count(_counted[i].Id) - (_open ? 0 : _counted[i].Came - _arrived[i]);
            if (now <= 0) return "";
            return Desk.Words.Text(TextIds.Count, ("count", Written.Number(Math.Max(0, now), 100_000)));
        }

        /// <summary>As the server gave them, one picture each. More than there is room for: the same ones together.</summary>
        private static DropThing[] Fit(DropThing[] things, int rows)
        {
            things = things.Where(t => t.Kind != DropKind.Nothing).ToArray();
            return things.Length <= rows * Row ? things : things.GroupBy(t => (t.Kind, t.Id)).Select(g => new DropThing { Kind = g.Key.Kind, Id = g.Key.Id, Count = g.Sum(t => t.Count) }).Take(rows * Row).ToArray();
        }
    }
}
