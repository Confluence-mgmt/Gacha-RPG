using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Impact;
using Game.Menu;
using Game.UiKit;

namespace Game.SummonScreens
{
    /// <summary>
    /// The player opens the portal and sees who comes (docs/DESIGN_ADDON.md, 8). It lies over everything, wherever the player is. The part
    /// called Close is Skip while it runs and OK at the end, so the back gesture of the phone does the same.
    /// </summary>
    public sealed class RevealPopUp : MenuPopUp
    {
        /// <summary>So far a finger pulls until the portal opens, and so long it takes by itself after a tap.</summary>
        public const float DragWay = 400, DragTime = 350;

        /// <summary>At the end they come one after the other, so far apart, each a little too large at first, and the best one last, after a breath, with a ring of light round it. Milliseconds.</summary>
        public const float Apart = 60, Lands = 120, Breath = 120, BestShines = 350;
        private const float TooLarge = .15f;

        /// <summary>To the side of every glass, for what is not there now: nothing is built anew while the portal is open.</summary>
        private const float Away = 3000;

        /// <summary>All of the portal hangs around the middle of the glass, so that whoever steps out of it has the same way on each.</summary>
        private const float Middle = 730, FootY = 1560, RingSize = 760, LightSize = 528;

        /// <summary>The ring makes a third of a turn under the finger, and then goes on slowly: degrees, and degrees in a second.</summary>
        private const float DragTurn = 120, RingTurns = 9, LightTurns = 14;

        /// <summary>The eight jewels of the painted ring, seen from its middle in shares of its size.</summary>
        private static readonly (float X, float Y)[] Jewels = { (0, -.413f), (.319f, -.263f), (.413f, 0), (.319f, .263f), (0, .413f), (-.344f, .244f), (-.419f, 0), (-.319f, -.263f) };

        /// <summary>Unity says it: this player wants less movement, so nothing turns.</summary>
        public static Func<bool>? Still { get; set; }

        /// <summary>Unity makes the sound of the moment it opens.</summary>
        public static Action<Sound, float>? Opened { get; set; }

        /// <summary>Unity says it: this player wants fewer flashes, so nothing bursts.</summary>
        public static Func<bool>? Calm { get; set; }

        private readonly RevealCard[] _cards;
        private readonly Reveal _reveal;
        private readonly (long Now, long SureAt)? _guarantee;
        private readonly Action? _seen, _again;
        private float _pulled, _most, _was, _sinceOpen, _here;
        private float? _falls;
        private int _heard = -1;
        private bool _back;
        private bool _all;

        /// <summary>Since all of them began to come. Infinite: they stand.</summary>
        private float _came = float.PositiveInfinity;

        /// <param name="guarantee">How many pulls the player has made since the last best one, and by which the next is sure. Null: there is none.</param>
        /// <param name="seen">Called once, when the player sees all of it.</param>
        /// <param name="again">What the button Again does. Null: no such button.</param>
        public RevealPopUp(RevealCard[] cards, (long Now, long SureAt)? guarantee, Action? seen, Action? again)
        {
            (_cards, _guarantee, _seen, _again) = (cards, guarantee, seen, again);
            _reveal = new Reveal(cards);
        }

        public Reveal Now => _reveal;

        public override IEnumerable<Element> Parts() => _all ? All() : Scene().Select(Placed);

        public override void Slid(string id, float value)
        {
            if (id != "Handle") return;
            // Letting go comes as 0, and right after it comes the tap.
            if (value <= 0) (_was, _most) = (_most, 0);
            _most = Math.Max(_most, value);
            if (_reveal.Beat != Beat.Wait || _falls != null) return;
            _back = value <= 0; // the ring turns back, it does not jump
            if (_back) return;
            _pulled = Math.Min(DragWay, value);
            if (_pulled >= DragWay) Open();
            else Move();
        }

