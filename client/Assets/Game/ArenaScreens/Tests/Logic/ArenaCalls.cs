using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Sim;
using Game.Sim.FromConfig;
using GameConfig = Game.Config.GameConfig;

namespace Game.ArenaScreens.Tests
{
    /// <summary>The Arena as the real server tells it, with made-up opponents. It plays each fight again from the taps. A test changes what it needs.</summary>
    public sealed class ArenaCalls
    {
        /// <summary>Whoever a player can meet: nobody without a drawing is in a pool.</summary>
        private string[] Drawn => _config.Tables.UnitTable.All.Select(u => u.Id).Where(u => Menu.HeroArt.Painted.Contains(u)).ToArray();

        private readonly FakePlayer _player;
        private readonly GameConfig _config;

        public ArenaCalls(FakePlayer player, GameConfig config)
        {
            (_player, _config) = (player, config);
            var rules = config.Arena!.Rules;
            Info = new ArenaInfo
            {
                NowMs = Now,
                SeasonEndsAtMs = Now + 12 * 86_400_000L,
                League = ArenaLeague.Fighter,
                Rank = "e",
                Badges = 4,
                BadgesNeeded = 5,
                SeasonWins = 3,
                SeasonWinsNeeded = 5,
                Tries = 4,
                TriesCap = rules.StoredTries,
                NextTryAtMs = Now + 1_200_000,
                Defense = new long[] { 101, 102, 104 },
                DefensePower = 64_200,
            };
            List();
            player.Server
                .Change<OpenArenaRequest, ArenaReply>("IArenaService/OpenArena", r =>
                {
                    Opened.Add(r.RequestId);
                    if (OpenRefused is { } code)
                    {
                        if (code == ErrorCodes.RequestIdReused) OpenRefused = null; // that is about this one id
                        throw FakeServer.Refused(code);
                    }
                    return Reply();
                })
                .Change<SetDefenseRequest, ArenaReply>("IArenaService/SetDefense", r =>
                {
                    Defended.Add(r);
                    (Info.Defense, Info.DefensePower) = (r.Units, 70_000);
                    if (Info.Refused == ArenaErrorCodes.NoDefense) Info.Refused = null;
                    return Reply();
                })
                .Change<FindOpponentsRequest, ArenaReply>("IArenaService/FindOpponents", _ =>
                {
                    Found++;
                    List();
                    Info.NewListAtMs = Now + rules.ListRestMs;
                    return Reply();
                })
                .Change<StartArenaRequest, ArenaFightInfo>("IArenaService/StartArena", Start)
                .Read("IArenaService/GetArenaFight", () => new GetArenaFightReply { Fight = Fight })
                .Change<FinishArenaRequest, ArenaFightReply>("IArenaService/FinishArena", Finish)
                .Change<GiveUpArenaRequest, ArenaFightReply>("IArenaService/GiveUpArena", r =>
                {
                    if (Fight?.Token != r.Token) throw No(ArenaErrorCodes.FightOver);
                    return End(ArenaResult.Lost);
                });
        }

        private long Now => _player.Server.TimeMs;

        public ArenaInfo Info { get; set; }
        public ArenaExpired? Expired { get; set; }
        public ArenaFightInfo? Fight { get; set; }

        /// <summary>Of each opponent. With few the player wins at once.</summary>
        public long Health { get; set; } = 3000;

        public long Attack { get; set; } = 100;

        /// <summary>Codes of ArenaErrorCodes: it refuses.</summary>
        public string? OpenRefused { get; set; }
        public string? StartRefused { get; set; }
        public string? FinishRefused { get; set; }

        /// <summary>After one RequestIdReused.</summary>
        public string? FinishRefusedNext { get; set; }

        /// <summary>Instead of what the server finds out by itself.</summary>
        public ArenaResult? Says { get; set; }

        /// <summary>Another fight than the one that it names, as with an app that is too old.</summary>
        public bool PlaysAnother { get; set; }

        /// <summary>As in QuestCalls.</summary>
        public int SimVersion { get; set; } = SimInfo.Version;

        public List<Guid> Opened { get; } = new List<Guid>();
        public List<SetDefenseRequest> Defended { get; } = new List<SetDefenseRequest>();
        public List<StartArenaRequest> Started { get; } = new List<StartArenaRequest>();
        public List<FinishArenaRequest> Finished { get; } = new List<FinishArenaRequest>();
        public int Found { get; private set; }

        public void List() => Info.Opponents = Enumerable.Range(0, _config.Arena!.Rules.ListSize).Select(i => new ArenaOpponent
        {
            Id = Guid.NewGuid(),
            House = i == 4 ? "house_1" : null,
            Power = 61_300 + 2_750 * i,
            Units = Enumerable.Range(0, 4).Select(u => Drawn[(3 * i + u) % Drawn.Length]).ToArray(),
        }).ToArray();

