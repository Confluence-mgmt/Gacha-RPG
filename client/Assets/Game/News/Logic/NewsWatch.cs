using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Grpc.Core;

namespace Game.News
{
    /// <summary>
    /// What runs just now, for Home: the event, the open banners, how much news is unread, and once what has opened for the player. It asks quietly:
    /// without an answer nothing is said, and Home shows what it knew. During the first session it asks nothing and there is nothing of it.
    /// </summary>
    public sealed class NewsWatch
    {
        /// <summary>After an answer, and without one.</summary>
        public const float Again = 600_000, Soon = 60_000;

        /// <summary>So long before it begins an event is announced.</summary>
        private const long Near = 14 * 86_400_000L;

        /// <summary>So often it looks whether something has opened: not with every picture.</summary>
        private const float Look = 500;

        private readonly SeenNotes _seen;
        private readonly Func<float> _spread;
        private NewsInfo[] _news = Array.Empty<NewsInfo>();
        private EventInfo[] _events = Array.Empty<EventInfo>();
        private BannerInfo[] _banners = Array.Empty<BannerInfo>();
        private MenuDesk? _desk;
        private Guid _player;
        private float _wait, _look;
        private long _next = long.MaxValue;

        /// <summary>The moment of the last answer about the events. Null: there was none.</summary>
        private long? _knewEvents;
        private bool _asks, _wasThere;

        /// <param name="spread">0 to 1. When something ends every phone asks what comes next, but not all in the same second.</param>
        public NewsWatch(SeenNotes seen, Func<float> spread) => (_seen, _spread) = (seen, spread);

        /// <summary>The player has the first session behind him, so there is a page News.</summary>
        public bool IsThere => _desk != null && IsPast(_desk);

        /// <summary>For the card on Home: the event that ends first, or one whose shop alone is still open. Null: none.</summary>
        public EventInfo? Event => _desk == null || !IsThere ? null : Running(_desk).FirstOrDefault();

        /// <summary>
        /// While none runs: the next one of the config, from two weeks before. The server says only what runs, so it has to have said that nothing does.
        /// One that has begun since that answer stays here until the next one: whoever is asked too late or not at all must not hear of the event after it.
        /// Null: one runs, or none is near.
        /// </summary>
        public GameEvent? Coming
        {
            get
            {
                if (_desk == null || !IsThere || _knewEvents == null || Event != null) return null;
                var now = Now(_desk);
                var later = _desk.Config.Tables.GameEventTable.All.Where(e => Begins(e) > _knewEvents && !IsOff(_desk, SwitchKinds.Event, e.Id) && _desk.Words.HasName("event." + e.Id))
                    .OrderBy(Begins).ToArray();
                var begun = later.Where(e => Begins(e) <= now).ToArray();
                return begun.Length > 0 ? begun.LastOrDefault(e => now < At(e.EndsAt)) : later.FirstOrDefault(e => Begins(e) <= now + Near);
            }
        }

        /// <summary>The red sign on the button.</summary>
        public string? Mark => _desk == null || !IsThere ? null : Shown(_desk).Count(one => !IsRead(one.Info.Id)) is var many && many > 0 ? Written.Number(many) : null;

        /// <summary>Another account comes. Nothing of the one before may show.</summary>
        public void Forget()
        {
            (_news, _events, _banners) = (Array.Empty<NewsInfo>(), Array.Empty<EventInfo>(), Array.Empty<BannerInfo>());
            (_desk, _player, _wait, _next, _wasThere, _knewEvents) = (null, Guid.Empty, 0, long.MaxValue, false, null);
            _seen.Forget();
        }

