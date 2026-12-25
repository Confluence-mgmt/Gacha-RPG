using System.Reflection;
using System.Text.Json;
using Game.Server.Privacy;
using static Game.Server.Tests.Privacy.PrivacySamples;

namespace Game.Server.Tests.Privacy;

public sealed class AgeRulesTests
{
    private static readonly AgeBook Book = new(Ages);
    private static readonly AgeBook OddBook = new(OddAges);

    /// <summary>Nothing that leaves the rule holds the year or the month: not the state, an answer, a text or JSON.</summary>
    [Fact]
    public void OnlyTheBand()
    {
        var saved = typeof(AgeState).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => (p.Name, p.PropertyType));
        Assert.Equal([("Answer", typeof(AgeBand?)), ("Correction", typeof(int)), ("Band", typeof(AgeBand))], saved);
        Assert.Empty(typeof(BirthMonth).GetProperties(BindingFlags.Public | BindingFlags.Instance));
        Assert.Empty(typeof(BirthMonth).GetFields(BindingFlags.Public | BindingFlags.Instance));

        foreach (var (year, month) in new[] { (1987, 11), (2087, 11), (1087, 11), (1987, 87), (int.MinValue, 11), (int.MaxValue, 11), (1987, int.MinValue) })
        {
            var birth = new BirthMonth(year, month);
            var answer = Book.Answer(AgeState.None, birth, Now);
            foreach (var text in new[] { $"{birth}", JsonSerializer.Serialize(birth), $"{answer}", JsonSerializer.Serialize(answer), $"{answer.Change}" })
            {
                Assert.DoesNotContain("87", text, StringComparison.Ordinal);
                Assert.DoesNotContain("11", text, StringComparison.Ordinal);
                Assert.DoesNotContain("2147", text, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>The whole month of the birthday still belongs to the younger band, until it is over in the last time zone.</summary>
    [Theory]
    [InlineData(2013, 3, "2026-03-01 00:00", "2026-04-01 11:59:59", "2026-04-01 12:00", AgeBand.Child, AgeBand.YoungTeen)]
    [InlineData(2010, 3, "2026-03-31 23:59", "2026-04-01 11:59:59", "2026-04-01 12:00", AgeBand.YoungTeen, AgeBand.OldTeen)]
    [InlineData(2008, 12, "2026-12-31 23:59", "2027-01-01 11:59:59", "2027-01-01 12:00", AgeBand.OldTeen, AgeBand.Adult)]
    [InlineData(2013, 1, "2026-01-31 00:00", "2026-02-01 11:59:59", "2026-02-01 12:00", AgeBand.Child, AgeBand.YoungTeen)]
    [InlineData(2012, 2, "2025-02-28 23:59", "2025-03-01 11:59:59", "2025-03-01 12:00", AgeBand.Child, AgeBand.YoungTeen)] // 29 February, no leap year
    [InlineData(2012, 2, "2028-02-29 23:59", "2028-03-01 11:59:59", "2028-03-01 12:00", AgeBand.YoungTeen, AgeBand.OldTeen)] // and a leap year
    public void Edges(int year, int month, string during, string last, string first, AgeBand before, AgeBand after)
    {
        var birth = new BirthMonth(year, month);
        Assert.Equal(before, Band(during));
        Assert.Equal(before, Band(last));
        Assert.Equal(after, Band(first));
        Assert.Equal(after, Yes(Book.Answer(AgeState.None, birth, T(first).ToOffset(TimeSpan.FromHours(-11)))).Band); // the same moment on another clock

        AgeBand Band(string time) => Yes(Book.Answer(AgeState.None, birth, T(time))).Band;
    }

    [Fact]
    public void NoAnswerIsTheYoungest()
    {
        Assert.Equal(AgeBand.Child, AgeState.None.Band);
        Assert.Equal(AgeBand.Child, default(AgeBand));
        Assert.Equal(AgeBand.Child, new AgeState((AgeBand)99).Band);
        Assert.Equal(AgeBand.Child, new AgeState((AgeBand)(-1)).Band);
    }

    /// <summary>A second plain way: the last possible birthday, by the calendar, with every limit from the config.</summary>
    [Fact]
    public void EveryMonthOfALife()
    {
        foreach (var (book, limits) in new[] { (Book, Ages), (OddBook, OddAges) })
        {
            var random = new Random(62);
            for (var i = 0; i < 20_000; i++)
            {
                var now = T("2020-01-01").AddMinutes(random.Next(60 * 24 * 365 * 30));
                var firstDay = new DateTime(random.Next(1890, 2055), random.Next(1, 13), 1, 0, 0, 0, DateTimeKind.Utc);
                var answer = book.Answer(AgeState.None, new(firstDay.Year, firstDay.Month), now);
                var latestBirth = firstDay.AddMonths(1);
                if (now.UtcDateTime.AddHours(14) < firstDay) No(PrivacyRefusal.NotBornYet, answer);
                else if (HasBeen(limits.Oldest + 1)) No(PrivacyRefusal.TooLongAgo, answer);
                else Assert.Equal((AgeBand)new[] { limits.YoungTeenFrom, limits.OldTeenFrom, limits.AdultFrom }.Count(HasBeen), Yes(answer).Band);

                bool HasBeen(int age) => now.UtcDateTime.AddHours(-12) >= latestBirth.AddYears(age);
            }
        }
    }

    [Theory]
    [InlineData(2000, 0, PrivacyRefusal.NoSuchMonth)]
    [InlineData(2000, 13, PrivacyRefusal.NoSuchMonth)]
    [InlineData(2000, int.MinValue, PrivacyRefusal.NoSuchMonth)]
    [InlineData(2027, 1, PrivacyRefusal.NotBornYet)]
    [InlineData(int.MaxValue, 12, PrivacyRefusal.NotBornYet)]
    [InlineData(1905, 11, PrivacyRefusal.TooLongAgo)]
    [InlineData(0, 1, PrivacyRefusal.TooLongAgo)]
    [InlineData(int.MinValue, 1, PrivacyRefusal.TooLongAgo)]
    public void MistakesChangeNothing(int year, int month, PrivacyRefusal reason)
    {
        No(reason, Book.Answer(AgeState.None, new(year, month), Now));
        No(reason, Book.Answer(new(AgeBand.OldTeen), new(year, month), Now));
    }

    [Fact]
    public void JustPossible()
    {
        Assert.Equal(AgeBand.Child, Yes(Book.Answer(AgeState.None, new(2026, 12), Now)).Band);
        Assert.Equal(AgeBand.Adult, Yes(Book.Answer(AgeState.None, new(1905, 12), Now)).Band);
        Assert.Equal(AgeBand.Child, Yes(Book.Answer(AgeState.None, new(2027, 1), T("2026-12-31 10:00"))).Band); // it is January there already
        No(PrivacyRefusal.NotBornYet, Book.Answer(AgeState.None, new(2027, 1), T("2026-12-31 09:59")));
    }

    [Fact]
    public void NoWayUp()
    {
        int[] years = [2020, 2012, 2009, 1990]; // one for each band
        foreach (var first in Enum.GetValues<AgeBand>())
        {
            var state = Yes(Book.Answer(AgeState.None, new(years[(int)first], 6), Now));
            Assert.Equal(first, state.Band);
            foreach (var second in Enum.GetValues<AgeBand>())
            {
                var answer = Book.Answer(state, new(years[(int)second], 6), Now);
                if (second > first) No(PrivacyRefusal.OlderThanBefore, answer);
                else Assert.Equal(second, Yes(answer).Band);

                // Another account or another phone, in both directions.
                Assert.Equal(first < second ? first : second, state.Join(new(second)).Band);
            }
            Assert.Equal(state, state.Join(AgeState.None));
            Assert.Equal(state, AgeState.None.Join(state)); // installed again: the phone remembers
        }
        Assert.Null(AgeState.None.Join(AgeState.None).Answer);
        No(PrivacyRefusal.OlderThanBefore, Book.Answer(new((AgeBand)99), new(1990, 6), Now));
        No(PrivacyRefusal.OlderThanBefore, Book.Answer(new(AgeBand.Child), new(2013, 6), Now.AddYears(5))); // years later too: only support knows
    }

    /// <summary>A mistyped answer: support puts it right once, and no phone that remembers it closes the player out again.</summary>
    [Fact]
    public void OnlySupportCorrects()
    {
        var wrong = Yes(Book.Answer(AgeState.None, new(2026, 12), Now));
        var right = AgeBook.CorrectBySupport(wrong, AgeBand.Adult);
        Assert.Equal(new(AgeBand.Adult, 1), right);
        Assert.Equal(right, right.Join(wrong));
        Assert.Equal(right, wrong.Join(right));
        Assert.Equal(right, right.JoinPhone(AgeBand.Child));
        Assert.Equal(right, AgeState.None.Join(right));

        // Downwards too, and the later correction wins.
        var child = AgeBook.CorrectBySupport(right, AgeBand.Child);
        Assert.Equal(new(AgeBand.Child, 2), child);
        Assert.Equal(child, child.Join(right));
        Assert.Equal(child, right.Join(child));
        Assert.Equal(AgeBand.YoungTeen, new AgeState(AgeBand.Adult, 3).Join(new(AgeBand.YoungTeen, 3)).Band);
        Assert.Equal(AgeBand.YoungTeen, new AgeState(AgeBand.YoungTeen, 3).Join(new(AgeBand.Adult, 3)).Band);

        // The player's own answers go on as before: only younger, and the number stays.
        Assert.Equal(new(AgeBand.OldTeen, 1), Yes(Book.Answer(right, new(2009, 6), Now)));
        No(PrivacyRefusal.OlderThanBefore, Book.Answer(child, new(1990, 6), Now));

        Assert.Throws<ArgumentOutOfRangeException>("band", () => AgeBook.CorrectBySupport(wrong, (AgeBand)99));
    }

    /// <summary>What a phone or a store says never counts as a correction, whatever it claims.</summary>
    [Fact]
    public void PhonesOnlyMakeYounger()
    {
        foreach (var mine in Enum.GetValues<AgeBand>())
        {
            foreach (var said in Enum.GetValues<AgeBand>())
            {
                Assert.Equal(new(mine < said ? mine : said), new AgeState(mine).JoinPhone(said));
            }
            Assert.Equal(new(mine), new AgeState(mine).JoinPhone(null));
            Assert.Equal(AgeBand.Child, new AgeState(mine).JoinPhone((AgeBand)99).Band);
        }
        Assert.Equal(new(AgeBand.Child), AgeState.None.JoinPhone(AgeBand.Child));
    }

    /// <summary>Answers, corrections, phones and other accounts in any order, against a plain list of all that was said.</summary>
    [Fact]
    public void RandomLives()
    {
        var random = new Random(46);
        for (var player = 0; player < 5_000; player++)
        {
            var state = AgeState.None;
            var said = new List<(int Correction, AgeBand Band)>();
            for (var i = 0; i < 10; i++)
            {
                var band = (AgeBand)random.Next(4);
                var number = said.Count == 0 ? 0 : said.Max(s => s.Correction);
                switch (random.Next(5))
                {
                    case 0:
                        state = AgeBook.CorrectBySupport(state, band);
                        said.Add((number + 1, band));
                        break;
                    case 1:
                        state = state.JoinPhone(band);
                        said.Add((0, band));
                        break;
                    case 2:
                        var other = random.Next(4);
                        state = random.Next(2) == 0 ? state.Join(new(band, other)) : new AgeState(band, other).Join(state);
                        said.Add((other, band));
                        break;
                    default:
                        state = Book.Answer(state, new(new[] { 2020, 2012, 2009, 1990 }[(int)band], 6), Now).Change ?? state;
                        said.Add((number, band));
                        break;
                }
                var highest = said.Max(s => s.Correction);
                Assert.Equal(new(said.Where(s => s.Correction == highest).Min(s => s.Band), highest), state);
            }
        }
    }

    /// <summary>However often and in whatever order: never above the youngest answer.</summary>
    [Fact]
    public void RandomAnswers()
    {
        var random = new Random(5);
        for (var player = 0; player < 500; player++)
        {
            var state = AgeState.None;
            AgeBand? youngest = null;
            for (var i = 0; i < 12; i++)
            {
                var year = random.Next(1990, 2027);
                state = Book.Answer(state, new(year, 1), Now).Change ?? state;
                var said = (2026 - year) switch { < 13 => AgeBand.Child, < 16 => AgeBand.YoungTeen, < 18 => AgeBand.OldTeen, _ => AgeBand.Adult };
                youngest = youngest < said ? youngest : said;
                Assert.Equal(youngest, state.Answer);
            }
        }
    }

    /// <summary>Spec 18.4 by hand. A new feature must be added here.</summary>
    [Fact]
    public void EveryGate()
    {
        AgeBand[] teens = [AgeBand.YoungTeen, AgeBand.OldTeen, AgeBand.Adult];
        var may = new Dictionary<Feature, AgeBand[]>
        {
            [Feature.Unnamed] = [],
            [Feature.Linking] = teens,
            [Feature.Friends] = teens,
            [Feature.Guild] = teens,
            [Feature.CoopWithStrangers] = teens,
            [Feature.Purchase] = [AgeBand.OldTeen, AgeBand.Adult],
            [Feature.PaidPull] = [AgeBand.OldTeen, AgeBand.Adult],
            [Feature.ChatSigns] = teens,
            [Feature.NameChoice] = teens,
            [Feature.FreePull] = [],
        };
        foreach (var feature in Enum.GetValues<Feature>())
        {
            foreach (var band in Enum.GetValues<AgeBand>())
            {
                var answer = Table.AskWith(feature, Player(band), Player(AgeBand.Adult), Now);
                var allowed = may[feature].Contains(band);
                Assert.Equal(allowed, answer.Allows(feature));
                Assert.Equal(allowed ? null : may[feature].Length == 0 ? AccessRefusal.Closed : AccessRefusal.Age, answer.Refused);
            }
            Assert.False(Table.AskWith(feature, Player(null), Player(AgeBand.Adult), Now).Allows(feature));
            Assert.False(Table.AskWith(feature, Player((AgeBand)99), Player(AgeBand.Adult), Now).Allows(feature));
        }
    }

    /// <summary>Bought crystals stay closed however they came, and free ones stay open to everybody.</summary>
    [Theory]
    [InlineData(5, 5, true)]
    [InlineData(5, 4, false)]
    [InlineData(5, 0, false)]
    [InlineData(1, 0, false)]
    [InlineData(0, 0, true)]
    [InlineData(50, 5000, true)]
    public void NothingBoughtInAPull(long price, long free, bool isFree)
    {
        foreach (var band in Enum.GetValues<AgeBand>())
        {
            var answer = Table.AskPull(Player(band), price, free, Now);
            Assert.Equal(isFree, answer.Allows(Feature.FreePull));
            Assert.Equal(!isFree && band >= AgeBand.OldTeen, answer.Allows(Feature.PaidPull));
            Assert.Equal(isFree || band >= AgeBand.OldTeen ? null : AccessRefusal.Age, answer.Refused);
            Assert.False(answer.Allows(Feature.Purchase));
        }
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        Refused("lower than spec", () => _ = new AgeBook(Ages with { YoungTeenFrom = 12 }));
        Refused("lower than spec", () => _ = new AgeBook(Ages with { OldTeenFrom = 15 }));
        Refused("lower than spec", () => _ = new AgeBook(Ages with { AdultFrom = 17 }));
        Refused("do not rise", () => _ = new AgeBook(Ages with { YoungTeenFrom = 16 }));
        Refused("do not rise", () => _ = new AgeBook(Ages with { OldTeenFrom = 18 }));
        Refused("nobody can be an adult", () => _ = new AgeBook(Ages with { Oldest = 18 }));
        Assert.Throws<ArgumentNullException>(() => new AgeBook(null!));
    }
}
