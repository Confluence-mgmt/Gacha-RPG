using MessagePack;

namespace Game.Server.Hosting;

public static class Wire
{
    /// <summary>What the app sends is not trusted: this guards against bytes made to be slow or deep.</summary>
    public static readonly MessagePackSerializerOptions Options =
        MessagePackSerializerOptions.Standard.WithSecurity(MessagePackSecurity.UntrustedData);
}
