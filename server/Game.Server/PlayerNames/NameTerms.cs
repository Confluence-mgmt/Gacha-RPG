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
    private readonly int leastLetters;
    private readonly int mostDigits;

    private NameTerms(PlayerNameRules rules, SocialNumbers social)
    {
        // The reserved ones beside the bad ones: so the filter reads a digit as a letter in them too, and the answer is the same, so that
        // nobody finds the words by comparing the two.
        BadWord[] bad =
        [
            .. social.BadWords.Select(word => new BadWord(word.Word, word.WholeOnly)),
            .. rules.Reserved.Select(word => new BadWord(word, WholeOnly: true)), .. rules.ReservedInside.Select(word => new BadWord(word, WholeOnly: false)),
        ];
        filter = new(new(rules.Name.MinLetters, rules.Name.MaxLetters, rules.Name.MaxBytes, rules.Name.Marks, bad, [.. social.AllowedWords, .. rules.Harmless]), WordList.Shipped);
        reserved = [.. rules.Reserved.Concat(rules.ReservedInside).Select(word => WithoutNumber(NameFilter.KeyOf(word)))];
        (leastLetters, mostDigits) = (rules.LeastLetters, rules.MostDigits);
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
        // What looks like one with a number behind it: "Playerlll" and "Piayer 1234" look like "Player 111" and "Player 1234".
        if (reserved.Contains(WithoutNumber(answer.Key!))) throw Refused(PlayerNamesErrorCodes.NotPossible);
        // A telephone number leads to a person, and children read these names.
        if (answer.Name!.Count(char.IsLetter) < leastLetters || answer.Name!.Count(char.IsDigit) > mostDigits) throw Refused(PlayerNamesErrorCodes.TooManyDigits);
        return (answer.Name!, answer.Key!);
    }

    /// <summary>What names that look like this one have for a key. Null: there can be none.</summary>
    public string? Search(string typed) => filter.Search(typed);

    internal static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    /// <summary>In a key a 0 is an o and a 1 is an l, and so is an i. So a number can be letters there.</summary>
    private static string WithoutNumber(string key) => key.TrimEnd('l', 'o', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
}
