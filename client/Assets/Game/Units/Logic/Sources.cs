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
        }

        /// <summary>The nearest first: daily stages, giants, the story, the raid, the shops that are always there. What only an event has is not here: it is gone when he looks for it.</summary>
        public static IReadOnlyList<Source> Of(MenuDesk desk, string item)
        {
            var (tables, words) = (desk.Config.Tables, desk.Words);
            bool Gives(string? drop) => drop != null && tables.DropTable.TryFindById(drop, out var row) && row.Entries.Any(e => e.Reward.Id == item);
            var stages = tables.StageTable.All.Where(s => (s.Drops.Any(Gives) || Gives(s.LuckTable)) && tables.GameEventTable.All.All(e => !e.Has(s.Id))).ToArray();
            var found = new List<Source>();
            foreach (var kind in stages.Where(s => s.Daily != null).Select(s => Kind(s.Id)).Distinct().Where(k => words.HasText(TextIds.Daily + k))) found.Add(new Source(words.Text(TextIds.Daily + kind), Exploring, kind));
            foreach (var giant in stages.Where(s => s.Daily == null && s.Story == null && words.HasName("stage." + s.Id)).OrderBy(s => s.Level)) found.Add(new Source(words.Name("stage." + giant.Id), Exploring, giant.Id));
            if (stages.Any(s => s.Story != null)) found.Add(new Source(words.Text(TextIds.FromStory), Story));
            var weekly = desk.Config.WeeklyRaid?.Bosses.SelectMany(b => b.Levels).ToArray() ?? Array.Empty<string>();
            if (tables.RaidTable.All.Any(r => weekly.Contains(r.Id) && (r.Always ?? Array.Empty<Cost>()).Concat(r.Full ?? Array.Empty<Cost>()).Any(c => c.Id == item))) found.Add(new Source(words.Text(TextIds.FromRaid), Raid));
            foreach (var shop in tables.ShopRowTable.All.Where(s => s.OpensAt == null && s.ClosesAt == null && s.Lines.Any(l => l.Gives.Any(g => g.Id == item)) && tables.GameEventTable.All.All(e => e.Shop != s.Id) && words.HasName("shop." + s.Id)))
                found.Add(new Source(words.Name("shop." + shop.Id), Shop, shop.Id));
            return found;
        }

        /// <summary>Says how much of it there is, where it comes from, and leads there.</summary>
        public static void Tell(MenuDesk desk, string item, long have, long need)
        {
            var words = desk.Words;
            var all = Of(desk, item);
            // A shrine is open on some days only: today's way comes before that of another day.
            var way = all.FirstOrDefault(s => IsOpen(desk, s) && MenuPlaces.FindThere(s.Place) != null);
            var text = words.Text(TextIds.HaveOf, ("have", Written.Number(have)), ("need", Written.Number(need))) + "\n"
                + (all.Count == 0 ? words.Text(TextIds.FromNowhere) : words.Text(TextIds.From, ("places", string.Join(", ", all.Take(Most).Select(s => s.Name)))));
            if (all.Count > 0 && all.All(s => !IsOpen(desk, s))) text += "\n" + words.Text(TextIds.NotToday);
            desk.Open(way == null ? new MessagePopUp(Things.Name(words, item), text, words.Text(TextIds.Shut)) : new MessagePopUp(Things.Name(words, item), text, words.Text(TextIds.Shut), words.Text(TextIds.GoThere), () => desk.Go(way.Place, way.With)));
        }

        /// <summary>More names than these are no help.</summary>
        private const int Most = 3;

        /// <summary>A daily stage that is not on today has nothing to lead to. Everything else says itself when it is not open.</summary>
        private static bool IsOpen(MenuDesk desk, Source source) =>
            source.Place != Exploring || !desk.Words.HasText(TextIds.Daily + source.With) || desk.Player.Progress.Daily.Any(d => Kind(d.Id) == (string?)source.With);

        /// <summary>d_xp of d_xp_2.</summary>
        private static string Kind(string stage) => stage.Substring(0, Math.Max(0, stage.LastIndexOf('_')));
    }
}
