using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.SummonScreens;
using Game.UiKit;

namespace Game.FirstSession
{
    /// <summary>
    /// The free summon. The portal is the real one (SummonScreens/RevealPopUp). The server draws and keeps the draw before it says it, so nothing gets lost: what
    /// this phone has not shown to its end is shown when the page comes up, and what it has shown is never played again.
    /// </summary>
    internal sealed class FreeView : StepView
    {
        private RevealPopUp? _portal;

        /// <summary>Whom the player saw in the draws before. They are new to his box, but no news: Skip does not stop for them.</summary>
        private readonly HashSet<string> _known = new HashSet<string>(StringComparer.Ordinal);

        private FreeSummonInfo Free => Session.Free ?? new FreeSummonInfo();
        private bool IsSeen => Free.Roll <= Page.Mine.SeenRoll;
        private bool Drawn => Free.Drawn.Length > 0 && IsSeen;

        protected override bool HasGo => true;

        public override IEnumerable<Element> Parts()
        {
            var free = Free;
            var shown = Drawn;
            foreach (var e in shown ? Head(Text(TextIds.FreeCame), null) : Head(Text(TextIds.FreeTitle), Text(TextIds.FreeLine, ("count", free.MultiCount)))) yield return e;
            if (shown)
                foreach (var e in Cards(free)) yield return e;
            else
            {
                foreach (var e in Portal(0)) yield return e;
                // Who can come. A finger on one of them opens the chances of all.
                var pool = free.Odds.Each.OrderByDescending(t => t.Tier).SelectMany(t => t.Items).Take(5).ToArray();
                for (var i = 0; i < pool.Length; i++)
                {
                    var id = pool[i].Id;
                    yield return Make.Part("May/" + id, "unit-card", "bottom", 540 + 188 * (i - pool.Length / 2f) + 9, 1436, 170, 170, e => (e.Art, e.Icon) = (Things.Face(id), Things.ElementOf(Desk.Config, id)));
                }
            }
            // The chances, before the first draw too: the best of them, all of them one tap away.
            var best = free.Odds.Each.OrderByDescending(t => t.Tier).FirstOrDefault();
            yield return Make.Part("Odds", "panel", "bottom", 60, 1634, 960, 176);
            // First what matters now: before the draw the chance, and after it what another one does.
            if (best != null)
            {
                yield return Make.Part("Best", "star-row", "bottom", 96, shown ? 1730 : 1660, 200, 40, e => e.Count = e.Max = Reveal.RingsOf(best.Tier));
                yield return Make.Text("Chance", "bottom", 312, shown ? 1720 : 1650, 424, 60, Text(TextIds.FreeChance, ("tier", TierName(best.Tier)), ("percent", best.Percent)), "label");
            }
            var left = free.RedrawsLeft;
            yield return Make.Text("Left", "bottom", 96, shown ? 1654 : 1722, free.Lost ? 890 : 640, 60, Left(free, shown), "label", "left", free.Lost);
            if (!free.Lost) yield return Make.Part("Chances", "second-button", "bottom", 744, 1660, 252, 124, e => e.Text = Text(TextIds.FreeChances));
            foreach (var e in Go(!shown ? Text(TextIds.FreeGo, ("count", free.MultiCount)) : Text(free.Lost ? TextIds.FreeAgain : TextIds.FreeKeep))) yield return e;
            if (shown && !free.Lost && left > 0) yield return Make.Part("Again", "second-button", "bottom", 320, 2090, 440, 126, e => (e.Text, e.Text2) = (Text(TextIds.FreeAgain), Text(TextIds.FreeAgainLine, ("count", left))));
        }

        /// <summary>Before the draw how often he may draw again, and after it what that does to these heroes.</summary>
        private string Left(FreeSummonInfo free, bool shown) =>
            free.Lost ? Text(TextIds.FreeLost)
            : free.RedrawsLeft == 0 ? Text(TextIds.FreeLeftNone)
            : shown ? Text(TextIds.FreeReplaces)
            : free.RedrawsLeft == 1 ? Text(TextIds.FreeLeftOne) : Text(TextIds.FreeLeft, ("count", free.RedrawsLeft));

