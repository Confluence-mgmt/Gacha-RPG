using Game.Server.Privacy;
using static Game.Server.Tests.Privacy.PrivacySamples;

namespace Game.Server.Tests.Privacy;

/// <summary>The wait before a deletion. That every table is emptied is for DeleteTests, with the storage.</summary>
public sealed class DeletionRulesTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromDays(14);
    private static readonly TimeSpan Extra = TimeSpan.FromDays(3);
    private static readonly DeletionBook Book = new(Wait, Extra);
    private static readonly Losses Some = new(120, 35, 12, 1, true);
    private static readonly DeletionState Running = Yes(Book.Ask(DeletionState.None, DeletionWay.AfterWait, Some, Book.Warn(Some, DeletionWay.AfterWait), Now));
    private static readonly DeletionState Done = Yes(Book.Finish(Running, 0, Now + Wait));

    [Fact]
    public void WarnsFirst()
    {
        Assert.Equal(new(DeletionWay.AfterWait, Some, Wait), Book.Warn(Some, DeletionWay.AfterWait));
        No(PrivacyRefusal.NotWarned, Book.Ask(DeletionState.None, DeletionWay.AfterWait, Some, null, Now));
        Losses[] seen =
        [
            Some with { PaidCrystals = 119 }, Some with { FreeCrystals = 36 }, Some with { CardDays = 11 },
            Some with { OpenPayments = 0 }, Some with { LeadsGuild = false },
        ];
        Assert.All(seen, old => No(PrivacyRefusal.WarningChanged, Book.Ask(DeletionState.None, DeletionWay.AfterWait, Some, Book.Warn(old, DeletionWay.AfterWait), Now)));
        No(PrivacyRefusal.WarningChanged, Book.Ask(DeletionState.None, DeletionWay.AfterWait, Some, new(DeletionWay.AfterWait, Some, Wait + Extra), Now));
        Assert.Equal(new(Now + Wait, Now + Wait + Extra, false, false), Running);
    }

    [Fact]
    public void WaitsAndCanBeTakenBack()
    {
        No(PrivacyRefusal.AlreadyAsked, Book.Ask(Running, DeletionWay.AfterWait, Some, Book.Warn(Some, DeletionWay.AfterWait), Now.AddDays(1)));
        No(PrivacyRefusal.TooEarly, Book.Finish(Running, 0, Now + Wait - TimeSpan.FromTicks(1)));
        No(PrivacyRefusal.TooEarly, Book.Finish(Running, 0, Now.AddYears(-1)));
        Assert.True(Running.IsRunning);
        Assert.Equal(DeletionState.None, Yes(Book.TakeBack(Running)));
        No(PrivacyRefusal.NotAsked, Book.TakeBack(DeletionState.None));
        No(PrivacyRefusal.NotAsked, Book.Finish(DeletionState.None, 0, Now.AddYears(1)));

        // Asked again later: the whole wait once more.
        Assert.Equal(Now.AddDays(13) + Wait, Yes(Book.Ask(Yes(Book.TakeBack(Running)), DeletionWay.AfterWait, Some, Book.Warn(Some, DeletionWay.AfterWait), Now.AddDays(13))).EndsAt);

        // A shorter wait in a new config does not touch a promise.
        No(PrivacyRefusal.TooEarly, new DeletionBook(TimeSpan.FromHours(1), TimeSpan.Zero).Finish(Running, 0, Now.AddDays(13)));
        No(PrivacyRefusal.PaymentOpen, new DeletionBook(TimeSpan.FromHours(1), TimeSpan.Zero).Finish(Running, 1, Now + Wait));
    }

    [Fact]
    public void AnOpenPaymentHoldsItForAWhile()
    {
        No(PrivacyRefusal.PaymentOpen, Book.Finish(Running, 1, Now + Wait));
        No(PrivacyRefusal.PaymentOpen, Book.Finish(Running, 2, Now + Wait + Extra - TimeSpan.FromTicks(1)));
        Assert.True(Yes(Book.Finish(Running, 1, Now + Wait + Extra)).IsDone);
        Assert.True(Yes(Book.Finish(Running, 0, Now + Wait)).IsDone);
    }

    [Fact]
    public void GoneIsGone()
    {
        Assert.False(Done.IsRunning);
        No(PrivacyRefusal.AlreadyDeleted, Book.Ask(Done, DeletionWay.AfterWait, Some, Book.Warn(Some, DeletionWay.AfterWait), Now.AddYears(1)));
        No(PrivacyRefusal.AlreadyDeleted, Book.TakeBack(Done));
        No(PrivacyRefusal.AlreadyDeleted, Book.Finish(Done, 0, Now.AddYears(1)));
    }

    /// <summary>Its own question, its own warning, no way back, and only an open payment holds it up.</summary>
    [Fact]
    public void AtOnce()
    {
        var warning = Book.Warn(Some, DeletionWay.Now);
        Assert.Equal(new(DeletionWay.Now, Some, TimeSpan.Zero), warning);
        var now = Yes(Book.Ask(DeletionState.None, DeletionWay.Now, Some, warning, Now));
        Assert.Equal(new(Now, Now + Extra, true, false), now);
        Assert.True(now.IsRunning);
        No(PrivacyRefusal.NoWayBack, Book.TakeBack(now));
        No(PrivacyRefusal.PaymentOpen, Book.Finish(now, 1, Now));
        No(PrivacyRefusal.PaymentOpen, Book.Finish(now, 1, Now + Extra - TimeSpan.FromTicks(1)));
        Assert.True(Yes(Book.Finish(now, 1, Now + Extra)).IsDone);
        var done = Yes(Book.Finish(now, 0, Now));
        No(PrivacyRefusal.AlreadyDeleted, Book.TakeBack(done));
        No(PrivacyRefusal.AlreadyDeleted, Book.Ask(done, DeletionWay.Now, Some, warning, Now));

        // The first button twice, or one button with the warning of the other.
        No(PrivacyRefusal.AlreadyAsked, Book.Ask(Running, DeletionWay.AfterWait, Some, Book.Warn(Some, DeletionWay.AfterWait), Now));
        No(PrivacyRefusal.WarningChanged, Book.Ask(Running, DeletionWay.Now, Some, Book.Warn(Some, DeletionWay.AfterWait), Now));
        No(PrivacyRefusal.WarningChanged, Book.Ask(DeletionState.None, DeletionWay.AfterWait, Some, warning, Now));
        No(PrivacyRefusal.NotWarned, Book.Ask(DeletionState.None, DeletionWay.Now, Some, null, Now));
        No(PrivacyRefusal.NoSuchWay, Book.Ask(DeletionState.None, default, Some, warning, Now));
        No(PrivacyRefusal.NoSuchWay, Book.Ask(Running, (DeletionWay)9, Some, warning, Now));
        Assert.Throws<ArgumentOutOfRangeException>("way", () => Book.Warn(Some, default));

        // While the wait runs it can still become at once, and never later than was promised.
        Assert.Equal(new(Now.AddDays(1), Now.AddDays(1) + Extra, true, false), Yes(Book.Ask(Running, DeletionWay.Now, Some, warning, Now.AddDays(1))));
        Assert.Equal(Running with { IsFinal = true }, Yes(Book.Ask(Running, DeletionWay.Now, Some, warning, Now + Wait + Extra)));
        No(PrivacyRefusal.AlreadyAsked, Book.Ask(now, DeletionWay.Now, Some, warning, Now.AddDays(1)));
        No(PrivacyRefusal.AlreadyAsked, Book.Ask(now, DeletionWay.AfterWait, Some, Book.Warn(Some, DeletionWay.AfterWait), Now.AddDays(1)));
    }

    /// <summary>Against a plain list of what was asked, with random numbers.</summary>
    [Fact]
    public void RandomHistories()
    {
        var random = new Random(14);
        var gone = 0;
        for (var player = 0; player < 2_000; player++)
        {
            int wait = random.Next(1, 300), extra = random.Next(100);
            var book = new DeletionBook(TimeSpan.FromHours(wait), TimeSpan.FromHours(extra));
            var state = DeletionState.None;
            int hour = 0, ends = -1, latest = -1;
            bool done = false, final = false;
            for (var i = 0; i < 20; i++)
            {
                hour += random.Next(60);
                var now = Now.AddHours(hour);
                switch (random.Next(5))
                {
                    case 0:
                        var way = random.Next(3) == 0 ? DeletionWay.Now : DeletionWay.AfterWait;
                        var ask = book.Ask(state, way, Some, book.Warn(Some, way), now);
                        Assert.Equal(done ? PrivacyRefusal.AlreadyDeleted : final || (ends >= 0 && way == DeletionWay.AfterWait) ? PrivacyRefusal.AlreadyAsked : null, ask.Refused);
                        if (ask.Refused != null) break;
                        state = Yes(ask);
                        final = way == DeletionWay.Now;
                        var until = final ? hour : hour + wait;
                        (ends, latest) = ends < 0 ? (until, until + extra) : (Math.Min(ends, until), Math.Min(latest, until + extra));
                        break;
                    case 1:
                        var back = book.TakeBack(state);
                        Assert.Equal(done ? PrivacyRefusal.AlreadyDeleted : ends < 0 ? PrivacyRefusal.NotAsked : final ? PrivacyRefusal.NoWayBack : null, back.Refused);
                        if (back.Refused == null) (state, ends, latest) = (Yes(back), -1, -1);
                        break;
                    default:
                        var open = random.Next(2);
                        var finish = book.Finish(state, open, now);
                        Assert.Equal(
                            done ? PrivacyRefusal.AlreadyDeleted
                            : ends < 0 ? PrivacyRefusal.NotAsked
                            : hour < ends ? PrivacyRefusal.TooEarly
                            : open > 0 && hour < latest ? PrivacyRefusal.PaymentOpen
                            : null,
                            finish.Refused);
                        if (finish.Refused == null) (state, done, gone) = (Yes(finish), true, gone + 1);
                        break;
                }
                Assert.Equal((ends >= 0 && !done, done), (state.IsRunning, state.IsDone));
            }
        }
        Assert.InRange(gone, 300, 1_900);
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        Refused("no time to take it back", () => _ = new DeletionBook(TimeSpan.Zero, Extra));
        Refused("below zero", () => _ = new DeletionBook(Wait, TimeSpan.FromTicks(-1)));
        Refused("longer than a month", () => _ = new DeletionBook(TimeSpan.FromDays(20), TimeSpan.FromDays(8.1)));
        Refused("longer than a month", () => _ = new DeletionBook(TimeSpan.FromDays(29), TimeSpan.Zero));
        Refused("longer than a month", () => _ = new DeletionBook(TimeSpan.MaxValue, TimeSpan.MaxValue));
        _ = new DeletionBook(TimeSpan.FromDays(20), TimeSpan.FromDays(8));

        Losses[] broken = [Some with { PaidCrystals = -1 }, Some with { FreeCrystals = -1 }, Some with { CardDays = -1 }, Some with { OpenPayments = -1 }];
        Assert.All(broken, losses => Refused("below zero", () => Book.Warn(losses, DeletionWay.AfterWait)));
        Assert.Throws<ArgumentOutOfRangeException>("openPayments", () => Book.Finish(Running, -1, Now));

        DeletionState[] states = [new(Now, null, false, false), new(null, Now, false, false), new(Now, Now.AddTicks(-1), false, false), new(null, null, false, true), new(null, null, true, false)];
        foreach (var state in states)
        {
            Refused("no such deletion", () => Book.Ask(state, DeletionWay.AfterWait, Some, Book.Warn(Some, DeletionWay.AfterWait), Now));
            Refused("no such deletion", () => Book.TakeBack(state));
            Refused("no such deletion", () => Book.Finish(state, 0, Now));
        }
    }
}
