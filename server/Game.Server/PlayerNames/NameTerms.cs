using Game.Config;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Social;
using Grpc.Core;

namespace Game.Server.PlayerNames;

/// <summary>What /config says about the names of players. The filter and its words are those of guilds.</summary>
public sealed class NameTerms
{
    private readonly NameFilter filter;
    private readonly HashSet<string> reserved;

    private NameTerms(PlayerNameRules rules, SocialNumbers social)
    {
        filter = new(new(rules.Name.MinLetters, rules.Name.MaxLetters, rules.Name.MaxBytes, rules.Name.Marks,
            [.. social.BadWords.Select(word => new BadWord(word.Word, word.WholeOnly))], social.AllowedWords), WordList.Shipped);
        reserved = [.. rules.Reserved.Select(word => WithoutNumber(NameFilter.KeyOf(word)))];
        ChangeEvery = TimeSpan.FromDays(rules.ChangeDays);
    }

    /// <summary>So long after a change until the next one.</summary>
    public TimeSpan ChangeEvery { get; }

    /// <returns>Null: the version is from before player_names.json or the words, and nobody can choose a name.</returns>
    /// <exception cref="ArgumentException">The server must not start with these.</exception>
    public static NameTerms? From(GameConfig config) => config is { PlayerNames: { } rules, Social: { } social } ? new(rules, social) : null;

    /// <returns>The name as it is saved and shown, and its key.</returns>
    /// <exception cref="RefusedException">It says what is wrong with the length or a sign, and never which word it was.</exception>
    public (string Name, string Key) Check(string? sent)
    {
        var answer = filter.Check(sent);
        if (answer.Refused is { } reason) throw Refused(reason switch
        {
            NameRefusal.TooShort => PlayerNamesErrorCodes.TooShort,
            NameRefusal.TooLong => PlayerNamesErrorCodes.TooLong,
            NameRefusal.HiddenSign or NameRefusal.SignNotAllowed => PlayerNamesErrorCodes.BadSign,
            NameRefusal.BadWord => PlayerNamesErrorCodes.NotPossible,
            _ => throw new InvalidOperationException($"No answer for {reason}"),
        });
        // The same answer as for a word, so that nobody finds the words by comparing the two.
        return reserved.Contains(WithoutNumber(answer.Key!)) ? throw Refused(PlayerNamesErrorCodes.NotPossible) : (answer.Name!, answer.Key!);
    }

    /// <summary>What names that look like this one have for a key. Null: there can be none.</summary>
    public string? Search(string typed) => filter.Search(typed);

    internal static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    /// <summary>In a key a 0 is an o and a 1 is an l. So "Player 100200" is "Player" with something behind it that can be a number.</summary>
    private static string WithoutNumber(string key) => key.TrimEnd('l', 'o', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
}
