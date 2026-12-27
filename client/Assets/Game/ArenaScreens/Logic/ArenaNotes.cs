using System;
using System.Collections.Generic;
using System.IO;
using Game.App;
using Game.Contracts;
using MessagePack;

namespace Game.ArenaScreens
{
    /// <summary>
    /// What this phone knows of the Arena for each player: the last answer, a fight that ran out and is not told yet, and on the disk the two
    /// requests whose answer nobody may miss. WaitingRequests sends them again after a new start too, but nobody reads those answers: here
    /// they are asked for once more, with the same id.
    /// </summary>
    public sealed class ArenaNotes
    {
        private const string Format = "arena-1";

        private readonly string? _folder;
        private readonly Action<string> _report;
        private readonly Dictionary<Guid, Notes> _players = new Dictionary<Guid, Notes>();

        /// <param name="folder">That of the taps. SavedFights sweeps it, and it goes with the account. Null: only as long as the app runs.</param>
        public ArenaNotes(string? folder, Action<string> report) => (_folder, _report) = (folder, report);

        public ArenaInfo? Info
        {
            get => Mine.Info;
            set => Mine.Info = value;
        }

        /// <summary>The end that has no answer yet.</summary>
        public ArenaEnd? End
        {
            get => Mine.End;
            set
            {
                Mine.End = value;
                if (value == null) Remove("end");
                else Write("end", writer =>
                {
                    writer.Write(value.UntilMs);
                    Bytes(writer, MessagePackSerializer.Serialize(value.Info));
                    Bytes(writer, MessagePackSerializer.Serialize(value.Request));
                });
            }
        }

        private Notes Mine
        {
            get
            {
                if (_players.TryGetValue(SignIn.Player, out var notes)) return notes;
                _players[SignIn.Player] = notes = new Notes();
                Read("ask", reader => notes.Ask = new OpenArenaRequest { RequestId = new Guid(reader.ReadBytes(16)) });
                Read("end", reader =>
                {
                    var until = reader.ReadInt64();
                    notes.End = new ArenaEnd(MessagePackSerializer.Deserialize<ArenaFightInfo>(Bytes(reader)), until, MessagePackSerializer.Deserialize<FinishArenaRequest>(Bytes(reader)));
                });
                return notes;
            }
        }

        /// <summary>The question that opens the Arena. It settles what waited, so it is the same one until its answer is there.</summary>
        /// <param name="isOld">It went out before. Its answer can say how it was then, so ask once more after it.</param>
        public OpenArenaRequest Ask(out bool isOld)
        {
            var mine = Mine;
            isOld = mine.Ask != null;
            if (mine.Ask != null) return mine.Ask;
            var ask = mine.Ask = new OpenArenaRequest { RequestId = Guid.NewGuid() };
            // The one before stays on the disk until the player has read what it brought.
            if (mine.Expired == null) Write("ask", writer => writer.Write(ask.RequestId.ToByteArray()));
            return ask;
        }

        /// <summary>It has its answer, or can have none any more.</summary>
        public void Answered(ArenaExpired? expired = null)
        {
            var mine = Mine;
            mine.Ask = null;
            if (expired != null) mine.Expired = expired;
            if (mine.Expired == null) Remove("ask");
        }

        /// <summary>A fight that ran out, for the player to read once. An answer to something else can bring it too.</summary>
        public void Take(ArenaExpired expired) => Mine.Expired = expired;

        public ArenaExpired? TakeExpired()
        {
            var expired = Mine.Expired;
            if (expired == null) return null;
            Mine.Expired = null;
            Remove("ask");
            return expired;
        }

        private static void Bytes(BinaryWriter writer, byte[] bytes)
        {
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

        private static byte[] Bytes(BinaryReader reader)
        {
            var count = reader.ReadInt32();
            var bytes = count < 0 ? Array.Empty<byte>() : reader.ReadBytes(count);
            return bytes.Length == count ? bytes : throw new FormatException("not whole");
        }

        private string? PathOf(string what) => _folder == null ? null : Path.Combine(_folder, what + "-" + SignIn.Player.ToString("N"));

        private void Write(string what, Action<BinaryWriter> write) => Try("keep", what, path =>
        {
            Directory.CreateDirectory(_folder!);
            using var memory = new MemoryStream();
            using var writer = new BinaryWriter(memory);
            writer.Write(Format);
            write(writer);
            writer.Write(Format); // whole up to here
            File.WriteAllBytes(path, memory.ToArray());
        });

        /// <summary>One that is broken counts as none.</summary>
        private void Read(string what, Action<BinaryReader> read) => Try("read", what, path =>
        {
            if (!File.Exists(path)) return;
            var bytes = File.ReadAllBytes(path);
            using (var reader = new BinaryReader(new MemoryStream(bytes)))
            {
                reader.BaseStream.Position = Math.Max(0, bytes.Length - Format.Length - 1);
                if (reader.ReadString() != Format) return;
                reader.BaseStream.Position = 0;
                if (reader.ReadString() == Format) read(reader);
            }
        });

        private void Remove(string what) => Try("remove", what, path =>
        {
            if (File.Exists(path)) File.Delete(path);
        });

        /// <summary>A full phone must not stop the game: then it is kept only as long as the app runs.</summary>
        private void Try(string how, string what, Action<string> act)
        {
            if (!(PathOf(what) is { } path)) return;
            try { act(path); }
            catch (Exception e) { _report($"could not {how} the {what} of the Arena: {e.GetType().Name}"); }
        }

        private sealed class Notes
        {
            public ArenaInfo? Info;
            public ArenaExpired? Expired;
            public OpenArenaRequest? Ask;
            public ArenaEnd? End;
        }
    }
}
