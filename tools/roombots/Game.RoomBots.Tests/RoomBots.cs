using Xunit.Abstractions;

namespace Game.RoomBots.Tests;

/// <summary>One run for the three tests: 20 rooms with the short fight. The thousand are the same code with other numbers: README.md.</summary>
public sealed class SmallRun : IAsyncLifetime
{
    public Outcome Outcome { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var folder = Directory.CreateTempSubdirectory("T-051-roombots-");
        Outcome = await Crowd.RunAsync(new() { Folder = folder.FullName, HoldMs = 2_000, WarmUp = 0, PaceMs = 50 });
        if (Outcome.Verdict.IsGood) folder.Delete(recursive: true); // else the log of the server says more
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
        Assert.True(phones.Sum(phone => phone.Taps) > 100);
    }

    private void Good(Finding finding)
    {
        output.WriteLine(Table.Of(run.Outcome));
        Assert.True(finding.IsGood, finding.Text);
    }
}
