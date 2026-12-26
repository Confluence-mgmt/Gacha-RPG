using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>The times of docs/REFERENCE_TOUR.md, and of design add-on 7.1 where it is silent, and that no movement ever keeps a finger waiting.</summary>
    public sealed class MotionTests
    {
        [Test]
        public void MenuTimes()
        {
            var look = KitFiles.Plain();
            var m = new Motion(look);
            Assert.AreEqual(1f, m.Pressed(0));
            Assert.AreEqual(.96f, m.Pressed(80), .0001f, "a touch answers within 80 ms");
            Assert.That(m.Pressed(40), Is.LessThan(.975f), "it starts late");
            Assert.That(m.Darkness(80), Is.GreaterThan(.1f));
            Assert.AreEqual(.96f, m.Released(0, .96f), .0001f);
            Assert.That(m.Released(70, .96f), Is.GreaterThan(1.005f), "no overshoot");
            Assert.AreEqual(1f, m.Released(120, .96f), .0001f);

            foreach (var parts in new[] { 1, 3, 8, 60 })
            {
                Assert.AreEqual(1f, m.Arrived(250, parts - 1, parts), .0001f, parts + " parts are not there after 250 ms");
                Assert.AreEqual(0f, m.Arrived(0, 0, parts));
            }
            Assert.AreEqual(m.Arrived(100, 0, 4), m.Arrived(130, 1, 4), .0001f, "30 ms from one part to the next");
            Assert.That(m.Arrived(50, 0, 1), Is.GreaterThan(.5f), "it starts fast");
            Assert.AreEqual(200f, m.CloseTime, "docs/REFERENCE_TOUR.md: 0.2 s to the right");
            Assert.AreEqual(1f, m.Left(200), .0001f);
            Assert.AreEqual(.96f, m.PopUp(0), .0001f);
            Assert.AreEqual(1f, m.PopUp(200), .0001f);
            foreach (var to in new long[] { 1, 100, 1_000_000, 9_000_000_000 }) Assert.That(m.RollTime(0, to), Is.InRange(400f, 900f));
            Assert.AreEqual(1388, m.Rolled(1204, 1388, m.RollTime(1204, 1388)));
            Assert.AreEqual(1204, m.Rolled(1204, 1388, 0));
            Assert.AreEqual(600f, look.Time("reward"));
            Assert.AreEqual(1f, m.Lost(300), "what was lost stays visible for a moment");
            Assert.AreEqual(0f, m.Lost(800), .0001f);

            // The light of a tap: out, weaker and weaker, gone.
            Assert.AreEqual((0f, 0f), m.Ring(-1));
            Assert.AreEqual((0f, 0f), m.Ring(350));
            Assert.That(m.Ring(300).Way, Is.GreaterThan(m.Ring(100).Way));
            Assert.That(m.Ring(300).Alpha, Is.LessThan(m.Ring(100).Alpha - .3f));
        }

        [Test]
        public void AFingerNeverWaits()
        {
            var layout = KitFiles.Layout("home");
            var stage = new Stage(new Motion(KitFiles.Plain()), layout.Elements, 0);
            Assert.That(stage.PoseOf("Quests", 0).Alpha, Is.LessThan(.01f), "nothing opened");
            foreach (var e in layout.Elements.Where(Parts.Answers))
            {
                Assert.IsTrue(stage.Press(e.Id, 0), e.Id + " waits for the opening");
                Assert.IsTrue(stage.Release(e.Id, 1), e.Id);
            }
            // The next tap while the last one still swings back.
            Assert.IsTrue(stage.Press("Quests", 20));
            Assert.IsTrue(stage.Release("Quests", 40));
            // On its way out a screen takes no more taps, or two would open.
            stage.Close(1000);
            Assert.IsFalse(stage.Press("Quests", 1010));
            Assert.IsFalse(stage.Gone(1100));
            Assert.IsTrue(stage.Gone(1200));
        }

        /// <summary>Two fingers down, one opens the next screen: the other must not open a second one over it.</summary>
        [Test]
        public void ASecondFingerDoesNotTapWhatIsLeaving()
        {
            var stage = new Stage(new Motion(KitFiles.Plain()), KitFiles.Layout("home").Elements, 0);
            Assert.IsTrue(stage.Press("Quests", 900));
            Assert.IsTrue(stage.Press("Raid", 910));
            Assert.IsTrue(stage.Release("Quests", 950));
            stage.Close(950);
            Assert.IsFalse(stage.Release("Raid", 960));
        }

        [Test]
        public void ATapIsATapOnlyOnThePart()
        {
            var stage = new Stage(new Motion(KitFiles.Plain()), new[]
            {
                new Element { Id = "A", Part = "main-button" }, new Element { Id = "Locked", Part = "main-button", State = State.Disabled },
                new Element { Id = "Panel", Part = "panel" }, new Element { Id = "Soon", Part = "main-button", State = State.Loading },
            }, 0);
            Assert.IsTrue(stage.Press("A", 1000));
            Assert.AreEqual(.96f, stage.PoseOf("A", 1100).Scale, .0001f);
            Assert.That(stage.PoseOf("A", 1100).Dark, Is.GreaterThan(.1f));
            Assert.IsFalse(stage.Release("A", 1200, inside: false), "the finger slid off");
            Assert.AreEqual(0f, stage.PoseOf("A", 1300).RingAlpha, "no ring without a tap");
            Assert.IsFalse(stage.Release("A", 1300), "it was not pressed");
            foreach (var id in new[] { "Locked", "Panel", "Soon" }) Assert.IsFalse(stage.Press(id, 1000), id);
            stage.Press("A", 2000);
            Assert.IsTrue(stage.Release("A", 2100));
            Assert.That(stage.PoseOf("A", 2150).RingAlpha, Is.GreaterThan(.5f));
            Assert.AreEqual(Pose.Still, stage.PoseOf("A", 3000));
            // Pressed, and locked while the finger is down: no tap.
            stage.Press("A", 4000);
            stage.Change(new Element { Id = "A", Part = "main-button", State = State.Disabled });
            Assert.IsFalse(stage.Release("A", 4050));
        }

        /// <summary>
        /// Rows from the right, 0.05 s apart, all there after 0.3 s and a little. The old page goes to the right in 0.2 s. The frame of
        /// the menus stands still. Between menus and quest places 0.15 s to black and 0.2 s back.
        /// </summary>
        [Test]
        public void PagesComeAndGoLikeTheTour()
        {
            var m = new Motion(KitFiles.Plain());
            Assert.AreEqual(m.RowArrived(100, 0), m.RowArrived(150, 1), .0001f);
            for (var row = 0; row < 60; row++)
            {
                Assert.AreEqual(1f, m.RowArrived(300, row), .001f, "row " + row);
                foreach (var time in new[] { 30f, 60f, 120f, 200f, 260f })
                    Assert.That(m.RowArrived(time, row + 1), Is.LessThanOrEqualTo(m.RowArrived(time, row)), "row " + (row + 1) + " is there before the one above it");
            }

            var layout = KitFiles.Layout("stages");
            var stage = new Stage(m, layout.Elements, 0);
            Assert.AreEqual(1080f, stage.PoseOf("Row 1", 0).Side, .01f);
            Assert.IsTrue(stage.Press("Row 1", 0), "a row on its way in can be tapped");
            Assert.AreEqual(Pose.Still, stage.PoseOf("Top", 0));
            Assert.AreEqual(Pose.Still, stage.PoseOf("Tabs/Shop", 0));
            stage.Close(1000);
            Assert.AreEqual(1080f, stage.PoseOf("Title", 1200).Side, .01f);
            Assert.AreEqual(Pose.Still, stage.PoseOf("Top", 1100));

            // What stands beside each other comes as one: the magnifier with its stage, five units together.
            foreach (var time in new[] { 30f, 60f, 120f })
                Assert.AreEqual(stage.PoseOf("Row 2", time), stage.PoseOf("Row 2/Look", time));
            Assert.That(stage.PoseOf("Row 2", 60).Side, Is.GreaterThan(stage.PoseOf("Row 1", 60).Side));
            var units = new Stage(m, KitFiles.Layout("units").Elements, 0);
            Assert.AreEqual(units.PoseOf("Unit 1", 40), units.PoseOf("Unit 5", 40));
            Assert.AreEqual(units.PoseOf("Unit 1", 40).Side, units.PoseOf("Unit 6", 90).Side, .01f);

            var fade = new Stage(m, layout.Elements, 0, Way.Fade);
            Assert.AreEqual(.5f, fade.PoseOf("Top", 100).Alpha, .0001f);
            Assert.AreEqual(1f, fade.PoseOf("Top", 200).Alpha, .0001f);
            fade.Close(1000);
            Assert.IsFalse(fade.Gone(1149));
            Assert.IsTrue(fade.Gone(1150));
            Assert.AreEqual(0f, fade.PoseOf("Row 1", 1150).Alpha, .0001f);
        }

        /// <summary>The same page with other parts: what stood there does not come in again, but it leaves like all the rest.</summary>
        [Test]
        public void WhatStoodHereAlreadyIsSimplyThere()
        {
            var m = new Motion(KitFiles.Plain());
            foreach (var way in new[] { Way.Page, Way.Fade, Way.PopUp })
            {
                var parts = KitFiles.Layout("stages").Elements.Select(e => e.Copy()).ToArray();
                foreach (var e in parts) e.Held = e.Id != "Row 2";
                var stage = new Stage(m, parts, 0, way);
                Assert.AreEqual(Pose.Still, stage.PoseOf("Title", 0), way.ToString());
                Assert.AreEqual(Pose.Still, stage.PoseOf("Row 1", 0), way.ToString());
                Assert.AreNotEqual(Pose.Still, stage.PoseOf("Row 2", 0), way.ToString());
                stage.Close(1000);
                Assert.AreNotEqual(Pose.Still, stage.PoseOf("Row 1", 1100), way.ToString());
            }
        }

        /// <summary>A pop-up drops in as one, what lies behind it only gets dark, and a tap beside it is told too.</summary>
        [Test]
        public void APopUpDropsIn()
        {
            var layout = KitFiles.Layout("leave");
            var stage = new Stage(new Motion(KitFiles.Plain()), layout.Elements, 0, Way.PopUp);
            Assert.AreEqual(.96f, stage.PoseOf("Box", 0).Scale, .0001f);
            Assert.AreEqual(1f, stage.PoseOf("Box", 200).Scale, .0001f);
            Assert.IsTrue(stage.Press("Scrim", 0));
            Assert.AreEqual(Pose.Still, stage.PoseOf("Scrim", 100));
            Assert.IsTrue(stage.Release("Scrim", 120));
            stage.Close(200);
            Assert.AreEqual(0f, stage.PoseOf("Box", 400).Alpha, .0001f);
            Assert.AreEqual(0f, stage.PoseOf("Scrim", 400).Alpha, .0001f);
        }

        /// <summary>The knob follows the finger: put on the value it was given, its middle is under the finger again.</summary>
        [Test]
        public void ASliderFollowsTheFinger()
        {
            var box = new Box(100, 0, 400, 68);
            Assert.AreEqual(0f, Parts.SliderValue(box, 0));
            Assert.AreEqual(1f, Parts.SliderValue(box, 900));
            foreach (var x in new[] { 150f, 290f, 440f })
            {
                var e = new Element { Id = "S", Part = "slider", Value = Parts.SliderValue(box, x) };
                Assert.AreEqual(x, Parts.Build(e, box, KitFiles.Plain()).Single(p => p.Id == "S/Knob").Box.MiddleX, .01f);
            }
        }
    }
}
