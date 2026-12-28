using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;

namespace Game.Net
{
    /// <summary>The key to one account, and what a player needs to recognise it. Never show or log Secret.</summary>
    public sealed class PhoneKey
    {
        public PhoneKey(byte[] secret, Guid player, int tag = 0, string name = "", long asideAtMs = 0) => (Secret, Player, Tag, Name, AsideAtMs) = (secret, player, tag, name, asideAtMs);

        internal byte[] Secret { get; }

        /// <summary>Set aside: whose it is. The key in use: whom it has to open after a switch that is not through yet, else empty.</summary>
        public Guid Player { get; }

        /// <summary>As in AccountCard. 0: not known.</summary>
        public int Tag { get; }

        public string Name { get; }

        /// <summary>By the time of the server, in milliseconds since 1970, UTC.</summary>
        public long AsideAtMs { get; }
    }

    /// <summary>
    /// A new key that lies on the phone before the server hears of it. For a switch it has all that the same request needs, because only that
    /// one may be repeated when the app ended before the answer.
    /// </summary>
    public sealed class NextKey
    {
        public NextKey(byte[] secret, Guid player = default, Guid requestId = default, Guid choiceId = default, PlayerAgeBand? phoneSays = null, int tag = 0, string name = "") =>
            (Secret, Player, RequestId, ChoiceId, PhoneSays, Tag, Name) = (secret, player, requestId, choiceId, phoneSays, tag, name);

        public byte[] Secret { get; }

        /// <summary>Who wants to switch. Empty: nobody plays here yet, and it is for a sign-in on a new phone.</summary>
        public Guid Player { get; }

        public Guid RequestId { get; }
        public Guid ChoiceId { get; }
        public PlayerAgeBand? PhoneSays { get; }

        /// <summary>Of Player, for when that account is set aside.</summary>
        public int Tag { get; }

        public string Name { get; }

        public ChoiceGoOnRequest Request() => new ChoiceGoOnRequest { RequestId = RequestId, ChoiceId = ChoiceId, DeviceSecret = Secret, PhoneSays = PhoneSays };
    }

    /// <summary>
    /// All keys of this phone in one piece, because the secure storage changes one piece in one step: so no crash can leave a key in neither
    /// place. A phone that never switched has only the 32 bytes of its one key, as before.
    /// </summary>
    internal sealed class KeyRing
    {
        private const int Mark = 0x3152474B; // "KGR1"
        private const int LongestName = 40;

        public KeyRing(PhoneKey? current, NextKey? next = null, IReadOnlyList<PhoneKey>? aside = null) => (Current, Next, Aside) = (current, next, aside ?? Array.Empty<PhoneKey>());

        /// <summary>Null: nobody plays here yet, and only Next lies there.</summary>
        public PhoneKey? Current { get; }

        public NextKey? Next { get; }

        /// <summary>The newest last.</summary>
        public IReadOnlyList<PhoneKey> Aside { get; }

        public byte[] Write()
        {
            if (Current is { } only && only.Player == Guid.Empty && Next == null && Aside.Count == 0) return only.Secret;
            using var bytes = new MemoryStream();
            using var writer = new BinaryWriter(bytes);
            writer.Write(Mark);
            writer.Write(Current != null);
            if (Current != null) Write(writer, Current);
            writer.Write(Next != null);
            if (Next != null)
            {
                writer.Write(Next.Secret);
                foreach (var id in new[] { Next.Player, Next.RequestId, Next.ChoiceId }) writer.Write(id.ToByteArray());
                writer.Write((sbyte)(Next.PhoneSays is { } band ? (int)band : -1));
                writer.Write(Next.Tag);
                writer.Write(Short(Next.Name));
            }
            writer.Write((byte)Aside.Count);
            foreach (var key in Aside) Write(writer, key);
            writer.Flush();
            return bytes.ToArray();
        }

        /// <summary>Null: these are no keys of ours, or not all of them.</summary>
        public static KeyRing? Read(byte[]? bytes)
        {
            if (bytes == null) return null;
            if (bytes.Length == DeviceAccount.SecretBytes) return new KeyRing(new PhoneKey(bytes, Guid.Empty));
            try
            {
                using var reader = new BinaryReader(new MemoryStream(bytes));
                if (reader.ReadInt32() != Mark) return null;
                var current = reader.ReadBoolean() ? ReadKey(reader) : null;
                NextKey? next = null;
                if (reader.ReadBoolean())
                {
                    var (secret, player, request, choice, band) = (Bytes(reader, DeviceAccount.SecretBytes), Id(reader), Id(reader), Id(reader), reader.ReadSByte());
                    next = new NextKey(secret, player, request, choice, band < 0 ? (PlayerAgeBand?)null : (PlayerAgeBand)band, reader.ReadInt32(), reader.ReadString());
                }
                var aside = new PhoneKey[reader.ReadByte()];
                for (var i = 0; i < aside.Length; i++) aside[i] = ReadKey(reader);
                return reader.BaseStream.Position == bytes.Length ? new KeyRing(current, next, aside) : null;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { return null; }
        }

        private static void Write(BinaryWriter writer, PhoneKey key)
        {
            writer.Write(key.Secret);
            writer.Write(key.Player.ToByteArray());
            writer.Write(key.Tag);
            writer.Write(Short(key.Name));
            writer.Write(key.AsideAtMs);
        }

        private static PhoneKey ReadKey(BinaryReader reader) => new PhoneKey(Bytes(reader, DeviceAccount.SecretBytes), Id(reader), reader.ReadInt32(), reader.ReadString(), reader.ReadInt64());

        private static Guid Id(BinaryReader reader) => new Guid(Bytes(reader, 16));

        private static byte[] Bytes(BinaryReader reader, int count) => reader.ReadBytes(count) is var bytes && bytes.Length == count ? bytes : throw new EndOfStreamException();

        /// <summary>The storage of the phone is for small things.</summary>
        private static string Short(string name) => name.Length <= LongestName ? name : name.Substring(0, char.IsHighSurrogate(name[LongestName - 1]) ? LongestName - 1 : LongestName);
    }
}
