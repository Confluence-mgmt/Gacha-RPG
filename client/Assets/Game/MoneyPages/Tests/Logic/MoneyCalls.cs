using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.Net.Tests;
using Game.Purchases;
using Game.Purchases.Tests;

namespace Game.MoneyPages.Tests
{
    /// <summary>
    /// The player's money as the real server answers about it, in small, and a phone with a store beside it. The rules of the limit are the
    /// server's own (SpendingBook), here only as much as a page can see. The phone and the store are those of the flow's own tests.
    /// </summary>
    public sealed class MoneyCalls : IDisposable
    {
        public const long Day = 86_400_000;
        private readonly FakeServer _server;
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "money-" + Guid.NewGuid().ToString("N"));
        private readonly (Func<PurchaseFlow?>, Action<string>) _before = (MoneyPlaces.Flow, MoneyPlaces.OpenAddress);

        public MoneyCalls(FakeServer server, PurchaseStore store = PurchaseStore.Google, bool hasStore = true)
        {
            _server = server;
            Shop = new PretendShop(store);
            Phone = new Phone(Shop, _folder, hasStore: hasStore);
            MoneyPlaces.Flow = () => Phone.Flow;
            MoneyPlaces.OpenAddress = Opened.Add;
            server.Read("IPrivacyService/GetPrivacy", Privacy)
                .Change<SetSpendingLimitRequest, PrivacyInfo>("IPrivacyService/SetSpendingLimit", Set)
                .Read<GetPurchasesRequest, PurchasesInfo>("IPurchasesService/GetPurchases", _ => Shop.Page())
                .Read<GetMyPurchasesRequest, MyPurchasesInfo>("IPurchasesService/GetMyPurchases", Page);
        }

        public PretendShop Shop { get; }
        public Phone Phone { get; }
        public PaperKeyboard Keys { get; } = new PaperKeyboard();
        public List<string> Opened { get; } = new List<string>();

        public DoorInfo[] Doors { get; set; } = Array.Empty<DoorInfo>();
        public long? Limit { get; set; } = 5000;
        public long Used { get; set; } = 1998;
        public long Waiting { get; set; } = 499;
        public (long? To, long At)? Raise { get; set; }
        public long WaitMs { get; set; } = 7 * Day;
        public long NextMonthAtMs { get; set; } = 1_798_822_800_000; // 2027-01-01 17:00 UTC

        /// <summary>The newest first.</summary>
        public List<MyPurchaseInfo> Mine { get; } = new List<MyPurchaseInfo>();
        public int PageSize { get; set; } = 20;

        private PrivacyInfo Privacy()
        {
            if (Raise is { } raise && _server.TimeMs >= raise.At) (Limit, Raise) = (raise.To, null);
            return new PrivacyInfo
            {
                NowMs = _server.TimeMs,
                AgeAnswered = true,
                Doors = Doors,
                Spending = new SpendingInfo
                {
                    LimitCents = Limit,
                    UsedCents = Used,
                    WaitingCents = Waiting,
                    LeftCents = Limit is { } limit ? Math.Max(0, limit - Used) : (long?)null,
                    RaiseWaits = Raise != null,
                    RaiseToCents = Raise?.To,
                    RaiseAtMs = Raise?.At ?? 0,
                    NextMonthAtMs = NextMonthAtMs,
                    RaiseRefused = WaitMs == 0 ? PrivacyErrorCodes.Closed : null,
                    RaiseWaitMs = WaitMs,
                },
            };
        }

        private PrivacyInfo Set(SetSpendingLimitRequest r)
        {
            Privacy();
            if (Limit == null || r.LimitCents <= Limit) (Limit, Raise) = (r.LimitCents, null);
            else if (WaitMs == 0) throw FakeServer.Refused(PrivacyErrorCodes.Closed, PrivacyRefused.Trailer, new PrivacyRefused { Now = Privacy() });
            else Raise = (r.LimitCents, Raise is { } waiting && (waiting.To == null || r.LimitCents <= waiting.To) ? waiting.At : _server.TimeMs + WaitMs);
            return Privacy();
        }

        private MyPurchasesInfo Page(GetMyPurchasesRequest r)
        {
            var from = r.After?.Skip ?? 0;
            return new MyPurchasesInfo { NowMs = _server.TimeMs, Purchases = Mine.Skip(from).Take(PageSize).ToArray(), More = Mine.Count > from + PageSize ? new MyPurchasesPlace { Skip = from + PageSize } : null };
        }

        public MyPurchaseInfo Has(MyPurchaseState state, Action<MyPurchaseInfo>? more = null, string offer = "crystals_13")
        {
            var isPaid = state >= MyPurchaseState.Given;
            var one = new MyPurchaseInfo
            {
                AtMs = _server.TimeMs - Mine.Count * Day,
                Offer = offer,
                Pieces = 1,
                State = state,
                Store = isPaid ? PurchaseStore.Google : PurchaseStore.None,
                Crystals = state == MyPurchaseState.Given ? 13 : 0,
                UntilMs = state == MyPurchaseState.Begun || state == MyPurchaseState.Waiting ? _server.TimeMs + 2 * Day : (long?)null,
            };
            more?.Invoke(one);
            Mine.Add(one);
            return one;
        }

        public void Dispose()
        {
            Keys.Dispose();
            (MoneyPlaces.Flow, MoneyPlaces.OpenAddress) = _before;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }
    }

    /// <summary>The menus with these two pages, open at one of them.</summary>
    public sealed class MoneyMenu : IDisposable
    {
        public MoneyMenu(string? place = null, Action<MoneyCalls>? before = null, UiKit.Glass? glass = null, PurchaseStore store = PurchaseStore.Google, bool hasStore = true)
        {
            var places = MenuPagesPlaces.All().Concat(MoneyPlaces.All()).ToArray();
            Menu = glass is { } one ? new PaperMenu(one, places) : new PaperMenu(places);
            Money = new MoneyCalls(Menu.Server, store, hasStore);
            before?.Invoke(Money);
            Menu.Start();
            if (place != null) Go(place);
        }

        public PaperMenu Menu { get; }
        public MoneyCalls Money { get; }

        public void Go(string place)
        {
            if (!Menu.Desk.Go(place)) throw new InvalidOperationException("no way to " + place);
            Menu.Pass(1000);
        }

        public void Tap(string id)
        {
            if (!Menu.Tap(id)) throw new InvalidOperationException(id + " takes no tap");
            Menu.Pass(1000);
        }

        /// <summary>All paragraphs of it.</summary>
        public string Says(string id) => string.Join("\n\n", Enumerable.Range(0, 20).Select(i => i == 0 ? id : id + "/" + i).TakeWhile(Menu.Has).Select(one => Menu.Part(one).Text2 ?? Menu.Part(one).Text));

        public void Dispose()
        {
            Menu.Dispose();
            Money.Dispose();
        }
    }
}
