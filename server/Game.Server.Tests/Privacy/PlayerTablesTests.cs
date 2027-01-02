using Game.Contracts;
using Game.Server.Privacy;
using MessagePack;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Tests.Privacy;

/// <summary>What a feature can get wrong when it speaks for its tables. No database.</summary>
public sealed class PlayerTablesTests
{
    private static readonly string[] Me = ["player_id"];

    [Fact]
    public void AGoodEntryIsQuiet() => Assert.Empty(Problems(
        PlayerTable.Removed("notes", "Your notes.", Me, Show("note", "What you wrote."), Hide("friend_id", "Another person.").KeptByOthers())));

    [Theory]
    [InlineData("nobody says what is shown", "none")]
    [InlineData("notes: note: nobody says what it is", "column")]
    [InlineData("notes: typo: there is no such column", "typo")]
    [InlineData("notes: friend_id: it is another person", "other")]
    [InlineData("notes: note: it stays. Clear it, or say that it holds no name", "stays")]
    [InlineData("notes: note: it has no default", "clear")]
    [InlineData("notes: note: said twice", "twice")]
    [InlineData("notes: said twice", "double")]
    [InlineData("notes: it is said to be not about players, and has friend_id", "nobody")]
    [InlineData("notes: nothing says whose a row is", "whose")]
    [InlineData("notes: a column holds the player, so name it", "where")]
    [InlineData("notes: note: no words", "words")]
    [InlineData("notes: note: it holds no player", "wrong")]
    [InlineData("notes: friend_id: when this other person's account goes", "gone")]
    [InlineData("more: there is no such table", "more")]
    [InlineData("notes: it stays, and rows of others are to be removed", "also")]
    public void EachMistakeIsNamed(string problem, string what)
    {
        var (note, friend) = (Show("note", "What you wrote."), Hide("friend_id", "Another person.").KeptByOthers());
        PlayerTable[] said = what switch
        {
            "none" => [],
            "column" => [PlayerTable.Removed("notes", "a", Me, friend)],
            "typo" => [PlayerTable.Removed("notes", "a", Me, note, friend, Show("typo", "x"))],
            "other" => [PlayerTable.Removed("notes", "a", Me, note, Show("friend_id", "Your friend."))],
            "stays" => [PlayerTable.Stays("notes", "a", "b", Me, note, friend)],
            "clear" => [PlayerTable.Stays("notes", "a", "b", Me, note.Cleared(), friend)],
            "twice" => [PlayerTable.Removed("notes", "a", Me, note, note, friend)],
            "double" => [PlayerTable.Removed("notes", "a", Me, note, friend), PlayerTable.Removed("notes", "a", Me, note, friend)],
            "nobody" => [PlayerTable.NotAboutPlayers("notes", "a")],
            "whose" => [PlayerTable.Removed("notes", "a", [], note, friend, Show("player_id", "x"))],
            "where" => [PlayerTable.Removed("notes", "a", [], note, friend, Show("player_id", "x")) with { Where = "true" }],
            "words" => [PlayerTable.Removed("notes", "a", Me, Show("note", ""), friend)],
            "wrong" => [PlayerTable.Removed("notes", "a", ["player_id", "note"], friend)],
            "gone" => [PlayerTable.Removed("notes", "a", Me, note, friend with { IsKeptByOthers = false })],
            "more" => [PlayerTable.Removed("notes", "a", Me, note, friend), PlayerTable.NotAboutPlayers("more", "x")],
            _ => [PlayerTable.Stays("notes", "a", "b", Me, note.NoName()) with { AlsoRemovedBy = ["friend_id"] }],
        };
        Assert.Contains(Problems(said), found => found.Contains(problem, StringComparison.Ordinal));
    }

    /// <summary>An id without a link to players may still be one.</summary>
    [Fact]
    public void AnIdCountsAsAPlayer()
    {
        TableCatalog catalog = new([new("rooms", "host", "uuid", false), new("rooms", "seat", "integer", false)], [], new HashSet<string>());
        Assert.Equal(["rooms: it is said to be not about players, and has host"], new PlayerTables([PlayerTable.NotAboutPlayers("rooms", "x")], []).Problems(catalog));
        Assert.Empty(new PlayerTables([PlayerTable.NotAboutPlayers("rooms", "x", "host")], []).Problems(catalog));
    }

