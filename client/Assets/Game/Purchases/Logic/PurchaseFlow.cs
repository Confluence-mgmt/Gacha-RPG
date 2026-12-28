using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Net;
using Grpc.Core;

namespace Game.Purchases
{
    /// <summary>
    /// The app's side of a purchase, one for the whole run of the app. The order is that of both stores: listen first, deliver what is unfinished,
    /// finish at the store last. It decides nothing of value: our server says who may buy, and books. How it all fits: README.md.
    /// Use it from one thread only, in Unity the main thread.
    /// </summary>
    public sealed class PurchaseFlow
    {
        /// <summary>A store that says nothing for so long does not hold up the rest. Not for its window: that is open as long as the player likes.</summary>
        public static readonly TimeSpan StoreSilence = TimeSpan.FromSeconds(10);

        /// <summary>Between two tries while something is paid and not confirmed, growing.</summary>
        public static readonly TimeSpan FirstPause = TimeSpan.FromSeconds(15), LongestPause = TimeSpan.FromMinutes(5);

        /// <summary>So long a window may be open. Then the shop is free again, and whatever the store says later still counts.</summary>
        public static readonly TimeSpan WindowSilence = TimeSpan.FromMinutes(10);

        private readonly GameConnection _server;
        private readonly IPhoneStore? _store;
        private readonly Func<Task<GameConfig>> _config;
        private readonly WaitNotes _notes;
        private readonly Action<string> _report;
        private readonly Func<TimeSpan> _clock;
        private readonly Func<TimeSpan, Task> _pause;

        private readonly List<PurchaseNews> _news = new List<PurchaseNews>();
        /// <summary>By the key of the store: what our server has to hear, or what the store has to hear after that.</summary>
        private readonly Dictionary<string, Item> _open = new Dictionary<string, Item>();
        /// <summary>By the key: the product of what is paid and cannot be given. The store tells of it again at the next look.</summary>
        private readonly Dictionary<string, string> _held = new Dictionary<string, string>();
        /// <summary>By the key: what was said last, so that a store that tells it again brings no second news.</summary>
        private readonly Dictionary<string, PurchaseNews> _said = new Dictionary<string, PurchaseNews>();
        private readonly HashSet<string> _finished = new HashSet<string>();
        /// <summary>Our ids of which our server has seen the purchase.</summary>
        private readonly HashSet<Guid> _settled = new HashSet<Guid>();

        private Guid _player;
        private bool _isIn, _buying, _working, _again, _lookDue, _askDue, _countrySaid;
        private int _questions;
        private Window? _window;
        /// <summary>A start of which nobody knows whether our server has it: no answer came. It holds a part of the limit if it has.</summary>
        private (Guid Player, StartPurchaseRequest Request)? _unanswered;
        private TimeSpan _pauseNow = FirstPause;
        private TimeSpan? _nextTry;

        /// <param name="store">Null: this phone has none, and every start says so.</param>
        /// <param name="report">For the log. It never gets a token, a signature or a country.</param>
        /// <param name="clock">How long the app runs.</param>
        public PurchaseFlow(GameConnection server, IPhoneStore? store, Func<Task<GameConfig>> config, WaitNotes notes, Action<string> report, Func<TimeSpan> clock, Func<TimeSpan, Task>? pause = null)
        {
            (_server, _store, _config, _notes, _report, _clock, _pause) = (server, store, config, notes, report, clock, pause ?? Task.Delay);
            if (_store != null) _store.Came += Came;
        }

        /// <summary>Something a screen shows is new.</summary>
        public event Action? Changed;

        /// <summary>
        /// What the player has not read yet, the oldest first: also what came long after the window, or while the app was closed. A newer word about a purchase takes the
        /// place of the older one. Show it wherever the player is, and call Read.
        /// </summary>
        public IReadOnlyList<PurchaseNews> News => _news;

        /// <summary>From the tap until the window of the store has closed and our server has answered. No other start goes through.</summary>
        public bool IsBusy => _buying;

        /// <summary>As the server last said it. Null: not asked yet, see RefreshAsync.</summary>
        public PurchasesInfo? Offers { get; private set; }

