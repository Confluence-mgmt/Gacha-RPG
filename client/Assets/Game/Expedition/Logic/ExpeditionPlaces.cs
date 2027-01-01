using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;

namespace Game.Expedition
{
    /// <summary>The button on Home, and how a place is called and drawn.</summary>
    public static class ExpeditionPlaces
    {
        public const string Expedition = "Expedition";

        /// <summary>The painted islands that the map of the world has too.</summary>
        private static readonly Dictionary<string, string> Lands = new Dictionary<string, string>(StringComparer.Ordinal) { ["gate"] = "land", ["harbor"] = "land2", ["tree"] = "land3" };
        private static readonly string[] Any = { "land", "land2", "land3" };

        /// <param name="watch">Knows when a chest is there, also while the page is not open.</param>
        public static MenuPlace Map(ExpeditionWatch watch) =>
            new MenuPlace(Expedition, () => new ExpeditionPage(watch)) { Feature = "Expedition", IsThere = () => watch.IsThere, Mark = _ => watch.Mark };

        /// <summary>A place that this app does not know yet: one of the three.</summary>
        public static string Land(string id, int index) => Lands.TryGetValue(id, out var land) ? land : Any[index % Any.Length];

        public static string Name(MenuDesk desk, string id) => desk.Words.HasName("expedition." + id) ? desk.Words.Name("expedition." + id) : desk.Words.Text(TextIds.Title);

        /// <summary>Such as 1-10.</summary>
        public static string Stage(MenuDesk desk, string id) => desk.Config.Tables.StageTable.TryFindById(id, out var row) && row.Story is { } story ? story.Chapter + "-" + story.Number : id;

        /// <summary>6 h, 5 h 12 min, 12 min. The last minute says its seconds.</summary>
        public static string Time(MenuDesk desk, long milliseconds)
        {
            var left = TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
            if (left.TotalMinutes < 1) return desk.Words.Text(TextIds.Seconds, ("seconds", Written.Seconds(left)));
            // Up, as the seconds do: the last minute of an hour never says less than there is.
            var minutes = (long)Math.Ceiling(left.TotalMinutes);
            var (hours, rest) = (minutes / 60, minutes % 60);
            return hours == 0 ? desk.Words.Text(TextIds.Minutes, ("minutes", rest)) : rest == 0 ? desk.Words.Text(TextIds.Hours, ("hours", hours)) : desk.Words.Text(TextIds.HoursMinutes, ("hours", hours), ("minutes", rest));
        }

        public static string Heroes(MenuDesk desk, int count) => count == 1 ? desk.Words.Text(TextIds.HeroesOne) : desk.Words.Text(TextIds.Heroes, ("count", count));

        /// <summary>By the clock of the server.</summary>
        public static bool IsBack(JourneyInfo journey, long now) => now >= journey.BackAtMs;
    }
}
