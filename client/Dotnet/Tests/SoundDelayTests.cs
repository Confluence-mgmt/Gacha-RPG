using System;
using System.IO;
using System.Text.RegularExpressions;
using Game.Comfort;
using NUnit.Framework;

namespace Game.Client.Tests
{
    public sealed class SoundDelayTests
    {
        /// <summary>
        /// 512 samples are 10.7 ms at 48,000 a second, 1,024 are 21.3. In the file the requested one is what we ask for, and the other what the last computer made of it
        /// (Unity's AudioManagerInspector), so both say the same.
        /// </summary>
        [Test]
        public void TheSmallBuffer()
        {
            var file = ClientFolder.Read("ProjectSettings/AudioManager.asset");
            int Of(string name) => int.Parse(Regex.Match(file, $@"\n  {name}: (\d+)\n").Groups[1].Value);
            Assert.AreEqual(SoundDelay.Small, Of("m_RequestedDSPBufferSize"));
            Assert.AreEqual(SoundDelay.Small, Of("m_DSPBufferSize"));
            Assert.AreEqual(512, SoundDelay.Small);
            Assert.AreEqual(1024, SoundDelay.Large);
        }

        /// <summary>The way back. To begin anew cuts off every sound, so it happens only when there is a reason.</summary>
        [Test]
        public void TheWayBack()
        {
            var sound = new SoundDelay();
            Assert.IsNull(sound.Wanted(false), "the project begins with the small one");
            Assert.AreEqual(1024, sound.Wanted(true));
            Assert.IsNull(sound.Wanted(true), "another setting changed, or the phone gave another size than we asked for: not again and again");
            Assert.AreEqual(512, sound.Wanted(false));
            Assert.IsNull(sound.Wanted(false));
        }

        /// <summary>Headphones: Unity takes the size of the project again.</summary>
        [Test]
        public void AnotherDevice()
        {
            var sound = new SoundDelay();
            sound.AnotherDevice();
            Assert.IsNull(sound.Wanted(false));
            Assert.AreEqual(1024, sound.Wanted(true));
            sound.AnotherDevice();
            Assert.AreEqual(1024, sound.Wanted(true));
        }

        [Test]
        public void ItStaysAfterARestart()
        {
            var file = Path.Combine(Path.GetTempPath(), "sound-" + Guid.NewGuid().ToString("N"), "comfort.json");
            try
            {
                var settings = new ComfortSettings(file, Assert.Fail);
                Assert.IsFalse(settings.LargeSoundBuffer);
                settings.LargeSoundBuffer = true;
                settings.Save();
                Assert.IsTrue(new ComfortSettings(file, Assert.Fail).LargeSoundBuffer);
            }
            finally { Directory.Delete(Path.GetDirectoryName(file)!, true); }
        }
    }
}
