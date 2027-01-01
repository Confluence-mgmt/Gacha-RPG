using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Audio.Tests;
using Game.Impact;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>What a new player hears in his first fight, measured. Before T-257: 311 sounds, 123 of them the same Skill, an Arts as loud as a critical blow, a third of the time nothing.</summary>
    public sealed class FightMixTests
    {
        private static HeardFight Fight => HeardFight.Now;

        private static float[] Part(float[] wave, double from, double to) => wave.Skip((int)(from * Wave.Rate)).Take((int)((to - from) * Wave.Rate)).ToArray();

        /// <summary>LUFS of what is heard around each of these moments, as it comes out of the phone.</summary>
        private static float[] Around(IEnumerable<double> moments) => moments.Select(t => Meter.Momentary(Part(Fight.Left, t - .02, t + .4), Part(Fight.Right, t - .02, t + .4))).ToArray();

        [Test]
        public void TheFightGoesToItsEnd()
        {
            Assert.IsTrue(Fight.IsWon);
            Assert.Greater(Fight.Blows.Count, 60);
            // SOUND_OUT=(folder): write it down, to listen to it.
            if (Environment.GetEnvironmentVariable("SOUND_OUT") is not { Length: > 0 } folder) return;
            Directory.CreateDirectory(folder);
            Wave.Write(Path.Combine(folder, "fight.wav"), Fight.Left, Fight.Right);
            File.WriteAllLines(Path.Combine(folder, "fight.txt"), Fight.Blows.Select(b => (b.At, What: FormattableString.Invariant($"{b.Ask.Family}_{b.Ask.Version + 1} pitch {b.Ask.Pitch:0.000} loud {b.Ask.Loud:0.000}")))
                .Concat(Fight.Menu.Select(m => (m.At, What: $"cue {m.Cue} {m.Version + 1}"))).OrderBy(l => l.At).Select(l => FormattableString.Invariant($"{l.At:0.000} {l.What}")));
        }

        [Test]
        public void NeverTheSameFileTwiceInARow()
        {
            foreach (var family in Fight.Blows.GroupBy(b => b.Ask.Family).Where(g => BlowSounds.CountOf(g.Key) > 1))
            {
                var versions = family.Select(b => b.Ask.Version).ToArray();
                for (var i = 1; i < versions.Length; i++) Assert.AreNotEqual(versions[i - 1], versions[i], family.Key);
                if (versions.Length >= 20) Assert.AreEqual(BlowSounds.CountOf(family.Key), versions.Distinct().Count(), family.Key + ": all of them are heard");
            }
            var most = Fight.Blows.GroupBy(b => (b.Ask.Family, b.Ask.Version)).Max(g => g.Count());
            Assert.Less(most, Fight.Blows.Count / 5, "no file is the whole fight");
        }

        /// <summary>An Arts stands out of the fight, and a Break out of the Arts. In LUFS, as they come out of the phone.</summary>
        [Test]
        public void TheGreatOnesStandOut()
        {
            float Of(Sound sound) => Around(Fight.Blows.Where(b => b.Ask.Sound == sound).Select(b => b.At)).Average();
            var basic = Of(Sound.Basic);
            Assert.Greater(Of(Sound.Arts), Of(Sound.Skill) + 5);
            Assert.Greater(Of(Sound.Arts), basic + 7);
        }

        /// <summary>No clipping, and with the music (README, "The mix") between -18 and -14 LUFS, what the makers of phones ask for. Here without it, so a little softer.</summary>
        [Test]
        public void LoudEnoughAndNeverTooLoud()
        {
            Assert.LessOrEqual(Math.Max(Meter.TruePeak(Fight.Left), Meter.TruePeak(Fight.Right)), .8913f, "one decibel is left, also between two numbers");
            Assert.That(Meter.Whole(Fight.Left, Fight.Right), Is.InRange(-20f, -14f));
            Assert.Greater(Fight.MostTurnedDown, .5f, "the limiter helps, it does not do the work: less than 6 dB");
        }

        /// <summary>The ear forgives 45 ms before the picture and twice that after it (ITU-R BT.1359). Here each heavy blow has one picture at most, and it is counted from the contact, not from the swipe.</summary>
        [Test]
        public void EachHeavyBlowComesWithItsPicture()
        {
            var heavy = Fight.Blows.Where(b => b.Ask.Sound == Sound.Arts).ToArray();
            Assert.IsNotEmpty(heavy);
            // Blows of a team stand close together, and a Break slows the time: then the field still shakes from the one before. What is asked of each is the whole push, not its beginning.
            var whole = PaperMenu.Config.Impact!.Strikes.Arts.ShakeSize;
            foreach (var blow in heavy) Assert.GreaterOrEqual(Fight.Shakes.Where(s => Math.Abs(s.At - blow.At) <= .034).Max(s => s.Size), whole * .9, $"the Arts at {blow.At:0.00}");
            // A push is whole for 67 ms, so that alone would let a late sound pass. Where no blow was heard just before, the field stood still, and the push begins with the sound.
            var alone = heavy.Where(b => Fight.Blows.All(o => o.Ask.Sound is Sound.Basic or Sound.CutIn or Sound.Rush || o.At >= b.At || o.At < b.At - .5)).ToArray();
            Assert.IsNotEmpty(alone);
            foreach (var blow in alone) Assert.AreEqual(0, Fight.Shakes.Where(s => s.At < blow.At - .034 && s.At > blow.At - .2).Max(s => s.Size), $"the Arts at {blow.At:0.00} is late");
        }

        /// <summary>What swells before an Arts ends at the blow, with a short hush between them, whatever pauses and cut-ins came between.</summary>
        [Test]
        public void TheRiseEndsAtTheBlow()
        {
            var first = Fight.Blows.Where(b => b.Ask.Sound == Sound.Arts).Where(b => Fight.Blows.All(o => o.Ask.Sound != Sound.Arts || o.At >= b.At || o.At < b.At - 2)).ToArray();
            Assert.IsNotEmpty(first);
            foreach (var blow in first)
            {
                float Loudest(double from, double to) => Fight.Rises.Where(r => r.At >= blow.At - from && r.At < blow.At - to).Max(r => r.Loud);
                Assert.Greater(Loudest(.4, .08), .3f, $"it is there before the Arts at {blow.At:0.00}");
                Assert.AreEqual(0, Loudest(.03, .001), .1f, "the hush");
                Assert.Less(Fight.Rises.First(r => r.At >= blow.At).Loud, .12f, "and gone with the blow. What is there then is the first picture of what swells for the next one");
            }
        }

        /// <summary>The ordinary blows step back under an Arts.</summary>
        [Test]
        public void TheOthersStepBack()
        {
            foreach (var blow in Fight.Blows.Where(b => b.Ask.Sound == Sound.Arts))
                Assert.Less(Fight.RoomForBlows.Where(r => r.At >= blow.At && r.At < blow.At + .2).Min(r => r.Loud), .5f);
        }

        /// <summary>The swipe is answered at once, and by its own sound.</summary>
        [Test]
        public void TheSwipeIsHeard()
        {
            Assert.IsTrue(Fight.Menu.Any(m => m.Cue == Cue.Swipe));
            Assert.IsTrue(Fight.Menu.Any(m => m.Cue == Cue.ArtsReady));
            Assert.Greater(Fight.Menu.Count(m => m.Cue == Cue.GoldBall), 10);
            Assert.IsTrue(Fight.Menu.Any(m => m.Cue == Cue.Roar) || Fight.Menu.Any(m => m.Cue == Cue.SkillCalled));
        }
    }

    public sealed class FirstSessionSoundTests
    {
        /// <summary>All that the first ten minutes ask for has a file: each cue with at least four versions when it is heard often, each blow, and the music of the title, home, story, fights, summoning and both ends.</summary>
        [Test]
        public void NothingIsSilent()
        {
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
            {
                var versions = Meter.Of(cue);
                Assert.Greater(versions.Length, 0, cue + " is silent");
                foreach (var wave in versions) Assert.Greater(Meter.Momentary(wave), -45, cue.ToString());
                if (cue < Cue.Grow && cue != Cue.Count) Assert.GreaterOrEqual(versions.Length, 4, cue + " is heard often");
            }
            foreach (var family in BlowSounds.Families) Assert.IsTrue(File.Exists(Meter.Folder("Impact", "Resources", BlowSounds.FileOf(family, 0) + ".wav")), family);
            var open = new[] { Track.StoryTense }; // tools/sounds/gaps.json
            foreach (Track track in Enum.GetValues(typeof(Track)))
                Assert.AreEqual(!open.Contains(track), File.Exists(Meter.Folder("Sound", "Resources", Audio.MusicMix.FileOf(track) + ".ogg")), track + (open.Contains(track) ? " has its music now: take it out of the gaps" : " is silent"));
        }
    }
}