        public override void Tapped(string id)
        {
            if (_all && !AllStand)
            {
                // A tap shows all, and does nothing else: no finger that was still hurrying goes or pulls again.
                Stand();
                return;
            }
            switch (id)
            {
                case "Close" when _all:
                    Desk.Close(this);
                    break;
                case "Close":
                    _reveal.Skip();
                    Move();
                    break;
                case "Again" when _all:
                    Desk.Close(this);
                    _again?.Invoke();
                    break;
                // The end of a pull is no tap: too short, and the ring turns back; long enough, and it is open already.
                case "Handle" when _was > Hand.Slip:
                    _was = 0;
                    break;
                case "Handle":
                case "Open":
                case "Night":
                    if (_reveal.Beat != Beat.Wait) _reveal.Hurry();
                    else if (id != "Night") (_falls, _back) = (_falls ?? DragTime * _pulled / DragWay, false); // from where it hangs now
                    Move();
                    break;
            }
        }

        public override void Tick(float milliseconds)
        {
            if (_all)
            {
                if (!IsComing) return;
                var before = _came;
                _came += milliseconds;
                // Only those who move now: whoever stands is not built again.
                for (var i = 0; i < _cards.Length; i++)
                    if (_came >= ComesAt(i) && before < ComesAt(i) + Lands)
                        foreach (var e in One(i)) Change(e);
                Change(BestRing());
                if (_came >= AllStandAt) _came = float.PositiveInfinity;
                return;
            }
            _here += milliseconds;
            if (_reveal.Beat != Beat.Wait)
            {
                _sinceOpen += milliseconds;
                _reveal.Advance(milliseconds);
            }
            else if (_falls != null)
            {
                _falls += milliseconds;
                _pulled = DragWay * Math.Min(1, _falls.Value / DragTime);
                if (_falls >= DragTime)
                {
                    Open();
                    return;
                }
            }
            else if (_back) _pulled = Math.Max(0, _pulled - milliseconds * DragWay / DragTime);
            else if (IsStill) return; // it waits, and nothing moves
            Move();
        }

        private static bool IsStill => Still?.Invoke() == true;

        private void Open()
        {
            _pulled = DragWay;
            _reveal.Open();
            Hear(Sound.Portal);
            Move();
        }

        /// <summary>Each portal that opens is heard once, and the ones after the first more softly.</summary>
        private void Hear(Sound sound)
        {
            if (_heard == _reveal.LastOpened) return;
            Opened?.Invoke(sound, _heard < 0 ? 1 : .55f);
            _heard = _reveal.LastOpened;
        }

        private void Move()
        {
            Hear(Sound.PortalShort);
            if (_reveal.Beat == Beat.All)
            {
                if (_all) return;
                _all = true;
                if (_cards.Length > 1 && !IsStill) _came = 0;
                Show();
                _seen?.Invoke();
                return;
            }
            foreach (var e in Scene()) Change(Placed(e));
        }

        private RevealCard Card => _cards[Math.Min(_reveal.Card, _cards.Length - 1)];

