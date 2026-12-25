namespace Game.Server.Privacy;

/// <summary>One column of a table, for the export and for deleting.</summary>
/// <param name="Text">What it means, or why the export leaves it out.</param>
public sealed record PlayerField(string Column, string Text, bool IsShown)
{
    /// <summary>Only in a table that stays: set back to its default when the account is deleted.</summary>
    public bool IsCleared { get; init; }

    /// <summary>Only in a table that stays, and needed for every text there: no name and nothing typed by a player can be in it.</summary>
    public bool HoldsNoName { get; init; }

    /// <summary>
    /// Only for the id of another person in a table whose rows are removed: when that person's account goes, the row stays with
    /// the player whose it is. The id then leads to nobody. The other choice is PlayerTable.AlsoRemovedBy.
    /// </summary>
    public bool IsKeptByOthers { get; init; }

    public static PlayerField Show(string column, string meaning) => new(column, meaning, true);

    /// <summary>
    /// The export leaves it out and gives the reason. For keys and secrets, and for everything about another person, also an id, a
    /// code or a mark that tells what somebody else did.
    /// </summary>
    public static PlayerField Hide(string column, string why) => new(column, why, false);

    public PlayerField Cleared() => this with { IsCleared = true };

    public PlayerField KeptByOthers() => this with { IsKeptByOthers = true };

    public PlayerField NoName() => this with { HoldsNoName = true };
}

/// <summary>
/// What a feature says about one table: what the export shows of it and what becomes of it when an account is deleted. Every
/// table needs one, registered in the feature's own IFeature with AddPlayerTables. Without it no account can be deleted and no
/// export made, the log says so, and two tests are red. How to write one: README.md.
/// </summary>
public sealed record PlayerTable
{
    private PlayerTable(string name) => Name = name;

    public string Name { get; }

    /// <summary>For the player, in the export.</summary>
    public string About { get; private init; } = "";

    /// <summary>A row is this player's if one of these columns holds the player, alone or in a list.</summary>
    public IReadOnlyList<string> Whose { get; private init; } = [];

    /// <summary>For a table without such a column: which rows are about the player @me.</summary>
    public string? Where { get; init; }

    /// <summary>Rows of others that name the player here go too. They are not in the export, which would show others.</summary>
    public IReadOnlyList<string> AlsoRemovedBy { get; init; } = [];

    /// <summary>Null: the rows are removed.</summary>
    public string? StaysBecause { get; private init; }

    /// <summary>Null: it is about players.</summary>
    public string? NoPlayersBecause { get; private init; }

    internal IReadOnlyList<string> OtherIds { get; private init; } = [];

    public IReadOnlyList<PlayerField> Fields { get; private init; } = [];

    /// <summary>The rows go with the account. The normal case.</summary>
    /// <param name="whose">The column with the player, or several: two friends, a list of fighters.</param>
    /// <param name="fields">Every other column.</param>
    public static PlayerTable Removed(string name, string about, string[] whose, params PlayerField[] fields) =>
        new(name) { About = about, Whose = whose, Fields = fields };

    /// <summary>
    /// The rows stay with the id of the player, which leads to nobody once the logins are gone. It holds the time at which the account was made (README.md). For a
    /// history that can only be added to.
    /// </summary>
    /// <param name="because">For the player too, in the export.</param>
    public static PlayerTable Stays(string name, string about, string because, string[] whose, params PlayerField[] fields) =>
        new(name) { About = about, StaysBecause = because, Whose = whose, Fields = fields };

    /// <param name="ids">Columns with an id that is none of a player. An id that is not named here counts as a player.</param>
    public static PlayerTable NotAboutPlayers(string name, string because, params string[] ids) => new(name) { NoPlayersBecause = because, OtherIds = ids };
}

public static class PlayerTableServices
{
    /// <summary>For the IFeature of a feature with tables of its own.</summary>
    public static IServiceCollection AddPlayerTables(this IServiceCollection services, params PlayerTable[] tables)
    {
        foreach (var table in tables) services.AddSingleton(table);
        return services;
    }
}
