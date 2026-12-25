using Game.Server.Arena;
using static Game.Server.Tests.Arena.ArenaSamples;

namespace Game.Server.Tests.Arena;

/// <summary>Many players who do anything in any order, beside a second model that is as plain as can be.</summary>
public sealed class ArenaHistoryTests
{
    /// <summary>Counts each millisecond by itself, knows a Fighter only by the sum of all badges, and adds up what it was given.</summary>
    private sealed class Plain
    {
        public int Tries = 3, Waited, Wins, Sum = -1, BestSum = -1, Rating = -1, Fights, Won;
        public DateTimeOffset? Deadline;
        public Guid Against;
        public (int Mine, int Theirs) Then;

        public void Wait(int ms)
        {
            for (var i = 0; i < ms; i++)
            {
                if (Tries >= 3) Waited = 0;
                else if (++Waited == 700) (Tries, Waited) = (Tries + 1, 0);
            }
        }
    }

    private static readonly int[] Edges = [0, 2, 3, 6]; // of the ranks with 2, 1 and 3 badges

    [Fact]
    public void RandomHistories()
    {
        var seen = new HashSet<string>();
        for (var seed = 0; seed < 120; seed++)
        {
            var random = new Random(seed);
            var now = Noon;
            const int Count = 4;
            var real = Enumerable.Range(1, Count).Select(i => Player(OddBook, ArenaClass.Beginner, Id(i))).ToArray();
            var plain = Enumerable.Range(1, Count).Select(_ => new Plain()).ToArray();
            var masters = 0;
            for (var step = 0; step < 400; step++)
            {
                var wait = random.Next(12) == 0 ? random.Next(3_000) : random.Next(12);
                now = now.AddMilliseconds(wait);
                foreach (var one in plain) one.Wait(wait);
                var i = random.Next(Count);
                var (me, twin) = (real[i], plain[i]);
                if (random.Next(2) == 0)
                {
                    var j = random.Next(Count + 1);
                    if (j == i) continue;
                    var rival = j == Count ? null : real[j];
                    var both = j < Count && twin.Rating >= 0 && plain[j].Rating >= 0;
                    var expected = twin.Deadline != null ? ArenaRefusal.FightOpen
                        : twin.Rating >= 0 && j < Count && plain[j].Rating < 0 ? ArenaRefusal.RivalNotReady
                        : twin.Tries == 0 ? ArenaRefusal.NoTries : (ArenaRefusal?)null;
                    var start = TryStart(OddBook, me, rival, now);
                    Assert.Equal(expected, start.Refused);
                    seen.Add($"start {expected}");
                    if (start.Change == null) continue;
                    real[i] = start.Change.After;
                    twin.Tries--;
                    (twin.Deadline, twin.Against, twin.Then) = (now.AddMilliseconds(90), rival?.Player ?? Guid.Empty, both ? (twin.Rating, plain[j].Rating) : (-1, -1));
                    continue;
                }
                var other = Array.FindIndex(real, one => one.Player == twin.Against);
                var won = random.Next(100) < 60 + (seed % 40);
                var end = OddBook.Finish(me, Id(77), won, other < 0 ? null : real[other], now);
                Assert.Equal(twin.Deadline == null ? ArenaRefusal.NoFight : null, end.Refused);
                if (end.Change == null) continue;
                won &= now < twin.Deadline;
                seen.Add($"end {end.Change.Outcome} {me.Class}");
                Assert.Equal(won, end.Change.Outcome == FightOutcome.Won);
                real[i] = end.Change.After;
                if (end.Change.Rival is { } changed) real[other] = changed;
                var gets = new SortedDictionary<string, long>(StringComparer.Ordinal);
                if (won) Expect(gets, other < 0 ? "dust 4" : twin.Rating >= 0 ? "shell 9 tooth 1" : twin.Sum >= 0 ? "shell 7" : "");
                twin.Deadline = null;
                twin.Fights++;
                if (won) twin.Won++;
                if (twin.Rating >= 0)
                {
                    if (twin.Then.Mine >= 0)
                    {
                        var loser = won ? plain[other] : twin;
                        var winner = won ? twin : plain[other];
                        var ahead = won ? twin.Then.Mine - twin.Then.Theirs : twin.Then.Theirs - twin.Then.Mine;
                        // 11 x 50%, 30%, 70%, 0% and 100%, rounded.
                        var move = ahead >= 15 ? 0 : ahead >= 5 ? 3 : ahead > -5 ? 6 : ahead > -15 ? 8 : 11;
                        while (move-- > 0 && loser.Rating > 70) (loser.Rating, winner.Rating) = (loser.Rating - 1, winner.Rating + 1);
                    }
                }
                else if (twin.Sum >= 0)
                {
                    twin.Sum = Math.Max(0, twin.Sum + (won ? 1 : -1));
                    if (twin.Sum > twin.BestSum)
                    {
                        twin.BestSum = twin.Sum;
                        Expect(gets, twin.Sum == 2 ? "key_mid 1" : twin.Sum == 3 ? "key_top 1" : twin.Sum == 6 ? "tooth 6 shell 2" : "");
                    }
                    if (twin.Sum == 6) (twin.Rating, masters) = (90, masters + 1);
                }
                else if (won && ++twin.Wins == 2)
                {
                    (twin.Sum, twin.BestSum) = (0, 0);
                    Expect(gets, "key_low 1");
                }
                Assert.Equal(gets, new SortedDictionary<string, long>(end.Change.Gives.ToDictionary(line => line.Item, line => line.Count), StringComparer.Ordinal));
                for (var k = 0; k < Count; k++) Same(plain[k], real[k], now);
                Assert.Equal(90 * masters, real.Where(one => one.Class == ArenaClass.Master).Sum(one => one.Rating));
            }
        }
        // The histories really went everywhere.
        Assert.True(seen.Count == 4 + 9, string.Join(", ", seen));
    }

