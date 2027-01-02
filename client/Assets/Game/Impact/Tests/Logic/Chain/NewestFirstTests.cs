#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Effects;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact.Tests
{
    /// <summary>The newest Arts owns the glass: large at once, in the color of its element, and whatever was there before steps back (T-258). The limits of light are those of FlickerTests and LightLimitsTests.</summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class NewestFirstTests
    {
        [TestCase(ActionSlot.Arts, .7f), TestCase(ActionSlot.TrueArts, .85f), TestCase(ActionSlot.SuperArts, 1)]
        public void ItIsAsWideAsItShouldBeWithinTwoPictures(ActionSlot level, float wide)
        {
            var stage = SwipeTests.Ready(ArtsStage.Giant, 3, 300_000);
            var climax = -1.0;
            var widths = new List<(double Ms, float Wide, float Light)>();
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                    if (stage.Fight.Events[i] is { Type: BattleEventType.Hit, Source: 1 } e && climax < 0 && ActionOf(stage, 1, level) is { } action && action.Id == e.ActionId && Climax.HitOf(action) == e.HitIndex) climax = stage.Now;
            };
            for (var k = 0; k < 60 * 9; k++)
            {
                if (k % 12 == 0 && k / 12 <= level - ActionSlot.Arts) stage.Flick(1);
                stage.Next();
                if (climax >= 0) widths.Add(((stage.Now - climax) * 1000, Great(stage).Select(q => q.Width).DefaultIfEmpty().Max() / stage.Layout.Width, Great(stage).Select(q => q.Light).DefaultIfEmpty().Max()));
            }
            Assert.That(climax, Is.GreaterThan(0));
            Assert.That(widths.Where(w => w.Ms <= 100).Max(w => w.Wide), Is.GreaterThanOrEqualTo(wide), "as large as it gets, two pictures of a film after the hit");
            Assert.That(widths.Where(w => w.Ms is > 100 and < 200).Min(w => w.Wide), Is.GreaterThanOrEqualTo(wide), "and it stays");
            Assert.That(widths.Where(w => w.Ms is > 700 and < 800).Max(w => w.Light), Is.LessThan(.1f), "and goes");
        }

        /// <summary>Three who gather their strength one after the other: 100, 60 and 30 of a hundred, a tenth of a second after the newest.</summary>
        [Test]
        public void WhatWasThereStepsBack()
        {
            var shares = new List<float[]>();
            // The hands let one wait for the other now. Orders that come past them, as from Auto and from friends, still lie over each other.
            var together = SwipeTests.Ready(ArtsStage.Story, 2, 100_000);
            for (var k = 0; k < 240; k++)
            {
                if (k % 8 == 0 && k < 24 && together.Fight.Figures[1 + (k / 8)].Unit.Setup is var setup) together.Fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, InputAction.Arts));
                together.Next();
                shares.Add(together.Effects.Shares(EffectLayer.Charge).ToArray());
            }
            CastingTests.Play(ArtsStage.Story, 4, 2, stage => shares.Add(stage.Effects.Shares(EffectLayer.Charge).ToArray()));
            CastingTests.Play(ArtsStage.Giant, 4, 2, stage => shares.Add(stage.Effects.Shares(EffectLayer.Impact).ToArray()));
            Assert.That(shares.SelectMany(s => s).Max(), Is.EqualTo(1f).Within(.001f));
            Assert.That(shares.Select(s => s.Count(one => one > .999f)), Is.All.LessThanOrEqualTo(4), "the pieces of one blow, and never of two");
            Assert.That(shares.SelectMany(s => s).Min(), Is.EqualTo(.3f).Within(.06f), "a picture or two before a new blow is all there, it may be over");
            Assert.That(shares.SelectMany(s => s).Count(s => Math.Abs(s - .6f) < .001f), Is.GreaterThan(10));
        }

        /// <summary>While the large painted fire of one is on the glass, nobody else has a large light there (T-264).</summary>
        [Test]
        public void WhileTheBigOneBurnsNobodyElseIsLarge()
        {
            var (large, before, burns) = (0, 0, 0);
            double since = -1;
            for (var seed = 1ul; seed <= 3; seed++)
                CastingTests.Play(ArtsStage.Giant, 4, seed, stage =>
                {
                    if (stage.Effects.Big < 0) since = -1;
                    else if (since < 0) since = stage.Fight.Clock.Time;
                    var there = Great(stage).Count(q => q.Light > .01f);
                    if (since < 0) before += there;
                    else if (stage.Fight.Clock.Time - since > EffectShow.StepsBack + 1)
                    {
                        burns++;
                        large = Math.Max(large, there);
                    }
                });
            Assert.That(before, Is.GreaterThan(30), "the others have one else");
            Assert.That(burns, Is.GreaterThan(60));
            Assert.That(large, Is.Zero);
        }

        [Test]
        public void TheGroundHasTheColorOfTheElement()
        {
            var hit = -1.0;
            ArtsStage? watched = null;
            var colors = new List<(double Ms, int Red, int Green, int Blue, float Alpha)>();
            var stage = SwipeTests.Ready(ArtsStage.Story, 2, 100_000);
            watched = stage;
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                    if (stage.Fight.Events[i] is { Type: BattleEventType.Hit, Source: 1 } e && hit < 0 && ActionOf(stage, 1, ActionSlot.Arts)!.Id == e.ActionId) hit = stage.Now;
            };
            stage.Flick(1);
            for (var k = 0; k < 60 * 8; k++)
            {
                stage.Next();
                var ground = stage.Show.Field[0];
                if (hit >= 0 && ground.Shade != 0) colors.Add(((stage.Now - hit) * 1000, (ground.Shade >> 16) & 255, (ground.Shade >> 8) & 255, ground.Shade & 255, ground.Alpha));
            }
            Assert.That(watched, Is.Not.Null);
            var then = colors.First(c => c.Ms >= 115);
            Assert.That(Math.Max(then.Red, Math.Max(then.Green, then.Blue)) / 255f, Is.InRange(.2f, .33f)); // .33 to .55 in T-258: that bright it was one flat color, and the place was lost in it (T-264)
            Assert.That(then.Blue, Is.GreaterThan(then.Red), "water");
            Assert.That(then.Alpha, Is.InRange(.5f, ImpactShow.FloodIsDrawn + .001f)); // .66 is all of it, .8 in the first part of T-264: over two thirds of a fight the place was a sheet of one colour
            Assert.That(stage.Show.Field[0].Alpha, Is.Zero, "and it goes");
        }

        internal static IEnumerable<EffectQuad> Great(ArtsStage stage) => stage.Effects.Under.Quads.Take(stage.Effects.Under.Count).Where(q => q.Layer == EffectLayer.Great);

        private static ActionConfig? ActionOf(ArtsStage stage, int hero, ActionSlot slot) => stage.Fight.Figures[hero].Unit.Config.ActionIn(slot);
    }
}
#endif
