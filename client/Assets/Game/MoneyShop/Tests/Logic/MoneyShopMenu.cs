using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MoneyPages;
using Game.MoneyPages.Tests;
using Game.Net.Tests;
using Game.Purchases.Tests;
using Game.ShopScreens;
using Game.ShopScreens.Tests;
using Game.SummonScreens;
using Game.SummonScreens.Tests;

namespace Game.MoneyShop.Tests
{
    /// <summary>The card, the ticket and the summons that were paid with money, as the real server answers about them, in small.</summary>
    public sealed class FakePacks
    {
        private readonly FakePlayer _player;

        public FakePacks(FakePlayer player)
        {
            _player = player;
            player.Server
                .Read("IPacksService/GetPacks", Now)
                .Change<TakeCardDaysRequest, CardDaysReply>("IPacksService/TakeCardDays", _ =>
                {
                    if (IsOff) throw FakeServer.Refused(ErrorCodes.Internal);
                    Asked++;
                    var (crystals, days) = Ready;
                    Ready = (0, 0);
                    return new CardDaysReply { Crystals = crystals, Days = days, Balances = crystals == 0 ? null : player.Got(new ItemCount { Item = "crystals", Count = crystals }).Balances, Now = Now() };
                })
                .Change<UseTicketRequest, UseTicketReply>("IPacksService/UseTicket", r =>
                {
                    if (Ticket != TicketState.Ready) throw FakeServer.Refused(PacksErrorCodes.NoTicket, PacksRefused.Trailer, new PacksRefused { Now = Now() });
                    (Ticket, Chosen) = (TicketState.Used, r.Unit);
                    return new UseTicketReply { Received = player.Got(new ItemCount { Item = r.Unit, Count = 1 }), Now = Now() };
                })
                .Read("IDirectPullService/GetDirectPulls", () => new DirectPullsInfo { Waiting = Rolled.ToArray() })
                .Change<SayDirectPullSeenRequest, DirectPullsInfo>("IDirectPullService/SayDirectPullSeen", r =>
                {
                    Rolled.RemoveAll(p => p.PurchaseId == r.PurchaseId);
                    Seen.Add(r.PurchaseId);
                    return new DirectPullsInfo { Waiting = Rolled.ToArray() };
                });
        }

        public (long Crystals, int Days) Ready { get; set; }
        public int DaysToCome { get; set; }
        public bool IsOff { get; set; }
        public int Asked { get; private set; }
        public TicketState Ticket { get; set; }
        public string? Chosen { get; private set; }
        public int Luck { get; set; } = 5;
        public TicketTokens[] AsTokens { get; set; } = Array.Empty<TicketTokens>();
        public List<DirectPullResult> Rolled { get; } = new List<DirectPullResult>();
        public List<Guid> Seen { get; } = new List<Guid>();

        /// <summary>The server has rolled one for a payment.</summary>
        public DirectPullResult Roll(Guid purchase, string unit)
        {
            var one = new DirectPullResult
            {
                PurchaseId = purchase,
                BannerId = "ba_lim",
                AtMs = _player.Server.TimeMs,
                Result = new PullReply { Pulls = new[] { FakeSummon.One(unit, SummonTier.Star5) }, Received = _player.Got(new ItemCount { Item = unit, Count = 1 }) },
            };
            Rolled.Add(one);
            return one;
        }

        private PacksInfo Now() => new PacksInfo { NowMs = _player.Server.TimeMs, Card = new CardInfo { DaysToCome = DaysToCome }, Ticket = new TicketInfo { State = Ticket, Offer = "starter_pack", Units = new[] { "u02", "u04", "u05", "u08" }, Chosen = Chosen, Luck = Luck, AsTokens = AsTokens } };
    }

    /// <summary>The menus with the shop for money, the other shops, the banners and a phone with a store. The watch runs as in the Home scene.</summary>
    public sealed class MoneyShopMenu : IDisposable
    {
        private readonly IBesideThePulls? _beside = BannerView.Beside;
        private readonly string _pulls = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pulls-" + Guid.NewGuid().ToString("N"));