    /// <summary>Ten years of Masters with new ones all the time, some feeding others: the average stays where it began.</summary>
    [Fact]
    public void RatingsDoNotGrowOverTheYears()
    {
        var random = new Random(11);
        var all = new List<ArenaState>();
        for (var month = 0; month < 120; month++)
        {
            var now = Noon.AddMonths(month);
            for (var i = 0; i < 4; i++) all.Add(Player(SpecBook, ArenaClass.Master, Id(all.Count + 1), 1_500, now));
            for (var i = 0; i < 1_500; i++)
            {
                var (a, b) = (random.Next(all.Count), random.Next(all.Count));
                if (a == b) continue;
                // A quarter loses on purpose.
                var end = Fight(SpecBook, all[a] with { Tries = new(1, now, 1, 1) }, all[b], a % 4 != 0 && (b % 4 == 0 || random.Next(2) == 0), now);
                (all[a], all[b]) = (end.After with { Met = [] }, end.Rival ?? all[b]);
            }
            Assert.InRange(all.Average(one => one.Rating!.Value), 1_498, 1_502);
            Assert.InRange(all.Max(one => one.Rating!.Value), 1_500, 3_500);
            for (var i = 0; i < all.Count; i++) all[i] = SpecBook.EndSeason(all[i] with { SeasonFights = 1, SeasonWins = 0 }, null, now.AddMonths(1)).Change!.After;
        }
    }

    private static void Expect(SortedDictionary<string, long> gets, string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i += 2) gets[words[i]] = gets.GetValueOrDefault(words[i]) + long.Parse(words[i + 1], System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void Same(Plain plain, ArenaState real, DateTimeOffset now)
    {
        Assert.Equal((plain.Tries, plain.Fights, plain.Won), (OddBook.Tries(real, now).Left, real.SeasonFights, real.SeasonWins));
        Assert.Equal(plain.Tries == 3 ? null : now.AddMilliseconds(700 - plain.Waited), OddBook.Tries(real, now).NextAt);
        Assert.Equal(plain.Deadline, real.Fight?.Deadline);
        Assert.Equal(plain.Rating >= 0 ? ArenaClass.Master : plain.Sum >= 0 ? ArenaClass.Fighter : ArenaClass.Beginner, real.Class);
        if (plain.Rating >= 0) Assert.Equal(plain.Rating, real.Rating);
        else if (plain.Sum >= 0) Assert.Equal(plain.Sum, Edges[real.Rank] + real.Badges);
        else Assert.Equal(plain.Wins, real.Wins);
    }
}
