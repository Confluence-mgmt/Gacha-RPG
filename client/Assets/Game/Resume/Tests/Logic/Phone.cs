using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Results;
using Game.Results.Tests;
using Game.Sim;
using Game.Sim.FromConfig;
using NUnit.Framework;

namespace Game.Resume.Tests
{
    /// <summary>A phone with the real menus, sim and files, and the server of QuestCalls. The app on it can be closed at any moment and started again.</summary>
    internal sealed class Phone : IDisposable
    {
        public const float Tick = 1f / SimInfo.TicksPerSecond;
        public const string Easy = "s2_3", Long = "s2_4";

        private readonly Func<FightOrder, bool> _open = QuestFight.Open;
        private readonly Func<Guid?, MenuPage?>? _result = QuestFight.Result;
        private readonly Func<MenuDesk, BattleInfo, FightOrder?, Task<(FightOrder? Order, MenuPopUp? Instead)>>? _goOn = QuestFight.GoOn;
        private readonly Action<Guid>? _over = QuestFight.Over;
        private readonly Func<MenuDesk, MenuPage?>? _first = MenuPlaces.First;
        private readonly ResultKeeper _keeper = AfterTheFight.Keeper;
        private readonly string _root = Path.Combine(Path.GetTempPath(), "resume-" + Guid.NewGuid().ToString("N"));
        private int _folders;

        public Phone()
        {
            Menu = new PaperMenu(Game.Quests.Tests.ScreenshotTests.Everything());
            Quests = new QuestCalls(Menu.Player, PaperMenu.Config);
            Results = new ResultCalls(Menu.Player, Quests, PaperMenu.Config);
            Menu.Player.Energy.Points = 100;
            Folder = NewFolder();
            QuestFight.Open = order =>
            {
                Order = order;
                return true;
            };
            QuestFight.Result = AfterTheFight.Waiting;
            MenuPlaces.First = AfterTheFight.First;
            AfterTheFight.Keeper = new ResultKeeper(null, _ => { });
            Menu.Start();
            NewApp();
        }

        public PaperMenu Menu { get; }
        public QuestCalls Quests { get; }
        public ResultCalls Results { get; }
        public string Folder { get; private set; }
        public string AppVersion { get; set; } = "1.0";
        public List<string> Reports { get; } = new List<string>();
        public SavedFights Files { get; private set; } = null!;
        public OpenFights Fights { get; private set; } = null!;
        public FightOrder? Order { get; private set; }
        public Fight? Fight { get; private set; }
        public Tally? Tally { get; private set; }
        public FightRecorder? Recorder { get; private set; }
        public string[] Kept => Directory.Exists(Folder) ? Directory.GetFiles(Folder).Select(f => Path.GetFileName(f)!).ToArray() : Array.Empty<string>();
        public string TheFile => Directory.GetFiles(Folder).Single();

        /// <summary>From the map to the first picture of the fight.</summary>
        public void Begin(string stage)
        {
            Order = null;
            Menu.Desk.Go("Quests");
            Menu.Pass(900);
            Tap("Stage/" + stage);
            Tap(MenuFrame.Main);
            Assert.IsNotNull(Order, "no fight, but " + string.Join(", ", Menu.Ids));
            Scene();
        }

