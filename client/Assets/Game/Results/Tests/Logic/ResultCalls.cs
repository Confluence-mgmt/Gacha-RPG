using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Sim;
using GameConfig = Game.Config.GameConfig;

namespace Game.Results.Tests
{
    /// <summary>The end of a battle at the server of QuestCalls: it plays the taps again, as the real one does, and gives what the test says.</summary>
    public sealed class ResultCalls
    {
        private readonly FakePlayer _player;
        private readonly QuestCalls _quests;
        private readonly GameConfig _config;

        public ResultCalls(FakePlayer player, QuestCalls quests, GameConfig config)
        {
            (_player, _quests, _config) = (player, quests, config);
            player.Server.Change<FinishBattleRequest, FinishBattleReply>("IBattleService/FinishBattle", Finish);
        }

        /// <summary>What dropped, and what of it came from Luck.</summary>
        public DropThing[] Own { get; set; } = { Thing(DropKind.Currency, "gold", 800), Thing(DropKind.Material, "xp_big", 2), Thing(DropKind.Equipment, "eq_yoke_hammer", 1) };
        public DropThing[] Luck { get; set; } = { Thing(DropKind.Material, "xp_big", 3) };

        /// <summary>Changes the answer to a win.</summary>
        public Action<FinishBattleReply> Also { get; set; } = _ => { };

        /// <summary>Instead of what the server finds out by itself.</summary>
        public BattleResult? Says { get; set; }

        /// <summary>A code of BattleErrorCodes: it refuses.</summary>
        public string? No { get; set; }

        /// <summary>So many times, and then he takes it.</summary>
        public int Noes { get; set; } = int.MaxValue;

        public List<FinishBattleRequest> Finished { get; } = new List<FinishBattleRequest>();

        public static DropThing Thing(DropKind kind, string id, int count) => new DropThing { Kind = kind, Id = id, Count = count };

        /// <summary>Plays the fight that was opened last to its end, without a picture, and says so to the pages: what the overlay does in Unity.</summary>
        public static Fight Play(GameConfig config, FightOrder order, Func<FightOrder, Fight, Tally, EndPhase, bool> ended)
        {
            var fight = order.Start(config);
            var tally = new Tally(fight);
            fight.SkipMoment();
            // One tap of the player, so that there is something to send.
            fight.Press(new BattleInput(0, 0, 0, InputAction.Skill));
            // The first battles are led by hand (T-266), and nobody does here: then Auto helps, as FirstFightHints does. Without it each of them goes on with plain blows for minutes.
            foreach (var figure in fight.Figures.Where(f => !f.IsEnemy && f.Unit.Setup.PlayerSlot == 0))
                foreach (var slot in new[] { AutoSlot.Skill, AutoSlot.Arts })
                    if (figure.Unit.Auto[slot] == AutoMode.Off) fight.Press(BattleInput.SetAuto(0, 0, figure.Unit.Setup.UnitSlot, slot, AutoMode.On));
            for (var i = 0; i < 100_000 && !fight.IsOver; i++) fight.Pass(.1f);
            foreach (var phase in new[] { EndPhase.Standing, EndPhase.Word, EndPhase.Darkening, EndPhase.Results }) ended(order, fight, tally, phase);
            return fight;
        }

        private FinishBattleReply Finish(FinishBattleRequest request)
        {
            Finished.Add(request);
            if (No != null && Noes-- > 0) throw FakeServer.Refused(No);
            if (_quests.Battle?.Token != request.Token) throw FakeServer.Refused(BattleErrorCodes.Over);
            var battle = _quests.Battle;
            _quests.Battle = null;
            var found = Says ?? Replay(battle, request);
            if (found == BattleResult.Lost) return new FinishBattleReply { Result = found };
            if (found != BattleResult.Won)
            {
                _player.Energy.Points += battle.CostBack;
                return new FinishBattleReply { Result = found, CostBack = battle.CostBack, Energy = _player.Energy };
            }
            var stage = _player.Progress.Stages.SingleOrDefault(s => s.Id == battle.Stage);
            var goals = stage?.Goals.Where(g => !g.Done).ToArray() ?? Array.Empty<StageGoalInfo>();
            foreach (var goal in goals) goal.Done = true;
            if (stage != null) stage.Won = true;
            var before = _player.Rank;
            _player.Rank = new RankProgress { Rank = before.Rank, Xp = before.Xp + 1000, Need = before.Need };
            var counted = Own.Concat(Luck).Where(t => t.Kind != DropKind.Equipment).Select(t => new ItemCount { Item = t.Id, Count = t.Count }).Concat(goals.SelectMany(g => g.Rewards));
            var reply = new FinishBattleReply
            {
                Result = BattleResult.Won,
                Received = _player.Got(counted.ToArray()),
                Loot = new StageLoot { Own = Own, Luck = Luck },
                Rank = new RankEarned { Gained = 1000, Before = before, After = _player.Rank },
            };
            Also(reply);
            return reply;
        }

        private BattleResult Replay(BattleInfo battle, FinishBattleRequest request)
        {
            var again = new FightOrder(battle.Stage, battle.Units.Select(QuestFight.ToSim).ToArray(), battle.Seed).Start(_config);
            var sim = Battle.Create(again.Rules, again.Setup, again.Seed);
            var next = 0;
            var now = new List<BattleInput>();
            while (sim.State.Outcome == BattleOutcome.Running)
            {
                now.Clear();
                for (; next < request.Taps.Length && request.Taps[next].Tick == sim.State.Tick + 1; next++)
                    now.Add(new BattleInput(request.Taps[next].Tick, 0, request.Taps[next].UnitSlot, (InputAction)request.Taps[next].Action, request.Taps[next].Target));
                sim.Step(now.ToArray());
            }
            var won = sim.State.Outcome == BattleOutcome.Victory;
            return sim.StateHash() != request.EndHash || sim.State.Tick != request.Ticks || won != request.Won ? BattleResult.Differs : won ? BattleResult.Won : BattleResult.Lost;
        }
    }
}
