using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Unlock = Game.Contracts.Unlock;

namespace Game.Quests
{
    /// <summary>How far the player is with a stage, a place, a chapter.</summary>
    public enum Standing
    {
        /// <summary>Not open yet: the server does not have it in its list.</summary>
        Closed,

        /// <summary>Something in it is open and was not won.</summary>
        New,

        /// <summary>Everything was won, and a goal is left.</summary>
        Clear,
        Complete,
    }

    /// <summary>
    /// What the config knows about the stages, and what the server says about this player. Nobody else asks either of them, so the
    /// screens never decide for themselves what is open, won or paid.
    /// </summary>
    public static class Stages
    {
        /// <summary>So many banners a chapter has. The config has only stages, so its Normal ones are dealt out to them in their order.</summary>
        public const int Places = 5;

        /// <summary>A part of the server that a button asks about before it leads to a fight.</summary>
        private static readonly MenuPlace Fights = new MenuPlace("Fights", _ => { }) { Feature = "Battles" };
        private static readonly MenuPlace Giant = new MenuPlace("Giants", _ => { }) { Feature = "Battles", Needs = Unlock.GiantBosses };

        /// <summary>A fight of so many ticks was lost only because it was too long: both sides still stood. The app counts as the server does.</summary>
        public static bool TimeWasOver(MenuDesk desk, long ticks) => desk.Config.Combat.Battle.TimeLimitMs is > 0 and var most && ticks * 1000 / Game.Sim.SimInfo.TicksPerSecond >= most;

        public static Stage? Row(MenuDesk desk, string id) => desk.Config.Tables.StageTable.TryFindById(id, out var row) ? row : null;

        /// <summary>The numbers of all chapters there are, in order.</summary>
        public static int[] Chapters(MenuDesk desk) => Story(desk).Select(s => s.Story!.Chapter).Distinct().OrderBy(c => c).ToArray();

        /// <summary>The place of a stage within its chapter, from 1. A Hard one is where its Normal one is.</summary>
        public static int PlaceOf(MenuDesk desk, Stage stage)
        {
            var many = Story(desk).Count(s => s.Story!.Chapter == stage.Story!.Chapter && s.Story.HardOf == null);
            return Math.Min(Places, (stage.Story!.Number - 1) * Places / Math.Max(1, many) + 1);
        }

        /// <summary>The stages of a chapter, or of one place in it: the Normal ones in their order, then the Hard ones. The tables have them in the order of their ids.</summary>
        public static IEnumerable<Stage> Of(MenuDesk desk, int chapter, int place = 0) =>
            Story(desk).Where(s => s.Story!.Chapter == chapter && (place == 0 || PlaceOf(desk, s) == place))
                .OrderBy(s => s.Story!.HardOf != null).ThenBy(s => s.Story!.Number);

        /// <summary>What the server says about one of the story. Null: it is not open.</summary>
        public static StageInfo? Known(MenuDesk desk, string id) => desk.Player.Progress.Stages.FirstOrDefault(s => s.Id == id);

        public static Standing StandingOf(StageInfo stage) => !stage.Won ? Standing.New : stage.Goals.All(g => g.Done) ? Standing.Complete : Standing.Clear;

        /// <summary>Of several together: one that is new makes all of it new.</summary>
        public static Standing StandingOf(MenuDesk desk, IEnumerable<Stage> stages)
        {
            var known = stages.Select(s => Known(desk, s.Id)).Where(s => s != null).Select(s => StandingOf(s!)).ToArray();
            return known.Length == 0 ? Standing.Closed : known.Min();
        }

        /// <summary>The flag on a banner or a row, and its color. Null: none.</summary>
        public static (string Text, string Tint)? Flag(Standing standing) => standing switch
        {
            Standing.New => (TextIds.New, "danger"),
            Standing.Clear => (TextIds.Clear, "heal"),
            Standing.Complete => (TextIds.Complete, "support"),
            _ => ((string, string)?)null,
        };

        /// <summary>Where the player goes on: what the server names next, else the first one that is open and new, else the last one.</summary>
        public static StageInfo? Newest(MenuDesk desk)
        {
            var open = desk.Player.Progress.Stages;
            return open.FirstOrDefault(s => s.Id == desk.Player.Progress.Next.Stage) ?? open.FirstOrDefault(s => !s.Won) ?? open.LastOrDefault();
        }

        /// <summary>For the eye only: one star for each ten levels of the party that a stage is made for.</summary>
        public static int Stars(Stage stage) => Math.Max(1, Math.Min(10, ((stage.Level ?? 1) + 9) / 10));

        /// <summary>In the first week of a player the story costs nothing.</summary>
        public static bool IsFree(MenuDesk desk) => desk.Player.Daily.Energy.StoryFreeUntilMs > desk.Now.ToUnixTimeMilliseconds();

        /// <summary>What one try costs now. The server has the last word, and says no when it is another number.</summary>
        public static int Cost(MenuDesk desk, Stage stage) =>
            stage.Story != null && IsFree(desk) ? 0 : stage.Energy;

