using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.SummonScreens
{
    /// <summary>
    /// The player rings the bell and sees what came (docs/DESIGN_ADDON.md, 8). It lies over everything, wherever the player is. The part
    /// called Close is Skip while the bell rings and OK at the end, so the back gesture of the phone does the same.
    /// </summary>
    public sealed class RevealPopUp : MenuPopUp
    {
        /// <summary>So far a finger pulls the rope until the bell rings, and so long it takes by itself after a tap.</summary>
        public const float RopeWay = 400, RopeTime = 350;

        /// <summary>To the side of every glass, for what is not there now: nothing is built anew while the bell rings.</summary>
        private const float Away = 3000;

        private const float BellY = 500, FootY = 1560;

        private readonly RevealCard[] _cards;
        private readonly Reveal _reveal;
        private readonly (long Now, long SureAt)? _guarantee;
        private readonly Action? _seen, _again;
        private float _pulled, _most, _was;
        private float? _falls;
        private bool _all;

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
            if (id != "Rope") return;
            // Letting go comes as 0, and right after it comes the tap.
            if (value <= 0) (_was, _most) = (_most, 0);
            _most = Math.Max(_most, value);
            if (_reveal.Beat != Beat.Rope || _falls != null) return;
            _pulled = Math.Min(RopeWay, value);
            if (_pulled >= RopeWay) Ring();
            else Move();
        }

        public override void Tapped(string id)
        {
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
                // The end of a pull is no tap: too short, and the rope goes up again; long enough, and it rang already.
                case "Rope" when _was > Hand.Slip:
                    _was = 0;
                    break;
                case "Rope":
                case "Ring":
                case "Night":
                    if (_reveal.Beat != Beat.Rope) _reveal.Hurry();
                    else if (id != "Night") _falls ??= 0;
                    Move();
                    break;
            }
        }

        public override void Tick(float milliseconds)
        {
            if (_all) return;
            if (_reveal.Beat == Beat.Rope)
            {
                if (_falls == null) return; // it waits, and nothing moves
                _falls += milliseconds;
                _pulled = RopeWay * Math.Min(1, _falls.Value / RopeTime);
                if (_falls >= RopeTime) Ring();
                else Move();
                return;
            }
            _reveal.Advance(milliseconds);
            Move();
        }

        private void Ring()
        {
            _reveal.Ring();
            Move();
        }

        private void Move()
        {
            if (_reveal.Beat == Beat.All)
            {
                if (_all) return;
                _all = true;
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
            var lands = beat == Beat.Run || beat == Beat.Arrive;
            var stands = lands || beat == Beat.Art;

            yield return Make.Part("Ground", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = ("place", "cover"));
            yield return Make.Part("Night", "scrim", "fill", 0, 0, 1080, 2340);

            // The sky opens only for an Ascended one, from the middle to both sides.
            var open = rings && card.Tier >= SummonTier.Ascended ? To(300, 400) : stands && card.Tier >= SummonTier.Ascended ? 1 : 0;
            yield return Picture("Crack", "crack", "top", 540, BellY - 60, 1300 * open, 620 * (.4f + .6f * open), tint);

            var count = Reveal.RingsOf(card.Tier);
            for (var i = 0; i < 5; i++)
            {
                var size = rings && i < count ? (500 + 185 * i) * To(150 * i, 420) : 0; // one outside of the other, so that they can be counted
                yield return Picture("Ring/" + (i + 1), "tap_ring", "top", 540, BellY + 240, size, size, tint);
            }

            // Hit from the left it swings, less and less. While somebody lands it is up and out of the way.
            var struck = beat == Beat.Strike ? t : rings ? Reveal.StrikeTime + t : -1;
            var rope = beat == Beat.Rope ? _pulled : struck < 0 ? 0 : RopeWay * Math.Max(0, 1 - struck / 200);
            var swing = struck < 0 ? -rope * .05f : struck < 80 ? -20 + 90 * struck / 80 : 70 * (float)(Math.Cos((struck - 80) / 150) * Math.Exp(-(struck - 80) / 500));
            var up = stands ? 1700 : 0;
            yield return Make.Part("Rope/Line", "art", "top", 535 + swing * .4f, 700 - up, 10, 560 + rope, e => (e.Art, e.Tint) = ("line", "support"));
            yield return Picture("Bell", "bell", "top", 540 + swing, BellY + 230 - up, 414, 460);
            yield return Picture("Rope", "knob", "top", 540 + swing * .3f, 1290 + rope - up, 130, 130, "support", e =>
            {
                e.Pull = true;
                e.HitNumbers = new float[] { e.Numbers[0] - 235, 900, 600, 800 };
            });
            // The clapper: one bright star where it hits, for a moment.
            var hit = beat == Beat.Strike && t < 160 ? 1 - t / 320 : 0;
            yield return Picture("Hit", "burst", "top", 700, BellY + 400, 420 * hit, 420 * hit, "lost");

            // It falls from the sky, is pressed together for a moment, and jumps for joy.
            var fall = beat == Beat.Run ? 130 : 330;
            var down = stands ? beat == Beat.Art ? 1 : Desk.Look.Ease("leave").At(Math.Min(1, t / fall)) : 0;
            var after = beat == Beat.Art ? 0 : t - fall;
            var press = lands && after >= 0 && after < 140 ? .22f * (float)Math.Sin(after / 140 * Math.PI) : 0;
            var jump = beat == Beat.Arrive && after > 200 && after < 620 ? 90 * (float)Math.Abs(Math.Sin((after - 200) / 210 * Math.PI)) : 0;
            var isle = lands && _reveal.Card == 0 ? To(0, 250) : stands ? 1 : 0;
            yield return Picture("Island", "island", "bottom", 540, FootY + 120 + 900 * (1 - isle), stands ? 860 : 0, stands ? 475 : 0);
            float wide = 380 * (1 + press), high = 456 * (1 - press);
            var foot = FootY + 10 - 1700 * (1 - down) - jump;
            var unit = Things.IsUnit(card.Id);
            yield return Picture("Light", "tap_ring", "bottom", 540, FootY, lands && after > 0 ? 700 * To(fall, 300) : 0, lands && after > 0 ? 150 * To(fall, 300) : 0, tint);
            yield return Picture("Figure", unit ? Things.Figure(card.Id) : "icon_" + Things.Icon(card.Id), "bottom", 540, foot - high / 2, lands ? wide : 0, lands ? high : 0);

            // All of it from the right, and the name writes itself.
            var art = beat == Beat.Art ? To(0, 300) : 0;
            yield return Picture("Whole", unit ? Things.Figure(card.Id) : "icon_" + Things.Icon(card.Id), "bottom", 540 + 1400 * (1 - art), 1160, beat == Beat.Art ? unit ? 790 : 600 : 0, beat == Beat.Art ? unit ? 1190 : 600 : 0);
            var name = Things.Name(words, card.Id);
            var letters = beat == Beat.Art ? (int)(name.Length * Math.Min(1, Math.Max(0, t - 200) / 600)) : name.Length;
            yield return Make.Part("Name/Plate", "art", "bottom", stands ? 0 : Away, 1700, 1080, beat == Beat.Art ? 250 : 170, e => (e.Art, e.Tint) = ("band", "shade"));
            yield return Make.Text("Name", "bottom", 40, 1712, 1000, 80, stands ? name.Substring(0, letters) : null, "title", "center");
            yield return Make.Text("Tier", "bottom", 140, 1794, 800, 60, stands ? Say.Tier(Desk, card.Tier) : null, "body", "center");
            var line = beat == Beat.Art && t > 700 && words.HasText(TextIds.Line + card.Id) ? words.Text(TextIds.Line + card.Id) : null;
            yield return Make.Text("Line", "bottom", 40, 1860, 1000, 70, line, "quiet", "center");
            yield return Make.Part("New", "art", "bottom", stands && card.IsNew ? 440 : Away, 1625, 200, 64, e => (e.Art, e.Tint) = ("pill", "heal"));
            yield return Make.Text("New/Word", "bottom", 440, 1625, 200, 64, stands && card.IsNew ? words.Text(TextIds.New) : null, "label", "center");

            yield return Make.Text("Count", "top", 40, 200, 300, 70, _cards.Length > 1 && stands ? words.Text(TextIds.CountOf, ("count", _reveal.Card + 1), ("all", _cards.Length)) : null, "section");
            yield return Make.Part("Ring", "main-button", "bottom", beat == Beat.Rope ? 300 : Away, 1890, 480, 132, e => e.Text = words.Text(TextIds.Rope));
            yield return Make.Part("Close", "second-button", "top", 820, 175, 230, 124, e => (e.Text, e.Icon) = (words.Text(TextIds.Skip), "speed"));
        }

        /// <summary>Three beside each other, and below them how near the sure one is.</summary>
        private IEnumerable<Element> All()
        {
            var words = Desk.Words;
            yield return Make.Part("Ground", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = ("place", "cover"));
            yield return Make.Part("Night", "scrim", "fill", 0, 0, 1080, 2340);
            yield return Make.Text("Head", "top", 90, 185, 900, 80, words.Text(TextIds.Results), "title", "center");
            // The best one first here, where all of them stand still.
            for (var i = 0; i < _cards.Length; i++)
            {
                var card = _cards[_cards.Length - 1 - i];
                float x = 90 + 320 * (_cards.Length == 1 ? 1 : i % 3), y = 300 + 345 * (i / 3);
                var element = Things.IsUnit(card.Id) ? Things.ElementOf(Desk.Config, card.Id) : "neutral";
                yield return Make.Part("Card/" + (i + 1), element == "neutral" ? "item-card" : "unit-card", "field", x + 25, y, 210, 210, e =>
                {
                    e.Tint = Reveal.TintOf(card.Tier);
                    if (element == "neutral") e.Icon = Things.Icon(card.Id);
                    else (e.Icon, e.Art) = (element, Things.Face(card.Id));
                    if (card.IsNew) e.Flag = words.Text(TextIds.New);
                });
                yield return Make.Part("Stars/" + (i + 1), "star-row", "field", x + 88, y + 171, 124, 28, e => e.Count = e.Max = Reveal.RingsOf(card.Tier));
                yield return Make.Text("Name/" + (i + 1), "field", x - 26, y + 250, 312, 44, Things.Name(words, card.Id), "small", "center");
            }
            var mail = _cards.Count(c => c.As == ReceivedAs.UnitInMail || c.As == ReceivedAs.ItemInMail);
            var tokens = _cards.Count(c => c.As == ReceivedAs.UnitAsTokens);
            yield return Make.Text("Left", "bottom", 40, 1700, 1000, 50, string.Join("  ", new[]
            {
                mail > 0 ? words.Text(TextIds.InMail, ("count", mail)) : null,
                tokens > 0 ? words.Text(TextIds.AsTokens, ("count", tokens)) : null,
            }.Where(s => s != null)), "small", "center");
            if (_guarantee is { } g)
                yield return Make.Part("Guarantee", "progress-bar", "bottom", 90, 1770, 900, 84, e =>
                    (e.Text, e.Text2, e.Value, e.Tint) = (words.Text(TextIds.Counter, ("count", g.SureAt)), g.Now + "/" + g.SureAt, Math.Min(1, (float)g.Now / g.SureAt), "gold"));
            if (_again != null) yield return Make.Part("Again", "second-button", "bottom", 64, 1893, 330, 124, e => e.Text = words.Text(TextIds.Again));
            yield return Make.Part("Close", "main-button", "bottom", 536, 1893, 480, 132, e => e.Text = words.Text(TextIds.Done));
        }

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