        public MoneyShopMenu(Action<MoneyShopMenu>? before = null, UiKit.Glass? glass = null, PurchaseStore store = PurchaseStore.Google, bool hasStore = true)
        {
            MoneyBook.Forget();
            var places = MenuPagesPlaces.All().Concat(MoneyPlaces.All()).Concat(SummonPlaces.All(new PullMemory(_pulls, _ => { }))).Append(ShopPlaces.Shop()).Append(MoneyShopPlaces.Place()).ToArray();
            Menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, places);
            Money = new MoneyCalls(Menu.Server, store, hasStore) { Doors = new[] { new DoorInfo { Door = PrivacyDoor.PaidPull, IsOpen = true } } };
            BannerView.Beside = new DirectDoor();
            Menu.Player.WithShops();
            Summon = new FakeSummon(Menu.Player, false);
            foreach (var page in Summon.Banners) (page.Info.PriceSingle, page.Info.PriceMulti) = (5, 50); // as in config, where the packs are measured by it
            foreach (var page in Summon.Banners.Take(2))
                page.Info.Direct = new DirectPullInfo
                {
                    Offers = new[] { new DirectPullOffer { Id = "pull_1", Pulls = 1, UsCents = 199 }, new DirectPullOffer { Id = "pull_11", Pulls = 11, UsCents = 1999 } },
                    WorstCasePulls = page.Info.FeaturedWithin,
                    WorstCaseCents = page.Info.Featured == null ? 0 : 30854,
                };
            Packs = new FakePacks(Menu.Player);
            var shop = Money.Shop;
            shop.Sells.Clear();
            shop.Sells.AddRange(new[] { "crystals_300", "crystals_145", "crystals_5", "crystals_13", "crystals_27", "crystals_56", "pull_1", "pull_11", "monthly_card", "starter_pack" });
            foreach (var (offer, price) in new[] { ("crystals_5", "2,29 €"), ("crystals_13", "5,99 €"), ("crystals_27", "11,99 €"), ("crystals_56", "22,99 €"), ("crystals_145", "59,99 €"), ("crystals_300", "119,99 €"), ("pull_1", "2,29 €"), ("pull_11", "22,99 €"), ("monthly_card", "5,99 €"), ("starter_pack", "5,99 €") })
                Prices[offer] = price;
            (shop.Gives["monthly_card"], shop.Gives["starter_pack"]) = (10, 30);
            shop.Booked = (offer, crystals) =>
            {
                var pays = Math.Min(crystals, Menu.Player.CrystalsOwed);
                Menu.Player.CrystalsOwed -= pays;
                Menu.Player.Wallet["crystals"] += crystals - pays;
                if (offer == "monthly_card") Packs.Ready = (2, 1);
                if (offer == "starter_pack") Packs.Ticket = TicketState.Ready;
            };
            before?.Invoke(this);
            Menu.Start();
            Pass(200);
        }

        public PaperMenu Menu { get; }
        public MoneyCalls Money { get; }
        public FakeSummon Summon { get; }
        public FakePacks Packs { get; }
        public MoneyWatch Watch { get; private set; } = new MoneyWatch();
        public Dictionary<string, string> Prices => Money.Phone.Front.Prices;

        /// <summary>In the first session, at this step.</summary>
        public void At(SessionStep step) => Menu.Player.Progress.Session.Step = step;

        /// <summary>After a refund: nothing is there and so much is missing.</summary>
        public void Owe(long crystals) => (Menu.Player.CrystalsOwed, Menu.Player.Wallet["crystals"], Menu.Player.MostFree) = (crystals, 0, 0);

        /// <summary>The app was closed and is started again. The page is the same, to be shorter.</summary>
        public void StartAgain()
        {
            Watch.Drop();
            Watch = new MoneyWatch();
            Pass(200);
        }

        public void Pass(float milliseconds)
        {
            for (var left = milliseconds; left > .01f; left -= PaperMenu.Picture)
            {
                Watch.Tick(PaperMenu.Picture, Menu.Desk);
                Menu.Pass(Math.Min(left, PaperMenu.Picture));
            }
        }

        public MoneyShopMenu Go(string place = MoneyShopPlaces.Shop)
        {
            if (!Menu.Desk.Go(place)) throw new InvalidOperationException("no way to " + place);
            Pass(1000);
            return this;
        }

        public MoneyShopMenu Tap(string id, float milliseconds = 1000)
        {
            if (!Menu.Tap(id)) throw new InvalidOperationException(id + " takes no tap");
            Pass(milliseconds);
            return this;
        }

        public MoneyShopMenu Banner() => Go("Summon").Tap("Banner/ba_lim");

        /// <summary>All words that stand on the glass.</summary>
        public string All => string.Join("\n", Menu.Pieces.Where(p => p.Kind == UiKit.PieceKind.Word).Select(p => p.Text));

        public string Says(string id) => string.Join("\n\n", Enumerable.Range(0, 20).Select(i => i == 0 ? id : id + "/" + i).TakeWhile(Menu.Has).Select(one => Menu.Part(one).Text));

        /// <summary>The rows of the window in front, each as "words: number".</summary>
        public string[] Rows => Enumerable.Range(0, 30).Select(i => "Row/" + i).Where(id => Menu.Has(id) && Menu.Has(id + "/Value")).Select(id => Menu.Part(id).Text + ": " + Menu.Part(id + "/Value").Text).ToArray();

        /// <summary>What a pack says of itself in the shop.</summary>
        public string[] Lines(string pack) => Enumerable.Range(0, 20).Select(i => pack + "/Line/" + i).TakeWhile(Menu.Has).Select(id => Menu.Part(id).Text!).ToArray();

        public bool Flies => Menu.Has("Reward 1");

        public void Dispose()
        {
            Watch.Drop();
            Menu.Dispose();
            Money.Dispose();
            BannerView.Beside = _beside;
            MoneyBook.Forget();
            if (System.IO.Directory.Exists(_pulls)) System.IO.Directory.Delete(_pulls, true);
        }
    }
}
