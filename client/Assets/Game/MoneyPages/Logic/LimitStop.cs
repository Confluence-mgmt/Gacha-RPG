using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Purchases;
using Game.UiKit;

namespace Game.MoneyPages
{
    /// <summary>
    /// The tap on "buy" of every shop. What is above the player's own limit is said here, before a store opens, with the way to the limit. Only the
    /// server decides it, so an old page never says it wrongly.
    /// </summary>
    public static class LimitStop
    {
        /// <param name="seen">As in PurchaseFlow.BuyAsync.</param>
        /// <returns>How the tap ended. Refused by the limit it is told already, everything else is for the shop to tell.</returns>
        public static async Task<PurchaseNews> BuyAsync(MenuDesk desk, PurchaseFlow flow, string offer, BannerInfo? seen = null)
        {
            var page = desk.Page;
            var news = await flow.BuyAsync(offer, seen);
            if (news.End != PurchaseEnd.Refused || news.Code != PrivacyErrorCodes.OverLimit || page == null || !desk.Stands(page)) return news;
            if (desk.Open(new LimitPopUp(offer, flow.Offers?.Offers.FirstOrDefault(o => o.Id == offer)?.UsCents))) flow.Read(news);
            return news;
        }
    }

    /// <summary>Why this pack cannot be bought now, in the numbers of the server.</summary>
    internal sealed class LimitPopUp : MenuPopUp
    {
        private readonly string _offer;
        private readonly long? _cents;
        private SpendingInfo? _now;

        public LimitPopUp(string offer, long? cents) => (_offer, _cents) = (offer, cents);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var text = words.Text(TextIds.Stop);
            // It may fit by now, when the month or the limit has changed in this very moment. Then only what is always true is said.
            if (_now is { LimitCents: { } limit, LeftCents: { } left } now && _cents is { } cents && cents > left)
                text += Said.Gap + words.Text(TextIds.StopNumbers, ("pack", Said.Pack(Desk, _offer)), ("dollars", Said.Dollars(cents)), ("left", Said.Dollars(left)), ("limit", Said.Dollars(limit)), ("time", Said.Time(now.NextMonthAtMs)))
                    + (now.WaitingCents > 0 ? Said.Gap + words.Text(TextIds.StopWaits, ("waits", Said.Dollars(now.WaitingCents))) : "");
            var high = Said.High(Desk, text, 840);
            var all = high + 380;
            var top = 1140 - all / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, all, e => e.Text = words.Text(TextIds.StopTitle));
            foreach (var e in Said.Paragraphs(Desk, "Words", "middle", top + 156, 840, text, "center")) yield return e;
            yield return Make.Part("Close", "second-button", "middle", 110, top + all - 176, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part(MoneyPlaces.Limit, "main-button", "middle", 560, top + all - 176, 410, 130, e => e.Text = words.Text(TextIds.StopGo));
        }

        public override async Task LoadAsync()
        {
            _now = (await Desk.Server.Service<IPrivacyService>().GetPrivacy()).Spending;
            Show();
        }

        public override void Tapped(string id)
        {
            if (id != "Close" && id != MoneyPlaces.Limit) return;
            Desk.Close(this);
            if (id == MoneyPlaces.Limit) Desk.Go(id);
        }
    }
}
