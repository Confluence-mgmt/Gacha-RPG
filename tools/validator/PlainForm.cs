using System.Text;

namespace Game.Config.Validator;

/// <summary>
/// The letters in which the filter of the server compares words: small, without accents, and the few others of Latin as they look. It is
/// NameFilter.Plain once more, because the validator cannot see the server. The tests of the server hold the two against each other.
/// </summary>
public static class PlainForm
{
    private static readonly Dictionary<char, string> Latin = new()
    {
        ['ß'] = "ss",
        ['æ'] = "ae",
        ['œ'] = "oe",
        ['ø'] = "o",
        ['đ'] = "d",
        ['ð'] = "d",
        ['þ'] = "p",
        ['ł'] = "l",
        ['ħ'] = "h",
        ['ŧ'] = "t",
        ['ŋ'] = "n",
        ['ı'] = "i",
    };

    /// <summary>Whether a name can have this letter: A to Z, also with accents, and the few others. The server does not start with a word that has another one.</summary>
    public static bool Knows(char sign) => char.IsLetter(sign) && (char.IsAsciiLetter(Base(sign)) || Latin.ContainsKey(char.ToLowerInvariant(Base(sign))));

    public static string Of(string word) => string.Concat(word.Where(char.IsLetterOrDigit).Select(sign =>
    {
        var small = char.ToLowerInvariant(Base(sign));
        return Latin.GetValueOrDefault(small) ?? small.ToString();
    }));

    private static char Base(char sign) => char.IsSurrogate(sign) ? sign : sign.ToString().Normalize(NormalizationForm.FormD)[0];
}
