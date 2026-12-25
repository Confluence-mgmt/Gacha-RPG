using System.Buffers;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Game.Contracts;
using Grpc.Core;
using MagicOnion.Serialization;
using MagicOnion.Serialization.MessagePack;
using MessagePack;

namespace Game.Server.Hosting;

/// <summary>How messages are read and written.</summary>
public sealed class Wire : IMagicOnionSerializerProvider
{
    /// <summary>What the app sends is not trusted: this guards against bytes made to be slow or deep.</summary>
    public static readonly MessagePackSerializerOptions Options =
        MessagePackSerializerOptions.Standard.WithSecurity(MessagePackSecurity.UntrustedData);

    private static readonly IMagicOnionSerializerProvider Inner = MessagePackMagicOnionSerializerProvider.Default.WithOptions(Options);
    private static readonly ConditionalWeakTable<IChangeRequest, byte[]> Received = [];

    public IMagicOnionSerializer Create(MethodType type, MethodInfo? method) => new Serializer(Inner.Create(type, method));

    /// <summary>
    /// SHA-256 of the bytes that came in. Not of the request as we understand it: that would change when a request class gets
    /// a new key, and a repeat from an older app would no longer be known.
    /// </summary>
    public static byte[] ReceivedHash(IChangeRequest request) => Received.TryGetValue(request, out var hash)
        ? hash
        : throw new InvalidOperationException("Give the change the request object that came in, not a copy.");

    private sealed class Serializer(IMagicOnionSerializer inner) : IMagicOnionSerializer
    {
        public void Serialize<T>(IBufferWriter<byte> writer, in T? value) => inner.Serialize(writer, value);

        public T Deserialize<T>(in ReadOnlySequence<byte> bytes)
        {
            try
            {
                var message = inner.Deserialize<T>(bytes);
                if (message is null) throw new MessagePackSerializationException("nothing in it");
                if (message is IChangeRequest request) Received.Add(request, SHA256.HashData(bytes.ToArray()));
                return message;
            }
            catch (Exception e) when (e is MessagePackSerializationException or EndOfStreamException)
            {
                // This runs before the filters of a call. gRPC turns an RpcException into the answer, without an error in the log.
                throw new RpcException(new Status(StatusCode.InvalidArgument, ErrorCodes.BadRequest));
            }
        }
    }
}
