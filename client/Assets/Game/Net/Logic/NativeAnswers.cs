using System;

namespace Game.Net
{
    /// <summary>What the two native parts in Net/Plugins answer. Here and not beside them, so that dotnet can test it.</summary>
    public static class NativeAnswers
    {
        /// <summary>
        /// A status of Apple's Keychain. Only "there is no such item" means that there is none. "Not allowed now" (-25308) is a
        /// locked phone, and every other number is taken for passing too.
        /// Source: developer.apple.com/documentation/security/security-framework-result-codes
        /// </summary>
        public static SecretRead FromKeychain(int status, byte[] secret) =>
            status == 0 ? SecretRead.Found(secret)
            : status == -25300 ? new SecretRead(SecretState.None)
            : new SecretRead(SecretState.Later, null, "keychain " + status);

        /// <summary>"found:(base64)", "none", "lost:(why)" or "later:(why)" from DeviceSecretStore.java.</summary>
        public static SecretRead FromKeystore(string? answer)
        {
            var parts = (answer ?? "").Split(new[] { ':' }, 2);
            var rest = parts.Length > 1 ? parts[1] : "";
            switch (parts[0])
            {
                case "found":
                    try { return SecretRead.Found(Convert.FromBase64String(rest)); }
                    catch (FormatException) { return new SecretRead(SecretState.Later, null, "keystore: no base64"); }
                case "none": return new SecretRead(SecretState.None);
                case "lost": return new SecretRead(SecretState.Lost, null, "keystore " + rest);
                default: return new SecretRead(SecretState.Later, null, "keystore " + rest);
            }
        }
    }
}
