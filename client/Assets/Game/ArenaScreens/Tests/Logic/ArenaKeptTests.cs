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
using Game.UiKit;
using NUnit.Framework;

namespace Game.ArenaScreens.Tests
{
    /// <summary>What a player has not read yet is told once, to him, whatever happens in between: a lost answer, another page, a closed app, another player.</summary>
    public sealed class ArenaKeptTests
    {
        private ArenaApp _app = null!;

        [SetUp]
        public void Open() => _app = new ArenaApp();

        [TearDown]
        public void Close()
        {
            SignIn.Leave();
            _app.Dispose();
        }

        private ArenaCalls Arena => _app.Arena;
        private PaperMenu Menu => _app.Menu;
        private static string Words(string id) => PaperMenu.Words.Text(id);

        /// <summary>The server does what it is asked for, and none of its answers arrives.</summary>
        private void NoAnswer()
        {
            for (var i = 0; i < 4; i++) Menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
        }

        private void AnswersAgain() => Menu.Server.Accidents.Clear();

        private void Expires(int moved = -12) => Arena.Expired = new ArenaExpired { Token = Guid.NewGuid(), RatingMoved = moved };

        private void IsTold()
        {
            Assert.AreEqual(Words("arena.expired"), Menu.Part("Box").Text);
            StringAssert.Contains("-12", Menu.Part("Box").Text2);
            _app.Tap("Close");
            Menu.Pass(1000);
            Assert.IsFalse(Menu.Has("Box"), "once");
        }

        private void AskInVain()
        {
            Expires();
            NoAnswer();
            Menu.Desk.Go(ArenaPlaces.Id);
            Menu.Pass(20_000);
            Assert.IsNull(Arena.Expired, "the server has settled it");
            AnswersAgain();
        }

        [Test]
        public void AFightThatRanOutIsToldOnTheNextPage()
        {
            AskInVain();
            _app.Tap("Close");
            Menu.Desk.Go(MenuFrame.Home);
            Menu.Pass(1000);
            _app.Go();
            IsTold();
            CollectionAssert.IsEmpty(_app.Kept);
        }

        /// <summary>And after it the server is asked how it stands now: the answer that was lost is old.</summary>
        [Test]
        public void AFightThatRanOutIsToldAfterANewStart()
        {
            AskInVain();
            _app.Kill();
            Arena.Info = Newer(Arena.Info);
            _app.Go();
            Assert.AreEqual(2, Menu.Part("Tries").Count);
            IsTold();
            CollectionAssert.IsEmpty(_app.Kept);
            _app.Kill();
            _app.Go();
            Assert.IsFalse(Menu.Has("Box"));
        }

        private static ArenaInfo Newer(ArenaInfo info)
        {
            var newer = MessagePack.MessagePackSerializer.Deserialize<ArenaInfo>(MessagePack.MessagePackSerializer.Serialize(info));
            newer.Tries = 2;
            return newer;
        }

        /// <summary>The answer is there, and the app is closed before the page could say it. A question in between does not take it away.</summary>
        [Test]
        public void ClosedBeforeItWasTold()
        {
            Expires();
            var request = ArenaPlaces.Notes.Ask(out _);
            ArenaPlaces.Take(Menu.Desk.Server.Service<IArenaService>().OpenArena(request).GetAwaiter().GetResult());
            ArenaPlaces.Notes.Answered();
            Assert.AreNotEqual(request.RequestId, ArenaPlaces.Notes.Ask(out var isOld).RequestId);
            Assert.IsFalse(isOld);
            ArenaPlaces.Notes.Answered();
            _app.Kill();
            Assert.AreEqual(request.RequestId, ArenaPlaces.Notes.Ask(out isOld).RequestId);
            Assert.IsTrue(isOld);
            _app.Go();
            IsTold();
            CollectionAssert.IsEmpty(_app.Kept);
        }

