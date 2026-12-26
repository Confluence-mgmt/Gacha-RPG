using System;
using System.Buffers;
using Grpc.Core;

namespace Game.Net
{
    /// <summary>Writes and reads a message outside of gRPC, so that the bytes can be kept and sent again just as they are.</summary>
    internal static class MessageBytes
    {
        /// <summary>For calls whose messages are bytes already.</summary>
        public static readonly Marshaller<byte[]> AsTheyAre = Marshallers.Create(bytes => bytes, bytes => bytes);

        public static byte[] Write<T>(Marshaller<T> marshaller, T message)
        {
            var context = new Writing();
            marshaller.ContextualSerializer(message, context);
            return context.Bytes ?? throw new InvalidOperationException("the message was not finished");
        }

        public static T Read<T>(Marshaller<T> marshaller, byte[] bytes) => marshaller.ContextualDeserializer(new Reading(bytes));

        private sealed class Writing : SerializationContext
        {
            private readonly ArrayBufferWriter<byte> _buffer = new ArrayBufferWriter<byte>();

            public byte[]? Bytes { get; private set; }

            public override void Complete(byte[] payload) => Bytes = payload;

            public override void Complete() => Bytes = _buffer.WrittenSpan.ToArray();

            public override IBufferWriter<byte> GetBufferWriter() => _buffer;

            public override void SetPayloadLength(int payloadLength)
            {
                // Only a hint of how much room it takes.
            }
        }

        private sealed class Reading : DeserializationContext
        {
            private readonly byte[] _bytes;

            public Reading(byte[] bytes) => _bytes = bytes;

            public override int PayloadLength => _bytes.Length;

            public override byte[] PayloadAsNewBuffer() => (byte[])_bytes.Clone();

            public override ReadOnlySequence<byte> PayloadAsReadOnlySequence() => new ReadOnlySequence<byte>(_bytes);
        }
    }
}
