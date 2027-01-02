using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;

namespace Game.Net.Tests
{
    /// <summary>
    /// A player that is well on his way, behind the calls that every screen of the menus makes. A test changes what it needs, before
    /// or in the middle. A feature adds its own calls in the same way, from its own test folder:
    /// <code>internal static FakePlayer WithQuests(this FakePlayer player) { player.Server.Read("IProgressService/...", ...); return player; }</code>
    /// </summary>
    public sealed class FakePlayer
    {
        public FakePlayer(FakeServer server)
        {
            Server = server;
            Energy = new EnergyInfo { Points = 12, Cap = 119, MsForOnePoint = 180_000, NextPointAtMs = server.TimeMs + 101_000, RefillPoints = 119, RefillPrice = Goods(("crystals", 50)), RefillsLeft = 3, Offer = "offer-1" };
            Units = new List<UnitInfo> { Unit(101, "u01", 4, 88), Unit(102, "u02", 4, 74), Unit(104, "u04", 3, 61), Unit(105, "u05", 2, 40) };
            Teams = new List<TeamInfo> { new TeamInfo { Number = 1, Units = new long[] { 101, 102, 0, 104 } } };
            Missions = new List<MissionInfo>
            {
                Mission("stage_won_daily", MissionRepeat.Daily, 3, 3, ("gold", 5000)),
                Mission("summoned_daily", MissionRepeat.Daily, 0, 1, ("crystals", 20)),
                Mission("login_weekly", MissionRepeat.Weekly, 7, 7, ("xp_big", 5)),
                Mission("story_first", MissionRepeat.Once, 1, 10, ("dupe_token", 1)),
            };
            Mail = new List<MailInfo>
            {
                Letter(9, "Admin.Gift", ("gold", 10_000)),
                Letter(8, "Shops.Leftovers", ("event_shell", 40)),
                Letter(7, "Summon.Pull", ("u08", 1)),
            };
            server.Daily = Daily;
            server
                .Read("IWalletService/GetWallet", All)
                .Read("IPlayerNameService/GetMyName", () => Name)
                .Read("IRanksService/GetRank", () => new RankInfo { Now = Rank, LastRank = 100 })
                .Read("ISwitchesService/GetSwitches", () => new GetSwitchesReply { NowMs = server.TimeMs, Maintenance = Maintenance, Off = Off.ToArray() })
                .Read("IPlayerService/GetConfigVersion", () => new GetConfigVersionReply { Version = 1, ContentHash = ConfigHash })
                .Read("IBoxService/GetBox", () => new GetBoxReply { Units = Units.ToArray(), Items = Items.ToArray(), Teams = Teams.ToArray(), UnitPlaces = UnitPlaces, ItemPlaces = ItemPlaces, MailWaiting = Mail.Count })
                .Read<GetMailRequest, GetMailReply>("IBoxService/GetMail", MailFrom)
                .Change<ClaimMailRequest, ClaimMailReply>("IBoxService/ClaimMail", ClaimMail)
                .Read("IProgressService/GetProgress", () => Progress)
                .Change<OpenProgressRequest, ProgressReply>("IProgressService/Open", _ => new ProgressReply { Received = Got(), Progress = Progress })
                .Read<GetGrowthRequest, GrowthInfo>("IGrowthService/GetGrowth", r => Growth(Units.Single(u => u.Id == r.UnitId)))
                .Read("IDailyService/GetDaily", Daily)
                .Change<ClaimMissionRequest, DailyReply>("IDailyService/ClaimMission", r => Claim(Missions.Where(m => m.Id == r.Mission && m.State == MissionProgress.Ready).Take(1).ToArray()))
                .Change<ClaimAllMissionsRequest, DailyReply>("IDailyService/ClaimAllMissions", r => Claim(Missions.Where(m => m.State == MissionProgress.Ready && (r.Missions == null || r.Missions.Contains(m.Id))).ToArray()))
                .Change<BuyEnergyRequest, DailyReply>("IDailyService/BuyEnergy", BuyEnergy);
        }

        public FakeServer Server { get; }

