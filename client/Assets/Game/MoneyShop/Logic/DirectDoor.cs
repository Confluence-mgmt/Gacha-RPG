using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Purchases;
using Game.SummonScreens;
using Game.UiKit;
using Grpc.Core;

namespace Game.MoneyShop
{
    /// <summary>The prices in money at a banner, right above those in crystals. One button for both: what they cost at worst is said before one is bought.</summary>
    public sealed class DirectDoor : IBesideThePulls
    {
        public const string Id = "Direct";

        /// <summary>What the page offers and this player can have, each with the price of the store. One without a price is not there.</summary>
        internal static (DirectPullOffer Offer, PurchaseOfferInfo Info, StorePrice Price)[] Offers(MenuDesk desk, BannerPage page) =>
            (page.Info.Direct?.Offers ?? Array.Empty<DirectPullOffer>())
                .Select(o => (Offer: o, It: MoneyBook.Now.Find(desk.Player, o.Id), Price: MoneyBook.Now.PriceOf(o.Id)))
                .Where(o => o.It != null && o.Price != null).Select(o => (o.Offer, o.It!.Value.Info, o.Price!)).ToArray();

        internal static string Name(MenuDesk desk, DirectPullOffer offer) => offer.Pulls == 1 ? desk.Words.Text(TextIds.DirectOne) : desk.Words.Text(TextIds.DirectMany, ("count", offer.Pulls));

        public IEnumerable<Element> Parts(MenuDesk desk, BannerPage page)
        {
            var offers = Offers(desk, page);
            if (offers.Length == 0) yield break;
            string Line((DirectPullOffer Offer, PurchaseOfferInfo Info, StorePrice Price) o, string role)
            {
                var line = desk.Words.Text(TextIds.DirectLine, ("what", Name(desk, o.Offer)), ("price", o.Price.Text));
                if (PlayerNames.Wide(line) * desk.Look.Role(role).Size <= 472) return line;
                return desk.Words.Text(TextIds.DirectShort, ("count", o.Offer.Pulls), ("price", o.Price.Text)); // never a price that is cut
            }
            yield return Make.Part(Id, "second-button", "bottom", 26, 1600, 500, 124, e =>
            {
                var fits = PlayerNames.Wide(Line(offers[0], "small")) * desk.Look.Role("label").Size <= 472;
                (e.Text, e.Role) = (Line(offers[0], "small"), fits ? "label" : "small");
                if (offers.Length > 1) e.Text2 = Line(offers[offers.Length - 1], "buttonSmall");
            });
        }

        public void Loaded(MenuDesk desk, BannerPage page)
        {
            if (page.Info.Direct?.Offers.Length > 0) _ = LoadAsync(desk);
        }

        /// <summary>Quietly: without it the banner is whole, only the prices in money are missing.</summary>
        private static async Task LoadAsync(MenuDesk desk)
        {
            try { await MoneyBook.Now.LoadAsync(desk); }
            catch (RpcException) { }
            catch (Exception e)
            {
                if (desk.Page is { } page && desk.Stands(page)) desk.Trouble(e);
            }
            desk.Redraw();
        }

        public void Tapped(MenuDesk desk, BannerPage page, string id)
        {
            if (id == Id && Offers(desk, page).Length > 0) desk.Open(new DirectPopUp(page));
        }
    }
}