        public void Read(PurchaseNews news)
        {
            if (!_news.Remove(news)) return;
            // The store tells of what is not finished at every start.
            if (_said.ContainsKey(news.About) && news.End != PurchaseEnd.NotConfirmed && news.End != PurchaseEnd.Waits) _notes.Told(_player, news.About, news.End);
            Redraw();
        }

        /// <summary>Does this pack wait for cash or for a parent? until: null when nobody knows the time.</summary>
        public bool IsWaiting(string offer, out long? until)
        {
            var note = _notes.Find(_player, offer);
            until = note is { Step: not WaitStep.Unsaid } ? note.UntilMs : (long?)null;
            if (until <= _server.ServerNowMs())
            {
                until = null;
                return false;
            }
            return note != null || Offers?.Offers.FirstOrDefault(o => o.Id == offer) is { Waits: true };
        }

        /// <summary>In every frame, in every scene.</summary>
        /// <param name="player">Who is signed in. Null: nobody at this moment.</param>
        public void Tick(Guid? player)
        {
            if (player != (_isIn ? _player : (Guid?)null)) SignedIn(player);
            if (_isIn && _nextTry is { } next && _clock() >= next) _ = WorkAsync();
        }

        /// <summary>The app came back to the front, or the player asks for it: is there anything unfinished at the store?</summary>
        public void LookAgain()
        {
            (_lookDue, _askDue, _again) = (true, true, true);
            _countrySaid = false; // the account at the store can be another one by now
            _ = WorkAsync();
        }

        /// <summary>The account is deleted and its files go now. What is still on its way for it writes nothing any more. What is paid and unfinished stays known.</summary>
        public void ForgetAccount()
        {
            (_isIn, _player, Offers) = (false, Guid.Empty, null);
            _news.Clear();
            _said.Clear();
            _held.Clear();
            _notes.Forget();
            Redraw();
        }

        /// <summary>For the shop, before it shows anything. False: no answer, and Offers is as old as before.</summary>
        public async Task<bool> RefreshAsync()
        {
            try
            {
                if (!_countrySaid) await SayCountryAsync();
                await AskOffersAsync();
                return true;
            }
            catch (Exception e)
            {
                Report("the offers", e);
                return false;
            }
        }

        /// <summary>The prices of the store by the ids of money.json, as the store writes them. One that it does not say is missing, and nobody may put another one in its place.</summary>
        public async Task<IReadOnlyDictionary<string, StorePrice>> PricesAsync()
        {
            var prices = new Dictionary<string, StorePrice>();
            if (_store == null) return prices;
            try
            {
                var config = await _config();
                var products = config.Tables.MoneyOfferTable.All.Where(o => o.Closed == null).ToDictionary(o => o.Id, o => ProductOf(config, o.Id)!);
                var said = await SoonAsync(_store.PricesAsync(products.Values));
                foreach (var offer in products)
                    if (said.TryGetValue(offer.Value, out var price) && !string.IsNullOrWhiteSpace(price.Text)) prices[offer.Key] = price;
            }
            catch (Exception e) { Report("the prices", e); }
            return prices;
        }

        /// <summary>
        /// The player asks for everything that the store has unfinished, also as the way to restore that Apple asks for. It ends when our server has said
        /// something about each, or cannot be reached. With it comes what arrived by itself and was not read yet.
        /// </summary>
        public async Task<StoreLook> DeliverAgainAsync()
        {
            if (_store == null) return new StoreLook(StoreAnswer.NoStore);
            var player = _player;
            _countrySaid = false; // the account at the store can be another one by now
            var offers = new Dictionary<string, string>(); // by the product of this store
            try
            {
                var config = await _config();
                foreach (var one in config.Tables.MoneyOfferTable.All) offers[ProductOf(config, one.Id)!] = one.Id;
            }
            catch (Exception e) { Report("the names", e); }
            var unfinished = await UnfinishedAsync();
            if (unfinished == null || !_isIn || player != _player)
            {
                _lookDue = true;
                TryLater();
                return new StoreLook(StoreAnswer.Silent);
            }
            var heard = await Task.WhenAll(unfinished.Select(one => HeardAsync(one, null)).ToArray());
            if (player != _player) return new StoreLook(StoreAnswer.Silent); // that was told to somebody else
            var found = heard.Select((news, i) => (news, news.Offer.Length > 0 ? news.Offer : offers.TryGetValue(unfinished[i].Product, out var offer) ? offer : "")).ToList();
            found.AddRange(_news.Where(n => n.IsOfAPurchase && !heard.Contains(n)).Select(n => (n, n.Offer)));
            return new StoreLook(StoreAnswer.Looked, found);
        }

