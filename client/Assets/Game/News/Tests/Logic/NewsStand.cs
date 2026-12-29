using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.SummonScreens;
using Game.SummonScreens.Tests;
using Game.UiKit;
using Grpc.Core;

namespace Game.News.Tests
{
    /// <summary>What the server answers about the news, the events and the banners. A test changes the lists.</summary>
    public sealed class FakeNews
    {
        public const long Day = 86_400_000;
        private readonly FakeServer _server;

        public FakeNews(FakePlayer player)
        {
            _server = player.Server;
            Summon = new FakeSummon(player);
            var now = _server.TimeMs;
            News = new List<NewsInfo>
            {
                One("rope", "event", "siege", "exploring", "{name:event.ev_rope_01}", "Win any stage that costs energy and get {name:item.rope_strand}s.\nTrade them at {name:shop.sh_rope}."),
                One("arena", "new", "champions", "arena", "Test your team in the Arena", "The Arena opens for you at rank 10."),
                One("raid", "new", "giant", "raid", "Another raid boss each week", "The raid opens for you at rank 20."),
                One("rooms", "notice", "alliance", null, "Fight side by side", "Win stage 1-10 and you can open a room."),
            };
            Events = new List<EventInfo> { Event("ev_rope_01", "sh_rope", "rope_strand", now - Day, now + 5 * Day + 60_000) };
            player.Server
                .Read("INewsService/GetNews", () => new GetNewsReply { NowMs = now, News = News.ToArray() })
                .Read("IShopsService/GetEvents", () => EventsAreAway ? throw new RpcException(new Status(StatusCode.Unavailable, "away")) : new GetEventsReply { NowMs = _server.TimeMs, Events = Events.ToArray() });
        }

        public FakeSummon Summon { get; }
        public List<NewsInfo> News { get; }
        public List<EventInfo> Events { get; }

        /// <summary>The shops do not answer.</summary>
        public bool EventsAreAway { get; set; }

        public NewsInfo One(string id, string kind, string picture, string? place, string title, string text) => new NewsInfo
        {
            Id = id,
            Kind = kind,
            Picture = picture,
            Place = place,
            Title = title,
            Text = text,
            StartsAtMs = _server.TimeMs - Day,
            EndsAtMs = _server.TimeMs + 14 * Day + 60_000,
        };

        public static EventInfo Event(string id, string shop, string currency, long from, long to) =>
            new EventInfo { Id = id, Kind = EventKind.Collection, StartsAtMs = from, EndsAtMs = to, ShopClosesAtMs = to + 7 * Day, Earning = true, Shop = shop, Currency = currency, CurrencyPerEnergy = 1, LeftoverGold = 50, Held = 340 };
    }

    /// <summary>Home with the news, as on a phone: the watch looks with every picture, and its notes lie in a folder of this phone.</summary>
    public sealed class NewsStand : IDisposable
    {
        /// <summary>Of others, and only whether somebody was led there.</summary>
        private static readonly string[] Others = { "Summon", "Shop", "Arena", "Join", "Raid", "Guild", "Exploring", "Equip", "Units", "Menu", "Friends", "Units_evolve", "Equip_enhance", "Quests", "Town" };

        private static readonly Guid Me = new Guid("0194a1b2-0000-7000-8000-000000000001");

        private static readonly long Now = new DateTimeOffset(2027, 1, 12, 15, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

        private readonly string _folder;
        private readonly bool _ownFolder;

        /// <param name="real">The pages of the summons and of exploring are the real ones.</param>
        /// <param name="now">Another moment, in ms.</param>
        /// <param name="spread">1: this phone asks as late as any.</param>
        public NewsStand(Glass? glass = null, string? folder = null, bool real = false, long now = 0, float spread = 0)
        {
            _ownFolder = folder == null;
            _folder = folder ?? NewFolder();
            Menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, HomePlaces.All().Concat(!real ? Array.Empty<MenuPlace>() : SummonPlaces.All(new PullMemory(Path.Combine(_folder, "pulls"), Problems.Add)).Append(new MenuPlace("Exploring", () => new ExploringPage())))
                .Concat(Others.Where(id => !real || id != "Summon" && id != "Exploring").Select(id => new MenuPlace(id, _ => Went.Add(id)) { Needs = id switch { "Arena" => Unlock.Arena, "Join" => Unlock.Coop, "Guild" => Unlock.Guilds, _ => null } })).ToArray());
            // In the middle of the first event of config/events.json, so that the shipped news and the clock fit together in the pictures.
            if (now == 0) now = Now;
            Menu.Player.Energy.NextPointAtMs += now - Menu.Server.TimeMs;
            Menu.Server.TimeMs = now;
            Server = new FakeNews(Menu.Player);
            Menu.Server.LetIn(new byte[32], Me); // the same player after each start of the app, or no test would see what is remembered
            Server.Summon.Clock = () => Menu.Desk.Now.ToUnixTimeMilliseconds();
            Watch = new NewsWatch(new SeenNotes(_folder, Problems.Add), () => spread);
            NewsPlaces.Bring(Watch);
        }

        public PaperMenu Menu { get; }
        public FakeNews Server { get; }
        public NewsWatch Watch { get; }
        public List<string> Went { get; } = new List<string>();
        public List<string> Problems { get; } = new List<string>();
        public string Folder => _folder;

        public static string NewFolder() => Path.Combine(Path.GetTempPath(), "news-" + Guid.NewGuid().ToString("N"));

        public NewsStand Start()
        {
            Menu.Start();
            Pass(1000);
            return this;
        }

        public void Pass(float milliseconds)
        {
            for (var left = milliseconds; left > 0; left -= 50)
            {
                Menu.Pass(Math.Min(50, left));
                Watch.Tick(Math.Min(50, left), Menu.Desk);
            }
        }

        public bool Tap(string id)
        {
            var took = Menu.Tap(id);
            Pass(700);
            return took;
        }

        /// <summary>Every offer that Home shows one after the other.</summary>
        public string[] Offers() => MenuPlaces.Banners(Menu.Desk).Select(b => b.Text).ToArray();

        /// <summary>What is open on the server for this player.</summary>
        public void Open(params Unlock[] open)
        {
            Menu.Player.Progress = new ProgressInfo
            {
                Session = Menu.Player.Progress.Session,
                Unlocks = ((Unlock[])Enum.GetValues(typeof(Unlock))).Select(u => new UnlockInfo { What = u, Open = open.Contains(u), Rank = 10 }).ToArray(),
            };
        }

        /// <summary>After a battle: everything is asked for anew.</summary>
        public void Again()
        {
            Menu.Desk.Refresh();
            Pass(1200);
        }

        public void Dispose()
        {
            Menu.Dispose();
            if (_ownFolder && Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }
    }
}
