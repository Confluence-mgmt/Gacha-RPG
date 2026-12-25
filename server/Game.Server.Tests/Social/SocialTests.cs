using Game.Server.Social;
using static Game.Server.Tests.Social.SocialSamples;

namespace Game.Server.Tests.Social;

public sealed class SocialTests
{
    [Fact]
    public void Gates()
    {
        foreach (var rules in new[] { SpecGates, OddGates })
        {
            var gates = new SocialGates(rules);
            var good = new GatePlayer(rules.MinAge, rules.GuildRank, new HashSet<string> { "0-1", rules.FriendsStage });
            Assert.Null(gates.Friends(good));
            Assert.Null(gates.Guild(good));
            Assert.Null(gates.Friends(good, good));
            Assert.Null(gates.Guild(good, good));

            foreach (var young in new[] { good with { Age = rules.MinAge - 1 }, good with { Age = null } })
            {
                Assert.Equal(GateRefusal.TooYoung, gates.Friends(young));
                Assert.Equal(GateRefusal.TooYoung, gates.Guild(young));
                Assert.Equal(GateRefusal.TooYoung, gates.Friends(young, good));
                // The other one does not learn that it is a child.
                Assert.Equal(GateRefusal.OtherCannot, gates.Friends(good, young));
                Assert.Equal(GateRefusal.OtherCannot, gates.Guild(good, young));
            }

            var early = good with { WonStages = new HashSet<string> { "0-1" } };
            Assert.Equal(GateRefusal.StageNotWon, gates.Friends(early));
            Assert.Equal(GateRefusal.OtherCannot, gates.Friends(good, early));
            Assert.Null(gates.Guild(early));
            var low = good with { Rank = rules.GuildRank - 1 };
            Assert.Equal(GateRefusal.RankTooLow, gates.Guild(low));
            Assert.Equal(GateRefusal.OtherCannot, gates.Guild(good, low));
            Assert.Null(gates.Friends(low));
        }
    }

    [Fact]
    public void NonsenseIsRefusedWhenLoading()
    {
        foreach (var bad in new[] { SpecGates with { MinAge = 0 }, SpecGates with { FriendsStage = " " }, SpecGates with { GuildRank = 0 } })
            Assert.Throws<ArgumentException>(() => new SocialGates(bad));
        foreach (var bad in new[] { new FirstBattleRules(new("", 1), 100), new FirstBattleRules(new("crystal", 0), 100), new FirstBattleRules(new("crystal", 1), -1) })
            Assert.Throws<ArgumentException>(() => new FirstBattles(bad));
        foreach (var bad in new[]
        {
            SpecFriends with { MostFriends = 0 }, SpecFriends with { MostSent = 0 }, SpecFriends with { MostWaiting = 0 },
            SpecFriends with { RequestDays = 0 }, SpecFriends with { RequestDays = 3_651 }, SpecFriends with { MostBlocked = 0 },
        })
            Assert.Throws<ArgumentException>(() => new FriendBook(bad));
        foreach (var bad in new[]
        {
            SpecGuild with { MostMembers = 0 }, SpecGuild with { MostOfficers = -1 }, SpecGuild with { MostOfficers = 30 },
            SpecGuild with { LeaderGoneDays = 0 }, SpecGuild with { RequestDays = 0 }, SpecGuild with { LeaveWaitHours = -1 }, SpecGuild with { RemovedDays = -1 },
            SpecGuild with { LeaderGoneDays = 3_651 }, SpecGuild with { LeastDaysToLead = -1 }, SpecGuild with { LeastDaysToLead = 3_651 }, SpecGuild with { RequestDays = 3_651 }, SpecGuild with { LeaveWaitHours = 87_601 }, SpecGuild with { RemovedDays = 3_651 },
            SpecGuild with { MostInvites = 0 }, SpecGuild with { MostInvitesWaiting = 0 }, SpecGuild with { MostRequests = 0 },
            SpecGuild with { MostRequestsSent = 0 }, SpecGuild with { MostRemovedPerDay = 0 }, SpecGuild with { GoalOwnWins = 0 },
            SpecGuild with { GoalSteps = [] }, SpecGuild with { GoalSteps = [new(0, [new("a", 1)])] },
            SpecGuild with { GoalSteps = [new(5, [new("a", 1)]), new(5, [new("a", 1)])] },
            SpecGuild with { GoalSteps = [new(5, [])] }, SpecGuild with { GoalSteps = [new(5, [new("", 1)])] }, SpecGuild with { GoalSteps = [new(5, [new("a", 0)])] },
            SpecGuild with { GoalSteps = [new(5, [new("a", 1), new("a", 1)])] },
        })
            Assert.Throws<ArgumentException>(() => new GuildHall(bad));
        foreach (var bad in new[]
        {
            SpecNames with { MinLetters = -1 }, SpecNames with { MinLetters = 17 }, SpecNames with { MinLetters = 0, MaxLetters = 0 }, SpecNames with { MaxBytes = 15 },
            SpecNames with { Marks = "a" }, SpecNames with { Marks = " " }, SpecNames with { Marks = "\u200B" }, SpecNames with { Marks = "\uFF01" },
            SpecNames with { BadWords = [new("", false)] }, SpecNames with { BadWords = [new("bbb", false)] }, SpecNames with { BadWords = [new("two words", false)] },
            SpecNames with { BadWords = [new("\u0431\u043B", false)] },
            SpecNames with { Marks = "\u2019" }, SpecNames with { AllowedWords = [""] }, SpecNames with { AllowedWords = ["two words"] }, SpecNames with { AllowedWords = ["Blorp"] },
        })
            Assert.Throws<ArgumentException>(() => new NameFilter(bad));
    }

    [Fact]
    public void LaterChangesToTheListsDoNotReachIn()
    {
        var gives = new List<ItemAmount> { new("shell", 9) };
        var steps = new List<GoalStep> { new(1, gives) };
        var hall = new GuildHall(SpecGuild with { GoalSteps = steps });
        steps.Clear();
        gives.Clear();
        Assert.Equal([new("shell", 9)], hall.Win(GuildOf(0, 0), 1, At(1)).Change!.Pays.Single().Gives);
    }
}