        /// <summary>Always the same parts in the same order. What is not to be seen now stands beside the glass.</summary>
        private IEnumerable<Element> Scene()
        {
            var (beat, t, words, card) = (_reveal.Beat, _reveal.Since, Desk.Words, Card);
            var ease = Desk.Look.Ease("arrive");
            float To(float from, float time) => ease.At(Math.Max(0, t - from) / time);
            var tint = Reveal.TintOf(card.Tier);
            var rings = beat == Beat.Rings;
            var lands = beat == Beat.Run || beat == Beat.Meet || beat == Beat.Arrive;
            var stands = lands || beat == Beat.Art;
            var waits = beat == Beat.Wait;

            yield return Make.Part("Ground", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = ("place", "cover"));
            yield return Make.Part("Night", "scrim", "fill", 0, 0, 1080, 2340);

            // The portal tears the air open to both sides, only for an Ascended one: seen without its color too.
            var open = rings && card.Tier >= SummonTier.Ascended ? To(300, 400) : stands && card.Tier >= SummonTier.Ascended ? 1 : 0;
            yield return Picture("Tear", "tear", "middle", 540, Middle, 1300 * open, 620 * (.4f + .6f * open), tint);

            // The light in it, and over that its own shine in the color of the one who comes, from the middle outwards.
            var spin = IsStill ? 0 : _here / 1000 * LightTurns;
            yield return Picture("Portal/Light", "portal_light", "middle", 540, Middle, LightSize, LightSize, "", e => e.Turn = spin);
            var shine = rings ? LightSize * To(0, 250) : stands ? LightSize : 0;
            yield return Picture("Portal/Shine", "portal_shine", "middle", 540, Middle, shine, shine, tint, e => e.Turn = spin);

            var turn = IsStill ? 0 : DragTurn * _pulled / DragWay + _sinceOpen / 1000 * RingTurns;
            yield return Picture("Portal", "portal_ring", "middle", 540, Middle, RingSize, RingSize, "", e => e.Turn = turn);
            // One jewel after the other lights up under the finger. All eight: it opens.
            var lit = waits ? (int)(_pulled / DragWay * Jewels.Length + .01f) : Jewels.Length;
            for (var i = 0; i < Jewels.Length; i++)
            {
                var (sin, cos) = ((float)Math.Sin(turn * Math.PI / 180), (float)Math.Cos(turn * Math.PI / 180));
                var (x, y) = (Jewels[i].X * RingSize, Jewels[i].Y * RingSize);
                var glow = i < lit ? 170 : 0;
                yield return Picture("Rune/" + (i + 1), "rune", "middle", 540 + x * cos - y * sin, Middle + x * sin + y * cos, glow, glow, "crystal");
            }

            var count = Reveal.RingsOf(card.Tier);
            for (var i = 0; i < 5; i++)
            {
                var size = rings && i < count ? (700 + 120 * i) * To(150 * i, 420) : 0; // one outside of the other, so that they can be counted
                yield return Picture("Light/" + (i + 1), "light_ring", "middle", 540, Middle, size, size, tint);
            }

            // One burst out of the middle as it opens, small and short (ruling R87).
            // With fewer flashes a soft light comes and goes instead, over the whole time it takes to open.
            var calm = Calm?.Invoke() == true;
            var burst = beat != Beat.Open ? 0 : calm ? 420 * (float)Math.Sin(Math.PI * Math.Min(1, t / Reveal.OpenTime)) : t < 160 ? 640 * (1 - t / 320) : 0;
            yield return Picture("Burst", calm ? "rune" : "burst", "middle", 540, Middle, burst, burst, calm ? "crystal" : "lost");

            // What the finger pulls. It goes back up as soon as the portal is open.
            var hang = waits ? _pulled : beat == Beat.Open ? DragWay * Math.Max(0, 1 - t / 200) : 0;
            var held = waits || beat == Beat.Open && t < 200;
            yield return Make.Part("Handle/Way", "art", "middle", held ? 535 : Away, Middle + RingSize / 2 - 8, 10, 74 + hang, e => (e.Art, e.Tint) = ("line", "gold"));
            yield return Picture("Handle/Glow", "rune", "middle", 540, 1290 + hang, held ? 340 : 0, held ? 340 : 0, "crystal");
            yield return Picture("Handle", "portal_key", "middle", held ? 540 : Away, 1290 + hang, 68, 254, "", e =>
            {
                e.Pull = true;
                e.HitNumbers = new float[] { 240, 1130, 600, 620 };
            });

            // He steps out of the light, small at first, down to the stone before it, is pressed together for a moment, and jumps for joy.
            var fall = beat == Beat.Run || beat == Beat.Meet ? 130 : 330;
            var down = stands ? beat == Beat.Art ? 1 : ease.At(Math.Min(1, t / fall)) : 0;
            var after = beat == Beat.Art ? 0 : t - fall;
            var press = lands && after >= 0 && after < 140 ? .22f * (float)Math.Sin(after / 140 * Math.PI) : 0;
            var jump = beat == Beat.Arrive && after > 200 && after < 620 ? 90 * (float)Math.Abs(Math.Sin((after - 200) / 210 * Math.PI)) : 0;
            var floor = lands && _reveal.Card == 0 ? To(0, 250) : stands ? 1 : 0;
            yield return Picture("Floor", "portal_floor", "middle", 540, FootY + 23, 860 * floor, 296 * floor);
            var near = .3f + .7f * down;
            float wide = 380 * (1 + press) * near, high = 456 * (1 - press) * near;
            var foot = FootY + 10 - (FootY - Middle - 70) * (1 - down) - jump;
            var unit = Things.IsUnit(card.Id);
            yield return Picture("Ground/Light", "light_ring", "middle", 540, FootY, lands && after > 0 ? 700 * To(fall, 300) : 0, lands && after > 0 ? 150 * To(fall, 300) : 0, tint);
            yield return Picture("Figure", unit ? Things.Figure(card.Id) : ItemOf(card.Id), "middle", 540, foot - high / 2, lands ? wide : 0, lands ? high : 0);

            // All of it from the right, and the name writes itself.
            var art = beat == Beat.Art ? To(0, 300) : 0;
            yield return Picture("Whole", unit ? Things.Figure(card.Id) : ItemOf(card.Id), "bottom", 540 + 1400 * (1 - art), 1160, beat == Beat.Art ? unit ? 790 : 600 : 0, beat == Beat.Art ? unit ? 1190 : 600 : 0);
            var name = Things.Name(words, card.Id);
            var letters = beat == Beat.Art ? (int)(name.Length * Math.Min(1, Math.Max(0, t - 200) / 600)) : name.Length;
            yield return Make.Part("Name/Plate", "art", "bottom", stands ? 0 : Away, 1700, 1080, beat == Beat.Art ? 250 : 170, e => (e.Art, e.Tint) = ("band", "shade"));
            yield return Make.Text("Name", "bottom", 40, 1712, 1000, 80, stands ? name.Substring(0, letters) : null, "title", "center");
            yield return Make.Text("Tier", "bottom", 140, 1794, 800, 60, stands ? Say.Tier(Desk, card.Tier) : null, "body", "center");
            var line = beat == Beat.Art && t > 700 && words.HasText(TextIds.Line + card.Id) ? words.Text(TextIds.Line + card.Id) : null;
            yield return Make.Text("Line", "bottom", 40, 1860, 1000, 70, line, "quiet", "center");
            yield return Make.Part("New", "art", "bottom", stands && card.IsNew ? 400 : Away, 1622, 280, 84, e => (e.Art, e.Tint) = ("pill", "heal"));
            yield return Make.Text("New/Word", "bottom", 400, 1622, 280, 84, stands && card.IsNew ? words.Text(TextIds.New) : null, "section", "center");

            yield return Make.Text("Count", "top", 40, 200, 300, 70, _cards.Length > 1 && stands ? words.Text(TextIds.CountOf, ("count", _reveal.Card + 1), ("all", _cards.Length)) : null, "section");
            yield return Make.Part("Open", "main-button", "bottom", waits ? 300 : Away, 1890, 480, 132, e => e.Text = words.Text(TextIds.Open));
            yield return Make.Part("Close", "second-button", "top", 820, 175, 230, 124, e => (e.Text, e.Icon) = (words.Text(TextIds.Skip), "speed"));
        }