        /// <summary>The config that the server plays with.</summary>
        public string ConfigHash { get; set; } = new string('a', 64);

        /// <summary>So many fit into the box.</summary>
        public int UnitPlaces { get; set; } = 1000;
        public int ItemPlaces { get; set; } = 1000;

        /// <summary>Crystals are 1000 free ones and the rest paid.</summary>
        public Dictionary<string, long> Wallet { get; } = new Dictionary<string, long>
        {
            ["crystals"] = 1460,
            ["gold"] = 184_250,
            ["xp_big"] = 34,
            ["xp_fire"] = 7,
            ["break_stone"] = 3,
            ["boost_atk"] = 12,
            ["dupe_token"] = 5,
            ["enhance_small"] = 220,
        };

        /// <summary>None yet. NameCalls (PlayerNameScreen) chooses one.</summary>
        public MyNameReply Name { get; set; } = new MyNameReply { Tag = 999_999 };

        public RankProgress Rank { get; set; } = new RankProgress { Rank = 42, Xp = 5030, Need = 8120 };
        public EnergyInfo Energy { get; set; }

        /// <summary>When the day of the game ends. Null: a few hours after each question.</summary>
        public long? DayEndsAtMs { get; set; }
        public List<UnitInfo> Units { get; }

        /// <summary>What the server says about a unit that grows. The screens of the units bring one that knows prices (FakeGrowth).</summary>
        public Func<UnitInfo, GrowthInfo> Growth { get; set; } = u => new GrowthInfo { Unit = u, Stats = new StatsInfo { Hp = 6200, Atk = 4100, Def = 2300 }, LevelCap = 120 };
        public List<ItemInfo> Items { get; } = new List<ItemInfo>();
        public List<TeamInfo> Teams { get; }
        public List<MissionInfo> Missions { get; }
        public List<MailInfo> Mail { get; }
        public List<SwitchedOff> Off { get; } = new List<SwitchedOff>();
        public SwitchedOff? Maintenance { get; set; }
        public LoginInfo Login { get; set; } = new LoginInfo();

        /// <summary>Mail whose content finds no room.</summary>
        public HashSet<long> NoRoom { get; } = new HashSet<long>();

        public ProgressInfo Progress { get; set; } = new ProgressInfo
        {
            Session = new FirstSessionInfo { Step = SessionStep.Finished },
            Unlocks = ((Unlock[])Enum.GetValues(typeof(Unlock))).Select(u => new UnlockInfo { What = u, Open = true, Chapter = 1 }).ToArray(),
        };

        public static ItemCount[] Goods(params (string Item, long Count)[] goods) => goods.Select(g => new ItemCount { Item = g.Item, Count = g.Count }).ToArray();

        public static UnitInfo Unit(long id, string unit, int tier, int level) => new UnitInfo { Id = id, Unit = unit, Tier = tier, Level = level, Luck = 20 };

        public static MissionInfo Mission(string id, MissionRepeat repeat, int done, int goal, params (string, long)[] rewards) =>
            new MissionInfo { Id = id, Repeat = repeat, Done = done, Goal = goal, State = done >= goal ? MissionProgress.Ready : MissionProgress.Open, Rewards = Goods(rewards) };

        public MailInfo Letter(long id, string reason, params (string Id, long Count)[] things) => new MailInfo
        {
            Id = id,
            Reason = reason,
            SentAtMs = Server.TimeMs - 3_600_000 * (10 - id),
            Things = things.Select(t => new MailThing { Kind = IsUnit(t.Id) ? ReceivedAs.Unit : ReceivedAs.Goods, Id = t.Id, Count = t.Count }).ToArray(),
        };

        /// <summary>Gives it, as every call of the server that gives something does.</summary>
        public Received Got(params ItemCount[] goods)
        {
            var lines = new List<ReceivedLine>();
            foreach (var g in goods)
            {
                if (IsUnit(g.Item))
                {
                    var unit = Unit(200 + Units.Count, g.Item, 2, 1);
                    Units.Add(unit);
                    lines.Add(new ReceivedLine { As = ReceivedAs.Unit, Id = g.Item, Count = 1, Unit = unit });
                    continue;
                }
                Wallet[g.Item] = Wallet.GetValueOrDefault(g.Item) + g.Count;
                lines.Add(new ReceivedLine { As = ReceivedAs.Goods, Id = g.Item, Count = g.Count });
            }
            return new Received { Lines = lines.ToArray(), Balances = Now(goods.Select(g => g.Item)) };
        }

