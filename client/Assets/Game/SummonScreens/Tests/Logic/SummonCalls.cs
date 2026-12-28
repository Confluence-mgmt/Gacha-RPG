using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Net.Tests;

namespace Game.SummonScreens.Tests
{
    /// <summary>
    /// The summon calls of the stand-in server. It decides everything, as the real one does: the screens only get to see what is in here.
    /// The numbers are made up, on purpose none of them can be worked out from another one.
    /// </summary>
    public sealed class FakeSummon
    {
        private readonly FakePlayer _player;
        private readonly List<PullRecord> _pulls = new List<PullRecord>();

        /// <param name="privacy">False: somebody else answers GetPrivacy.</param>
        public FakeSummon(FakePlayer player, bool privacy = true)
        {
            _player = player;
            var day = 86_400_000L;
            Banners = new List<BannerPage>
            {
                Page("ba_lim", SummonKind.Limited, "u01", 9 * day + 3_600_000),
                Page("ba_std", SummonKind.Standard, null, 0),
                Page("ba_gear", SummonKind.Equipment, "eq_clapper_spear", 2 * day + 60_000),
            };
            player.Server
                .Read("ISummonService/GetBanners", () => new GetBannersReply { NowMs = Now, Banners = Open.Select(b => b.Info).ToArray() })
                .Read<GetBannerRequest, BannerPage>("ISummonService/GetBanner", r => Of(r.BannerId))
                .Read<GetPullsRequest, GetPullsReply>("ISummonService/GetPulls", r =>
                {
                    var older = _pulls.Where(p => r.Before == 0 || p.Id < r.Before).OrderByDescending(p => p.Id).ToArray();
                    return new GetPullsReply { Pulls = older.Take(50).ToArray(), More = older.Length > 50 };
                })
                .Change<PullRequest, PullReply>("ISummonService/Pull", Pull)
                .Change<ChooseRequest, ChooseReply>("ISummonService/Choose", Choose);
            if (privacy) player.Server.Read("IPrivacyService/GetPrivacy", () => new PrivacyInfo { AgeAnswered = true, Doors = Door == null ? Array.Empty<DoorInfo>() : new[] { Door } });
        }

        public List<BannerPage> Banners { get; }

        /// <summary>For bought crystals. Null: the server says nothing about it.</summary>
        public DoorInfo? Door { get; set; } = new DoorInfo { Door = PrivacyDoor.PaidPull, IsOpen = true };

        /// <summary>What the next pulls bring, in order. After them: u05 of 5 stars, which is not how it really is.</summary>
        public Queue<PulledOne> Next { get; } = new Queue<PulledOne>();

        /// <summary>What happens to one, by its id.</summary>
        public Dictionary<string, ReceivedAs> How { get; } = new Dictionary<string, ReceivedAs>();

        /// <summary>The requests that brought something, each once.</summary>
        public List<PullRequest> Done { get; } = new List<PullRequest>();

        /// <summary>What every pull is refused with. Null: nothing.</summary>
        public Grpc.Core.RpcException? Refuses { get; set; }

        /// <summary>What the clock of the paper menu adds to that of the server.</summary>
        public Func<long>? Clock { get; set; }

        private long Now => Clock?.Invoke() ?? _player.Server.TimeMs;
        private IEnumerable<BannerPage> Open => Banners.Where(b => b.Info.EndsAtMs == 0 || Now < b.Info.EndsAtMs);

