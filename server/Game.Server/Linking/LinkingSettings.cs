using System.ComponentModel.DataAnnotations;
using Game.Contracts;
using Microsoft.Extensions.Options;

namespace Game.Server.Linking;

/// <summary>The "Linking" section of the settings. With no client id a provider is off, and with none for both there is no linking.</summary>
public sealed class LinkingSettings
{
    public ProviderSettings Apple { get; set; } = new();

    public ProviderSettings Google { get; set; } = new();

    /// <summary>How long a one-time number is good: long enough for a password and a second factor.</summary>
    [Range(1, 60)] public int NumberMinutes { get; set; } = 10;

    /// <summary>Sign-ins that one player may send, good or bad. Each costs a check of a signature.</summary>
    [Range(1, 1_000_000)] public int TriesPerMinutePerPlayer { get; set; } = 10;

    /// <summary>The same for new phones, by their address. More, because phones on one mobile network can share one.</summary>
    [Range(1, 1_000_000)] public int TriesPerMinutePerAddress { get; set; } = 30;

    /// <summary>
    /// An app that was installed again leaves its old way in behind for ever. With more than so many, a sign-in ends the one that has not
    /// been used for the longest time.
    /// </summary>
    [Range(2, 1_000)] public int MostPhones { get; set; } = 10;

    /// <summary>For how long the keys of a provider are used without asking for them again. Its own answer can make it shorter.</summary>
    [Range(1, 1_440)] public int KeysFreshMinutes { get; set; } = 60;

    /// <summary>While the provider cannot be reached, keys that were good are used for so long.</summary>
    [Range(1, 168)] public int KeysMostHours { get; set; } = 24;

    /// <summary>After an answer, so long nobody asks again, however many tokens name a key that is not there.</summary>
    [Range(1, 600)] public int KeysPauseSeconds { get; set; } = 30;

    /// <summary>The same after no answer.</summary>
    [Range(1, 600)] public int KeysRetrySeconds { get; set; } = 5;

    [Range(1, 10)] public int KeysTimeoutSeconds { get; set; } = 5;

    internal ProviderSettings Of(LoginProvider provider) => provider switch
    {
        LoginProvider.Apple => Apple,
        LoginProvider.Google => Google,
        _ => throw new ArgumentOutOfRangeException(nameof(provider)),
    };

    /// <summary>The server does not start with one of these.</summary>
    internal sealed class Check(LinkStandIns standIns) : IValidateOptions<LinkingSettings>
    {
        private const int MostLetters = 255;

        public ValidateOptionsResult Validate(string? name, LinkingSettings settings)
        {
            var problems = new List<string>();
            foreach (var maker in LoginMaker.All)
            {
                var (own, where) = (settings.Of(maker.Provider), $"Linking:{maker.Provider}");
                if (own.ClientIds.Any(char.IsWhiteSpace) || own.ClientIdList.Any(id => id.Length > MostLetters || id.Any(letter => letter is '*' or < '!' or > '~')))
                    problems.Add($"{where}:ClientIds must name each client id, with ; between them and nothing else");
                if (own.KeysAddress.Length == 0 || own.KeysAddress == maker.KeysAddress) continue;
                if (!standIns.Allowed) problems.Add($"{where}:KeysAddress must stay empty. A stand-in for {maker.Provider} could open every account, so it is only for a developer's machine");
                else if (!Uri.TryCreate(own.KeysAddress, UriKind.Absolute, out var address) || address.Host != "127.0.0.1")
                    problems.Add($"{where}:KeysAddress: a stand-in runs on 127.0.0.1 only");
            }
            return problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problems);
        }
    }
}

public sealed class ProviderSettings
{
    /// <summary>
    /// Our own ids at this provider, with ; between them. Apple: the bundle id, and the services id for other systems. Google: the id of the
    /// web client, which the apps give as their server client id. Empty: this provider is off.
    /// </summary>
    public string ClientIds { get; set; } = "";

    /// <summary>Empty: the provider's own. Another one is a stand-in, see <see cref="LinkStandIns"/>.</summary>
    public string KeysAddress { get; set; } = "";

    internal string[] ClientIdList => ClientIds.Split(';', StringSplitOptions.RemoveEmptyEntries);

    internal bool IsOn => ClientIdList.Length > 0;
}

/// <summary>
/// Whether keys may come from a stand-in for Apple or Google. Whoever answers there can open every account. No setting of ours turns it
/// on: only ASPNETCORE_ENVIRONMENT=Development, which no server has by itself, and the tests.
/// </summary>
public sealed record LinkStandIns(bool Allowed);

/// <summary>What Apple and Google say about themselves. Not settings: whoever could change these could open every account.</summary>
/// <param name="Name">In the database.</param>
/// <param name="Issuers">What "iss" may be.</param>
internal sealed record LoginMaker(LoginProvider Provider, string Name, string KeysAddress, string[] Issuers)
{
    /// <remarks>
    /// Apple: developer.apple.com/documentation/signinwithapple/verifying-a-user and appleid.apple.com/.well-known/openid-configuration.
    /// Google: developers.google.com/identity/gsi/web/guides/verify-google-id-token. Both read on 27 December 2026.
    /// </remarks>
    public static readonly LoginMaker[] All =
    [
        new(LoginProvider.Apple, "apple", "https://appleid.apple.com/auth/keys", ["https://appleid.apple.com"]),
        new(LoginProvider.Google, "google", "https://www.googleapis.com/oauth2/v3/certs", ["https://accounts.google.com", "accounts.google.com"]),
    ];

    /// <returns>Null: there is no such provider.</returns>
    public static LoginMaker? Of(LoginProvider provider) => Array.Find(All, maker => maker.Provider == provider);

    public static LoginProvider ProviderOf(string name) => Array.Find(All, maker => maker.Name == name)?.Provider ?? LoginProvider.None;
}
