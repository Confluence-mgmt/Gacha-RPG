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

        /// <summary>So long the net code itself may still send a request that never arrived (WaitingRequests.Longest).</summary>
        public static readonly TimeSpan MayStillArrive = TimeSpan.FromDays(1);

        private const string Format = "pull-1", Ending = ".pull";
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
                    if (Read(file) is { } pull) _kept[pull.Request.RequestId] = pull;
                    else File.Delete(file); // half written, or of an older app: it says nothing any more
            });
        }

        /// <summary>The oldest first.</summary>
        public IReadOnlyList<KeptPull> Of(Guid player) => _kept.Count == 0 ? Array.Empty<KeptPull>() : _kept.Values.Where(k => k.Player == player).OrderBy(k => k.AtMs).ToArray();

        public bool Any(Guid player)
        {
            foreach (var kept in _kept.Values)
                if (kept.Player == player) return true;
            return false;
        }

        /// <summary>Before it is sent. On a phone that is full it still lives as long as the app.</summary>
        public void Keep(KeptPull pull)
        {
            _kept[pull.Request.RequestId] = pull;
            Try("write", () =>
            {
                Directory.CreateDirectory(_folder);
                var file = FileOf(pull.Request.RequestId);
                using (var to = new BinaryWriter(File.Create(file + ".new")))
                {
                    to.Write(Format);
                    to.Write(pull.Player.ToByteArray());
                    to.Write(pull.AtMs);
                    to.Write(pull.Request.RequestId.ToByteArray());
                    to.Write(pull.Request.BannerId);
                    to.Write(pull.Request.Version);
                    to.Write(pull.Request.Multi);
                    to.Write(pull.Request.SeenPulls);
                }
                if (File.Exists(file)) File.Delete(file);
                File.Move(file + ".new", file);
            });
        }

        /// <summary>The player has seen it, or it never happened.</summary>
        public void Forget(Guid request)
        {
            if (_kept.Remove(request)) Try("delete", () => File.Delete(FileOf(request)));
        }

        private static KeptPull? Read(string file)
        {
            try
            {
                using var from = new BinaryReader(File.OpenRead(file));
                if (from.ReadString() != Format) return null;
                var player = new Guid(from.ReadBytes(16));
                var at = from.ReadInt64();
                return new KeptPull(player, at, new PullRequest
                {
                    RequestId = new Guid(from.ReadBytes(16)),
                    BannerId = from.ReadString(),
                    Version = from.ReadString(),
                    Multi = from.ReadBoolean(),
                    SeenPulls = from.ReadInt32(),
                });
            }
            catch (Exception e) when (e is EndOfStreamException || e is ArgumentException || e is FormatException) { return null; }
        }

        private string FileOf(Guid request) => Path.Combine(_folder, request.ToString("N") + Ending);

        private void Try(string what, Action act)
        {
            try { act(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("summon: cannot " + what + " a kept pull: " + e.Message); }
        }
    }
}
