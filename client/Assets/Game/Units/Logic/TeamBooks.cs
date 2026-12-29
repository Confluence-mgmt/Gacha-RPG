using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>
    /// What the training books of the player can do for a team: whether they help, whom first, and who gets which when all of them are shared. Only to lead and to propose. What a
    /// book really does the server says before each step, and that is what the screens show. The curve is that of the config, and ServerTests hold it against the server's.
    /// </summary>
    public static class TeamBooks
    {
        /// <summary>Dealt out in at most so many heaps for each kind, so that thousands of books take no time.</summary>
        private const int Heaps = 200;

        /// <summary>The XP from this level to the next.</summary>
        public static long Step(GrowthXp xp, int level) => (long)Math.Floor(xp.Factor * Math.Pow(level, xp.PowerTenths / 10d) + 1e-9);

        /// <summary>Whether what lies there raises one of them by a level at least.</summary>
        public static bool Help(MenuDesk desk, IEnumerable<long> team) => Weakest(desk, team) != null;

        /// <summary>One of them stands below the highest level that books can bring him to, whether there are books or not.</summary>
        public static bool CanGrow(MenuDesk desk, IEnumerable<long> team) => Growth(desk) is { } rules && Members(desk, team).Any(u => u.Level < Cap(rules, u));

        /// <summary>
        /// The lowest of those whom the books raise by a level. Null: they help nobody here. Counted are those that he can take: just below his highest level the next one may hold more than he has room for.
        /// </summary>
        public static UnitInfo? Weakest(MenuDesk desk, IEnumerable<long> team) => !(Growth(desk) is { } rules) ? null : Members(desk, team)
            .Where(u => u.Level < Cap(rules, u) && Share(desk, new[] { u.Id }).Values.SelectMany(books => books).Sum(b => b.Count * Each(desk, rules, rules.Xp.Items.First(i => i.Id == b.Item), u)) >= Step(rules.Xp, u.Level) - u.Xp)
            .OrderBy(u => u.Level).ThenBy(u => u.Xp).FirstOrDefault();

        /// <summary>
        /// All books, so that the lowest come up first and the team ends as even as it can: those of an element to whom they give more, then the large before the small, each one to whoever stands
        /// lowest by then. No more than one can take.
        /// </summary>
        /// <returns>By the id of the unit, each with something to use. Nobody is there who gets nothing.</returns>
        public static Dictionary<long, ItemCount[]> Share(MenuDesk desk, IEnumerable<long> team)
        {
            var gets = new Dictionary<long, ItemCount[]>();
            if (!(Growth(desk) is { } rules)) return gets;
            var pupils = Members(desk, team).Select(u => new Pupil(u, Total(rules.Xp, u.Level) + u.Xp, Total(rules.Xp, Math.Max(u.Level, Cap(rules, u))))).ToArray();
            foreach (var (book, have) in Held(desk, rules).OrderBy(b => b.Book.Element == null).ThenByDescending(b => b.Book.Xp).ThenBy(b => b.Book.Id, StringComparer.Ordinal))
            {
                var heap = (have + Heaps - 1) / Heaps;
                for (var left = have; left > 0;)
                {
                    Pupil? next = null;
                    foreach (var pupil in pupils)
                    {
                        if (pupil.Xp + Each(desk, rules, book, pupil.Unit) > pupil.Most) continue;
                        if (next == null || Fits(pupil) && !Fits(next) || Fits(pupil) == Fits(next) && pupil.Xp < next.Xp) next = pupil;
                    }
                    if (next == null) break;
                    var each = Each(desk, rules, book, next.Unit);
                    var count = Math.Min(Math.Min(left, heap), (next.Most - next.Xp) / each);
                    next.Xp += count * each;
                    next.Gets[book.Id] = (next.Gets.TryGetValue(book.Id, out var had) ? had : 0) + count;
                    left -= count;
                }

                bool Fits(Pupil pupil) => book.Element != null && UnitCards.Row(desk, pupil.Unit.Unit)?.Element == book.Element;
            }
            foreach (var pupil in pupils.Where(p => p.Gets.Count > 0)) gets.Add(pupil.Unit.Id, pupil.Gets.Select(g => new ItemCount { Item = g.Key, Count = g.Value }).ToArray());
            return gets;
        }

        /// <summary>Such as "4 x Training Manual, 20 x Training Notes and 1 more".</summary>
        public static string Say(MenuDesk desk, IReadOnlyCollection<ItemCount> books, int most)
        {
            var named = string.Join(", ", books.Take(most).Select(b => Refusals.Amount(desk, b.Item, b.Count)));
            return books.Count <= most ? named : desk.Words.Text(TextIds.AndMore, ("things", named), ("count", books.Count - most));
        }

        private static UnitGrowthRules? Growth(MenuDesk desk) => desk.Config.Growth;
        private static IEnumerable<UnitInfo> Members(MenuDesk desk, IEnumerable<long> team) => team.Where(id => id != 0).Distinct().Select(desk.Player.Unit).Where(u => u != null).Select(u => u!);
        private static IEnumerable<(XpMaterial Book, long Have)> Held(MenuDesk desk, UnitGrowthRules rules) => rules.Xp.Items.Select(b => (b, desk.Player.Count(b.Id))).Where(b => b.Item2 > 0 && b.b.Xp > 0);

        private static long Each(MenuDesk desk, UnitGrowthRules rules, XpMaterial book, UnitInfo unit) =>
            book.Element != null && UnitCards.Row(desk, unit.Unit)?.Element == book.Element ? (long)book.Xp * rules.Xp.SameElementBp / 10_000 : book.Xp;

        /// <summary>From here on no book helps.</summary>
        private static int Cap(UnitGrowthRules rules, UnitInfo unit) => Math.Min(rules.Xp.ItemLevelCap, rules.Tiers.FirstOrDefault(t => (int)t.Tier == unit.Tier)?.LevelCap ?? 0);

        private static long Total(GrowthXp xp, int level)
        {
            var sum = 0L;
            for (var l = 1; l < level; l++) sum += Step(xp, l);
            return sum;
        }

        private sealed class Pupil
        {
            public Pupil(UnitInfo unit, long xp, long most) => (Unit, Xp, Most) = (unit, xp, most);

            public UnitInfo Unit { get; }

            /// <summary>All since level 1, and the most that books can bring it to.</summary>
            public long Xp { get; set; }
            public long Most { get; }
            public Dictionary<string, long> Gets { get; } = new Dictionary<string, long>();
        }
    }
}
