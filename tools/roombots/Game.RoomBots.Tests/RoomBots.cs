using Game.Sim;
using Xunit.Abstractions;

namespace Game.RoomBots.Tests;

/// <summary>One run for all the tests: 20 rooms with the short fight. The thousand are the same code with other numbers: README.md.</summary>
public sealed class SmallRun : IAsyncLifetime
{
    public Outcome Outcome { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var folder = Directory.CreateTempSubdirectory("T-051-roombots-");
        Outcome = await Crowd.RunAsync(Order.Check with { Folder = folder.FullName });
        if (Outcome.Verdict.IsGood) folder.Delete(recursive: true); // else the log of the server says more, and what was played in the rooms with a fault
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

public sealed class RoomBots(SmallRun run, ITestOutputHelper output) : IClassFixture<SmallRun>
{
    [Fact]
    public void ThousandRooms() => Good(run.Outcome.Verdict.Finish);

    [Fact]
    public void NothingLeftOver() => Good(run.Outcome.Verdict.Leftover);

    [Fact]
    public void OneTruth() => Good(run.Outcome.Verdict.Truth);

    /// <summary>Section 13.4: each tap counts once, and auto takes over when it should.</summary>
    [Fact]
    public void EveryTapOnceAndAutoInTime() => Good(run.Outcome.Verdict.Deeds);

    [Fact]
    public void TheLinesHold() => Good(run.Outcome.Verdict.Lines);

    [Fact]
    public void EverybodyIsPaidOnce() => Good(run.Outcome.Verdict.Pay);

    /// <summary>What the judge has never seen it has not judged. The plan of these 20 rooms has several of each.</summary>
    [Fact]
    public void ThereWasSomethingToJudge()
    {
        var seen = run.Outcome.Verdict.Seen;
        Assert.Contains(run.Outcome.Rooms, room => room.Saved?.Result == "won" && room.Phones.Any(phone => phone.End?.Outcome == BattleOutcome.Victory));
        Assert.Contains(run.Outcome.Rooms, room => room.Saved?.Result == "lost" && room.Phones.Any(phone => phone.End?.Outcome == BattleOutcome.Defeat));
        Assert.True(seen.Sum(one => one.InTheClear) > 50);
        Assert.True(seen.Sum(one => one.Repeated) > 0);
        Assert.True(seen.Sum(one => one.TakenOver) > 0);
        Assert.True(seen.Sum(one => one.Restored) > 0);
        Assert.True(seen.Sum(one => one.TakenOverFromLeaver) > 0);
    }

    /// <summary>A crowd in which nothing goes wrong would prove little.</summary>
    [Fact]
    public void ThereWasTrouble()
    {
        var phones = run.Outcome.Rooms.SelectMany(room => room.Phones).ToArray();
        Assert.Contains(phones, phone => phone.State == PhoneEnd.Left);
        Assert.Contains(phones, phone => phone.State == PhoneEnd.Away);
        Assert.Contains(phones, phone => phone.State == PhoneEnd.There && phone.CameBack > 0);
        Assert.Contains(phones, phone => phone.Plan.IsIdle && phone.State == PhoneEnd.There);
        Assert.Contains(run.Outcome.Rooms, room => room.Phones[0] is { State: PhoneEnd.Left or PhoneEnd.Away });
        Assert.True(phones.Sum(phone => phone.Taps.Count) > 100);
    }

    private void Good(Finding finding)
    {
        output.WriteLine(Table.Of(run.Outcome));
        Assert.True(finding.IsGood, finding.Text);
    }
}
