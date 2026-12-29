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
            var step = AfterTheStory.Next(desk);
            if (step != null && step.Stage == null) return desk.Words.Text(TextIds.NextWake, ("hero", Things.Name(desk.Words, desk.Player.Unit(step.Wakes)!.Unit)));
            var stage = step?.Stage ?? next.Stage;
            if (LostFights.Help(desk, stage) != null) return desk.Words.Text(TextIds.NextGrow);
            if (LostFights.Yard(desk, stage) is { } yard) return desk.Words.Text(TextIds.NextYard, ("stage", Stages.Name(desk, yard)));
            if (Gear(desk, stage) != null) return desk.Words.Text(TextIds.NextGear);
            if (step?.Goal is { } goal) return desk.Words.Text(TextIds.NextGoal, ("goal", Stages.Asks(desk, goal)));
            var isDaily = desk.Player.Progress.Daily.Any(d => d.Id == stage);
            return desk.Words.Text(step == null ? TextIds.NextStory : step.IsGiant ? TextIds.NextGiant : isDaily ? TextIds.NextDaily : TextIds.NextGoals, ("stage", Stages.Name(desk, stage)));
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

        /// <summary>To the page with Battle of the very stage that the server names, or after the story to what helps most, and after a defeat there first to the books that would help, before a hard one to Auto equip. A kind or a stage of a newer server: to the list.</summary>
        private static void GoOn(MenuDesk desk)
        {
            if (!desk.Player.Loaded) return;
            var next = desk.Player.Progress.Next;
            if (next.Kind == NextKind.FirstSession) desk.Go(Session);
            else if (next.Stage == null || Stages.Row(desk, next.Stage) == null || QuestFight.Result?.Invoke(null) != null) desk.Go(QuestPlaces.Quests);
            else
            {
                var step = AfterTheStory.Next(desk) ?? new NextStep(next.Stage);
                if (step.Stage == null) AfterTheStory.Go(desk, step);
                else if (LostFights.Help(desk, step.Stage) is { } help) LostFights.Train(desk, step.Stage, help.Weakest, help.Team);
                else if (LostFights.Yard(desk, step.Stage) is { } yard) desk.Go(new PreparePage(yard));
                else if (Gear(desk, step.Stage) is { } item)
                {
                    Memory.Mine().HasSeenGear(item);
                    desk.Way.Push(desk.Way.Place, new PreparePage(step.Stage)); // behind Finish lies the page with Battle
                    desk.Go(new ColumnsPage(PreparePage.NumberOf(desk)));
                }
                else if (!QuestPlaces.IsShut(desk, step.Stage) && !QuestPlaces.IsShort(desk, step.Stage)) AfterTheStory.Go(desk, step);
            }
        }
    }
}
