using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;

namespace Game.ArenaScreens
{
    /// <summary>
    /// The pages of a ranking that are here, put together so that nobody stands in it twice and nobody is left out, although others fight meanwhile and each page is
    /// of another moment. When the next page comes, the one before it is asked for again. As long as the same people are on it, nobody has crossed its end, and all
    /// is well. Otherwise somebody went over it, up or down: then the one before that is asked for too, and so on up to one where nothing has changed.
    /// It never changes: the next page makes a new one.
    /// </summary>
    internal sealed class RankingList
    {
        private const int MostPasses = 4;
        private readonly ArenaRanking[] _pages;

        /// <summary>Different people with the same six digits and the same name. The server told both at the same time.</summary>
        private readonly HashSet<(int, string)> _twins;

        private RankingList(IEnumerable<ArenaRanking> pages, HashSet<(int, string)> twins, params (int, string)[] once)
        {
            (_pages, _twins) = (pages.ToArray(), twins);
            var left = new HashSet<(int, string)>(once);
            Places = _pages.SelectMany(p => p.Places).Where(p => !once.Contains((p.Tag, p.Name)) || left.Remove((p.Tag, p.Name))).ToArray();
        }

        /// <summary>The season, the own place and its neighbours.</summary>
        public ArenaRanking First => _pages[0];
        public IReadOnlyList<ArenaRankingPlace> Places { get; }
        public int Pages => _pages.Length;
        public bool More => _pages[_pages.Length - 1].More && _pages.Length < GetArenaRankingRequest.MostPages;

        /// <summary>From the top, with so many pages if there are as many.</summary>
        public static async Task<RankingList> LoadAsync(Func<GetArenaRankingRequest, Task<ArenaRanking>> ask, bool last, int pages)
        {
            var list = new RankingList(new[] { await ask(new GetArenaRankingRequest { LastSeason = last }) }, new HashSet<(int, string)>());
            while (list.Pages < pages && list.More) list = await list.NextAsync(ask, last);
            return list;
        }

        public async Task<RankingList> NextAsync(Func<GetArenaRankingRequest, Task<ArenaRanking>> ask, bool last)
        {
            var pages = _pages.ToList();
            pages.Add(await Page(pages.Count));
            await Back(pages.Count - 2, false);
            var twins = _twins;
            for (var pass = 0; pass < MostPasses && Twice(pages).Any(); pass++)
            {
                // Somebody who moved just while these were asked for, or two of the same name. All over again until nobody moves: who is there twice then is two.
                if (await Back(pages.Count - 1, true)) twins = new HashSet<(int, string)>(_twins.Concat(Twice(pages)));
                if (twins != _twins) break;
            }
            // It never came to rest. Whoever stands there twice is shown where the latest answer has them, which is the upper place, and the next page asks again.
            if (twins == _twins && Twice(pages) is { Length: > 0 } twice) return new RankingList(pages, twins, twice);
            return new RankingList(pages, twins);

            Task<ArenaRanking> Page(int number) => ask(new GetArenaRankingRequest { LastSeason = last, Page = number, Season = First.Season });

            // True: the same people stood on each page that was asked for.
            async Task<bool> Back(int from, bool all)
            {
                var still = true;
                for (var i = from; i >= 0; i--)
                {
                    var now = await Page(i);
                    var same = SamePeople(pages[i], now);
                    pages[i] = now;
                    if (!now.More) pages.RemoveRange(i + 1, pages.Count - i - 1); // so many are gone
                    still &= same;
                    if (same && !all && Fits(pages, i)) break;
                }
                return still;
            }
        }

        /// <summary>What stands above this page is still right beside it.</summary>
        private bool Fits(List<ArenaRanking> pages, int at)
        {
            if (at == 0) return true;
            if (Across(pages, at).Any()) return false;
            if (pages[at - 1].Places.LastOrDefault() is { } above && pages[at].Places.FirstOrDefault() is { } below && (above.Rating < below.Rating || above.Place > below.Place)) return false;
            var mine = pages.Skip(at).SelectMany(p => p.Places).FirstOrDefault(p => p.IsMe);
            return mine == null || pages[0].Me is { } me && (me.Place, me.Rating) == (mine.Place, mine.Rating);
        }

        private (int, string)[] Twice(List<ArenaRanking> pages) => Enumerable.Range(1, pages.Count - 1).SelectMany(at => Across(pages, at)).Distinct().ToArray();

        /// <summary>Who stands on both sides of the beginning of this page.</summary>
        private IEnumerable<(int, string)> Across(List<ArenaRanking> pages, int at) =>
            pages.Take(at).SelectMany(Known).Intersect(pages.Skip(at).SelectMany(Known)).Where(who => !_twins.Contains(who));

        private static bool SamePeople(ArenaRanking one, ArenaRanking other) =>
            one.Places.Length == other.Places.Length && Known(one).OrderBy(who => who).SequenceEqual(Known(other).OrderBy(who => who));

        /// <summary>Whoever is not shown cannot be told from others who are not.</summary>
        private static IEnumerable<(int, string)> Known(ArenaRanking page) => page.Places.Where(p => p.Tag != 0).Select(p => (p.Tag, p.Name));
    }
}
