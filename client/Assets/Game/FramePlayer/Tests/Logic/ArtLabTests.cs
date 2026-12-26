using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.FramePlayer.Tests
{
    /// <summary>What the buttons do. The buttons themselves need Unity: Tests/ArtLabSceneTests.cs.</summary>
    public sealed class ArtLabTests
    {
        private static LabState Lab() => new LabState(new[] { DrawnUnits.Boss, DrawnUnits.Unit }, DrawnUnits.Read);

        private static (int?, int?) Pair(int? before, int? after) => (before, after);

        [Test]
        public void Controls()
        {
            // Unit and action. The action stays when the next unit has it too.
            var lab = Lab();
            Assert.AreEqual((DrawnUnits.Boss, "idle"), (lab.Unit, lab.Player!.Action!.Name));
            lab.PickAction("basic_1");
            lab.PickUnit(DrawnUnits.Unit);
            Assert.AreEqual((DrawnUnits.Unit, "basic_1"), (lab.Unit, lab.Player!.Action!.Name));
            lab.PickAction("skill");
            lab.PickUnit(DrawnUnits.Boss);
            Assert.AreEqual("idle", lab.Player!.Action!.Name);
            lab.PickUnit(DrawnUnits.Unit);
            Assert.Throws<ArgumentException>(() => lab.PickUnit("nobody"));
            Assert.Throws<ArgumentException>(() => lab.PickAction("dance"));

            // Slow motion: at a quarter, one frame takes the time of four.
            lab.PickAction("skill");
            Assert.AreEqual(1, lab.Speed);
            lab.NextSpeed();
            lab.NextSpeed();
            Assert.AreEqual(0.25, lab.Speed);
            lab.Advance(7 / 24.0);
            Assert.AreEqual(2, lab.Player!.Frame);
            lab.Advance(1 / 24.0);
            Assert.AreEqual(3, lab.Player.Frame);
            for (var i = 2; i < LabState.Speeds.Count; i++) lab.NextSpeed();
            Assert.AreEqual(1, lab.Speed, "all the way round");

            // It stands still, and goes on frame by frame, also over the ends.
            lab.TogglePause();
            lab.Advance(1);
            Assert.AreEqual(3, lab.Player.Frame);
            lab.Step(-3);
            Assert.AreEqual(20, lab.Player.Frame);
            lab.Step(1);
            Assert.AreEqual(1, lab.Player.Frame);
            lab.TogglePause();
            lab.Step(1);
            Assert.AreEqual((2, true), (lab.Player.Frame, lab.Paused), "a step also pauses");

            // Onion skin: the frames beside this one. Nothing goes on after the end of an attack.
            Assert.AreEqual(Pair(null, null), lab.Ghosts);
            lab.ToggleOnionSkin();
            Assert.AreEqual(Pair(1, 3), lab.Ghosts);
            lab.Step(-1);
            Assert.AreEqual(Pair(null, 2), lab.Ghosts);
            lab.Step(-1);
            Assert.AreEqual(Pair(19, null), lab.Ghosts);
            lab.PickAction("idle");
            Assert.AreEqual(Pair(24, 2), lab.Ghosts, "a loop goes round");
            lab.PickAction("victory");
            Assert.AreEqual(Pair(null, 2), lab.Ghosts);
            lab.Step(-1);
            Assert.AreEqual(Pair(23, 13), lab.Ghosts, "victory goes back to 13");
            lab.ToggleOnionSkin();
            Assert.AreEqual(Pair(null, null), lab.Ghosts);

            // Ground and size. A boss has a canvas twice as large, and both come out at the same size.
            Assert.IsFalse(lab.LightGround);
            lab.ToggleGround();
            Assert.IsTrue(lab.LightGround);
            Assert.AreEqual(1000, lab.Scale * 384, 0.001);
            lab.ToggleSize();
            Assert.AreEqual(132, lab.Scale * 260, 0.001);
            lab.PickUnit(DrawnUnits.Boss);
            Assert.AreEqual(132, lab.Scale * 520, 0.001);
            lab.ToggleSize();
            Assert.AreEqual(1000, lab.Scale * 768, 0.001);
        }

        [Test]
        public void AnAttackComesAgainAfterARest()
        {
            var lab = Lab();
            lab.PickUnit(DrawnUnits.Unit);
            lab.PickAction("hit");
            for (var i = 0; i < 6; i++) lab.Advance(1 / 24.0);
            Assert.AreEqual((6, true), (lab.Player!.Frame, lab.Player.Ended));
            lab.Advance(LabState.Rest / 2);
            Assert.AreEqual(6, lab.Player.Frame);
            lab.Advance(LabState.Rest / 2);
            Assert.AreEqual((1, false), (lab.Player.Frame, lab.Player.Ended));
        }

        [Test]
        public void WordsSayWhatIsSeen()
        {
            var lab = Lab();
            lab.PickUnit(DrawnUnits.Unit);
            lab.PickAction("skill");
            lab.Advance(8 / 24.0);
            StringAssert.StartsWith("u_drawn, skill: frame 9 of 20 HIT\n24 a second, 4.0 MB\nLast: skill 9: Hit", lab.Words());
            lab.Step(-1);
            StringAssert.Contains("frame 8 of 20 smear", lab.Words());
            lab.PickAction("victory");
            StringAssert.Contains("goes back to 13", lab.Words());
            var empty = new LabState(Array.Empty<string>(), DrawnUnits.Read);
            empty.Advance(1);
            empty.Step(1);
            StringAssert.Contains("client/Assets/Art/Units", empty.Words());
        }

        /// <summary>What is in the scene ArtLab: the lab for figures and the gallery of the parts. Each is an assembly of its own.</summary>
        private static readonly string[] Rooms = { "Game/FramePlayer/ArtLab/Game.FramePlayer.ArtLab.asmdef", "Game/UiKit/ArtLab/Game.UiKit.ArtLab.asmdef" };

        /// <summary>
        /// Unity compiles these rooms only into the editor and into development builds, so a build for players has no code that could
        /// show them. Their scene is an empty frame there. Nobody else may lead to it either.
        /// </summary>
        [Test]
        public void NotForPlayers()
        {
            var game = Path.Combine(DrawnUnits.Project, "Assets");
            string Name(string file) => Path.GetRelativePath(game, file).Replace('\\', '/');
            bool IsTest(string file) => Name(file).Contains("/Tests/");
            var assemblies = Directory.GetFiles(game, "*.asmdef", SearchOption.AllDirectories).Where(f => !IsTest(f)).ToArray();
            foreach (var room in Rooms)
            {
                var file = Path.Combine(game, room);
                Assert.That(Regex.Match(File.ReadAllText(file), "\"defineConstraints\": (\\[[^]]*\\])").Groups[1].Value, Is.EqualTo("[\"UNITY_EDITOR || DEVELOPMENT_BUILD\"]"), room);
                Assert.IsEmpty(assemblies.Where(f => Name(f) != room && File.ReadAllText(f).Contains(Path.GetFileNameWithoutExtension(room))).Select(Name), "these lead into " + room);
                // Another assembly below the room would take its files out of it.
                Assert.AreEqual(new[] { room }, assemblies.Select(Name).Where(f => f.StartsWith(Path.GetDirectoryName(room) + "/", StringComparison.Ordinal)).ToArray());
            }
            Assert.AreEqual(new[] { "Game/App/Logic/SceneNames.cs" }, Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories)
                .Where(f => !IsTest(f) && !Rooms.Any(r => Name(f).StartsWith(Path.GetDirectoryName(r) + "/", StringComparison.Ordinal)) && Regex.IsMatch(File.ReadAllText(f), "SceneNames\\.ArtLab|[\"/ ]ArtLab(\"|\\.unity)"))
                .Select(Name).ToArray());
        }
    }
}
