using System;
using System.Linq;
using Game.Net;
using NUnit.Framework;

namespace Game.BuildInfo.Tests
{
    /// <summary>What a build for phones is told, and what the app says of it. The same file runs in dotnet and in Unity.</summary>
    public sealed class BuildInfoTests
    {
        private const string Commit = "0123456789abcdef0123456789abcdef01234567";

        private static BuildOrder Read(string words, string storeId = BuildOrder.StoreId) => BuildOrder.Read(words.Split(' '), storeId);

        private static string Refusal(string words, string storeId = BuildOrder.StoreId) => Assert.Throws<FormatException>(() => Read(words, storeId))!.Message;

        /// <summary>The number is that of the run on GitHub, which only ever grows. Without one there is no build.</summary>
        [Test]
        public void NumberAndCommit()
        {
            Assert.AreEqual(12, Read("Unity -kind test -as apk -number 12").Number);
            foreach (var wrong in new[] { "", " -number", " -number 0", " -number -3", " -number twelve", " -number 2100000001", " -number 1 -number 2" })
                StringAssert.Contains("-number", Refusal("Unity -kind test -as apk" + wrong), wrong);
            Assert.AreEqual("v0.1.0 · 12 · 01234567", BuildStamp.Line("0.1.0", "12\n", Commit + "\n"));
            Assert.AreEqual("v0.1.0 · ? · ?", BuildStamp.Line("0.1.0", "", null), "not known, and it says so");
        }

        [Test]
        public void TheAddressIsGiven()
        {
            var given = AppSettings.ReadForBuild(Read("Unity -kind test -as apk -number 1 -server https://play.example.com").Settings, forTests: false);
            Assert.AreEqual(("https://play.example.com", ""), (given.Server, given.Store));
            // Without one a test build looks for the server on the computer that BlueStacks runs on, so nobody has to type anything: tools/playtest.
            Assert.AreEqual("http://10.0.2.2:28211", AppSettings.ReadForBuild(Read("Unity -kind test -as apk -number 1").Settings, forTests: true).Server);
            Assert.AreEqual("http://192.168.0.7:5000", AppSettings.Read(Read("Unity -kind test -as apk -number 1 -server http://192.168.0.7:5000").Settings).Server);
            StringAssert.Contains("https", Refusal("Unity -kind test -as apk -number 1 -server http://play.example.com"), "only in the house");
            StringAssert.Contains("https", Refusal("Unity -kind store -as aab -number 1 -server http://192.168.0.7:5000", "com.example.game"), "no player of the store talks without TLS");
            StringAssert.Contains("-server", Refusal("Unity -kind test -as apk -number 1 -server"));
            StringAssert.Contains("-server", Refusal("Unity -kind store -as aab -number 1", "com.example.game"));
        }

        /// <summary>Another id is another app on the phone. The one for the store is chosen once and for ever, by the person.</summary>
        [Test]
        public void TheStoreBuildWaitsForItsId()
        {
            const string store = "Unity -kind store -as aab -number 1 -server https://play.example.com";
            StringAssert.Contains("id for the store", Refusal(store));
            StringAssert.Contains("id for the store", Refusal(store, BuildOrder.TestId));
            var order = Read(store, "com.example.game");
            Assert.AreEqual("com.example.game", order.Id);
            Assert.IsFalse(order.IsTest);
            Assert.IsTrue(order.IsBundle);
            Assert.IsEmpty(order.Defines, "no test fight in the store");
            var test = Read("Unity -kind test -as apk -number 1");
            Assert.AreEqual(BuildOrder.TestId, test.Id);
            StringAssert.EndsWith(".test", test.Id);
            Assert.IsFalse(test.IsBundle);
            Assert.AreEqual("GAME_TEST_BUILD", test.Defines.Single());
            StringAssert.Contains("-kind", Refusal("Unity -as apk -number 1"));
            StringAssert.Contains("-kind", Refusal("Unity -kind both -as apk -number 1"));
            StringAssert.Contains("-as", Refusal("Unity -kind test -as exe -number 1"));
        }

        /// <summary>The app for the robot is the test build of the phones with another address, and never one for the store.</summary>
        [Test]
        public void TheRobotHasTheSameAppOnLinux()
        {
            var (robot, phone) = (Read("Unity -kind test -as linux -number 7"), Read("Unity -kind test -as apk -number 7"));
            Assert.AreEqual((true, false, 7), (robot.IsLinux, robot.IsBundle, robot.Number));
            Assert.IsFalse(phone.IsLinux);
            Assert.AreEqual(new[] { "GAME_TEST_BUILD" }, phone.Defines, "the robot is in no app for a phone");
            Assert.AreEqual(new[] { "GAME_TEST_BUILD", "GAME_ROBOT" }, robot.Defines);
            Assert.AreEqual("http://127.0.0.1:28211", AppSettings.ReadForBuild(robot.Settings, forTests: true).Server);
            StringAssert.Contains("-as linux", Refusal("Unity -kind store -as linux -number 1 -server https://play.example.com", "com.example.game"));
        }
    }
}
