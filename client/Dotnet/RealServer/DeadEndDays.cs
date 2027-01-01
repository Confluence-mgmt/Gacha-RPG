using Game.Contracts;
using Game.Home;
using Game.Server.Tests;
using Xunit.Abstractions;

namespace Game.Client.RealServer;

/// <summary>
/// T-255, against the real server: whoever tries the game double clicks on Gifts in the middle of the tutorial, closes the app, and opens it again with a newer build. At each step of the server he is led on to
/// Home, by what a finger finds there and without Start over.
/// </summary>
[Collection(RobotDays.Name)]
public sealed class DeadEndDays(PostgresFixture postgres, ITestOutputHelper output)
{
    /// <summary>As in NewPlayerWalk of the tests without a server.</summary>
    private static readonly string[] LeadsOn = ["Yes", "GoOn", "Go", "Open", "Ok", "Send", "Anywhere", "Close"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GiftsInTheMiddle(bool twice)
    {
        await using var world = await World.StartAsync(postgres);
        await OneThread.RunAsync(() =>
        {
            for (var step = SessionStep.OpeningFight; step <= SessionStep.LaterStages; step++)
            {
                if ((int)step % 2 == (twice ? 0 : 1)) continue; // each step once, half of them with two double clicks
                using var box = new PhoneCase();
                using (var phone = new Phone(world, box) { IsQuick = true })
                {
                    phone.Start();
                    Walk(phone, () => phone.Desk.Player.Progress.Session.Step >= step);
                    Assert.Equal(step, phone.Desk.Player.Progress.Session.Step);
                    for (var i = 0; i < (twice ? 2 : 1); i++) phone.Wait(world.GiveGiftsAsync());
                    phone.Desk.Refresh();
                    phone.Pass(3);
                    Assert.True(Next(phone) != null || phone.HasFight || step is SessionStep.OpeningFight or SessionStep.StoryScene, $"Gifts at {step}: {phone.Where}");
                    Assert.Empty(phone.Faults);
                }
                using var later = new Phone(world, box) { IsQuick = true };
                later.Start();
                Walk(later, () => later.Desk.Page is HomePage && later.Desk.Player.Progress.Session.Step == SessionStep.Finished && later.Has("Continue"));
                Assert.Empty(later.Faults);
                output.WriteLine($"{step}: home, with {later.Desk.Player.Box.MailWaiting} letters");
            }
        });
        Assert.Empty(world.Wrong.Said);
    }

    private static string? Next(Phone phone) => phone.Desk.Busy ? null : LeadsOn.FirstOrDefault(phone.Has);

    private static void Walk(Phone phone, Func<bool> done)
    {
        for (int taps = 0, waits = 0; !done();)
        {
            Assert.True(taps < 200 && waits < 60, $"stuck at {phone.Desk.Player.Progress.Session.Step}: {phone.Where}");
            if (phone.HasFight)
            {
                phone.Fight();
                waits = 0;
            }
            else if (Next(phone) is { } id)
            {
                (taps, waits) = (taps + 1, 0);
                phone.Tap(id);
            }
            else
            {
                waits++;
                phone.Pass(.5f);
            }
        }
    }
}