        /// <summary>The tap on "buy". It always ends in one thing to tell, which is in News as well, but for Busy.</summary>
        /// <param name="seen">Only for a pull that is bought directly: the banner as its page showed it. The server refuses when it is another one by now.</param>
        public async Task<PurchaseNews> BuyAsync(string offer, BannerInfo? seen = null)
        {
            if (_buying) return new PurchaseNews(PurchaseEnd.Busy, offer);
            _buying = true; // before anything can wait: the second of two quick taps finds it
            Redraw();
            try { return await BuyInTurnAsync(offer, seen); }
            finally
            {
                (_buying, _window) = (false, null);
                Redraw();
            }
        }

        private async Task<PurchaseNews> BuyInTurnAsync(string offer, BannerInfo? seen)
        {
            var player = _player;
            PurchaseNews Say(PurchaseNews news) => player == _player ? Tell("tap", news) : news; // nobody else is told: it was not his tap
            if (_store == null) return Say(new PurchaseNews(PurchaseEnd.NoStore, offer));
            PurchaseStarted started;
            string product;
            try
            {
                if (ProductOf(await _config(), offer) is not { } known) return Say(new PurchaseNews(PurchaseEnd.Refused, offer) { Code = PurchasesErrorCodes.NotForSale });
                product = known;
                if (_open.Values.Any(i => i.Purchase.Product == product) || _held.ContainsValue(product)) return Say(new PurchaseNews(PurchaseEnd.Unsettled, offer));
                if (_notes.Find(player, offer) is { Step: WaitStep.Unsaid } unsaid) await SayWaitsAsync(unsaid);
                // What the server holds itself it refuses itself, and knows better whether that is over.
                if (_notes.Find(player, offer) is { Step: WaitStep.OnlyHere } waits && waits.UntilMs > _server.ServerNowMs()) return Say(WaitsNews(offer));
                await SayCountryAsync();
                started = await StartAsync(player, new StartPurchaseRequest
                {
                    RequestId = Guid.NewGuid(),
                    Store = _store.Name,
                    Offer = offer,
                    Banner = seen?.Id ?? "",
                    BannerVersion = seen?.Version ?? "",
                    SeenPulls = seen?.Counters.Pulls ?? 0,
                });
            }
            catch (RpcException e) { return Say(RefusedNews(e, offer)); }
            catch (Exception e)
            {
                Report("a start", e);
                return Say(new PurchaseNews(PurchaseEnd.NoAnswer, offer));
            }
            // Somebody else is signed in by now.
            if (player != _player) return Say(new PurchaseNews(PurchaseEnd.NoAnswer, offer));
            _notes.Remove(n => n.Player == player && n.Offer == offer); // the server lets a new one begin, so no older one waits
            return await InTheStoreAsync(player, offer, product, started.PurchaseId);
        }

        /// <summary>
        /// Each start counts for the monthly limit until it is cancelled or over. So the next try after one without an answer is the same request, and
        /// gets that very start, or the player would be told that a limit is full of which nothing was spent. Not when that start is nearly over: its
        /// window would be open longer than it counts.
        /// </summary>
        private async Task<PurchaseStarted> StartAsync(Guid player, StartPurchaseRequest request)
        {
            if (_unanswered is { } before && before.Player == player && (before.Request.Offer, before.Request.Banner, before.Request.BannerVersion, before.Request.SeenPulls) == (request.Offer, request.Banner, request.BannerVersion, request.SeenPulls))
            {
                var there = await SendAsync(before.Request);
                if (there.HeldUntilMs - _server.ServerNowMs() > WindowSilence.TotalMilliseconds) return there;
            }
            return await SendAsync(request);

            async Task<PurchaseStarted> SendAsync(StartPurchaseRequest one)
            {
                _unanswered = (player, one);
                try
                {
                    var answer = await Service.StartPurchase(one);
                    _unanswered = null;
                    return answer;
                }
                catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.Refused)
                {
                    _unanswered = null; // it said no, so it has none
                    throw;
                }
            }
        }

