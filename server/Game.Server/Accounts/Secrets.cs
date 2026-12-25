using System.Buffers.Text;
using System.Security.Cryptography;

namespace Game.Server.Accounts;

/// <summary>
/// Device secrets and session tokens. Both are 256 random-looking bits, so one round of SHA-256 is enough to store them:
/// slow password hashes exist for things people make up.
/// </summary>
internal static class Secrets
{
    public const int DeviceSecretBytes = 32;
    private const int TokenBytes = 32;
    private const int FewestDifferentBytes = 8;

    /// <summary>
    /// Refuses a wrong length, and bytes such as all zeros. A broken generator in an app would otherwise put many people in
    /// one account. Real random bytes fail this less than once in 10^30 times.
    /// </summary>
    public static bool IsUsable(byte[]? deviceSecret) =>
        deviceSecret is { Length: DeviceSecretBytes } && deviceSecret.Distinct().Count() >= FewestDifferentBytes;

    public static byte[] Hash(byte[] secret) => SHA256.HashData(secret);

    /// <summary>
    /// The session token follows from the device secret and the request id. So a repeated login gets its first token again,
    /// although we store no token anywhere, only its hash. Without the device secret nobody can work it out.
    /// </summary>
    public static byte[] SessionToken(byte[] deviceSecret, Guid loginRequestId) =>
        HMACSHA256.HashData(deviceSecret, (byte[])[.. "session"u8, .. loginRequestId.ToByteArray()]);

    public static string ToText(byte[] token) => Base64Url.EncodeToString(token);

    public static byte[]? FromText(string text)
    {
        if (text.Length != Base64Url.GetEncodedLength(TokenBytes) || !Base64Url.IsValid(text)) return null;
        return Base64Url.DecodeFromChars(text);
    }
}
