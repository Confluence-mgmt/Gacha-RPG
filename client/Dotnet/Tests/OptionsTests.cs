using System;
using System.IO;
using System.Linq;
using Game.Comfort;
using Game.CutInOptions;
using Game.Impact;
using Game.Impact.Tests;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.UiKit;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Stage = Game.Impact.Tests.Stage;

namespace Game.Client.Tests
{
    /// <summary>What a tap on the page of the options does elsewhere: in a fight, and on the page itself.</summary>
    [NonParallelizable]
    public sealed class OptionsTests
    {
        private string _folder = "";
        private ComfortSettings _comfort = null!;
        private SeenCutIns _seen = null!;
        private (Func<ComfortSettings>?, ICutInChoice?) _before;

        [SetUp]
        public void OwnPhone()
        {
            _folder = Path.Combine(Path.GetTempPath(), "options-" + Guid.NewGuid().ToString("N"));
            _comfort = new ComfortSettings(Path.Combine(_folder, "comfort.json"), Assert.Fail);
            _seen = new SeenCutIns(Path.Combine(_folder, "cut-ins.json"), Assert.Fail);
            _before = (OptionsPage.Settings, OptionsPage.CutIns);
            (OptionsPage.Settings, OptionsPage.CutIns) = (() => _comfort, new CutInChoice(() => _seen));
        }

        [TearDown]
        public void RealPhone()
        {
            (OptionsPage.Settings, OptionsPage.CutIns) = _before;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>A tap, and the next cut-in of a fight is so long. It is still so after the app was closed.</summary>
        [Test]
        public void CutIns()
        {
            using var menu = Open();
            Assert.AreEqual(State.Selected, menu.Part("CutIn/Long").State, "as they were made");
            foreach (var (tap, mode, seconds) in new[] { ("Short", CutInMode.Short, .5f), ("Off", CutInMode.Off, 0f), ("Long", CutInMode.Full, 1f) })
            {
                Assert.IsTrue(menu.Tap("CutIn/" + tap), tap);
                menu.Pass(100);
                Assert.AreEqual(seconds, Lasts(), .04f, tap);
                CollectionAssert.AreEqual(new[] { "CutIn/" + tap }, menu.Ids.Where(i => i.StartsWith("CutIn/", StringComparison.Ordinal) && menu.Part(i).State == State.Selected));
                Assert.AreEqual(mode, new SeenCutIns(Path.Combine(_folder, "cut-ins.json"), Assert.Fail).Mode, "kept on the phone");
            }
            StringAssert.Contains(" " + PaperMenu.Config.Impact!.CutIns.HalfAfter + " times", menu.Part("CutIns/About").Text);

            // Of an Arts of my own, in a fight alone. The fight stands as long as it is there.
            float Lasts()
            {
                var stage = Stage.Of(Fights.Start(1), _seen);
                stage.Rest(.5f);
                stage.Show.Call(0, ActionSlot.Arts);
                if (!stage.Show.CutIn.IsOn && !stage.Fight.Clock.IsHeld) return 0;
                stage.Until(() => !stage.Fight.Clock.IsHeld);
                return stage.Held;
            }
        }

        [Test]
        public void TheOthers()
        {
            using var menu = Open();
            foreach (var (tap, size) in new[] { ("Large", TextSize.Large), ("VeryLarge", TextSize.VeryLarge), ("Normal", TextSize.Normal) })
            {
                Assert.IsTrue(menu.Tap("Letters/" + tap), tap);
                menu.Pass(100);
                Assert.AreEqual(size, _comfort.TextSize);
                Assert.AreEqual(State.Selected, menu.Part("Letters/" + tap).State);
            }
            Assert.IsTrue(menu.Tap("Switch/shapes"));
            menu.Pass(100);
            Assert.IsTrue(_comfort.ElementShapes && menu.Part("Switch/shapes").On);
        }

        /// <summary>Everything on the page is moved once. Whatever setting is new then is asked for by some code of the app, and not only by this page.</summary>
        [Test]
        public void NoOptionDoesNothing()
        {
            using var menu = Open();
            string[] Now() => typeof(ComfortSettings).GetProperties().Where(p => p.CanWrite).Select(p => p.Name + "=" + p.GetValue(_comfort)).ToArray();
            var before = Now();
            foreach (var id in menu.Ids.Where(i => i.StartsWith("Switch/", StringComparison.Ordinal)).ToArray()) Assert.IsTrue(menu.Tap(id), id);
            foreach (var id in menu.Ids.Where(i => i.StartsWith("Volume/", StringComparison.Ordinal)).ToArray()) menu.Swipe(id, 1);
            Assert.IsTrue(menu.Tap("Letters/Large"));
            var moved = Now().Except(before).Select(p => p.Split('=')[0]).ToArray();
            Assert.AreEqual(menu.Ids.Count(i => i.StartsWith("Switch/", StringComparison.Ordinal) || i.StartsWith("Volume/", StringComparison.Ordinal)) + 1, moved.Length);
            var game = Path.Combine(ClientFolder.Path, "Assets/Game");
            var code = string.Concat(Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains("/Tests/") && !f.EndsWith("/OptionsPage.cs", StringComparison.Ordinal) && !f.EndsWith("/ComfortSettings.cs", StringComparison.Ordinal)).Select(File.ReadAllText));
            foreach (var setting in moved) StringAssert.Contains("Settings." + (setting == nameof(ComfortSettings.TextSize) ? nameof(ComfortSettings.TextScale) : setting), code, "nobody asks for it");
        }

        /// <summary>1.3 is what LargeTextTests walks the pages with.</summary>
        [Test]
        public void TheLargestIsTheOneThatIsTested()
        {
            _comfort.TextSize = Enum.GetValues(typeof(TextSize)).Cast<TextSize>().Max();
            Assert.AreEqual(EveryPage.Largest, _comfort.TextScale);
        }

        private static PaperMenu Open()
        {
            var menu = new PaperMenu(MenuPagesPlaces.All().ToArray());
            menu.Player.WithMenuPages();
            menu.Player.WithSocial();
            menu.Start();
            Assert.IsTrue(menu.Desk.Go(MenuPagesPlaces.Options));
            menu.Pass(1000);
            return menu;
        }
    }
}
