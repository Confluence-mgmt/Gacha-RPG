using System;
using System.IO;
using System.Linq;
using Game.App;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.Audio.Tests
{
    public sealed class MusicTests
    {
        private static readonly Track[] All = (Track[])Enum.GetValues(typeof(Track));

        /// <summary>None of the twelve is there yet. The change goes on all the same, so that nothing has to be done when the first one comes.</summary>
        [Test]
        public void WithoutAFile()
        {
            Assert.AreEqual(12, All.Length, "spec 16");
            var files = All.SelectMany(t => new[] { MusicMix.FileOf(t), MusicMix.FileOf(t, true) }).ToArray();
            CollectionAssert.AllItemsAreUnique(files);
            CollectionAssert.IsSubsetOf(new[] { "Music/title", "Music/story_calm", "Music/battle_1", "Music/giant_boss_upper", "Music/weekly_raid" }, files);
            // A file with another name would never be heard, and nobody would know.
            var folder = Path.Combine(PaperMenu.Repo, "client", "Assets", "Game", "Sound", "Resources", "Music");
            if (Directory.Exists(folder))
                CollectionAssert.IsSubsetOf(Directory.GetFiles(folder).Where(f => !f.EndsWith(".meta", StringComparison.Ordinal)).Select(f => "Music/" + Path.GetFileNameWithoutExtension(f)), files);

            var mix = new MusicMix(() => 1);
            mix.Tick(16);
            Assert.IsNull(mix.At(0) ?? mix.At(1), "nobody asked for any");
            foreach (var track in All)
            {
                mix.Want(track);
                mix.Tick(MusicMix.ChangeMs);
                mix.Tick(MusicMix.ChangeMs);
                Assert.AreEqual(1, new[] { mix.At(0), mix.At(1) }.Count(t => t == track), track.ToString());
            }
        }

        [Test]
        public void TheChangeIsSoft()
        {
            var mix = new MusicMix(() => 1);
            mix.Want(Track.Home);
            for (var t = 0f; t <= MusicMix.ChangeMs + 20; t += 16) mix.Tick(16);
            Assert.AreEqual(MusicMix.Under, mix.Loud(0), .001f);
            mix.Want(Track.Summon);
            float before = mix.Loud(0), other = 0;
            for (var t = 0f; t < MusicMix.ChangeMs - 20; t += 16)
            {
                mix.Tick(16);
                Assert.Less(Math.Abs(mix.Loud(0) - before), .02f);
                Assert.Less(Math.Abs(mix.Loud(1) - other), .02f);
                (before, other) = (mix.Loud(0), mix.Loud(1));
                Assert.AreEqual(MusicMix.Under, Math.Sqrt(before * before + other * other), .01f, "no hole in the middle");
            }
            mix.Tick(100);
            Assert.IsNull(mix.At(0), "its file can go");
            Assert.AreEqual(Track.Summon, mix.At(1));
        }

        /// <summary>Time went by before anybody wanted music: the first piece comes in softly all the same.</summary>
        [Test]
        public void TheFirstOneTooIsSoft()
        {
            var mix = new MusicMix(() => 1);
            mix.Tick(5000);
            mix.Want(Track.Title);
            mix.Tick(16);
            Assert.AreEqual(Track.Title, mix.At(0));
            Assert.Less(mix.Loud(0), .02f);
        }

        /// <summary>A player who goes to and fro: the same piece goes on, and a third one waits for a silent place.</summary>
        [Test]
        public void ToAndFro()
        {
            var mix = new MusicMix(() => 1);
            mix.Want(Track.Home);
            mix.Tick(2000);
            mix.Want(Track.Summon);
            mix.Tick(500);
            mix.Want(Track.Home);
            mix.Tick(100);
            Assert.AreEqual(Track.Home, mix.At(0));
            Assert.Less(mix.Loud(0), MusicMix.Under);
            mix.Want(Track.Battle1);
            mix.Tick(100);
            CollectionAssert.AreEquivalent(new Track?[] { Track.Home, Track.Summon }, new[] { mix.At(0), mix.At(1) }, "nothing is cut off");
            for (var i = 0; i < 300; i++) mix.Tick(16);
            CollectionAssert.AreEquivalent(new Track?[] { Track.Battle1, null }, new[] { mix.At(0), mix.At(1) });
        }

        [Test]
        public void TheSecondLayerOfAGiant()
        {
            var mix = new MusicMix(() => 1);
            mix.Want(Track.GiantBoss);
            mix.Tick(2000);
            Assert.AreEqual(0, mix.UpperLoud(0));
            mix.Want(Track.GiantBoss, true);
            mix.Tick(500);
            Assert.That(mix.UpperLoud(0), Is.InRange(.01f, .5f * MusicMix.Under));
            mix.Tick(MusicMix.LayerMs);
            Assert.AreEqual(mix.Loud(0), mix.UpperLoud(0), .001f);
            Assert.IsFalse(MusicMix.GoesRound(Track.Victory));
            Assert.IsTrue(MusicMix.GoesRound(Track.GiantBoss));
        }
    }
}