        /// <summary>Nothing lies down over a window that the player reads. It is told when that is shut, or after a new start.</summary>
        [Test]
        public void NothingComesOverAWindow([Values(false, true)] bool closed)
        {
            _app.Go();
            _app.Tap("Rewards");
            Expires();
            Menu.Desk.Load(_app.Page!);
            Menu.Pass(1000);
            Assert.IsFalse(Menu.Has("Box"));
            Assert.IsNotEmpty(_app.Kept);
            if (closed)
            {
                _app.Kill();
                _app.Go();
            }
            else _app.Tap("Close");
            IsTold();
        }

        /// <summary>The same for the way to the end of a fight.</summary>
        [Test]
        public void NobodyIsTakenAwayFromAWindow()
        {
            _app.Begin();
            Menu.Server.Offline = true;
            _app.ToTheEnd();
            Menu.Server.Offline = false;
            _app.Kill();
            _app.Go();
            _app.Tap("Rewards");
            (Arena.Fight, Arena.Info.FightEndsAtMs, Arena.Info.Refused) = (null, null, null);
            Menu.Desk.Load(_app.Page!);
            Menu.Pass(1000);
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            _app.Tap("Close");
            Menu.Pass(1000);
            Assert.IsInstanceOf<ArenaEndPage>(_app.Page);
        }

        /// <summary>The page asks, and is told to ask again meanwhile, as when the app comes back to the front.</summary>
        [Test]
        public void OneQuestionAtATime()
        {
            _app.Go();
            var before = Arena.Opened.Count;
            Menu.Hold = true;
            Menu.Desk.Load(_app.Page!);
            Menu.Desk.Load(_app.Page!);
            Menu.Hold = false;
            Menu.Pass(1000);
            Assert.AreEqual(before + 1, Menu.Server.Arrived.Count(a => a.Call.EndsWith("/OpenArena", StringComparison.Ordinal)));
        }

        /// <summary>The answer to something else settles what waited, too.</summary>
        [Test]
        public void AnyAnswerCanBringIt([Values("Find", "Defense")] string id)
        {
            _app.Go();
            Expires();
            _app.Tap(id);
            if (id == "Defense")
            {
                _app.Tap("Unit/3");
                _app.Tap("Take");
            }
            IsTold();
        }

        [Test]
        public void NothingWasLostWithIt()
        {
            Expires(0);
            _app.Go();
            Assert.AreEqual(Words("arena.expired_about"), Menu.Part("Box").Text2);
        }

        /// <summary>What ran out for one player is told to him and to nobody else, and only his taps go.</summary>
        [Test]
        public void ItIsToldToItsPlayer()
        {
            var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
            Arena.Health = 60_000;
            SignIn.Enter(first, () => DateTimeOffset.UnixEpoch);
            _app.Begin();
            _app.Play(100);
            _app.Recorder!.Settle(5000);
            _app.Recorder.Dispose();
            Assert.AreEqual(1, _app.Taps.Length);
            ArenaPlaces.Take(new ArenaReply { Now = Arena.Info, Expired = new ArenaExpired { Token = Arena.Fight!.Token, RatingMoved = -12 } });
            CollectionAssert.IsEmpty(_app.Taps, "nobody can go on with it");
            (Arena.Fight, Arena.Info.FightEndsAtMs, Arena.Info.Refused) = (null, null, null);
            Menu.Desk.Way.Forget();
            SignIn.Enter(second, () => DateTimeOffset.UnixEpoch);
            _app.Back();
            _app.Go();
            Assert.IsFalse(Menu.Has("Box"));
            Menu.Desk.Go(MenuFrame.Home);
            Menu.Pass(1000);
            SignIn.Enter(first, () => DateTimeOffset.UnixEpoch);
            _app.Go();
            IsTold();
        }

