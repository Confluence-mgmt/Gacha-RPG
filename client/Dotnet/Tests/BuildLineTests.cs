using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.MenuPages;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-216: the number of the build is for testers. It is not in the build for the stores, and only the page of the options shows it.</summary>
    public sealed class BuildLineTests
    {
        [Test]
        public void OnlyInATestBuild()
        {
            var code = File.ReadAllLines(Path.Combine(ClientFolder.Path, "Assets/Game/BuildInfo/BuildInfoFeature.cs")).Select(l => l.Trim()).ToArray();
            int from = Array.IndexOf(code, "#if UNITY_EDITOR || GAME_TEST_BUILD"), to = Array.IndexOf(code, "#endif"), at = Array.FindIndex(code, l => l.Contains("Features.Add"));
            Assert.IsTrue(from >= 0 && from < at && at < to, "nothing else makes it known");
        }

        /// <summary>T-265: a number over every page said "not finished". Now the options show it, last, and only they do: every page of the last tab is walked with a build that has one. For all others: NothingElseDrawsIt.</summary>
        [Test]
        public async Task OnlyTheOptionsShowIt()
        {
            const string number = "v9.8.7 · fedcba98 · #77";
            var before = OptionsPage.Build;
            var shown = new HashSet<string>();
            try
            {
                OptionsPage.Build = () => number;
                foreach (var test in EveryPage.Tests().Select(t => (MethodInfo)t.Arguments[0]!).Where(t => EveryPage.FeatureOf(t) == "MenuPages"))
                    foreach (var page in (await EveryPage.Fresh(test)).Values)
                        if (page.Pieces.Any(p => p.Text == number)) shown.Add(page.Name.Split(' ')[0]);
            }
            finally { OptionsPage.Build = before; }
            CollectionAssert.AreEquivalent(new[] { "Menu-Options" }, shown);
        }

        /// <summary>Whoever asks for the line of the build gives it to the options or to the start screen of a test build, and draws it nowhere else.</summary>
        [Test]
        public void NothingElseDrawsIt()
        {
            var game = Path.Combine(ClientFolder.Path, "Assets/Game");
            var users = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(game, f).Replace('\\', '/'))
                .Where(f => !f.Contains("/Tests/") && Regex.IsMatch(File.ReadAllText(Path.Combine(game, f)), @"\b(BuildInfoLine|BuildLine|OptionsPage\.Build|ShownBuild)\b")).ToArray();
            CollectionAssert.AreEquivalent(new[] { "App/ShownBuild.cs", "BuildInfo/BuildInfoPanel.cs", "BuildInfo/BuildLine.cs", "BuildInfo/Logic/BuildInfoLine.cs", "MenuPages/MenuPagesFeature.cs", "TestBuild/TestBuildFeature.cs" }, users);
            StringAssert.DoesNotContain("KitScreen", File.ReadAllText(Path.Combine(game, "BuildInfo/BuildInfoPanel.cs")));
        }
    }
}
