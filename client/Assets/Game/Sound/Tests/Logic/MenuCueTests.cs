using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Audio.Tests
{
    /// <summary>A page that knows nothing of sounds, on the real desk and the real kit: everything on it is heard by itself.</summary>
    public sealed class MenuCueTests
    {
        private static PaperMenu Open(params MenuPlace[] more)
        {
            var menu = new PaperMenu(more.Prepend(new MenuPlace("Units", () => new Plain())).ToArray());
            menu.Start();
            return menu;
        }

        [Test]
        public void ThePagesSoundByThemselves()
        {
            using var menu = Open(new MenuPlace("Shop", () => new Plain()) { Feature = "Shop" });
            using var ear = new Ear();
            List<Cue> After(string id)
            {
                Assert.IsTrue(menu.Tap(id), id);
                return ear.Hear(menu.Pass, 1000);
            }

            Assert.IsEmpty(ear.Hear(menu.Pass, 1000), "nobody did anything");
            CollectionAssert.AreEqual(new[] { Cue.Page }, After("Tabs/Units"));
            CollectionAssert.AreEqual(new[] { Cue.Tap }, After("Nothing"));
            CollectionAssert.AreEqual(new[] { Cue.Refused }, After("Dull"));
            CollectionAssert.AreEqual(new[] { Cue.Tap }, After("Leads"), "dull too, but it leads on");
            CollectionAssert.AreEqual(new[] { Cue.Open }, After("Box"));
            CollectionAssert.AreEqual(new[] { Cue.Back }, After("Close"));
            CollectionAssert.AreEqual(new[] { Cue.Page }, After("Next"));
            CollectionAssert.AreEqual(new[] { Cue.Back }, After("Back"));
            menu.Desk.BackPressed();
            CollectionAssert.AreEqual(new[] { Cue.Back }, ear.Hear(menu.Pass, 1000), "the gesture of the phone too");

            menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Shop", Text = "Closed." });
            menu.Desk.Refresh();
            menu.Pass(100);
            CollectionAssert.AreEqual(new[] { Cue.Refused }, After("Tabs/Shop"));
            Assert.IsNotNull(menu.Desk.PopUp);
            menu.Desk.Close(menu.Desk.PopUp!);
            ear.Hear(menu.Pass, 1000);
            menu.Desk.Say("nobody_knows_this");
            CollectionAssert.AreEqual(new[] { Cue.Refused }, ear.Hear(menu.Pass, 1000), "also when the no comes later, from the server");
        }

        /// <summary>A finger that slips off, a part that is locked and the dark behind a box are no taps.</summary>
        [Test]
        public void WhatIsNoTapIsSilent()
        {
            using var menu = Open();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            using var ear = new Ear();
            menu.Swipe("Way", 1);
            menu.Pull("Rope", 200, true);
            menu.Desk.Fly(new Received());
            Assert.IsFalse(menu.Tap("Locked"));
            Assert.IsEmpty(ear.Hear(menu.Pass, 500));
            menu.Tap("Box");
            menu.Pass(500);
            ear.Hear(menu.Pass, 100);
            menu.Tap("Shade");
            Assert.IsEmpty(ear.Hear(menu.Pass, 500));
        }

        /// <summary>Claimed, there, and the number runs up: three events, one after the other.</summary>
        [Test]
        public void ARewardOnItsWay()
        {
            using var menu = Open();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            using var ear = new Ear();
            Plain.Claimed = () =>
            {
                var got = menu.Player.Got(FakePlayer.Goods(("gold", 5000)));
                menu.Desk.Fly(got, "Claim");
                menu.Desk.Player.Take(got);
            };
            menu.Tap("Claim");
            var heard = ear.Hear(menu.Pass, 3000);
            Assert.AreEqual(Cue.Claim, heard[0]);
            Assert.AreEqual(Cue.Coin, heard[1]);
            Assert.That(heard.Count, Is.GreaterThan(4));
            Assert.IsTrue(heard.Skip(2).All(c => c == Cue.Count), string.Join(", ", heard));
            // It does not run on.
            Assert.IsEmpty(ear.Hear(menu.Pass, 1000));
        }

        [Test]
        public void ThePageSaysItsMusic()
        {
            using var menu = Open(new MenuPlace("Summon", () => new Plain { Plays = Track.Summon }));
            using var ear = new Ear();
            menu.Tap("Tabs/Summon");
            menu.Pass(1000);
            Assert.AreEqual(Track.Summon, ear.Music);
            menu.Desk.Open(new Box(null));
            Assert.AreEqual(Track.Summon, ear.Music, "a box without any lets it go on");
            menu.Desk.Close(menu.Desk.PopUp!);
            menu.Desk.Open(new Box(Track.StoryCalm));
            Assert.AreEqual(Track.StoryCalm, ear.Music);
            menu.Desk.Close(menu.Desk.PopUp!);
            Assert.AreEqual(Track.Summon, ear.Music);
            menu.Pass(1000);
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            Assert.AreEqual(Track.Home, ear.Music);
        }

        private sealed class Plain : MenuPage
        {
            public static Action? Claimed { get; set; }
            public Track? Plays { get; set; }
            public override Track? Music => Plays;

            public override IEnumerable<Element> Parts()
            {
                var y = 500;
                foreach (var id in new[] { "Nothing", "Dull", "Leads", "Box", "Next", "Claim", "Way", "Locked", "Rope" })
                    yield return Make.Part(id, "second-button", "top", 100, y += 120, 400, 100, e =>
                    {
                        e.Text = "Go";
                        if (id == "Dull" || id == "Leads") (e.Tint, e.Leads) = ("off", id == "Leads");
                        if (id == "Way") e.Swipe = "Way";
                        if (id == "Rope") e.Pull = true;
                        if (id == "Locked") e.State = State.Disabled;
                    });
            }

            public override void Tapped(string id)
            {
                if (id == "Box") Desk.Open(new Box(null));
                if (id == "Next") Desk.Go(new Plain());
                if (id == "Claim") Claimed!();
            }
        }

        private sealed class Box : MenuPopUp
        {
            private readonly Track? _music;

            public Box(Track? music) => _music = music;

            public override Track? Music => _music;
            public override IEnumerable<Element> Parts() => new[] { Make.Part("Ground", "panel", "middle", 100, 800, 880, 700) };
        }
    }
}
