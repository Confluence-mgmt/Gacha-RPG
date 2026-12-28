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
                foreach (var e in Portal(0)) yield return e;
            // The chances, before the first draw too: the best of them, all of them one tap away.
            var best = free.Odds.Each.OrderByDescending(t => t.Tier).FirstOrDefault();
            yield return Make.Part("Odds", "panel", "bottom", 60, 1614, 960, 176);
            if (best != null) yield return Make.Text("Chance", "bottom", 96, 1632, 640, 60, Text(TextIds.FreeChance, ("tier", TierName(best.Tier)), ("percent", best.Percent)), "label");
            var left = free.RedrawsLeft;
            yield return Make.Text("Left", "bottom", 96, 1700, free.Lost ? 890 : 640, 76, free.Lost ? Text(TextIds.FreeLost) : left > 1 ? Text(TextIds.FreeLeft, ("count", left)) : Text(left == 1 ? TextIds.FreeLeftOne : TextIds.FreeLeftNone), "quiet", "left", free.Lost);
            if (!free.Lost) yield return Make.Part("Chances", "second-button", "bottom", 744, 1640, 252, 124, e => e.Text = Text(TextIds.FreeChances));
            foreach (var e in Go(!shown ? Text(TextIds.FreeGo, ("count", free.MultiCount)) : Text(free.Lost ? TextIds.FreeAgain : TextIds.FreeKeep))) yield return e;
            if (shown && !free.Lost && left > 0) yield return Make.Part("Again", "second-button", "bottom", 320, 2082, 440, 132, e => (e.Text, e.Text2) = (Text(TextIds.FreeAgain), Text(TextIds.FreeAgainLine, ("count", left))));
        }

        public override IEnumerable<Element> Moving(float since)
        {
            if (!Drawn)
                foreach (var e in Portal(since)) yield return e;
            foreach (var e in base.Moving(since)) yield return e;
        }

        private static IEnumerable<Element> Portal(float since)
        {
            var turn = SessionPage.IsStill ? 0 : since / 1000;
            yield return Picture("Portal/Light", "portal_light", "field", 540, 950, 688, 688, null, turn * 14 % 360);
            yield return Picture("Portal", "portal_ring", "field", 540, 950, 990, 990, null, turn * 5 % 360);
        }

        /// <summary>Four beside each other, in the order of the portal but the best first. Who is new has a flag, once.</summary>
        private IEnumerable<Element> Cards(FreeSummonInfo free)
        {
            var had = new HashSet<string>(Desk.Player.Units.Select(u => u.Unit), StringComparer.Ordinal);
            var cards = free.Drawn.OrderByDescending(d => d.Tier).ToArray();
            for (var i = 0; i < cards.Length; i++)
            {
                var (card, row) = (cards[i], i / 4);
                var many = Math.Min(4, cards.Length - 4 * row);
                float x = 540 - 128 * many + 256 * (i % 4), y = 356 + 400 * row;
                yield return Make.Part("Card/" + (i + 1), "unit-card", "field", x + 14, y, 228, 228, e =>
                {
                    (e.Art, e.Icon, e.Tint) = (Things.Face(card.Id), Things.ElementOf(Desk.Config, card.Id), Reveal.TintOf(card.Tier));
                    if (had.Add(card.Id)) (e.Flag, e.FlagTint) = (Text(TextIds.FreeNew), "heal");
                });
                yield return Make.Part("Stars/" + (i + 1), "star-row", "field", x + 66, y + 190, 124, 28, e => e.Count = e.Max = Reveal.RingsOf(card.Tier));
                yield return Make.Text("Name/" + (i + 1), "field", x, y + 238, 256, 44, Name(card.Id).Split(' ')[0], "label", "center");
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
            if (id == "Chances") Desk.Open(new ChancesPopUp(Free));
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
            yield return Make.Part("Box", "pop-up", "middle", 60, 330, 960, 1540, e => e.Text = words.Text(TextIds.FreeChances));
            float y = 480;
            var tables = new[] { (TextIds.ChancesEach, _free.Odds.Each), (TextIds.ChancesLast, _free.Odds.LastOfMulti) };
            for (var t = 0; t < tables.Length; t++)
            {
                var (word, tiers) = tables[t];
                if (tiers.Length == 0) continue;
                yield return Make.Text("Of/" + t, "middle", 120, y, 840, 56, words.Text(word, ("count", _free.MultiCount)), "rule");
                y += 62;
                foreach (var tier in tiers)
                {
                    foreach (var e in Line(t + "/" + tier.Tier, y, FreeView.TierName(Desk, tier.Tier), tier.Percent, "label")) yield return e;
                    y += 56;
                    foreach (var item in tier.Items)
                    {
                        foreach (var e in Line(t + "/" + item.Id, y, "     " + Things.Name(words, item.Id), item.Percent, "quiet")) yield return e;
                        y += 50;
                    }
                }
                y += 36;
            }
            yield return Make.Part("Close", "main-button", "middle", 330, 1700, 420, 130, e => e.Text = words.Text(Menu.TextIds.Close));
        }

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