        /// <summary>One player asks, another one is there when the answer comes. It is none of his: not the numbers, not what ran out, and the first one can still read it.</summary>
        [Test]
        public void AnAnswerForThePlayerBefore([Values(false, true)] bool refused)
        {
            var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
            SignIn.Enter(first, () => DateTimeOffset.UnixEpoch);
            if (refused) Arena.OpenRefused = ArenaErrorCodes.SeasonTurns;
            else Expires();
            Menu.Hold = true;
            Menu.Desk.Go(ArenaPlaces.Id);
            Menu.Pass(1000);
            Assert.IsTrue(Menu.Server.Arrived.Any(q => q.Call.EndsWith("/OpenArena", StringComparison.Ordinal)), "it is under way");
            SignIn.Enter(second, () => DateTimeOffset.UnixEpoch);
            var his = ArenaPlaces.Notes.Ask(out _);
            Menu.Hold = false;
            Menu.Pass(1000);
            Assert.IsNull(ArenaPlaces.Info);
            Assert.IsNull(ArenaPlaces.Notes.TakeExpired());
            Assert.AreSame(his, ArenaPlaces.Notes.Ask(out _), "his own question is still open");
            SignIn.Enter(first, () => DateTimeOffset.UnixEpoch);
            ArenaPlaces.Notes.Ask(out var isOld);
            Assert.IsTrue(isOld);
        }

        /// <summary>The phone may not send the old question any more, or the server does not know it: a new one goes out by itself.</summary>
        [Test]
        public void AnOldQuestionThatCannotBeAsked([Values(ErrorCodes.RequestIdReused, ArenaErrorCodes.SeasonTurns)] string code)
        {
            var old = ArenaPlaces.Notes.Ask(out _).RequestId;
            Arena.OpenRefused = code;
            _app.Go();
            if (code == ErrorCodes.RequestIdReused)
            {
                Assert.AreEqual(2, Arena.Opened.Count);
                Assert.IsTrue(Menu.Has("Row/0"));
                Assert.IsFalse(Menu.Has("Box"));
                CollectionAssert.IsEmpty(_app.Kept);
            }
            else Assert.AreEqual(2, Arena.Opened.Count, "a new one that is refused is told, and not sent for ever");
            Assert.AreEqual(old, Arena.Opened[0]);
            Assert.AreNotEqual(old, Arena.Opened[1]);
        }

        /// <summary>The server has counted the end, its answer was lost and the app was closed: in the Arena the player reads how it ended, and nothing stays on the disk.</summary>
        [Test]
        public void AnEndIsToldAfterANewStart()
        {
            _app.Begin();
            NoAnswer();
            _app.ToTheEnd();
            Menu.Pass(20_000);
            Assert.AreEqual(1, Arena.Finished.Count);
            AnswersAgain();
            _app.Kill();
            Assert.IsNotInstanceOf<ArenaEndPage>(_app.Page);
            Menu.Desk.Go(ArenaPlaces.Id);
            Menu.Pass(2000);
            Assert.IsInstanceOf<ArenaEndPage>(_app.Page);
            Assert.AreEqual(Words("arena.won"), Menu.Part("Head").Text);
            StringAssert.Contains("5", Menu.Part("Got/arena_medal").Text);
            Assert.AreEqual(1, Arena.Finished.Count, "the same request has the same answer");
            Assert.AreEqual(145, Menu.Player.Wallet[ArenaPlaces.Medal]);
            CollectionAssert.IsEmpty(_app.Kept);
            _app.Tap(MenuFrame.Main);
            Menu.Pass(2000);
            Assert.IsInstanceOf<ArenaPage>(_app.Page, "once");
        }