        /// <summary>With every picture while the menus are there.</summary>
        public void Tick(float milliseconds, MenuDesk desk)
        {
            var player = desk.Server.Player;
            if (desk.Server.IsSignedOut || player == Guid.Empty || !desk.Player.Loaded) return;
            if (_player != player)
            {
                Forget();
                _player = player;
            }
            _desk = desk;
            if (_wasThere != IsThere)
            {
                _wasThere = IsThere;
                desk.Redraw();
            }
            _look -= milliseconds;
            var looks = _look <= 0;
            if (looks) _look = Look;
            if (!IsThere)
            {
                if (looks) Know(OpenNow(desk)); // what opens in the first session is shown there
                return;
            }
            if (Now(desk) >= _next)
            {
                Plan(desk);
                _wait = Math.Min(_wait, 1000 + _spread() * (Soon - 1000));
                desk.Redraw();
            }
            _wait -= milliseconds;
            if (_wait <= 0 && !_asks) _ = AskAsync(desk, player);
            if (looks && desk.PopUp == null && !desk.Busy && desk.Way.Place == MenuFrame.Home && desk.Way.Depth == 1) SayWhatOpened(desk);
        }

        /// <summary>What is to be read now, in words, the newest first. One with a name that this app does not have is left out: it is about a newer app.</summary>
        public IReadOnlyList<Story> Shown(MenuDesk desk) => _news.Where(one => one.StartsAtMs <= Now(desk) && Now(desk) < one.EndsAtMs)
            .Select(one => Story.Of(desk.Words, one)).Where(one => one != null).Select(one => one!).ToArray();

        public bool IsRead(string news) => _seen.IsRead(_player, news);

        /// <summary>Whoever asked.</summary>
        public void Take(MenuDesk desk, NewsInfo[] news)
        {
            _news = news;
            Plan(desk);
        }

        public void Read(MenuDesk desk, params string[] news)
        {
            _seen.Read(_player, news, _news.Select(one => one.Id).ToArray());
            desk.Redraw();
        }

        /// <summary>The offers on Home: the open banners, what ends first in front, the events that have no room on the card, and then the news. An event has its card or
        /// its offer already, so what the news say about it is not said twice.</summary>
        public IEnumerable<MenuBanner> Offers(MenuDesk desk)
        {
            if (!IsThere || desk.Server.Player != _player) yield break;
            var words = desk.Words;
            if (MenuPlaces.Find("Summon") is { } summon && Known(desk).WhyNot(summon) == null)
                foreach (var one in _banners.Where(b => (b.EndsAtMs == 0 || Now(desk) < b.EndsAtMs) && b.StartsAtMs <= Now(desk) && !IsOff(desk, SwitchKinds.Banner, b.Id)).OrderBy(b => b.EndsAtMs == 0 ? long.MaxValue : b.EndsAtMs))
                    yield return new MenuBanner(summon.Id, NameOf(desk, one)) { With = one.Id, Art = "stage_gate", UntilMs = one.EndsAtMs == 0 ? (long?)null : one.EndsAtMs };
            foreach (var one in Running(desk).Skip(1))
            {
                // An event that is over has only its shop, so that is where it leads.
                var earning = IsEarning(desk, one);
                var name = !earning && words.HasName("shop." + one.Shop) ? words.Name("shop." + one.Shop) : ExploringPage.NameOf(desk, one);
                yield return new MenuBanner(earning ? QuestPlaces.Exploring : QuestPlaces.Shop, name) { With = earning ? one.Id : one.Shop, Art = BannerArt.OfEvent(one.Id), UntilMs = Ends(desk, one) };
            }
            foreach (var story in Shown(desk).Where(s => s.Info.Kind != "event")) yield return new MenuBanner(NewsPlaces.News, story.Title) { With = story.Info.Id, Art = Looks.Picture(story.Info.Picture).Ground };
        }

        /// <summary>One without a moment never comes.</summary>
        public static long Begins(GameEvent one) => At(one.StartsAt);

        private static long At(string? moment) => moment == null ? long.MaxValue : Moment.Read(moment).ToUnixTimeMilliseconds();

        /// <summary>When it, or its shop, is over.</summary>
        public static long Ends(MenuDesk desk, EventInfo one) => IsEarning(desk, one) ? one.EndsAtMs : one.ShopClosesAtMs;

        private static bool IsPast(MenuDesk desk) => desk.Player.Loaded && desk.Player.Progress.Session.Step == SessionStep.Finished;
        private static bool IsEarning(MenuDesk desk, EventInfo one) => Now(desk) < one.EndsAtMs;
        private static long Now(MenuDesk desk) => desk.Now.ToUnixTimeMilliseconds();

