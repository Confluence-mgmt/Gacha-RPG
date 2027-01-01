using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Game.Units;

namespace Game.Expedition
{
    /// <summary>
    /// The map: three islands over the clouds, one below the other, and a way of lights between them. The heroes who are away walk over their island, as far as their time has
    /// gone, and at its end the chest stands there. Beside each island a plate says who goes, how long, and what comes back. Measures: README.md.
    /// </summary>
    public sealed class ExpeditionPage : MenuPage
    {
        private const float Top = 500, Lowest = 1886, PanelWide = 500, PanelHigh = 372, LandWide = 560, LandHigh = LandWide * 736 / 1024;

        /// <summary>A hero as he stands in a fight, pixel for pixel: TeamStrip.Figure.</summary>
        private const float FigureWide = 480, FigureHigh = 416;

        /// <summary>One step of a walking hero in milliseconds, and how high he goes with it: whole pixels of his, which are two of the glass.</summary>
        private const float StepMs = 420, Hop = 8;

        /// <summary>Gold stands first and has the long number.</summary>
        internal static readonly float[] Columns = { 0, 178, 324 };

        /// <summary>Unity says it: this player wants less movement, so everybody stands still.</summary>
        public static Func<bool>? Still { get; set; }

        private readonly ExpeditionWatch _watch;
        private ExpeditionInfo? _info;
        private float _time;
        private string _shown = "";

        public ExpeditionPage(ExpeditionWatch watch) => _watch = watch;

        public override string? Title => Desk.Words.Text(TextIds.Title);
        public override string? Ground => null;

        private long Now => Desk.Now.ToUnixTimeMilliseconds();
        private static bool IsCalm => Still?.Invoke() == true;

        /// <summary>From one island to the next: on a small phone they stand closer.</summary>
        private float Pitch => (Lowest - Top - (Desk.GlassHigh > 0 ? Math.Max(0, 2100 - Desk.GlassHigh) : 0)) / 3;
        private float Share => Math.Min(1, Pitch / 440);

        public override async Task LoadAsync() => Take(await Desk.Server.Service<IExpeditionService>().GetExpedition());

        private void Take(ExpeditionInfo info)
        {
            _info = info;
            _watch.Take(info);
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            _shown = Shown();
            yield return Make.Part("Sky", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = ("sea", "cover"));
            foreach (var e in Lights()) yield return e;
            var places = _info?.Places ?? Array.Empty<ExpeditionPlaceInfo>();
            for (var i = 0; i < 3; i++)
                if (i < places.Length)
                    foreach (var e in Island(places[i], i)) yield return e;
                else if (_info == null) yield return Land(i, "land");
            // Over all islands: a long weapon never lies on words.
            for (var i = 0; i < 3; i++)
                if (i < places.Length)
                    foreach (var e in Plate(places[i], i)) yield return e;
                else if (_info == null) yield return Panel(i, e => e.State = State.Loading);
        }

        private bool IsLeft(int i) => i % 2 == 0;
        private float Y(int i) => Top + Pitch * i;
        private float LandX(int i) => IsLeft(i) ? 282 : 798;
        private float LandY(int i) => Y(i) + Pitch * .5f + 20;
        private float PanelX(int i) => IsLeft(i) ? 564 : 16;

        /// <summary>Little lights from island to island.</summary>
        private IEnumerable<Element> Lights()
        {
            for (var i = 0; i < 2; i++)
                for (var k = 1; k < 12; k++)
                {
                    var t = k / 12f;
                    // A bow: first down, then over.
                    float x = LandX(i) + (LandX(i + 1) - LandX(i)) * t * t * (3 - 2 * t), y = LandY(i) + (LandY(i + 1) - LandY(i)) * t;
                    yield return Make.Part("Way/" + i + "/" + k, "art", "top", x - 13, y - 13, 26, 26, e => (e.Art, e.Tint) = ("orb_on", "chosen"));
                }
        }

