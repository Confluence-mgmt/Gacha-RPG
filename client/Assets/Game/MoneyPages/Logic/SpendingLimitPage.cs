using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Grpc.Core;

namespace Game.MoneyPages
{
    /// <summary>The own limit for a month: how much of it is spent, waits and is left, and how it counts. Every number is the server's.</summary>
    public sealed class SpendingLimitPage : MenuPage
    {
        private SpendingInfo? _now;
        private (string Offer, long Cents, string? Price)? _example;
        private long _next = long.MaxValue;

        public override string? Title => Desk.Words.Text(TextIds.Limit);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (!(_now is { } now))
            {
                for (var i = 0; i < 2; i++) yield return Make.Part("Coming " + i, "panel", "list", 60, 563 + 500 * i, 960, 480, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            yield return Said.AboveBack();
            var y = 563f;
            if (now.RaiseWaits)
            {
                // It comes first: what was asked for does not hold yet.
                var text = words.Text(now.RaiseToCents == null ? TextIds.RaiseToNone : TextIds.RaiseTo, ("limit", Said.Limit(Desk, now.RaiseToCents)), ("time", Said.Time(now.RaiseAtMs)), ("now", Said.Limit(Desk, now.LimitCents)));
                var high = Said.High(Desk, text, 896);
                yield return Make.Part("Raise", "panel", "list", 60, y, 960, high + 294, e => e.Text = words.Text(TextIds.Raise));
                yield return Make.Text("Raise/Words", "list", 92, y + 112, 896, high, text, "body", "left", true);
                yield return Make.Part("Raise/Stop", "second-button", "list", 188, y + high + 136, 704, 130, e => e.Text = words.Text(TextIds.RaiseStop, ("limit", Said.Limit(Desk, now.LimitCents))));
                y += high + 314;
            }

            var count = words.Text(now.LeftCents == 0 ? TextIds.MonthFull : TextIds.MonthEnds, ("time", Said.Time(now.NextMonthAtMs)));
            var countHigh = Said.High(Desk, count, 896, "quiet");
            yield return Make.Part("Month", "panel", "list", 60, y, 960, 124 + 4 * 78 + countHigh + 24, e => e.Text = words.Text(TextIds.Month));
            var rows = new[]
            {
                ("Limit", TextIds.MonthLimit, Said.Limit(Desk, now.LimitCents)),
                ("Spent", TextIds.MonthSpent, Said.Dollars(now.UsedCents - now.WaitingCents)),
                ("Waits", TextIds.MonthWaits, Said.Dollars(now.WaitingCents)),
                ("Left", TextIds.MonthLeft, Said.Limit(Desk, now.LeftCents)),
            };
            for (var i = 0; i < rows.Length; i++)
            {
                var (id, word, value) = rows[i];
                yield return Make.Text("Month/" + id + "/Word", "list", 92, y + 112 + 78 * i, 500, 60, words.Text(word));
                yield return Make.Text("Month/" + id, "list", 600, y + 112 + 78 * i, 388, 60, value, "number", "right");
            }
            yield return Make.Text("Month/Ends", "list", 92, y + 124 + 4 * 78, 896, countHigh, count, "quiet", "left", true);
            y += 124 + 4 * 78 + countHigh + 44;
            yield return Make.Part("Change", "main-button", "list", 188, y, 704, 140, e => e.Text = words.Text(now.LimitCents == null ? TextIds.Set : TextIds.Change));
            y += 164;

            var how = words.Text(TextIds.How);
            if (_example is { } one) how += Said.Gap + words.Text(one.Price == null ? TextIds.Example : TextIds.ExamplePrice, ("pack", Said.Pack(Desk, one.Offer)), ("dollars", Said.Dollars(one.Cents)), ("price", Said.Whole(one.Price ?? "")));
            var howHigh = Said.High(Desk, how, 896);
            yield return Make.Part("How", "panel", "list", 60, y, 960, howHigh + 134, e => e.Text = words.Text(TextIds.HowTitle));
            foreach (var e in Said.Paragraphs(Desk, "How/Words", "list", y + 112, 896, how)) yield return e;
            y += howHigh + 154;
            yield return Make.Part("Purchases", "second-button", "list", 188, y, 704, 130, e => e.Text = words.Text(TextIds.Purchases));
        }

        public override async Task LoadAsync()
        {
            Take((await Desk.Server.Service<IPrivacyService>().GetPrivacy()).Spending);
            var flow = MoneyPlaces.Flow();
            // What it counts says the server. What the store asks for it, only the store.
            var offers = (await Desk.Server.Service<IPurchasesService>().GetPurchases(new GetPurchasesRequest())).Offers.Where(o => o.UsCents > 0).OrderBy(o => o.UsCents).ThenBy(o => o.Id, StringComparer.Ordinal).ToArray();
            var prices = flow == null ? null : await flow.PricesAsync();
            string? Price(PurchaseOfferInfo offer) => prices != null && prices.TryGetValue(offer.Id, out var price) ? price.Text : null;
            var shown = offers.FirstOrDefault(o => Price(o) != null) ?? offers.FirstOrDefault();
            _example = shown == null ? ((string, long, string?)?)null : (shown.Id, shown.UsCents, Price(shown));
            Show();
        }

        /// <summary>A higher limit begins to hold, or a month ends, while the page stands there.</summary>
        public override void Tick(float milliseconds)
        {
            if (Desk.Now.ToUnixTimeMilliseconds() < _next) return;
            _next = long.MaxValue;
            Desk.Load(this);
        }

        public override void Tapped(string id)
        {
            if (id == "Purchases") Desk.Go(MoneyPlaces.Purchases);
            if (!(_now is { } now)) return;
            if (id == "Change") Desk.Open(new ChooseLimitPopUp(now, Choose));
            else if (id == "Raise/Stop") Send(now.LimitCents);
        }

        /// <summary>A lower one is asked for once more, because it cannot be taken back for days. A higher one can.</summary>
        private void Choose(long? wanted)
        {
            if (!(_now is { } now) || wanted == now.LimitCents && !now.RaiseWaits) return;
            if (wanted == null || now.LimitCents is { } limit && wanted > limit)
            {
                Send(wanted);
                return;
            }
            var words = Desk.Words;
            var text = words.Text(TextIds.LowerAsk, ("limit", Said.Dollars(wanted.Value)));
            if (now.UsedCents >= wanted) text += " " + words.Text(TextIds.LowerFull, ("time", Said.Time(now.NextMonthAtMs)));
            text += " " + (now.RaiseRefused == null ? words.Text(TextIds.LowerLater, ("days", Said.Days(Desk, now.RaiseWaitMs))) : words.Text(TextIds.LowerOnly));
            if (now.RaiseWaits) text += " " + words.Text(TextIds.LowerStops);
            Desk.Open(new AskPopUp(words.Text(TextIds.LowerTitle), text, words.Text(TextIds.LowerYes), () => Send(wanted)));
        }

        private void Send(long? wanted) => _ = Desk.ChangeAsync(new SetSpendingLimitRequest { RequestId = Guid.NewGuid(), LimitCents = wanted }, (s, r) => s.Service<IPrivacyService>().SetSpendingLimit(r), privacy =>
        {
            Take(privacy.Spending);
            Desk.ToTop(this);
            if (privacy.Spending.RaiseWaits && Stands)
                Desk.Open(new AskPopUp(Desk.Words.Text(TextIds.Raise), Desk.Words.Text(privacy.Spending.RaiseToCents == null ? TextIds.RaiseToNone : TextIds.RaiseTo,
                    ("limit", Said.Limit(Desk, privacy.Spending.RaiseToCents)), ("time", Said.Time(privacy.Spending.RaiseAtMs)), ("now", Said.Limit(Desk, privacy.Spending.LimitCents)))));
        }, Refused);

        private bool Refused(RpcException refusal)
        {
            if (PrivacyRefused.Of(refusal) is { } it) Take(it.Now.Spending);
            return false;
        }

        private void Take(SpendingInfo now)
        {
            _now = now;
            var time = Desk.Now.ToUnixTimeMilliseconds();
            // A second later, and never sooner than in some seconds: the clock of the phone may be a little ahead.
            _next = Math.Max(time + 5000, Math.Min(now.NextMonthAtMs, now.RaiseWaits ? now.RaiseAtMs : long.MaxValue) + 1000);
            Show();
        }
    }
}