        private async Task<PurchaseNews> InTheStoreAsync(Guid player, string offer, string product, Guid id)
        {
            var window = _window = new Window(id);
            var closed = CloseAsync(_store!, product, id);
            // The purchase itself can come before the word that the window is closed, and that word may never come.
            var first = await Task.WhenAny(closed, window.Came.Task, _pause(WindowSilence));
            if (_window == window) _window = null;
            if (first is Task<WindowResult> known) return await EndedAsync(player, offer, id, await known);
            _ = LateAsync(player, offer, id, closed);
            return await EndedAsync(player, offer, id, new WindowResult(WindowEnd.Unknown));
        }

        /// <summary>The shop is free again since long, and now the window says how it ended.</summary>
        private async Task LateAsync(Guid player, string offer, Guid id, Task<WindowResult> closed)
        {
            var result = await closed;
            // The purchase itself knows better.
            if (result.Purchase == null && (result.End == WindowEnd.Unknown || _settled.Contains(id) || _open.Values.Any(i => i.Purchase.PurchaseId == id))) return;
            try { await EndedAsync(player, offer, id, result); }
            catch (Exception e) { Report("a late word of the store", e); }
        }

        private async Task<PurchaseNews> EndedAsync(Guid player, string offer, Guid id, WindowResult result)
        {
            // Nobody else is told how it went for the one who tapped.
            PurchaseNews Say(PurchaseNews news) => player == _player ? Tell(About(id), news) : news;
            if (result.Purchase is { } purchase && (result.End == WindowEnd.Paid || result.End == WindowEnd.Waits)) return await HeardAsync(purchase, player == _player ? offer : null);
            switch (result.End)
            {
                // Another one is signed in by now: the store tells of it when it is paid, and our server knows whose it is.
                case WindowEnd.Waits when _store!.Name == PurchaseStore.Apple && player == _player:
                    var note = new WaitNote(player, offer, id, _server.ServerNowMs());
                    _notes.Add(note); // before anything else: from here on the app may end
                    try
                    {
                        note.UntilMs += await WaitingMsAsync();
                        _notes.Save();
                        await SayWaitsAsync(note);
                    }
                    catch (Exception e)
                    {
                        Report("a purchase that waits", e);
                        TryLater();
                    }
                    return Say(WaitsNews(offer));
                case WindowEnd.Cancelled:
                case WindowEnd.Declined:
                case WindowEnd.NoStore:
                    _ = CancelAsync(id);
                    return Say(new PurchaseNews(result.End == WindowEnd.Cancelled ? PurchaseEnd.Cancelled : result.End == WindowEnd.Declined ? PurchaseEnd.Declined : PurchaseEnd.NoStore, offer));
            }
            // Perhaps the store knows it now. The start is not cancelled: it may have been paid.
            var unfinished = await UnfinishedAsync();
            foreach (var one in unfinished ?? Array.Empty<StorePurchase>()) Add(one);
            if (unfinished?.FirstOrDefault(p => p.PurchaseId == id) is { } mine) return await HeardAsync(mine, player == _player ? offer : null);
            if (unfinished?.Count > 0) _ = WorkAsync();
            _lookDue = true;
            TryLater();
            return Say(new PurchaseNews(result.End == WindowEnd.Waits ? PurchaseEnd.Waits : PurchaseEnd.Unknown, offer));
        }

        /// <summary>Until our server has said something about it, or cannot be reached.</summary>
        private Task<PurchaseNews> HeardAsync(StorePurchase purchase, string? offer)
        {
            if (_finished.Contains(purchase.Key) && _said.TryGetValue(purchase.Key, out var said)) return Task.FromResult(said);
            _finished.Remove(purchase.Key);
            Add(purchase, offer);
            var heard = _open[purchase.Key].Heard ??= new TaskCompletionSource<PurchaseNews>();
            _ = WorkAsync();
            return heard.Task;
        }