        private Element Land(int i, string art) => Make.Part("Land/" + i, "art", "top", LandX(i) - LandWide * Share / 2, LandY(i) - LandHigh * Share / 2, LandWide * Share, LandHigh * Share, e => e.Art = art);

        private IEnumerable<Element> Island(ExpeditionPlaceInfo place, int i)
        {
            var land = Land(i, ExpeditionPlaces.Land(place.Id, i));
            if (place.Journey != null || place.Open) land.HitNumbers = new[] { LandX(i) - 230, LandY(i) - 150, 460f, 300f };
            yield return land;
            if (place.Journey is { } journey)
            {
                var back = ExpeditionPlaces.IsBack(journey, Now);
                if (back) yield return Glow(i);
                foreach (var e in Heroes(journey, i)) yield return e;
                if (back) yield return Chest(i);
            }
            else if (!place.Open)
            {
                var wide = 300 * Share;
                foreach (var (name, x, y, size) in new[] { ("1", -150f, 40f, 1f), ("2", 140f, 70f, 1.1f), ("3", 10f, 20f, 1.2f) })
                    yield return Make.Part("Cloud/" + i + "/" + name, "art", "top", LandX(i) + x * Share - wide * size / 2, LandY(i) + y * Share - wide * size * .27f, wide * size, wide * size * 468 / 864, e => e.Art = "cloud");
                yield return Make.Part("Lock/" + i, "art", "top", LandX(i) - 48, LandY(i) - 48, 96, 96, e => (e.Art, e.Tint) = ("icon_lock", "buttonIcon"));
            }
        }

        /// <summary>The way over the island: from its right end to its left one, because they look to the left. Those who are back stand beside the chest.</summary>
        private IEnumerable<Element> Heroes(JourneyInfo journey, int i)
        {
            var back = ExpeditionPlaces.IsBack(journey, Now);
            var gone = Math.Max(0, Math.Min(1, (Now - journey.LeftAtMs) / (float)Math.Max(1, journey.BackAtMs - journey.LeftAtMs)));
            var many = journey.Units.Length;
            // Two beside each other, a third one behind them. The ones in front are drawn last.
            // The widest one stands behind, so that he covers nobody.
            var order = Enumerable.Range(0, many).OrderByDescending(k => Wide(journey.Units[k])).ToArray();
            for (var n = 0; n < many; n++)
            {
                var (k, place) = (order[n], many == 3 ? new[] { 1, 0, 2 }[n] : many - 1 - n);
                var behind = n == 0 && many > 1;
                var step = back || IsCalm ? 0 : Math.Abs((float)Math.Sin((_time / StepMs + k * .37f) * Math.PI));
                var aside = many == 1 ? 0 : 150 * (place - (many - 1) / 2f) * (many == 2 ? 1.1f : 1);
                var middle = back ? 60 + aside * .8f : (many == 1 ? 110 - 200 * gone : 40 - 60 * gone) + aside;
                var figure = TeamStrip.Figure(journey.Units[k]);
                float feet = (float)Math.Round((LandY(i) + (behind ? Desk.IsLow ? 60 : many == 3 ? -6 : 40 : 78 + 5 * place) * Share) / 2) * 2, hop = (float)Math.Round(step * Hop / 2) * 2;
                yield return Make.Part("Hero/" + i + "/" + k, "art", "top", Inside(journey.Units[k], LandX(i) + middle * Share) - FigureWide / 2, feet - FigureHigh - hop, FigureWide, FigureHigh, e => e.Art = figure);
            }
        }

        private static int Wide(string unit) => TeamStrip.Reach.TryGetValue(unit, out var reach) ? reach.Left + reach.Right : 0;

        /// <summary>The middle of a figure, so that neither the edge of the phone nor the plate beside the island cuts him. By whole pixels of his.</summary>
        private static float Inside(string unit, float middle)
        {
            var (left, right) = TeamStrip.Reach.TryGetValue(unit, out var reach) ? reach : (120, 120);
            return (float)Math.Round(Math.Max(left + 4, Math.Min(1076 - right, middle)) / 2) * 2;
        }

