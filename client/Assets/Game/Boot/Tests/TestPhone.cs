using System;
using System.IO;
using Game.App;
using Game.Net;
using Game.Net.Tests;
using UnityEngine;

namespace Game.Boot.Tests
{
    /// <summary>
    /// Needs Unity: play mode. For tests of real scenes: a new phone with a player who is well on his way, and a stand-in for the
    /// network and the secure storage. Make it in SetUp, load the Boot or the Home scene, and Dispose it in TearDown.
    /// </summary>
    public sealed class TestPhone : IDisposable
    {
        private readonly string _folder = Path.Combine(Application.temporaryCachePath, "phone-" + Guid.NewGuid().ToString("N"));

        public TestPhone()
        {
            LoginWindows.Use(null); // the editor has stand-ins for Apple and Google, and then a new phone would ask first. A test that wants that brings PaperLogins
            Server = new FakeServer();
            Player = new FakePlayer(Server);
            var waiting = new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => Server.TimeMs, _ => { });
            GameNet.Use(Server.Connect(waiting), new DeviceAccount(Store, Path.Combine(_folder, "account.txt"), _ => { }));
            BootFeature.Folder = _folder;
            BootFeature.Forget();
        }

        /// <summary>The app ends and is started again on the same phone. Then load the Boot scene.</summary>
        public void CloseTheApp()
        {
            GameNet.Use(Server.Connect(new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => Server.TimeMs, _ => { })), new DeviceAccount(Store, Path.Combine(_folder, "account.txt"), _ => { }));
            BootFeature.Forget();
        }

        public FakeServer Server { get; }
        public FakePlayer Player { get; }
        public FakeSecretStore Store { get; } = new FakeSecretStore();

        public void Dispose()
        {
            SafeArea.Phone = null;
            GameNet.Use(null, null);
            BootFeature.Folder = null;
            BootFeature.Forget();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }
    }
}
