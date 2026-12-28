using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>Auto keeps a revive when somebody else is about to do it. A row for each thing that EffectFlow asks for that.</summary>
    public class ReviveUnderWayTests
    {
        // Who is who: one who may call back, one who does already, two others, and an enemy.
        private const int Asks = 0, Helper = 1, First = 2, Second = 3, Enemy = 4;

        private static EffectConfig Revive(EffectTarget target) => new EffectConfig { Id = 1, Kind = EffectKind.Revive, Target = target, RateBp = 3_000 };

        private sealed record Case(string Name, bool Waits, EffectTarget Helps, int[] Fallen)
        {
            public EffectTarget Wanted { get; init; } = EffectTarget.AllAllies;

            /// <summary>The place of its revive: with the action itself, or with one of its two hits.</summary>
            public int? WithHit { get; init; }
            public Race? OnlyRace { get; init; }
            public int By { get; init; } = Helper;
            public Action<UnitState> Then { get; init; } = _ => { };
        }

        private static readonly int[] One = { First }, Both = { First, Second };

        private static readonly Case[] Cases =
        {
            new("nobody else does", false, EffectTarget.AllAllies, One) { Then = u => u.Action.Phase = ActionPhase.None },
            new("one for all", true, EffectTarget.AllAllies, Both),
            new("one for all others", true, EffectTarget.OtherAllies, Both),
            new("one for a race that he is not of", false, EffectTarget.AllAllies, One) { OnlyRace = (Race)(((int)Kit.Unit.Race + 1) % 5) },
            new("one for him, whom the player chose", true, EffectTarget.LowestHealthAlly, One) { Then = u => u.Action.Ally = First },
            new("one for the other one, whom the player chose", false, EffectTarget.LowestHealthAlly, Both) { Then = u => u.Action.Ally = Second },
            new("the chosen one stands, so it is for the only fallen one", true, EffectTarget.LowestHealthAlly, One) { Then = u => u.Action.Ally = Second },
            new("one for whoever is down then, and one is", true, EffectTarget.LowestHealthAlly, One),
            new("one for whoever is down then, and two are", false, EffectTarget.LowestHealthAlly, Both),
            new("one for one, asked by one for one", true, EffectTarget.LowestHealthAlly, One) { Wanted = EffectTarget.LowestHealthAlly },
            new("the effects are done", false, EffectTarget.AllAllies, One) { Then = u => u.Action.EffectsDone = true },
            new("with a hit that comes", true, EffectTarget.AllAllies, One) { WithHit = 1, Then = u => (u.Action.NextHit, u.Action.EffectsDone) = (1, true) },
            new("with a hit that was", false, EffectTarget.AllAllies, One) { WithHit = 0, Then = u => u.Action.NextHit = 1 },
            new("he is stunned", false, EffectTarget.AllAllies, One) { Then = u => u.Status.Set(StatusKind.Freeze, true) },
            new("he fell himself", false, EffectTarget.AllAllies, One) { Then = u => u.Health = 0 },
            new("an enemy does it for his own", false, EffectTarget.AllAllies, One) { By = Enemy },
            new("an enemy does it for one of his own", false, EffectTarget.LowestHealthAlly, One) { By = Enemy },
        };

        public static IEnumerable<object[]> Names => Cases.Select(one => new object[] { one.Name });

        [Theory]
        [MemberData(nameof(Names))]
        public void AutoWaitsOnlyForOneWhoReallyDoesIt(string name)
        {
            Case now = Cases.Single(one => one.Name == name);
            EffectConfig helps = Revive(now.Helps) with { OnlyRace = now.OnlyRace };
            EffectConfig[] none = Array.Empty<EffectConfig>();
            ActionConfig theirs = Kit.Action(ActionSlot.TrueArts) with
            {
                Effects = now.WithHit == null ? new[] { helps } : none,
                Hits = Enumerable.Range(0, 2).Select(i => new HitConfig { AtTick = 10 + i, Effects = now.WithHit == i ? new[] { helps } : none }).ToArray(),
            };
            ActionConfig mine = Kit.Action(ActionSlot.TrueArts) with { OnlyRevives = true, Hits = Array.Empty<HitConfig>(), Effects = new[] { Revive(now.Wanted) } };
            UnitConfig helper = Kit.Unit with { Actions = new[] { theirs } };
            BattleContext ctx = Kit.Context(Kit.Fakes(), Kit.Setup(new[] { Kit.Unit with { Actions = new[] { mine } }, helper, Kit.Unit, Kit.Unit }, Kit.Boss with { Actions = new[] { theirs } }));
            UnitState[] units = ctx.State.Units.ToArray();
            Assert.True(EffectFlow.IsForNobody(ctx, units[Asks], mine), "nobody is down");

            foreach (int fallen in now.Fallen) units[fallen].Health = 0;
            Assert.False(EffectFlow.IsForNobody(ctx, units[Asks], mine), "somebody is down");

            (units[now.By].Action.Slot, units[now.By].Action.Phase) = (ActionSlot.TrueArts, ActionPhase.Performing);
            now.Then(units[now.By]);
            Assert.Equal(now.Waits, EffectFlow.IsForNobody(ctx, units[Asks], mine));
        }
    }
}