        private Element Glow(int i)
        {
            var more = IsCalm ? 0 : 16 * (1 - (float)Math.Cos(_time * Math.PI * 2 / 1800));
            return Make.Part("Glow/" + i, "art", "top", LandX(i) - 120 * Share - 190 - more, LandY(i) - 200 - more, 380 + 2 * more, 380 + 2 * more, e => (e.Art, e.Tint) = ("grow_glow", "skill"));
        }

        private Element Chest(int i)
        {
            var jump = IsCalm ? 0 : Math.Max(0, (float)Math.Sin(_time * Math.PI * 2 / 900)) * 10 * (_time % 3600 < 900 ? 1 : 0);
            return Make.Part("Chest/" + i, "art", "top", LandX(i) - 120 * Share - 80, LandY(i) + 20 * Share - 90 - jump, 160, 160, e => (e.Art, e.Tint) = ("icon_chest", "support"));
        }

        private Element Panel(int i, Action<Element>? more = null) => Make.Part("Plate/" + i, "panel", "top", PanelX(i), Y(i) + (Pitch - PanelHigh) / 2, PanelWide, PanelHigh, more);

        /// <summary>Who goes, how long, what comes back, and the one button.</summary>
        private IEnumerable<Element> Plate(ExpeditionPlaceInfo place, int i)
        {
            var words = Desk.Words;
            float x = PanelX(i), y = Y(i) + (Pitch - PanelHigh) / 2;
            yield return Panel(i);
            yield return Make.Text("Name/" + i, "top", x + 24, y + 16, PanelWide - 48, 54, ExpeditionPlaces.Name(Desk, place.Id), "section");
            var back = place.Journey != null && ExpeditionPlaces.IsBack(place.Journey, Now);
            if (!place.Open && place.Journey == null)
            {
                yield return Make.Part("Time/" + i + "/Sign", "art", "top", x + 24, y + 82, 48, 48, e => (e.Art, e.Tint) = ("icon_lock", "buttonIcon"));
                yield return Make.Text("Time/" + i, "top", x + 84, y + 80, PanelWide - 108, 52, words.Text(TextIds.Locked, ("stage", ExpeditionPlaces.Stage(Desk, place.After))), "label");
            }
            else
            {
                yield return Make.Part("Time/" + i + "/Sign", "art", "top", x + 24, y + 82, 48, 48, e => (e.Art, e.Tint) = (back ? "icon_check" : "icon_clock", back ? "gain" : "buttonIcon"));
                yield return TimeOf(place, i);
            }
            if (place.Journey != null && !back) yield return Bar(place.Journey, i);
            foreach (var e in Gives(place, x + 24, y + 162, i)) yield return e;
            if (back)
            {
                // One orange button on a page: the other chests wait for theirs.
                var first = Array.FindIndex(_info!.Places, p => p.Journey != null && ExpeditionPlaces.IsBack(p.Journey, Now)) == i;
                yield return Make.Part("Open/" + i, first ? "main-button" : "second-button", "top", x + 20, y + 240, PanelWide - 40, 116, e => e.Text = words.Text(TextIds.Open));
            }
            else if (place.Journey != null) yield return Make.Text("Note/" + i, "top", x + 24, y + 262, PanelWide - 48, 80, words.Text(TextIds.CanFight), "quiet", "left", true);
            else if (place.Open) yield return Make.Part("Send/" + i, "second-button", "top", x + 20, y + 240, PanelWide - 40, 116, e => e.Text = words.Text(TextIds.Send));
            else yield return Make.Text("Note/" + i, "top", x + 24, y + 262, PanelWide - 48, 80, Trip(place), "quiet", "left", true);
        }

        private string Trip(ExpeditionPlaceInfo place) => ExpeditionPlaces.Heroes(Desk, place.Heroes) + ", " + ExpeditionPlaces.Time(Desk, place.AwayMs);

