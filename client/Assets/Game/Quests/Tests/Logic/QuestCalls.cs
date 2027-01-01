using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Net.Tests;
using Game.Sim.FromConfig;
using GameConfig = Game.Config.GameConfig;

namespace Game.Quests.Tests
{
    /// <summary>
    /// A server that knows the quests: chapter 1 won but for one goal, its first Hard stage open, chapter 2 won up to its third stage.
    /// It begins battles as the real one does, with the same config, dice and fingerprint. A test changes what it needs.
    /// </summary>
    public sealed class QuestCalls
    {
        public const string Next = "s2_4", Hard = "h1_1", Giant = "fire_giant_advanced";

        private readonly FakePlayer _player;
        private readonly GameConfig _config;

        public QuestCalls(FakePlayer player, GameConfig config)
        {
            (_player, _config) = (player, config);
            var progress = player.Progress;
            progress.Stages = config.Tables.StageTable.All.Where(s => s.Story != null && (s.Story.Chapter == 1 && s.Story.HardOf == null || s.Story.Chapter == 2 && s.Story.HardOf == null && s.Story.Number <= 4 || s.Id == Hard))
                .Select(s => Open(s, s.Id != Next && s.Id != Hard)).ToArray();
            progress.Stages.Single(s => s.Id == "s1_3").Goals[2].Done = false;
            progress.Next = new NextInfo { Kind = NextKind.Story, Stage = Next };
            progress.Daily = config.Tables.StageTable.All.Where(s => s.Daily != null && (s.Daily.Element == null || s.Daily.Element == Element.Fire))
                .Select(s => new DailyStageInfo { Id = s.Id, Element = s.Daily!.Element?.ToString().ToLowerInvariant() }).ToArray();
            progress.DailyEndsAtMs = player.Server.TimeMs + 7_300_000;
            Events = new List<EventInfo>
            {
                new EventInfo { Id = "ev_market_01", Kind = EventKind.Collection, Earning = true, EndsAtMs = player.Server.TimeMs + 13 * 86_400_000L + 60_000, ShopClosesAtMs = player.Server.TimeMs + 20 * 86_400_000L, Shop = "sh_market", Currency = "market_bell", Held = 140, CurrencyPerEnergy = 1 },
                new EventInfo
                {
                    Id = "ev_test", Kind = EventKind.Unit, Earning = true, EndsAtMs = player.Server.TimeMs + 6 * 86_400_000L + 60_000, ShopClosesAtMs = player.Server.TimeMs + 9 * 86_400_000L + 60_000, Shop = "sh_market", Currency = "market_bell", Unit = "u08",
                    Stages = new[] { new EventStageInfo { Stage = "d_xp_1", Currency = 5 }, new EventStageInfo { Stage = Giant, Currency = 40, CoopBoss = true } },
                },
            };
            player.Server
                .Read("IShopsService/GetEvents", () => new GetEventsReply { NowMs = player.Server.TimeMs, Events = Events.ToArray() })
                .Read<GetStageDropsRequest, StageDropsPage>("IDropService/GetStageDrops", Drops)
                .Read("IBattleService/GetOpenBattle", () => new GetOpenBattleReply { Battle = Battle })
                .Change<StartBattleRequest, BattleInfo>("IBattleService/StartBattle", Start)
                .Change<GiveUpBattleRequest, GiveUpBattleReply>("IBattleService/GiveUpBattle", GiveUp);
        }

        public List<EventInfo> Events { get; }

        /// <summary>The one that is open.</summary>
        public BattleInfo? Battle { get; set; }

        public List<StartBattleRequest> Started { get; } = new List<StartBattleRequest>();

        /// <summary>The rules of the fight that the server has. Another number: it was updated, and this app was not.</summary>
        public int SimVersion { get; set; } = Sim.SimInfo.Version;

        /// <summary>An older one that the next start finds and ends.</summary>
        public ClosedBattle? Old { get; set; }

        /// <summary>A code: StartBattle says no.</summary>
        public string? Refuses { get; set; }

        /// <summary>What giving up brings back. Null: what the battle cost.</summary>
        public int? Back { get; set; }

        /// <summary>The config that the server plays with.</summary>
        public string Config { get; set; } = new string('a', 64);

        /// <summary>What GetStageDrops answers may be changed here.</summary>
        public Action<StageDropsPage> Drop { get; set; } = _ => { };

        /// <summary>Another version of the game than the app has.</summary>
        public ulong Off { get; set; }

        /// <summary>What each unit has. With very little the fight is lost.</summary>
        public long Health { get; set; } = 20_000;

