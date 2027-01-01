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

        /// <summary>The setting reaches Unity: at the start, after each change, and when headphones come. What Unity makes of it: ComfortInUnityTests.TheLargeBufferReachesUnity.</summary>
        [Test]
        public void SomebodyAppliesIt()
        {
            var code = ClientFolder.Read("Assets/Game/Comfort/GameComfort.cs");
            string Of(string method) => Regex.Match(code, @"\n        (?:public|internal|private) static void " + method + @"\(.*?\n        }\n", RegexOptions.Singleline).Value;
            StringAssert.Contains("Settings.Changed += Apply;", Of("Use"));
            StringAssert.Contains("\n            Apply();", Of("Use"));
            StringAssert.Contains("SetSoundBuffer();", Of("Apply"));
            StringAssert.Contains("_sound.Wanted(Settings.LargeSoundBuffer)", Of("SetSoundBuffer"));
            StringAssert.Contains("now.dspBufferSize = samples;", Of("SetSoundBuffer"));
            StringAssert.Contains("AudioSettings.Reset(now)", Of("SetSoundBuffer"));
            StringAssert.Contains("SetSoundBuffer();", Of("AnotherDevice"));
            StringAssert.Contains("OnAudioConfigurationChanged += AnotherDevice;", Of("Begin"));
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
