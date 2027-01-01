using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Game.Comfort.Tests
{
    public sealed class ComfortTests
    {
        private string _folder = "";
        private string _file = "";
        private List<string> _reports = new List<string>();

        [SetUp]
        public void NewPhone()
        {
            _folder = Path.Combine(Path.GetTempPath(), "comfort-" + Guid.NewGuid().ToString("N"));
            _file = Path.Combine(_folder, "comfort.json");
            _reports = new List<string>();
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void SurvivesRestart()
        {
            var settings = Start();
            Assert.AreEqual(Defaults, All(settings));
            ChangeAll(settings);
            var changed = All(settings);
            for (var i = 0; i < Defaults.Length; i++) Assert.AreNotEqual(Defaults[i], changed[i], "setting " + i + " is not in this test");
            settings.Save();

            Assert.AreEqual(changed, All(Start()));

            // And a second time, over the file that is there.
            var again = Start();
            again.MusicVolume = 1;
            again.Save();
            Assert.AreEqual(1, Start().MusicVolume);
            Assert.AreEqual(changed.Length, All(Start()).Length);
            Assert.IsTrue(Start().ReducedShake);
            Assert.IsEmpty(_reports);
        }

        /// <summary>A setting added to the class must not be forgotten in the file or in these tests.</summary>
        [Test]
        public void EverySettingIsInTheTests() =>
            Assert.AreEqual(Defaults.Length, typeof(ComfortSettings).GetProperties().Count(p => p.CanWrite));

        /// <summary>The first number on 90 Hz: with 60 Unity would go down to 45, the next that fits into 90.</summary>
        [Test]
        public void BatterySaver30()
        {
            foreach (var hertz in new[] { 0, 30, 59.94, 60, 90, 120, 144, 165 })
                Assert.AreEqual(30, FrameRate.For(true, hertz), "on " + hertz);
            foreach (var (hertz, frames) in new[] { (0d, 60), (30, 60), (59.94, 60), (60, 60), (60.0002, 60), (90, 90), (119.88, 60), (120, 60), (144, 72), (165, 83) })
                Assert.AreEqual(frames, FrameRate.For(false, hertz), "on " + hertz);
        }

        [TestCase("", TestName = "BrokenFile(empty)")]
        [TestCase("{\"textSize\":\"Lar", TestName = "BrokenFile(cut off)")]
        [TestCase("[]", TestName = "BrokenFile(a list)")]
        [TestCase("null", TestName = "BrokenFile(null)")]
        [TestCase("\0\0\0\0", TestName = "BrokenFile(zeros)")]
        public void BrokenFile(string text)
        {
            Put(text);
            var settings = Start();
            Assert.AreEqual(Defaults, All(settings));
            Assert.AreEqual(1, _reports.Count);

            settings.ReducedShake = true;
            settings.Save();
            Assert.IsTrue(Start().ReducedShake);
        }

        /// <summary>One bad value takes only itself back to the default.</summary>
        [TestCase("\"textSize\":\"Huge\"")]
        [TestCase("\"textSize\":\"1\"")]
        [TestCase("\"textSize\":\"Normal, Large\"")]
        [TestCase("\"textSize\":1")]
        [TestCase("\"textSize\":null")]
        [TestCase("\"reducedFlashes\":\"yes\"")]
        [TestCase("\"batterySaver\":1")]
        [TestCase("\"musicVolume\":-1")]
        [TestCase("\"musicVolume\":101")]
        [TestCase("\"musicVolume\":4294967346")]
        [TestCase("\"musicVolume\":99999999999999999999999999")]
        [TestCase("\"musicVolume\":0.5")]
        [TestCase("\"musicVolume\":{}")]
        public void BrokenValue(string pair)
        {
            Put("{" + pair + ",\"reducedShake\":true}");
            var expected = Defaults.ToArray();
            expected[2] = true;
            Assert.AreEqual(expected, All(Start()));
            Assert.AreEqual(1, _reports.Count);
        }

        [Test]
        public void AnotherVersionsFile()
        {
            Put("{\"voiceVolume\":20,\"somethingNew\":[1]}");
            var settings = Start();
            Assert.AreEqual(20, settings.VoiceVolume);
            Assert.AreEqual(100, settings.MusicVolume);
            Assert.IsEmpty(_reports);
        }

        [Test]
        public void TheAppDiedWhileSaving()
        {
            var settings = Start();
            settings.MusicVolume = 40;
            settings.Save();

            // Half of the next one is written.
            File.WriteAllText(_file + ".new", "{\"mus");
            Assert.AreEqual(40, Start().MusicVolume);

            // The next one is whole, the old one is gone.
            File.Delete(_file + ".new");
            File.Move(_file, _file + ".new");
            Assert.AreEqual(40, Start().MusicVolume);
        }

        [Test]
        public void AFullPhoneStopsNothing()
        {
            // A folder where the file should be: it can be neither read nor written.
            Directory.CreateDirectory(Path.Combine(_file, "x"));
            var settings = Start();
            settings.ReducedShake = true;
            settings.Save();
            Assert.IsTrue(settings.ReducedShake);
            Assert.IsNotEmpty(_reports);

            // It is tried again when there is room.
            Directory.Delete(_file, true);
            settings.Save();
            Assert.IsTrue(File.Exists(_file));
            Assert.IsTrue(Start().ReducedShake);
        }

        [Test]
        public void TellsWhoWatches()
        {
            var settings = Start();
            var seen = new List<int>();
            settings.Changed += () => throw new InvalidOperationException("a broken listener");
            settings.Changed += () => seen.Add(settings.EffectsVolume);
            settings.EffectsVolume = 50;
            settings.EffectsVolume = 50;
            settings.EffectsVolume = 500;
            settings.EffectsVolume = -5;
            Assert.AreEqual(new[] { 50, 100, 0 }, seen);
            Assert.AreEqual(3, _reports.Count);
            Assert.Throws<ArgumentOutOfRangeException>(() => settings.TextSize = (TextSize)9);
        }

        /// <summary>A volume slider changes sixty times a second. The file is written once, when it rests.</summary>
        [Test]
        public void SavesWhenItRests()
        {
            var settings = Start();
            settings.Tick(10);
            Assert.IsFalse(File.Exists(_file), "nothing changed yet");
            for (var i = 0; i < 100; i++)
            {
                settings.MusicVolume = i;
                settings.Tick(0.1f);
            }
            Assert.IsFalse(File.Exists(_file));
            settings.Tick(ComfortSettings.RestSeconds);
            Assert.AreEqual(99, Start().MusicVolume);

            File.Delete(_file);
            settings.Tick(10);
            settings.Save();
            Assert.IsFalse(File.Exists(_file), "nothing new to save");
        }

        [Test]
        public void TextScaleGrows()
        {
            var settings = Start();
            Assert.AreEqual(1f, settings.TextScale);
            settings.TextSize = TextSize.Large;
            var large = settings.TextScale;
            settings.TextSize = TextSize.VeryLarge;
            Assert.IsTrue(1f < large && large < settings.TextScale);
        }

        private static readonly object[] Defaults = { TextSize.Normal, false, false, false, false, 100, 100, 100, true, false };

        private static object[] All(ComfortSettings s) => new object[]
        {
            s.TextSize, s.ReducedFlashes, s.ReducedShake, s.ElementShapes, s.BatterySaver, s.MusicVolume, s.EffectsVolume, s.VoiceVolume, s.Vibration, s.LargeSoundBuffer,
        };

        private static void ChangeAll(ComfortSettings s)
        {
            s.TextSize = TextSize.VeryLarge;
            s.ReducedFlashes = true;
            s.ReducedShake = true;
            s.ElementShapes = true;
            s.BatterySaver = true;
            s.MusicVolume = 70;
            s.EffectsVolume = 0;
            s.VoiceVolume = 35;
            s.Vibration = false;
            s.LargeSoundBuffer = true;
        }

        private ComfortSettings Start() => new ComfortSettings(_file, _reports.Add);

        private void Put(string text)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(_file, text);
        }
    }
}
