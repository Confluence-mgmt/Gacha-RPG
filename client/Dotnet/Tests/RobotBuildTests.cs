using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// What lets the robot play and film the app (T-254) is in the app for Linux alone. The compiler of C# reads every file with the symbols of each build: neither the phones' build for the
    /// stores nor the one for testers holds any of it. The finished files of the phones are searched for the same names: tools/phone/check_app.py.
    /// </summary>
    public sealed class RobotBuildTests
    {
        private static readonly string[] Phone = { "UNITY_5_3_OR_NEWER", "UNITY_6000_3_OR_NEWER", "UNITY_ANDROID", "ENABLE_IL2CPP" }, Names = { "RobotRunner", "RobotEyes", "DeadEnd", "OrderKind", "FingerStep", "Ways", "Step" };

        [Test]
        public void NoPhoneHasTheRobot()
        {
            foreach (var more in new[] { "", "GAME_TEST_BUILD", "DEVELOPMENT_BUILD" })
                foreach (var phone in new[] { "UNITY_ANDROID", "UNITY_IOS" })
                    Assert.IsEmpty(Hooks(Phone.Select(s => s == "UNITY_ANDROID" ? phone : s).Append(more).Where(s => s != "").ToArray()), phone + " " + more);
            CollectionAssert.IsSupersetOf(Hooks("UNITY_5_3_OR_NEWER", "UNITY_STANDALONE", "UNITY_STANDALONE_LINUX", "GAME_TEST_BUILD", "GAME_ROBOT"), Names);
        }

        /// <summary>The word is given in one place, and only to the app for Linux: BuildInfoTests.TheRobotHasTheSameAppOnLinux.</summary>
        [Test]
        public void OneFileGivesTheWord()
        {
            var givers = Files().Where(f => File.ReadAllText(f).Contains("\"GAME_ROBOT\"", StringComparison.Ordinal)).Select(Path.GetFileName);
            Assert.AreEqual(new[] { "BuildOrder.cs", "BuildInfoTests.cs" }, givers.OrderBy(f => f == "BuildOrder.cs" ? 0 : 1));
            foreach (var file in new[] { "ProjectSettings/ProjectSettings.asset", "Assets/csc.rsp" }) StringAssert.DoesNotContain("GAME_ROBOT", ClientFolder.Read(file));
        }

        /// <summary>The finger goes through Unity's own touch screen and the robot calls nothing of the game: whatever it reads, it only reads.</summary>
        [Test]
        public void TheRobotOnlyTouchesAndLooks()
        {
            var robot = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets/Game/Robot"), "*.cs").Select(File.ReadAllText).ToArray();
            Assert.AreEqual(2, robot.Length);
            foreach (var way in new[] { ".Tapped", ".Press(", ".Release(", ".Close(", ".Open(new", "ExecuteEvents", "SendEvent", ".Invoke(", ".Gestures", ".Hands", ".Load(" })
                foreach (var file in robot) StringAssert.DoesNotContain(way, file);
            Assert.AreEqual(1, robot.Sum(file => file.Split("InputSystem.QueueStateEvent(_glass,").Length - 1));
        }

        private static string[] Files() => Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories);

        private static string[] Hooks(params string[] symbols) => Files().Where(f => !f.Split('/').Any(part => part is "Editor" or "Tests" or "Plugins")).SelectMany(file =>
        {
            var words = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols)).GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToArray();
            // Two of them are everyday words: they count only where the hooks stand.
            return Names.Where(n => words.Contains(n) && (n == "Ways" ? Path.GetFileName(file) is "KitScreen.cs" or "LiveScreen.cs" : n != "Step" || Path.GetFileName(file) == "GameTime.cs"))
                .Concat(file.Contains("/Game/Robot/", StringComparison.Ordinal) && words.Length > 0 ? new[] { Path.GetFileName(file) } : Array.Empty<string>());
        }).Distinct().ToArray();
    }
}
