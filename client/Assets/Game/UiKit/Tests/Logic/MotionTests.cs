using System.Collections.Generic;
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
            Assert.AreEqual(.38f, m.Darkness(0), .0001f);
            Assert.AreEqual(.96f, m.Released(0, .96f), .0001f);
            Assert.That(m.Released(70, .96f), Is.GreaterThan(1.005f), "no overshoot");
            Assert.AreEqual(1f, m.Released(120, .96f), .0001f);

            Assert.AreEqual(0f, m.PageArrived(0));
            Assert.AreEqual(1f, m.PageArrived(170), .0001f, "a new page is there after .17 s");
            Assert.That(m.PageArrived(40), Is.GreaterThan(.5f), "it starts fast");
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

        /// <summary>The film of the reference, 326.7 s: 38% darker in the first picture under the finger, and bright again within .1 s. A quick tap is seen as well.</summary>
        [Test]
        public void DarkAtOnce()
        {
            var stage = new Stage(new Motion(KitFiles.Plain()), new[] { new Element { Id = "A", Part = "main-button" }, new Element { Id = "Figure", Part = "art", HitNumbers = new float[] { 0, 0, 9, 9 } } }, 0);
            Assert.AreEqual(0f, stage.PoseOf("A", 999).Dark);
            stage.Press("A", 1000);
            foreach (var time in new[] { 1000f, 1017, 1500 }) Assert.AreEqual(.38f, stage.PoseOf("A", time).Dark, .001f, "at " + time);
            stage.Release("A", 1500);
            Assert.That(stage.PoseOf("A", 1517).Dark, Is.InRange(.2f, .38f), "a tap within one picture would not be seen");
            Assert.That(stage.PoseOf("A", 1560).Dark, Is.InRange(.01f, .25f));
            Assert.AreEqual(0f, stage.PoseOf("A", 1600).Dark);
            stage.Press("Figure", 2000);
            Assert.AreEqual(0f, stage.PoseOf("Figure", 2017).Dark, "a whole figure only has the light at the finger");
        }

        /// <summary>A grid comes as one block (327.17), what stands above it or below it has its own step. A stage with its magnifier is a row and no grid.</summary>
        [Test]
        public void AGridIsOneBlock()
        {
            static Element At(string id, string part, float x, float y, float wide, float high) => new Element { Id = id, Part = part, At = "list", Numbers = new[] { x, y, wide, high } };
            var parts = new List<Element> { At("Head", "panel", 20, 400, 1000, 80) };
            for (var i = 0; i < 20; i++) parts.Add(At("Card " + i, "unit-card", 36 + 204 * (i % 5), 500 + 184 * (i / 5), 168, 168));
            parts.Add(At("Foot", "panel", 20, 1300, 1000, 80));
            var stage = new Stage(new Motion(KitFiles.Plain()), parts, 0);
            foreach (var time in new[] { 20f, 60, 100, 150 })
                for (var i = 1; i < 20; i++) Assert.AreEqual(stage.PoseOf("Card 0", time), stage.PoseOf("Card " + i, time), i + " at " + time);
            Assert.That(stage.PoseOf("Card 0", 60).Side, Is.GreaterThan(stage.PoseOf("Head", 60).Side));
            Assert.That(stage.PoseOf("Foot", 110).Side, Is.GreaterThan(stage.PoseOf("Card 19", 110).Side));
            parts.Clear();
            foreach (var i in new[] { 0, 1 })
            {
                parts.Add(At("Row " + i, "list-row", 20, 1400 + 200 * i, 1040, 180));
                foreach (var b in new[] { 0, 1 }) parts.Add(At("Row " + i + "/" + b, "second-button", 500 + 260 * b, 1440 + 200 * i, 240, 100));
            }
            stage = new Stage(new Motion(KitFiles.Plain()), parts, 0);
            Assert.That(stage.PoseOf("Row 1", 70).Side, Is.GreaterThan(stage.PoseOf("Row 0", 70).Side));
            Assert.AreEqual(stage.PoseOf("Row 1", 70), stage.PoseOf("Row 1/1", 70));
        }

        /// <summary>All of a new page but its list comes from the right together, and stands before the last row does.</summary>
        [Test]
        public void APageComesAsOneBlock()
        {
            var parts = new[] { "Title", "Words", "Main" }.Select((id, i) => new Element { Id = id, Part = "panel", At = "top", Numbers = new float[] { 0, 200 * i, 900, 150 } })
                .Concat(Enumerable.Range(1, 5).Select(i => new Element { Id = "Row " + i, Part = "list-row", At = "list", Numbers = new float[] { 0, 800 + 150 * i, 900, 140 } })).ToArray();
            var stage = new Stage(new Motion(KitFiles.Plain()), parts, 0);
            foreach (var time in new[] { 0f, 30, 80, 150 })
            {
                Assert.That(stage.PoseOf("Title", time).Side, Is.GreaterThan(0f), "from the right, at " + time);
                Assert.AreEqual((0f, 1f), (stage.PoseOf("Title", time).Move, stage.PoseOf("Title", time).Alpha), "not from below and not out of nothing");
                foreach (var id in new[] { "Words", "Main" }) Assert.AreEqual(stage.PoseOf("Title", time), stage.PoseOf(id, time), id);
            }
            Assert.AreEqual(Pose.Still, stage.PoseOf("Title", 170));
            Assert.That(stage.PoseOf("Row 5", 170).Side, Is.GreaterThan(0f), "the rows come one after another");
        }

        [Test]
        public void AFingerNeverWaits()
        {
            var layout = KitFiles.Layout("home");
            var stage = new Stage(new Motion(KitFiles.Plain()), layout.Elements, 0);
            Assert.That(stage.PoseOf("Quests", 0).Side, Is.GreaterThan(1000f), "nothing opened");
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
            Assert.That(stage.PoseOf("A", 1001).RingAlpha, Is.GreaterThan(.9f), "the light comes with the finger, not when it leaves");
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
            Assert.AreEqual(units.PoseOf("Unit 1", 40), units.PoseOf("Unit 6", 40), "a grid is one block: 327.17 s of the film (T-251), it was a step for each row before");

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