        /// <summary>The app is closed with the end unsent. The fight is still open, so its button leads to the end, which knows its taps.</summary>
        [Test]
        public void AnEndThatNeverWentOut()
        {
            _app.Begin();
            Menu.Server.Offline = true;
            _app.ToTheEnd();
            var end = ArenaFights.End!;
            Menu.Server.Offline = false;
            _app.Kill();
            Assert.AreEqual(end.Request.RequestId, ArenaFights.End!.Request.RequestId);
            Assert.AreEqual(end.UntilMs, ArenaFights.End.UntilMs);
            _app.Go();
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            _app.Tap("GoOn");
            Assert.IsInstanceOf<ArenaEndPage>(_app.Page);
            Assert.AreEqual(Words("arena.won"), Menu.Part("Head").Text);
            CollectionAssert.IsEmpty(_app.Kept);
        }

        /// <summary>Put off is put off: neither the menus nor the Arena bring it back, even when the server says that the fight is over. Whoever comes back later reads it.</summary>
        [Test]
        public void LaterDoesNotComeBackByItself([Values(false, true)] bool isOver)
        {
            _app.Begin();
            Menu.Server.Offline = true;
            _app.ToTheEnd();
            Menu.Pass(20_000);
            if (isOver) (Arena.Fight, Arena.Info.FightEndsAtMs, Arena.Info.Refused) = (null, null, null);
            Arena.FinishRefused = ErrorCodes.TryAgain;
            Menu.Server.Offline = false;
            PutOff();
            Menu.Pass(5000);
            if (Menu.Desk.PopUp is MessagePopUp) _app.Tap("Close"); // Home had asked in vain, too
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            Assert.AreEqual(!isOver, Menu.Has("GoOn"));
            Menu.Desk.Load(_app.Page!);
            Menu.Pass(5000);
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            if (!isOver) // another scene is as if he had left the Arena
            {
                _app.Back();
                Assert.IsInstanceOf<ArenaPage>(_app.Page);
            }
            Assert.IsNotNull(ArenaFights.End, "it still waits");
            Menu.Desk.Go(MenuFrame.Home);
            Menu.Pass(1000);
            Assert.IsNotInstanceOf<ArenaEndPage>(_app.Page);
            Arena.FinishRefused = null;
            _app.Go();
            Menu.Pass(1000);
            if (isOver) Assert.AreEqual(Words("arena.changed"), Menu.Part("Head").Text);
            else Assert.IsTrue(Menu.Has("GoOn"));
        }

        private void PutOff()
        {
            for (var i = 0; i < 10 && _app.Page is ArenaEndPage; i++)
            {
                if (Menu.Desk.PopUp is MessagePopUp) Menu.Tap("Close");
                else if (Menu.Has("Later")) Menu.Tap("Later");
                Menu.Pass(5000);
            }
        }

        /// <summary>A phone that is full keeps it as long as the app runs, and one that broke in the middle counts as none.</summary>
        [Test]
        public void ADiskThatDoesNotWork()
        {
            var folder = Path.Combine(Path.GetTempPath(), "arena-notes-" + Guid.NewGuid().ToString("N"));
            var said = new System.Collections.Generic.List<string>();
            try
            {
                File.WriteAllText(folder, "a file where the folder should be");
                var notes = new ArenaNotes(folder, said.Add);
                Assert.AreSame(notes.Ask(out _), notes.Ask(out var isOld));
                Assert.IsTrue(isOld);
                Assert.IsNotEmpty(said);
                File.Delete(folder);
                said.Clear();

                var first = new ArenaNotes(folder, said.Add).Ask(out _);
                Assert.AreEqual(first.RequestId, new ArenaNotes(folder, said.Add).Ask(out _).RequestId);
                CollectionAssert.IsEmpty(said);
                var file = Directory.GetFiles(folder).Single();
                var bytes = File.ReadAllBytes(file);
                foreach (var length in new[] { 0, 5, bytes.Length - 1 })
                {
                    File.WriteAllBytes(file, bytes.Take(length).ToArray());
                    new ArenaNotes(folder, said.Add).Ask(out isOld);
                    Assert.IsFalse(isOld, length + " bytes");
                }
            }
            finally
            {
                if (File.Exists(folder)) File.Delete(folder);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
