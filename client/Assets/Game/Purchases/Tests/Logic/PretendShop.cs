using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Net;
using Game.Net.Tests;
using Game.Strings;
using Grpc.Core;

namespace Game.Purchases.Tests
{
    /// <summary>What the player, or a parent, does while the window of the store is open.</summary>
    public enum InTheWindow { Pays, Waits, Cancels, IsDeclined, FindsNoStore, NobodyKnows, PaysAndTheStoreFails, PaysAndTheWindowHangs, WaitsAndTheWindowSaysNoMore }

    public enum Money { Taken, Waits, Never }

    /// <summary>A purchase as the makers of the stores keep it, whatever the app knows of it.</summary>
    public sealed class Paper
    {
        public string Key = "", Product = "";
        public Guid? Id;
        public Money Money;
        public int Finished;

        /// <summary>DeliverPurchase says no to this one with this code.</summary>
        public string? Refused;
        public string Proof => "signature-" + Key;
    }

    /// <summary>
    /// Both stores and our server in small, as the makers' pages and server/Game.Server/Purchases describe them. They live on while the app is ended and started
    /// again (Phone). A stand-in: it lies in the test folder, so it is in no build.
    /// </summary>
    public sealed class PretendShop
    {
        public const long Hour = 3_600_000;
        private readonly Dictionary<string, (Guid Player, PurchaseReceipt Receipt)> _booked = new Dictionary<string, (Guid, PurchaseReceipt)>();
        private readonly HashSet<string> _doubled = new HashSet<string>();
        private int _papers;

        public PretendShop(PurchaseStore name)
        {
            Name = name;
            Server.Slow = () => Task.CompletedTask; // all of it on the thread of the test, one step after the other
            Server
                .Change<SayCountryRequest, PrivacyInfo>("IPrivacyService/SayCountry", r =>
                {
                    if (CountryRefused) throw FakeServer.Refused(ErrorCodes.Internal);
                    Countries.Add(r.StoreCountry);
                    return new PrivacyInfo();
                })
                .Read<GetPurchasesRequest, PurchasesInfo>("IPurchasesService/GetPurchases", _ => Page())
                .Change<StartPurchaseRequest, PurchaseStarted>("IPurchasesService/StartPurchase", Start)
                .Change<CancelPurchaseRequest, PurchasesInfo>("IPurchasesService/CancelPurchase", Cancel)
                .Change<SayPurchaseWaitsRequest, PurchasesInfo>("IPurchasesService/SayPurchaseWaits", SayWaits)
                .Change<DeliverPurchaseRequest, PurchaseReceipt>("IPurchasesService/DeliverPurchase", Deliver);
        }

        public PurchaseStore Name { get; }
        public FakeServer Server { get; } = new FakeServer();
        public List<Paper> Papers { get; } = new List<Paper>();
        public List<OneStart> Starts { get; } = new List<OneStart>();
        public List<string?> Countries { get; } = new List<string?>();

        /// <summary>Who is signed in on the phone.</summary>
        public Guid Player { get; set; }

        /// <summary>The gate says no with this code.</summary>
        public string? Gate { get; set; }

        /// <summary>What it has for sale, by the ids of money.json.</summary>
        public List<string> Sells { get; } = new List<string> { "crystals_5", "crystals_13" };

        /// <summary>The gate says no to one of them alone, with this code.</summary>
        public Dictionary<string, string> Refuses { get; } = new Dictionary<string, string>();

        /// <summary>What another offer than a pack of crystals gives at once.</summary>
        public Dictionary<string, long> Gives { get; } = new Dictionary<string, long>();

        /// <summary>So many crystals were booked just now.</summary>
        public Action<string, long>? Booked { get; set; }

        /// <summary>The operator has closed the shop for a while.</summary>
        public SwitchedOff? Closed { get; set; }

        public PurchaseOutcome? Instead { get; set; }

        /// <summary>DeliverPurchase says no with this code.</summary>
        public string? DeliveryRefused { get; set; }