        private async Task<WindowResult> CloseAsync(IPhoneStore store, string product, Guid id)
        {
            try { return await store.BuyAsync(product, id); }
            catch (Exception e)
            {
                Report("the window of the store", e);
                return new WindowResult(WindowEnd.Unknown);
            }
        }

        private void Came(StorePurchase purchase)
        {
            var window = purchase.PurchaseId != null && _window?.Id == purchase.PurchaseId ? _window : null;
            if (window != null && window.Came.TrySetResult(ResultOf(purchase))) return;
            Add(purchase);
            _ = WorkAsync();
        }

        private static WindowResult ResultOf(StorePurchase purchase) => new WindowResult(purchase.Waits ? WindowEnd.Waits : WindowEnd.Paid, purchase);

        /// <summary>What the store says now takes the place of what it said before: one that waited may be paid.</summary>
        private void Add(StorePurchase purchase, string? offer = null)
        {
            if (_finished.Contains(purchase.Key)) return;
            _open.TryGetValue(purchase.Key, out var before);
            _open[purchase.Key] = new Item(purchase, offer ?? before?.Offer) { Heard = before?.Heard };
            _again = true;
        }

        private void SignedIn(Guid? player)
        {
            _isIn = player != null;
            if (player is not { } now) return;
            if (now != _player)
            {
                // Nothing of the one before is told to this one. What is unfinished stays: the server knows whose it is.
                _player = now;
                Offers = null;
                _news.Clear();
                _said.Clear();
                _held.Clear();
                _notes.Load();
                foreach (var item in _open.Values) item.Offer = null;
                Redraw();
            }
            _pauseNow = FirstPause;
            LookAgain();
        }

        /// <summary>Everything that is due, one after the other. Never two of them: a second call only makes the first one look once more.</summary>
        private async Task WorkAsync()
        {
            if (_working || !_isIn) return;
            _working = true;
            try
            {
                do
                {
                    _again = false;
                    await LookAsync();
                    await DeliverAllAsync();
                    await SayAllWaitsAsync();
                    await AskIfDueAsync();
                }
                while (_again && _isIn);
            }
            catch (Exception e) { Report("the work", e); }
            finally { _working = false; }
            if (_open.Count == 0 && !_lookDue && !_askDue && _notes.Of(_player).All(n => n.Step != WaitStep.Unsaid)) (_pauseNow, _nextTry) = (FirstPause, null);
            else TryLater();
        }

        private void TryLater()
        {
            _nextTry = _clock() + _pauseNow;
            _pauseNow = TimeSpan.FromTicks(Math.Min(LongestPause.Ticks, _pauseNow.Ticks * 2));
        }

        private async Task LookAsync()
        {
            if (!_lookDue) return;
            _lookDue = false;
            if (_store == null) return;
            if (await UnfinishedAsync() is { } unfinished)
            {
                _held.Clear(); // whatever is still held is among them
                _notes.KeepTold(_player, unfinished.Select(p => p.Key));
                foreach (var one in unfinished) Add(one);
                // The window says nothing, and its purchase is here.
                if (_window is { } window && unfinished.FirstOrDefault(p => p.PurchaseId == window.Id) is { } bought) window.Came.TrySetResult(ResultOf(bought));
            }
            else _lookDue = true;
        }

        /// <summary>Null: the store does not say.</summary>
        private async Task<IReadOnlyList<StorePurchase>?> UnfinishedAsync()
        {
            try { return await SoonAsync(_store!.UnfinishedAsync()); }
            catch (Exception e)
            {
                Report("the unfinished purchases", e);
                return null;
            }
        }

        private async Task DeliverAllAsync()
        {
            var tried = new HashSet<Item>();
            while (_isIn && _open.Values.FirstOrDefault(i => !tried.Contains(i)) is { } item)
            {
                tried.Add(item);
                await DeliverAsync(item);
            }
        }

