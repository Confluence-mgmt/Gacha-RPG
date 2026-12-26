using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;

namespace Game.SummonScreens
{
    /// <summary>A pull whose reveal the player has not seen to its end.</summary>
    public sealed class KeptPull
    {
        public KeptPull(Guid player, long atMs, PullRequest request)
        {
            Player = player;
            AtMs = atMs;
            Request = request;
        }

        public Guid Player { get; }

        /// <summary>By the clock of the server.</summary>
        public long AtMs { get; }
        public PullRequest Request { get; }

        /// <summary>The server has counted no pull since, so as far as anybody knows it never happened. Then the tab has no sign for it.</summary>
        public bool Rests { get; internal set; }
    }

    /// <summary>
    /// Remembers each pull on the phone from before it is sent until the player has seen what it brought: one small file each. The net
    /// code repeats a request until the server has it, but it throws the answer of an old one away. With the very same request the
    /// server gives its first answer again, so the same pull is shown, also after the app was closed in the middle.
    /// </summary>
    public sealed class PullMemory
    {
        /// <summary>The server knows an id for 7 days. A day less: after that a repeat might count as a new pull.</summary>
        public static readonly TimeSpan Longest = TimeSpan.FromDays(6);

        /// <summary>So long the net code itself may still send a request that never arrived (WaitingRequests.Longest and its ClockSlip).</summary>
        public static readonly TimeSpan MayStillArrive = TimeSpan.FromHours(25);

        private const string Format = "pull-2", Ending = ".pull";
        private readonly string _folder;
        private readonly Action<string> _report;
        private readonly Dictionary<Guid, KeptPull> _kept = new Dictionary<Guid, KeptPull>();

        public PullMemory(string folder, Action<string> report)
        {
            (_folder, _report) = (folder, report);
            Try("read", () =>
            {
                if (!Directory.Exists(_folder)) return;
                foreach (var file in Directory.GetFiles(_folder, "*" + Ending))
                    // Each for itself: one that cannot be read now stays, and does not hide the others.
                    Try("read", () =>
                    {
                        if (Parse(File.ReadAllBytes(file)) is { } pull) _kept[pull.Request.RequestId] = pull;
                        else File.Delete(file); // half written, or of an older app: it says nothing any more
                    });
            });
        }

        /// <summary>The oldest first.</summary>
        public IReadOnlyList<KeptPull> Of(Guid player) => _kept.Count == 0 ? Array.Empty<KeptPull>() : _kept.Values.Where(k => k.Player == player).OrderBy(k => k.AtMs).ToArray();

        /// <summary>Something that may have happened waits to be seen.</summary>
        public bool Any(Guid player)
        {
            foreach (var kept in _kept.Values)
                if (kept.Player == player && !kept.Rests) return true;
            return false;
        }

        /// <summary>Before it is sent. On a phone that is full it still lives as long as the app.</summary>
        public void Keep(KeptPull pull)
        {
            _kept[pull.Request.RequestId] = pull;
            Write(pull);
        }

        /// <summary>True when that is news.</summary>
        public bool LetRest(KeptPull pull, bool rests)
        {
            if (pull.Rests == rests || !_kept.ContainsKey(pull.Request.RequestId)) return false;
            pull.Rests = rests;
            Write(pull);
            return true;
        }

        private void Write(KeptPull pull) =>
            Try("write", () =>
            {
                Directory.CreateDirectory(_folder);
                var file = FileOf(pull.Request.RequestId);
                using (var whole = File.Create(file + ".new"))
                {
                    using var to = new BinaryWriter(whole);
                    to.Write(Format);
                    to.Write(pull.Player.ToByteArray());
                    to.Write(pull.AtMs);
                    to.Write(pull.Request.RequestId.ToByteArray());
                    to.Write(pull.Request.BannerId);
                    to.Write(pull.Request.Version);
                    to.Write(pull.Request.Multi);
                    to.Write(pull.Request.SeenPulls);
                    to.Write(pull.Rests);
                    to.Flush();
                    whole.Flush(true); // on the phone and not only on its way there: the battery may end now
                }
                if (File.Exists(file)) File.Delete(file);
                File.Move(file + ".new", file);
            });

        /// <summary>The player has seen it, or it never happened.</summary>
        public void Forget(Guid request)
        {
            if (_kept.Remove(request)) Try("delete", () => File.Delete(FileOf(request)));
        }

        private static KeptPull? Parse(byte[] file)
        {
            try
            {
                using var from = new BinaryReader(new MemoryStream(file));
                if (from.ReadString() != Format) return null;
                var player = new Guid(from.ReadBytes(16));
                var at = from.ReadInt64();
                var request = new PullRequest
                {
                    RequestId = new Guid(from.ReadBytes(16)),
                    BannerId = from.ReadString(),
                    Version = from.ReadString(),
                    Multi = from.ReadBoolean(),
                    SeenPulls = from.ReadInt32(),
                };
                return new KeptPull(player, at, request) { Rests = from.ReadBoolean() };
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { return null; }
        }

        private string FileOf(Guid request) => Path.Combine(_folder, request.ToString("N") + Ending);

        private void Try(string what, Action act)
        {
            try { act(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("summon: cannot " + what + " a kept pull: " + e.Message); }
        }
    }
}
