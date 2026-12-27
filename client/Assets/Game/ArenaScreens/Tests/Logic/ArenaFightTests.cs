using System;
using System.IO;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Sim;
using NUnit.Framework;

namespace Game.ArenaScreens.Tests
{
    /// <summary>A fight of the Arena that does not go straight from its start to its medals.</summary>
    public sealed class ArenaFightTests
    {
        private ArenaApp _app = null!;

        [SetUp]
        public void Open() => _app = new ArenaApp();

        [TearDown]
        public void Close() => _app.Dispose();

        private ArenaCalls Arena => _app.Arena;
        private PaperMenu Menu => _app.Menu;
        private static string Words(string id) => PaperMenu.Words.Text(id);

        /// <summary>From Home into the Arena, where the open fight waits, and on with it.</summary>
        private void GoOn()
        {
            _app.Go();
            _app.Tap("GoOn");
            _app.Tap("GoOn");
            Menu.Pass(EntrancePopUp.StandsMs);
        }

        [Test]
        public void AClosedAppGoesOnWhereItStood()
        {
            Arena.Health = 60_000;
            _app.Begin();
            _app.Fight!.Press(new BattleInput(0, 0, 0, InputAction.Skill));
            _app.Play(200);
            var (tick, hash) = (_app.Fight.State.Tick, _app.Fight.Hash);
            _app.Kill();
            GoOn();
            _app.Scene();
            Assert.AreEqual((tick, hash), (_app.Fight!.State.Tick, _app.Fight.Hash));
            Assert.IsNotNull(ArenaFights.TallyOf(_app.Fight));
            _app.ToTheEnd();
            Assert.AreEqual(Words("arena.won"), Menu.Part("Head").Text);
            Assert.AreEqual(1, Arena.Started.Count);
        }

        /// <summary>Closed on the last blow: no scene, straight to what the server says.</summary>
        [Test]
        public void AClosedAppAfterTheLastBlow()
        {
            _app.Begin();
            _app.Play(100_000);
            _app.Kill();
            GoOn();
            Assert.IsNull(_app.Order);
            Assert.IsInstanceOf<ArenaEndPage>(_app.Page);
            Assert.AreEqual(Words("arena.won"), Menu.Part("Head").Text);
            _app.Tap(MenuFrame.Main);
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
        }

        /// <summary>The start was lost on the way back: this phone has no taps, so it begins at its start.</summary>
        [Test]
        public void NoTapsOnThisPhone()
        {
            _app.Begin();
            _app.Recorder!.Dispose();
            _app.Kill();
            foreach (var file in _app.Kept) File.Delete(file);
            GoOn();
            _app.Scene();
            Assert.AreEqual(0, _app.Fight!.State.Tick);
        }

        [Test]
        public void TapsThatNobodyCanRead()
        {
            Arena.Health = 60_000;
            _app.Begin();
            _app.Play(100);
            _app.Kill();
            File.WriteAllText(_app.Taps.Single(), "no taps");
            GoOn();
            Assert.IsNull(_app.Order);
            Assert.AreEqual(Words("arena.broken"), Menu.Part("Box").Text2);
        }

        /// <summary>This app would play another fight. It must not begin, and the player may give it up or come back with a newer app.</summary>
        [Test]
        public void AnotherGameThanTheServer()
        {
            Arena.PlaysAnother = true;
            _app.Go();
            _app.Tap("Row/0");
            _app.Tap(MenuFrame.Main);
            Menu.Pass(EntrancePopUp.StandsMs);
            Assert.IsNull(_app.Order);
            Assert.AreEqual(Words("arena.other_game_about"), Menu.Part("Box").Text2);
            Assert.IsNotNull(Arena.Fight, "it is still open");
        }

        /// <summary>Two taps, and the second one says what it costs.</summary>
        [Test]
        public void GivingUpIsAsked()
        {
            _app.Begin();
            _app.Kill();
            _app.Go();
            _app.Tap("GoOn");
            _app.Tap("Quit");
            Assert.AreEqual(Words("arena.quit_about"), Menu.Part("Box").Text2);
            Assert.IsNotNull(Arena.Fight);
            _app.Tap("Yes");
            Assert.IsNull(Arena.Fight);
            CollectionAssert.IsEmpty(_app.Kept);
            Assert.IsTrue(Menu.Has("None"));
        }

