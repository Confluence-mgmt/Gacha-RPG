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

        internal const int Row = 5;

        /// <summary>What is rare has an edge of gold, in the show and after it.</summary>
        internal const string RareEdge = "edge_chosen", RareTint = "star";
        private const float Step = 184, Tile = 168, OwnAt = 520, LuckAt = 1168;
        private const string Scene = "Show";

        private readonly FinishBattleReply _reply;
        /// <summary>A few things and no luck: then they have the whole page, large and with their names. Those are the first finds, and every small battle after them.</summary>
        private const int MostLarge = 6;
        private bool _isLarge;
        private DropThing[] _own = Array.Empty<DropThing>(), _luck = Array.Empty<DropThing>();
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
            // Of everything that came, also of what had no chest of its own.
            _counted = Drops.Own(_reply, Desk.Config).Concat(_reply.Loot?.Luck ?? Array.Empty<DropThing>()).Where(t => t.Kind == DropKind.Currency || t.Kind == DropKind.Material).GroupBy(t => t.Id).Take(5)
                .Select(g => (g.Key, g.Sum(t => (long)t.Count))).ToArray();
            _open = _own.Length + _luck.Length == 0;
            _isLarge = _luck.Length == 0 && _own.Length <= MostLarge;
            if (_open) return;
            _high = Desk.GlassHigh;
            // The foot of the page hangs at the foot of the glass, and the show is measured from the top.
            var down = _high > 0 ? _high - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow) : 0;
            (DropThing, Box, bool)[] Row(DropThing[] things, float y) => things.Select((t, i) => (t, CardAt(y, i, things.Length), Drops.IsRare(t, Desk.Config))).ToArray();
            _show = new ChestShow(Desk.Look, Row(_own, OwnAt), Row(_luck, LuckAt), _counted.Select((c, i) => (c.Id, IconAt(i).Moved(0, down))).ToArray(), Calm?.Invoke() == true, Still?.Invoke() == true, 1893 + down);
            _counts = _own.Concat(_luck).Select(CountOf).ToArray();
            _isShown = new bool[_counts.Length];
            _canvas = Canvas?.Invoke();
        }

        public override IEnumerable<Element> Parts()
        {
            Know();
            var words = Desk.Words;
            yield return Place(false);
            // The name makes room for the button that goes on with this stage or the next.
            var keeps = Desk.Player.Loaded && Quests.ByItself.IsOffered(Desk);
            foreach (var e in Strip("Stage", 392, 60, Quests.Stages.Name(Desk, Fight.Stage), x: keeps ? 10 : 150)) yield return e;
            if (keeps) yield return Make.Part("Keep", "second-button", "top", 744, 374, 320, 96, e => (e.Icon, e.Text) = ("auto", words.Text(Quests.TextIds.KeepGoing)));
            foreach (var e in Things("Drop", TextIds.Drops, TextIds.DropsNone, OwnAt, _own)) yield return e;
            // What he did not get is no news: no heading over nothing.
            if (_luck.Length > 0) foreach (var e in Things("Luck", TextIds.Luck, TextIds.LuckNone, LuckAt, _luck)) yield return e;
            // A tap up here ends the show. The buttons at the foot work all the time.
            if (!_open) yield return Make.Part(Anywhere + "/Up", "art", "top", 0, 600, 1, 1, e => (e.Art, e.HitNumbers) = ("line", new[] { 0f, 500, 1080, 1050 }));
            if (_isLarge)
                for (var i = 0; i < _own.Length; i++) yield return NameUnder(i);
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

        public override void Tick(float milliseconds)
        {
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
            else base.Tapped(id);
        }

        /// <summary>What a thing is for: this and its id. They are the words of the page Items (Home).</summary>
        private const string About = "home.about.";

        /// <summary>Pictures alone do not say what a thing is, and its name does not say what it is for: that is said as on the page Items.</summary>
        private void Tell(DropThing[] things, string id)
        {
            var thing = things[int.Parse(id.Substring(5))];
            Desk.Open(new MessagePopUp(Game.Menu.Things.Name(Desk.Words, thing.Id), Game.Menu.Things.Words(Desk.Words, About, thing.Id) is { } about ? CountOf(thing) + "\n" + about : CountOf(thing), Desk.Words.Text(Menu.TextIds.Close)));
        }

        private string CountOf(DropThing thing) => Desk.Words.Text(TextIds.Count, ("count", Written.Number(thing.Count)));

        private Box CardAt(float y, int i, int count)
        {
            if (!_isLarge) return new Box(88 + Step * (i % Row), y + 88 + Step * (i / Row), Tile, Tile);
            // One or two beside each other, four as two and two, five and six in threes; the last row stands in the middle.
            var row = count <= 2 ? count : count == 4 ? 2 : 3;
            var (size, wide, high) = row == 3 ? (270f, 330f, 430f) : (330f, 440f, 500f);
            var here = Math.Min(row, count - i / row * row);
            return new Box(540 + wide * (i % row - (here - 1) / 2f) - size / 2, y + 100 + high * (i / row), size, size);
        }

        /// <summary>What it is, in words under it: a player who sees a thing for the first time knows no picture yet.</summary>
        private Element NameUnder(int i)
        {
            var card = CardAt(OwnAt, i, _own.Length);
            return Make.Text("Name/" + i, "top", card.MiddleX - 160, card.Bottom + 10, 320, 96, _open || (_isShown[i] && !_covers) ? Game.Menu.Things.Name(Desk.Words, _own[i].Id) : "", "label", "center", true);
        }

        /// <summary>The name of the piece that shows the thing itself: it rises out of the chest, and flies.</summary>
        internal const string ThingEnd = "/Icon";

        private static Element Plain(string id, DropThing thing, string count, Box at) => Make.Part(id, "item-card", "top", at.X, at.Y, at.Width, at.Height, e =>
            (e.Icon, e.Tint, e.Text) = (Game.Menu.Things.Icon(thing.Id), Game.Menu.Things.Tint(thing.Id), count));

        /// <summary>
        /// The pictures of a card, here and in the show. Equipment is painted one by one for the buttons of the fight, and the plain sign for all of it is a sword: a hammer would stand there as one.
        /// </summary>
        internal static Piece[] Pictures(string id, DropThing thing, Box at, Look look)
        {
            var all = UiKit.Parts.Build(Plain(id, thing, "", at), at, look).Where(p => p.Kind == PieceKind.Picture).ToArray();
            if (thing.Kind != DropKind.Equipment) return all;
            return all.Select(p => p.Id != id + ThingEnd ? p : new Piece(p.Id, p.Kind, PaintedAt(at)) { Picture = BattleOverlay.FightWords.PictureOf(thing.Id) }).ToArray();
        }

        private static Box PaintedAt(Box card) => new Box(card.MiddleX - card.Width * .32f, card.Y + card.Width * .07f, card.Width * .64f, card.Width * .64f);

        private IEnumerable<Element> Card(string id, DropThing thing, Box at)
        {
            if (thing.Kind != DropKind.Equipment)
            {
                yield return Plain(id, thing, CountOf(thing), at);
                yield break;
            }
            // The card of the kit knows only signs, so this one is laid together from its plate, the painting and the words.
            foreach (var p in Pictures(id, thing, at, Desk.Look))
                yield return Make.Part(p.Id, "art", "top", p.Box.X, p.Box.Y, p.Box.Width, p.Box.Height, e =>
                {
                    (e.Art, e.Tint) = (p.Picture, p.Tint == "" ? null : p.Tint);
                    if (p.Id == id) e.HitNumbers = new[] { at.X, at.Y, at.Width, at.Height };
                });
            yield return Make.Text(id + "/Count", "top", at.X + 8, at.Bottom - 50, at.Width - 16, 42, CountOf(thing), "small", "center");
        }

        /// <summary>Words lie over everything that moves, so they are gone while a rare thing stands before them.</summary>
        private Element CountPart(int i)
        {
            var (row, y, at) = i < _own.Length ? ("Drop", OwnAt, i) : ("Luck", LuckAt, i - _own.Length);
            var card = CardAt(y, at, i < _own.Length ? _own.Length : _luck.Length);
            return Make.Text("Count/" + row + "/" + at, "top", card.X + 8, card.Bottom - 50, card.Width - 16, 42, _isShown[i] && !_covers ? _counts[i] : "", "small", "center");
        }

        /// <summary>A rare thing says its name while it stands there large.</summary>
        private Element NamePart(int i)
        {
            var thing = i < _own.Length ? _own[i] : _luck[i - _own.Length];
            return Make.Text("Rare/" + i, "top", 90, ChestShow.NameY, 900, 70, _large == i ? Game.Menu.Things.Name(Desk.Words, thing.Id) : "", "section", "center");
        }

        /// <summary>How much has come down to a counter, over it: of a large number nobody sees that it grows.</summary>
        private Element CamePart(int i) => Make.Text("Came/" + _counted[i].Id, "bottom", 290 + 154 * i, 1842, 152, 50, _arrived[i] > 0 ? Desk.Words.Text(TextIds.More, ("count", Written.Number(_arrived[i], 100_000))) : "", "number", "center");

        private IEnumerable<Element> Things(string id, string title, string none, float y, DropThing[] things)
        {
            foreach (var e in Strip(id, y, 68, Desk.Words.Text(title), "section")) yield return e;
            if (things.Length == 0) yield return Make.Text(id + "/None", "top", 90, y + 100, 900, 60, Desk.Words.Text(none), "quiet", "center");
            if (_open)
                for (var i = 0; i < things.Length; i++)
                {
                    foreach (var e in Card(id + "/" + i, things[i], CardAt(y, i, things.Length))) yield return e;
                    if (!Drops.IsRare(things[i], Desk.Config)) continue;
                    var edge = CardAt(y, i, things.Length).Grown(8);
                    yield return Make.Part(id + "/" + i + "/Edge", "art", "top", edge.X, edge.Y, edge.Width, edge.Height, e => (e.Art, e.Tint) = (RareEdge, RareTint));
                }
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