        /// <summary>After a fight the player is asked for anew. Until the answer comes counts what the menus before it knew.</summary>
        private MenuDesk Known(MenuDesk desk) => desk.Player.Loaded ? desk : _desk ?? desk;
        private bool IsOff(MenuDesk desk, string kind, string id) => Known(desk).Player.Switches.Off.Any(o => o.Kind == kind && o.Name == id);

        private IEnumerable<EventInfo> Running(MenuDesk desk) => _events.Where(e => e.StartsAtMs <= Now(desk) && Now(desk) < Ends(desk, e) && !IsOff(desk, SwitchKinds.Event, e.Id))
            .OrderBy(e => IsEarning(desk, e) ? 0 : 1).ThenBy(e => Ends(desk, e));

        private static string NameOf(MenuDesk desk, BannerInfo one)
        {
            var name = desk.Words.HasName("banner." + one.Id) ? desk.Words.Name("banner." + one.Id) : one.Featured == null ? null : Things.Name(desk.Words, one.Featured);
            return name == null ? desk.Words.Text(TextIds.Portal) : desk.Words.Text(TextIds.Summon, ("name", name));
        }

        /// <summary>The next moment at which something begins or is over, or an event is near. What is over already plans nothing.</summary>
        private void Plan(MenuDesk desk) => _next = _events.SelectMany(e => new[] { e.EndsAtMs, e.ShopClosesAtMs }).Concat(_banners.Select(b => b.EndsAtMs)).Concat(_news.Select(n => n.EndsAtMs)).Concat(desk.Config.Tables.GameEventTable.All.Select(Begins).Where(at => at < long.MaxValue).SelectMany(at => new[] { at - Near, at }))
            .Where(at => at > Now(desk)).DefaultIfEmpty(long.MaxValue).Min();

        private async Task AskAsync(MenuDesk desk, Guid player)
        {
            (_asks, _wait) = (true, Again);
            try
            {
                // Each by itself: when one part of the game is away the others still show.
                await Task.WhenAll(
                    QuietlyAsync(async () => (await desk.Server.Service<INewsService>().GetNews()).News, news => _news = news),
                    QuietlyAsync(async () => await desk.Server.Service<IShopsService>().GetEvents(), reply => (_events, _knewEvents) = (reply.Events, reply.NowMs)),
                    QuietlyAsync(async () => (await desk.Server.Service<ISummonService>().GetBanners()).Banners, banners => _banners = banners));
                if (_player != player || desk.Server.IsSignedOut) return;
                Plan(desk);
                desk.Redraw();
            }
            finally { _asks = false; }

            async Task QuietlyAsync<T>(Func<Task<T>> ask, Action<T> take)
            {
                try
                {
                    var answer = await ask();
                    if (_player == player) take(answer);
                }
                catch (RpcException) { _wait = Math.Min(_wait, Soon); }
            }
        }

        private static string[] OpenNow(MenuDesk desk) => desk.Player.Progress.Unlocks.Where(u => u.Open).Select(u => u.What.ToString()).ToArray();

        /// <summary>It counts as told.</summary>
        private bool Know(IReadOnlyCollection<string> open) => _seen.Opened(_player) is { } known && open.All(known.Contains) || _seen.Open(_player, open);

        /// <summary>
        /// The server says only what is open, so the phone remembers what it has told. The first look tells nothing: on a new phone all of it is old. What
        /// cannot be entered now, because it is switched off, waits until it can.
        /// </summary>
        private void SayWhatOpened(MenuDesk desk)
        {
            var open = OpenNow(desk);
            if (!(_seen.Opened(_player) is { } known))
            {
                Know(open);
                return;
            }
            var fresh = Opening.All.Where(o => open.Contains(o.What.ToString()) && !known.Contains(o.What.ToString()) && MenuPlaces.FindThere(o.Place) is { } place && desk.WhyNot(place) == null).Take(OpenedPopUp.Most).ToArray();
            // Written down before the player sees it: better never than twice.
            if (fresh.Length > 0 && Know(fresh.Select(o => o.What.ToString()).ToArray())) desk.Open(new OpenedPopUp(fresh));
        }
    }
}
