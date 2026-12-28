using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreApple;

/// <summary>
/// The "StoreApple" section of the settings. With none of them there are no purchases at Apple. The private key comes from the
/// environment variable StoreApple__PrivateKey, filled by the secret store, never from a file. README.md says how it is made.
/// </summary>
public sealed class AppleSettings
{
    /// <summary>The name of our app at Apple. A purchase in any other app is none of ours.</summary>
    public string BundleId { get; set; } = "";

    /// <summary>"Issuer ID" in App Store Connect.</summary>
    public string IssuerId { get; set; } = "";

    /// <summary>"Key ID" of the In-App Purchase key.</summary>
    public string KeyId { get; set; } = "";

    /// <summary>What stands in the .p8 file of that key, with its first and last line. A secret.</summary>
    public string PrivateKey { get; set; } = "";

    /// <summary>Empty: Apple's own. Another one is a stand-in, see <see cref="AppleStandIns"/>.</summary>
    public string Address { get; set; } = "";

    /// <summary>The same for the sandbox.</summary>
    public string SandboxAddress { get; set; } = "";

    /// <summary>Empty: Apple's own root certificate. Another one, in Base64, is a stand-in.</summary>
    public string Root { get; set; } = "";

    internal bool IsOn => BundleId.Length > 0;

    internal Uri AddressOf(bool sandbox) => new((sandbox, sandbox ? SandboxAddress : Address) switch
    {
        (_, { Length: > 0 } standIn) => standIn,
        (true, _) => AppleItself.SandboxAddress,
        _ => AppleItself.Address,
    });

    internal byte[] RootBytes => Root.Length > 0 ? Convert.FromBase64String(Root) : AppleItself.Root;

    /// <summary>The server does not start with one of these. What was written there is never repeated: somebody may have put the key into the wrong line.</summary>
    internal sealed class Check(AppleStandIns standIns) : IValidateOptions<AppleSettings>
    {
        public ValidateOptionsResult Validate(string? name, AppleSettings settings)
        {
            var problems = new List<string>();
            string[] own = [settings.BundleId, settings.IssuerId, settings.KeyId, settings.PrivateKey];
            if (own.Any(one => one.Length > 0))
            {
                if (!IsWord(settings.BundleId, ".-")) problems.Add("StoreApple:BundleId must be the bundle id of the app");
                if (!Guid.TryParseExact(settings.IssuerId, "D", out _)) problems.Add("StoreApple:IssuerId must be the issuer id of App Store Connect");
                if (!IsWord(settings.KeyId, "")) problems.Add("StoreApple:KeyId must be the id of the In-App Purchase key");
                if (!CanSign(settings.PrivateKey)) problems.Add("StoreApple:PrivateKey must be the whole text of the .p8 file of the In-App Purchase key");
            }
            foreach (var (address, where) in new[] { (settings.Address, "Address"), (settings.SandboxAddress, "SandboxAddress") })
            {
                if (address.Length == 0) continue;
                if (!standIns.Allowed) problems.Add($"StoreApple:{where} must stay empty. A stand-in for Apple could give crystals to everybody, so it is only for a developer's machine");
                else if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Host != "127.0.0.1") problems.Add($"StoreApple:{where}: a stand-in runs on 127.0.0.1 only");
            }
            if (settings.Root.Length > 0)
            {
                if (!standIns.Allowed) problems.Add("StoreApple:Root must stay empty. Whoever has the key of another root could sign purchases, so it is only for a developer's machine");
                else if (!Convert.TryFromBase64String(settings.Root, new byte[settings.Root.Length], out _)) problems.Add("StoreApple:Root must be a certificate in Base64");
            }
            return problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problems);
        }

        private static bool IsWord(string text, string also) => text is { Length: > 0 and <= 200 } && text.All(letter => char.IsAsciiLetterOrDigit(letter) || also.Contains(letter));

        /// <summary>Tried out: a public key can be read like a private one, and only then it shows.</summary>
        private static bool CanSign(string pem)
        {
            try
            {
                using var key = ECDsa.Create();
                key.ImportFromPem(pem);
                return AppleItself.IsP256(key) && key.SignData(Encoding.ASCII.GetBytes("?"), HashAlgorithmName.SHA256).Length == 64;
            }
            catch (Exception e) when (e is ArgumentException or CryptographicException)
            {
                return false;
            }
        }
    }
}

/// <summary>
/// Whether a stand-in may play Apple. Whoever answers there can give crystals to everybody. No setting of ours turns it on: only
/// ASPNETCORE_ENVIRONMENT=Development, which no server has by itself, and the tests.
/// </summary>
public sealed record AppleStandIns(bool Allowed);

/// <summary>What Apple says about itself. Not settings: whoever could change these could give crystals to everybody. Where each stands: README.md.</summary>
internal static class AppleItself
{
    public const string Address = "https://api.storekit.apple.com";
    public const string SandboxAddress = "https://api.storekit-sandbox.apple.com";
    public const string Audience = "appstoreconnect-v1";

    /// <summary>In the certificate that signs purchases, and in the one that signed that.</summary>
    public const string SignerMark = "1.2.840.113635.100.6.11.1", MiddleMark = "1.2.840.113635.100.6.2.1";

    private const string P256 = "1.2.840.10045.3.1.7";

    public static byte[] Root { get; } = ReadRoot();

    /// <summary>The one curve of ES256 (RFC 7518, 3.4). There are others with 256 bits.</summary>
    public static bool IsP256(ECDsa key) => key.ExportParameters(false).Curve is { IsNamed: true } curve && curve.Oid.Value == P256;

    private static byte[] ReadRoot()
    {
        using var file = typeof(AppleItself).Assembly.GetManifestResourceStream("AppleRootCA-G3.cer") ?? throw new InvalidOperationException("Apple's root certificate is not in the program");
        using var bytes = new MemoryStream();
        file.CopyTo(bytes);
        return bytes.ToArray();
    }
}
