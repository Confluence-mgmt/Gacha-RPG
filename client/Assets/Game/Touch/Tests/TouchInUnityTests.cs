using System.Collections;
using System.Collections.Generic;
using Game.Comfort;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Haptics.Tests
{
    /// <summary>Needs Unity: play mode.</summary>
    public sealed class TouchInUnityTests
    {
        private sealed class Noted : IMotor
        {
            public List<Feel> Felt { get; } = new List<Feel>();
            public void Shake(Feel feel) => Felt.Add(feel);
        }

        /// <summary>Nobody has to start it: one line of a fight reaches the motor in the same picture, and the switch keeps it back.</summary>
        [UnityTest]
        public IEnumerator OneLineIsEnough()
        {
            var keeper = Object.FindAnyObjectByType<TouchKeeper>();
            Assert.IsTrue(keeper != null, "it is there from the start of the app");
            var motor = new Noted();
            GameComfort.Use(new ComfortSettings(System.IO.Path.Combine(Application.temporaryCachePath, "touch-" + System.Guid.NewGuid().ToString("N"), "comfort.json"), Debug.LogWarning));
            keeper!.Use(motor);
            try
            {
                var end = Time.realtimeSinceStartup + 1;
                while (Time.realtimeSinceStartup < end) yield return null; // what an other test may have said before is over
                Feels.Say(Feel.HeavyHit);
                yield return null;
                yield return null;
                Assert.AreEqual(new[] { Feel.HeavyHit }, motor.Felt.ToArray());
                GameComfort.Settings.Vibration = false;
                end = Time.realtimeSinceStartup + 1;
                while (Time.realtimeSinceStartup < end) yield return null;
                Feels.Say(Feel.HeavyHit);
                yield return null;
                yield return null;
                Assert.AreEqual(1, motor.Felt.Count);
            }
            finally
            {
                keeper.Use(null);
                GameComfort.Use(null);
            }
        }
    }
}
