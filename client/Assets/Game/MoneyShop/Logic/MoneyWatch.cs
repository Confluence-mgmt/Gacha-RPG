using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.MoneyPages;
using Game.Net;
using Game.Purchases;
using Game.SummonScreens;
using Grpc.Core;

namespace Game.MoneyShop
{
    /// <summary>
    /// What came for money finds the player wherever he is in the menus: news of a purchase, summons that were rolled for a payment, the crystals of
    /// the card. One for each player from the start of the app on. It asks quietly and again later, and opens something only when nothing is in front.
    /// </summary>
    public sealed class MoneyWatch
    {
        /// <summary>After a question without an answer.</summary>
        public const float Later = 30_000;

        private readonly Queue<DirectPullResult> _rolled = new Queue<DirectPullResult>();
        private readonly HashSet<Guid> _shown = new HashSet<Guid>();
        private readonly List<SayDirectPullSeenRequest> _seen = new List<SayDirectPullSeenRequest>();
        private readonly HashSet<PurchaseNews> _arrived = new HashSet<PurchaseNews>();
        private PurchaseFlow? _flow;
        private MenuDesk? _desk;
        private TakeCardDaysRequest? _days;
        private (long Crystals, int Days)? _came;
        private long _day = -1;
        private float _wait;
        private bool _askShop = true, _askRolled = true, _works, _isNew;

        /// <summary>With every picture in which the menus are there.</summary>
        public void Tick(float milliseconds, MenuDesk desk)
        {
            if (!desk.Player.Loaded || desk.Server.IsSignedOut) return;
            _desk = desk;
            Listen(MoneyBook.Flow);
            // A new day of the game brings the next crystals of a card, and a start of the app those of all days since.
            if (_day != desk.Player.Daily.DayEndsAtMs) (_day, _days) = (desk.Player.Daily.DayEndsAtMs, new TakeCardDaysRequest { RequestId = Guid.NewGuid() });
            _wait -= milliseconds;
            if (_wait <= 0 && !_works && (_askShop && After(desk) || _askRolled || _days != null || _seen.Count > 0)) _ = WorkAsync(desk);
            if (_isNew)
            {
                _isNew = false;
                desk.Redraw();
            }
            if (desk.PopUp == null && !desk.Busy && desk.Page is { } page && desk.Stands(page)) ShowNext(desk);
        }

        /// <summary>The player is another one, or a test is over.</summary>
        public void Drop() => Listen(null);

        private static bool After(MenuDesk desk) => desk.Player.Progress.Session.Step == SessionStep.Finished && MoneyBook.Flow != null;

        private void Listen(PurchaseFlow? flow)
        {
            if (flow == _flow) return;
            if (_flow != null) _flow.Changed -= New;
            _flow = flow;
            if (_flow == null) return;
            _flow.Changed += New;
            New();
        }

        /// <summary>
        /// What came of it is asked for as soon as the news are there, and not when they are shown here: an open window or "Deliver again" may read them first.
        /// </summary>
        private void New()
        {
            _isNew = true;
            if (_flow == null || _desk == null) return;
            foreach (var news in _flow.News)
            {
                if (news.End != PurchaseEnd.Arrived || !_arrived.Add(news)) continue;
                _askShop = true;
                if (IsRolled(_desk, news)) _askRolled = true;
                // A new one also when one is on its way: that may have left before this card was booked.
                if (IsCard(_desk, news)) _days = new TakeCardDaysRequest { RequestId = Guid.NewGuid() };
                _wait = 0;
            }
        }

        private void ShowNext(MenuDesk desk)
        {
            if (_rolled.Count > 0)
            {
                var one = _rolled.Dequeue();
                var cards = RevealCard.Of(one.Result, desk.Player);
                if (cards.Length > 0) desk.Open(new RevealPopUp(cards, null, () => Seen(desk, one), null));
                else Seen(desk, one);
                return;
            }
            // Its own page tells what it found. And whoever taps on Buy is told by that window first.
            if (_flow != null && !MoneyBook.Now.IsBuying && !(desk.Page is MyPurchasesPage))
                foreach (var news in _flow.News.ToArray())
                {
                    if (IsRolled(desk, news))
                        continue; // the portal tells it, as soon as it is known what came, and the news is read then
                    desk.Open(new NewsPopUp(_flow, news));
                    return;
                }
            if (!(_came is { } came)) return;
            _came = null;
            var words = desk.Words;
            var count = Written.Number(came.Crystals);
            var text = came.Days > 1 ? words.Text(TextIds.CardCameDays, ("count", count), ("days", came.Days)) : words.Text(TextIds.CardCame, ("count", count));
            if (desk.Player.CrystalsOwed > 0) text += "\n" + words.Text(TextIds.CardOwes, ("owed", Written.Number(desk.Player.CrystalsOwed)));
            desk.Open(new MessagePopUp(words.Text(MoneyPages.TextIds.PackCard), text, words.Text(Menu.TextIds.Close)));
        }