        /// <summary>The limited banner with one hero, as the server sends it: two lines of 5 stars, the first is him alone.</summary>
        public void OneHero()
        {
            var page = Banners[0];
            var info = page.Info;
            TierChance[] Tiers(string hero, string star5, string each, string star4) => new[]
            {
                new TierChance { Tier = SummonTier.Star5, OfBanner = true, Percent = hero, Items = new[] { new ItemChance { Id = info.Featured!, Featured = true, Percent = hero + "00" } } },
                new TierChance { Tier = SummonTier.Star5, Percent = star5, Items = new[] { "u04", "u05" }.Select(i => new ItemChance { Id = i, Percent = each }).ToArray() },
                new TierChance { Tier = SummonTier.Star4, Percent = star4, Items = new[] { new ItemChance { Id = "u02", Percent = star4 + "00" } } },
            };
            info.Next = new NextPull { Pull = 13, FeaturedSure = true, Tiers = Tiers("1.03", "6.07", "3.0350", "92.90"), LastOfMulti = Tiers("1.05", "98.95", "49.4750", "0.00") };
            (info.SureAt, info.FeaturedWithin, info.FeaturedSharePercent) = (90, 90, "100.00");
            info.StandardFromMs = new DateTimeOffset(2099, 9, 13, 4, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
            page.Rows = new[]
            {
                new ChanceRow { FromPull = 1, Each = Tiers("1.02", "6.08", "3.0400", "92.91"), LastOfMulti = Tiers("1.04", "98.96", "49.4800", "0.00") },
                new ChanceRow { FromPull = 80, Each = Tiers("7.01", "6.02", "3.0100", "86.97"), LastOfMulti = Tiers("7.06", "92.94", "46.4700", "0.00") },
                new ChanceRow { FromPull = 90, Each = Tiers("100.00", "0.00", "0.0000", "0.00"), LastOfMulti = Tiers("100.00", "0.00", "0.0000", "0.00") },
            };
        }

        public static PulledOne One(string id, SummonTier tier, bool featured = false) => new PulledOne { Id = id, Tier = tier, Featured = featured };

        /// <summary>For a list of old pulls.</summary>
        public void Pulled(int count)
        {
            for (var i = 0; i < count; i++)
                _pulls.Add(new PullRecord { Id = _pulls.Count + 1, AtMs = _player.Server.TimeMs - 3_600_000L * (count - i), BannerId = "ba_old", Result = One(i % 11 == 10 ? "u05" : "u02", i % 11 == 10 ? SummonTier.Star5 : SummonTier.Star4), Place = 1 });
        }

        private BannerPage Of(string id) => Open.FirstOrDefault(b => b.Info.Id == id) ?? throw FakeServer.Refused(ErrorCodes.NotFound);

        private PullReply Pull(PullRequest request)
        {
            if (Refuses != null) throw Refuses;
            var page = Of(request.BannerId);
            var info = page.Info;
            if (request.Version != info.Version) throw FakeServer.Refused(SummonErrorCodes.BannerChanged);
            if (request.SeenPulls != info.Counters.Pulls) throw FakeServer.Refused(SummonErrorCodes.CountersMoved);
            var price = request.Multi ? info.PriceMulti : info.PriceSingle;
            if (Door?.IsOpen != true && price > Math.Min(1000, _player.Wallet["crystals"])) throw FakeServer.Refused(PrivacyErrorCodes.NotForThisAccount);
            _player.Pay(new ItemCount { Item = "crystals", Count = price });
            var pulls = Enumerable.Range(0, request.Multi ? info.MultiCount : 1).Select(_ => Next.Count > 0 ? Next.Dequeue() : One("u05", SummonTier.Star5)).ToArray();
            var lines = pulls.Select(Give).ToArray();
            Done.Add(request);
            info.Counters = new PullCounters { SinceBest = info.Counters.SinceBest + pulls.Length, Pulls = info.Counters.Pulls + pulls.Length };
            foreach (var p in pulls) _pulls.Add(new PullRecord { Id = _pulls.Count + 1, AtMs = Now, BannerId = info.Id, Result = p });
            return new PullReply { Pulls = pulls, Received = new Received { Lines = lines, Balances = _player.Now(Array.Empty<string>()) }, Counters = info.Counters };
        }

        private ReceivedLine Give(PulledOne one)
        {
            var how = How.TryGetValue(one.Id, out var as_) ? as_ : one.Id.StartsWith("eq_", StringComparison.Ordinal) ? ReceivedAs.Item : ReceivedAs.Unit;
            var line = new ReceivedLine { As = how, Id = one.Id, Count = 1 };
            if (how == ReceivedAs.Unit) _player.Units.Add(line.Unit = FakePlayer.Unit(500 + _player.Units.Count, one.Id, (int)one.Tier, 1));
            if (how == ReceivedAs.Item) _player.Items.Add(line.Item = new ItemInfo { Id = 500 + _player.Items.Count, Item = one.Id, Level = 1 });
            if (how == ReceivedAs.UnitInMail) line.MailId = 77;
            return line;
        }

        private ChooseReply Choose(ChooseRequest request)
        {
            var info = Of(request.BannerId).Info;
            if (info.Choice.Taken) throw FakeServer.Refused(SummonErrorCodes.ChoiceTaken);
            if (!info.Choice.Ready) throw FakeServer.Refused(SummonErrorCodes.ChoiceTooEarly);
            info.Choice = new ChoiceInfo { After = info.Choice.After, Taken = true };
            return new ChooseReply { Received = new Received { Lines = new[] { Give(One(request.Id, SummonTier.Ascended)) }, Balances = _player.Now(Array.Empty<string>()) } };
        }

        private BannerPage Page(string id, SummonKind kind, string? featured, long lasts)
        {
            var gear = kind == SummonKind.Equipment;
            var others = gear ? new[] { "eq_storm_glass", "eq_mending_chime" } : new[] { "u04", "u05" };
            TierChance[] Tiers(string best, string bestEach, string rest) => new[]
            {
                new TierChance { Tier = gear ? SummonTier.Star5 : SummonTier.Ascended, Percent = best, Items = (featured == null ? others : others.Prepend(featured)).Select(i => new ItemChance { Id = i, Featured = i == featured, Percent = bestEach }).ToArray() },
                new TierChance { Tier = SummonTier.Star4, Percent = rest, Items = new[] { new ItemChance { Id = gear ? "eq_worn_storm_glass" : "u02", Percent = rest + "00" } } },
            };
            var standard = kind == SummonKind.Standard;
            return new BannerPage
            {
                NowMs = _player.Server.TimeMs,
                Info = new BannerInfo
                {
                    Id = id,
                    Version = id + "-v3",
                    Kind = kind,
                    Featured = featured,
                    EndsAtMs = lasts == 0 ? 0 : _player.Server.TimeMs + lasts,
                    PriceSingle = 7,
                    PriceMulti = 64,
                    MultiCount = 11,
                    Counters = new PullCounters { SinceBest = 12, Pulls = 31 },
                    Next = new NextPull { Pull = 13, Tiers = Tiers("1.63", "0.4107", "93.37"), LastOfMulti = Tiers("2.71", "0.6821", "11.28") },
                    SureAt = standard ? 0 : 73,
                    FeaturedWithin = featured == null ? 0 : 146,
                    FeaturedSharePercent = featured == null ? "" : "51.30",
                    Choice = new ChoiceInfo { After = standard ? 60 : 0 },
                },
                Rows = new[]
                {
                    new ChanceRow { FromPull = 1, Each = Tiers("1.64", "0.4119", "93.36"), LastOfMulti = Tiers("2.72", "0.6833", "11.27") },
                    new ChanceRow { FromPull = 61, Each = Tiers("7.44", "1.9042", "87.56"), LastOfMulti = Tiers("8.19", "2.0050", "10.02") },
                },
            };
        }
    }
}