        /// <summary>No line at the end. The player goes away, the end waits, and the same request is sent until it is answered. Nothing counts twice.</summary>
        [Test]
        public void TheEndWaitsForTheServer()
        {
            _app.Begin();
            Menu.Server.Offline = true;
            _app.ToTheEnd();
            Menu.Pass(1000);
            CollectionAssert.IsEmpty(Arena.Finished);
            Assert.IsNotEmpty(_app.Kept);
            Leave();
            Menu.Server.Offline = false;
            _app.Tap("Yes"); // the page asks once more
            _app.Tap("GoOn");
            Menu.Pass(1000);
            Assert.IsInstanceOf<ArenaEndPage>(_app.Page);
            Assert.AreEqual(Words("arena.won"), Menu.Part("Head").Text);
            Assert.AreEqual(145, Menu.Player.Wallet[ArenaPlaces.Medal]);
        }

        private void Leave()
        {
            for (var i = 0; i < 10 && _app.Page is ArenaEndPage; i++)
            {
                if (Menu.Desk.PopUp is MessagePopUp) Menu.Tap("Close");
                else if (Menu.Has("Later")) Menu.Tap("Later");
                Menu.Pass(5000);
            }
            Assert.IsNotInstanceOf<ArenaEndPage>(_app.Page, string.Join(", ", Menu.Ids));
        }

        /// <summary>Another player signs in on this phone. He sees nothing of the fight before, nothing of it is sent for him, and it is there again for the first one.</summary>
        [Test]
        public void TheNextPlayerOnThisPhone()
        {
            var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
            try
            {
                SignIn.Enter(first, () => DateTimeOffset.UnixEpoch);
                _app.Begin();
                _app.Play(100_000);
                Assert.IsTrue(ArenaFights.Ended(_app.Order!, _app.Fight!, EndPhase.Results));
                _app.Recorder!.Settle(5000);
                _app.Recorder.Dispose();
                var info = Arena.Fight!;
                Assert.IsNotNull(ArenaFights.End);
                Assert.IsNotNull(ArenaPlaces.Info);

                SignIn.Enter(second, () => DateTimeOffset.UnixEpoch);
                Assert.IsNull(ArenaFights.End);
                Assert.IsNull(ArenaPlaces.Info);
                Assert.IsNull(ArenaFights.Ended(_app.Order!, _app.Fight!, EndPhase.Results), "it is none of his");
                (Arena.Fight, Arena.Info.FightEndsAtMs, Arena.Info.Refused) = (null, null, null);
                Arena.List();
                Menu.Desk.Way.Forget(); // the menus of the first one are gone
                _app.Back();
                Assert.IsNotInstanceOf<ArenaEndPage>(_app.Page);
                _app.Go();
                Assert.IsTrue(Menu.Has("Row/0") && !Menu.Has("GoOn"));
                CollectionAssert.IsEmpty(Arena.Finished);
                Assert.AreEqual(0, ArenaFights.PrepareAsync(PaperMenu.Config, info, 0, true).Result.Order!.Start(PaperMenu.Config).State.Tick, "the taps of another one are not his");
                Assert.AreEqual(1, _app.Taps.Length, "and they stay until their player comes back");

                SignIn.Enter(first, () => DateTimeOffset.UnixEpoch);
                Assert.AreEqual(info.Token, ArenaFights.End!.Request.Token);
                Assert.AreEqual(ArenaStart.IsOver, ArenaFights.PrepareAsync(PaperMenu.Config, info, 0, true).Result.How);
            }
            finally { SignIn.Leave(); }
        }

        /// <summary>The medals are there with the answer itself, and not only after the next question.</summary>
        [Test]
        public void TheMedalsComeWithTheAnswer()
        {
            _app.Begin();
            Menu.Hold = true;
            var fight = Arena.Fight!;
            _app.ToTheEnd();
            for (var i = 0; i < 20 && Arena.Fight == fight; i++)
            {
                Menu.LetOneCome();
                Menu.Pass(100);
            }
            Assert.IsNull(Arena.Fight, "it was sent");
            int Wallets() => Menu.Server.Arrived.Count(a => a.Call.EndsWith("/GetWallet", StringComparison.Ordinal));
            var before = Wallets();
            for (var i = 0; i < 20 && !Menu.Has("Got/arena_medal"); i++)
            {
                Assert.AreEqual(before, Wallets(), "the wallet was asked for before the answer was there");
                Menu.LetOneCome();
            }
            Assert.AreEqual(145, Menu.Desk.Player.Count(ArenaPlaces.Medal));
            Menu.Hold = false;
        }

        /// <summary>The answer got lost, and asked again the server gives the same one: the medals are there once.</summary>
        [Test]
        public void AnAnswerThatWasLost()
        {
            _app.Begin();
            Menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            _app.ToTheEnd();
            Menu.Pass(20_000);
            Assert.AreEqual(1, Arena.Finished.Count);
            Assert.AreEqual(145, Menu.Player.Wallet[ArenaPlaces.Medal]);
            StringAssert.Contains("5", Menu.Part("Got/arena_medal").Text);
        }

