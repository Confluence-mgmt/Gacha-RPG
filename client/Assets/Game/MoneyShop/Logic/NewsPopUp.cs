using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.MoneyPages;
using Game.Purchases;
using Game.UiKit;

namespace Game.MoneyShop
{
    /// <summary>How a purchase stands: a picture, a title and the words. While it is open the next word about the same purchase takes the place of this one.</summary>
    public sealed class NewsPopUp : MenuPopUp
    {
        private readonly PurchaseFlow _flow;
        private PurchaseNews _news;
        private long _owed;
        private bool _told;

        public NewsPopUp(PurchaseFlow flow, PurchaseNews news) => (_flow, _news) = (flow, news);

        /// <summary>What it says, and with what picture. Only what the server has booked has the crystal or the tick.</summary>
        internal static (string Title, string Icon, string Tint) Face(PurchaseNews news) => news.End switch
        {
            PurchaseEnd.Arrived => (TextIds.EndArrived, news.Crystals > 0 ? "icon_crystal" : "icon_check", news.Crystals > 0 ? "crystal" : "heal"),
            PurchaseEnd.NotConfirmed => (TextIds.EndPaid, "icon_shop", "sign"),
            PurchaseEnd.Held => (TextIds.EndHeld, "icon_info", "sign"),
            PurchaseEnd.Waits => (TextIds.EndWaits, "icon_clock", "sign"),
            PurchaseEnd.Cancelled or PurchaseEnd.Declined or PurchaseEnd.NoStore or PurchaseEnd.NoAnswer or PurchaseEnd.UpdateNeeded or PurchaseEnd.Refused or PurchaseEnd.Unsettled or PurchaseEnd.NotPaid
                => (TextIds.EndNot, "icon_close", "danger"),
            _ => (TextIds.EndOther, "icon_info", "sign"),
        };

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var (title, icon, tint) = Face(_news);
            var isPull = Desk.Config.Tables.MoneyOfferTable.TryFindById(_news.Offer, out var offer) && offer.Kind == Config.OfferKind.DirectPull;
            var arrived = _news.End == PurchaseEnd.Arrived && _news.Crystals > 0;
            var text = PackWords.Paragraphs(_news.Text(words), arrived && isPull ? words.Text(TextIds.PriceInstead) : null,
                !arrived || Desk.Player.CrystalsOwed >= _owed ? null // not before the wallet says it
                    : words.Text(Desk.Player.CrystalsOwed > 0 ? TextIds.OwesNow : TextIds.OwesNothing, ("pays", Written.Number(_owed - Desk.Player.CrystalsOwed)), ("owed", Written.Number(Desk.Player.CrystalsOwed))));
            // What came is in the words already, by its number.
            var pack = arrived || _news.Offer.Length == 0 ? null : Said.Pack(Desk, _news.Offer);
            var high = Said.High(Desk, text, 840);
            var all = 316 + (pack == null ? 0 : 70) + high + 212;
            var top = 1140 - all / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, all, e => e.Text = words.Text(title));
            yield return Make.Part("Picture", "art", "middle", 475, top + 146, 130, 130, e => (e.Art, e.Tint) = (icon, tint));
            var y = top + 300;
            if (pack != null) yield return Make.Text("Pack", "middle", 120, y - 4, 840, 64, pack, "section", "center");
            y += pack == null ? 0 : 70;
            foreach (var e in Said.Paragraphs(Desk, "Words", "middle", y, 840, text, "center")) yield return e;
            var mine = title == TextIds.EndPaid || title == TextIds.EndHeld || title == TextIds.EndOther;
            yield return Make.Part("Close", "second-button", "middle", mine ? 110 : 330, top + all - 176, mine ? 410 : 420, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            if (mine) yield return Make.Part("Mine", "second-button", "middle", 560, top + all - 176, 410, 130, e => e.Text = words.Text(TextIds.MyPurchases));
        }

        public override void Tick(float milliseconds)
        {
            // It was confirmed, or it waits no longer, while he reads.
            if (!_flow.News.Contains(_news) && _flow.News.LastOrDefault(n => n.Offer == _news.Offer) is { } newer) (_news, _told) = (newer, false);
            if (_told) return;
            _told = true;
            if (_news.End == PurchaseEnd.Arrived)
            {
                _owed = Desk.Player.CrystalsOwed;
                // The crystals fly only here: the server has booked them. What a debt takes never reaches the counter.
                if (_news.Crystals > _owed) Desk.Fly(new Received { Lines = new[] { new ReceivedLine { As = ReceivedAs.Goods, Id = "crystals", Count = _news.Crystals } } }, "Picture");
                Desk.Refresh();
            }
            Show();
        }

        public override void Tapped(string id)
        {
            if (id != "Close" && id != "Mine") return;
            _flow.Read(_news);
            Desk.Close(this);
            if (id == "Mine") Desk.Go(MoneyPlaces.Purchases);
        }
    }
}