        public override IEnumerable<Element> Moving(float since)
        {
            if (!Drawn)
                foreach (var e in Portal(since)) yield return e;
            foreach (var e in base.Moving(since)) yield return e;
        }

        private static IEnumerable<Element> Portal(float since)
        {
            var turn = SessionPage.IsStill ? 0 : since / 1000;
            yield return Picture("Portal/Light", "portal_light", "field", 540, 850, 584, 584, null, turn * 14 % 360);
            yield return Picture("Portal", "portal_ring", "field", 540, 850, 840, 840, null, turn * 5 % 360);
        }

        /// <summary>Each hero once, the best first, and how often he came. Few of them stand there large. Who is new has a flag.</summary>
        private IEnumerable<Element> Cards(FreeSummonInfo free)
        {
            var had = new HashSet<string>(Desk.Player.Units.Select(u => u.Unit), StringComparer.Ordinal);
            var heroes = free.Drawn.GroupBy(d => d.Id).OrderByDescending(g => g.First().Tier).ToArray();
            var few = heroes.Length <= 6;
            var (row, wide, high, size, top) = few ? (3, 330, 420, 256, 590) : (4, 256, 330, 200, 520);
            for (var i = 0; i < heroes.Length; i++)
            {
                var (id, tier, count) = (heroes[i].Key, heroes[i].First().Tier, heroes[i].Count());
                float middle = 540 + wide * (i % row - (Math.Min(row, heroes.Length - i / row * row) - 1) / 2f), y = top + high * (i / row);
                yield return Make.Part("Card/" + (i + 1), "unit-card", "middle", middle - size / 2, y, size, size, e =>
                {
                    (e.Art, e.Icon, e.Tint) = (Things.Face(id), Things.ElementOf(Desk.Config, id), Reveal.TintOf(tier));
                    if (!had.Contains(id)) (e.Flag, e.FlagTint) = (Text(TextIds.FreeNew), "heal");
                });
                if (count > 1) yield return Make.Part("Times/" + (i + 1), "name-plate", "middle", middle + size / 2 - 86, y + size - 66, 92, 62, e => (e.Text, e.Role, e.Tint) = (Text(TextIds.FreeTimes, ("count", count)), "number", "title"));
                yield return Make.Part("Under/" + (i + 1), "panel", "middle", middle - wide / 2 + 8, y + size + 2, wide - 16, 108);
                yield return Make.Text("Name/" + (i + 1), "middle", middle - wide / 2 + 20, y + size + 10, wide - 40, 52, Name(id).Split(' ')[0], few ? "section" : "label", "center");
                yield return Make.Part("Stars/" + (i + 1), "star-row", "middle", middle - 85, y + size + 62, 170, 34, e => e.Count = e.Max = Reveal.RingsOf(tier));
            }
        }

        private string TierName(SummonTier tier) => TierName(Desk, tier);

        internal static string TierName(MenuDesk desk, SummonTier tier) =>
            desk.Words.HasText(TextIds.Tier + tier.ToString().ToLowerInvariant()) ? desk.Words.Text(TextIds.Tier + tier.ToString().ToLowerInvariant()) : tier.ToString();

        public override void Tick(float milliseconds)
        {
            // Of before the app was closed, or of this moment.
            if (Session.Free is { } free && free.Drawn.Length > 0 && !free.Lost && !IsSeen && _portal == null && !Desk.Busy && Desk.PopUp == null) Open(free);
        }

        public override void Tapped(string id)
        {
            if (id == "Chances" || id.StartsWith("May/", StringComparison.Ordinal)) Desk.Open(new ChancesPopUp(Free));
            else if (id == "Again") Draw();
            else if (id == "Go" && (!Drawn || Free.Lost)) Draw();
            else if (id == "Go")
                Desk.Open(new MessagePopUp(Text(TextIds.KeepAsk), Text(TextIds.KeepLine), Text(TextIds.KeepNo), Text(TextIds.FreeKeep), () =>
                    Page.Send(new KeepFreeRequest { RequestId = Guid.NewGuid(), Seen = Session.Seen }, (s, r) => s.KeepFree(r))));
        }