        public bool CountryRefused { get; set; }
        public string? CountryOfTheStore { get; set; } = "SECRETLAND";

        /// <summary>In the order in which it happened.</summary>
        public List<string> Happened { get; } = new List<string>();

        public Dictionary<Guid, long> Crystals { get; } = new Dictionary<Guid, long>();

        public sealed class OneStart
        {
            public Guid Id, Player;
            public string Offer = "", Step = "open";
            public long At;
            public StartPurchaseRequest Asked = new StartPurchaseRequest();
        }

        public Paper NewPaper(string product, Guid? id, Money money)
        {
            var paper = new Paper { Key = "key-" + ++_papers, Product = product, Id = id, Money = money };
            Papers.Add(paper);
            if (money == Money.Taken) Happened.Add("paid");
            return paper;
        }

        /// <summary>A notice of the store reached our server, with no app at all. Google's is finished by the server.</summary>
        public void BookWithoutTheApp(Paper paper)
        {
            Book(paper);
            if (Name == PurchaseStore.Google) paper.Finished++;
        }

        /// <summary>Money went back for too many purchases.</summary>
        public long? PausedUntilMs { get; set; }

        public PurchasesInfo Page() => new PurchasesInfo
        {
            NowMs = Server.TimeMs,
            PausedUntilMs = PausedUntilMs,
            Offers = Sells.Select(o => new PurchaseOfferInfo { Id = o, IsDouble = IsPack(o) && !_doubled.Contains(Player + o), Waits = IsWaiting(o), UsCents = Phone.Config.Value.Tables.MoneyOfferTable.FindById(o).UsCents, Refused = Gate ?? (PausedUntilMs != null ? PurchasesErrorCodes.Paused : null) ?? (Refuses.TryGetValue(o, out var no) ? no : null) ?? (IsWaiting(o) ? PurchasesErrorCodes.Waits : null) }).ToArray(),
        };

        private static bool IsPack(string offer) => offer.StartsWith("crystals_", StringComparison.Ordinal);

        /// <summary>So many starts of this player hold a part of the limit.</summary>
        public int Held => Starts.Count(s => s.Player == Player && s.Step != "over" && s.Step != "paid");

        private bool IsWaiting(string offer) => Starts.Any(s => s.Player == Player && s.Offer == offer && s.Step == "waits" && Server.TimeMs < s.At + 72 * Hour);

        private RpcException No(string code) => FakeServer.Refused(code, PurchasesRefused.Trailer, new PurchasesRefused { Now = Page() });

        private PurchaseStarted Start(StartPurchaseRequest r)
        {
            if (Closed != null) throw FakeServer.Refused(SwitchesErrorCodes.Off, SwitchedOff.Trailer, Closed);
            if (Gate != null) throw No(Gate);
            if (PausedUntilMs != null) throw No(PurchasesErrorCodes.Paused);
            if (Refuses.TryGetValue(r.Offer, out var no)) throw No(no);
            if (IsWaiting(r.Offer)) throw No(PurchasesErrorCodes.Waits);
            foreach (var old in Starts.Where(s => s.Player == Player && s.Step == "open" && Server.TimeMs >= s.At + Hour)) old.Step = "over";
            var start = new OneStart { Id = Guid.NewGuid(), Player = Player, Offer = r.Offer, At = Server.TimeMs, Asked = r };
            Starts.Add(start);
            Happened.Add("started");
            return new PurchaseStarted { PurchaseId = start.Id, HeldUntilMs = Server.TimeMs + Hour };
        }

        private PurchasesInfo Cancel(CancelPurchaseRequest r)
        {
            var start = Starts.Single(s => s.Id == r.PurchaseId);
            if (start.Step == "waits") throw No(PurchasesErrorCodes.Waits);
            if (start.Step == "open") start.Step = "over";
            return Page();
        }

        private PurchasesInfo SayWaits(SayPurchaseWaitsRequest r)
        {
            var start = Starts.FirstOrDefault(s => s.Id == r.PurchaseId && s.Player == Player) ?? throw FakeServer.Refused(ErrorCodes.NotFound);
            if (start.Step == "open" && Server.TimeMs < start.At + Hour) (start.Step, start.At) = ("waits", Server.TimeMs);
            return Page();
        }

