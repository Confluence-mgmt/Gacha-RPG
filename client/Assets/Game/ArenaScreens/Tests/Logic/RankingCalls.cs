using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Net.Tests;

namespace Game.ArenaScreens.Tests
{
    /// <summary>
    /// The ranking as the real server counts it (ArenaRankings.cs): pages of 50 by the order of now, equal ratings share the better place, five neighbours on each
    /// side with the first page. People are made up. A test moves them between two answers.
    /// </summary>
    public sealed class RankingCalls
    {
        public const int PageSize = 50, Neighbours = 5;

        /// <summary>Somebody of the ranking, whom the test knows also where the phone does not.</summary>
        public sealed class Person
        {
            public int Rating, Before, Tag;
            public string Name = "", Portrait = "";
            public bool IsMe, IsHidden;
        }

        private readonly FakePlayer _player;

        public RankingCalls(FakePlayer player)
        {
            _player = player;
            Fill(120, 42);
            Last = Make(60, 17, 2400);
            player.Server.Read<GetArenaRankingRequest, ArenaRanking>("IArenaRankingService/GetArenaRanking", Answer);
        }

        /// <summary>Of the season that runs, the best first after every answer. The own one is among them, or not.</summary>
        public List<Person> Now { get; private set; } = new List<Person>();
        public List<Person> Last { get; private set; }
        public int Season { get; set; } = 24_323;
        public bool NotReady { get; set; }
        public bool Moves { get; set; } = true;
        public long? EndsAtMs { get; set; }
        public string? Refuses { get; set; }

        /// <summary>Before the answer to this one is made.</summary>
        public Action<GetArenaRankingRequest>? Before { get; set; }

        public List<GetArenaRankingRequest> Asked { get; } = new List<GetArenaRankingRequest>();

        public void Fill(int count, int me) => Now = Make(count, me, 2610);

        public static List<Person> Make(int count, int me, int best)
        {
            var names = new[] { "Luna", "Kestrel", "Ondine", "Bramble", "", "Vesper", "Tamsin", "Orrin", "Juniper", "Sable", "Fen", "Marlow", "Isolde",
                "Corin", "Maelis", "Tavish", "Ysolde", "Brannoc", "Perrin", "Elowen", "Garrick", "Sorrel", "Dunstan", "Wrenna", "Lorcan", "Thessaly", "Rowan", "Odile", "Hawke", "Mirabel", "Cedric", "Anwen", "Torvald",
                "Linnea", "Faelan", "Briar", "Osric", "Junia", "Alaric", "Neve", "Halden", "Saskia", "Emrys", "Delphine", "Roderic", "Iva", "Lysander" };
            return Enumerable.Range(1, count).Select(at => new Person
            {
                Rating = best - 7 * at,
                Before = at % 5 == 0 ? 0 : best - 7 * at + (at % 3 - 1) * 30,
                Tag = at == me ? 999_999 : 100_000 + 37 * at,
                Name = names[(at - 1) % names.Length],
                Portrait = "u0" + (1 + (at - 1) % 4),
                IsMe = at == me,
                IsHidden = at % 9 == 0 && at != me,
            }).ToList();
        }

        /// <summary>The month is over: the one that ran is the last one now.</summary>
        public void Turn(int masters = 0)
        {
            Season++;
            Last = Now;
            Now = Make(masters, 0, 2300);
        }

        public ArenaRanking Answer(GetArenaRankingRequest request)
        {
            Asked.Add(request);
            Before?.Invoke(request);
            if (Refuses != null) throw FakeServer.Refused(Refuses);
            var season = Season - (request.LastSeason ? 1 : 0);
            if (request.Season != 0 && request.Season != season) throw FakeServer.Refused(ArenaErrorCodes.RankingOver);
            var day = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(season - 24_323);
            var answer = new ArenaRanking
            {
                Season = season,
                Year = day.Year,
                Month = day.Month,
                EndsAtMs = request.LastSeason ? _player.Server.TimeMs - 86_400_000 : EndsAtMs ?? _player.Server.TimeMs + 12 * 86_400_000L,
                WinsNeeded = 5,
            };
            if (request.LastSeason && NotReady)
            {
                answer.NotReady = true;
                return answer;
            }
            var all = InOrder(request.LastSeason ? Last : Now);
            var moves = Moves && !request.LastSeason;
            answer.MovesSinceMs = moves ? _player.Server.TimeMs - 86_400_000 : 0;
            answer.Masters = all.Length;
            // The places before, the best first: only when somebody asks for them.
            int[]? before = null;
            answer.Places = all.Skip(PageSize * request.Page).Take(PageSize).Select((p, i) => Show(p, PageSize * request.Page + i)).ToArray();
            answer.More = all.Length > PageSize * (request.Page + 1) && request.Page + 1 < GetArenaRankingRequest.MostPages;
            var me = request.Page == 0 ? Array.FindIndex(all, p => p.IsMe) : -1;
            if (me >= 0) answer.Near = all.Skip(me - Neighbours).Take(Math.Min(me, Neighbours) + 1 + Neighbours).Select((p, i) => Show(p, Math.Max(0, me - Neighbours) + i)).ToArray();
            answer.Me = answer.Near.FirstOrDefault(p => p.IsMe);
            return answer;

            // How many have more: they all stand above him, so it is enough to go up past those who have as many.
            int Above(int at)
            {
                while (at > 0 && all[at - 1].Rating == all[at].Rating) at--;
                return at;
            }

            int AboveBefore(Person p)
            {
                before ??= all.Select(o => -o.Before).OrderBy(b => b).ToArray();
                int low = 0, high = before.Length;
                while (low < high)
                {
                    var middle = (low + high) / 2;
                    if (before[middle] < -p.Before) low = middle + 1;
                    else high = middle;
                }
                return low;
            }

            ArenaRankingPlace Show(Person p, int at) => new ArenaRankingPlace
            {
                Place = 1 + Above(at),
                Rating = p.Rating,
                IsMe = p.IsMe,
                Tag = p.IsHidden ? 0 : p.Tag,
                Name = p.IsHidden ? "" : p.Name,
                Portrait = p.IsHidden ? "" : p.Portrait,
                PlaceBefore = !moves || p.Before == 0 ? 0 : 1 + AboveBefore(p),
            };
        }

        private (List<Person>? Of, int[] Order) _sorted = (null, Array.Empty<int>());

        /// <summary>The best first, and those with the same rating as they stand in the list. Most answers come while nobody has moved: then the order of before is still right, which is seen in one walk through it.</summary>
        private Person[] InOrder(List<Person> people)
        {
            var order = _sorted.Order;
            var isRight = _sorted.Of == people && order.Length == people.Count;
            for (var i = 1; isRight && i < order.Length; i++)
                isRight = people[order[i - 1]].Rating > people[order[i]].Rating || people[order[i - 1]].Rating == people[order[i]].Rating && order[i - 1] < order[i];
            if (!isRight) _sorted = (people, order = Enumerable.Range(0, people.Count).OrderByDescending(i => people[i].Rating).ToArray());
            return Array.ConvertAll(order, i => people[i]);
        }
    }
}
