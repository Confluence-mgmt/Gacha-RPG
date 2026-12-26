using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>The times of design add-on 7.1, and that no movement ever keeps a finger waiting.</summary>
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
            Assert.AreEqual(160f, m.CloseTime);
            Assert.AreEqual(1f, m.Left(160), .0001f);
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
            Assert.AreEqual((0f, 0f), m.Ring(420));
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
            Assert.IsTrue(stage.Gone(1160));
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
    }
}
