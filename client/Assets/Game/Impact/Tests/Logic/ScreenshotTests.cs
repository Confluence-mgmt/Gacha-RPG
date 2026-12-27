#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Pictures of the effects, made without Unity by <see cref="Glass"/>, in client/Build/effects (not in git). A figure is 120 pixels high in
    /// them, as on a small phone.
    /// </summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class ScreenshotTests
    {
        private const float Small = 120;

        /// <summary>
        /// Four units and a boss, and everybody attacks with all he has. In every tenth picture the test compares each figure with the same
        /// picture without effects: light may lie over somebody for a moment, but he stays in sight.
        /// </summary>
        [Test, Combinatorial]
        public void CrowdedFight([Values(Element.Fire, Element.Water, Element.Earth, Element.Light, Element.Dark)] Element element, [Values(2, 3)] int seed) =>
            Crowd((ulong)seed, setup => Attacks.All(setup, element), element + "-crowd-" + seed, 8);

        /// <summary>The same with all elements at once, and with the pictures of it.</summary>
        [Test]
        public void CrowdedFightOfAllElements() => Crowd(2, setup => setup, "crowded", 12);

        private static void Crowd(ulong seed, Func<BattleSetup, BattleSetup> change, string name, int seconds)
        {
            var fight = Attacks.AgainstTheBoss(seed, setup => Attacks.Endless(change(setup)));
            var seen = new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off };
            var (show, effects, layout) = Bring(fight, seen);
            var party = fight.Figures.Where(f => !f.IsEnemy).ToArray();
            var scale = Small / party.Max(f => fight.Place(layout, f).Height);
            Glass with = new Glass(fight, layout, scale) { Every = Every }, without = new Glass(fight, layout, scale) { Every = Every }, black = new Glass(fight, layout, scale), whole = new Glass(fight, layout, scale);
            var tap = Attacks.Tapping(fight);
            var isTried = new bool[fight.Figures.Count];
            var hidden = new int[fight.Figures.Count];
            var (longest, who) = (0, "");
            var (most, at, looked, unseen) = (0, 0, 0, 0);
            for (var picture = 0; picture < 60 * seconds; picture++)
            {
                tap();
                Next(fight, show);
                if (picture % 6 != 0) continue;
                with.Draw(show, effects);
                without.Draw(show, effects, true);
                var quads = effects.Over.Count + effects.Under.Count;
                if (picture > 60 && quads > most)
                {
                    (most, at) = (quads, picture);
                    whole.Draw(show, effects);
                    whole.Save(Attacks.Picture(name + ".ppm"), false);
                    whole.Save(Attacks.Picture(name + "-gray.ppm"), true);
                }
                var still = Seen(with, without, fight.Figures.Count);
                foreach (var figure in fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive))
                {
                    var i = figure.Unit.Index;
                    looked++;
                    if (!(still[i] is { } share))
                    {
                        unseen++; // he has only just come, or somebody stands before him
                        hidden[i] = 0;
                        continue;
                    }
                    if (!isTried[i]) Assert.Less(Seen(black, without, fight.Figures.Count)[i], StillThere, "somebody painted black counts as gone: " + figure.Id);
                    isTried[i] = true;
                    hidden[i] = share < StillThere ? hidden[i] + 1 : 0;
                    if (hidden[i] > longest) (longest, who) = (hidden[i], $"{figure.Id} at {picture / 60f:0.0}");
                }
            }
            TestContext.Out.WriteLine($"{name}: most quads {most} at {at / 60f:0.00} s, longest out of sight {longest / 10f:0.0} s, {who}, looked {looked}, nothing to see {unseen}");
            Assert.IsTrue(fight.Figures.Any(f => f.IsGiant && f.Unit.Present), "a boss is there");
            Assert.Greater(most, 40, "it is crowded");
            Assert.LessOrEqual(longest, 3, "tenths of a second that somebody is out of sight");
        }

        private const float StillThere = .35f;

        /// <summary>One row of gray moments of an Arts for each element, for a judge who does not know which is which.</summary>
        [Test]
        public void EachElementInGray()
        {
            foreach (var element in Attacks.Elements)
            {
                var fight = Attacks.AgainstTheBoss(2, setup => Attacks.OnlyOneArts(Attacks.Endless(Attacks.All(setup, element))));
                var (show, effects, layout) = Bring(fight, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
                for (var i = 0; i < 90; i++) Next(fight, show);
                var scale = Small / fight.Place(layout, fight.Figures[0]).Height;
                var glass = new Glass(fight, layout, scale);
                var setup = fight.Figures[0].Unit.Setup;
                while (fight.Figures[0].Unit.Action.Phase != ActionPhase.None) Next(fight, show);
                fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, InputAction.Arts));
                while (!(fight.Figures[0].Unit.Action.Phase == ActionPhase.Performing && fight.Figures[0].Unit.Action.Slot == ActionSlot.Arts)) Next(fight, show);
                var hits = 0;
                fight.Ticked += () => hits += Enumerable.Range(0, fight.Events.Count).Count(i => fight.Events[i].Type == BattleEventType.Hit && fight.Events[i].Source == 0);
                var since = 0;
                var drawn = 0;
                for (var picture = 0; picture < 120; picture++)
                {
                    Next(fight, show);
                    since = hits == 0 ? 0 : since + 1;
                    var moment = hits == 0 ? Array.IndexOf(new[] { 14, 24 }, picture) : 2 + Array.IndexOf(new[] { 3, 8, 16, 30 }, since);
                    if (moment < (hits == 0 ? 0 : 2)) continue;
                    glass.Draw(show, effects);
                    glass.Save(Attacks.Picture($"{element}-{moment}.ppm"), true);
                    if (moment == 3) glass.Save(Attacks.Picture($"{element}-color.ppm"), false);
                    drawn++;
                }
                Assert.AreEqual(6, drawn, element.ToString());
            }
        }

        private static (ImpactShow, EffectShow, FieldLayout) Bring(Fight fight, SeenCutIns seen)
        {
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, seen, effects: effects);
            show.Fit(layout);
            return (show, effects, layout);
        }

        private static void Next(Fight fight, ImpactShow show)
        {
            fight.Pass(Stage.Picture);
            show.Draw(Stage.Picture);
            while (show.TakeSound(out _)) { }
        }

        /// <summary>
        /// How much of a figure looks as it does without effects: the places that are brighter or darker by no more than a fifth of the way from
        /// black to white. Counted as the eye sees it (CIE L*), for to it a dark place that turns black changes as much as a bright one that turns dark.
        /// </summary>
        /// <returns>For each figure by its index. Null: too little of it is there to say.</returns>
        private static float?[] Seen(Glass with, Glass without, int figures)
        {
            int[] all = new int[figures], same = new int[figures];
            for (var y = 0; y < with.Height; y += Every)
                for (var x = 0; x < with.Width; x += Every)
                {
                    if (!(without.Who[(y * with.Width) + x] is var who && who >= 0)) continue;
                    var there = Look(without.Gray(x, y));
                    if (there < Limit) continue; // his outline, so dark by itself that nobody could tell
                    all[who]++;
                    if (Math.Abs(Look(with.Gray(x, y)) - there) < Limit) same[who]++;
                }
            return all.Select((count, i) => count < 20 ? (float?)null : same[i] / (float)count).ToArray();

            float Look(float light) => light <= .008856f ? 903.3f * light : (116 * (float)Math.Pow(light, 1 / 3.0)) - 16;
        }
        private const float Limit = 12;
        private const int Every = 2; // of the pixels: a figure has thousands
    }
}
#endif
