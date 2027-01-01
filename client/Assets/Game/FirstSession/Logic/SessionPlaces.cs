using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Equip;
using Game.Menu;
using Game.Quests;
using Game.Units;

namespace Game.FirstSession
{
    /// <summary>What this feature brings: the page that leads a new player, and the one glowing button on Home, for him and for everybody after him.</summary>
    public static class SessionPlaces
    {
        public const string Session = "FirstSession", Continue = "Continue";

        /// <summary>FirstSessionFeature sets the one that lasts, a test its own.</summary>
        public static SessionMemory Memory { get; set; } = new SessionMemory("", () => Guid.Empty, _ => { });

        public static IEnumerable<MenuPlace> All()
        {
            yield return new MenuPlace(Session, () => new SessionPage());
            yield return new MenuPlace(Continue, GoOn) { Line = About };
        }

        /// <summary>For HomePage.Session. Null: neither this phone nor the server has said it yet.</summary>
        public static bool? Runs(MenuDesk desk)
        {
            var mine = Memory.Mine();
            if (mine.IsThrough) return false;
            if (!desk.Player.Loaded) return null;
            if (desk.Player.Progress.Session.Step != SessionStep.Finished) return true;
            mine.IsOver();
            return false;
        }

        /// <summary>What the server says is next, in one line. Null: the session, whose page says it itself.</summary>
        private static string? About(MenuDesk desk)
        {
            var next = desk.Player.Progress.Next;
            if (!desk.Player.Loaded || next.Kind == NextKind.FirstSession || next.Stage == null) return null;
            return Next(desk, next.Stage).Line;
        }

        /// <summary>
        /// What helps most now, in the one order there is: what the button says, and where it leads. The very stage that the server names, or after the story what helps most; after a defeat there first the
        /// books that would help, or the yard that has them, and before a hard fight Auto equip.
        /// </summary>
        private static (string Line, Action Go) Next(MenuDesk desk, string named)
        {
            var words = desk.Words;
            var after = AfterTheStory.Next(desk);
            var step = after ?? new NextStep(named);
            if (!(step.Stage is { } stage)) return (words.Text(TextIds.NextWake, ("hero", Things.Name(words, desk.Player.Unit(step.Wakes)!.Unit))), () => AfterTheStory.Go(desk, step));
            if (LostFights.Help(desk, stage) is { } help) return (words.Text(TextIds.NextGrow), () => LostFights.Train(desk, stage, help.Weakest, help.Team));
            if (LostFights.Yard(desk, stage) is { } yard) return (words.Text(TextIds.NextYard, ("stage", Stages.Name(desk, yard))), () => desk.Go(new PreparePage(yard)));
            if (Gear(desk, stage) is { } item) return (words.Text(TextIds.NextGear), () =>
            {
                Memory.Mine().HasSeenGear(item);
                desk.Way.Push(desk.Way.Place, new PreparePage(stage)); // behind Finish lies the page with Battle
                desk.Go(new ColumnsPage(PreparePage.NumberOf(desk)));
            }
                );
            var isDaily = desk.Player.Progress.Daily.Any(d => d.Id == stage);
            var line = step.Goal is { } goal ? words.Text(TextIds.NextGoal, ("goal", Stages.Asks(desk, goal)))
                : words.Text(after == null ? TextIds.NextStory : step.IsGiant ? TextIds.NextGiant : isDaily ? TextIds.NextDaily : TextIds.NextGoals, ("stage", Stages.Name(desk, stage)));
            return (line, () =>
            {
                if (!QuestPlaces.IsShut(desk, stage) && !QuestPlaces.IsShort(desk, stage)) AfterTheStory.Go(desk, step);
            }
            );
        }

        /// <summary>
        /// Before a fight that is made for more than the level of the team: an item lies there that one of them could wear, and he was not led to Auto equip for it yet. New players own two to five
        /// and wear one. Null: nothing of that.
        /// </summary>
        private static long? Gear(MenuDesk desk, string stage)
        {
            var team = UnitsPage.TeamOf(desk, PreparePage.NumberOf(desk));
            if (!(Stages.Row(desk, stage)?.Level > team.Where(u => u != null).Select(u => u!.Level).DefaultIfEmpty(int.MaxValue).Average())) return null;
            return BetterGear.Newest(desk, team) is { } item && item > Memory.Mine().SeenGear ? item : (long?)null;
        }

        /// <summary>A kind or a stage of a newer server, or a result that he has not seen yet: to the list.</summary>
        private static void GoOn(MenuDesk desk)
        {
            if (!desk.Player.Loaded) return;
            var next = desk.Player.Progress.Next;
            if (next.Kind == NextKind.FirstSession) desk.Go(Session);
            else if (next.Stage == null || Stages.Row(desk, next.Stage) == null || QuestFight.Result?.Invoke(null) != null) desk.Go(QuestPlaces.Quests);
            else Next(desk, next.Stage).Go();
        }
    }
}