        private Element TimeOf(ExpeditionPlaceInfo place, int i)
        {
            var words = Desk.Words;
            var text = place.Journey == null ? Trip(place)
                : ExpeditionPlaces.IsBack(place.Journey, Now) ? words.Text(TextIds.Here)
                : ExpeditionPlaces.Time(Desk, place.Journey.BackAtMs - Now);
            return Make.Text("Time/" + i, "top", PanelX(i) + 84, Y(i) + (Pitch - PanelHigh) / 2 + 76, PanelWide - 108, 60, text, place.Journey == null ? "label" : "section");
        }

        private Element Bar(JourneyInfo journey, int i) => Make.Part("Bar/" + i, "progress-bar", "top", PanelX(i) + 24, Y(i) + (Pitch - PanelHigh) / 2 + 138, PanelWide - 48, 16, e =>
            e.Value = Math.Max(0, Math.Min(1, (Now - journey.LeftAtMs) / (float)Math.Max(1, journey.BackAtMs - journey.LeftAtMs))));

        private static IEnumerable<Element> Gives(ExpeditionPlaceInfo place, float x, float y, int i)
        {
            for (var k = 0; k < Math.Min(3, place.Chest.Length); k++)
            {
                var (thing, at) = (place.Chest[k], x + Columns[k]);
                yield return Make.Part("Gives/" + i + "/" + k, "art", "top", at, y + 8, 54, 54, e => (e.Art, e.Tint) = ("icon_" + Things.Icon(thing.Item), Things.Tint(thing.Item)));
                yield return Make.Text("Gives/" + i + "/" + k + "/Count", "top", at + 60, y + 12, k == 0 ? 104 : 72, 48, Written.Number(thing.Count, 10_000), "number");
            }
        }

        public override void Tick(float milliseconds)
        {
            _time += milliseconds;
            if (_info == null) return;
            if (Shown() != _shown)
            {
                Show();
                return;
            }
            for (var i = 0; i < Math.Min(3, _info.Places.Length); i++)
            {
                if (!(_info.Places[i].Journey is { } journey) || IsCalm) continue;
                if (ExpeditionPlaces.IsBack(journey, Now))
                {
                    Change(Glow(i));
                    Change(Chest(i));
                }
                else
                    foreach (var e in Heroes(journey, i)) Change(e);
            }
        }

        /// <summary>All that the plates say now. It is drawn anew when that is something else: a minute, or somebody is back.</summary>
        private string Shown() => _info == null ? "" : string.Join("|", _info.Places.Select(p => p.Journey == null ? "" : ExpeditionPlaces.IsBack(p.Journey, Now) ? "!" : ExpeditionPlaces.Time(Desk, p.Journey.BackAtMs - Now)));

        public override void Tapped(string id)
        {
            var step = id.Split('/');
            if (_info == null || Desk.Busy || step.Length != 2 || !int.TryParse(step[1], out var i) || i >= _info.Places.Length) return;
            var place = _info.Places[i];
            if (place.Journey == null && place.Open) Desk.Go(new SendPage(place, _info, Take));
            else if (place.Journey != null && ExpeditionPlaces.IsBack(place.Journey, Now)) Open(place, i);
        }

        private void Open(ExpeditionPlaceInfo place, int i) => _ = Desk.ChangeAsync(new OpenChestRequest { RequestId = Guid.NewGuid(), Place = place.Id },
            (server, request) => server.Service<IExpeditionService>().OpenChest(request),
            reply =>
            {
                Take(reply.Expedition);
                // Whoever has gone on meanwhile has it all the same.
                if (Stands) Desk.Open(new ChestPopUp(ExpeditionPlaces.Name(Desk, place.Id), reply.Received));
                else Desk.Player.Take(reply.Received);
            },
            _ => AskAgain());

        /// <summary>The page is old, because another phone was faster. The words of the refusal come all the same.</summary>
        private bool AskAgain()
        {
            Desk.Load(this);
            return false;
        }
    }
}