        /// <summary>Without an answer it stays open and goes out once more later. It holds up no other.</summary>
        private async Task DeliverAsync(Item item)
        {
            var (purchase, player) = (item.Purchase, _player);
            if (_finished.Contains(purchase.Key) && _said.TryGetValue(purchase.Key, out var last))
            {
                // It arrived while the store told it once more.
                Close(item);
                Hear(item, last);
                return;
            }
            PurchaseReceipt receipt;
            try
            {
                // One without our id is judged by the country of whoever brings it, and can be paid back for that. The others need no country, and wait for none.
                try { if (!_countrySaid) await SayCountryAsync(); }
                catch (RpcException) when (purchase.PurchaseId != null) { }
                if (player != _player) return;
                // A new id each time. The book of the server knows the purchase itself, and an old id would bring yesterday's answer.
                receipt = await Service.DeliverPurchase(new DeliverPurchaseRequest { RequestId = Guid.NewGuid(), Store = _store!.Name, Proof = purchase.Proof });
            }
            catch (RpcException e) when (ServerFaults.CodeOf(e) == PurchasesErrorCodes.NotGood)
            {
                if (player != _player) return;
                Close(item);
                Hear(item, new PurchaseNews(PurchaseEnd.NotGood, item.Offer ?? ""));
                return;
            }
            catch (Exception e)
            {
                Report("a delivery", e);
                // Signed out in the middle, or another one is signed in: it goes out again for him.
                if (player != _player || !_isIn) return;
                // What the server said about it before still holds.
                if (_said.TryGetValue(purchase.Key, out var said) && said.End != PurchaseEnd.Waits) Hear(item, said);
                else Hear(item, purchase.Waits ? WaitsNews(item.Offer ?? "") : new PurchaseNews(PurchaseEnd.NotConfirmed, item.Offer ?? ""), quiet: purchase.Waits && item.Offer == null);
                return;
            }
            if (player != _player) return;

            var offer = receipt.Offer.Length > 0 ? receipt.Offer : item.Offer ?? "";
            if (receipt.Outcome == PurchaseOutcome.Waiting)
            {
                // Only for one that began here is it known since when it waits, and whose it is.
                if (item.Offer != null && purchase.PurchaseId is { } id && _notes.Find(player, item.Offer)?.PurchaseId != id && await KnownWaitingMsAsync() is { } longest)
                    _notes.Add(new WaitNote(player, item.Offer, id, _server.ServerNowMs() + longest) { Step = WaitStep.Held, After = ++_questions });
                Close(item);
                Hear(item, WaitsNews(offer), quiet: item.Offer == null);
                return;
            }
            if (receipt.Outcome == PurchaseOutcome.Held) _held[purchase.Key] = purchase.Product;
            else _held.Remove(purchase.Key);
            if (purchase.PurchaseId is { } start)
            {
                _settled.Add(start);
                _notes.Remove(n => n.PurchaseId == start);
                _news.RemoveAll(n => n.About == About(start));
            }
            Close(item);
            if (receipt.Finish)
            {
                _finished.Add(purchase.Key);
                _ = FinishAsync(item);
            }
            Hear(item, new PurchaseNews(receipt.Outcome switch
            {
                PurchaseOutcome.Given => PurchaseEnd.Arrived,
                PurchaseOutcome.NotPaid => PurchaseEnd.NotPaid,
                PurchaseOutcome.MoneyBack => PurchaseEnd.MoneyBack,
                PurchaseOutcome.OtherAccount => PurchaseEnd.OtherAccount,
                _ => PurchaseEnd.Held, // also one that is newer than this app: it is not finished, and comes again
            }, offer)
            { Crystals = receipt.Crystals, WasDouble = receipt.WasDouble });
            if (Offers != null) _askDue = true; // the doubling is gone, or the pack is free again
        }

        /// <summary>Nobody waits for it: a store that does not answer holds up no other delivery.</summary>
        private async Task FinishAsync(Item item)
        {
            try { await _store!.FinishAsync(item.Purchase); }
            catch (Exception e)
            {
                Report("finishing a purchase", e);
                _finished.Remove(item.Purchase.Key);
                if (!_open.ContainsKey(item.Purchase.Key)) _open[item.Purchase.Key] = item;
                TryLater();
            }
        }

        /// <summary>Unless the store has said something newer about it meanwhile.</summary>
        private void Close(Item item)
        {
            if (_open.TryGetValue(item.Purchase.Key, out var now) && now == item) _open.Remove(item.Purchase.Key);
        }

