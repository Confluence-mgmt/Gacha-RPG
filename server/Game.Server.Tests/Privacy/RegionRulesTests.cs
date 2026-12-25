using Game.Server.Privacy;
using static Game.Server.Tests.Privacy.PrivacySamples;

namespace Game.Server.Tests.Privacy;

public sealed class RegionRulesTests
{
    [Theory]
    [InlineData(true, "DE")]
    [InlineData(true, "de")]
    [InlineData(true, "DE", "US")]
    [InlineData(false, "BR")]
    [InlineData(false, "be")]
    [InlineData(false, "DE", "BE")]
    [InlineData(false, "BE", "DE")]
    [InlineData(false, "NL")] // not in the config
    [InlineData(false, "DE", null)]
    [InlineData(false, null, "DE")]
    [InlineData(false, "")]
    [InlineData(false, "DEU")]
    [InlineData(false, "D")]
    [InlineData(false, "D ")]
    [InlineData(false, "\u0130E")]
    [InlineData(false)]
    public void EverySignMustAllow(bool allowed, params string?[] signs)
    {
        var state = In(signs);
        Assert.Equal(allowed, Regions.AllowsPaidRandom(state, Now));
        var answer = Table.Ask(Feature.PaidPull, Player(AgeBand.Adult, state), Now);
        Assert.Equal(allowed ? null : AccessRefusal.Region, answer.Refused);
        Assert.True(Table.Ask(Feature.Purchase, Player(AgeBand.Adult, state), Now).Allows(Feature.Purchase)); // only the random ones
    }

    [Fact]
    public void NeverLookedIsUnknown()
    {
        Assert.False(Regions.AllowsPaidRandom(RegionState.None, Now));
        Assert.False(Regions.AllowsPaidRandom(new([], Now, true), Now));
    }

    /// <summary>Where somebody was is not kept longer than the rule needs it.</summary>
    [Fact]
    public void OldPlacesAreForgotten()
    {
        Assert.Equal(["BE", "DE"], Places(Now + Keep - TimeSpan.FromTicks(1)));
        Assert.Equal(["DE"], Places(Now + Keep));

        static IEnumerable<string> Places(DateTimeOffset now) => Regions.See(In("BE"), ["DE"], now).Seen.Select(seen => seen.Country);
    }

    /// <summary>A new config, no new app, and the crystals were bought before.</summary>
    [Fact]
    public void ConfigSwitchesItOff()
    {
        var player = Player(AgeBand.Adult);
        Assert.True(Table.AskPull(player, 5, 0, Now).Allows(Feature.PaidPull));
        var changed = new AccessTable(Rows, new([new("DE", false), new("BR", true)], Keep));
        Assert.Equal(AccessRefusal.Region, changed.AskPull(player, 5, 0, Now).Refused);
        Assert.True(changed.AskPull(player, 5, 5, Now).Allows(Feature.FreePull));
        Assert.True(changed.AskPull(Player(AgeBand.Adult, In("BR")), 5, 0, Now).Allows(Feature.PaidPull));
        Assert.Equal(AccessRefusal.Region, new AccessTable(Rows, new([], Keep)).AskPull(player, 5, 0, Now).Refused);
    }

    [Fact]
    public void AStrictCountryGoesOnCounting()
    {
        var state = Regions.See(In("BE"), ["DE"], Now.AddMinutes(1));
        Assert.False(Regions.AllowsPaidRandom(state, Now.AddMinutes(1)));
        Assert.False(Regions.AllowsPaidRandom(state, Now + Keep - TimeSpan.FromTicks(1)));
        Assert.True(Regions.AllowsPaidRandom(state, Now + Keep));

        // Where the player is now counts, however long the last look is ago.
        Assert.False(Regions.AllowsPaidRandom(In("BE"), Now.AddYears(1)));
        Assert.True(Regions.AllowsPaidRandom(In("DE"), Now.AddYears(1)));

        // An unknown place closes it now, and does not make Belgium forgotten. It is not remembered itself.
        var unknown = Regions.See(In("BE"), [null], Now.AddDays(1));
        Assert.False(Regions.AllowsPaidRandom(Regions.See(unknown, ["DE"], Now.AddDays(2)), Now.AddDays(2)));
        Assert.True(Regions.AllowsPaidRandom(Regions.See(In(null, "DE"), ["DE"], Now), Now));

        // Belgium closes at once for a visitor.
        Assert.False(Regions.AllowsPaidRandom(Regions.See(Germany, ["DE", "BE"], Now), Now));

        // A clock that goes back.
        var back = Regions.See(In("BE"), ["DE"], Now.AddYears(-1));
        Assert.False(Regions.AllowsPaidRandom(back, Now.AddYears(-1)));
        Assert.False(Regions.AllowsPaidRandom(back, Now.AddDays(1)));
        Assert.Equal(Now, back.LookedAt);
    }