        [Test]
        public void EveryEndHasItsWords([Values(ArenaResult.Lost, ArenaResult.Differs, ArenaResult.TooLate, ArenaResult.NotCounted)] ArenaResult result)
        {
            Arena.Says = result;
            _app.Begin();
            _app.ToTheEnd();
            var id = result == ArenaResult.TooLate ? "too_late" : result == ArenaResult.NotCounted ? "not_counted" : result.ToString().ToLowerInvariant();
            Assert.AreEqual(Words("arena." + id), Menu.Part("Head").Text);
            Assert.AreEqual(Words("arena." + id + "_about"), Menu.Part("Words").Text);
            Assert.IsFalse(Menu.Has("Got/arena_medal"));
            _app.Tap(MenuFrame.Main);
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
        }

        /// <summary>A defeat on this phone is a defeat there, by the same taps.</summary>
        [Test]
        public void ADefeat()
        {
            (Arena.Health, Arena.Attack) = (10_000_000, 60_000);
            _app.Begin();
            _app.ToTheEnd();
            Assert.IsFalse(Arena.Finished.Single().Won);
            Assert.AreEqual(Words("arena.lost"), Menu.Part("Head").Text);
        }

        /// <summary>It ended without this phone, as after its time or on another one.</summary>
        [Test]
        public void AFightThatIsOverAlready()
        {
            Arena.FinishRefused = ArenaErrorCodes.FightOver;
            _app.Begin();
            _app.ToTheEnd();
            Assert.AreEqual(Words("arena.changed"), Menu.Part("Head").Text);
            CollectionAssert.IsEmpty(_app.Kept);
        }

        /// <summary>A fight of the story must not land here, and one of the Arena at nobody else.</summary>
        [Test]
        public void EachFightHasItsOwnEnd()
        {
            _app.Begin();
            var order = _app.Order!;
            var other = new BattleView.FightOrder("s1_1", order.Party, 5);
            Assert.IsNull(ArenaFights.Ended(other, _app.Fight!, EndPhase.Results));
            Assert.IsNull(ArenaFights.Began(other, _app.Fight!));
            Assert.IsTrue(ArenaFights.Ended(order, _app.Fight!, EndPhase.Standing));
        }

        /// <summary>Ruling R64: nobody is a boss here, so "Boss only" counts as On, and the switch of the fight sends On (it goes by these).</summary>
        [Test]
        public void NobodyWaitsForABoss()
        {
            _app.Begin();
            var modes = _app.Fight!.Setup.Players.SelectMany(p => p.Auto.Modes).ToArray();
            CollectionAssert.IsNotEmpty(modes);
            Assert.IsFalse(modes.Contains(AutoMode.BossOnly));
        }

        /// <summary>A scene is loading already. Nobody is locked in behind the teams.</summary>
        [Test]
        public void TheSceneDoesNotOpen()
        {
            _app.Opens = false;
            _app.Go();
            _app.Tap("Row/0");
            _app.Tap(MenuFrame.Main);
            Menu.Pass(EntrancePopUp.StandsMs);
            Assert.IsNull(Menu.Desk.PopUp);
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            Assert.IsTrue(Menu.Has("GoOn"));
        }

        [Test]
        public void ATapSkipsTheEntrance()
        {
            _app.Go();
            _app.Tap("Row/0");
            _app.Tap(MenuFrame.Main, 300);
            Assert.IsNull(_app.Order);
            _app.Tap("Anywhere", 0);
            Assert.IsNotNull(_app.Order);
        }

