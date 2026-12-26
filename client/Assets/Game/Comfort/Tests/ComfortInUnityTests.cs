using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Comfort.Tests
{
    /// <summary>Needs Unity: play mode.</summary>
    public sealed class ComfortInUnityTests
    {
        private string _folder = "";
        private string _file = "";

        [SetUp]
        public void AnotherFile()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "comfort-" + Guid.NewGuid().ToString("N"));
            _file = Path.Combine(_folder, "comfort.json");
            GameComfort.Use(new ComfortSettings(_file, Debug.LogWarning));
        }

        [TearDown]
        public void RealFileAgain()
        {
            GameComfort.Use(null);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void BatterySaverReachesUnity()
        {
            Assert.GreaterOrEqual(Application.targetFrameRate, 60);
            GameComfort.Settings.BatterySaver = true;
            Assert.AreEqual(30, Application.targetFrameRate);
            GameComfort.Settings.BatterySaver = false;
            Assert.GreaterOrEqual(Application.targetFrameRate, 60);
        }

        /// <summary>Nobody has to ask for it: the object that saves is there from the start of the app.</summary>
        [UnityTest]
        public IEnumerator SavesByItself()
        {
            GameComfort.Settings.ReducedShake = true;
            var end = Time.realtimeSinceStartup + 10;
            while (!File.Exists(_file) && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(new ComfortSettings(_file, Debug.LogWarning).ReducedShake);
        }
    }
}
