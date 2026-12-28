using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Impact;
using Game.Impact.Tests;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Client.Tests
{
    /// <summary>
    /// Two things of the heaviest blow (T-156) that EffectsTests cannot see with the abilities of today: which of two equals it is, and that the room before
    /// it is kept for it and not for the last blow. Here and not beside EffectsTests, because another ticket changed that folder at the same time (T-182).
    /// </summary>
    public sealed class HeaviestBlowTests
    {
        private static readonly FieldLayout Everywhere = Layout(Fights.Start(2));

        /// <summary>No ability of today has two heaviest blows. Of equals the last one is the great one, and only that one.</summary>
        [Test]
        public void OfEqualsItIsTheLast()
        {
            var fight = Attacks.AgainstTheBoss(2, setup => Only(ActionSlot.Arts, setup, hits =>
                hits.Select((h, i) => h with { RateBp = i == 1 || i == hits.Length - 2 ? 2 * hits.Max(o => o.RateBp) : h.RateBp }).ToArray()));
            var action = fight.Figures[0].Unit.Config.Actions.Single(a => a.Slot == ActionSlot.Arts);
            var most = action.Hits.Max(h => h.RateBp);
            Assert.AreEqual(new[] { 1, action.Hits.Length - 2 }, Enumerable.Range(0, action.Hits.Length).Where(i => action.Hits[i].RateBp == most).ToArray(), "a tie, and a lighter one after it");

            var show = Show(fight, out _);
            var (last, great) = (-1, new List<int>());
            show.Struck += (kind, source, _) =>
            {
                if (kind == StrikeKind.Arts && source == 0) great.Add(BlowOfTheFirst());
            };
            fight.Ticked += () => last = Math.Max(last, BlowOfTheFirst());
            for (var picture = 0; picture < 60 * 20 && last < action.Hits.Length - 1; picture++)
            {
                if (last < 0) fight.Press(new BattleInput(0, fight.Figures[0].Unit.Setup.PlayerSlot, fight.Figures[0].Unit.Setup.UnitSlot, InputAction.Arts));
                fight.Pass(Stage.Picture);
                show.Draw(Stage.Picture);
            }
            Assert.AreEqual(action.Hits.Length - 1, last, "all blows came");
            Assert.AreEqual(new[] { action.Hits.Length - 2 }, great.ToArray());

            // Which blow of his Arts falls in this tick, or -1.
            int BlowOfTheFirst()
            {
                for (var i = 0; i < fight.Events.Count; i++)
                    if (fight.Events[i] is { Type: BattleEventType.Hit, Source: 0 } hit && hit.ActionId == action.Id) return hit.HitIndex;
                return -1;
            }
        }

        /// <summary>
        /// The whole party with its true_arts and nothing else, and each strikes the heaviest blow first, as Kaeda does with hers. Whoever keeps the room for the
        /// last blow lets lighter ones take the light of the heaviest.
        /// </summary>
        [Test]
        public void TheRoomIsKeptForTheHeaviestOfTrueArts()
        {
            var (heavy, lit) = (0, 0);
            foreach (var element in Attacks.Elements)
                foreach (var seed in new ulong[] { 2, 3, 5 })
                {
                    var fight = Attacks.AgainstTheBoss(seed, setup => Only(ActionSlot.TrueArts, Attacks.All(setup, element), hits =>
                        hits.OrderByDescending(h => h.RateBp).Select((h, i) => h with { AtTick = hits[i].AtTick }).ToArray()));
                    var show = Show(fight, out var effects);
                    show.Struck += (kind, source, _) => heavy += kind == StrikeKind.Arts && source < 4 ? 1 : 0;
                    var (tap, had) = (Attacks.Tapping(fight), false);
                    for (var picture = 0; picture < 60 * 25; picture++)
                    {
                        tap();
                        fight.Pass(Stage.Picture);
                        show.Draw(Stage.Picture);
                        while (show.TakeSound(out _)) { }
                        if (effects.HasScreen && !had) lit++;
                        had = effects.HasScreen;
                    }
                }
            TestContext.Out.WriteLine($"light over the field with {lit} of {heavy} heaviest blows of true_arts");
            Assert.Greater(heavy, 100);
            Assert.Greater(lit, .33f * heavy); // 227 of 540 on 28 December 2026, and 127 with the room kept for the last blow: the limit is in the middle
        }

        /// <summary>The party has this ability and the basic attack, with other blows.</summary>
        private static BattleSetup Only(ActionSlot slot, BattleSetup setup, Func<HitConfig[], HitConfig[]> blows)
        {
            var all = Attacks.Endless(setup);
            return all with
            {
                Players = all.Players.Select(p => p with { Unit = p.Unit with { Actions = p.Unit.Actions.Where(a => a.Slot == ActionSlot.Basic || a.Slot == slot).Select(a => a.Slot == slot ? a with { Hits = blows(a.Hits) } : a).ToArray() } }).ToArray(),
            };
        }

        private static ImpactShow Show(Fight fight, out EffectShow effects)
        {
            effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(Everywhere);
            return show;
        }

        private static FieldLayout Layout(Fight fight) => new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
    }
}
