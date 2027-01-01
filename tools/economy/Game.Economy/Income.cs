namespace Game.Economy;

/// <summary>
/// The place for a source of income that is not in <see cref="Player"/>, such as a pass or an expedition. Write one class with this interface in a file of
/// its own in this folder, with a public constructor that takes the <see cref="Rules"/>. Nothing else has to change: it is found by itself. There is one
/// object for each player, so it may remember things. It asks the rules of the server what it gives and holds no number of its own.
/// </summary>
public interface IIncome
{
    /// <summary>The word for the report: where it came from.</summary>
    string Name { get; }

    /// <summary>At the start of each visit, after the login reward. What is returned goes into the purse under <see cref="Name"/>. <see cref="Player.Now"/> is the time.</summary>
    IEnumerable<(string Item, long Count)> Visit(Player player);

    /// <summary>What the missions are told too (MissionKinds), at the moment it happens.</summary>
    void Counted(string kind, int count) { }
}

public static class Incomes
{
    /// <summary>All classes of this tool that are an income, by name, so that the order is always the same.</summary>
    public static IReadOnlyList<Func<Rules, IIncome>> Found { get; } =
    [
        .. typeof(IIncome).Assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IIncome).IsAssignableFrom(type))
            .OrderBy(type => type.FullName, StringComparer.Ordinal).Select(type => (Func<Rules, IIncome>)(rules => (IIncome)Activator.CreateInstance(type, rules)!)),
    ];
}
