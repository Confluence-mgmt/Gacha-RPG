using System;
using System.Collections;
using System.IO;
using Game.App;
using Game.Comfort.InFight;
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

        /// <summary>What dotnet cannot see: whether Unity has each shader by the name in the list, and turns each word on.</summary>
        [Test]
        public void EveryShaderOfTheListIsThere()
        {
            foreach (var item in WarmUpList.All)
            {
                var shader = WarmUp.ShaderOf(item);
                Assert.IsTrue(shader != null, item.Shader);
                var material = new Material(shader);
                try
                {
                    foreach (var word in item.Words)
                    {
                        material.EnableKeyword(word);
                        Assert.IsTrue(material.IsKeywordEnabled(word), item.Shader + " " + word);
                    }
                }
                finally { UnityEngine.Object.Destroy(material); }
            }
        }

        /// <summary>A computer without a loudspeaker may refuse, and then it says so. Asking is ours, the size is the phone's.</summary>
        [Test]
        public void TheLargeBufferReachesUnity()
        {
            var calls = 0;
            var isRefused = false;
            void Count(bool deviceWasChanged) => calls++;
            void Hear(string said, string stack, LogType type) => isRefused |= type == LogType.Warning && said == "comfort: the sound did not take a buffer of " + SoundDelay.Large;
            var before = AudioSettings.GetConfiguration().dspBufferSize;
            AudioSettings.OnAudioConfigurationChanged += Count;
            Application.logMessageReceived += Hear;
            // Without a loudspeaker Unity's own sound writes an error too, and that alone would make the test red.
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameComfort.Settings.LargeSoundBuffer = true;
                var now = AudioSettings.GetConfiguration().dspBufferSize;
                Assert.IsTrue(before == SoundDelay.Large || calls > 0 || now == SoundDelay.Large || isRefused, "nobody asked Unity for it");
                GameComfort.Settings.LargeSoundBuffer = false;
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
                Application.logMessageReceived -= Hear;
                AudioSettings.OnAudioConfigurationChanged -= Count;
            }
        }

        [UnityTest]
        public IEnumerator TheWarmUpIsDrawnAndNotSeen()
        {
            var frame = new GameObject("Frame").AddComponent<SceneFrame>();
            try
            {
                yield return null;
                var warm = frame.gameObject.AddComponent<WarmUp>();
                warm.Begin(frame, new[] { "nobody" });
                int field = 0, canvas = 0;
                for (var i = 0; i < WarmUpList.All.Count + 5 && !warm.IsDone; i++)
                {
                    foreach (var drawn in frame.GetComponentsInChildren<Renderer>())
                    {
                        field++;
                        Assert.IsTrue(drawn.enabled);
                        Assert.Less(drawn.bounds.size.magnitude, .01f, "a pixel is as large");
                        if (drawn is SpriteRenderer sprite) Assert.AreEqual(0, sprite.color.a);
                    }
                    foreach (var image in frame.GetComponentsInChildren<UnityEngine.UI.Image>())
                    {
                        canvas++;
                        Assert.AreEqual(0, image.color.a);
                        Assert.IsFalse(image.canvasRenderer.cullTransparentMesh, "a clear one would not be drawn");
                        Assert.Less(image.rectTransform.rect.width, .01f);
                    }
                    yield return null;
                }
                Assert.Greater(field, 0);
                Assert.Greater(canvas, 0);
            }
            finally { UnityEngine.Object.Destroy(frame.gameObject); }
        }

        /// <summary>All of it is drawn, one in each picture, and nothing of it stays behind.</summary>
        [UnityTest]
        public IEnumerator WarmsUpAndClearsAway()
        {
            var frame = new GameObject("Frame").AddComponent<SceneFrame>();
            try
            {
                yield return null;
                var warm = frame.gameObject.AddComponent<WarmUp>();
                warm.Begin(frame, new[] { "nobody" });
                for (var i = 0; i < WarmUpList.All.Count + 5 && !warm.IsDone; i++) yield return null;
                Assert.IsTrue(warm.IsDone);
                Assert.AreEqual(WarmUpList.All.Count, warm.Drawn);
                yield return null;
                foreach (var left in frame.GetComponentsInChildren<Transform>(true)) Assert.AreNotEqual("Warm up", left.name);
            }
            finally { UnityEngine.Object.Destroy(frame.gameObject); }
        }
    }
}
