using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Audio.Tests;
using Game.Impact;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>The files of the blows, measured. They stand here and not in Impact, because the meter belongs to the tests of Sound, which know all of the menus. Whether they are beautiful only an ear says: tools/sounds/sounds.html.</summary>
    public sealed class BlowFileTests
    {
        private static IEnumerable<string> Made => BlowSounds.Families.Where(f => !f.StartsWith("rise", StringComparison.Ordinal));
        private static Wave[] Of(string family) => Enumerable.Range(0, BlowSounds.CountOf(family)).Select(v => Meter.Blow(BlowSounds.FileOf(family, v))).ToArray();
        private static float Loud(string family) => Of(family).Average(Meter.Momentary);

        /// <summary>Every name the code asks for is there, and no file lies there that nobody would ever hear.</summary>
        [Test]
        public void EachHasItsFile()
        {
            var asked = BlowSounds.Families.SelectMany(f => Enumerable.Range(0, BlowSounds.CountOf(f)).Select(v => BlowSounds.FileOf(f, v) + ".wav")).ToArray();
            var there = Directory.GetFiles(Meter.Folder("Impact", "Resources", "Blows"), "*.*").Where(f => !f.EndsWith(".meta", StringComparison.Ordinal)).Select(f => "Blows/" + Path.GetFileName(f));
            CollectionAssert.AreEquivalent(asked, there);
            foreach (var often in new[] { "hit_steel", "hit_magic", "hit_body", "critical", "skill_fire", "cutin" }) Assert.GreaterOrEqual(BlowSounds.CountOf(often), 4, often);
        }

        [Test]
        public void ShortAndWithoutAClick()
        {
            foreach (var family in Made)
                foreach (var wave in Of(family))
                {
                    var peak = Meter.Peak(wave);
                    Assert.That(wave.Seconds, Is.InRange(.05f, 2.5f), family);
                    Assert.That(peak, Is.InRange(.1f, .9f), family);
                    Assert.Less(Math.Abs(wave.Left[0]), .01f * peak, family + " begins with a jump");
                    Assert.Less(Meter.Peak(wave.Left.Skip(wave.Left.Length - 48)), .02f * peak, family + " is cut off");
                    Assert.Less(Math.Abs(wave.Left.Average()), .002f, family + " pushes the speaker to one side");
                }
        }

        /// <summary>A bed has to go round: where it ends it begins, and it has no swell of its own, because the game makes the swell.</summary>
        [Test]
        public void TheRiseGoesRound()
        {
            foreach (var family in BlowSounds.Families.Except(Made))
            {
                var wave = Of(family).Single().Left;
                var steps = wave.Zip(wave.Skip(1), (a, b) => Math.Abs(b - a)).Max();
                Assert.LessOrEqual(Math.Abs(wave[0] - wave[wave.Length - 1]), steps, family + " clicks at its seam");
                double Strong(int part) => Math.Sqrt(wave.Skip(part * wave.Length / 4).Take(wave.Length / 4).Average(v => (double)v * v));
                Assert.Less(Enumerable.Range(0, 4).Max(Strong) / Enumerable.Range(0, 4).Min(Strong), 3, family);
            }
        }

        /// <summary>The blow is there when its picture is: the contact comes within 10 ms of the start of the file, and the body of a heavy one in less than 110.</summary>
        [Test]
        public void TheContactComesAtOnce()
        {
            foreach (var family in Made.Where(f => f.StartsWith("hit", StringComparison.Ordinal) || f.StartsWith("skill", StringComparison.Ordinal) || f.StartsWith("arts", StringComparison.Ordinal) || f is "critical" or "break" or "last" or "slam"))
                foreach (var wave in Of(family))
                {
                    var peak = Meter.Peak(wave.Left);
                    Assert.Less(Array.FindIndex(wave.Left, v => Math.Abs(v) > .1f * peak) / 48f, 10, family);
                    Assert.Less(Array.FindIndex(wave.Left, v => Math.Abs(v) > .99f * peak) / 48f, 110, family);
                }
        }

        /// <summary>A plain blow, a Skill, a critical one, an Arts, a Break: each clearly louder than the one before. Before T-257 the Arts was as loud as a critical blow.</summary>
        [Test]
        public void EachStepIsLouder()
        {
            string Of(string what) => what + "_neutral";
            var steps = new[] { ("hit_steel", 2), (Of("skill"), 2), ("critical", 2), (Of("arts"), 5), ("break", 2) };
            for (var i = 1; i < steps.Length; i++) Assert.Greater(Loud(steps[i].Item1), Loud(steps[i - 1].Item1) + steps[i].Item2, steps[i].Item1);
            Assert.Greater(Loud(Of("arts")), Loud("hit_steel") + 10, "an Arts against a plain blow");
            foreach (var kind in new[] { "skill", "arts" })
            {
                var all = BlowSounds.Families.Where(f => f.StartsWith(kind, StringComparison.Ordinal)).Select(Loud).ToArray();
                Assert.Less(all.Max() - all.Min(), 1, "no element is louder than another");
            }
            Assert.That(Loud("portal"), Is.InRange(Loud("break") - 5, Loud("break")), "the portal is no louder than a Break");
            Assert.Less(Loud("portal_short"), Loud("portal"));
            Assert.Less(Meter.Blow(BlowSounds.FileOf("portal_short", 0)).Seconds, Meter.Blow(BlowSounds.FileOf("portal", 0)).Seconds / 2);
        }

        /// <summary>A blow is matter and no beep: made of many heights, with something in it that a phone plays. The old ones had 3 to 60.</summary>
        [Test]
        public void ABlowIsNoBeep()
        {
            foreach (var family in Made.Where(f => f.StartsWith("hit", StringComparison.Ordinal) || f.StartsWith("skill", StringComparison.Ordinal) || f.StartsWith("arts", StringComparison.Ordinal) || f is "critical" or "break" or "last"))
                foreach (var wave in Of(family))
                {
                    var (heights, high) = Meter.Rich(wave.Left);
                    Assert.Greater(heights, 250, family);
                    Assert.Greater(high, family is "hit_body" or "last" ? .05 : .1, family + ": of it above 3,000 Hz"); // a fist is dull, and the last blow is the deepest of all
                }
        }

        [Test]
        public void TheVersionsAreOtherOnes()
        {
            foreach (var family in Made)
            {
                var waves = Of(family);
                for (var a = 0; a < waves.Length; a++)
                    for (var b = a + 1; b < waves.Length; b++)
                        Assert.Less(Meter.Alike(waves[a].Left, waves[b].Left), .9, $"{family} {a + 1} and {b + 1}");
            }
        }

        /// <summary>The portal: deep for as long as it opens (RevealPopUp: .42 s), then the light. No bell in it (ruling R74): no height that stands out and stays.</summary>
        [Test]
        public void PortalSound()
        {
            var wave = Meter.Blow(BlowSounds.FileOf("portal", 0)).Left;
            var (before, after) = (wave.Take((int)(.4 * Wave.Rate)).ToArray(), wave.Skip((int)(.43 * Wave.Rate)).Take(Wave.Rate).ToArray());
            Assert.Less(Meter.Rich(before).High, .05, "deep first");
            Assert.Greater(Meter.Rich(after).High, .1, "then high");
            Assert.Greater(after.Max(Math.Abs), 1.5f * before.Max(Math.Abs));
            Assert.Greater(Meter.Rich(after).Heights, 300, "no note, no bell");
        }

        /// <summary>11 MB for all, and as much in the memory: they lie there unpacked (T-257: of the 900 MB of a fight).</summary>
        [Test]
        public void TheyAreSmall() => Assert.Less(Directory.GetFiles(Meter.Folder("Impact", "Resources", "Blows"), "*.wav").Sum(f => new FileInfo(f).Length), 12_000_000);
    }
}
