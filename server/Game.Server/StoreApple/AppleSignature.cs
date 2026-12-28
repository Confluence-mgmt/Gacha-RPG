using System.Buffers.Text;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreApple;

/// <summary>It is not from Apple. The message says which check failed and nothing of what came in.</summary>
internal sealed class NotFromAppleException(string why) : Exception(why);

/// <summary>
/// Whether a signed text (JWS) is really Apple's. The steps are those of Apple's own server library (signed_data_verifier.py), which exists
/// for four languages and not for .NET. What the text says is for the caller to judge: Apple signs the purchases of every app.
/// </summary>
internal sealed class AppleSignature(IOptions<AppleSettings> settings, TimeProvider clock)
{
    private const int Certificates = 3;

    /// <summary>Two fields with one name could be read in two ways. Unknown ones do no harm.</summary>
    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false, MaxDepth = 32 };

    /// <param name="isFresh">
    /// Apple signed it just now, so its certificates must be good now. A purchase that waited on a phone may be older than they are: there
    /// the day counts on which it was signed, as in Apple's library. That day is only claimed, but afterwards Apple itself is asked.
    /// </param>
    /// <exception cref="NotFromAppleException"></exception>
    public JsonElement Read(string text, bool isFresh)
    {
        try
        {
            return ReadIt(text, isFresh);
        }
        catch (InvalidOperationException)
        {
            throw new NotFromAppleException("it has letters that are none"); // half of a sign, such as \ud800: .NET reads it only when it is asked for
        }
    }

    private JsonElement ReadIt(string text, bool isFresh)
    {
        var parts = text.Split('.');
        if (parts.Length != 3) throw new NotFromAppleException("it has not three parts");
        var head = Parse(parts[0]);
        var says = Parse(parts[1]);
        if (head.ValueKind != JsonValueKind.Object || says.ValueKind != JsonValueKind.Object) throw new NotFromAppleException("a part of it is no object");
        if (!head.TryGetProperty("alg", out var algorithm) || algorithm.ValueKind != JsonValueKind.String || !algorithm.ValueEquals("ES256")) throw new NotFromAppleException("another algorithm");
        // Something that whoever reads it must understand (RFC 7515, 4.1.11). We understand nothing beyond the standard.
        if (head.TryGetProperty("crit", out _)) throw new NotFromAppleException("it asks for something unknown");
        if (!head.TryGetProperty("x5c", out var chain) || chain.ValueKind != JsonValueKind.Array || chain.GetArrayLength() != Certificates) throw new NotFromAppleException("not three certificates");

        var at = clock.GetUtcNow();
        if (!isFresh && says.TryGetProperty("signedDate", out var signed) && signed.ValueKind == JsonValueKind.Number && signed.TryGetInt64(out var day)
            && day >= 0 && day < at.ToUnixTimeMilliseconds()) at = DateTimeOffset.FromUnixTimeMilliseconds(day);
        using var key = KeyOf(chain, at);
        if (!key.VerifyData(Encoding.UTF8.GetBytes($"{parts[0]}.{parts[1]}"), Bytes(parts[2]), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new NotFromAppleException("the signature is wrong");
        return says;
    }

    /// <summary>The key of the first certificate, if the chain ends at the root that we have. The root that was sent along counts for nothing.</summary>
    private ECDsa KeyOf(JsonElement chain, DateTimeOffset at)
    {
        using var root = X509CertificateLoader.LoadCertificate(settings.Value.RootBytes);
        using var signer = Load(chain[0]);
        using var middle = Load(chain[1]);
        using var path = new X509Chain();
        path.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust; // not what this machine trusts
        path.ChainPolicy.CustomTrustStore.Add(root);
        path.ChainPolicy.ExtraStore.Add(middle);
        path.ChainPolicy.DisableCertificateDownloads = true; // a stranger's certificate can name any address
        path.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck; // Apple is asked about the purchase itself: README.md
        path.ChainPolicy.VerificationTime = at.UtcDateTime;
        var isGood = path.Build(signer);
        var found = path.ChainElements.Select(one => one.Certificate).ToArray();
        try
        {
            if (!isGood || found.Length != Certificates || !found[1].RawDataMemory.Span.SequenceEqual(middle.RawDataMemory.Span) || !found[2].RawDataMemory.Span.SequenceEqual(root.RawDataMemory.Span))
                throw new NotFromAppleException("its certificates do not lead to Apple's root, or were not good on that day");
            // Apple's root signs for much more than purchases.
            if (!Has(signer, AppleItself.SignerMark) || !Has(middle, AppleItself.MiddleMark)) throw new NotFromAppleException("its certificates are for something else");
        }
        finally
        {
            foreach (var one in found) one.Dispose();
        }
        var key = signer.GetECDsaPublicKey();
        if (key != null && AppleItself.IsP256(key)) return key;
        key?.Dispose();
        throw new NotFromAppleException("a key of another kind");
    }

    private static bool Has(X509Certificate2 certificate, string mark) => certificate.Extensions.Any(one => one.Oid?.Value == mark);

    private static X509Certificate2 Load(JsonElement text)
    {
        try
        {
            return X509CertificateLoader.LoadCertificate(text.GetBytesFromBase64());
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or CryptographicException)
        {
            throw new NotFromAppleException("a certificate cannot be read");
        }
    }

    private static JsonElement Parse(string part)
    {
        try
        {
            using var document = JsonDocument.Parse(Bytes(part), Strict);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new NotFromAppleException("a part of it cannot be read");
        }
    }

    private static byte[] Bytes(string part)
    {
        try
        {
            return Base64Url.DecodeFromChars(part);
        }
        catch (FormatException)
        {
            throw new NotFromAppleException("a part of it cannot be read");
        }
    }
}
