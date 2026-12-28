using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Resume;
using Game.Sim;
using Game.UiKit;
using NUnit.Framework;
using Element = Game.UiKit.Element;

namespace Game.ArenaScreens.Tests
{
    /// <summary>A phone with the real menus, sim and files, and the server of ArenaCalls. Its app can be closed at any moment and started again.</summary>
    public sealed class ArenaApp : IDisposable
    {
        private readonly Func<FightOrder, bool> _open = QuestFight.Open;
        private readonly Func<MenuDesk, MenuPage?>? _first = MenuPlaces.First;
        private readonly SavedFights? _files = ArenaFights.Files;
        private readonly string _version = ArenaFights.AppVersion;
        private readonly Action<Exception> _report = ArenaFights.Report;
        private readonly Func<Func<ArenaReady>, Task<ArenaReady>> _aside = ArenaFights.Aside;
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "arena-" + Guid.NewGuid().ToString("N"));

        public ArenaApp(Glass? glass = null)
        {
            Menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, QuestPlaces.All().Append(ArenaPlaces.Arena()).Concat(new[] { QuestPlaces.Shop, "Units", "Equip", "Summon", "Menu" }.Select(tab => new MenuPlace(tab, () => new EmptyShop()))).ToArray());
            _ = new QuestCalls(Menu.Player, PaperMenu.Config);
            Arena = new ArenaCalls(Menu.Player, PaperMenu.Config);
            Ranking = new RankingCalls(Menu.Player);
            Menu.Player.Wallet[ArenaPlaces.Medal] = 140;
            QuestFight.Open = order =>
            {
                Order = order;
                return Opens;
            };
            MenuPlaces.First = ArenaFights.FirstAfter(null);
            ArenaFights.Report = Reports.Add;
            ArenaFights.Aside = work => Task.FromResult(work());
            ArenaFights.AppVersion = "1.0 (é)";
            Files();
            Menu.Start();
        }

        public PaperMenu Menu { get; }
        public ArenaCalls Arena { get; }
        public RankingCalls Ranking { get; }
        public bool Opens { get; set; } = true;
        public List<Exception> Reports { get; } = new List<Exception>();
        public List<string> Notes { get; } = new List<string>();
        public FightOrder? Order { get; private set; }
        public Fight? Fight { get; private set; }
        public FightRecorder? Recorder { get; private set; }

        /// <summary>All that the Arena has on the disk, and only the taps of it.</summary>
        public string[] Kept => Directory.Exists(_folder) ? Directory.GetFiles(_folder) : Array.Empty<string>();
        public string[] Taps => Kept.Where(f => f.EndsWith(".taps", StringComparison.Ordinal)).ToArray();
        public MenuPage? Page => Menu.Desk.Page;

        public void Go()
        {
            Menu.Desk.Go(ArenaPlaces.Id);
            Menu.Pass(1000);
        }

        public void Tap(string id, float then = 1000)
        {
            Assert.IsTrue(Menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", Menu.Ids));
            Menu.Pass(then);
        }

        /// <summary>From the Arena to the first picture of the fight.</summary>
        public void Begin(int row = 0)
        {
            Go();
            Tap("Row/" + row);
            Tap(MenuFrame.Main);
            Menu.Pass(EntrancePopUp.StandsMs);
            Scene();
        }

        /// <summary>What the Battle scene does with an order.</summary>
        public void Scene()
        {
            Assert.IsNotNull(Order, "no fight, but " + string.Join(", ", Menu.Ids));
            Fight = Order!.Start(PaperMenu.Config);
            Recorder = ArenaFights.Began(Order, Fight);
        }

        public void Play(int ticks)
        {
            for (var i = 0; i < ticks && !Fight!.IsOver; i++)
            {
                Fight.SkipMoment();
                Fight.Pass(1f / SimInfo.TicksPerSecond);
                if ((Fight.Clock.Holds & Hold.Saving) != 0) Recorder!.Settle(5000); // a test plays much faster than anybody could
            }
        }

        /// <summary>To the last blow, and the scene after it.</summary>
        public void ToTheEnd()
        {
            Play(100_000);
            Assert.IsTrue(Fight!.IsOver);
            foreach (var phase in new[] { EndPhase.Standing, EndPhase.Word, EndPhase.Darkening, EndPhase.Results }) Assert.IsTrue(ArenaFights.Ended(Order!, Fight, phase));
            Recorder?.Dispose();
            Back();
        }

        /// <summary>The menus come up again.</summary>
        public void Back()
        {
            Menu.ComeBack();
            Menu.Pass(1000);
        }

        /// <summary>The app is closed, whatever it did, and started again. It stands at Home, and only the files are left.</summary>
        public void Kill()
        {
            Recorder?.Settle(5000);
            Recorder?.Dispose();
            (Order, Fight, Recorder) = (null, null, null);
            Files();
            Menu.Desk.End();
            Menu.Desk.Way.Forget();
            Menu.ComeBack();
        }

        /// <summary>As at the start of the app: what it remembered is gone, and what lies on the disk is there.</summary>
        private void Files()
        {
            ArenaFights.Forget();
            ArenaFights.Files = new SavedFights(_folder, Notes.Add);
            ArenaPlaces.Notes = new ArenaNotes(_folder, Notes.Add);
        }

        public void Dispose()
        {
            Recorder?.Dispose();
            ArenaFights.Forget();
            QuestFight.Open = _open; // in Unity the scene tests need the real ones
            MenuPlaces.First = _first;
            (ArenaFights.Files, ArenaFights.AppVersion, ArenaFights.Report, ArenaFights.Aside) = (_files, _version, _report, _aside);
            Menu.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private sealed class EmptyShop : MenuPage
        {
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }
    }
}
