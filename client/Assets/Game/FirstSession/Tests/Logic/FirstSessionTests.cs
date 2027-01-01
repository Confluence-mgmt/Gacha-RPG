using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Results;
using Game.SummonScreens;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>The whole way of a new player, with the app closed at every step, a bad line and another phone.</summary>
    public sealed class FirstSessionTests
    {
        /// <summary>What stands there at each step, and what one does there to come to the next.</summary>
        private static void Do(SessionCalls all)
        {
            var menu = all.Menu;
            switch (all.Step)
            {
                case SessionStep.OpeningFight:
                    menu.Pass(3000);
                    if (menu.Has("Go")) all.Tap("Go");
                    all.PlayTheFight();
                    break;
                case SessionStep.StoryScene:
                    menu.Pass(1000);
                    all.Tap("Close", 1500);
                    break;
                case SessionStep.Starter:
                    all.Tap("Hero/u10");
                    all.Tap("Go");
                    all.Tap("Yes", 3000);
                    break;
                case SessionStep.FreeSummon:
                    if (all.Free.Draws == 0)
                    {
                        all.Tap("Go");
                        See(all);
                    }
                    all.Tap("Go");
                    all.Tap("Yes", 2000);
                    break;
                case SessionStep.FirstStages:
                case SessionStep.LaterStages:
                    all.Tap("Go");
                    all.PlayTheFight();
                    all.ThroughTheResult();
                    menu.Pass(1000);
                    break;
                case SessionStep.Grow:
                    all.Tap("Go", 4000);
                    if (menu.Has("Go") && all.Step == SessionStep.Grow) all.Tap("Go", 4000);
                    break;
            }
            menu.Pass(1000);
        }

        /// <summary>The portal to its end.</summary>
        internal static void See(SessionCalls all)
        {
            Assert.IsInstanceOf<RevealPopUp>(all.Menu.Desk.PopUp);
            all.Tap("Open", 60_000);
            Assert.IsNull(all.Menu.Desk.PopUp, "it goes by itself, the page behind it shows them");
        }

        [Test]
        public void EveryStepResumes([Values] bool killed)
        {
            using var all = new SessionCalls();
            all.Menu.Start();
            var steps = new List<SessionStep>();
            while (all.Step != SessionStep.Finished)
            {
                if (killed) all.Kill();
                if (all.Step == SessionStep.Finished) break;
                Assert.IsInstanceOf<SessionPage>(all.Menu.Desk.Page, all.Step.ToString());
                var at = all.Step;
                steps.Add(at);
                Do(all);
                if (at == SessionStep.LaterStages && all.Step == at) continue; // the second of the two
                Assert.Greater(all.Step, at, "it does not go on; there are " + string.Join(", ", all.Menu.Ids));
            }
            CollectionAssert.AreEqual(new[] { SessionStep.OpeningFight, SessionStep.StoryScene, SessionStep.Starter, SessionStep.FreeSummon, SessionStep.FirstStages, SessionStep.Grow, SessionStep.LaterStages, SessionStep.LaterStages }, steps);
            all.Menu.Pass(1500);
            // The battles are over, and now he reads once what Auto does (T-266). Then he is at home.
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.AutoTitle), all.Menu.Part("Head").Text);
            all.Tap("Go", 1500);
            Assert.IsInstanceOf<HomePage>(all.Menu.Desk.Page);
            Assert.IsTrue(all.Menu.Has("Continue"));
            Assert.IsTrue(all.Menu.Has("Tabs/Home"));
            Assert.AreEqual("u10", all.Info.Starter);
            Assert.AreEqual(12, all.Menu.Player.Units.Count);
        }

        /// <summary>Nothing of the frame leads away while a step waits: no tab, no top bar, no Back, and the gesture of the phone does nothing.</summary>
        [Test]
        public void OnePlaceToTap()
        {
            foreach (var step in new[] { SessionStep.Starter, SessionStep.FreeSummon, SessionStep.FirstStages, SessionStep.Grow, SessionStep.LaterStages })
            {
                using var all = new SessionCalls(step);
                all.Menu.Start();
                all.Menu.Pass(1500);
                CollectionAssert.IsEmpty(all.Menu.Ids.Where(i => i.StartsWith("Tabs/", StringComparison.Ordinal) || i.StartsWith("Top/", StringComparison.Ordinal) || i == "Back"), step.ToString());
                Assert.IsTrue(all.Menu.Has("Go"), step.ToString());
                Assert.IsTrue(all.Menu.Has("Glow"), step + ": the one place glows");
                Assert.IsTrue(all.Menu.Desk.BackPressed());
                all.Menu.Pass(1000);
                Assert.IsInstanceOf<SessionPage>(all.Menu.Desk.Page, step.ToString());
            }
        }

        /// <summary>Until the server has said how far he is, Home shows nothing: a new player never sees it for a moment. Who is through sees it at once from then on.</summary>
        [Test]
        public void HomeWaits()
        {
            using var all = new SessionCalls(SessionStep.Starter);
            all.Menu.Hold = true;
            // The login itself has to come through.
            Assert.IsNull(SessionPlaces.Runs(all.Menu.Desk));
            all.Menu.Hold = false;
            all.Menu.Start();
            Assert.IsTrue(SessionPlaces.Runs(all.Menu.Desk) == true);

            using var old = new SessionCalls(SessionStep.Finished);
            old.Menu.Start();
            Assert.IsInstanceOf<HomePage>(old.Menu.Desk.Page);
            Assert.IsTrue(old.Menu.Has("Quests"));
            Assert.IsFalse(old.Menu.Opened.Any(l => l.Name == nameof(SessionPage)), "who is through never sees a page of it");
            old.Menu.Hold = true;
            old.Kill();
            Assert.IsTrue(old.Menu.Has("Quests"), "the phone knows it, so nothing waits for the server");
            old.Menu.Hold = false;
        }

        [Test]
        public void ABadLine()
        {
            // No line to the server: the page says it, Retry sends the same step again, and it happens once.
            using (var all = new SessionCalls(SessionStep.Starter))
            {
                all.Menu.Start();
                all.Tap("Hero/u07");
                all.Tap("Go");
                all.Menu.Server.Offline = true;
                all.Tap("Yes");
                Assert.AreEqual(PaperMenu.Words.Text(Menu.TextIds.OfflineTitle), all.Menu.Part("Box").Text);
                all.Menu.Server.Offline = false;
                all.Tap("Yes", 3000); // Retry
                Assert.AreEqual(SessionStep.FreeSummon, all.Step);
                Assert.AreEqual("u07", all.Info.Starter);
            }
            // The answer got lost: the same one comes again.
            using (var all = new SessionCalls(SessionStep.FreeSummon))
            {
                all.Menu.Start();
                for (var i = 0; i < 4; i++) all.Menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
                all.Tap("Go");
                all.Tap("Yes");
                Assert.AreEqual(1, all.Free.Draws);
                See(all);
            }
            // Another phone has gone on: he reads it, and stands where he is by now.
            using (var all = new SessionCalls(SessionStep.Starter))
            {
                all.Menu.Start();
                all.Tap("Hero/u07");
                all.Tap("Go");
                all.ElsewhereTo(SessionStep.FirstStages);
                all.Tap("Yes");
                Assert.AreEqual(PaperMenu.Words.Text("refused." + ProgressErrorCodes.StepDone), all.Menu.Part("Box").Text2);
                all.Tap("Close", 1500);
                Assert.AreEqual(PaperMenu.Words.Text(TextIds.TeamTitle), all.Menu.Part("Head").Text);
            }
            // The mark is old: he reads it, and his next tap counts.
            using (var all = new SessionCalls(SessionStep.FreeSummon))
            {
                all.Menu.Start();
                all.Tap("Go");
                See(all);
                all.ElsewhereSomething();
                all.Tap("Go");
                all.Tap("Yes");
                Assert.AreEqual(PaperMenu.Words.Text("refused." + ProgressErrorCodes.Changed), all.Menu.Part("Box").Text2);
                all.Tap("Close");
                Assert.AreEqual(SessionStep.FreeSummon, all.Step, "nothing is tapped for him");
                all.Tap("Go");
                all.Tap("Yes");
                Assert.AreEqual(SessionStep.FirstStages, all.Step);
            }
            // A step that only passes by itself, without a line: Go on is there, and nothing is sent again and again.
            using (var all = new SessionCalls(SessionStep.OpeningFight))
            {
                SessionPlaces.Memory.Mine().OpeningIsOver();
                all.Menu.Start();
                Assert.AreEqual(SessionStep.StoryScene, all.Step);
            }
            using (var all = new SessionCalls(age: false))
            {
                all.Menu.Start();
                all.Menu.Pass(3000);
                Assert.AreEqual(1, all.Menu.Server.Calls.Count(c => c == "PassStep"), "once, and then he is asked");
                Assert.AreEqual(PaperMenu.Words.Text(TextIds.AgeTitle), all.Menu.Part("Head").Text);
                all.HasAge = true; // on another phone, or the server takes answers again
                all.Kill();
                all.Menu.Pass(1000);
                Assert.Greater(all.Step, SessionStep.AgeQuestion);
            }
        }

        /// <summary>Every page of it, and everything it asks the server for.</summary>
        [Test]
        public void NothingIsSold()
        {
            using var all = new SessionCalls();
            all.Menu.Start();
            while (all.Step < SessionStep.Home) Do(all);
            var pages = all.Menu.Opened.Where(l => l.Name != nameof(HomePage) && l.Name != "frame").ToArray();
            Assert.Greater(pages.Length, 15);
            foreach (var page in pages)
                foreach (var e in page.Elements)
                {
                    Assert.AreNotEqual("currency-chip", e.Part, page.Name + " " + e.Id);
                    Assert.AreNotEqual("banner-card", e.Part, page.Name + " " + e.Id);
                    Assert.AreNotEqual("crystal", e.Icon, page.Name + " " + e.Id);
                }
            var asked = all.Menu.Server.Arrived.Select(a => a.Call).Distinct().ToArray();
            CollectionAssert.IsEmpty(asked.Where(c => c.Contains("Shop") || c.Contains("Pack") || c.Contains("Purchase") || c.Contains("BuyEnergy") || c.Contains("ISummonService")));
            // And nobody asks the phone for leave to send messages: spec 5.1 has it later, and no file of the session names it.
            foreach (var file in System.IO.Directory.GetFiles(System.IO.Path.Combine(PaperMenu.Repo, "client/Assets/Game/FirstSession"), "*.cs", System.IO.SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/Tests/")))
                StringAssert.DoesNotContain("RequestAuthorization", System.IO.File.ReadAllText(file));
        }

        /// <summary>Most answers of these steps say nothing about crystals. That is not "none".</summary>
        [Test]
        public void WhatHeHasStays()
        {
            using var all = new SessionCalls(SessionStep.FreeSummon);
            all.Menu.Start();
            all.Tap("Go");
            Assert.AreEqual(30, all.Menu.Desk.Player.Crystals);
        }
    }
}
