using System;
using System.Collections.Generic;
using System.IO;
using Game.Contracts;
using Game.Sim;

namespace Game.Resume
{
    /// <summary>Which fight a file belongs to. If one word of it is another one, the taps in there are not for this fight, or not for this app.</summary>
    public sealed class FightName : IEquatable<FightName>
    {
        public FightName(Guid player, BattleInfo battle, string appVersion) : this(player, battle.Token, appVersion, battle.ConfigHash, battle.StartHash) { }

        public FightName(Guid player, Guid token, string appVersion, string configHash, ulong startHash) =>
            (Player, Token, AppVersion, ConfigHash, StartHash) = (player, token, appVersion, configHash, startHash);

        public Guid Player { get; }
        public Guid Token { get; }
        public string AppVersion { get; }
        public string ConfigHash { get; }

        /// <summary>BattleFingerprint of all that went into the fight, the seed too.</summary>
        public ulong StartHash { get; }

        public bool Equals(FightName? other) => other != null
            && (Player, Token, AppVersion, ConfigHash, StartHash).Equals((other.Player, other.Token, other.AppVersion, other.ConfigHash, other.StartHash));

        public override bool Equals(object? obj) => Equals(obj as FightName);
        public override int GetHashCode() => Token.GetHashCode();
    }

    /// <summary>The fight had come this far, and this was its hash there.</summary>
    public readonly struct Mark
    {
        public Mark(int tick, ulong hash, int taps) => (Tick, Hash, Taps) = (tick, hash, taps);

        public int Tick { get; }
        public ulong Hash { get; }

        /// <summary>So many taps of the list were played by then.</summary>
        public int Taps { get; }
    }

    /// <summary>
    /// What a file of taps holds. It begins with the name of the fight, then a mark follows a mark, each with the taps since the one before.
    /// Each block says how long it is, and ends with a sum over itself and all blocks before it. So a file that was cut in a block, changed or put together from
    /// two is found out. One that ends after a whole block is a fight that was closed there.
    /// </summary>
    public sealed class SavedFight
    {
        public const string Format = "taps-1";
        public const int Head = 4, Foot = 8, TapSize = 20, MarkSize = 16;

        private SavedFight(FightName name, List<Mark> marks, List<BattleInput> taps, ulong sum, long length) => (Name, Marks, Taps, Sum, Length) = (name, marks, taps, sum, length);

        public FightName Name { get; }

        /// <summary>At least one: the start.</summary>
        public IReadOnlyList<Mark> Marks { get; }
        public IReadOnlyList<BattleInput> Taps { get; }

        /// <summary>The next block goes on from here.</summary>
        public ulong Sum { get; }
        public long Length { get; }