        private PurchaseReceipt Deliver(DeliverPurchaseRequest r)
        {
            var paper = Papers.FirstOrDefault(p => p.Proof == r.Proof) ?? throw FakeServer.Refused(PurchasesErrorCodes.NotGood);
            if ((paper.Refused ?? DeliveryRefused) is { } no) throw FakeServer.Refused(no);
            if (Instead is { } other) return new PurchaseReceipt { Outcome = other, Offer = paper.Product };
            var start = Starts.FirstOrDefault(s => s.Id == paper.Id);
            if (paper.Money == Money.Taken) return Book(paper);
            if (start is { Step: "open" }) (start.Step, start.At) = paper.Money == Money.Waits ? ("waits", Server.TimeMs) : ("over", start.At);
            else if (start != null && paper.Money == Money.Never) start.Step = "over";
            return new PurchaseReceipt { Outcome = paper.Money == Money.Waits ? PurchaseOutcome.Waiting : PurchaseOutcome.NotPaid, Offer = paper.Product };
        }

        private PurchaseReceipt Book(Paper paper)
        {
            if (!_booked.TryGetValue(paper.Key, out var booked))
            {
                var start = Starts.FirstOrDefault(s => s.Id == paper.Id);
                var owner = start?.Player ?? Player;
                var isDouble = IsPack(paper.Product) && _doubled.Add(owner + paper.Product);
                var crystals = IsPack(paper.Product) ? long.Parse(paper.Product.Split('_')[1]) * (isDouble ? 2 : 1) : Gives.GetValueOrDefault(paper.Product);
                if (start != null) start.Step = "paid";
                Crystals[owner] = Crystals.GetValueOrDefault(owner) + crystals;
                _booked[paper.Key] = booked = (owner, new PurchaseReceipt { Outcome = PurchaseOutcome.Given, Offer = paper.Product, Crystals = crystals, WasDouble = isDouble, Finish = true });
                Happened.Add("booked");
                Booked?.Invoke(paper.Product, crystals);
            }
            return booked.Player == Player ? booked.Receipt : new PurchaseReceipt { Outcome = PurchaseOutcome.OtherAccount, Offer = paper.Product, Finish = true };
        }
    }

    /// <summary>One run of the app on a phone. End it at any step, and make the next one with the same shop and the same folder.</summary>
    public sealed class Phone
    {
        private readonly int _endAt;

        public Phone(PretendShop shop, string folder, int endAt = 0, string who = "me", bool hasStore = true)
        {
            (Shop, _endAt) = (shop, endAt);
            Front = new StoreFront(this);
            Connection = new GameConnection(new Wire(this), new WaitingRequests(Path.Combine(folder, "waiting"), "1", () => shop.Server.TimeMs, Log.Add), () => shop.Server.TimeMs, (_, __) => Task.CompletedTask, () => Clock);
            Flow = new PurchaseFlow(Connection, hasStore ? Front : null, () => Task.FromResult(Config.Value), new WaitNotes(Path.Combine(folder, "purchases"), Log.Add), Log.Add, () => Clock,
                _ => StoreIsSilent ? Task.CompletedTask : new TaskCompletionSource<bool>().Task);
            Flow.Changed += () => Heard.AddRange(Flow.News.Where(n => !Heard.Contains(n)));
            SignIn(who);
        }

