using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.Quests;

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
            if (LostFights.Help(desk, next.Stage) != null) return desk.Words.Text(TextIds.NextGrow);
            if (LostFights.Yard(desk, next.Stage) is { } yard) return desk.Words.Text(TextIds.NextYard, ("stage", Stages.Name(desk, yard)));
            return desk.Words.Text(next.Kind switch
            {
                NextKind.BonusGoals => TextIds.NextGoals,
                NextKind.DailyStage => TextIds.NextDaily,
                _ => TextIds.NextStory,
            }, ("stage", Stages.Name(desk, next.Stage)));
        }

        /// <summary>To the page with Battle of the very stage that the server names, and after a defeat there first to the books that would help. A kind or a stage of a newer server: to the list.</summary>
        private static void GoOn(MenuDesk desk)
        {
            if (!desk.Player.Loaded) return;
            var next = desk.Player.Progress.Next;
            if (next.Kind == NextKind.FirstSession) desk.Go(Session);
            else if (next.Stage == null || Stages.Row(desk, next.Stage) == null || QuestFight.Result?.Invoke(null) != null) desk.Go(QuestPlaces.Quests);
            else if (LostFights.Help(desk, next.Stage) is { } help) LostFights.Train(desk, next.Stage, help.Weakest, help.Team);
            else if (LostFights.Yard(desk, next.Stage) is { } yard) desk.Go(new PreparePage(yard));
            else if (!QuestPlaces.IsShut(desk, next.Stage) && !QuestPlaces.IsShort(desk, next.Stage)) desk.Go(new PreparePage(next.Stage));
        }
    }
}
