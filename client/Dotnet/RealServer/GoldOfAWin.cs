using System.Text.RegularExpressions;
using Game.BattleOverlay;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.Results;
using Game.Server.Tests;
using Game.Sim;
using Game.Story;
using Game.UiKit;
using Xunit.Abstractions;

namespace Game.Client.RealServer;

/// <summary>
/// After 1-5 the robot read "Gold earned 2,500" and on the next page Gold "x1,000" (T-274). Both pages have to say what the purse at the server really got, for the first win, which pays once more, and for
/// the second, which does not.
/// </summary>
[Collection(RobotDays.Name)]
public sealed class GoldOfAWinTests(PostgresFixture postgres, ITestOutputHelper output)
{
    private const string Stage = "s1_5";

    [Fact]
    public Task BothPagesSayWhatThePurseGot() => RobotDays.NewAsync(postgres, output, (_, phone, _) =>
    {
        phone.Story(output.WriteLine, () => phone.Desk.Player.Progress.Next.Stage == Stage);
        Assert.Equal(Stage, phone.Desk.Player.Progress.Next.Stage);

        phone.FromHome("Continue");
        phone.ReadScenes();
        phone.Settle();
        phone.UpToTheFight();
        var first = Win();
        var pays = phone.Config.Tables.StageTable.FindById(Stage).Story!.First.Single(r => r.Id == PlayerStore.Gold).Count;
        Assert.Equal(pays, first.Beside);
        Assert.Equal(phone.Words.Text("results.beside"), first.Said);
        foreach (var gets in phone.Config.Tables.StageTable.FindById(Stage).Story!.First) Assert.Contains(Game.Menu.Things.Name(phone.Words, gets.Id!), first.Named);

        phone.GoHome();
        phone.ToStage(Stage);
        var second = Win();
        Assert.Equal(0, second.Beside);

        (long Beside, string Said, string Named) Win()
        {
            phone.Tap(MenuFrame.Main);
            phone.Until(() => phone.HasFight || phone.Desk.PopUp is ScenePopUp, "the fight");
            phone.ReadScenes();
            phone.Until(() => phone.HasFight, "the fight");
            var before = Gold();
            Assert.Equal(BattleOutcome.Victory, phone.Fight());
            Assert.Equal(Stage, phone.Fought);
            phone.Settle();
            phone.Pass(4);
            var got = Gold() - before;
            var earned = Purse.Number(phone.Own.Single(e => e.Id == "Gold").Text!);
            for (var i = 0; i < 8 && phone.Desk.Page is not DropsPage; i++)
            {
                if (phone.Desk.PopUp != null && phone.Has("Ok")) phone.Tap("Ok");
                else phone.Tap(EndPage.Anywhere);
            }
            phone.Pass(10);
            long dropped = 0, beside = 0;
            var named = "";
            foreach (var id in phone.Own.Where(e => Regex.IsMatch(e.Id, "^(Drop|Luck|More)/[0-9]+$") && Parts.Answers(e)).Select(e => e.Id).ToArray())
            {
                phone.Tap(id);
                var box = phone.Own.Single(e => e.Id == "Box");
                var count = Purse.Read(box.Text + " " + box.Text2).GetValueOrDefault(PlayerStore.Gold);
                if (id.StartsWith("More/")) (beside, named) = (beside + count, named + box.Text + ", ");
                else dropped += count;
                phone.Tap("Close");
            }
            var said = phone.Own.SingleOrDefault(e => e.Id == "More")?.Text ?? "";
            output.WriteLine($"{Stage}: the purse got {got}, the first page says {earned}, the second {dropped} dropped and {beside} beside them as '{said}': {named}");
            Assert.Equal(got, earned);
            Assert.Equal(got, dropped + beside);
            phone.ReadResult();
            return (beside, said, named);
        }

        long Gold() => phone.Ask(phone.Net.Service<IWalletService>().GetWallet().ResponseAsync).Items.Where(i => i.Item == PlayerStore.Gold).Sum(i => i.Count);
    });
}