        public static readonly Lazy<GameConfig> Config = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(InRepo("config"))));
        public static readonly Lazy<StringTable> Words = new Lazy<StringTable>(() =>
            Game.App.WordFiles.LoadAsync(Game.App.WordFiles.In(InRepo("")), f => Task.FromResult(File.ReadAllText(InRepo(f)))).Result);

        public PretendShop Shop { get; }
        public StoreFront Front { get; }
        public GameConnection Connection { get; }
        public PurchaseFlow Flow { get; }
        public List<string> Log { get; } = new List<string>();

        /// <summary>All news of this run, read or not.</summary>
        public List<PurchaseNews> Heard { get; } = new List<PurchaseNews>();
        public Guid? Player { get; private set; }
        public TimeSpan Clock { get; private set; }

        /// <summary>The limit for what the store has to say is over at once.</summary>
        public bool StoreIsSilent { get; set; }

        /// <summary>How often the app went out and came back so far. After the last one it does nothing more.</summary>
        public int Steps { get; private set; }
        public bool IsEnded { get; private set; }

        public void SignIn(string who)
        {
            var secret = new byte[32];
            for (var i = 0; i < who.Length; i++) secret[i] = (byte)who[i];
            var login = Connection.LoginAsync(secret);
            if (IsEnded) return;
            Player = Shop.Player = login.GetAwaiter().GetResult().PlayerId;
            _ = Connection.ResendWaitingAsync(); // as StartFlow does
            if (!IsEnded) Flow.Tick(Player);
        }

        public void SignOut() => Flow.Tick(null);

        /// <summary>The time of the phone and that of the server.</summary>
        public void Later(TimeSpan time)
        {
            Clock += time;
            Shop.Server.TimeMs += (long)time.TotalMilliseconds;
            Flow.Tick(Player);
        }

        public PurchaseNews Buy(InTheWindow act = InTheWindow.Pays, string offer = "crystals_5")
        {
            Front.Next = act;
            var buying = Flow.BuyAsync(offer);
            return buying.IsCompleted ? buying.Result : throw new InvalidOperationException("the purchase has no end");
        }

        /// <summary>Ends the app here, or goes on.</summary>
        internal Task StepAsync()
        {
            if (!IsEnded && ++Steps == _endAt) IsEnded = true;
            return IsEnded ? new TaskCompletionSource<bool>().Task : Task.CompletedTask;
        }

        internal static string InRepo(string path)
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "strings/text.en.json"))) folder = folder.Parent;
            return Path.Combine(folder?.FullName ?? throw new DirectoryNotFoundException("the repo"), path);
        }

        /// <summary>The way to the server. The app can end before a question leaves it, and before the answer is there.</summary>
        private sealed class Wire : CallInvoker
        {
            private readonly Phone _phone;
            public Wire(Phone phone) => _phone = phone;

            public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) =>
                new AsyncUnaryCall<TResponse>(SendAsync(method, host, options, request), Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => new Metadata(), () => { });

            private async Task<TResponse> SendAsync<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) where TRequest : class where TResponse : class
            {
                await _phone.StepAsync();
                try { return await _phone.Shop.Server.AsyncUnaryCall(method, host, options, request).ResponseAsync; }
                finally { await _phone.StepAsync(); }
            }

            public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();
            public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();
            public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();
            public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();
        }
    }

    /// <summary>The store as this run of the app sees it.</summary>
    public sealed class StoreFront : IPhoneStore
    {
        private readonly Phone _phone;
        public StoreFront(Phone phone) => _phone = phone;

        public PurchaseStore Name => _phone.Shop.Name;
        public event Action<StorePurchase>? Came;

        public InTheWindow Next { get; set; }

        /// <summary>The purchase comes by the event too, before the window says anything, as with Unity's package.</summary>
        public bool TellsFirst { get; set; }
        public int Windows { get; private set; }
        public Exception? Fault { get; set; }
        public Exception? FinishFault { get; set; }

        /// <summary>The window stays open until somebody lets go of this.</summary>
        public TaskCompletionSource<bool>? StaysOpen { get; set; }

        /// <summary>The money is taken, and the window says nothing until somebody lets go of this.</summary>
        public TaskCompletionSource<bool>? SaysLate { get; set; }

        /// <summary>The list of what is unfinished has lost our id.</summary>
        public bool ListsWithoutId { get; set; }

        public void Tell(Paper paper)
        {
            if (!_phone.IsEnded) Came?.Invoke(Of(paper));
        }

        public static StorePurchase Of(Paper paper) => new StorePurchase(paper.Key, paper.Product, paper.Proof, paper.Id, paper.Money == Money.Waits);

        public async Task<string?> CountryAsync()
        {
            await _phone.StepAsync();
            return Fault != null ? throw Fault : _phone.Shop.CountryOfTheStore;
        }

        /// <summary>What the store asks for, in the money of the player. Another product it does not sell.</summary>
        public Dictionary<string, string> Prices { get; } = new Dictionary<string, string> { ["crystals_5"] = "2,29 \u20ac", ["crystals_13"] = "5,99 \u20ac" };

        /// <summary>The number in a price. What is not here is read out of its words, as if they were written with a comma or a point for the cents.</summary>
        public Dictionary<string, decimal> Amounts { get; } = new Dictionary<string, decimal>();

        private StorePrice PriceOf(string product) => new StorePrice(Prices[product], Amounts.TryGetValue(product, out var amount) ? amount : decimal.Parse(string.Concat(Prices[product].Where(char.IsDigit)).PadLeft(1, '0')) / 100);

        public async Task<IReadOnlyDictionary<string, StorePrice>> PricesAsync(IReadOnlyCollection<string> products)
        {
            await _phone.StepAsync();
            return Fault != null ? throw Fault : Prices.Where(p => products.Contains(p.Key)).ToDictionary(p => p.Key, p => PriceOf(p.Key));
        }

        /// <summary>Apple shows nothing of what waits.</summary>
        public async Task<IReadOnlyList<StorePurchase>> UnfinishedAsync()
        {
            await _phone.StepAsync();
            if (Fault != null) throw Fault;
            return _phone.Shop.Papers.Where(p => p.Finished == 0 && (p.Money == Money.Taken || p.Money == Money.Waits && Name == PurchaseStore.Google)).Select(p => ListsWithoutId ? new StorePurchase(p.Key, p.Product, p.Proof, null, p.Money == Money.Waits) : Of(p)).ToArray();
        }

        public async Task<WindowResult> BuyAsync(string product, Guid purchaseId)
        {
            Windows++;
            await _phone.StepAsync();
            if (StaysOpen != null) await StaysOpen.Task;
            var shop = _phone.Shop;
            switch (Next)
            {
                case InTheWindow.Cancels: return new WindowResult(WindowEnd.Cancelled);
                case InTheWindow.IsDeclined: return new WindowResult(WindowEnd.Declined);
                case InTheWindow.FindsNoStore: return new WindowResult(WindowEnd.NoStore);
                case InTheWindow.NobodyKnows: throw new InvalidOperationException("signature-in-the-words-of-a-fault");
            }
            var paper = shop.NewPaper(product, purchaseId, Next == InTheWindow.Waits || Next == InTheWindow.WaitsAndTheWindowSaysNoMore ? Money.Waits : Money.Taken);
            await _phone.StepAsync();
            if (SaysLate != null) await SaysLate.Task;
            if (Next == InTheWindow.PaysAndTheStoreFails) throw new InvalidOperationException("signature-in-the-words-of-a-fault");
            if (Next == InTheWindow.WaitsAndTheWindowSaysNoMore || paper.Money == Money.Waits && Name == PurchaseStore.Apple) return new WindowResult(WindowEnd.Waits);
            if (TellsFirst || Next == InTheWindow.PaysAndTheWindowHangs) Tell(paper);
            if (Next == InTheWindow.PaysAndTheWindowHangs) await new TaskCompletionSource<bool>().Task;
            return new WindowResult(paper.Money == Money.Waits ? WindowEnd.Waits : WindowEnd.Paid, Of(paper));
        }

        public async Task FinishAsync(StorePurchase purchase)
        {
            await _phone.StepAsync();
            if (FinishFault != null) throw FinishFault;
            var paper = _phone.Shop.Papers.Single(p => p.Key == purchase.Key);
            if (paper.Finished++ == 0) _phone.Shop.Happened.Add("finished");
            await _phone.StepAsync();
        }
    }
}
