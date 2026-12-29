using System;
using System.IO;
using System.Linq;
using Game.BuildInfo;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-216: the number of the build is for testers. It is not in the build for the stores, and lies over no word of the menus.</summary>
    public sealed class BuildLineTests
    {
        [Test]
        public void OnlyInATestBuild()
        {
            var code = File.ReadAllLines(Path.Combine(ClientFolder.Path, "Assets/Game/BuildInfo/BuildInfoFeature.cs")).Select(l => l.Trim()).ToArray();
            int from = Array.IndexOf(code, "#if UNITY_EDITOR || GAME_TEST_BUILD"), to = Array.IndexOf(code, "#endif"), at = Array.FindIndex(code, l => l.Contains("Features.Add"));
            Assert.IsTrue(from >= 0 && from < at && at < to, "nothing else makes it known");
        }

        [Test]
        public void ItLiesOverNoWord()
        {
            var strip = new Element { Id = "strip", Part = "text", At = "top", Numbers = BuildInfoLine.Strip };
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var foot in new[] { MenuFoot.Tabs, MenuFoot.Quests })
                {
                    using var menu = new PaperMenu(glass, HomePlaces.All().Append(new MenuPlace("Other", () => new Titled(foot))).ToArray());
                    menu.Start();
                    menu.Desk.Go("Other");
                    menu.Pass(1000);
                    var box = new Placing(glass, new ScreenLayout("x", new[] { strip })).Rect(strip);
                    foreach (var word in menu.Pieces.Where(p => p.Kind == PieceKind.Word)) Assert.IsTrue(word.Box.Y >= box.Bottom - 1 || word.Box.Bottom <= box.Y, name + " " + foot + ": " + word.Id + " " + word.Box + " and " + box);
                }
        }

        private sealed class Titled : MenuPage
        {
            public Titled(MenuFoot foot) => Foot = foot;
            public override MenuFoot Foot { get; }
            public override string? Title => "A title";
            public override System.Collections.Generic.IEnumerable<Element> Parts() => Enumerable.Empty<Element>();
        }
    }
}
