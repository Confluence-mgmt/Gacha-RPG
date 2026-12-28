using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreGoogle;

/// <summary>The "StoreGoogle" section of the settings. With neither a package nor a key this server has no Google, and nothing can be started there.</summary>
public sealed partial class GoogleSettings
{
    /// <summary>The name of our app at Google, such as com.example.game. Google is only ever asked about tokens of this one.</summary>
    public string Package { get; set; } = "";

    /// <summary>
    /// The whole JSON file of the service account. It comes from the environment variable StoreGoogle__Key, which the secret store
    /// fills, never from a file of ours.
    /// </summary>
    public string Key { get; set; } = "";

    /// <summary>Empty: Google's own. Another one is a stand-in, see <see cref="GoogleStandIn"/>.</summary>
    public string Address { get; set; } = "";

    internal bool IsOff => Package.Length == 0 && Key.Length == 0;

    /// <summary>The server does not start with one of these. No line shows what stands in the key.</summary>
    internal sealed class Check(GoogleStandIn standIn) : IValidateOptions<GoogleSettings>
    {
        public ValidateOptionsResult Validate(string? name, GoogleSettings settings)
        {
            var problems = new List<string>();
            if (settings.Address.Length > 0)
            {
                if (!standIn.Allowed) problems.Add("StoreGoogle:Address must stay empty. A stand-in for Google could say that everything was paid, so it is only for a developer's machine");
                else if (!IsHere(settings.Address)) problems.Add("StoreGoogle:Address: a stand-in runs on http://127.0.0.1 only, and nothing stands behind its port");
            }
            if (!settings.IsOff)
            {
                if (!PackageName().IsMatch(settings.Package)) problems.Add("StoreGoogle:Package must be the name of our app at Google, such as com.example.game. Leave it and the key empty to have no Google");
                if (GoogleKey.Read(settings.Key).Problem is { } problem) problems.Add($"StoreGoogle:Key {problem}");
            }
            return problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problems);
        }

        private static bool IsHere(string text) => Uri.TryCreate(text, UriKind.Absolute, out var address)
            && address is { Scheme: "http", Host: "127.0.0.1", UserInfo: "", PathAndQuery: "/", Fragment: "" };
    }

    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+\z")]
    private static partial Regex PackageName();
}

/// <summary>
/// Whether a stand-in may play Google. Whoever answers there decides what was paid. No setting of ours turns it on: only
/// ASPNETCORE_ENVIRONMENT=Development, which no server has by itself, and the tests.
/// </summary>
public sealed record GoogleStandIn(bool Allowed);

/// <summary>What we need of the file of a service account.</summary>
internal sealed record GoogleKey(string Account, string Id, string Pem)
{
    /// <summary>Not from the file, which could name another: whoever answers there gets a word that is signed with our key.</summary>
    public const string LoginAddress = "https://oauth2.googleapis.com/token";

    private const int FewestBits = 2048;

    public override string ToString() => nameof(GoogleKey);

    /// <returns>The key, or what is wrong with it in words that can go into a log.</returns>
    public static (GoogleKey? Key, string? Problem) Read(string text)
    {
        string Word(JsonElement file, string name) => file.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
        try
        {
            using var read = JsonDocument.Parse(text);
            var file = read.RootElement;
            if (file.ValueKind != JsonValueKind.Object) return (null, "is not the JSON file of a service account");
            if (Word(file, "type") != "service_account") return (null, "is not that of a service account: its type is another one");
            if (file.TryGetProperty("token_uri", out _) && Word(file, "token_uri") != LoginAddress) return (null, $"names another token_uri than {LoginAddress}");
            var key = new GoogleKey(Word(file, "client_email"), Word(file, "private_key_id"), Word(file, "private_key"));
            if (key.Account.Length == 0) return (null, "has no client_email");
            using var pair = RSA.Create();
            try
            {
                pair.ImportFromPem(key.Pem);
                pair.ExportParameters(true);
            }
            catch (Exception e) when (e is CryptographicException or ArgumentException)
            {
                return (null, "has a private_key that cannot be read");
            }
            return pair.KeySize < FewestBits ? (null, $"has a private_key with less than {FewestBits} bits") : (key, null);
        }
        catch (JsonException)
        {
            return (null, "is not the JSON file of a service account");
        }
    }
}
