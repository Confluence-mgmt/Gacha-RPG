using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The real HandOverActivity.java, compiled and run in Java against stand-ins of our own for the classes of Android (Java/). They show what our
    /// code asks for and how it takes an answer, never how a real phone answers. Needs a JDK, which GitHub's machines have.
    /// </summary>
    public sealed class HandOverJavaTests
    {
        private const string Whole = "{ \"all\": \"of it\" }", Older = "an older and much longer document of the player, which has to go as a whole or stay as a whole";
        private static readonly Dictionary<string, string> NoOptions = new() { ["JAVA_TOOL_OPTIONS"] = "" };
        private string _folder = "";

        [OneTimeSetUp]
        public void Compile()
        {
            _folder = Directory.CreateTempSubdirectory("hand-over-").FullName;
            var files = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Dotnet/Tests/Java"), "*.java", SearchOption.AllDirectories)
                .Append(Path.Combine(ClientFolder.Path, "Assets/Plugins/HandOver/HandOver.androidlib/src/main/java/com/game/handover/HandOverActivity.java"));
            var (code, text) = ClientFolder.Run("javac", "", NoOptions, new[] { "--release", "17", "-d", Path.Combine(_folder, "classes") }.Concat(files).ToArray());
            Assert.AreEqual(0, code, text);
        }

        [OneTimeTearDown]
        public void Clean() => Directory.Delete(_folder, true);

        [TestCase("chosen", "fine", "", "kept", Whole, TestName = "EveryEnd(whole)")]
        [TestCase("chosen", "fine", Older, "kept", Whole, TestName = "EveryEnd(over a longer file)")]
        [TestCase("chosen", "pipe", "", "kept", Whole, TestName = "EveryEnd(a cloud drive)")]
        [TestCase("chosen", "broken-pipe", "", "failed", null, TestName = "EveryEnd(a cloud drive breaks off)")]
        [TestCase("chosen", "no-wt", Older, "failed", Older, TestName = "EveryEnd(a place without wt, an older file stays)")]
        [TestCase("chosen", "no-wt", "", "failed", null, TestName = "EveryEnd(a place without wt, the empty new one goes)")]
        [TestCase("chosen", "full", "", "full", null, TestName = "EveryEnd(a full place)")]
        [TestCase("chosen", "short", "", "failed", null, TestName = "EveryEnd(a disk that kept less than it took)")]
        [TestCase("cancelled", "fine", Older, "cancelled", Older, TestName = "EveryEnd(cancelled)")]
        [TestCase("swept", "fine", Older, "cancelled", Older, TestName = "EveryEnd(swept away)")]
        [TestCase("no-document", "fine", Older, "failed", Older, TestName = "EveryEnd(an answer that is no document)")]
        [TestCase("closed-while-writing", "slow", Older, "open kept", Whole, TestName = "EveryEnd(a slow place, and the game closes the window)")]
        [TestCase("anew-then-chosen", "fine", "", "open kept", Whole, TestName = "EveryEnd(the app ended while the player chose)")]
        public void EveryEnd(string way, string place, string there, string says, string? left)
        {
            var phone = Phone(there);
            var (code, text) = Run(phone, way, place);
            Assert.AreEqual((0, says), (code, Said(text)), text);
            Same(phone, left);
        }

        [Test]
        public void EveryEnd_TheAppEndedInTheMiddleOfWriting()
        {
            var phone = Phone(Older);
            Assert.AreEqual(9, Run(phone, "chosen", "ends").Code);
            Assert.AreEqual("half", File.ReadAllText(Path.Combine(phone, "document")));
            Assert.IsTrue(File.Exists(Path.Combine(phone, "export/data.json")), "it is still needed");
            var (code, text) = Run(phone, "anew-while-writing", "fine");
            Assert.AreEqual((0, "kept"), (code, Said(text)), text);
            Same(phone, Whole);

            // It was written already, and the window comes once more: the document of the player is left alone.
            Assert.AreEqual(0, Run(phone, "anew-while-writing", "fine").Code);
            Same(phone, Whole);
        }

        /// <summary>Android may refuse to open a window and say nothing. The game must not wait for ever.</summary>
        [Test]
        public void EveryEnd_AWindowThatNeverComes()
        {
            var (code, text) = Run(Phone(""), "never-there", "fine");
            Assert.AreEqual((0, "open failed"), (code, Said(text)), text);
        }

        private string Phone(string there)
        {
            var phone = Directory.CreateDirectory(Path.Combine(_folder, Guid.NewGuid().ToString("N"))).FullName;
            Directory.CreateDirectory(Path.Combine(phone, "export"));
            File.WriteAllText(Path.Combine(phone, "export/data.json"), Whole);
            File.WriteAllText(Path.Combine(phone, "document"), there);
            return phone;
        }

        private (int Code, string Text) Run(string phone, string way, string place) =>
            ClientFolder.Run("java", "", NoOptions, "-Xshare:auto", "-XX:TieredStopAtLevel=1", "-cp", Path.Combine(_folder, "classes"), "com.game.handover.OneEnd", phone, way, place);

        /// <summary>What state() said, one after the other.</summary>
        private static string Said(string text) => string.Join(" ", text.Split('\n').Where(l => l.StartsWith("meanwhile: ") || l.StartsWith("end: ")).Select(l => l.Split(": ")[1].Trim()));

        private static void Same(string phone, string? left)
        {
            var document = Path.Combine(phone, "document");
            Assert.AreEqual(left, File.Exists(document) ? File.ReadAllText(document) : null, "the document of the player");
            Assert.IsEmpty(Directory.GetFiles(Path.Combine(phone, "export")), "nothing stays in the private folder");
        }
    }
}