        /// <summary>Three beside each other, and below them how near the sure one is.</summary>
        private IEnumerable<Element> All()
        {
            var words = Desk.Words;
            yield return Make.Part("Ground", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = ("place", "cover"));
            yield return Make.Part("Night", "scrim", "fill", 0, 0, 1080, 2340);
            yield return Make.Text("Head", "top", 90, 185, 900, 80, words.Text(TextIds.Results), "title", "center");
            yield return BestRing();
            for (var i = 0; i < _cards.Length; i++)
                foreach (var e in One(i)) yield return e;
            var mail = _cards.Count(c => c.As == ReceivedAs.UnitInMail || c.As == ReceivedAs.ItemInMail);
            var tokens = _cards.Count(c => c.As == ReceivedAs.UnitAsTokens);
            yield return Make.Text("Left", "bottom", 40, 1850, 1000, 50, string.Join("  ", new[]
            {
                mail > 0 ? words.Text(TextIds.InMail, ("count", mail)) : null,
                tokens > 0 ? words.Text(TextIds.AsTokens, ("count", tokens)) : null,
            }.Where(s => s != null)), "small", "center");
            // Who is sure with every pull needs no way to the sure one.
            if (_guarantee is { SureAt: > 1 } g)
                yield return Make.Part("Guarantee", "progress-bar", "bottom", 90, 1920, 900, 84, e =>
                    (e.Text, e.Text2, e.Value, e.Tint) = (words.Text(TextIds.Counter, ("count", g.SureAt)), g.Now + "/" + g.SureAt, Math.Min(1, (float)g.Now / g.SureAt), "gold"));
            if (_again != null) yield return Make.Part("Again", "second-button", "bottom", 64, 2050, 330, 124, e => e.Text = words.Text(TextIds.Again));
            yield return Make.Part("Close", "main-button", "bottom", 536, 2046, 480, 132, e => e.Text = words.Text(TextIds.Done));
        }