        /// <summary>Long enough for Arts: strong enemies for this team. Its start was paid and its answer lost, so it begins with Go on.</summary>
        public void BeginATough()
        {
            var battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = Long, Units = new long[] { 101, 102, 104 } }, Menu.Player.Units, 6, 300_000);
            foreach (var unit in battle.Units) unit.Attack = 150;
            var order = new FightOrder(battle.Stage, battle.Units.Select(QuestFight.ToSim).ToArray(), battle.Seed);
            battle.StartHash = BattleFingerprint.Of(RulesFromConfig.Make(PaperMenu.Config), SetupFromConfig.Make(PaperMenu.Config, order.Stage, order.Party), order.Seed);
            Quests.Battle = battle;
            Assert.IsTrue(GoOn());
            Assert.AreEqual(0, Fight!.State.Tick);
        }

        /// <summary>Battle, and Go on in the pop-up. False: no fight came.</summary>
        public bool GoOn()
        {
            Order = null;
            if (!Menu.Has(MenuFrame.Main)) Battle();
            Tap(MenuFrame.Main);
            return GoOnAsked();
        }

        /// <summary>The pop-up with Go on stands there already.</summary>
        public bool GoOnAsked()
        {
            Order = null;
            Tap("GoOn");
            if (Order == null) return false;
            Scene();
            return true;
        }

        private void Battle()
        {
            Menu.Desk.Go("Quests");
            Menu.Pass(900);
            Tap("Stage/" + Easy);
        }

        public void Tap(string id)
        {
            Assert.IsTrue(Menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", Menu.Ids));
            Menu.Pass(900);
        }

        /// <summary>What the Battle scene does with an order.</summary>
        public void Scene()
        {
            Fight = Order!.Start(PaperMenu.Config);
            Tally = Fights.TallyOf(Fight) ?? new Tally(Fight);
            Recorder = Fights.Began(Order, Fight);
        }

        /// <summary>The system ends the app without a word: what is on the disk now is all that there is. The next start of it stands at Home.</summary>
        public void Kill()
        {
            var next = NewFolder();
            foreach (var file in Kept)
                // A block is one call to the system, which a killed app does not cut. Whoever reads beside it could see half of it.
                WaitUntil(() =>
                {
                    File.Copy(Path.Combine(Folder, file), Path.Combine(next, file), true);
                    return Recorder == null || SavedFight.Read(File.ReadAllBytes(Path.Combine(next, file))) != null;
                }, "a whole file");
            var (old, recorder) = (Folder, Recorder);
            recorder?.Dispose();
            if (Directory.Exists(old)) Directory.Delete(old, true);
            Folder = next;
            AnotherStart();
        }

        /// <summary>The player leaves the app, and it goes to the back first.</summary>
        public void Close()
        {
            Recorder?.Settle();
            Kill();
        }

        public void AnotherStart()
        {
            (Fight, Recorder, Order) = (null, null, null);
            if (QuestFight.Now is { } now) QuestFight.Ended(now.Token, false);
            Menu.Desk.End();
            Menu.Desk.Way.Forget();
            NewApp();
            Menu.ComeBack();
        }

        /// <summary>One tick, however far the disk is behind: a test plays much faster than anybody could.</summary>
        public void Step() => Step(Fight!, Recorder);

        public static void Step(Fight fight, FightRecorder? recorder)
        {
            fight.SkipMoment();
            fight.Pass(Tick);
            if ((fight.Clock.Holds & Hold.Saving) != 0) recorder!.Settle(5000);
        }

        /// <summary>To the end, and the pages after it, as the overlay does it.</summary>
        public void ToTheEnd(Action? each = null)
        {
            for (var i = 0; i < 100_000 && !Fight!.IsOver; i++)
            {
                each?.Invoke();
                Step();
            }
            Assert.IsTrue(Fight!.IsOver);
            foreach (var phase in new[] { EndPhase.Standing, EndPhase.Word, EndPhase.Darkening, EndPhase.Results }) AfterTheFight.Ended(Order!, Fight, Tally!, phase);
            Recorder?.Dispose();
            Menu.ComeBack();
        }

        public void WaitUntil(Func<bool> done, string what)
        {
            for (var i = 0; i < 1000; i++)
            {
                if (done()) return;
                Thread.Sleep(5);
            }
            Assert.Fail("5 seconds, " + what);
        }

        public void Dispose()
        {
            Recorder?.Dispose();
            QuestFight.Open = _open; // in Unity the scene tests need the real ones
            QuestFight.Result = _result;
            QuestFight.GoOn = _goOn;
            QuestFight.Over = _over;
            MenuPlaces.First = _first;
            AfterTheFight.Keeper = _keeper;
            Menu.Dispose();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private void NewApp()
        {
            Files = new SavedFights(Folder, Reports.Add);
            Fights = new OpenFights(Files, AppVersion, work => Task.FromResult(work())); // in turn, so a test sees the same on every machine
            QuestFight.GoOn = Fights.GoOnAsync;
            QuestFight.Over = Fights.Over;
        }

        private string NewFolder() => Directory.CreateDirectory(Path.Combine(_root, (++_folders).ToString())).FullName;
    }

    /// <summary>Taps what comes to mind, also what cannot be done, but always the same for the same number.</summary>
    internal sealed class Thumbs
    {
        private readonly Random _random;
        public Thumbs(int seed) => _random = new Random(seed);

        public void Maybe(Fight fight)
        {
            if (_random.Next(6) > 0) return;
            var unit = _random.Next(fight.Setup.Players.Length);
            var what = _random.Next(9);
            if (what < 7) fight.Press(new BattleInput(0, 0, unit, (InputAction)what, what > 3 ? _random.Next(3) : BattleInput.AnyTarget));
            else if (what == 7) fight.Press(BattleInput.SetAuto(0, 0, unit, (AutoSlot)_random.Next(5), (AutoMode)_random.Next(2)));
            else fight.Press(BattleInput.SetAutoArts(0, 0, unit, (AutoArts)_random.Next(3)));
        }
    }

    /// <summary>A disk that a test can hold up or fill, and that knows who came to it.</summary>
    internal sealed class Disk
    {
        private readonly ManualResetEventSlim _open = new ManualResetEventSlim(true);

        public volatile bool IsFull;
        public volatile int Halves;
        public System.Collections.Concurrent.ConcurrentDictionary<int, int> Threads { get; } = new System.Collections.Concurrent.ConcurrentDictionary<int, int>();

        public void Hold() => _open.Reset();
        public void LetGo() => _open.Set();

        public Stream Open(string path, bool isNew)
        {
            Came();
            return new Slow(this, new FileStream(path, isNew ? FileMode.Create : FileMode.Open, FileAccess.Write, FileShare.ReadWrite));
        }

        private void Came()
        {
            Threads[Environment.CurrentManagedThreadId] = 1;
            _open.Wait();
        }

        private sealed class Slow : Stream
        {
            private readonly Disk _disk;
            private readonly Stream _file;
            public Slow(Disk disk, Stream file) => (_disk, _file) = (disk, file);

            public override void Write(byte[] buffer, int offset, int count)
            {
                _disk.Came();
                if (!_disk.IsFull)
                {
                    _file.Write(buffer, offset, count);
                    return;
                }
                _file.Write(buffer, offset, count / 2); // as much as there was room for
                _file.Flush();
                _disk.Halves++;
                throw new IOException("the disk is full");
            }

            public override void Flush()
            {
                _disk.Came();
                _file.Flush();
            }

            public override void SetLength(long value) => _file.SetLength(value);
            public override long Position { get => _file.Position; set => _file.Position = value; }
            public override long Length => _file.Length;
            public override bool CanRead => false;
            public override bool CanSeek => true;
            public override bool CanWrite => true;
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => _file.Seek(offset, origin);
            protected override void Dispose(bool disposing) => _file.Dispose();
        }
    }
}