        /// <summary>Whichever question comes next settles the fight that ran out.</summary>
        private ArenaReply Reply()
        {
            var expired = Expired;
            Expired = null;
            return new ArenaReply { Now = Info, Expired = expired };
        }

        private Exception No(string code) => FakeServer.Refused(code, ArenaRefused.Trailer, new ArenaRefused { Now = Info });

        private ArenaFightInfo Start(StartArenaRequest request)
        {
            Started.Add(request);
            if (request.SimVersion != SimVersion) throw No(ErrorCodes.UpdateNeeded);
            if (StartRefused != null) throw No(StartRefused);
            if (Fight != null) throw No(ArenaErrorCodes.FightOpen);
            var against = Info.Opponents.SingleOrDefault(o => o.Id == request.OpponentId) ?? throw No(ArenaErrorCodes.NotOffered);
            var mine = QuestCalls.Make(_config, new StartBattleRequest { Stage = _config.Tables.StageTable.All[0].Id, Units = request.Units, Auto = request.Auto }, _player.Units, 0).Units;
            var theirs = against.Units.Select((unit, place) => new BattleUnit
            {
                Unit = unit,
                Tier = 3,
                MaxHealth = Health,
                Attack = Attack,
                Defense = 100,
                UnitSlot = place,
                Items = new string?[3],
                Worn = new BattleItem?[3],
            }).ToArray();
            const ulong seed = 91;
            var (rules, setup) = ArenaSetup.Make(_config, mine.Select(QuestFight.ToSim).ToArray(), theirs.Select(QuestFight.ToSim).ToArray(), 10_000, 8_000);
            var length = _config.Arena!.Rules.FightMs;
            Info.Tries--;
            Info.Opponents = Array.Empty<ArenaOpponent>();
            (Info.FightEndsAtMs, Info.Refused) = (Now + length, ArenaErrorCodes.FightOpen);
            Fight = new ArenaFightInfo
            {
                Token = Guid.NewGuid(),
                Seed = seed,
                ConfigHash = request.ConfigHash,
                Mine = mine,
                Theirs = theirs,
                DamageBp = 10_000,
                HealingBp = 8_000,
                StartHash = BattleFingerprint.Of(rules, setup, PlaysAnother ? seed + 1 : seed),
                FinishWithinMs = length,
                Against = against,
                Now = Info,
            };
            return Fight;
        }

        private ArenaFightReply Finish(FinishArenaRequest request)
        {
            Finished.Add(request);
            if (FinishRefused is { } code)
            {
                if (code == ErrorCodes.RequestIdReused) (FinishRefused, FinishRefusedNext) = (FinishRefusedNext, null); // that is about this one id
                throw No(code);
            }
            if (Fight?.Token != request.Token) throw No(ArenaErrorCodes.FightOver);
            return End(Says ?? Replay(Fight, request));
        }

        /// <summary>What a win brings. Null: medals.</summary>
        public (string, long)[]? Gives { get; set; }

        private ArenaFightReply End(ArenaResult result)
        {
            var against = Fight!.Against;
            (Fight, Info.FightEndsAtMs, Info.Refused) = (null, null, null);
            var reply = new ArenaFightReply { Result = result, Now = Info };
            if (result == ArenaResult.NotCounted) Info.Tries++;
            if (Info.League == ArenaLeague.Master && result != ArenaResult.NotCounted) reply.RatingMoved = result == ArenaResult.Won ? 16 : -16;
            Info.Rating += reply.RatingMoved;
            if (result != ArenaResult.Won) return reply;
            Info.SeasonWins++;
            if (Info.League == ArenaLeague.Fighter && ++Info.Badges == Info.BadgesNeeded) (Info.Rank, Info.Badges) = ("d", 0);
            reply.Received = _player.Got(FakePlayer.Goods(Gives ?? new[] { (ArenaPlaces.Medal, against.House != null ? 4L : 5) }));
            return reply;
        }

        private ArenaResult Replay(ArenaFightInfo info, FinishArenaRequest request)
        {
            var (rules, setup) = ArenaSetup.Make(_config, info.Mine.Select(QuestFight.ToSim).ToArray(), info.Theirs.Select(QuestFight.ToSim).ToArray(), info.DamageBp, info.HealingBp);
            var sim = Battle.Create(rules, setup, info.Seed);
            var next = 0;
            while (sim.State.Outcome == BattleOutcome.Running)
            {
                var now = new List<BattleInput>();
                for (; next < request.Taps.Length && request.Taps[next].Tick == sim.State.Tick + 1; next++)
                    now.Add(new BattleInput(request.Taps[next].Tick, 0, request.Taps[next].UnitSlot, (InputAction)request.Taps[next].Action, request.Taps[next].Target));
                sim.Step(now.ToArray());
            }
            var won = sim.State.Outcome == BattleOutcome.Victory;
            return sim.StateHash() != request.EndHash || sim.State.Tick != request.Ticks || won != request.Won ? ArenaResult.Differs : won ? ArenaResult.Won : ArenaResult.Lost;
        }
    }
}