        /// <summary>The last one has landed: from now on the buttons do what they say. Before that a tap only shows all.</summary>
        public bool AllStand => _all && _came >= ComesAt(0) + Lands;

        private bool IsComing => _came < float.PositiveInfinity;

        /// <summary>When the one in this place comes. The best stands in the first place, and comes last.</summary>
        private float ComesAt(int place) => Apart * (_cards.Length - 1 - place) + (place == 0 ? Breath : 0);

        private float AllStandAt => ComesAt(0) + Lands + BestShines;

        private void Stand()
        {
            _came = float.PositiveInfinity;
            for (var i = 0; i < _cards.Length; i++)
                foreach (var e in One(i)) Change(e);
            Change(BestRing());
        }

        /// <summary>One of the many. Four rows of three fill the glass from the headline to the buttons, also with "New" on the edge of each.</summary>
        private const float CardSize = 250;

        private static (float X, float Y) PlaceOf(int place, int all) => (75 + 340 * (all == 1 ? 1 : place % 3), 330 + 388 * (place / 3));

        /// <summary>One of all in its place, the best one first.</summary>
        private IEnumerable<Element> One(int i)
        {
            var (words, card) = (Desk.Words, _cards[_cards.Length - 1 - i]);
            var (x, y) = PlaceOf(i, _cards.Length);
            var since = _came - ComesAt(i);
            var isHere = since >= 0;
            var size = CardSize * (since >= Lands ? 1 : 1 + TooLarge * (1 - Math.Max(0, since) / Lands));
            if (_cards.Length == 1)
            {
                foreach (var e in Alone(card, isHere, size / CardSize)) yield return e;
                yield break;
            }
            var element = Things.IsUnit(card.Id) ? Things.ElementOf(Desk.Config, card.Id) : "neutral";
            yield return Make.Part("Card/" + (i + 1), element == "neutral" ? "item-card" : "unit-card", "field", isHere ? x + (CardSize - size) / 2 : Away, y + (CardSize - size) / 2, size, size, e =>
            {
                (e.Means, e.Tint) = (card.Id, Reveal.TintOf(card.Tier));
                if (element == "neutral") (e.Icon, e.Art) = (Things.Icon(card.Id), Things.OwnPicture(card.Id));
                else (e.Icon, e.Art) = (element, Things.Face(card.Id));
                if (card.IsNew) (e.Flag, e.FlagRole) = (words.Text(TextIds.New), "button"); // the quiet flag was not read among eleven
            });
            yield return Make.Part("Stars/" + (i + 1), "star-row", "field", isHere ? x + 63 : Away, y + 208, 124, 28, e => e.Count = e.Max = Reveal.RingsOf(card.Tier));
            yield return Make.Text("Name/" + (i + 1), "field", x - 36, y + 275, 322, 44, isHere ? Things.Name(words, card.Id) : null, "small", "center");
        }

