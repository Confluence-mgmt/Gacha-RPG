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
    /// However restless it is, a list is made with MostCalls questions at most. Who stands on two pages even then is shown once, and the next page asks again.
    /// It never changes: the next page makes a new one.
    /// </summary>
    internal sealed class RankingList
    {
        /// <summary>The most questions for one list. All twenty pages twice fit into it: that is what it takes to be sure of a thousand places.</summary>
        internal const int MostCalls = 2 * GetArenaRankingRequest.MostPages;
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

        /// <summary>From the top, with so many pages if there are as many. First all of them once, then once more from the last but one up.</summary>
        public static async Task<RankingList> LoadAsync(Func<GetArenaRankingRequest, Task<ArenaRanking>> ask, bool last, int pages)
        {
            var first = new RankingList(new[] { await ask(new GetArenaRankingRequest { LastSeason = last }) }, new HashSet<(int, string)>());
            if (pages <= 1 || !first.More) return first;
            var round = new Round(first, ask, last, 1);
            while (round.Pages.Count < Math.Min(pages, GetArenaRankingRequest.MostPages) && round.Pages[round.Pages.Count - 1].More) round.Pages.Add(await round.Page(round.Pages.Count));
            var still = await round.Back(round.Pages.Count - 2, true);
            // The last one was asked for only once. Nobody moved on any other: when it has not changed either, who is there twice is two.
            var two = round.Twice().Any() && still && await round.Again(round.Pages.Count - 1);
            return await round.Settled(two);
        }

        public async Task<RankingList> NextAsync(Func<GetArenaRankingRequest, Task<ArenaRanking>> ask, bool last)
        {
            var round = new Round(this, ask, last, 0);
            round.Pages.Add(await round.Page(round.Pages.Count));
            await round.Back(round.Pages.Count - 2, false);
            return await round.Settled(false);
        }

        /// <summary>The questions for one list, one after another, and what is known by them so far.</summary>
        private sealed class Round
        {
            private readonly RankingList _from;
            private readonly Func<GetArenaRankingRequest, Task<ArenaRanking>> _ask;
            private readonly bool _last;
            private int _calls;

            public Round(RankingList from, Func<GetArenaRankingRequest, Task<ArenaRanking>> ask, bool last, int calls)
            {
                (_from, _ask, _last, _calls) = (from, ask, last, calls);
                Pages = from._pages.ToList();
            }

            public List<ArenaRanking> Pages { get; }

            public Task<ArenaRanking> Page(int number)
            {
                _calls++;
                return _ask(new GetArenaRankingRequest { LastSeason = _last, Page = number, Season = _from.First.Season });
            }

            /// <summary>One page once more. True: the same people stand on it.</summary>
            public async Task<bool> Again(int at)
            {
                var now = await Page(at);
                var same = SamePeople(Pages[at], now);
                Pages[at] = now;
                if (!now.More) Pages.RemoveRange(at + 1, Pages.Count - at - 1); // so many are gone
                return same;
            }

            /// <summary>From this page up, all of them or up to one where nothing has changed. True: the same people stood on each page that was asked for.</summary>
            public async Task<bool> Back(int from, bool all)
            {
                var still = true;
                for (var i = from; i >= 0; i--)
                {
                    var same = await Again(i);
                    still &= same;
                    if (same && !all && _from.Fits(Pages, i)) break;
                }
                return still;
            }

            public (int, string)[] Twice() => _from.Twice(Pages);

            /// <summary>The list, when nobody stands in it twice any more. two: whoever does is known to be two people.</summary>
            public async Task<RankingList> Settled(bool two)
            {
                // Somebody moved just while these were asked for, or two have the same name. All over again until nobody moves: who is there twice then is two.
                // Never only a part of the pages, whose upper ones would then be older than the lower ones.
                for (var pass = 0; !two && pass < MostPasses && _calls + Pages.Count <= MostCalls && Twice().Any(); pass++) two = await Back(Pages.Count - 1, true);
                var twice = Twice();
                if (two) return new RankingList(Pages, new HashSet<(int, string)>(_from._twins.Concat(twice)));
                // It never came to rest. Whoever stands there twice is shown where the latest answer has them, which is the upper place, and the next page asks again.
                return new RankingList(Pages, _from._twins, twice);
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