        /// <summary>A Hard one has the name of its Normal one, a level of the Weekly Raid that of its boss.</summary>
        public static string Name(MenuDesk desk, string id)
        {
            var words = desk.Words;
            if (words.HasName("stage." + id)) return words.Name("stage." + id);
            if (WeeklyBossOf(desk, id) is { } boss) return words.Name("raid." + boss.Id);
            return Row(desk, id)?.Story?.HardOf is { } normal ? words.Text(TextIds.Hard, ("stage", Name(desk, normal))) : words.Text(TextIds.StageUnknown);
        }

        /// <summary>2-4, for a Hard one the same as for its Normal one. Null: it is not of the story.</summary>
        public static string? Number(MenuDesk desk, Stage stage) => stage.Story is { } story ? desk.Words.Text(TextIds.Number, ("chapter", story.Chapter), ("number", story.Number)) : null;

        /// <summary>The name of a place in a chapter. Null: it has none yet.</summary>
        public static string? PlaceName(MenuDesk desk, int chapter, int place) => desk.Words.HasText(TextIds.Place + chapter + "." + place) ? desk.Words.Text(TextIds.Place + chapter + "." + place) : null;

        /// <summary>The picture of where it is fought, as on its banner.</summary>
        public static string Picture(MenuDesk desk, Stage stage) => stage.Story is { } story ? BannerArt.OfPlace(story.Chapter, PlaceOf(desk, stage))
            : stage.Daily != null ? BannerArt.OfDaily(KindOf(stage.Id)) : IsGiant(desk, stage) ? BannerArt.OfGiant(ElementOfGiant(desk, stage)) : BannerArt.Event;

        /// <summary>What a goal asks for.</summary>
        public static string Asks(MenuDesk desk, BonusGoal goal) => goal.Count switch
        {
            BonusCount.Falls when goal.Most == 0 => desk.Words.Text(TextIds.GoalNoFalls),
            BonusCount.Falls => desk.Words.Text(TextIds.GoalFalls, ("count", goal.Most)),
            BonusCount.TimeMs => desk.Words.Text(TextIds.GoalTime, ("seconds", goal.Most / 1000)),
            _ => desk.Words.Text(TextIds.GoalUnits, ("count", goal.Most)),
        };

        /// <summary>A thing and how many of it.</summary>
        public static string Thing(MenuDesk desk, string id, long count) => desk.Words.Text(TextIds.Thing, ("name", Things.Name(desk.Words, id)), ("count", Written.Number(count)));

        public static string? About(MenuDesk desk, Stage stage) => Things.Words(desk.Words, TextIds.About, stage.Story?.HardOf ?? stage.Id);

        /// <summary>raids.json has every raid that a room can be opened for, the giants too. Only a level of one of its bosses is of the Weekly Raid.</summary>
        private static WeeklyRaidBoss? WeeklyBossOf(MenuDesk desk, string stage) => desk.Config.Tables.RaidTable.All.FirstOrDefault(r => r.Stage == stage) is { } raid
            ? desk.Config.WeeklyRaid?.Bosses.FirstOrDefault(b => b.Levels.Contains(raid.Id)) : null;

        /// <summary>Those with a boss that are in no other list: the config has no list of them.</summary>
        public static Stage[] Giants(MenuDesk desk) => desk.Config.Tables.StageTable.All.Where(s => IsGiant(desk, s)).ToArray();

        /// <summary>A giant can be fought together. So can the boss of an event, but only the server's answer about the event says which one that is.</summary>
        public static bool IsGiant(MenuDesk desk, Stage stage) => stage.Story == null && stage.Daily == null
            && stage.Waves.Any(w => w.Enemies.Any(e => e.Boss != null))
            && WeeklyBossOf(desk, stage.Id) == null
            && desk.Config.Tables.GameEventTable.All.All(e => !e.Has(stage.Id));

        /// <summary>That of its boss, as the look calls it: fire. neutral when nobody knows.</summary>
        public static string ElementOfGiant(MenuDesk desk, Stage stage) =>
            stage.Waves.SelectMany(w => w.Enemies).Select(e => e.Boss).LastOrDefault(b => b != null) is { } boss && desk.Config.Tables.BossTable.TryFindById(boss, out var row) && desk.Config.Tables.EnemyTable.TryFindById(row.Enemy, out var enemy) ? enemy.Element.ToString().ToLowerInvariant() : "neutral";

        /// <summary>Why no fight can begin there now, in the words of the server. Null: nothing is in the way.</summary>
        public static (string Title, string Text)? WhyNot(MenuDesk desk, Stage stage) => desk.WhyNot(IsGiant(desk, stage) ? Giant : Fights);

        /// <summary>What a daily stage and its harder ones have in common: d_xp of d_xp_2.</summary>
        public static string KindOf(string id) => id.LastIndexOf('_') is var at && at > 0 && int.TryParse(id.Substring(at + 1), out _) ? id.Substring(0, at) : id;

        public static string KindName(MenuDesk desk, string kind, string stage) =>
            desk.Words.HasText(TextIds.Daily + kind) ? desk.Words.Text(TextIds.Daily + kind) : Name(desk, stage);

        private static IEnumerable<Stage> Story(MenuDesk desk) => desk.Config.Tables.StageTable.All.Where(s => s.Story != null);
    }
}