    /// <summary>A plain list of all signs ever, against the state that forgets, with random times and two waits.</summary>
    [Theory]
    [InlineData(72)]
    [InlineData(7)]
    public void RandomJourneys(int keepHours)
    {
        string?[] places = ["DE", "de", "US", "BR", "be", "NL", null, "?!"];
        var keep = TimeSpan.FromHours(keepHours);
        var book = new RegionBook(Countries, keep);
        var random = new Random(keepHours);
        var allowed = 0;
        for (var player = 0; player < 1_000; player++)
        {
            var state = RegionState.None;
            var looks = new List<(DateTimeOffset At, string?[] Signs)>();
            var now = Now;
            for (var i = 0; i < 15; i++)
            {
                now = now.AddHours(random.Next(4) == 0 ? random.Next(200) : random.Next(6));
                string?[] signs = [.. Enumerable.Range(0, random.Next(5) == 0 ? 0 : random.Next(1, 3)).Select(_ => places[random.Next(3) == 0 ? random.Next(places.Length) : random.Next(3)])];
                state = book.See(state, signs, now);
                looks.Add((now, signs));
                var asked = now.AddHours(random.Next(100));
                var counted = looks.Where(look => look.At == now || asked - look.At < keep).SelectMany(look => look.Signs);
                var expected = signs.Length > 0 && signs.All(sign => sign is "DE" or "de" or "US") && counted.All(sign => sign is "DE" or "de" or "US" or null or "?!");
                Assert.Equal(expected, book.AllowsPaidRandom(state, asked));
                Assert.Equal(state.Seen.Count, state.Seen.DistinctBy(seen => seen.Country).Count());
                allowed += expected ? 1 : 0;
            }
        }
        Assert.InRange(allowed, 1_000, 14_000);
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        Refused("empty entry", () => _ = new RegionBook([null!], Keep));
        Refused("two letters", () => _ = new RegionBook([new("DEU", true)], Keep));
        Refused("two letters", () => _ = new RegionBook([new("", true)], Keep));
        Refused("two letters", () => _ = new RegionBook([new("\u00C4\u00D6", true)], Keep));
        Refused("two letters", () => _ = new RegionBook([new(null!, true)], Keep));
        Refused("there twice", () => _ = new RegionBook([new("DE", true), new("de", false)], Keep));
        Refused("forgotten at once", () => _ = new RegionBook(Countries, TimeSpan.Zero));
        Assert.Throws<ArgumentNullException>(() => new RegionBook(null!, Keep));
    }

    /// <summary>A pull from Germany every day does not make the server forget that the store is in Brazil.</summary>
    [Fact]
    public void AConnectionNeverReplacesALook()
    {
        var state = PrivacySamples.Regions.See(RegionState.None, ["BR", "DE"], PrivacySamples.Now);
        for (var day = 1; day <= 9; day++) state = PrivacySamples.Regions.SeeConnection(state, "de", PrivacySamples.Now.AddDays(day));
        Assert.False(PrivacySamples.Regions.AllowsPaidRandom(state, PrivacySamples.Now.AddDays(9)));
        Assert.Equal((2, PrivacySamples.Now), (state.Seen.Count, state.LookedAt));
        Assert.Equal(PrivacySamples.Now.AddDays(9), state.Seen.Single(seen => seen.Country == "DE").Last);
        var open = PrivacySamples.Regions.See(RegionState.None, ["DE"], PrivacySamples.Now);
        Assert.False(PrivacySamples.Regions.SeeConnection(open, null, PrivacySamples.Now).Known);
        Assert.False(PrivacySamples.Regions.SeeConnection(RegionState.None, "DE", PrivacySamples.Now).Known);
    }
}