        /// <summary>Another program holds the file for a moment. The fight must not begin anew over its taps.</summary>
        [Test]
        public void ABusyDisk()
        {
            Arena.Health = 60_000;
            _app.Begin();
            _app.Play(100);
            _app.Kill();
            var before = File.ReadAllBytes(_app.Taps.Single());
            using (File.Open(_app.Taps.Single(), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                GoOn();
                Assert.IsNull(_app.Order);
                Assert.AreEqual(Words("arena.busy"), Menu.Part("Box").Text2);
                _app.Tap("Close");
            }
            CollectionAssert.AreEqual(before, File.ReadAllBytes(_app.Taps.Single()));
            _app.Tap("GoOn");
            _app.Tap("GoOn");
            Menu.Pass(EntrancePopUp.StandsMs);
            _app.Scene();
            Assert.Greater(_app.Fight!.State.Tick, 0);
        }

        /// <summary>The phone may not send the first request any more. The server goes by the token, so a new one brings the end. Never a third.</summary>
        [Test]
        public void TheEndUnderANewId()
        {
            Arena.FinishRefused = ErrorCodes.RequestIdReused;
            _app.Begin();
            _app.ToTheEnd();
            Assert.AreEqual(2, Arena.Finished.Count);
            Assert.AreNotEqual(Arena.Finished[0].RequestId, Arena.Finished[1].RequestId);
            Assert.AreEqual(Arena.Finished[0].Token, Arena.Finished[1].Token);
            CollectionAssert.AreEqual(Arena.Finished[0].Taps.Select(t => (t.Tick, t.UnitSlot, t.Action, t.Target)), Arena.Finished[1].Taps.Select(t => (t.Tick, t.UnitSlot, t.Action, t.Target)));
            Assert.AreEqual((Arena.Finished[0].Won, Arena.Finished[0].Ticks, Arena.Finished[0].EndHash, Arena.Finished[0].AppVersion), (Arena.Finished[1].Won, Arena.Finished[1].Ticks, Arena.Finished[1].EndHash, Arena.Finished[1].AppVersion));
            Assert.AreEqual(Words("arena.won"), Menu.Part("Head").Text);
        }

        /// <summary>The second one is not answered either. It is the one that stays, also over a closed app, and no third one goes out by itself.</summary>
        [Test]
        public void TheNewIdStays([Values(ErrorCodes.TryAgain, ErrorCodes.RequestIdReused)] string then)
        {
            (Arena.FinishRefused, Arena.FinishRefusedNext) = (ErrorCodes.RequestIdReused, then);
            _app.Begin();
            _app.ToTheEnd();
            Menu.Pass(20_000);
            Assert.AreEqual(2, Arena.Finished.Select(f => f.RequestId).Distinct().Count());
            _app.Kill();
            Assert.AreEqual(Arena.Finished.Last().RequestId, ArenaFights.End!.Request.RequestId);
        }

        /// <summary>A fight that the server has long forgotten is over too. Nobody is asked to try again for ever.</summary>
        [Test]
        public void AFightThatNobodyKnows()
        {
            Arena.FinishRefused = ErrorCodes.NotFound;
            _app.Begin();
            _app.ToTheEnd();
            Assert.AreEqual(Words("arena.changed"), Menu.Part("Head").Text);
            Assert.IsFalse(Menu.Has("Box"));
            Assert.IsNull(ArenaFights.End);
            CollectionAssert.IsEmpty(_app.Kept);
        }

        /// <summary>The end of one fight waits while another one is open, begun on another phone: "Continue" is about that one.</summary>
        [Test]
        public void TheEndOfAnotherFight()
        {
            _app.Begin();
            Menu.Server.Offline = true;
            _app.ToTheEnd();
            Leave();
            Menu.Server.Offline = false;
            Arena.Fight!.Token = Guid.NewGuid();
            _app.Tap("Yes");
            _app.Tap("GoOn");
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            Assert.IsTrue(Menu.Has("Quit"));
            ArenaPlaces.Take(new ArenaReply { Now = Arena.Info, Expired = new ArenaExpired { Token = Arena.Fight.Token } });
            Assert.IsNotNull(ArenaFights.End, "it was that other one that ran out");
            _app.Tap("GoOn", 300);
            Assert.IsTrue(Menu.Has("Anywhere"));
        }

        /// <summary>Its time runs out while the player still thinks. Then nothing can be tapped any more, and the page asks what became of it.</summary>
        [Test]
        public void TheTimeRunsOutOverIt([Values(false, true)] bool before)
        {
            _app.Begin();
            _app.Kill();
            _app.Go();
            Arena.Fight!.FinishWithinMs = before ? 0 : 5000;
            _app.Tap("GoOn");
            Assert.AreEqual(!before, Menu.Has("Quit"));
            var asked = Arena.Opened.Count - (before ? 1 : 0);
            (Arena.Fight, Arena.Info.FightEndsAtMs, Arena.Info.Refused) = (null, null, null);
            if (before) Menu.Desk.Load(_app.Page!);
            Menu.Pass(6000);
            Assert.AreEqual(asked + (before ? 2 : 1), Arena.Opened.Count);
            Assert.IsFalse(Menu.Has("Quit") || Menu.Has("GoOn"));
        }

        /// <summary>The player taps "Give up", and it had ended already: that is told, its taps go, and the page shows how it stands.</summary>
        [Test]
        public void GivingUpWhatIsOver()
        {
            _app.Begin();
            _app.Kill();
            _app.Go();
            _app.Tap("GoOn");
            _app.Tap("Quit");
            (Arena.Fight, Arena.Info.FightEndsAtMs, Arena.Info.Refused) = (null, null, null);
            _app.Tap("Yes");
            Assert.AreEqual(Words("refused.arena_fight_over"), Menu.Part("Box").Text2);
            CollectionAssert.IsEmpty(_app.Kept);
            _app.Tap("Close");
            Assert.IsTrue(Menu.Has("None"));
        }
    }
}
