using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.SummonScreens
{
    /// <summary>
    /// The free choice of a banner: everything in its pool, the best first. An account has one choice, so a second question comes before
    /// it. Before it is earned one can look.
    /// </summary>
    public sealed class ChoosePopUp : MenuPopUp
    {
        private const string Card = "Pick/";
        private BannerPage _page;
        private readonly Action _done;
        private (ItemChance Item, SummonTier Tier)[] _pool;
        private string? _chosen;

        public ChoosePopUp(BannerPage page, Action done)
        {
            (_page, _done) = (page, done);
            _pool = PoolOf(page);
        }

        /// <summary>The page behind it was asked for anew.</summary>
        internal void Renew(BannerPage page)
        {
            (_page, _pool) = (page, PoolOf(page));
            Show();
        }

        private static (ItemChance Item, SummonTier Tier)[] PoolOf(BannerPage page) => page.Rows.SelectMany(r => r.Each).Concat(page.Info.Next.Tiers).OrderByDescending(t => t.Tier)
                .SelectMany(t => t.Items.Select(i => (i, t.Tier))).GroupBy(i => i.i.Id).Select(g => g.First()).ToArray();

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var choice = _page.Info.Choice;
            var dull = !choice.Ready || _chosen == null;
            yield return Make.Part("Panel", "panel", "tall", 28, 412, 1024, 1617);
            yield return Make.Text("Head", "top", 64, 432, 640, 64, words.Text(TextIds.ChooseTitle), "section");
            yield return Make.Text("Count", "top", 700, 432, 310, 64, Math.Min(choice.After, _page.Info.Counters.Pulls) + "/" + choice.After, "number", "right");
            yield return Make.Text("When", "top", 64, 496, 950, 50, words.Text(TextIds.ChoiceAt, ("count", choice.After)), "quiet");
            for (var i = 0; i < _pool.Length; i++)
            {
                var (item, tier) = _pool[i];
                float x = 70 + 320 * (i % 3), y = 580 + 320 * (i / 3);
                var element = Things.IsUnit(item.Id) ? Things.ElementOf(Desk.Config, item.Id) : "neutral";
                yield return Make.Part(Card + item.Id, element == "neutral" ? "item-card" : "unit-card", "list", x + 40, y, 220, 220, e =>
                {
                    (e.Means, e.Tint) = (item.Id, Reveal.TintOf(tier));
                    if (element == "neutral") Things.Show(Desk.Config, e, item.Id);
                    else (e.Icon, e.Art) = (element, Things.Face(item.Id));
                    if (_chosen == item.Id) e.State = State.Selected;
                });
                yield return Make.Text("Name/" + item.Id, "list", x, y + 224, 300, 44, Things.Name(words, item.Id), "small", "center");
            }
            yield return Make.Room("Foot", "bottom", 1870);
            yield return Make.Part("Close", "second-button", "bottom", 64, 1885, 330, 124, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Choose", dull ? "second-button" : "main-button", "bottom", 536, 1881, 480, 132, e =>
            {
                e.Text = words.Text(TextIds.Choose);
                if (dull) e.Tint = "off";
            });
        }

        public override void Tapped(string id)
        {
            if (Desk.Busy) return; // the portal opens here
            if (id == "Close") Desk.Close(this);
            else if (id.StartsWith(Card, StringComparison.Ordinal))
            {
                _chosen = id.Substring(Card.Length);
                Show();
            }
            else if (id == "Choose" && !_page.Info.Choice.Ready) Desk.Say(SummonErrorCodes.ChoiceTooEarly);
            else if (id == "Choose" && _chosen is { } chosen)
            {
                var words = Desk.Words;
                Desk.Open(new MessagePopUp(words.Text(TextIds.ChooseTitle), words.Text(TextIds.ChooseAsk, ("name", Things.Name(words, chosen))), words.Text(Menu.TextIds.Close), words.Text(TextIds.Done), () => Choose(chosen)));
            }
        }

        private void Choose(string chosen)
        {
            var one = _pool.First(p => p.Item.Id == chosen);
            _ = Desk.ChangeAsync(new ChooseRequest { RequestId = Guid.NewGuid(), BannerId = _page.Info.Id, Id = chosen }, (s, r) => s.Service<ISummonService>().Choose(r), reply =>
            {
                Desk.Close(this);
                // The portal opens for this one too.
                var cards = RevealCard.Of(new PullReply { Pulls = new[] { new PulledOne { Id = chosen, Tier = one.Tier, Featured = one.Item.Featured } }, Received = reply.Received }, Desk.Player);
                Desk.Open(new RevealPopUp(cards, null, null, null));
                Desk.Player.Take(reply.Received);
                _done();
            }, _ =>
            {
                _done();
                return false;
            });
        }
    }
}
