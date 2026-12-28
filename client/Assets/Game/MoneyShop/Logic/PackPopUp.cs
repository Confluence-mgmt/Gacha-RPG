using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MoneyPages;
using Game.Purchases;
using Game.UiKit;

namespace Game.MoneyShop
{
    /// <summary>
    /// The last look before the window of the store: what comes, how much of it a debt takes, what it counts for the own limit, and the price of the
    /// store on the button. How it ended says NewsPopUp, wherever the player is by then.
    /// </summary>
    public sealed class PackPopUp : MenuPopUp
    {
        private readonly string _offer;
        private bool _buying;
        private string? _note;

        public PackPopUp(string offer) => _offer = offer;

        private static MoneyBook Book => MoneyBook.Now;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            // It may be gone since, as after a birthday in another time zone or the last one of a pack. Then the frame puts its Close here, and Tick closes.
            if (!(Book.Find(Desk.Player, _offer) is { } it)) yield break;
            var (offer, info) = it;
            var price = Book.PriceOf(_offer);
            var units = _buying ? new string[0] : offer.ChoiceOf.ToArray();
            string? waits = null;
            if (MoneyBook.Flow is { } flow && flow.IsWaiting(_offer, out var until)) waits = new PurchaseNews(PurchaseEnd.Waits, _offer) { UntilMs = until }.Text(words);
            var what = _buying ? words.Text(TextIds.Opens) : PackWords.What(Desk, offer, info.IsDouble);
            var rest = _buying ? "" : waits ?? PackWords.Paragraphs(offer.Kind == Config.OfferKind.StarterPack ? words.Text(TextIds.OnlyOnce) : null, PackWords.StartsAfter(Desk, offer), PackWords.Debt(Desk, PackWords.Now(offer, info.IsDouble)),
                PackWords.Pulls(Desk, offer, info.IsDouble, price, Desk.Player.CrystalsOwed), PackWords.Later(Desk, offer, info.IsDouble, price), PackWords.Counts(Desk, Book.Spending, info.UsCents), _note);
            float whatHigh = Said.High(Desk, what, 840), unitsHigh = units.Length > 0 ? 230 : 0, restHigh = rest.Length > 0 ? Said.High(Desk, rest, 840) + 28 : 0;
            var high = 316 + whatHigh + unitsHigh + restHigh + 212;
            var top = 1140 - high / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = PackWords.Title(Desk, offer));
            yield return Make.Part("Picture", "art", "middle", 475, top + 146, 130, 130, e => (e.Art, e.Tint) = _buying ? ("icon_shop", "sign") : waits != null ? ("icon_clock", "sign") : ("icon_crystal", "crystal"));
            var y = top + 300;
            foreach (var e in Said.Paragraphs(Desk, "Words", "middle", y, 840, what, "center")) yield return e;
            y += whatHigh + 20;
            for (var i = 0; i < units.Length; i++)
            {
                var x = 540 + 215 * (i - (units.Length - 1) / 2f) - 75;
                var unit = units[i];
                yield return Make.Part("Unit/" + i, "art", "middle", x, y, 150, 150, e => e.Art = Things.Face(unit));
                yield return Make.Text("Unit/" + i + "/Name", "middle", x - 30, y + 152, 210, 46, First(Things.Name(words, unit)), "label", "center");
            }
            y += unitsHigh + 8;
            if (rest.Length > 0)
                foreach (var e in Said.Paragraphs(Desk, "Rest", "middle", y, 840, rest, "center")) yield return e;
            var foot = top + high - 176;
            yield return Make.Part("Close", "second-button", "middle", 110, foot, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Buy", "main-button", "middle", 560, foot, 410, 130, e =>
            {
                (e.Text, e.Text2) = (words.Text(TextIds.Buy), price?.Text ?? words.Text(TextIds.NoPrice));
                if (price == null) e.State = State.Disabled;
                else if (_buying || waits != null) e.Tint = "off";
            });
        }

        /// <summary>The first name: there is no room for two.</summary>
        private static string First(string name) => name.Split(' ')[0];

        public override void Tick(float milliseconds)
        {
            if (!_buying && Book.Find(Desk.Player, _offer) == null) Desk.Close(this);
        }

        public override void Tapped(string id)
        {
            // Also while the store is open: what comes of it is told wherever the player is.
            if (id == "Close") Desk.Close(this);
            else if (id == "Buy" && !_buying && Book.PriceOf(_offer) != null && MoneyBook.Flow?.IsWaiting(_offer, out _) == false) _ = BuyAsync();
        }

        private async Task BuyAsync()
        {
            (_buying, _note) = (true, null);
            Show();
            var news = await Book.BuyAsync(Desk, _offer);
            _buying = false;
            if (!Stands) return; // it stays news until he has read it
            if (news.End == PurchaseEnd.Cancelled || news.End == PurchaseEnd.Busy)
            {
                // He closed it himself, and may want to look again.
                _note = news.Text(Desk.Words);
                MoneyBook.Flow?.Read(news);
                Show();
            }
            else Desk.Close(this);
        }
    }
}