        /// <summary>A summon that was bought and rolled: what came says the portal. With crystals it is the price of one that could not be rolled any more.</summary>
        private static bool IsRolled(MenuDesk desk, PurchaseNews news) => news.End == PurchaseEnd.Arrived && news.Crystals == 0 && KindOf(desk, news) == OfferKind.DirectPull;

        private static bool IsCard(MenuDesk desk, PurchaseNews news) => KindOf(desk, news) == OfferKind.MonthlyCard;

        private static OfferKind? KindOf(MenuDesk desk, PurchaseNews news) => desk.Config.Tables.MoneyOfferTable.TryFindById(news.Offer, out var offer) ? offer.Kind : (OfferKind?)null;

        private void Seen(MenuDesk desk, DirectPullResult one)
        {
            _seen.Add(new SayDirectPullSeenRequest { RequestId = Guid.NewGuid(), PurchaseId = one.PurchaseId });
            _wait = 0;
            desk.Refresh(); // the units, the count of the banner
        }

        /// <summary>Each by itself: one that is switched off holds up no other.</summary>
        private async Task WorkAsync(MenuDesk desk)
        {
            _works = true;
            try
            {
                foreach (var seen in _seen.ToArray()) await QuietlyAsync(desk, () => SaySeenAsync(desk, seen));
                if (_askRolled) await QuietlyAsync(desk, () => AskRolledAsync(desk));
                if (_days is { } days) await QuietlyAsync(desk, () => TakeDaysAsync(desk, days));
                if (_askShop && After(desk))
                {
                    _askShop = false; // whoever opens the shop or a banner asks again anyway
                    await QuietlyAsync(desk, () => MoneyBook.Now.LoadAsync(desk));
                    _isNew = true;
                }
            }
            finally { _works = false; }
        }

        private async Task SaySeenAsync(MenuDesk desk, SayDirectPullSeenRequest seen)
        {
            try { await desk.Server.Service<IDirectPullService>().SayDirectPullSeen(seen); }
            catch (RpcException e) when (ServerFaults.CodeOf(e) == ErrorCodes.NotFound || ServerFaults.CodeOf(e) == ErrorCodes.RequestIdReused) { } // no more to say
            _seen.Remove(seen);
        }

        private async Task AskRolledAsync(MenuDesk desk)
        {
            var told = _flow?.News.Where(n => IsRolled(desk, n)).ToArray() ?? Array.Empty<PurchaseNews>();
            _askRolled = false; // before the question: what arrives meanwhile asks once more
            DirectPullResult[] waiting;
            try { waiting = (await desk.Server.Service<IDirectPullService>().GetDirectPulls()).Waiting; }
            catch
            {
                _askRolled = true;
                throw;
            }
            foreach (var one in waiting)
                if (_shown.Add(one.PurchaseId)) _rolled.Enqueue(one);
            foreach (var news in told) _flow?.Read(news);
        }

        private async Task TakeDaysAsync(MenuDesk desk, TakeCardDaysRequest days)
        {
            var reply = await desk.Server.Service<IPacksService>().TakeCardDays(days);
            if (_days == days) _days = null;
            MoneyBook.Now.Know(desk);
            MoneyBook.Now.Packs = reply.Now;
            if (reply.Balances != null) desk.Player.Take(reply.Balances);
            if (reply.Crystals > 0) _came = ((_came?.Crystals ?? 0) + reply.Crystals, (_came?.Days ?? 0) + reply.Days);
        }

        /// <summary>The player asked for none of it, so he hears of no fault. It is tried again later.</summary>
        private async Task QuietlyAsync(MenuDesk desk, Func<Task> work)
        {
            try { await work(); }
            catch (RpcException) { _wait = Later; }
            catch (Exception e)
            {
                _wait = Later;
                if (desk.Page is { } page && desk.Stands(page)) desk.Trouble(e);
            }
        }
    }
}
