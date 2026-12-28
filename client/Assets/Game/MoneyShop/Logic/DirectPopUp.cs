using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MoneyPages;
using Game.Purchases;
using Game.SummonScreens;
using Game.UiKit;

namespace Game.MoneyShop
{
    /// <summary>
    /// Summons for money on one banner: each price beside the same in crystals, when the promised one comes at the latest and what that costs, and
    /// all chances one tap away. What is bought is what stood here: the server refuses when the banner is another one by now.
    /// </summary>
    public sealed class DirectPopUp : MenuPopUp
    {
        private const string Buy = "Buy/";
        private readonly BannerPage _page;
        private bool _buying;
        private string? _note;

        public DirectPopUp(BannerPage page) => _page = page;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var offers = DirectDoor.Offers(Desk, _page);
            var text = _buying ? words.Text(TextIds.Opens) : words.Text(TextIds.DirectAbout);
            var limit = MoneyBook.Now.Spending is { LimitCents: { } most, LeftCents: { } left } ? words.Text(TextIds.Month, ("left", Said.Dollars(left)), ("limit", Said.Dollars(most))) : null;
            var worst = _buying ? "" : PackWords.Paragraphs(Worst(offers), limit, _note);
            float textHigh = Said.High(Desk, text, 840), rows = 150 * offers.Length, worstHigh = worst.Length > 0 ? Said.High(Desk, worst, 840) + 30 : 0;
            var high = 156 + textHigh + 26 + rows + worstHigh + 200;
            var top = 1140 - high / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = words.Text(TextIds.DirectTitle));
            var y = top + 156;
            foreach (var e in Said.Paragraphs(Desk, "Words", "middle", y, 840, text, "center")) yield return e;
            y += textHigh + 26;
            foreach (var (offer, info, price) in offers)
            {
                var id = Buy + offer.Id;
                yield return Make.Text(id + "/What", "middle", 120, y + 4, 420, 66, DirectDoor.Name(Desk, offer), "section");
                yield return Make.Text(id + "/Worth", "middle", 120, y + 72, 436, 48, Worth(offer, price), PlayerNames.Role(Desk.Look, Worth(offer, price), 436, "quiet", "smallQuiet"));
                var waits = MoneyBook.Flow?.IsWaiting(offer.Id, out _) == true;
                yield return Make.Part(id, "main-button", "middle", 560, y, 410, 130, e =>
                {
                    e.Text = waits ? words.Text(TextIds.WaitsShort) : price.Text;
                    e.Role = PackWords.PriceRole(Desk, e.Text, 382);
                    if (_buying || waits) e.Tint = "off";
                });
                y += 150;
            }
            if (worst.Length > 0)
                foreach (var e in Said.Paragraphs(Desk, "Worst", "middle", y + 10, 840, worst, "center")) yield return e;
            yield return Make.Part("Close", "second-button", "middle", 110, top + high - 176, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Chances", "second-button", "middle", 560, top + high - 176, 410, 130, e => e.Text = words.Text(TextIds.DirectChances));
        }

        /// <summary>The same in crystals, and what one of many costs.</summary>
        private string Worth(DirectPullOffer offer, StorePrice price)
        {
            var count = Written.Number(offer.Pulls == 1 ? _page.Info.PriceSingle : _page.Info.PriceMulti);
            var each = offer.Pulls > 1 && StoreMoney.Times(price, 1, offer.Pulls) is { } one ? Desk.Words.Text(TextIds.DirectWorthEach, ("count", count), ("price", one)) : null;
            return each != null && PlayerNames.Wide(each) * Desk.Look.Role("smallQuiet").Size <= 436 ? each : Desk.Words.Text(TextIds.DirectWorth, ("count", count));
        }

        /// <summary>In summons as the server says it, and in the money of the player, however he buys them.</summary>
        private string Worst((DirectPullOffer Offer, PurchaseOfferInfo Info, StorePrice Price)[] offers)
        {
            var words = Desk.Words;
            var within = _page.Info.Direct?.WorstCasePulls ?? 0;
            if (within <= 0) return words.Text(TextIds.DirectNever);
            var text = _page.Info.Featured is { } id ? words.Text(TextIds.DirectWithin, ("name", Things.Name(words, id)), ("count", Written.Number(within))) : words.Text(TextIds.DirectBest, ("count", Written.Number(within)));
            if (offers.Length > 0 && StoreMoney.Write(offers[0].Price, Dearest(offers.Select(o => (o.Offer.Pulls, o.Price.Amount)).ToArray(), within)) is { } most && offers.All(o => o.Price.Amount > 0))
                return text + Said.Gap + words.Text(TextIds.DirectMost, ("total", Said.Whole(most)));
            // When the words of the store cannot be read, the sums are left to be seen as what they are.
            foreach (var (offer, _, price) in offers)
                text += Said.Gap + words.Text(TextIds.DirectWorst, ("times", Written.Number((within + offer.Pulls - 1) / Math.Max(1, offer.Pulls))), ("what", DirectDoor.Name(Desk, offer)), ("total", Said.Whole(price.Text)));
            return text;
        }

        /// <summary>
        /// The most that somebody can pay who buys until so many are made, in any mix, as the server counts it in dollars (DirectOffers.DearestWay):
        /// the dearest way to come short of them by at least one, and then the dearest offer.
        /// </summary>
        public static decimal Dearest((int Pulls, decimal Price)[] offers, long within)
        {
            var most = new decimal[within];
            for (var n = 1; n < within; n++)
                most[n] = offers.Where(o => o.Pulls > 0 && o.Pulls <= n).Select(o => most[n - o.Pulls] + o.Price).Append(most[n - 1]).Max();
            return most[within - 1] + offers.Max(o => o.Price);
        }

        public override void Tick(float milliseconds)
        {
            if (!_buying && DirectDoor.Offers(Desk, _page).Length == 0) Desk.Close(this);
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id == "Chances") Desk.Open(new DetailsPopUp(_page));
            else if (id.StartsWith(Buy, StringComparison.Ordinal) && !_buying && DirectDoor.Offers(Desk, _page).Any(o => Buy + o.Offer.Id == id) && MoneyBook.Flow?.IsWaiting(id.Substring(Buy.Length), out _) == false)
                _ = BuyAsync(id.Substring(Buy.Length));
        }

        private async Task BuyAsync(string offer)
        {
            (_buying, _note) = (true, null);
            Show();
            var news = await MoneyBook.Now.BuyAsync(Desk, offer, _page.Info);
            _buying = false;
            if (!Stands) return;
            if (news.End == PurchaseEnd.Cancelled || news.End == PurchaseEnd.Busy)
            {
                _note = news.Text(Desk.Words);
                MoneyBook.Flow?.Read(news);
                Show();
                return;
            }
            Desk.Close(this);
            if (Desk.Page is { } page) Desk.Load(page); // the banner or the count is another one than here
        }
    }
}
