using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Game.FramePlayer.Tests
{
    public sealed class FramePlayerTests
    {
        /// <summary>Straight from 15.6 of the spec: frames, where the loop goes back to (0: none), hit frame (0: none).</summary>
        [TestCase("idle", 24, 1, 0)]
        [TestCase("move", 16, 1, 0)]
        [TestCase("basic_1", 12, 0, 5)]
        [TestCase("basic_2", 12, 0, 5)]
        [TestCase("basic_3", 12, 0, 5)]
        [TestCase("skill", 20, 0, 9)]
        [TestCase("arts", 30, 0, 14)]
        [TestCase("true_arts", 36, 0, 18)]
        [TestCase("super_arts", 36, 0, 18)]
        [TestCase("hit", 6, 0, 0)]
        [TestCase("guard", 8, 0, 0)]
        [TestCase("victory", 24, 13, 0)]
        [TestCase("ko", 16, 0, 0)]
        public void TimingTable(string action, int frames, int loopFrom, int hit)
        {
            // The puppet of the art tools, as the real packer wrote it. It has an effect on frame 2 of every attack.
            var figure = DrawnUnits.Read(DrawnUnits.Unit);
            Assert.AreEqual(13, figure.Actions.Count, "an action without a row in this table");
            var (player, heard) = Listen(figure);
            Assert.IsTrue(player.Play(action));
            Assert.AreEqual(1, player.Frame, "the first picture is there at once");

            // Two and a half times through, on a screen with 60 pictures a second. "seen" has a line for each of them.
            var seen = new List<(double Time, int Frame)>();
            var total = frames * 5 / 2;
            for (var tick = 0; tick <= total * 60 / 24; tick++)
            {
                player.Advance(tick == 0 ? 0 : 1 / 60.0);
                seen.Add((tick / 60.0, player.Frame));
            }
            int Expected(int step) => step < frames ? step + 1 : loopFrom == 0 ? frames : (step - frames) % (frames - loopFrom + 1) + loopFrom;
            foreach (var (time, frame) in seen) Assert.AreEqual(Expected((int)Math.Floor(time * 24 + 1e-6)), frame, $"after {time:0.000} seconds");
            Assert.AreEqual(loopFrom == 0, player.Ended);

            var expected = new List<string>();
            if (hit > 0) expected.AddRange(new[] { $"{action} 2: Effect fx_test", $"{action} {hit}: Hit" });
            if (loopFrom == 0) expected.Add($"{action} {frames}: End");
            Assert.AreEqual(expected, heard.Select(h => h.Event.ToString()).ToArray(), "each once, in this order");
            foreach (var (e, shown) in heard) Assert.AreEqual(e.Frame, shown, $"{e} came while another frame was shown");
        }

        /// <summary>The hit comes with the picture that starts 8/24 of a second after the action, not before and not later.</summary>
        [Test]
        public void TheHitComesAtItsMoment()
        {
            var (player, heard) = Listen(DrawnUnits.Read(DrawnUnits.Unit));
            player.Play("skill");
            player.Advance(8 / 24.0 - 0.001);
            Assert.AreEqual(8, player.Frame);
            Assert.IsFalse(heard.Any(h => h.Event.Kind == FrameEventKind.Hit));
            player.Advance(0.001);
            Assert.AreEqual(9, player.Frame);
            Assert.AreEqual(FrameEventKind.Hit, heard.Last().Event.Kind);
            Assert.AreEqual(8 / 24.0, player.Action!.StartOf(9));
            Assert.AreEqual(20 / 24.0, player.Action.Seconds);
        }

        /// <summary>In whatever pieces the time comes, the same things happen in the same order.</summary>
        [TestCase(1 / 24.0)]
        [TestCase(1 / 30.0)]
        [TestCase((double)(1 / 24f))]
        [TestCase((double)(1 / 60f))]
        [TestCase(1 / 1000.0)]
        [TestCase(0.35)]
        [TestCase(30)]
        public void AnyStep(double step)
        {
            var (player, heard) = Listen(DrawnUnits.Read(DrawnUnits.Unit));
            player.Play("skill");
            player.Happened += e => { if (e.Kind == FrameEventKind.End) player.Play(e.Action == "skill" ? "arts" : "idle"); };
            var left = 30.0;
            for (; left > 1e-9; left -= step) player.Advance(Math.Min(step, left));
            Assert.AreEqual(new[] { "skill 2: Effect fx_test", "skill 9: Hit", "skill 20: End", "arts 2: Effect fx_test", "arts 14: Hit", "arts 30: End" },
                heard.Select(h => h.Event.ToString()).ToArray());
            // 50 frames of attacks, then idle: what was left of a long step went on into the next action. 30 seconds are 720 frames.
            Assert.AreEqual("idle", player.Action!.Name);
            Assert.AreEqual((720 - 50) % 24 + 1, player.Frame);
        }

        /// <summary>Each step is a hair short of a frame, for over half an hour. The hair is not given away.</summary>
        [Test]
        public void TheClockDoesNotDrift()
        {
            var player = new ActionPlayer(DrawnUnits.Read(DrawnUnits.Unit));
            player.Play("idle");
            const double step = 1 / 24.0 - 0.9e-6;
            for (var i = 0; i < 50_000; i++) player.Advance(step);
            Assert.AreEqual((int)Math.Floor(50_000 * step * 24) % 24 + 1, player.Frame);
        }

        /// <summary>A figure that nobody listens to stood still for ever at its first event, and Unity with it. In a task: a red test must end.</summary>
        [TestCase("basic_1")] // an effect, a hit and an end
        [TestCase("idle")]
        public void NobodyHasToListen(string action)
        {
            var player = new ActionPlayer(DrawnUnits.Read(DrawnUnits.Unit));
            player.Play(action);
            Assert.IsTrue(Task.Run(() => player.Advance(2)).Wait(TimeSpan.FromSeconds(20)), "it never comes back");
            Assert.AreEqual(action == "idle" ? 1 : 12, player.Frame);
            Assert.AreEqual(action != "idle", player.Ended);
        }

        [Test]
        public void SpeedAndPauseComeFromOutside()
        {
            var (player, heard) = Listen(DrawnUnits.Read(DrawnUnits.Unit));
            player.Play("skill");
            player.Speed = 2;
            player.Advance(3 / 24.0);
            Assert.AreEqual(7, player.Frame);
            player.Speed = 0.25;
            player.Advance(4 / 24.0);
            Assert.AreEqual(8, player.Frame);

            // The sim waits for a cut-in: nothing moves, nothing is heard, and nothing is made up for afterwards.
            player.Paused = true;
            player.Advance(10);
            Assert.AreEqual(8, player.Frame);
            Assert.AreEqual(1, heard.Count);
            player.Paused = false;
            player.Speed = 0;
            player.Advance(10);
            Assert.AreEqual(8, player.Frame);
            player.Speed = 1;
            player.Advance(1 / 24.0);
            Assert.AreEqual(9, player.Frame);

            foreach (var wrong in new[] { -1, double.NaN, double.PositiveInfinity })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => player.Speed = wrong);
                Assert.Throws<ArgumentOutOfRangeException>(() => player.Advance(wrong));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => player.Speed = 100.1);
            Assert.AreEqual((1.0, 9), (player.Speed, player.Frame));
        }

        /// <summary>Every frame of a step is gone through: years of them would hold up the app for ever.</summary>
        [Test]
        public void AStepHasALimit()
        {
            var player = new ActionPlayer(DrawnUnits.Read(DrawnUnits.Unit));
            player.Play("idle");
            foreach (var wrong in new[] { 3600.1, 1e18 }) Assert.Throws<ArgumentOutOfRangeException>(() => player.Advance(wrong));
            Assert.AreEqual(1, player.Frame);
            player.Speed = 100;
            player.Advance(ActionPlayer.LongestStep);
        }

        /// <summary>What a battle does inside of an event: a hit stop, another action.</summary>
        [Test]
        public void AnEventMayChangeThePlayer()
        {
            var (player, heard) = Listen(DrawnUnits.Read(DrawnUnits.Unit));
            player.Happened += e =>
            {
                if (e.Kind == FrameEventKind.Hit) player.Paused = true;
                if (e.Kind == FrameEventKind.End) player.Play("idle");
            };
            player.Play("skill");
            player.Advance(100);
            Assert.AreEqual(9, player.Frame, "the hit stops the rest of a long step");
            player.Paused = false;
            player.Advance(11 / 24.0);
            Assert.AreEqual((20, "skill"), (player.Frame, player.Action!.Name));
            player.Advance(2 / 24.0);
            Assert.AreEqual((2, "idle"), (player.Frame, player.Action.Name));
            Assert.AreEqual(3, heard.Count);

            // Broken off: what was still to come of the old action never comes.
            player.Play("arts");
            player.Advance(5 / 24.0);
            player.Play("hit");
            heard.Clear();
            player.Advance(1);
            Assert.AreEqual(new[] { "hit 6: End" }, heard.Select(h => h.Event.ToString()).ToArray());

            player.Happened += _ => player.Advance(1);
            player.Play("hit");
            Assert.Throws<InvalidOperationException>(() => player.Advance(1));
        }

        [Test]
        public void AnActionThatIsNotThereChangesNothing()
        {
            var player = new ActionPlayer(DrawnUnits.Read(DrawnUnits.Boss));
            player.Advance(1);
            Assert.AreEqual(0, player.Frame);
            Assert.IsFalse(player.Play("true_arts"));
            Assert.IsTrue(player.Play("true_arts") || player.Play("basic_1"));
            Assert.IsFalse(player.Play("dance"));
            Assert.AreEqual("basic_1", player.Action!.Name);
            StringAssert.Contains("It has: idle, basic_1", Assert.Throws<KeyNotFoundException>(() => player.Figure.Action("dance"))!.Message);
        }

        [Test]
        public void ShowTellsNothing()
        {
            var (player, heard) = Listen(DrawnUnits.Read(DrawnUnits.Unit));
            Assert.Throws<InvalidOperationException>(() => player.Show(1));
            player.Play("skill");
            player.Show(9);
            player.Advance(0);
            Assert.AreEqual((9, 0), (player.Frame, heard.Count));
            player.Advance(1 / 24.0);
            Assert.AreEqual(10, player.Frame);
            Assert.Throws<ArgumentOutOfRangeException>(() => player.Show(21));
            Assert.Throws<ArgumentOutOfRangeException>(() => player.Show(0));
        }

        /// <summary>Two sets, packed each by itself, with one parts.json (ruling R21).</summary>
        [Test]
        public void BossParts()
        {
            var figure = DrawnUnits.Read(DrawnUnits.Boss);
            Assert.AreEqual(new[] { "boss_drawn_arm", "boss_drawn_body" }, figure.Parts.Select(p => p.Set.Name).ToArray());
            Assert.AreEqual(new[] { 1, 0 }, figure.Parts.Select(p => p.Depth).ToArray());
            Assert.AreEqual(new ArtPoint(-60, 20), figure.Parts[0].Place, "20 up in the file is 20 up here, where y goes up");
            Assert.AreEqual((768, 768), (figure.Parts[0].Set.Width, figure.Height));

            // One clock, 12 frames a second: both parts show the same frame, so there is only one number. The hit lands once.
            var (player, heard) = Listen(figure);
            player.Play("basic_1");
            Assert.AreEqual((6, 0.5), (player.Action!.Frames, player.Action.Seconds));
            player.Advance(2 / 12.0);
            Assert.AreEqual(3, player.Frame);
            Assert.AreEqual(1, heard.Count(h => h.Event.Kind == FrameEventKind.Hit));

            // Both parts have an effect at their own hand: [268, 420] on a canvas with the ground at [384, 688].
            var effects = heard.Where(h => h.Event.Kind == FrameEventKind.Effect).Select(h => h.Event).ToArray();
            Assert.AreEqual(new[] { new ArtPoint(-116 - 60, 268 + 20), new ArtPoint(-116, 268) }, effects.Select(e => e.Place).ToArray());
            Assert.AreEqual("weapon", effects[0].At);
        }

        [TestCase("{\"parts\":[{\"set\":\"a\",\"offset\":[0,0],\"depth\":0}]}", "2 or 3 parts")]
        [TestCase("{\"parts\":[{\"set\":\"a\",\"offset\":[0,0],\"depth\":0},{\"set\":\"a\",\"offset\":[0,0],\"depth\":1}]}", "the same set twice")]
        [TestCase("{\"parts\":[{\"set\":\"a\",\"offset\":[0,0],\"depth\":1},{\"set\":\"b\",\"offset\":[0,0],\"depth\":1}]}", "the same depth")]
        [TestCase("{\"parts\":[{\"set\":\"../a\",\"offset\":[0,0],\"depth\":0},{\"set\":\"b\",\"offset\":[0,0],\"depth\":1}]}", "parts 1: 'set' must be the name of a folder")]
        [TestCase("{\"parts\":[{\"set\":\"a\",\"offset\":[0],\"depth\":0},{\"set\":\"b\",\"offset\":[0,0],\"depth\":1}]}", "parts 1, offset: must be 2 numbers")]
        [TestCase("{\"parts\":[{\"set\":\"a\",\"offset\":[0,0],\"depth\":0},{\"set\":\"slow\",\"offset\":[0,0],\"depth\":1}]}", "All parts run on one clock")]
        [TestCase("{\"parts\":[{\"set\":\"a\",\"offset\":[0,0],\"depth\":0},{\"set\":\"short\",\"offset\":[0,0],\"depth\":1}]}", "'hit' is not the same in a and short")]
        [TestCase("{\"parts\":[{\"set\":\"a\",\"offset\":[0,0],\"depth\":0},{\"set\":\"more\",\"offset\":[0,0],\"depth\":1}]}", "'ko' is not the same in a and more")]
        [TestCase("no", "boss/parts.json is not JSON")]
        public void WrongPartsSayWhy(string parts, string why)
        {
            string Set(string name) => name switch
            {
                "slow" => Small().Replace("\"fps\":24", "\"fps\":12"),
                "short" => Small().Replace("\"frames\":2", "\"frames\":1").Replace("\"hits\":[2]", "\"hits\":[]").Replace("," + Sprite + "]", "]"),
                "more" => Small().Replace("\"actions\":{", "\"actions\":{\"ko\":{\"frames\":1,\"loop\":false,\"hits\":[],\"effects\":[],\"sprites\":[" + Sprite + "]},"),
                _ => Small(),
            };
            StringAssert.Contains(why, Assert.Throws<FormatException>(() => Figure.Read("boss", parts, Set))!.Message);
        }

        private const string Sprite = "{\"atlas\":0,\"rect\":[3,5,20,40],\"offset\":[90,60]}";

        /// <summary>The smallest animation.json there is: canvas 200 x 100, ground at [100, 90], atlas 60 x 120.</summary>
        private static string Small() => "{\"unit\":\"x\",\"fps\":24,\"pivot\":[100,90],\"frame_size\":[200,100],\"atlases\":[{\"file\":\"atlas_0.png\",\"size\":[60,120]}],"
            + "\"anchors\":{\"weapon\":[80,30.5]},\"new_key\":1,\"actions\":{\"hit\":{\"frames\":2,\"loop\":false,\"hits\":[2],\"effects\":[{\"frame\":1,\"id\":\"fx\",\"at\":\"weapon\"}],"
            + "\"sprites\":[" + Sprite + "," + Sprite + "]}}}";

        /// <summary>The files count y from the top, Unity from the bottom.</summary>
        [Test]
        public void PicturesLieWhereUnityLooks()
        {
            var action = FrameSet.Read(Small(), "x").Actions["hit"];
            var picture = action.Pictures[0];
            Assert.AreEqual((0, 3, 120 - 5 - 40, 20, 40), (picture.Atlas, picture.X, picture.Y, picture.Width, picture.Height));
            // The canvas column 100 is 10 right of the picture's left side, 90. The ground, 90, is 10 above its lower side, 100.
            Assert.AreEqual((0.5, 0.25), (picture.PivotX, picture.PivotY));
            Assert.AreSame(picture, action.Pictures[1], "a held pose is one picture");
            Assert.AreEqual(new ArtPoint(-20, 59.5), action.Effects[0].Place);
        }

        [TestCase("\"frames\":2", "\"frames\":3", "x/animation.json, actions, hit: 3 frames, but 2 sprites")]
        [TestCase("\"hits\":[2]", "\"hits\":[0]", "hits 1: must be a whole number from 1 to 2")]
        [TestCase("\"hits\":[2]", "\"hits\":[3]", "hits 1: must be a whole number from 1 to 2")]
        [TestCase("\"hits\":[2]", "\"hits\":[99999999999999999999999]", "hits 1: must be a whole number from 1 to 2")]
        [TestCase("\"frame\":1", "\"frame\":3", "effects 1, frame: must be a whole number from 1 to 2")]
        [TestCase("\"at\":\"weapon\"", "\"at\":\"tail\"", "nobody knows the place 'tail'")]
        [TestCase("[3,5,20,40]", "[3,81,20,40]", "sprites 1: 'rect' does not lie in its atlas")]
        [TestCase("[3,5,20,40]", "[3,5,20.5,40]", "sprites 1, rect: must be whole numbers")]
        [TestCase("\"atlas\":0", "\"atlas\":1", "sprites 1, atlas: must be a whole number from 0 to 0")]
        [TestCase("\"loop\":false", "\"loop\":true,\"loop_from\":3", "loop_from: must be a whole number from 1 to 2")]
        [TestCase("\"loop\":false", "\"loop\":\"no\"", "loop: must be true or false")]
        [TestCase("\"fps\":24", "\"fps\":0", "x/animation.json, fps: must be a whole number")]
        [TestCase("\"fps\":24,", "", "x/animation.json: 'fps' is missing")]
        [TestCase("atlas_0.png", "../atlas_0.png", "needs a plain file name")]
        public void AWrongFileSaysWhere(string good, string bad, string why)
        {
            StringAssert.Contains(good, Small());
            StringAssert.Contains(why, Assert.Throws<FormatException>(() => FrameSet.Read(Small().Replace(good, bad), "x"))!.Message);
        }

        private static (ActionPlayer Player, List<(FrameEvent Event, int Shown)> Heard) Listen(Figure figure)
        {
            var player = new ActionPlayer(figure);
            var heard = new List<(FrameEvent, int)>();
            player.Happened += e => heard.Add((e, player.Frame));
            return (player, heard);
        }
    }
}
