using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MoneyPages;
using Game.Purchases;
using Game.UiKit;
using OfferKind = Game.Config.OfferKind;

namespace Game.MoneyShop
{
    /// <summary>
    /// The last look before the window of the store: what comes, how much of it a debt takes, what it counts for the own limit, and the price of the
    /// store on the button. How it ended says NewsPopUp, wherever the player is by then.
    /// </summary>
    public sealed class PackPopUp : MenuPopUp
    {
        /// <summary>The safe part of the shortest glass, a phone of 1080 x 1920, is 1848 high. Its middle is that of the drawing, 1190.</summary>
        private const float Most = 1848, Highest = 1190 - Most / 2;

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
            string? waits = null;
            if (MoneyBook.Flow is { } flow && flow.IsWaiting(_offer, out var until)) waits = new PurchaseNews(PurchaseEnd.Waits, _offer) { UntilMs = until }.Text(words);
            var alone = _buying ? words.Text(TextIds.Opens) : waits; // then nothing else is to be thought about
            var units = alone != null ? new string[0] : offer.ChoiceOf.ToArray();
            var rows = alone != null ? new Rows() : PackWords.Table(Desk, offer, info.IsDouble, price, Book.Spending, info.UsCents);
            var text = alone ?? PackWords.Paragraphs(offer.Kind == OfferKind.StarterPack ? PackWords.OfTheTicket(Desk, units) : null, offer.Kind == OfferKind.StarterPack ? words.Text(TextIds.OnlyOnce) : null, offer.Daily != null ? words.Text(TextIds.CardMissed) : null, PackWords.StartsAfter(Desk, offer),
                Book.Spending?.LeftCents != null ? words.Text(TextIds.RLimitNote) : null, _note);
            float picture = 170, face = System.Math.Min(150, 840f / System.Math.Max(1, units.Length) - 8), unitsHigh = units.Length > 0 ? 118 + face : 0, textHigh = text.Length > 0 ? Said.High(Desk, text, 840, alone != null ? "body" : "quiet") + 20 : 0;
            var high = 140 + picture + 22 + rows.Height + unitsHigh + textHigh + 210;
            var gap = 32f;
            if (high > Most)
            {
                // On a short glass the words matter more: the picture gets smaller, and goes when too little of it would be left.
                var left = picture - (high - Most);
                high -= left < 60 ? picture + 22 : picture - left;
                picture = left < 60 ? 0 : left;
                if (high > Most) // then the notes move closer to each other
                {
                    var gaps = text.Split(new[] { Said.Gap }, System.StringSplitOptions.None).Length - 1;
                    (gap, high) = (12, high - 20 * gaps);
                }
            }
            var top = System.Math.Max(Highest, 1140 - high / 2); // a window stands a little above the middle, unless it is too high for that
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = PackWords.Title(Desk, offer));
            var y = top + 140;
            if (picture > 0) foreach (var e in Pile.Parts("Picture", "middle", 120, y, 840, picture, offer.Kind, Pile.SizeOf(Desk, _offer))) yield return e;
            y += picture > 0 ? picture + 22 : 0;
            // The choice is what this pack is about, so it stands above the numbers.
            if (units.Length > 0) yield return Make.Text("Unit/Words", "middle", 120, y + 2, 840, 48, words.Text(TextIds.StarterChoose), "body");
            for (var i = 0; i < units.Length; i++)
            {
                // All of them beside each other, whom he may choose from: many are smaller, and none stands beside the glass.
                var step = units.Length < 2 ? 0 : System.Math.Min(230, (840 - face) / (units.Length - 1));
                var (x, wide, few) = (120 + step * i, System.Math.Min(190, step == 0 ? 190 : step - 2), face == 150);
                var unit = units[i];
                yield return Make.Part("Unit/" + i, "art", "middle", x, y + 56, face, face, e => e.Art = Things.Face(unit));
                yield return Make.Text("Unit/" + i + "/Name", "middle", x + face / 2 - wide / 2, y + 58 + face, wide, 46, First(Things.Name(words, unit)), few ? "label" : "small", "center");
            }
            y += unitsHigh;
            foreach (var e in rows.Parts(Desk, "Row", y)) yield return e;
            y += rows.Height + 14;
            if (text.Length > 0)
                foreach (var e in Notes(Desk, y, text, alone != null ? "body" : "quiet", gap)) yield return e;
            var foot = top + high - 176;
            yield return Make.Part("Close", "second-button", "middle", 110, foot, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Buy", "main-button", "middle", 560, foot, 410, 130, e =>
            {
                (e.Text, e.Text2) = (words.Text(TextIds.Buy), price?.Text ?? words.Text(TextIds.NoPrice));
                if (price == null) e.State = State.Disabled;
                else if (_buying || waits != null) e.Tint = "off";
            });
        }

        /// <summary>Sentences below the rows, one under the other, from the left.</summary>
        internal static IEnumerable<Element> Notes(MenuDesk desk, float y, string text, string role, float gap = 32)
        {
            var parts = text.Split(new[] { Said.Gap }, System.StringSplitOptions.None);
            for (var i = 0; i < parts.Length; i++)
            {
                var high = Said.High(desk, parts[i], 840, role);
                yield return Make.Text(i == 0 ? "Words" : "Words/" + i, "middle", 120, y, 840, high, parts[i], role, "left", true);
                y += high + gap;
            }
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
