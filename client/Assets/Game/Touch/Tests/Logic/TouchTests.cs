using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Comfort;
using NUnit.Framework;

namespace Game.Haptics.Tests
{
    public sealed class TouchTests
    {
        /// <summary>Three moments and no more, never more often than the limit, and one switch turns all of it off.</summary>
        [Test]
        public void FewAndSwitchable()
        {
            Assert.AreEqual(new[] { Feel.ArtsReady, Feel.HeavyHit, Feel.RareReward }, Enum.GetValues(typeof(Feel)), "a new one: think whether it is rare enough, and give it an effect in PhoneMotor");

            var isOn = true;
            var gate = new FeelGate(() => isOn);
            // Somebody says all of them in each of 600 pictures.
            var felt = new List<int>();
            for (var picture = 0; picture < 600; picture++)
            {
                foreach (Feel feel in Enum.GetValues(typeof(Feel))) gate.Say(feel);
                if (gate.Take(1 / 60f, out _)) felt.Add(picture);
            }
            Assert.Greater(felt.Count, 15, "it is felt");
            Assert.AreEqual(2, FeelGate.MostInASecond, "the written limit: docs/POLISH_GUIDE.md, part 6");
            for (var from = 0; from <= 540; from++) Assert.LessOrEqual(felt.Count(p => p >= from && p < from + 60), FeelGate.MostInASecond);

            isOn = false;
            gate.Say(Feel.RareReward);
            Assert.IsFalse(gate.Take(10, out _));
            isOn = true;
            Assert.IsFalse(gate.Take(10, out _), "what was said while it was off does not come later");
            gate.Say(Feel.RareReward);
            Assert.IsTrue(gate.Take(0, out var now));
            Assert.AreEqual(Feel.RareReward, now);
        }

        /// <summary>Two in one picture: the one that matters more. One that comes too early is gone, because a late one fits nothing that is seen.</summary>
        [Test]
        public void TheGreaterOneAndNeverLate()
        {
            var gate = new FeelGate(() => true);
            gate.Say(Feel.HeavyHit);
            gate.Say(Feel.ArtsReady);
            Assert.IsTrue(gate.Take(0, out var now));
            Assert.AreEqual(Feel.HeavyHit, now);
            gate.Say(Feel.ArtsReady);
            Assert.IsFalse(gate.Take(.1f, out _));
            Assert.IsFalse(gate.Take(10, out _));
        }

        /// <summary>A phone that can only buzz gets nothing (docs/POLISH_GUIDE.md, part 6).</summary>
        [Test]
        public void OnlyAGoodMotor()
        {
            Assert.IsTrue(PhoneMotor.CanFeel(true, true, PhoneMotor.Yes));
            Assert.IsTrue(PhoneMotor.CanFeel(true, false, PhoneMotor.Yes), "it has these effects built in");
            Assert.IsTrue(PhoneMotor.CanFeel(true, true, PhoneMotor.Unknown));
            Assert.IsFalse(PhoneMotor.CanFeel(true, false, PhoneMotor.Unknown));
            Assert.IsFalse(PhoneMotor.CanFeel(true, true, PhoneMotor.No));
            Assert.IsFalse(PhoneMotor.CanFeel(false, true, PhoneMotor.Yes), "a tablet, or Android on a computer");
            var effects = Enum.GetValues(typeof(Feel)).Cast<Feel>().Select(PhoneMotor.EffectOf).ToArray();
            Assert.That(effects, Is.Unique);
        }

        [Test]
        public void TheSwitchIsKept()
        {
            var file = Path.Combine(Path.GetTempPath(), "touch-" + Guid.NewGuid().ToString("N"), "comfort.json");
            try
            {
                var settings = new ComfortSettings(file, Assert.Fail);
                Assert.IsTrue(settings.Vibration, "on as long as nobody says no: the phone's own setting counts too");
                settings.Vibration = false;
                settings.Save();
                Assert.IsFalse(new ComfortSettings(file, Assert.Fail).Vibration);
            }
            finally { Directory.Delete(Path.GetDirectoryName(file)!, true); }
        }

        /// <summary>Nobody listens in a test, and on a phone without a motor.</summary>
        [Test]
        public void NobodyHasToListen()
        {
            var before = Feels.Listener;
            try
            {
                Feels.Listener = null;
                Assert.DoesNotThrow(() => Feels.Say(Feel.HeavyHit));
                var said = new List<Feel>();
                Feels.Listener = said.Add;
                Feels.Say(Feel.HeavyHit);
                Assert.AreEqual(new[] { Feel.HeavyHit }, said);
            }
            finally { Feels.Listener = before; }
        }
    }
}
