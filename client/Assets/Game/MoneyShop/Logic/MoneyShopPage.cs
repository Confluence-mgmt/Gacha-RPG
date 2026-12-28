using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MoneyPages;
using Game.UiKit;
using MoneyOffer = Game.Config.MoneyOffer;
using OfferKind = Game.Config.OfferKind;

namespace Game.MoneyShop
{
    /// <summary>
    /// Everything that is bought with money, but for summons, which stand at their banner. Each row says what comes, how many summons that is and
    /// what one costs, and has the price of the store on its button. Without that price nothing can be tapped, and no other one stands there.
    /// </summary>
    public sealed class MoneyShopPage : MenuPage
    {
        private const string Pack = "Pack/";
        private const float High = 238, Gap = 16, Wide = 424, Line = 44;

        private bool _asked;

        public override string? Title => Desk.Words.Text(TextIds.Title);

        private static MoneyBook Book => MoneyBook.Now;

        /// <summary>The list goes on under the title and under Back, and both its ends grow dark there instead of being cut.</summary>
        public override IEnumerable<Element> Parts() => List()
            .Append(EdgeTop()).Append(Make.Part("Edge/Foot", "art", "over", 0, 1904, 1080, 140, e => (e.Art, e.Tint, e.Wide) = ("edge_foot", "night", true)));

        /// <summary>It walks with the finger, so that it stands still on the glass: what hangs at the top would make the list begin below it. At rest there is nothing to hide.</summary>
        private Element EdgeTop() => Make.Part("Edge/Top", "art", "list", Pushed > 1 ? -180 : 3000, 489 + Pushed, 1440, 90, e => (e.Art, e.Tint) = ("edge_top", "night"));

        public override void Tick(float milliseconds) => Change(EdgeTop());

