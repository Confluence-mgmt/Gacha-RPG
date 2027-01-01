using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>What of the vibrations stands in files and not in code that can run here.</summary>
    public sealed class TouchRulesTests
    {
        /// <summary>The fight, its end and the summon. A list of a menu that shakes under each finger is what nobody wants.</summary>
        private static readonly string[] May = { "BattleOverlay", "Impact", "Results", "SummonScreens" };

        [Test]
        public void NeverInAMenu()
        {
            var game = Path.Combine(ClientFolder.Path, "Assets/Game");
            var who = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Where(f => !f.Split('/').Contains("Tests") && Regex.IsMatch(File.ReadAllText(f), @"\bFeels\s*\.\s*Say\s*\("))
                .Select(f => Path.GetRelativePath(game, f).Split('/')[0]).Where(f => f != "Comfort").Distinct().ToArray();
            Assert.IsEmpty(who.Except(May), "only a fight, its rewards and the summon may shake the phone");
        }

        /// <summary>Nobody goes past the limit and the switch.</summary>
        [Test]
        public void OneWayToTheMotor()
        {
            var files = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories)
                .Where(f => Regex.IsMatch(File.ReadAllText(f), @"Handheld\s*\.\s*Vibrate|""vibrat(e|or)""|VibrationEffect""")).Select(f => Path.GetFileName(f)).ToArray();
            Assert.AreEqual(new[] { "AndroidMotor.cs" }, files);
        }

        /// <summary>Without it Android throws at the first vibration. It is one that no player is asked for.</summary>
        [Test]
        public void TheAppAsksForIt()
        {
            XNamespace android = "http://schemas.android.com/apk/res/android";
            var manifest = XDocument.Parse(ClientFolder.Read("Assets/Game/Touch/Plugins/Touch.androidlib/src/main/AndroidManifest.xml")).Root!;
            Assert.AreEqual(new[] { "android.permission.VIBRATE" }, manifest.Elements("uses-permission").Select(p => (string?)p.Attribute(android + "name")));
            Assert.AreEqual(1, manifest.Elements().Count(), "nothing else");
        }

        /// <summary>The meter of the frames is in a test build and not in the one for the store.</summary>
        [TestCase("Assets/Game/Comfort/Logic/FrameMeter.cs", "#if UNITY_EDITOR || GAME_TEST_BUILD || !UNITY_5_3_OR_NEWER")]
        [TestCase("Assets/Game/Comfort/InFight/FrameWatch.cs", "#if UNITY_EDITOR || GAME_TEST_BUILD")]
        public void TheMeterIsOnlyInATestBuild(string file, string first)
        {
            var lines = ClientFolder.Read(file).TrimEnd().Split('\n');
            Assert.AreEqual(first, lines[0]);
            // The first #if reaches to the last line: none before it closes it.
            var depth = 0;
            for (var i = 0; i < lines.Length; i++)
            {
                depth += lines[i].StartsWith("#if", StringComparison.Ordinal) ? 1 : lines[i].StartsWith("#endif", StringComparison.Ordinal) ? -1 : 0;
                Assert.AreEqual(i == lines.Length - 1, depth == 0, "line " + (i + 1));
                Assert.IsFalse(depth == 1 && lines[i].StartsWith("#el", StringComparison.Ordinal), "line " + (i + 1));
            }
        }
    }
}
