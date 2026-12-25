namespace Game.Server.Rooms;

/// <summary>
/// The six characters that bring friends together. Without 0, 1, I, L and O, which people mix up when they read them aloud.
/// 31^6 are 887 million codes, so whoever guesses needs luck; how often one player may guess is the business of the hub.
/// </summary>
public static class RoomCode
{
    public const int Length = 6;
    private const string Letters = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    /// <param name="random">RandomNumberGenerator.GetInt32. A code that can be foretold is an open door.</param>
    public static string New(Func<int, int> random) =>
        string.Create(Length, random, static (code, next) =>
        {
            for (var i = 0; i < code.Length; i++) code[i] = Letters[next(Letters.Length)];
        });

    /// <summary>As typed, with small letters or spaces around it. Null when it cannot be a code.</summary>
    public static string? Read(string? typed)
    {
        if (typed is null || typed.Length > 4 * Length) return null; // not one step of work for a giant one
        var code = typed.Trim().ToUpperInvariant();
        return code.Length == Length && code.All(Letters.Contains) ? code : null;
    }
}
