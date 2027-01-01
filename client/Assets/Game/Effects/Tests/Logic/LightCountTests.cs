using System;
using System.Linq;
using Game.Impact;
using Game.Sim;
using NUnit.Framework;
using Element = Game.Sim.Element;

namespace Game.Effects.Tests
{
    /// <summary>
    /// What the last gate pays for counting all light with its real share (T-239, LightPainter.Share). When it came nobody had measured it under Unity's Mono, and there it took 1.2 ms of a picture full of small shapes.
    /// So the work is held here: how many looks into shapes a picture needs, which is the same on every machine.
    /// </summary>
    [Parallelizable(PaintedStage.AtOnce)]
    public sealed class LightCountTests
    {
#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>At a normal pace, each ability once.</summary>
        [TestCase("one hero", 1, false, 5_000, 90_000)]
        [TestCase("four heroes of one player", 4, false, 15_000, 100_000)]
        [TestCase("a room of four players", 4, true, 10_000, 110_000)]
        public void EachPictureNeedsOnlySoManyLooks(string who, int heroes, bool isRoom, int mean, int most) =>
            Judge(who, new PaintedStage(Enumerable.Repeat(Element.Fire, heroes).ToArray(), phoneOf: isRoom ? 0 : (int?)null), 60 * 34, (stage, picture) =>
            {
                for (var hero = 0; hero < heroes; hero++)
                    if (picture % 480 == hero * 100) stage.Tap(hero, Taps[((picture / 480) + hero) % Taps.Length]);
            }, mean, most);

        /// <summary>Nobody is painted, and all strike as fast as a finger can: the most small shapes there are.</summary>
        [Test]
        public void TheSmallShapesNeedOnlySoManyLooks() =>
            Judge("only small shapes", new PaintedStage(new[] { Element.Fire, Element.Water, Element.Light, Element.Earth }, isPainted: false), 60 * 25, (stage, picture) =>
            {
                if (picture % 12 == 0) stage.Tap(picture / 12 % 4, Taps[1 + (picture / 48 % 3)]);
            }, 15_000, 130_000); // 105,000 until T-258. The newest effect has all of its light now and the blows of several Arts fall one after the other: the same fight needs 13,004 looks a picture on average, 11,808 before, and 124,000 in its worst one, 92,000 before.

        private static readonly InputAction[] Taps = { InputAction.Skill, InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts };

        private static void Judge(string who, PaintedStage stage, int pictures, Action<PaintedStage, int> play, int mean, int most)
        {
            var looks = new long[pictures];
            for (var picture = 0; picture < pictures; picture++)
            {
                play(stage, picture);
                var before = LightPainter.Looks;
                stage.Next();
                looks[picture] = LightPainter.Looks - before;
            }
            TestContext.Out.WriteLine($"{who}: {looks.Average():0} looks a picture, {looks.Max()} at most");
            Assert.Greater(looks.Max(), 0, "it counts");
            Assert.Less(looks.Average(), mean, "on average");
            Assert.Less(looks.Max(), most, "in one picture");
        }
#endif
    }
}
