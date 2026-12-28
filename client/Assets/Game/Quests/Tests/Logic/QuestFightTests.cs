using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Sim;
using Game.UiKit;
using Grpc.Core;
using NUnit.Framework;

namespace Game.Quests.Tests
{
    /// <summary>What goes to the server with the start of a fight.</summary>
    public sealed class QuestFightTests
    {
        private PaperMenu _menu = null!;
        private QuestCalls _calls = null!;
        private Func<FightOrder, bool> _open = null!;
        private IAutoSettings? _before;
        private readonly List<FightOrder> _fights = new List<FightOrder>();

        [SetUp]
        public void SetUp()
        {
            _menu = new PaperMenu(ScreenshotTests.Everything());
            _calls = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            (_open, _before) = (QuestFight.Open, QuestFight.Settings);
            _fights.Clear();
            QuestFight.Settings = null;
            QuestFight.Open = order =>
            {
                _fights.Add(order);
                return true;
            };
            _menu.Start();
        }

        [TearDown]
        public void TearDown()
        {
            (QuestFight.Open, QuestFight.Settings) = (_open, _before); // in Unity the scene tests need the real ones
            _menu.Dispose();
        }

        /// <summary>The registered place is asked for each unit, in the order of the team. Null is a unit that has none.</summary>
        [Test]
        public void SettingsOfTheUnits()
        {
            var place = new Place();
            place.Kept[101] = Skill(AutoMode.On);
            place.Kept[104] = Skill(AutoMode.BossOnly);
            QuestFight.Settings = place;
            Prepare();
            Assert.AreEqual(1, place.Loaded);
            Tap(MenuFrame.Main);
            var asked = _calls.Started.Single();
            CollectionAssert.AreEqual(new long[] { 101, 102, 104 }, asked.Units);
            Assert.AreEqual(3, asked.Auto.Length);
            Assert.AreEqual((int)AutoMode.On, asked.Auto[0]!.Modes[0]);
            Assert.IsNull(asked.Auto[1]);
            Assert.AreEqual((int)AutoMode.BossOnly, asked.Auto[2]!.Modes[0]);
            Assert.AreEqual(AutoMode.On, _fights.Single().Party[0].Auto.Modes[0], "and the fight here is the same");
        }

        /// <summary>Without a place: nothing goes along, as before.</summary>
        [Test]
        public void WithoutAPlace()
        {
            Prepare();
            Tap(MenuFrame.Main);
            Assert.IsEmpty(_calls.Started.Single().Auto);
        }

        /// <summary>Without the tick nothing happens by itself, whatever was set.</summary>
        [Test]
        public void WithoutTheTick()
        {
            var place = new Place();
            place.Kept[101] = Skill(AutoMode.On);
            QuestFight.Settings = place;
            Prepare();
            Tap("Auto");
            Tap(MenuFrame.Main);
            Assert.IsTrue(_calls.Started.Single().Auto.All(a => a!.Modes.All(m => m == (int)AutoMode.Off)));
        }

        /// <summary>As long as the settings are not there no fight begins with others than the player chose. Retry brings them.</summary>
        [Test]
        public void NotBeforeTheyAreThere()
        {
            var place = new Place { Fault = new RpcException(new Status(StatusCode.Unavailable, "")) };
            QuestFight.Settings = place;
            Prepare();
            Assert.AreEqual("off", _menu.Part(MenuFrame.Main).Tint);
            Tap("Close");
            place.Fault = null;
            Tap(MenuFrame.Main);
            Assert.IsEmpty(_calls.Started, "this tap asks once more");
            Tap(MenuFrame.Main);
            Assert.AreEqual(3, _calls.Started.Single().Auto.Length);
        }

        private static BattleAuto Skill(AutoMode mode)
        {
            var modes = new int[Enum.GetValues(typeof(AutoSlot)).Length];
            modes[0] = (int)mode;
            return new BattleAuto { Modes = modes };
        }

        private void Prepare()
        {
            _menu.Desk.Go("Quests");
            _menu.Pass(1000);
            Tap("Stage/" + QuestCalls.Next);
        }

        private void Tap(string id)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", _menu.Ids));
            _menu.Pass(1000);
        }

        private sealed class Place : IAutoSettings
        {
            public Dictionary<long, BattleAuto> Kept { get; } = new Dictionary<long, BattleAuto>();
            public Exception? Fault { get; set; }
            public int Loaded { get; private set; }

            public Task LoadAsync(MenuDesk desk)
            {
                Loaded++;
                return Fault == null ? Task.CompletedTask : Task.FromException(Fault);
            }

            public BattleAuto? Of(long unit) => Kept.TryGetValue(unit, out var auto) ? auto : null;
        }
    }
}
