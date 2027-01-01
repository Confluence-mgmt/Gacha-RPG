using System;
using System.Collections;
using System.IO;
using Game.App;
using Game.BattleView;
using Game.Boot.Tests;
using Game.Contracts;
using Game.Quests.Tests;
using Game.UiKit.Tests;
using Game.Units.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.FirstSession.Tests
{
    /// <summary>A new player on a phone in Unity, with a stand-in for the network.</summary>
    public abstract class NewPlayerScene
    {
        private TestPhone _phone = null!;
        protected SessionServer? Server { get; private set; }
        private SessionMemory _memory = null!;
        protected string Folder { get; private set; } = "";

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _memory = SessionPlaces.Memory;
            Folder = Path.Combine(Application.temporaryCachePath, "first-session-" + Guid.NewGuid().ToString("N"));
            SessionPlaces.Memory = new SessionMemory(Folder, () => SignIn.Player, Debug.LogWarning);
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            SessionPlaces.Memory = _memory;
            Server = null;
            _phone.Dispose();
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        }

        /// <summary>As the way out to the start page does it, on the phone of the test.</summary>
        protected void StartAgain()
        {
            _phone.CloseTheApp();
            SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
        }

        protected IEnumerator Begin(SessionStep step)
        {
            if (Server == null)
            {
                var config = GameConfigText.LoadAsync();
                yield return Until(() => config.IsCompleted, "the config");
                _phone.Player.WithUnits().WithGear();
                _ = new QuestCalls(_phone.Player, config.Result);
                Server = new SessionServer(_phone.Player, config.Result, step);
            }
            else Server.To(step);
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
        }

        protected static IEnumerator Until(Func<bool> done, string step)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("20 seconds, " + step + ", scene " + SceneManager.GetActiveScene().name + ": " + Finger.Everything());
                yield return null;
            }
        }
    }
}
