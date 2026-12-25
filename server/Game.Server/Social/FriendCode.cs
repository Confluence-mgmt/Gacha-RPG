using System.Security.Cryptography;

namespace Game.Server.Social;

/// <summary>Where new codes come from. A test puts in its own.</summary>
public sealed record CodeDice(Func<string> New);

/// <summary>
/// The code a player gives to a friend: eight random signs, which are 40 bits, and a check sign. The 32 signs and how they are read are those of
/// Crockford's Base32 (crockford.com/base32.html). His check sign needs five more signs, so this one is counted the way of
/// ISO/IEC 7064 "hybrid systems" (as MOD 37,36 and MOD 11,10), with 33 and 32: it finds every single wrong sign. So a typing
/// mistake is told at once, and that says nothing about who has a code.
/// </summary>
internal static class FriendCode
{
    private const string Signs = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int Random = 8;

    // Nobody types more, not even with a space after every sign.
    private const int MostTyped = 40;

    /// <summary>From the operating system's secure source: nobody can work out the next one or count through them.</summary>
    public static string New() => WithCheck(RandomNumberGenerator.GetString(Signs, Random));

    /// <returns>Null: no code looks like that.</returns>
    public static string? Read(string? typed)
    {
        if (typed is null or { Length: > MostTyped }) return null;
        var code = string.Concat(typed.Where(sign => sign is not (' ' or '-')).Select(sign => char.ToUpperInvariant(sign) switch { 'O' => '0', 'I' or 'L' => '1', var other => other }));
        return code.Length == Random + 1 && code.All(sign => Signs.Contains(sign)) && WithCheck(code[..Random]) == code ? code : null;
    }

    internal static string WithCheck(string code)
    {
        var rest = Signs.Length;
        foreach (var sign in code)
        {
            rest = (rest + Signs.IndexOf(sign)) % Signs.Length;
            rest = (rest == 0 ? Signs.Length : rest) * 2 % (Signs.Length + 1);
        }
        return code + Signs[(Signs.Length + 1 - rest) % Signs.Length];
    }
}
