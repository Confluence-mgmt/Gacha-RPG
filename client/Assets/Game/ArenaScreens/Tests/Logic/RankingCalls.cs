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
            var all = (request.LastSeason ? Last : Now).OrderByDescending(p => p.Rating).ToList();
            var moves = Moves && !request.LastSeason;
            answer.MovesSinceMs = moves ? _player.Server.TimeMs - 86_400_000 : 0;
            answer.Masters = all.Count;
            answer.Places = all.Skip(PageSize * request.Page).Take(PageSize).Select(Show).ToArray();
            answer.More = all.Count > PageSize * (request.Page + 1) && request.Page + 1 < GetArenaRankingRequest.MostPages;
            var me = request.Page == 0 ? all.FindIndex(p => p.IsMe) : -1;
            if (me >= 0) answer.Near = all.Skip(me - Neighbours).Take(Math.Min(me, Neighbours) + 1 + Neighbours).Select(Show).ToArray();
            answer.Me = answer.Near.FirstOrDefault(p => p.IsMe);
            return answer;

            ArenaRankingPlace Show(Person p) => new ArenaRankingPlace
            {
                Place = 1 + all.Count(o => o.Rating > p.Rating),
                Rating = p.Rating,
                IsMe = p.IsMe,
                Tag = p.IsHidden ? 0 : p.Tag,
                Name = p.IsHidden ? "" : p.Name,
                Portrait = p.IsHidden ? "" : p.Portrait,
                PlaceBefore = !moves || p.Before == 0 ? 0 : 1 + all.Count(o => o.Before > p.Before),
            };
        }
    }
}
