using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Pass.Tests
{
    public sealed class PassPageTests
    {
        /// <summary>Done when 4: the button is there while there is a pass, and its sign only while something can be taken.</summary>
        [Test]
        public void TheButtonOnHomeSaysWhenSomethingWaits()
        {
            using var stand = new PassStand();
            stand.Server.Points = FakePass.PerStep * 2;
            stand.Server.HasTaken(1);
            stand.Start();
            Assert.AreEqual(("Pass", "!"), (stand.Menu.Part("Pass").Text, stand.Menu.Part("Pass").Mark));
            stand.Tap("Pass");
            stand.Tap("Claim/Free/2");
            stand.Tap("Back");
            Assert.IsNull(stand.Menu.Part("Pass").Mark);

            // A mission that is claimed brings points, so the watch asks again by itself.
            stand.Server.Points += FakePass.PerStep;
            stand.Menu.Desk.Player.Take(new DailyReply { Daily = new DailyInfo { ServerTimeMs = stand.Menu.Server.TimeMs } });
            stand.Pass(500);
            Assert.AreEqual("!", stand.Menu.Part("Pass").Mark);
        }

        [Test]
        public void WithoutASeasonThereIsNoButton()
        {
            using var stand = new PassStand();
            stand.Server.Season = null;
            stand.Start();
            Assert.IsFalse(stand.Menu.Has("Pass"));

            using var away = new PassStand();
            away.Server.IsAway = true;
            away.Start();
            Assert.IsFalse(away.Menu.Has("Pass"), "nobody has said that there is one");
            away.Server.IsAway = false;
            away.Pass(PassWatch.Soon + 1000);
            Assert.IsTrue(away.Menu.Has("Pass"));
        }

        [Test]
        public void BeforeMissionsAreOpenItSaysWhy()
        {
            using var stand = new PassStand();
            stand.Menu.Player.Progress = new ProgressInfo { Session = stand.Menu.Player.Progress.Session, Unlocks = new[] { new UnlockInfo { What = Unlock.DailyMissions, Open = false, Rank = 3 } } };
            stand.Start();
            Assert.AreEqual("off", stand.Menu.Part("Pass").Tint);
            stand.Tap("Pass");
            Assert.IsInstanceOf<MessagePopUp>(stand.Menu.Desk.PopUp);
        }

        /// <summary>The page opens where something happens, and arrows and a finger turn it.</summary>
        [Test]
        public void ItOpensAtTheStepOneIsOn()
        {
            using var stand = new PassStand();
            stand.Server.Points = FakePass.PerStep * 12 + 10;
            stand.Server.HasTaken(12);
            stand.Start();
            stand.Tap("Pass");
            Assert.AreEqual("11 12 13 14 15", stand.Steps());
            Assert.AreEqual(("12", "10/25 points", "19 d left"), (stand.Menu.Part("Now/Number").Text, stand.Menu.Part("Now/Points").Text, stand.Menu.Part("Left").Text));
            Assert.AreEqual(("Crystals x3", "At step 20"), (stand.Menu.Part("Prize/Count").Text, stand.Menu.Part("Prize/Step").Text), "the next crystals");
            Assert.IsFalse(stand.Menu.Has("Main"), "nothing waits");
            stand.Tap("Next");
            Assert.AreEqual("16 17 18 19 20", stand.Steps());
            Assert.AreEqual("16 to 20", stand.Menu.Part("Pages").Text);
            for (var i = 0; i < 5; i++) stand.Tap("Before");
            Assert.AreEqual(("1 2 3 4 5", false, true), (stand.Steps(), stand.Menu.Has("Before"), stand.Menu.Has("Next")));
            for (var i = 0; i < 9; i++) stand.Tap("Next");
            Assert.AreEqual(("26 27 28 29 30", true, false), (stand.Steps(), stand.Menu.Has("Before"), stand.Menu.Has("Next")));
        }

        [Test]
        public void WhatWaitsLongestIsSeenFirst()
        {
            using var stand = new PassStand();
            stand.Server.Points = FakePass.PerStep * 12;
            stand.Server.HasTaken(3);
            stand.Start();
            stand.Tap("Pass");
            Assert.AreEqual("1 2 3 4 5", stand.Steps());
            Assert.IsTrue(stand.Menu.Has("Claim/Free/4"));
            Assert.AreEqual("Claimed", stand.Menu.Part("Free/3/State").Text);
        }

        /// <summary>One tap is one request, also when a finger is faster than the answer, and the page stays where it is.</summary>
        [Test]
        public void AStormOfTapsAsksOnce()
        {
            using var stand = new PassStand();
            stand.Server.Points = FakePass.PerStep * 3;
            stand.Start();
            stand.Tap("Pass");
            stand.Menu.Hold = true;
            for (var i = 0; i < 10; i++) stand.Menu.Tap("Claim/Free/2");
            stand.Menu.Tap("Claim/Free/1");
            stand.Menu.Hold = false;
            stand.Pass(1500);
            Assert.AreEqual(("pass_01", 2, false), stand.Server.Asked.Select(r => (r.Season, r.Step, r.Paid)).Single());
            Assert.IsFalse(stand.Menu.Has("Claim/Free/2"));
            Assert.IsTrue(stand.Tap("Main"));
            Assert.IsFalse(stand.Menu.Has("Main"), "all of it is taken");
            Assert.AreEqual(("1 2 3 4 5", 0), (stand.Steps(), stand.Watch.Ready));
        }

        /// <summary>Another phone took it: the player reads why, and sees how it stands.</summary>
        [Test]
        public void WhatIsTakenElsewhereIsSaid()
        {
            using var stand = new PassStand();
            stand.Server.Points = FakePass.PerStep;
            stand.Start();
            stand.Tap("Pass");
            stand.Server.HasTaken(1);
            stand.Tap("Claim/Free/1");
            Assert.AreEqual("You have claimed this already.", ((MessagePopUp)stand.Menu.Desk.PopUp!).Says);
            stand.Tap("Close");
            Assert.IsFalse(stand.Menu.Has("Claim/Free/1"));
        }

        /// <summary>Done when 2: seen, locked, and no way to pay. No text of the page names a price, and none of its buttons leads to one.</summary>
        [Test]
        public void ThePaidRowIsSeenAndClosed()
        {
            using var stand = new PassStand();
            stand.Server.Points = FakePass.PerStep * 3;
            stand.Start();
            stand.Tap("Pass");
            for (var step = 1; step <= 5; step++)
            {
                Assert.AreEqual("icon_lock", stand.Menu.Part($"Paid/{step}/Sign").Art);
                Assert.IsFalse(stand.Menu.Has("Claim/Paid/" + step));
            }
            stand.Tap("PaidInfo");
            StringAssert.Contains("closed for now", ((MessagePopUp)stand.Menu.Desk.PopUp!).Says);
            stand.Tap("Close");
            stand.Tap("Main");
            Assert.AreEqual("icon_lock", stand.Menu.Part("Paid/1/Sign").Art);

            var words = File.ReadAllText(Path.Combine(PaperMenu.Repo, "strings/text/pass.en.json"));
            Assert.IsFalse(Regex.IsMatch(words, @"[$€£¥]|\d[.,]\d\d\b|\bprice\b|\bbuy\b|\bhurry\b|\bonly\b|\blast chance\b|% ?off", RegexOptions.IgnoreCase), "no price, no pressure");
        }

        /// <summary>For the day on which it can be had.</summary>
        [Test]
        public void WhoHasThePaidRowClaimsBoth()
        {
            using var stand = new PassStand();
            (stand.Server.Points, stand.Server.HasPaidRow) = (FakePass.PerStep, true);
            stand.Start();
            stand.Tap("Pass");
            Assert.IsFalse(stand.Menu.Has("PaidHead/Lock"));
            stand.Tap("Claim/Paid/1");
            Assert.AreEqual((1, true), stand.Server.Asked.Select(r => (r.Step, r.Paid)).Single());
            Assert.IsTrue(stand.Menu.Has("Claim/Free/1"));
        }

        [Test]
        public void TheLastSeasonIsNotLost()
        {
            using var stand = new PassStand();
            (stand.Server.Season, stand.Server.NextStartsAtMs) = (null, stand.Menu.Server.TimeMs + 3 * FakePass.Day + 60_000);
            stand.Server.Earlier = new[] { new ItemCount { Item = "gold", Count = 5000 } };
            stand.Start();
            Assert.AreEqual("!", stand.Menu.Part("Pass").Mark);
            stand.Tap("Pass");
            Assert.AreEqual(("Left from the last season", "Gold x5,000", "The next one begins in 3 d."), (stand.Menu.Part("Waits").Text, stand.Menu.Part("Waits").Text2, stand.Menu.Part("Season/About").Text));
            stand.Tap("Waits/Claim");
            Assert.IsFalse(stand.Menu.Has("Waits"));
        }

        /// <summary>The season ends while the page is open: the next one comes by itself.</summary>
        [Test]
        public void TheSeasonEndsWhileOneLooks()
        {
            using var stand = new PassStand();
            stand.Server.EndsAtMs = stand.Menu.Server.TimeMs + 20_000;
            stand.Start();
            stand.Tap("Pass");
            (stand.Server.Season, stand.Server.EndsAtMs) = ("pass_02", stand.Menu.Server.TimeMs + 28 * FakePass.Day);
            stand.Pass(25_000);
            Assert.AreEqual("The Long Bridge", stand.Menu.Part("Season/Name").Text);
        }

        [Test]
        public void EveryTextIsThere()
        {
            foreach (var id in typeof(TextIds).GetFields().Select(f => (string)f.GetRawConstantValue()!)) Assert.IsTrue(PaperMenu.Words.HasText(id), id);
            foreach (var season in PaperMenu.Config.Pass!.Seasons) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Season + "." + season.Id), season.Id);
            foreach (var code in typeof(PassErrorCodes).GetFields().Select(f => (string)f.GetRawConstantValue()!)) Assert.IsTrue(PaperMenu.Words.HasText("refused." + code), code);
        }

        /// <summary>Pictures for the preview, on a tall phone, a small one and a tablet.</summary>
        [Test]
        public void Pictures()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using (var stand = new PassStand(glass))
                {
                    stand.Server.Points = FakePass.PerStep * 12 + 10;
                    stand.Server.HasTaken(11);
                    stand.Start();
                    stand.Menu.WritePieces("Pass-home", name);
                    stand.Tap("Pass");
                    stand.Pass(600);
                    stand.Menu.WritePieces("Pass", name);
                    stand.Tap("PaidInfo");
                    stand.Menu.WritePieces("Pass-paid", name);
                }
                using (var end = new PassStand(glass))
                {
                    end.Server.Points = FakePass.PerStep * 31;
                    end.Server.HasTaken(27);
                    end.Server.Earlier = new[] { new ItemCount { Item = "crystals", Count = 5 } };
                    end.Start();
                    end.Tap("Pass");
                    end.Pass(600);
                    end.Menu.WritePieces("Pass-end", name);
                }
                using var none = new PassStand(glass);
                (none.Server.Season, none.Server.NextStartsAtMs) = (null, none.Menu.Server.TimeMs + 3 * FakePass.Day + 60_000);
                none.Server.Earlier = new[] { new ItemCount { Item = "crystals", Count = 5 } };
                none.Start();
                none.Tap("Pass");
                none.Pass(600);
                none.Menu.WritePieces("Pass-none", name);
            }
        }
    }
}