        /// <summary>One that came alone has all of the glass: whole, on the lit stone, with name and stars under it. As one small card of three it looked like something that had not loaded.</summary>
        private IEnumerable<Element> Alone(RevealCard card, bool isHere, float grown)
        {
            var (words, unit) = (Desk.Words, Things.IsUnit(card.Id));
            const float Feet = 1330, Tall = 1060;
            float high = (unit ? Tall : 460) * grown, wide = unit ? high * 1050 / 1694 : high, middle = unit ? Feet - Tall * (1600f / 1694 - .5f) : Feet - 330;
            yield return Placed(Picture("Alone/Floor", "portal_floor", "field", 540, Feet + 14, isHere ? 860 : 0, 296));
            yield return Placed(Picture("Card/1", unit ? Things.Figure(card.Id) : ItemOf(card.Id), "field", 540, middle, isHere ? wide : 0, high));
            yield return Make.Part("Stars/1", "star-row", "field", isHere ? 540 - 150 : Away, Feet + 116, 300, 64, e => e.Count = e.Max = Reveal.RingsOf(card.Tier));
            yield return Make.Text("Name/1", "field", 40, Feet + 184, 1000, 84, isHere ? Things.Name(words, card.Id) : null, "title", "center");
            if (card.IsNew) yield return Make.Part("New/1", "name-plate", "field", isHere ? 400 : Away, 284, 280, 96, e => (e.Text, e.Role, e.Tint) = (words.Text(TextIds.New), "section", "heal"));
        }

        /// <summary>A thin ring that runs out from behind the best one as it lands, once. No burst and nothing white over a large place (R85, R87).</summary>
        private Element BestRing()
        {
            var (x, y) = _cards.Length == 1 ? (540 - CardSize / 2, 870 - CardSize / 2) : PlaceOf(0, _cards.Length);
            var share = (_came - ComesAt(0) - Lands / 2) / BestShines;
            var size = IsComing && share > 0 && share < 1 ? 270 + 210 * Desk.Look.Ease("arrive").At(share) : 0;
            return Placed(Picture("Best/Ring", "light_ring", "field", x + CardSize / 2, y + CardSize / 2, size, size, Reveal.TintOf(_cards[_cards.Length - 1].Tier), e =>
            {
                if (_cards.Length > 1) e.Form = Placing.Drawn;
            }));
        }

        /// <summary>The thing itself, and the sign of its kind only where it has no picture.</summary>
        private static string ItemOf(string id) => Things.OwnPicture(id) ?? "icon_" + Things.Icon(id);

        private static Element Picture(string id, string art, string at, float middleX, float middleY, float width, float height, string tint = "", Action<Element>? more = null) =>
            Make.Part(id, "art", at, middleX - width / 2, middleY - height / 2, width, height, e =>
            {
                (e.Art, e.Tint) = (art, tint);
                more?.Invoke(e);
            });

        /// <summary>A picture without a size is one that is not there now.</summary>
        private static Element Placed(Element e)
        {
            if (e.Part == "art" && (e.Numbers[2] <= 0 || e.Numbers[3] <= 0)) e.Numbers = new[] { Away, 0, 10f, 10f };
            return e;
        }
    }
}
