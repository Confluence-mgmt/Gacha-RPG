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
    /// Who goes from one page to another moves everybody between by one place. So somebody stands on two pages, and the one that was asked for longer ago is asked
    /// for again, then the next, until the whole way is new. And whoever stood at the end of a page and is nowhere when it comes again went over that end: then the page there is asked for again.
    /// However restless it is, a list is made with MostCalls questions at most. Who stands on two pages even then is shown once, and the next page asks again.
    /// It never changes: the next page makes a new one.
    /// </summary>
    internal sealed class RankingList
    {
        /// <summary>The most questions for one list. All twenty pages twice fit into it.</summary>
        internal const int MostCalls = 2 * GetArenaRankingRequest.MostPages;

        /// <summary>So many of them are kept to put right who moves in the last moment.</summary>
        private const int Kept = 6;
        private readonly ArenaRanking[] _pages;

        /// <summary>Different people with the same six digits and the same name. The server told both at the same time.</summary>
        private readonly HashSet<(int, string)> _twins;

        private RankingList(IEnumerable<ArenaRanking> pages, HashSet<(int, string)> twins, params (int, string)[] once)
        {
            (_pages, _twins) = (pages.ToArray(), twins);
            var left = new HashSet<(int, string)>(once);
            Places = _pages.SelectMany(p => p.Places).Where(p => once.Length == 0 || !once.Contains(Who(p)) || left.Remove(Who(p))).ToArray();
        }

        /// <summary>The season, the own place and its neighbours.</summary>
        public ArenaRanking First => _pages[0];
        public IReadOnlyList<ArenaRankingPlace> Places { get; }
        public int Pages => _pages.Length;
        public bool More => _pages[_pages.Length - 1].More && _pages.Length < GetArenaRankingRequest.MostPages;

        /// <summary>From the top, with so many pages if there are as many. All of them once, what somebody moved meanwhile put right, and then as many once more as there are questions left.</summary>
        public static async Task<RankingList> LoadAsync(Func<GetArenaRankingRequest, Task<ArenaRanking>> ask, bool last, int pages)
        {
            var first = new RankingList(new[] { await ask(new GetArenaRankingRequest { LastSeason = last }) }, new HashSet<(int, string)>());
            if (pages <= 1 || !first.More) return first;
            var round = new Round(first, ask, last, 1);
            while (round.Pages.Count < Math.Min(pages, GetArenaRankingRequest.MostPages) && round.Pages[round.Pages.Count - 1].More) round.Pages.Add(await round.Page(round.Pages.Count));
            return await round.Settled(true);
        }

        public async Task<RankingList> NextAsync(Func<GetArenaRankingRequest, Task<ArenaRanking>> ask, bool last)
        {
            var round = new Round(this, ask, last, 0);
            round.Pages.Add(await round.Page(round.Pages.Count));
            await round.Back(round.Pages.Count - 2);
            return await round.Settled(false);
        }

        /// <summary>The questions for one list, one after another, and what is known by them so far.</summary>
        private sealed class Round
        {
            private readonly RankingList _from;
            private readonly Func<GetArenaRankingRequest, Task<ArenaRanking>> _ask;
            private readonly bool _last;
            private int _calls;

            /// <summary>When each answer came, as a number that grows. What came before this round is the oldest.</summary>
            private readonly Dictionary<ArenaRanking, int> _asked = new Dictionary<ArenaRanking, int>();

            /// <summary>
            /// Everybody has a number here, from 0, and each answer is turned into numbers once. All of a long list is looked through after each of its forty questions, and
            /// people by their names would make that the most expensive work of the page.
            /// </summary>
            private readonly Dictionary<(int, string), int> _numbers = new Dictionary<(int, string), int>();
            private readonly List<(int, string)> _names = new List<(int, string)>();
            private readonly Dictionary<ArenaRanking, int[]> _known = new Dictionary<ArenaRanking, int[]>();

            /// <summary>
            /// The pages to which somebody went who stands nowhere now. When one player leaps far, over the end of what is here, all between move by one place, and nobody has to stand anywhere twice
            /// for it: without these he who went over the end of a page would be missing.
            /// </summary>
            private readonly HashSet<int> _beside = new HashSet<int>();

            /// <summary>Known to be two people.</summary>
            private readonly HashSet<int> _two;

            public Round(RankingList from, Func<GetArenaRankingRequest, Task<ArenaRanking>> ask, bool last, int calls)
            {
                (_from, _ask, _last, _calls) = (from, ask, last, calls);
                Pages = from._pages.ToList();
                foreach (var page in Pages) _asked[page] = 0;
                _two = new HashSet<int>(from._twins.Select(Number));
            }

            public List<ArenaRanking> Pages { get; }

            private int Number((int, string) who)
            {
                if (_numbers.TryGetValue(who, out var number)) return number;
                _names.Add(who);
                return _numbers[who] = _names.Count - 1;
            }

            /// <summary>Who stands on it, from the top.</summary>
            private int[] Known(ArenaRanking page) => _known.TryGetValue(page, out var known) ? known : _known[page] = Array.ConvertAll(page.Places, p => Number(Who(p)));

            public async Task<ArenaRanking> Page(int number)
            {
                _calls++;
                var page = await _ask(new GetArenaRankingRequest { LastSeason = _last, Page = number, Season = _from.First.Season });
                _asked[page] = _calls;
                return page;
            }

            /// <summary>One page once more. True: the same people stand on it.</summary>
            public async Task<bool> Again(int at)
            {
                var (before, now) = (Pages[at], await Page(at));
                var same = SamePeople(before, now);
                Pages[at] = now;
                _beside.Remove(at);
                if (!now.More)
                {
                    Pages.RemoveRange(at + 1, Pages.Count - at - 1); // so many are gone
                    _beside.RemoveWhere(i => i > at);
                }
                if (same || before.Places.Length == 0) return same;
                // Whoever stood at an end of it and is nowhere now went over that end: he is on the page there, and what we have of that one is older.
                var (still, here) = (new HashSet<int>(Known(now)), new HashSet<int>(Pages.SelectMany(Known)));
                bool IsGone(IEnumerable<int> fromTheEnd) => fromTheEnd.TakeWhile(who => !still.Contains(who)).Any(who => !here.Contains(who));
                if (at > 0 && IsGone(Known(before))) _beside.Add(at - 1);
                if (at + 1 < Pages.Count && IsGone(Known(before).Reverse())) _beside.Add(at + 1);
                return false;
            }

            /// <summary>From this page up to one where nothing has changed.</summary>
            public async Task Back(int from)
            {
                for (var i = from; i >= 0; i--)
                    if (await Again(i) && Fits(i)) break;
            }

            /// <summary>
            /// The list, when nobody stands in it twice any more. twice: each page is looked at a second time, the oldest first, because a player who is not shown
            /// can move somebody out of sight without standing anywhere twice.
            /// </summary>
            public async Task<RankingList> Settled(bool twice)
            {
                var first = _calls;
                var quiet = new HashSet<ArenaRanking>(); // asked for again since anybody moved, and as before
                while (_calls < MostCalls)
                {
                    int at;
                    if (Older() is { } older)
                    {
                        // Every page once more, and nobody moved: who is there twice is two people. Nothing less proves it, for at the end of a page people come and go.
                        if (Pages.All(quiet.Contains))
                        {
                            _two.UnionWith(Twice());
                            continue;
                        }
                        at = quiet.Contains(Pages[older]) ? Oldest(p => !quiet.Contains(p)) : older;
                    }
                    else if (_beside.Count > 0) at = _beside.Min();
                    else
                    {
                        if (!twice || _calls >= MostCalls - Kept) break;
                        at = Oldest(_ => true);
                        if (_asked[Pages[at]] > first) break;
                    }
                    if (!await Again(at)) quiet.Clear();
                    else if (at < Pages.Count) quiet.Add(Pages[at]);
                }
                if (Pages.All(quiet.Contains)) _two.UnionWith(Twice());
                // It never came to rest. Whoever stands there twice is shown where the latest answer has them, which is the upper place, and the next page asks again.
                return new RankingList(Pages, new HashSet<(int, string)>(_two.Select(n => _names[n])), Twice().Select(n => _names[n]).ToArray());
            }

            /// <summary>Who stands on more than one page and is not known to be two.</summary>
            private HashSet<int> Twice()
            {
                var twice = new HashSet<int>();
                Meet((who, _, __) => twice.Add(who));
                return twice;
            }

            /// <summary>Whoever stands on two pages, with the one above and the one below, page after page.</summary>
            private void Meet(Action<int, int, int> found)
            {
                var pages = Pages.ConvertAll(Known); // first, for it may give new numbers
                var seen = new int[_names.Count]; // on which page last, from 1
                for (var i = 0; i < pages.Count; i++)
                    foreach (var who in pages[i])
                    {
                        if (seen[who] != 0 && seen[who] != i + 1 && !_two.Contains(who)) found(who, seen[who] - 1, i);
                        seen[who] = i + 1;
                    }
            }

            private int Oldest(Func<ArenaRanking, bool> which) => Enumerable.Range(0, Pages.Count).Where(i => which(Pages[i])).OrderBy(i => _asked[Pages[i]]).First();

            /// <summary>Of two pages with the same person the one that was asked for longer ago. Of several the oldest. Null: nobody stands on two.</summary>
            private int? Older()
            {
                int? older = null;
                Meet((_, other, i) =>
                {
                    var one = _asked[Pages[other]] < _asked[Pages[i]] ? other : i;
                    if (older == null || _asked[Pages[one]] < _asked[Pages[older.Value]]) older = one;
                });
                return older;
            }

            /// <summary>What stands above this page is still right beside it.</summary>
            private bool Fits(int at)
            {
                if (at == 0) return true;
                // Who stands on both sides of the beginning of this page.
                var above = new HashSet<int>(Pages.Take(at).SelectMany(Known));
                if (Pages.Skip(at).SelectMany(Known).Any(who => above.Contains(who) && !_two.Contains(who))) return false;
                if (Pages[at - 1].Places.LastOrDefault() is { } last && Pages[at].Places.FirstOrDefault() is { } first && (last.Rating < first.Rating || last.Place > first.Place)) return false;
                var mine = Pages.Skip(at).SelectMany(p => p.Places).FirstOrDefault(p => p.IsMe);
                return mine == null || Pages[0].Me is { } me && (me.Place, me.Rating) == (mine.Place, mine.Rating);
            }

            private bool SamePeople(ArenaRanking one, ArenaRanking other)
            {
                if (one.Places.Length != other.Places.Length) return false;
                int[] ones = (int[])Known(one).Clone(), others = (int[])Known(other).Clone();
                Array.Sort(ones);
                Array.Sort(others);
                return ones.AsSpan().SequenceEqual(others);
            }
        }

        /// <summary>Whoever is not shown has only a rating. That is enough to see that one at the end of a page stands on the next one too, and two with the same are found to be two.</summary>
        private static (int, string) Who(ArenaRankingPlace p) => p.Tag != 0 ? (p.Tag, p.Name) : (0, "#" + p.Rating);
    }
}