        private void Draw()
        {
            foreach (var one in Free.Drawn) _known.Add(one.Id);
            Page.Send(new DrawFreeRequest { RequestId = Guid.NewGuid(), Seen = Session.Seen }, (s, r) => s.DrawFree(r));
        }

        private void Open(FreeSummonInfo free)
        {
            var had = new HashSet<string>(Desk.Player.Units.Select(u => u.Unit).Concat(_known), StringComparer.Ordinal);
            var cards = free.Drawn.Select(d => new RevealCard(d.Id, d.Tier, d.Featured, had.Add(d.Id), ReceivedAs.Unit)).OrderBy(c => c.Tier).ThenBy(c => c.IsNew).ToArray();
            var roll = free.Roll;
            RevealPopUp portal = null!;
            portal = _portal = new RevealPopUp(cards, null, () =>
            {
                Page.Mine.HasSeen(roll);
                _portal = null;
                Desk.Close(portal); // the page behind it shows all of them, with what can be done now
                Page.Draw();
            }, null);
            if (!Desk.Open(portal)) _portal = null;
        }
    }

    /// <summary>All chances of the free summon. Every percentage is the text of the server.</summary>
    internal sealed class ChancesPopUp : MenuPopUp
    {
        private readonly FreeSummonInfo _free;

        public ChancesPopUp(FreeSummonInfo free) => _free = free;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            // As high as what is in it, and in the middle.
            _ = Lines(0, out var high);
            var top = 1170 - (high + 200) / 2;
            var lines = Lines(top, out var foot);
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high + 200, e => e.Text = words.Text(TextIds.FreeChances));
            foreach (var e in lines) yield return e;
            yield return Make.Part("Close", "main-button", "middle", 330, foot + 40, 420, 130, e => e.Text = words.Text(Menu.TextIds.Close));
        }

        private List<Element> Lines(float top, out float foot)
        {
            var (words, all) = (Desk.Words, new List<Element>());
            var y = top + 150;
            var tables = new[] { (TextIds.ChancesEach, _free.Odds.Each), (TextIds.ChancesLast, _free.Odds.LastOfMulti) };
            for (var t = 0; t < tables.Length; t++)
            {
                var (word, tiers) = tables[t];
                if (tiers.Length == 0 || t > 0 && Same(tiers, tables[0].Item2)) continue; // the last one has the chances of all, and nobody reads them twice
                all.Add(Make.Text("Of/" + t, "middle", 120, y, 840, 56, words.Text(word, ("count", _free.MultiCount)), "rule"));
                y += 62;
                foreach (var tier in tiers)
                {
                    all.AddRange(Line(t + "/" + tier.Tier, y, FreeView.TierName(Desk, tier.Tier), tier.Percent, "label"));
                    y += 56;
                    foreach (var item in tier.Items)
                    {
                        all.AddRange(Line(t + "/" + item.Id, y, "     " + Things.Name(words, item.Id), item.Percent, "quiet"));
                        y += 50;
                    }
                }
                y += 36;
            }
            foot = y;
            return all;
        }

        private static bool Same(TierChance[] one, TierChance[] other) =>
            one.Select(t => (t.Tier, t.Percent)).SequenceEqual(other.Select(t => (t.Tier, t.Percent)))
            && one.SelectMany(t => t.Items).Select(i => (i.Id, i.Percent)).SequenceEqual(other.SelectMany(t => t.Items).Select(i => (i.Id, i.Percent)));

        private IEnumerable<Element> Line(string id, float y, string left, string percent, string role)
        {
            yield return Make.Text("Line/" + id, "middle", 120, y, 600, 50, left, role);
            yield return Make.Text("Line/" + id + "/Percent", "middle", 720, y, 240, 50, percent + " %", role == "quiet" ? "quiet" : "number", "right");
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
        }
    }
}
