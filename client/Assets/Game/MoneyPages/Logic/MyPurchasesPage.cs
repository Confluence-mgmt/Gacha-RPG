using System;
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
    /// Everything that was bought and how it stands, page by page, and "Deliver again": it asks the store for what is unfinished and says what it
    /// found. That is also the way to restore purchases that Apple wants to see.
    /// </summary>
    public sealed class MyPurchasesPage : MenuPage
    {
        private const float Top = 563 + 500;

        private readonly LongList _list = new LongList("Purchase", 1, new Box(60, Top, 960, 150), 960, 166);
        private List<MyPurchaseInfo> _mine = new List<MyPurchaseInfo>();
        private MyPurchasesPlace? _more;
        private PurchaseNews? _last;
        private long _next = long.MaxValue;
        private bool _loaded, _looking, _asking;
        private int _question;

        public override string? Title => Desk.Words.Text(TextIds.Purchases);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Said.AboveBack();
            yield return Make.Part("About", "panel", "list", 60, 563, 960, 480, e => e.Text = words.Text(TextIds.Missing));
            yield return Make.Text("About/Words", "list", 92, 563 + 112, 896, 200, words.Text(TextIds.MissingAbout), "body", "left", true);
            yield return Make.Part("Again", "main-button", "list", 188, 563 + 326, 704, 130, e =>
            {
                e.Text = words.Text(_looking ? TextIds.Looking : TextIds.Again);
                if (_looking) e.Tint = "off";
            });
            if (!_loaded)
            {
                for (var i = 0; i < 4; i++) yield return Make.Part("Coming " + i, "list-row", "list", 60, Top + 166 * i, 960, 150, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            foreach (var e in _list.Parts(_mine.Count, Row, Pushed)) yield return e;
            var y = _list.Bottom(_mine.Count);
            if (_mine.Count == 0)
            {
                yield return Make.Part("None", "panel", "list", 60, y, 960, 110, e => e.Text2 = words.Text(TextIds.NothingBought));
                y += 120;
            }
            if (_more != null)
            {
                yield return Make.Part("More", "second-button", "list", 188, y + 10, 704, 130, e =>
                {
                    e.Text = words.Text(TextIds.More);
                    if (_asking) e.Tint = "off";
                });
                y += 160;
            }
            yield return Make.Part("ToLimit", "second-button", "list", 188, y + 10, 704, 130, e => e.Text = words.Text(TextIds.Limit));
        }

        private Element Row(int index)
        {
            var one = _mine[index];
            return Make.Part("", "list-row", "list", 0, 0, 960, 150, e =>
            {
                e.Means = one.AtMs + " " + one.Offer;
                e.Icon = one.State == MyPurchaseState.Begun || one.State == MyPurchaseState.Waiting ? "clock" : one.State == MyPurchaseState.Given && one.Refund != MyRefund.All ? "check" : one.State == MyPurchaseState.Held || one.State == MyPurchaseState.Forgotten ? "info" : "close";
                e.Text = Said.Pack(Desk, one.Offer, one.Pieces);
                e.Text2 = Said.Time(one.AtMs) + "  " + Desk.Words.Text(OnePurchasePage.Short(one));
                // What came, as long as it is still there.
                if (one.State == MyPurchaseState.Given && one.Refund == MyRefund.None && one.Crystals > 0) e.Text3 = "+" + Written.Number(one.Crystals);
            });
        }

        /// <summary>From the newest on, and as many as stood there: whoever comes back from one of them finds the place again, and every row says how it is now.</summary>
        public override Task LoadAsync()
        {
            _last = MoneyPlaces.Flow()?.News.LastOrDefault();
            return AskAsync(new List<MyPurchaseInfo>(), null, _mine.Count);
        }

        /// <param name="rows">Those before this place.</param>
        /// <param name="least">So many there have to be in the end, if there are.</param>
        private async Task AskAsync(List<MyPurchaseInfo> rows, MyPurchasesPlace? place, int least)
        {
            var question = ++_question;
            long now;
            do
            {
                var page = await Desk.Server.Service<IPurchasesService>().GetMyPurchases(new GetMyPurchasesRequest { After = place });
                if (question != _question) return; // a newer one is on its way, and this would put old rows between the new ones
                rows.AddRange(page.Purchases);
                (place, now) = (page.More, page.NowMs);
            }
            while (place != null && rows.Count < least);
            (_mine, _more, _loaded) = (rows, place, true);
            // Something that waits ends by itself.
            var ends = _mine.Where(p => p.UntilMs > now).Select(p => p.UntilMs!.Value).DefaultIfEmpty(long.MaxValue - 1000).Min();
            _next = Math.Max(now + 5000, ends + 1000);
            Show();
        }

        public override void Tick(float milliseconds)
        {
            foreach (var e in _list.Walked(Pushed)) Change(e);
            // A purchase arrived by itself, or it is known now how one ended.
            var last = MoneyPlaces.Flow()?.News.LastOrDefault();
            var isNew = last != null && last != _last && !_looking;
            if (!isNew && Desk.Now.ToUnixTimeMilliseconds() < _next) return;
            (_last, _next) = (last, long.MaxValue);
            Desk.Load(this);
        }

        public override void Tapped(string id)
        {
            if (id == "ToLimit") Desk.Go(MoneyPlaces.Limit);
            else if (id == "Again") _ = LookAsync();
            else if (id == "More") _ = MoreAsync();
            else if (_list.IndexOf(id) is { } index) Desk.Go(new OnePurchasePage(_mine[index]));
        }

        private async Task MoreAsync()
        {
            if (_asking || _more == null) return;
            _asking = true;
            Show();
            try
            {
                await AskAsync(_mine.ToList(), _more, 0);
                _asking = false;
                Show();
            }
            catch (Exception e)
            {
                _asking = false;
                if (!Stands) return;
                Show();
                if (e is Grpc.Core.RpcException) Desk.Open(new AskPopUp(Desk.Words.Text(Menu.TextIds.OfflineTitle), Desk.Words.Text(TextIds.MoreFailed)));
                else Desk.Trouble(e);
            }
        }

        private async Task LookAsync()
        {
            if (_looking) return;
            _looking = true;
            Show();
            StoreLook look;
            try { look = MoneyPlaces.Flow() is { } flow ? await flow.DeliverAgainAsync() : new StoreLook(StoreAnswer.NoStore); }
            catch (Exception e)
            {
                _looking = false;
                if (!Stands) return;
                Show();
                Desk.Trouble(e);
                return;
            }
            _looking = false;
            if (!Stands) return; // it stays news until somebody reads it
            Show();
            if (Desk.Open(new AskPopUp(Desk.Words.Text(TextIds.Again), Says(look))))
                foreach (var (news, _) in look.Found) MoneyPlaces.Flow()?.Read(news);
            Desk.Refresh(); // the crystals and the list
        }

        /// <summary>Those of which the same is to say stand together. Of many different ones the first three.</summary>
        private string Says(StoreLook look)
        {
            var words = Desk.Words;
            if (look.Answer != StoreAnswer.Looked) return words.Text(look.Answer == StoreAnswer.NoStore ? TextIds.FoundNoStore : TextIds.FoundSilent);
            if (look.Found.Count == 0) return words.Text(TextIds.FoundNothing);
            var each = look.Found.Select(n => (Pack: Said.Pack(Desk, n.Offer), Text: n.News.Text(words)))
                .GroupBy(n => n.Text, StringComparer.Ordinal).ToArray();
            var lines = each.Take(3).Select(n => string.Join(", ", n.GroupBy(o => o.Pack).Take(3).Select(p => p.Count() == 1 ? p.Key : words.Text(TextIds.Pieces, ("count", p.Count()), ("pack", p.Key)))
                .Concat(n.Select(o => o.Pack).Distinct().Skip(3).Take(1).Select(_ => "..."))) + "\n" + n.Key).ToList();
            var rest = each.Skip(3).Sum(n => n.Count());
            if (rest > 0) lines.Add(words.Text(TextIds.FoundMore, ("count", rest)));
            return words.Text(TextIds.Found, ("count", look.Found.Count)) + Said.Gap + string.Join(Said.Gap, lines);
        }
    }
}
