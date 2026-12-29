using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Results;
using Game.Results.Tests;
using Game.Story;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>
    /// A new player on a phone of paper, in front of a SessionServer. The scenes, the fights, the results, growing and wearing are the real pages.
    /// </summary>
    public sealed class SessionCalls : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "first-session-" + Guid.NewGuid().ToString("N"));
        private readonly (Func<FightOrder, bool>, Func<Guid?, MenuPage?>?, Func<MenuDesk, MenuPage?>?, ResultKeeper) _before;
        private readonly (Action<MenuDesk, MenuPage, string?>?, Func<MenuDesk, string, Action?>?) _story;
        private readonly Func<FightOrder, bool> _opening;

        public SessionCalls(SessionStep at = SessionStep.AgeQuestion, bool age = true) : this(PaperMenu.Glasses[0].Glass, at, age) { }

        public SessionCalls(UiKit.Glass glass, SessionStep at = SessionStep.AgeQuestion, bool age = true)
        {
            _before = (QuestFight.Open, QuestFight.Result, MenuPlaces.First, AfterTheFight.Keeper);
            _story = (QuestPlaces.Scenes, QuestPlaces.ReadAgain);
            _opening = Opening.Open;
            Menu = new PaperMenu(glass, HomePlaces.All().Concat(QuestPlaces.All()).Concat(SessionPlaces.All()).ToArray());
            NewApp();
            QuestFight.Open = order => Fights(order);
            Opening.Open = order => Fights(order);
            (QuestFight.Result, MenuPlaces.First) = (AfterTheFight.Waiting, AfterTheFight.First);
            HomePage.Session = SessionPlaces.Runs;
            var player = Menu.Player;
            player.WithUnits().WithGear();
            Quests = new QuestCalls(player, PaperMenu.Config) { Health = 60_000 };
            Results = new ResultCalls(player, Quests, PaperMenu.Config)
            {
                Own = new[] { ResultCalls.Thing(DropKind.Material, "xp_small", 40), ResultCalls.Thing(DropKind.Currency, "gold", 600) },
                Luck = Array.Empty<DropThing>(),
                Also = _ => Server!.Drop(),
            };
            Server = new SessionServer(player, PaperMenu.Config, at, age);
        }

        public PaperMenu Menu { get; }
        public QuestCalls Quests { get; }
        public ResultCalls Results { get; }
        public SessionServer Server { get; }
        public bool HasAge { get => Server.HasAge; set => Server.HasAge = value; }
        public List<FightOrder> Opened { get; } = new List<FightOrder>();
        public FirstSessionInfo Info => Server.Info;
        public FreeSummonInfo Free => Server.Free;
        public SessionStep Step => Info.Step;

        /// <summary>A step on another phone: everything that this one has seen is old.</summary>
        public void ElsewhereTo(SessionStep step) => Server.To(step);

        /// <summary>Another phone did something in this very step.</summary>
        public void ElsewhereSomething() => Server.Older();

        /// <summary>Into which fight the app goes.</summary>
        private bool Fights(FightOrder order)
        {
            Opened.Add(order);
            return true;
        }

        /// <summary>The app was closed and begins again: nothing is left but what lies on the phone and on the server.</summary>
        public void Kill()
        {
            Menu.Desk.Way.Forget();
            NewApp();
            Menu.ComeBack();
            Menu.Pass(1000);
        }

        private void NewApp()
        {
            AfterTheStory.Use(_folder, text => throw new AssertionException(text));
            SessionPlaces.Memory = new SessionMemory(Path.Combine(_folder, "first-session"), () => SignIn.Player, p => throw new AssertionException(p));
            AfterTheFight.Keeper = new ResultKeeper(Path.Combine(_folder, "result"), p => throw new AssertionException(p));
            Opening.Report = e => Menu.Faults.Add(e);
            Opening.Read = () => System.Threading.Tasks.Task.FromResult(File.ReadAllText(Path.Combine(PaperMenu.Repo, OpeningFile.Path)));
            var scenes = new StageScenes(() => System.Threading.Tasks.Task.FromResult(File.ReadAllText(Path.Combine(PaperMenu.Repo, StoryFile.Path))),
                new StoryMemory(Path.Combine(_folder, "story"), () => SignIn.Player, p => throw new AssertionException(p)), _ => true, e => throw e);
            (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = (scenes.Tick, scenes.ReadAgain);
        }

        /// <summary>To the end of the fight that was opened last, and back to the menus.</summary>
        public void PlayTheFight()
        {
            var order = Opened[Opened.Count - 1];
            ResultCalls.Play(PaperMenu.Config, order, (o, f, t, p) => Opening.Ended(o, f, p) || AfterTheFight.Ended(o, f, t, p));
            Menu.ComeBack();
        }

        /// <summary>A finger on this part, and the time that the page needs for it.</summary>
        public void Tap(string id, float then = 1000)
        {
            Assert.IsTrue(Menu.Tap(id), id + " takes no tap at " + Step + "; there are " + string.Join(", ", Menu.Ids));
            Menu.Pass(then);
        }

        /// <summary>Through the pages of a result, to the page behind it.</summary>
        public void ThroughTheResult()
        {
            for (var i = 0; i < 12 && Menu.Desk.Page is EndPage; i++)
            {
                if (!Menu.Tap("Ok") && !Menu.Tap("Next")) Menu.Tap(EndPage.Anywhere);
                Menu.Pass(3000);
            }
            Assert.IsNotInstanceOf<EndPage>(Menu.Desk.Page, string.Join(", ", Menu.Ids));
        }

        public void Dispose()
        {
            Menu.Dispose();
            (QuestFight.Open, QuestFight.Result, MenuPlaces.First, AfterTheFight.Keeper) = _before;
            (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = _story;
            Opening.Open = _opening;
            HomePage.Session = null;
            AfterTheStory.Use(null, _ => { });
            QuestFight.Ended(Quests.Battle?.Token ?? Guid.Empty);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }
    }
}
