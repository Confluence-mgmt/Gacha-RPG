using System;
using Game.Contracts;
using Game.Net.Tests;

namespace Game.Home.Tests
{
    /// <summary>An ordinary day for the pictures of Home: two news, one event that runs, a raid, a next stage. Without it nobody sees banner and card, and nobody can judge them.</summary>
    internal static class HomeDay
    {
        public const long Day = 86_400_000;
        public const string Event = "ev_rope_01", Stage = "s2_4";

        public static FakePlayer WithADay(this FakePlayer player)
        {
            var server = player.Server;
            player.Progress.Next = new NextInfo { Kind = NextKind.Story, Stage = Stage };
            server
                .Read("INewsService/GetNews", () => new GetNewsReply { NowMs = server.TimeMs, News = new[] { Story(server, "arena", "champions", "arena", "Test your team in the Arena"), Story(server, "raid", "giant", "raid", "Another raid boss each week") } })
                .Read("IShopsService/GetEvents", () => new GetEventsReply
                {
                    NowMs = server.TimeMs,
                    Events = new[] { new EventInfo { Id = Event, Kind = EventKind.Collection, StartsAtMs = server.TimeMs - Day, EndsAtMs = server.TimeMs + 5 * Day + 60_000, ShopClosesAtMs = server.TimeMs + 12 * Day, Earning = true, Shop = "sh_rope", Currency = "rope_strand", CurrencyPerEnergy = 1, LeftoverGold = 50, Held = 340 } },
                });
            return player.WithARaid();
        }

        public static FakePlayer WithARaid(this FakePlayer player, Func<WeeklyRaidInfo>? raid = null)
        {
            player.Server.Read("IWeeklyRaidService/GetWeeklyRaid", raid ?? (() => new WeeklyRaidInfo { Boss = "rb_1", EndsAtMs = player.Server.TimeMs + 3 * Day + 60_000, FullWinsLeft = 3, FullWinsPerWeek = 5 }));
            return player;
        }

        private static NewsInfo Story(FakeServer server, string id, string picture, string place, string title) =>
            new NewsInfo { Id = id, Kind = "new", Picture = picture, Place = place, Title = title, Text = title, StartsAtMs = server.TimeMs - Day, EndsAtMs = server.TimeMs + 14 * Day + 60_000 };
    }
}
