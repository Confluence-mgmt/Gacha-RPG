using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Contracts;
using Game.Quests;
using Game.Sim;
using GameConfig = Game.Config.GameConfig;

namespace Game.RoomScreens.Tests
{
    /// <summary>The fight of a room as the real server runs it (LiveRoom and RaidFight), in small: the same sim, news every third tick, a hash each second, and taps that may not be late.</summary>
    public sealed class FakeFight
    {
        private const int EveryTicks = 3, MostLag = SimInfo.TicksPerSecond, AtOnce = 10;

        private sealed class Nobody : IFightSource
        {
            public int Tick => 0;
            public IReadOnlyList<BattleInput> Inputs => Array.Empty<BattleInput>();
            public ulong? HashAfter(int tick) => null;
            public void Begins(Fight fight) { }
            public void Press(BattleInput input) { }
            public void Pass(float seconds) { }
            public void Differs(int tick) { }
        }

        private readonly RoomFightInfo _info;
        private readonly Battle _battle;
        private readonly List<RoomInput> _log = new List<RoomInput>();
        private readonly List<BattleInput> _next = new List<BattleInput>();
        private readonly HashSet<Guid> _ids = new HashSet<Guid>();
        private int _told, _toldInputs;
        private float _tokens = AtOnce;

        /// <param name="units">By seat, in the order in which they go into the battle.</param>
        public FakeFight(GameConfig config, Guid id, string stage, IReadOnlyList<(int Seat, string Unit)> units, long health = 200_000, params string[] rules)
        {
            _info = new RoomFightInfo
            {
                Fight = id,
                Stage = stage,
                Seed = 7,
                ConfigHash = new string('a', 64),
                ArtsChain = new RoomArtsChain { Ticks = 90, StepBp = 1000, MostBp = 3000 },
                Rules = rules,
                Units = units.Select((u, place) => new BattleUnit
                {
                    Unit = u.Unit,
                    Tier = 4,
                    MaxHealth = health + place,
                    Attack = 900,
                    Defense = 2000,
                    PlayerSlot = u.Seat,
                    UnitSlot = units.Take(place).Count(b => b.Seat == u.Seat),
                    Items = new string?[3],
                    Worn = new BattleItem?[3],
                    Auto = new BattleAuto { Modes = Enumerable.Repeat((int)AutoMode.Off, AutoState.Slots).ToArray() },
                }).ToArray(),
            };
            var order = new FightOrder(stage, _info.Units.Select(QuestFight.ToSim).ToArray(), _info.Seed, new Together(new Nobody(), 0, (90, 1000, 3000), rules));
            _info.StartHash = order.Fingerprint(config);
            var fight = order.Start(config);
            _battle = Battle.Create(fight.Rules, fight.Setup, _info.Seed);
        }

        public int Tick => _battle.State.Tick;
        public BattleState State => _battle.State;
        public ulong Hash => _battle.StateHash();
        public bool IsOver => State.Outcome != BattleOutcome.Running;
        public IReadOnlyList<RoomInput> Log => _log;

        /// <summary>Every answer to a tap: null is yes.</summary>
        public List<string?> Answers { get; } = new List<string?>();

        /// <summary>All hashes from now on are wrong, as if the phone had another sim.</summary>
        public bool Lies { get; set; }

        /// <summary>The start is told wrong: the phone has another game.</summary>
        public void HasAnotherStart() => _info.StartHash++;

        public RoomFightInfo Info()
        {
            (_info.Tick, _info.Inputs) = (_told, _log.Take(_toldInputs).ToArray());
            return MessagePack.MessagePackSerializer.Deserialize<RoomFightInfo>(MessagePack.MessagePackSerializer.Serialize(_info));
        }

        /// <summary>One tick. What the phones hear, or null.</summary>
        public RoomSteps? Step()
        {
            if (IsOver) return null;
            _tokens = Math.Min(AtOnce, _tokens + 5f / SimInfo.TicksPerSecond);
            var now = _next.Select(i => new BattleInput(Tick + 1, i.PlayerSlot, i.UnitSlot, i.Action, i.TargetSlot)).ToArray();
            _next.Clear();
            _battle.Step(now);
            _log.AddRange(now.Select(i => new RoomInput { Tick = Tick, PlayerSlot = i.PlayerSlot, UnitSlot = i.UnitSlot, Action = (int)i.Action, Target = i.TargetSlot }));
            if (Tick % EveryTicks != 0 && now.Length == 0 && !IsOver) return null;
            var steps = new RoomSteps { Tick = Tick, Inputs = _log.Skip(_toldInputs).ToArray() };
            if (IsOver || Tick / SimInfo.TicksPerSecond > _told / SimInfo.TicksPerSecond) steps.Hash = Lies ? Hash + 1 : Hash;
            (_told, _toldInputs) = (Tick, _log.Count);
            return steps;
        }

        public string? Tap(RoomTapRequest tap, int seat)
        {
            var answer = Offer(tap, seat);
            Answers.Add(answer);
            return answer;
        }

        private string? Offer(RoomTapRequest tap, int seat)
        {
            if (IsOver) return RoomsErrorCodes.NoFight;
            if (tap.Unit < 0 || tap.Unit >= _info.Units.Length || _info.Units[tap.Unit].PlayerSlot != seat) return RoomsErrorCodes.NotYourUnit;
            if (tap.SeenTick > Tick) return RoomsErrorCodes.InputAhead;
            if (tap.SeenTick < Tick - MostLag) return RoomsErrorCodes.InputLate;
            if (_ids.Contains(tap.RequestId)) return null;
            if (_tokens < 1) return ErrorCodes.TooManyRequests;
            _tokens--;
            _ids.Add(tap.RequestId);
            _next.Add(new BattleInput(Tick + 1, seat, _info.Units[tap.Unit].UnitSlot, (InputAction)tap.Action, tap.Target));
            return null;
        }
    }
}
