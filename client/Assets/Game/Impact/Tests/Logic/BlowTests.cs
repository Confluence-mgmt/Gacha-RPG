using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>Which sound a blow takes, how loud, and by which voice.</summary>
    public sealed class BlowTests
    {
        private static List<SoundAsk> Strike(StrikeKind kind, Element element, int times, bool together = false)
        {
            var stage = Stage.Quiet();
            var heard = new List<SoundAsk>();
            for (var i = 0; i < times; i++)
            {
                stage.Show.Strike(kind, 0, stage.Enemy.Unit.Index, element);
                if (together && i + 1 < times) continue;
                stage.Fight.Pass(Stage.Picture);
                stage.Show.Draw(Stage.Picture);
                while (stage.Show.TakeSound(out var ask)) heard.Add(ask);
            }
            return heard;
        }

        /// <summary>In one fight the same Skill sounded 123 times.</summary>
        [Test]
        public void NeverTheSameTwice()
        {
            var heard = Strike(StrikeKind.Skill, Element.Water, 60);
            Assert.AreEqual(60, heard.Count);
            for (var i = 1; i < heard.Count; i++)
            {
                Assert.AreNotEqual(heard[i - 1].Version, heard[i].Version);
                Assert.Greater(Math.Abs(heard[i - 1].Pitch - heard[i].Pitch) + Math.Abs(heard[i - 1].Loud - heard[i].Loud), .0005f);
            }
            Assert.AreEqual(4, heard.Select(h => h.Version).Distinct().Count());
        }

        [TestCase(Element.Fire, "skill_fire", "arts_fire")]
        [TestCase(Element.Dark, "skill_dark", "arts_dark")]
        [TestCase(Element.Neutral, "skill_neutral", "arts_neutral")]
        public void EachElementHasItsOwn(Element element, string skill, string arts)
        {
            Assert.AreEqual(skill, Strike(StrikeKind.Skill, element, 1).Single().Family);
            Assert.AreEqual(arts, Strike(StrikeKind.Arts, element, 1).Single().Family);
        }

        /// <summary>A whole group is hit at once: two are heard and not five, and a small one never takes the voice of a great one.</summary>
        [Test]
        public void ManyAtOnceAreNotMud()
        {
            var stage = Stage.Quiet();
            var desk = new BlowDesk(new Mix(), (_, _) => 1);
            for (var i = 0; i < 6; i++) stage.Show.Strike(StrikeKind.Skill, 0, stage.Enemy.Unit.Index, Element.Fire);
            stage.Show.Strike(StrikeKind.Arts, 0, stage.Enemy.Unit.Index, Element.Fire);
            stage.Fight.Pass(Stage.Picture);
            stage.Show.Draw(Stage.Picture);
            desk.Begin(stage.Show, Stage.Picture);
            var heard = new List<Sound>();
            while (desk.Take(stage.Show, out var ask, out _)) heard.Add(ask.Sound);
            Assert.AreEqual(VoicePool.MostSame, heard.Count(s => s == Sound.Skill));
            Assert.AreEqual(1, heard.Count(s => s == Sound.Arts));
        }

        /// <summary>What has no file is no error and takes no voice.</summary>
        [Test]
        public void WithoutAFileItIsSilent()
        {
            var stage = Stage.Quiet();
            var desk = new BlowDesk(new Mix(), (_, _) => 0);
            stage.Show.Strike(StrikeKind.Skill, 0, stage.Enemy.Unit.Index, Element.Fire);
            stage.Next();
            desk.Begin(stage.Show, Stage.Picture);
            Assert.IsFalse(desk.Take(stage.Show, out _, out _));
        }
    }
}