        private static StageInfo Open(Stage stage, bool won) => new StageInfo
        {
            Id = stage.Id,
            Chapter = stage.Story!.Chapter,
            HardOf = stage.Story.HardOf,
            Won = won,
            Goals = stage.Story.Goals.Select(g => new StageGoalInfo { Id = g.Id, Done = won, Rewards = g.Gets.Select(r => new ItemCount { Item = r.Id!, Count = r.Count }).ToArray() }).ToArray(),
        };

        private StageDropsPage Drops(GetStageDropsRequest request)
        {
            var page = Page(request);
            Drop(page);
            return page;
        }

        private static StageDropsPage Page(GetStageDropsRequest request) => new StageDropsPage
        {
            StageId = request.StageId,
            Tables = new[]
            {
                new ShownDrops { Lines = new[] { Line(DropKind.Currency, "gold", 800, 10_000, "100.00") } },
                new ShownDrops { Lines = new[] { Line(DropKind.Equipment, "eq_yoke_hammer", 1, 250, "2.50", true), Line(DropKind.Material, "xp_big", 2, 4000, "40.00"), Line(DropKind.Nothing, "", 0, 5750, "57.50") } },
            },
            Luck = new ShownDrops { Lines = new[] { Line(DropKind.Material, "enhance_small", 3, 10_000, "100.00") } },
            MainAfterClears = 30,
            ClearsWithoutMain = 4,
        };

        private static ShownDrop Line(DropKind kind, string id, int count, int chance, string percent, bool main = false) =>
            new ShownDrop { Thing = new DropThing { Kind = kind, Id = id, Count = count }, ChanceBp = chance, Percent = percent, Main = main };

        private BattleInfo Start(StartBattleRequest request)
        {
            Started.Add(request);
            if (Refuses != null) throw FakeServer.Refused(Refuses);
            if (request.SimVersion != SimVersion) throw FakeServer.Refused(ErrorCodes.UpdateNeeded);
            if (Battle != null) throw FakeServer.Refused(BattleErrorCodes.StillOpen);
            if (request.ConfigHash != Config) throw FakeServer.Refused(BattleErrorCodes.OtherConfig);
            var stage = _config.Tables.StageTable.FindById(request.Stage);
            // In the first week of a player the story takes nothing.
            var cost = stage.Story != null && _player.Energy.StoryFreeUntilMs > _player.Server.TimeMs ? 0 : stage.Energy;
            if (_player.Energy.Points < cost) throw FakeServer.Refused(DailyErrorCodes.NotEnoughEnergy);
            _player.Energy.Points -= cost;
            Battle = Make(_config, request, _player.Units, cost, Health);
            Battle.StartHash += Off;
            Battle.Energy = _player.Energy;
            (Battle.Closed, Old) = (Old, null);
            return Battle;
        }

        private GiveUpBattleReply GiveUp(GiveUpBattleRequest request)
        {
            if (Battle?.Token != request.Token) throw FakeServer.Refused(BattleErrorCodes.Over);
            var back = Back ?? Battle.CostBack;
            _player.Energy.Points += back;
            Battle = null;
            return new GiveUpBattleReply { CostBack = back, Energy = _player.Energy };
        }

        /// <summary>As the server makes it, but with plain numbers for the units.</summary>
        public static BattleInfo Make(GameConfig config, StartBattleRequest request, IEnumerable<UnitInfo> box, int cost, long health = 20_000)
        {
            var units = request.Units.Select((id, place) =>
            {
                var unit = box.Single(u => u.Id == id);
                return new BattleUnit
                {
                    Id = id,
                    Unit = unit.Unit,
                    Tier = unit.Tier,
                    MaxHealth = health + place,
                    Attack = 4000,
                    Defense = 2000,
                    UnitSlot = place,
                    Luck = unit.Luck,
                    Items = new string?[3],
                    Worn = new BattleItem?[3],
                    Auto = place < request.Auto.Length ? request.Auto[place] : null,
                };
            }).ToArray();
            const ulong seed = 77;
            return new BattleInfo
            {
                Token = Guid.NewGuid(),
                Stage = request.Stage,
                Seed = seed,
                ConfigHash = request.ConfigHash,
                Units = units,
                FinishWithinMs = 3_600_000,
                CostBack = cost,
                StartHash = BattleFingerprint.Of(RulesFromConfig.Make(config), SetupFromConfig.Make(config, request.Stage, units.Select(QuestFight.ToSim).ToArray()), seed),
            };
        }
    }
}