        /// <summary>Null: it is broken, cut in the middle, or something else.</summary>
        public static SavedFight? Read(byte[] file)
        {
            try
            {
                using var reader = new BinaryReader(new MemoryStream(file));
                FightName? name = null;
                var marks = new List<Mark>();
                var taps = new List<BattleInput>();
                ulong sum = 0;
                for (var at = 0; at < file.Length;)
                {
                    reader.BaseStream.Position = at;
                    var length = reader.ReadInt32();
                    if (length <= 0 || length > file.Length - at - Head - Foot) return null;
                    sum = Add(sum, file, at, Head + length);
                    var next = at + Head + length + Foot;
                    if (name == null) name = ReadName(reader);
                    else if (!ReadMark(reader, length, marks, taps)) return null;
                    if (name == null || reader.BaseStream.Position != next - Foot || reader.ReadUInt64() != sum) return null;
                    at = next;
                }
                return name == null || marks.Count == 0 ? null : new SavedFight(name, marks, taps, sum, file.Length);
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { return null; } // no text, or it ends too early
        }

        /// <summary>The name, and the mark of the start: a fight always has both, or it did not begin here.</summary>
        public static byte[] Begin(FightName name, ulong startHash, ref ulong sum)
        {
            var head = Write(name, ref sum);
            var start = new byte[SizeOf(0)];
            Write(start, 0, startHash, Array.Empty<BattleInput>(), 0, ref sum);
            var both = new byte[head.Length + start.Length];
            head.CopyTo(both, 0);
            start.CopyTo(both, head.Length);
            return both;
        }

        private static byte[] Write(FightName name, ref ulong sum)
        {
            using var block = new MemoryStream();
            using var writer = new BinaryWriter(block);
            writer.Write(0);
            writer.Write(Format);
            writer.Write(name.Player.ToByteArray());
            writer.Write(name.Token.ToByteArray());
            writer.Write(name.AppVersion);
            writer.Write(name.ConfigHash);
            writer.Write(name.StartHash);
            writer.Write(0L);
            writer.Flush();
            var bytes = block.ToArray();
            Close(bytes, bytes.Length, ref sum);
            return bytes;
        }

        public static int SizeOf(int taps) => Head + MarkSize + taps * TapSize + Foot;

        /// <summary>One mark with its taps, at the beginning of a buffer that is large enough. It returns how long it is.</summary>
        public static int Write(byte[] into, int tick, ulong hash, BattleInput[] taps, int count, ref ulong sum)
        {
            var at = Head;
            Put(into, ref at, tick);
            Put(into, ref at, unchecked((int)hash));
            Put(into, ref at, unchecked((int)(hash >> 32)));
            Put(into, ref at, count);
            for (var i = 0; i < count; i++)
            {
                Put(into, ref at, taps[i].Tick);
                Put(into, ref at, taps[i].PlayerSlot);
                Put(into, ref at, taps[i].UnitSlot);
                Put(into, ref at, (int)taps[i].Action);
                Put(into, ref at, taps[i].TargetSlot);
            }
            Close(into, at + Foot, ref sum);
            return at + Foot;
        }

        private static void Close(byte[] block, int length, ref ulong sum)
        {
            var at = 0;
            Put(block, ref at, length - Head - Foot);
            sum = Add(sum, block, 0, length - Foot);
            at = length - Foot;
            Put(block, ref at, unchecked((int)sum));
            Put(block, ref at, unchecked((int)(sum >> 32)));
        }

        private static FightName? ReadName(BinaryReader reader) => reader.ReadString() != Format ? null
            : new FightName(new Guid(reader.ReadBytes(16)), new Guid(reader.ReadBytes(16)), reader.ReadString(), reader.ReadString(), reader.ReadUInt64());

        private static bool ReadMark(BinaryReader reader, int length, List<Mark> marks, List<BattleInput> taps)
        {
            var (tick, hash, count) = (reader.ReadInt32(), reader.ReadUInt64(), reader.ReadInt32());
            if (count < 0 || length != MarkSize + (long)count * TapSize) return false;
            var before = marks.Count == 0 ? -1 : marks[marks.Count - 1].Tick;
            if (marks.Count == 0 ? tick != 0 || count != 0 : tick <= before) return false;
            for (var i = 0; i < count; i++)
            {
                var tap = new BattleInput(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), (InputAction)reader.ReadInt32(), reader.ReadInt32());
                if (tap.Tick <= before || tap.Tick > tick || taps.Count > 0 && tap.Tick < taps[taps.Count - 1].Tick) return false;
                taps.Add(tap);
            }
            marks.Add(new Mark(tick, hash, taps.Count));
            return true;
        }

        private static void Put(byte[] into, ref int at, int value)
        {
            for (var i = 0; i < 4; i++) into[at++] = unchecked((byte)(value >> (8 * i)));
        }

        /// <summary>FNV-1a. It finds accidents; a cheat is the server's business.</summary>
        private static ulong Add(ulong sum, byte[] bytes, int from, int count)
        {
            unchecked
            {
                sum ^= 14695981039346656037UL;
                for (var i = from; i < from + count; i++) sum = (sum ^ bytes[i]) * 1099511628211UL;
                return sum;
            }
        }
    }
}