        private IEnumerable<Element> List()
        {
            var words = Desk.Words;
            var y = 563f;
            foreach (var e in Purse(y)) yield return e;
            y += PurseHigh + 20;
            if (Book.Packs?.Ticket.State == TicketState.Ready)
            {
                yield return Make.Part("Ticket", "panel", "list", 60, y, 960, 176);
                yield return Make.Part("Ticket/Sign", "art", "list", 84, y + 38, 100, 100, e => (e.Art, e.Tint) = ("icon_units", "sign"));
                yield return Make.Text("Ticket/Title", "list", 210, y + 24, 450, 64, words.Text(TextIds.Ticket), "body");
                yield return Make.Text("Ticket/About", "list", 210, y + 90, 450, 50, words.Text(TextIds.TicketAbout), "quiet");
                yield return Make.Part("Ticket/Choose", "second-button", "list", 676, y + 26, 320, 124, e => e.Text = words.Text(TextIds.TicketChoose));
                y += 196;
            }

            var all = Book.OnSale(Desk.Player).Where(o => o.Offer.Kind != OfferKind.DirectPull).ToArray();
            if (all.Length == 0 && !_asked)
            {
                for (var i = 0; i < 5; i++) yield return Make.Part("Coming " + i, "panel", "list", 60, y + (High + Gap) * i, 960, High, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            if (all.Length == 0)
            {
                yield return Make.Part("None", "panel", "list", 60, y, 960, 110, e => e.Text2 = words.Text(TextIds.NothingNow));
                y += 130;
            }
            else if (_asked && all.All(o => Book.PriceOf(o.Offer.Id) == null))
            {
                yield return Make.Part("NoPrices", "panel", "list", 60, y, 960, 300);
                yield return Make.Text("NoPrices/Words", "list", 92, y + 22, 896, 100, words.Text(TextIds.NoPrices), "body", "left", true);
                yield return Make.Part("AskAgain", "main-button", "list", 300, y + 146, 650, 130, e => e.Text = words.Text(TextIds.AskAgain));
                y += 320;
            }
            var packs = all.Where(o => o.Offer.Kind == OfferKind.CrystalPack).ToArray();
            if (packs.Length > 0 && PackWords.OnePull(Desk) is > 0 and var measure)
            {
                yield return Make.Part("Measure", "name-plate", "list", 208, y + 8, 664, 66, e => (e.Text, e.Role) = (words.Text(TextIds.RowMeasure, ("one", measure)), "body"));
                y += 94;
            }
            for (var i = 0; i < packs.Length; i++)
            {
                foreach (var e in Row(packs[i].Offer, packs[i].Info, y)) yield return e;
                y += RowHigh(packs[i].Offer, packs[i].Info) + Gap;
            }
            var others = all.Except(packs).ToArray();
            if (others.Length > 0)
            {
                yield return Make.Part("Packs", "name-plate", "list", 208, y + 8, 664, 66, e => (e.Text, e.Role) = (words.Text(TextIds.Packs), "section"));
                y += 94;
            }
            foreach (var one in others)
            {
                foreach (var e in Row(one.Offer, one.Info, y)) yield return e;
                y += RowHigh(one.Offer, one.Info) + Gap;
            }
            yield return Make.Part("Mine", "second-button", "list", 300, y + 10, 650, 130, e => e.Text = words.Text(TextIds.MyPurchases));
        }

        private bool Owes => Desk.Player.CrystalsOwed > 0;
        private string OwedWhy => Desk.Words.Text(TextIds.OwedWhy);
        private float PurseHigh => 262 + (Owes ? Said.High(Desk, OwedWhy, 896, "quiet") + 16 : 0);

        /// <summary>The bought ones, the free ones and what is owed, each by itself, and the own limit.</summary>
        private IEnumerable<Element> Purse(float y)
        {
            var words = Desk.Words;
            var player = Desk.Player;
            yield return Make.Part("Purse", "panel", "list", 60, y, 960, PurseHigh);
            var counts = new List<(string Id, string Word, long Count)> { ("Bought", TextIds.Bought, player.CrystalsPaid), ("Free", TextIds.Free, player.CrystalsFree) };
            if (Owes) counts.Add(("Owed", TextIds.Owed, player.CrystalsOwed));
            var wide = 896f / counts.Count;
            for (var i = 0; i < counts.Count; i++)
            {
                var (id, word, count) = counts[i];
                var x = 92 + wide * i;
                yield return Make.Text("Purse/" + id + "/Word", "list", x, y + 16, wide - 20, 44, words.Text(word), "quiet");
                yield return Make.Part("Purse/" + id + "/Sign", "art", "list", x, y + 68, 48, 48, e => (e.Art, e.Tint) = ("icon_crystal", "crystal"));
                yield return Make.Text("Purse/" + id, "list", x + 58, y + 62, wide - 78, 60, player.Loaded ? MenuNumber(count) : null, id == "Owed" ? "low" : "number");
            }
            var at = y + 132;
            if (Owes)
            {
                var high = Said.High(Desk, OwedWhy, 896, "quiet");
                yield return Make.Text("Purse/Why", "list", 92, at, 896, high, OwedWhy, "quiet", "left", true);
                at += high + 16;
            }
            var month = Book.Spending is not { } spending ? null : spending.LimitCents == null ? words.Text(TextIds.NoLimit)
                : words.Text(TextIds.Month, ("left", Said.Dollars(spending.LeftCents ?? 0)), ("limit", Said.Dollars(spending.LimitCents.Value)));
            yield return Make.Text("Purse/Month", "list", 92, at + 30, 570, 50, month, PlayerNames.Role(Desk.Look, month ?? "", 570, "quiet", "smallQuiet"));
            yield return Make.Part("Limit", "second-button", "list", 676, at - 8, 320, 124, e => e.Text = words.Text(TextIds.MyLimit));
        }

        private static string MenuNumber(long count) => Written.Number(count, 100_000_000);

        /// <summary>Where the two lines about summons stand in it.</summary>
        private float LinesAt(MoneyOffer offer, PurchaseOfferInfo info) => 82 + Line * PackWords.About(Desk, offer).Length + (info.IsDouble ? 52 : 0);

        private float RowHigh(MoneyOffer offer, PurchaseOfferInfo info) => LinesAt(offer, info) + 2 * Line + 20;

        private IEnumerable<Element> Row(MoneyOffer offer, PurchaseOfferInfo info, float y)
        {
            var words = Desk.Words;
            var id = Pack + offer.Id;
            var price = Book.PriceOf(offer.Id);
            var waits = MoneyBook.Flow?.IsWaiting(offer.Id, out _) == true;
            var high = RowHigh(offer, info);
            yield return Make.Part(id + "/Plate", "panel", "list", 60, y, 960, high);
            foreach (var e in Pile.Parts(id + "/Sign", "list", 76, y + 18, 154, high - 36, offer.Kind, Pile.SizeOf(Desk, offer.Id))) yield return e;
            yield return Make.Text(id + "/Title", "list", 246, y + 14, 420, 66, PackWords.Title(Desk, offer), "section");
            if (info.IsDouble) yield return Make.Part(id + "/First", "name-plate", "list", 246, y + 82, 300, 46, e => (e.Text, e.Role, e.Tint) = (words.Text(TextIds.First, ("once", Written.Number(PackWords.Now(offer, false)))), "small", "title"));
            var about = PackWords.About(Desk, offer);
            for (var i = 0; i < about.Length; i++) yield return Make.Text(id + "/About/" + i, "list", 246, y + 82 + Line * i, Wide, Line, about[i], PlayerNames.Role(Desk.Look, about[i], Wide, "quiet", "smallQuiet"));
            var top = y + LinesAt(offer, info);
            var (count, each) = PackWords.Lines(Desk, offer, info.IsDouble, price, Wide);
            yield return Make.Text(id + "/Pulls", "list", 246, top, Wide, Line, count, PlayerNames.Role(Desk.Look, count ?? "", Wide, "quiet", "smallQuiet"));
            yield return Make.Text(id + "/Each", "list", 246, top + Line, Wide, Line, each, PlayerNames.Role(Desk.Look, each ?? "", Wide, "label", "small"));
            yield return Make.Part(id, waits ? "second-button" : "main-button", "list", 676, y + high / 2 - 62, 320, 124, e =>
            {
                e.Text = waits ? words.Text(TextIds.WaitsShort) : price?.Text ?? words.Text(TextIds.NoPrice);
                e.Role = PackWords.PriceRole(Desk, e.Text, 292);
                if (waits) e.Tint = "off"; // it still answers: a tap says until when
                else if (price == null) e.State = Book.Prices == null || !_asked ? State.Loading : State.Disabled;
            });
        }

        public override async Task LoadAsync()
        {
            try { await Book.LoadAsync(Desk); }
            finally { _asked = true; }
            Desk.Redraw(); // the frame has a way here only while there is something
        }

        public override void Tapped(string id)
        {
            if (id == "Limit") Desk.Go(MoneyPlaces.Limit);
            else if (id == "Mine") Desk.Go(MoneyPlaces.Purchases);
            else if (id == "AskAgain") Desk.Load(this);
            else if (id == "Ticket/Choose") Desk.Open(new TicketPopUp());
            else if (id.StartsWith(Pack, StringComparison.Ordinal) && Book.Find(Desk.Player, id.Substring(Pack.Length)) is { } one) Desk.Open(new PackPopUp(one.Offer.Id));
        }
    }
}
