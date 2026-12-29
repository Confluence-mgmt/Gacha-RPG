using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>Where a material comes from, out of the config: nothing here is written down twice, so a new stage or shop is there by itself.</summary>
    public static class Sources
    {
        /// <summary>The place that shows what there is beside the story. It gets the kind of a daily stage or the id of a giant.</summary>
        private const string Exploring = "Exploring", Story = "Quests", Raid = "Raid", Shop = "Shop";

        /// <summary>One place, and the way there.</summary>
        public sealed class Source
        {
            public Source(string name, string place, object? with = null) => (Name, Place, With) = (name, place, with);

            /// <summary>Ready to show.</summary>
            public string Name { get; }
            public string Place { get; }
            public object? With { get; }

            /// <summary>What has to be open for it, besides the place itself.</summary>
            public Contracts.Unlock? Needs { get; set; }

            /// <summary>A shrine: it is there on the days of its element. Null: every day.</summary>
            public Element? Element { get; set; }
        }

        /// <summary>The nearest first: daily stages, giants, the story, the raid, the shops that are always there. What only an event has is not here: it is gone when he looks for it.</summary>
        public static IReadOnlyList<Source> Of(MenuDesk desk, string item)
        {
            var (tables, words) = (desk.Config.Tables, desk.Words);
            bool Gives(string? drop) => drop != null && tables.DropTable.TryFindById(drop, out var row) && row.Entries.Any(e => e.Reward.Id == item);
            var stages = tables.StageTable.All.Where(s => (s.Drops.Any(Gives) || Gives(s.LuckTable)) && tables.GameEventTable.All.All(e => !e.Has(s.Id))).ToArray();
            var found = new List<Source>();
            foreach (var kind in stages.Where(s => s.Daily != null).GroupBy(s => Kind(s.Id)).Where(k => words.HasText(TextIds.Daily + k.Key))) found.Add(new Source(words.Text(TextIds.Daily + kind.Key), Exploring, kind.Key) { Element = kind.First().Daily!.Element });
            foreach (var giant in stages.Where(s => s.Daily == null && s.Story == null && words.HasName("stage." + s.Id)).OrderBy(s => s.Level)) found.Add(new Source(words.Name("stage." + giant.Id), Exploring, giant.Id) { Needs = Contracts.Unlock.GiantBosses });
            if (stages.Any(s => s.Story != null)) found.Add(new Source(words.Text(TextIds.FromStory), Story));
            var weekly = desk.Config.WeeklyRaid?.Bosses.SelectMany(b => b.Levels).ToArray() ?? Array.Empty<string>();
            if (tables.RaidTable.All.Any(r => weekly.Contains(r.Id) && (r.Always ?? Array.Empty<Cost>()).Concat(r.Full ?? Array.Empty<Cost>()).Any(c => c.Id == item))) found.Add(new Source(words.Text(TextIds.FromRaid), Raid) { Needs = Contracts.Unlock.WeeklyRaid });
            foreach (var shop in tables.ShopRowTable.All.Where(s => s.OpensAt == null && s.ClosesAt == null && s.Lines.Any(l => l.Gives.Any(g => g.Id == item)) && tables.GameEventTable.All.All(e => e.Shop != s.Id) && words.HasName("shop." + s.Id)))
                found.Add(new Source(words.Name("shop." + shop.Id), Shop, shop.Id) { Needs = Earned(shop) });
            return found;
        }

        /// <summary>Says how much of it there is and where it comes from, and leads there. It leads only to a place that he may enter now; when there is none, it says what opens the nearest one.</summary>
        public static void Tell(MenuDesk desk, string item, long have, long need)
        {
            var words = desk.Words;
            var all = Ordered(desk, item);
            var text = words.Text(TextIds.HaveOf, ("have", Written.Number(have)), ("need", Written.Number(need))) + "\n"
                + (all.Length == 0 ? words.Text(IsToCome(desk, item) ? TextIds.GiantToCome : TextIds.FromNowhere) : words.Text(TextIds.FoundAt, ("place", string.Join(", ", all.Take(Most).Select(s => s.Source.Name)))));
            if (all.Length > 0 && all[0].Shut is { } shut) text += "\n" + shut.Words;
            var way = all.Length > 0 && all[0].Shut == null ? all[0].Source : null;
            desk.Open(way == null ? new MessagePopUp(Things.Name(words, item), text, words.Text(TextIds.Shut)) : new MessagePopUp(Things.Name(words, item), text, words.Text(TextIds.Shut), words.Text(TextIds.GoThere), () => desk.Go(way.Place, way.With)));
        }

        /// <summary>The name of the nearest one, for a page that has room for one. Null: there is none.</summary>
        public static string? Nearest(MenuDesk desk, string item) => Ordered(desk, item).Select(s => s.Source.Name).FirstOrDefault();

        /// <summary>Nobody can win it yet, says the config: its giant is still to come.</summary>
        public static bool IsToCome(MenuDesk desk, string item) => desk.Config.Tables.MaterialTable.TryFindById(item, out var row) && row.Unearnable != null;

        /// <summary>What is open comes first; then what only another day opens, the soonest first.</summary>
        private static (Source Source, (int Order, string Words)? Shut)[] Ordered(MenuDesk desk, string item) =>
            Of(desk, item).Select(s => (s, Shut(desk, s))).OrderBy(s => s.Item2?.Order ?? -1).ToArray();

        /// <summary>More names than these are no help.</summary>
        private const int Most = 3;

        /// <summary>After every day of the week.</summary>
        private const int NotByWaiting = 8;

        /// <summary>Why he cannot go there now, and what comes sooner than something else. Null: he can.</summary>
        private static (int Order, string Words)? Shut(MenuDesk desk, Source source)
        {
            var words = desk.Words;
            string Of(string why) => words.Text(TextIds.OpensBy, ("place", source.Name), ("why", why));
            if (!(MenuPlaces.FindThere(source.Place) is { } place)) return (NotByWaiting + 1, Of(words.Text(Menu.TextIds.Locked)));
            if (desk.WhyNot(place) is { } why) return (NotByWaiting, Of(why.Text));
            if (source.Needs != null && desk.WhyNot(new MenuPlace(source.Name, _ => { }) { Needs = source.Needs }) is { } needs) return (NotByWaiting, Of(needs.Text));
            if (source.Element == null || desk.Player.Progress.Daily.Any(d => Kind(d.Id) == (string?)source.With)) return null;
            // The moment at which the stages of today end is the beginning of the next day, whatever the hour is.
            var next = desk.Player.Progress.DailyEndsAtMs is > 0 and var ends ? DateTimeOffset.FromUnixTimeMilliseconds(ends) : desk.Now.AddDays(1);
            var week = desk.Config.Story?.Week.All();
            for (var i = 0; i < week?.Count; i++)
            {
                var day = next.AddDays(i).UtcDateTime.DayOfWeek;
                if (week[((int)day + 6) % 7].Contains(source.Element.Value)) return (i, words.Text(TextIds.OpensOn, ("place", source.Name), ("day", words.Text(TextIds.Day + day.ToString().ToLowerInvariant()))));
            }
            return (NotByWaiting, Of(words.Text(Menu.TextIds.Locked)));
        }

        /// <summary>What a shop takes is earned in one place alone: as long as that is shut, the shop is no help.</summary>
        private static Contracts.Unlock? Earned(ShopRow shop) => shop.Lines.SelectMany(l => l.Price).Select(p => p.Id switch
        {
            "arena_medal" => Contracts.Unlock.Arena,
            "guild_mark" => Contracts.Unlock.Guilds,
            _ => (Contracts.Unlock?)null,
        }).FirstOrDefault(u => u != null);

        /// <summary>d_xp of d_xp_2.</summary>
        private static string Kind(string stage) => stage.Substring(0, Math.Max(0, stage.LastIndexOf('_')));
    }
}
