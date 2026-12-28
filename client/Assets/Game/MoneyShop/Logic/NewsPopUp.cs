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

        /// <summary>What it says, and with what picture. Only what the server has booked has the tick.</summary>
        internal static (string Title, string Icon, string Tint) Face(PurchaseNews news) => news.End switch
        {
            PurchaseEnd.Arrived => (TextIds.EndArrived, "icon_check", "heal"),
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
            var text = PackWords.Paragraphs(_news.Text(words), arrived && isPull ? words.Text(TextIds.PriceInstead) : null);
            var rows = new Rows();
            if (arrived && Desk.Player.CrystalsOwed < _owed) // not before the wallet says it
            {
                var paid = _owed - Desk.Player.CrystalsOwed;
                rows.Add(words.Text(TextIds.RCrystals), Written.Number(_news.Crystals));
                rows.Add(words.Text(TextIds.RWent), "-" + Written.Number(paid), true);
                rows.Add(words.Text(TextIds.RKeep), Written.Number(Math.Max(0, _news.Crystals - paid)));
                rows.Cut();
                rows.Add(words.Text(TextIds.ROwes), Written.Number(Desk.Player.CrystalsOwed), Desk.Player.CrystalsOwed > 0);
            }
            // What came is in the words already, by its number.
            var pack = arrived || _news.Offer.Length == 0 ? null : Said.Pack(Desk, _news.Offer);
            var high = Said.High(Desk, text, 840);
            var all = 140 + 170 + 24 + (pack == null ? 0 : 70) + high + (rows.Any ? rows.Height + 20 : 0) + 210;
            var top = 1140 - all / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, all, e => e.Text = words.Text(title));
            var y = top + 140;
            if (_news.End == PurchaseEnd.Arrived && offer != null && !isPull)
                foreach (var e in Pile.Parts("Pack/Picture", "middle", 120, y, 840, 170, offer.Kind, Pile.SizeOf(Desk, offer.Id))) yield return e;
            else yield return Make.Part("Pack/Picture/Ground", "art", "middle", 120, y, 840, 170, e => (e.Art, e.Form) = ("place-banner", "cover"));
            // The sign of how it stands. What has come has its own picture, and its sign sits in the corner.
            var small = _news.End == PurchaseEnd.Arrived && offer != null && !isPull;
            yield return Make.Part("Picture", "art", "middle", small ? 866 : 475, small ? y + 84 : y + 20, small ? 80 : 130, small ? 80 : 130, e => (e.Art, e.Tint) = (icon, tint));
            y += 170 + 24;
            if (pack != null) yield return Make.Text("Pack", "middle", 120, y - 4, 840, 64, pack, "section");
            y += pack == null ? 0 : 70;
            foreach (var e in PackPopUp.Notes(Desk, y, text, "body")) yield return e;
            foreach (var e in rows.Parts(Desk, "Row", y + high + 20)) yield return e;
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