    [Fact]
    public void HistoriesAndWhatPointsAtThem()
    {
        TableCatalog catalog = new(
            [new("fights", "players", "uuid[]", true), new("fights", "log", "jsonb", true), new("clears", "player_id", "uuid", false), new("clears", "fight_id", "uuid", false)],
            [new("clears", ["player_id"], "players", ["id"]), new("clears", ["fight_id"], "fights", ["id"])], new HashSet<string> { "clears" });
        var clears = PlayerTable.Stays("clears", "a", "b", Me, Show("fight_id", "The fight."));
        Assert.Equal(
            ["fights: it is removed, and clears stays and points at it"],
            new PlayerTables([PlayerTable.Removed("fights", "a", ["players"], Show("log", "x")), clears], []).Problems(catalog));
        Assert.Equal(
            ["clears: nothing can be removed from it, so say why it stays"],
            new PlayerTables([PlayerTable.Stays("fights", "a", "b", ["players"], Show("log", "x").NoName()), PlayerTable.Removed("clears", "a", Me, Show("fight_id", "The fight."))], []).Problems(catalog));
        Assert.Equal(
            ["fights: it is said to be not about players, and has players"],
            new PlayerTables([PlayerTable.NotAboutPlayers("fights", "x"), clears], []).Problems(catalog));
        Assert.Contains("clears: fight_id: nothing in this table can be changed",
            new PlayerTables([PlayerTable.Stays("clears", "a", "b", Me, Show("fight_id", "The fight.").Cleared())], []).Problems(catalog));

        // A list of players is looked at as a list, and children go before their parents.
        PlayerTablesNow now = new([PlayerTable.Removed("fights", "a", ["players"], Show("log", "x")), PlayerTable.Removed("clears", "a", Me) with { AlsoRemovedBy = ["fight_id"] }], catalog);
        Assert.Equal("\"players\" @> ARRAY[@me]", now.RowsOf(now.Tables[0], true));
        Assert.Equal(("\"player_id\" = @me", "\"player_id\" = @me OR \"fight_id\" = @me"), (now.RowsOf(now.Tables[1], false), now.RowsOf(now.Tables[1], true)));
        Assert.Equal(["clears", "fights"], now.InOrderOfRemoval().Select(table => table.Name));
        PlayerTablesNow all = new([PlayerTable.Removed("energy", "a", Me), PlayerTable.Removed("logins", "a", Me)], catalog);
        Assert.Equal(["logins", "energy"], all.InOrderOfRemoval().Select(table => table.Name));
    }

    /// <summary>As soon as there is a table of friends, somebody must end them (T-056).</summary>
    [Fact]
    public void FriendshipsNeedSomebodyWhoEndsThem()
    {
        TableCatalog catalog = new([new("friendships", "low", "uuid", false), new("friendships", "high", "uuid", false)], [], new HashSet<string>());
        PlayerTable[] said = [PlayerTable.Removed("friendships", "Your friends.", ["low", "high"])];
        Assert.StartsWith("friendships: nobody ends them", Assert.Single(new PlayerTables(said, []).Problems(catalog)));
        Assert.Empty(new PlayerTables(said, [new Friends()]).Problems(catalog));
    }

    /// <summary>The numbers that travel, and the order of the keys, never change: servers of two versions read each other's answers.</summary>
    [Fact]
    public void Wire()
    {
        Assert.Equal(Enum.GetValues<AgeBand>().Select(band => ((int)band, band.ToString())), Enum.GetValues<PlayerAgeBand>().Select(band => ((int)band, band.ToString())));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], Enum.GetValues<PrivacyDoor>().Select(door => (int)door));
        Assert.Equal(Enum.GetNames<Feature>().Except(["Unnamed", "FreePull"]).Order(), Enum.GetNames<PrivacyDoor>().Order());
        Assert.Equal((0, 1, 2), ((int)DeletionChoice.None, (int)DeletionWay.AfterWait, (int)DeletionWay.Now));
        Is("[1,true,2,[[6,false,3]],[4,5,6,true,7,8,9,\"r\",10,11],[true,10,11,true,false,[1,2],[1]],[\"00000000-0000-0000-0000-000000000000\",12,13,14,15],\"a\",\"e\"]", new PrivacyInfo
        {
            NowMs = 1,
            AgeAnswered = true,
            Band = PlayerAgeBand.OldTeen,
            Doors = [new() { Door = PrivacyDoor.PaidPull, Why = DoorReason.Country }],
            Spending = new() { LimitCents = 4, UsedCents = 5, LeftCents = 6, RaiseWaits = true, RaiseToCents = 7, RaiseAtMs = 8, NextMonthAtMs = 9, RaiseRefused = "r", WaitingCents = 10, RaiseWaitMs = 11 },
            Deletion = new() { IsRunning = true, EndsAtMs = 10, LatestAtMs = 11, CanTakeBack = true, LiveLinks = [LoginProvider.Apple, LoginProvider.Google], EndsWithCode = [LoginProvider.Apple] },
            Export = new() { MadeAtMs = 12, Bytes = 13, Parts = 14, NextAtMs = 15 },
            AgeRefused = "a",
            ExportRefused = "e",
        });
        Is("[1,2,3,4,5,true,6,\"no\",[true,0,0,false,false,[],[]],true,true]", new DeletionWarningInfo { Choice = DeletionChoice.AfterWait, PaidCrystals = 2, FreeCrystals = 3, CardDays = 4, OpenPayments = 5, LeadsGuild = true, WaitMs = 6, Refused = "no", Running = new() { IsRunning = true }, Ticket = true, KnowsTicket = true });
        Is("[\"00000000-0000-0000-0000-000000000000\",1990,5,\"AQI=\",1]", new AnswerAgeRequest { Year = 1990, Month = 5, Salt = [1, 2], PhoneSays = PlayerAgeBand.YoungTeen });
        Is("[\"00000000-0000-0000-0000-000000000000\",2,null]", new DeleteAccountRequest { Choice = DeletionChoice.Now });

        static void Is<T>(string expected, T message) => Assert.Equal(expected, MessagePackSerializer.ConvertToJson(MessagePackSerializer.Serialize(message)));
    }

    private static IReadOnlyList<string> Problems(params PlayerTable[] said) => new PlayerTables(said, []).Problems(new(
        [new("notes", "player_id", "uuid", false), new("notes", "note", "text", false), new("notes", "friend_id", "uuid", true)],
        [new("notes", ["player_id"], "players", ["id"]), new("notes", ["friend_id"], "players", ["id"])], new HashSet<string>()));

    private sealed class Friends : ILeavingAccount
    {
        public string Ends => ILeavingAccount.Friendships;
    }
}