        private async Task SayAllWaitsAsync()
        {
            foreach (var note in _notes.Of(_player).Where(n => n.Step == WaitStep.Unsaid))
            {
                try { await SayWaitsAsync(note); }
                catch (RpcException) { } // it stays unsaid
            }
        }

        /// <summary>
        /// Apple gives nothing that could be delivered while a parent thinks, so the app says it. After startOpenMinutes the server does nothing and
        /// does not complain: only Waits in its answer shows whether it holds the pack and the limit.
        /// </summary>
        private async Task SayWaitsAsync(WaitNote note)
        {
            var (question, player) = (++_questions, _player);
            PurchasesInfo? now = null;
            try { now = await Service.SayPurchaseWaits(new SayPurchaseWaitsRequest { RequestId = note.SayId, PurchaseId = note.PurchaseId, Store = _store?.Name ?? PurchaseStore.Apple }); }
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.Refused && ServerFaults.CodeOf(e) != ErrorCodes.Internal) { } // it does not know the start: the last word
            if (player != _player || !_notes.Has(note)) return; // it was paid meanwhile
            if (now?.Offers.FirstOrDefault(o => o.Id == note.Offer) is { Waits: true }) (note.Step, note.UntilMs, note.After) = (WaitStep.Held, now.NowMs + await WaitingMsAsync(), ++_questions);
            else note.Step = WaitStep.OnlyHere;
            _notes.Save();
            if (now != null) Take(now, question);
            Redraw();
        }

        private async Task AskIfDueAsync()
        {
            if (!_askDue) return;
            _askDue = false;
            // Whoever never bought and never opened the shop asks nothing.
            if (Offers == null && !_notes.Of(_player).Any()) return;
            try { await AskOffersAsync(); }
            catch (RpcException) { _askDue = true; }
        }

        private async Task AskOffersAsync()
        {
            var (question, player) = (++_questions, _player);
            var now = await Service.GetPurchases(new GetPurchasesRequest { Store = _store?.Name ?? PurchaseStore.None });
            if (player == _player) Take(now, question);
        }

        private void Take(PurchasesInfo now, int question)
        {
            Offers = now;
            foreach (var note in _notes.Of(_player))
            {
                var isOver = note.UntilMs <= now.NowMs && note.Step != WaitStep.Unsaid
                    || note.Step == WaitStep.Held && question > note.After && now.Offers.FirstOrDefault(o => o.Id == note.Offer) is { Waits: false };
                // If it came to us already, or is on its way, that is said and not this.
                if (!isOver) continue;
                _notes.Remove(n => n == note);
                if (_open.Values.All(i => i.Purchase.PurchaseId != note.PurchaseId)) Tell(About(note.PurchaseId), new PurchaseNews(PurchaseEnd.WaitOver, note.Offer));
            }
            Redraw();
        }

        /// <summary>The window closed and nothing was paid: the limit is free at once. If this gets lost the server frees it after its time.</summary>
        private async Task CancelAsync(Guid id)
        {
            var (question, player) = (++_questions, _player);
            try
            {
                var now = await Service.CancelPurchase(new CancelPurchaseRequest { RequestId = Guid.NewGuid(), PurchaseId = id, Store = _store!.Name });
                if (player == _player) Take(now, question);
            }
            catch (Exception e) { Report("the end of a start", e); }
        }

        /// <summary>
        /// Asked anew each time and kept nowhere: Google forbids it, and the account at the store can change. A store that does not say it is no reason
        /// to stop, the server decides what follows from that.
        /// </summary>
        private async Task SayCountryAsync()
        {
            string? country = null;
            var player = _player;
            try { if (_store != null) country = await SoonAsync(_store.CountryAsync()); }
            catch (Exception e) { Report("the country", e); }
            await _server.Service<IPrivacyService>().SayCountry(new SayCountryRequest { RequestId = Guid.NewGuid(), StoreCountry = country });
            if (player == _player) _countrySaid = true;
        }

        private async Task<T> SoonAsync<T>(Task<T> asked)
        {
            if (await Task.WhenAny(asked, _pause(StoreSilence)) == asked) return await asked;
            _ = asked.ContinueWith(late => late.Exception, TaskContinuationOptions.OnlyOnFaulted);
            throw new TimeoutException();
        }

        private IPurchasesService Service => _server.Service<IPurchasesService>();

        private async Task<long> WaitingMsAsync() => (long)TimeSpan.FromHours((await _config()).Money?.WaitingOpenHours ?? throw new InvalidOperationException("no money.json")).TotalMilliseconds;

        private async Task<long?> KnownWaitingMsAsync()
        {
            try { return await WaitingMsAsync(); }
            catch (Exception e)
            {
                Report("how long a purchase waits", e);
                return null;
            }
        }

        private string? ProductOf(GameConfig config, string offer) =>
            !config.Tables.MoneyOfferTable.TryFindById(offer, out var found) ? null : _store!.Name == PurchaseStore.Apple ? found.Apple : found.Google;

        private PurchaseNews WaitsNews(string offer)
        {
            IsWaiting(offer, out var until);
            return new PurchaseNews(PurchaseEnd.Waits, offer) { UntilMs = until };
        }

        private PurchaseNews RefusedNews(RpcException e, string offer)
        {
            var code = ServerFaults.CodeOf(e);
            foreach (var entry in e.Trailers)
                if (entry.Key == PurchasesRefused.Trailer) Offers = MessagePack.MessagePackSerializer.Deserialize<PurchasesRefused>(entry.ValueBytes).Now;
            switch (ServerFaults.Of(e))
            {
                case ServerFault.Refused when code == PurchasesErrorCodes.Waits: return WaitsNews(offer);
                case ServerFault.Refused: return new PurchaseNews(PurchaseEnd.Refused, offer) { Code = code, FromTheOperator = SwitchedOff.Of(e)?.Text };
                // The connection is fine, so nobody is told to look at it.
                case ServerFault.NoAnswer when code == ErrorCodes.TooManyRequests: return new PurchaseNews(PurchaseEnd.Refused, offer) { Code = code };
                case ServerFault.UpdateNeeded: return new PurchaseNews(PurchaseEnd.UpdateNeeded, offer);
                default: return new PurchaseNews(PurchaseEnd.NoAnswer, offer);
            }
        }

        /// <param name="quiet">The pack shows it, and nobody has to read it.</param>
        private void Hear(Item item, PurchaseNews news, bool quiet = false)
        {
            var key = item.Purchase.Key;
            if (!_said.TryGetValue(key, out var before) || before.End != news.End)
            {
                _said[key] = news;
                if (!quiet && !_notes.WasTold(_player, key, news.End)) Tell(key, news);
                else _news.RemoveAll(n => n.About == key);
            }
            var heard = item.Heard;
            item.Heard = null;
            // A window that began to wait while this delivery was on its way waits for the next one.
            if (_open.TryGetValue(key, out var newer) && newer.Heard == heard) newer.Heard = null;
            heard?.TrySetResult(_said[key]);
        }

        private PurchaseNews Tell(string about, PurchaseNews news)
        {
            news.About = about;
            _news.RemoveAll(n => n.About == about);
            _news.Add(news);
            Redraw();
            return news;
        }

        /// <summary>A screen that fails must not stop what is on its way.</summary>
        private void Redraw()
        {
            try { Changed?.Invoke(); }
            catch (Exception e) { Report("a screen", e); }
        }

        private static string About(Guid purchaseId) => "start " + purchaseId;

        /// <summary>Only the kind of the fault and the code of our server. The words of anybody else could hold a token.</summary>
        private void Report(string what, Exception e) => _report("purchases: " + what + ": " + e.GetType().Name + (e is RpcException rpc && ServerFaults.CodeOf(rpc) is { } code ? " " + code : ""));

        private sealed class Item
        {
            public Item(StorePurchase purchase, string? offer) => (Purchase, Offer) = (purchase, offer);

            public StorePurchase Purchase { get; }

            /// <summary>Only when a tap in this run brought it, and as long as the one who tapped is signed in.</summary>
            public string? Offer { get; set; }

            /// <summary>The window waits for the first word about it.</summary>
            public TaskCompletionSource<PurchaseNews>? Heard { get; set; }
        }

        private sealed class Window
        {
            public Window(Guid id) => Id = id;

            public Guid Id { get; }
            public TaskCompletionSource<WindowResult> Came { get; } = new TaskCompletionSource<WindowResult>();
        }
    }
}
