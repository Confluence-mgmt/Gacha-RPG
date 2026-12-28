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
            var spending = MoneyBook.Now.Spending;
            var table = _buying ? new Rows() : Table(offers, spending);
            var note = _buying ? "" : PackWords.Paragraphs(_page.Info.Direct?.WorstCasePulls > 0 ? null : words.Text(TextIds.DirectNever), spending?.LeftCents != null ? words.Text(TextIds.RLimitNote) : null, _note);
            float textHigh = Said.High(Desk, text, 840), rows = 150 * offers.Length, noteHigh = note.Length > 0 ? Said.High(Desk, note, 840, "quiet") + 16 : 0;
            var high = 146 + textHigh + 22 + rows + table.Height + 14 + noteHigh + 196;
            var top = 1140 - high / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = words.Text(TextIds.DirectTitle));
            var y = top + 146;
            foreach (var e in PackPopUp.Notes(Desk, y, text, "body")) yield return e;
            y += textHigh + 22;
            foreach (var (offer, info, price) in offers)
            {
                var id = Buy + offer.Id;
                yield return Make.Text(id + "/What", "middle", 120, y + 4, 420, 66, DirectDoor.Name(Desk, offer), "section");
                var over = spending?.LeftCents is { } left && info.UsCents > left;
                var owes = info.Refused == PurchasesErrorCodes.OwesPull;
                var paused = info.Refused == PurchasesErrorCodes.Paused;
                var worth = paused ? words.Text(TextIds.PausedShort) : owes ? words.Text(TextIds.OwesPull) : over ? words.Text(TextIds.Above) : Worth(offer);
                yield return Make.Text(id + "/Worth", "middle", 120, y + 72, 436, 48, worth, over || owes || paused ? "low" : PlayerNames.Role(Desk.Look, worth, 436, "quiet", "smallQuiet"));
                var waits = MoneyBook.Flow?.IsWaiting(offer.Id, out _) == true;
                yield return Make.Part(id, "main-button", "middle", 560, y, 410, 130, e =>
                {
                    e.Text = waits ? words.Text(TextIds.WaitsShort) : price.Text;
                    e.Role = PackWords.PriceRole(Desk, e.Text, 382);
                    if (_buying || waits || owes || paused) e.Tint = "off"; // a tap says why
                });
                y += 150;
            }
            foreach (var e in table.Parts(Desk, "Row", y)) yield return e;
            if (note.Length > 0)
                foreach (var part in PackPopUp.Notes(Desk, y + table.Height + 14, note, "quiet"))
                {
                    part.Id = "Note" + part.Id;
                    yield return part;
                }
            yield return Make.Part("Close", "second-button", "middle", 110, top + high - 176, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Chances", "second-button", "middle", 560, top + high - 176, 410, 130, e => e.Text = words.Text(TextIds.DirectChances));
        }

        /// <summary>The same in crystals.</summary>
        private string Worth(DirectPullOffer offer) => Desk.Words.Text(TextIds.DirectWorth, ("count", Written.Number(offer.Pulls == 1 ? _page.Info.PriceSingle : _page.Info.PriceMulti)));

        /// <summary>When the promised one comes at the latest, as the server says it, what that costs at most in the money of the player, and the own limit.</summary>
        private Rows Table((DirectPullOffer Offer, PurchaseOfferInfo Info, StorePrice Price)[] offers, SpendingInfo? spending)
        {
            var words = Desk.Words;
            var rows = new Rows();
            foreach (var (offer, _, price) in offers.Where(o => o.Offer.Pulls > 1))
                rows.Add(words.Text(TextIds.ROneOf, ("count", offer.Pulls)), StoreMoney.Times(price, 1, offer.Pulls));
            var within = _page.Info.Direct?.WorstCasePulls ?? 0;
            if (within > 0 && offers.Length > 0)
            {
                rows.Add(_page.Info.Featured is { } id ? words.Text(TextIds.RSure, ("name", Things.Name(words, id))) : words.Text(TextIds.RBest), words.Text(TextIds.RSureIn, ("count", Written.Number(within))));
                if (offers.All(o => o.Price.Amount > 0) && StoreMoney.Write(offers[0].Price, Dearest(offers.Select(o => (o.Offer.Pulls, o.Price.Amount)).ToArray(), within)) is { } most)
                    rows.Add(words.Text(TextIds.RMost), Said.Whole(most));
                else // The words of the store cannot be read, so the sums are left to be seen as what they are.
                    foreach (var (offer, _, price) in offers)
                        rows.Add(words.Text(TextIds.DirectWorst, ("what", DirectDoor.Name(Desk, offer))), Written.Number((within + offer.Pulls - 1) / Math.Max(1, offer.Pulls)) + " x " + Said.Whole(price.Text));
            }
            rows.Cut();
            rows.Add(words.Text(TextIds.RHave), Written.Number(Desk.Player.Crystals));
            if (spending is { LimitCents: { } limit, LeftCents: { } left }) rows.Add(words.Text(TextIds.RLeft), words.Text(TextIds.ROf, ("left", Said.Dollars(left)), ("limit", Said.Dollars(limit))));
            return rows;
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