        /// <summary>Takes it, or refuses as the real one does.</summary>
        public void Pay(params ItemCount[] price)
        {
            if (price.Any(p => Wallet.GetValueOrDefault(p.Item) < p.Count)) throw FakeServer.Refused(WalletErrorCodes.NotEnough);
            foreach (var p in price) Wallet[p.Item] -= p.Count;
        }

        /// <summary>So many of the crystals are free ones, and the others are bought.</summary>
        public long MostFree { get; set; } = 1000;

        /// <summary>After a refund. The crystals of the wallet are 0 then, as on the real server.</summary>
        public long CrystalsOwed { get; set; }

        /// <summary>How much there is now of some things. The crystals are always there.</summary>
        public Balances Now(IEnumerable<string> items)
        {
            var crystals = Wallet.GetValueOrDefault("crystals");
            return new Balances
            {
                CrystalsFree = Math.Min(MostFree, crystals),
                CrystalsPaid = Math.Max(0, crystals - MostFree),
                CrystalsOwed = CrystalsOwed,
                Items = items.Where(i => i != "crystals" && Wallet.ContainsKey(i)).Distinct().Select(i => new ItemCount { Item = i, Count = Wallet[i] }).ToArray(),
            };
        }

        private Balances All() => Now(Wallet.Keys);

        private DailyInfo Daily() => new DailyInfo { ServerTimeMs = Server.TimeMs, DayEndsAtMs = DayEndsAtMs ?? Server.TimeMs + 20_000_000, Energy = Energy, Login = Login, Missions = Missions.ToArray() };

        private GetMailReply MailFrom(GetMailRequest request)
        {
            const int page = 20;
            var older = Mail.Where(m => request.Before == 0 || m.Id < request.Before).OrderByDescending(m => m.Id).ToArray();
            return new GetMailReply { Mail = older.Take(page).ToArray(), More = older.Length > page };
        }

        private ClaimMailReply ClaimMail(ClaimMailRequest request)
        {
            var left = new List<MailLeft>();
            var things = new List<ItemCount>();
            foreach (var id in request.MailIds)
            {
                var mail = Mail.SingleOrDefault(m => m.Id == id);
                if (mail == null || NoRoom.Contains(id))
                {
                    left.Add(new MailLeft { MailId = id, Why = mail == null ? BoxErrorCodes.MailClaimed : BoxErrorCodes.Full });
                    continue;
                }
                Mail.Remove(mail);
                things.AddRange(mail.Things.Select(t => new ItemCount { Item = t.Id, Count = t.Count }));
            }
            return new ClaimMailReply { Received = Got(things.ToArray()), Left = left.ToArray() };
        }

        private DailyReply Claim(MissionInfo[] missions)
        {
            if (missions.Length == 0) throw FakeServer.Refused(DailyErrorCodes.NothingToClaim);
            foreach (var m in missions) m.State = MissionProgress.Claimed;
            return new DailyReply { Received = Got(missions.SelectMany(m => m.Rewards).ToArray()), Daily = Daily() };
        }

        private DailyReply BuyEnergy(BuyEnergyRequest request)
        {
            if (request.Offer != Energy.Offer) throw FakeServer.Refused(DailyErrorCodes.OfferChanged);
            if (Energy.RefillsLeft == 0) throw FakeServer.Refused(DailyErrorCodes.RefillLimit);
            Pay(Energy.RefillPrice);
            Energy.Points += Energy.RefillPoints;
            Energy.RefillsLeft--;
            Energy.NextPointAtMs = 0;
            return new DailyReply { Received = Got(), Daily = Daily() };
        }

        private static bool IsUnit(string id) => id.Length == 3 && id[0] == 'u' && char.IsDigit(id[1]);
    }
}
