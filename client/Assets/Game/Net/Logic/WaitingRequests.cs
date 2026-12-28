using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;
using Grpc.Core;

namespace Game.Net
{
    /// <summary>A request that changes something and has no answer yet. The bytes are what was sent the first time.</summary>
    public sealed class WaitingRequest
    {
        public WaitingRequest(Guid id, Guid player, string call, byte[] bytes, long firstSentMs)
        {
            Id = id;
            Player = player;
            Call = call;
            Bytes = bytes;
            FirstSentMs = firstSentMs;
        }

        public Guid Id { get; }
        public Guid Player { get; }

        /// <summary>Such as "/IDailyService/Open".</summary>
        public string Call { get; }

        public byte[] Bytes { get; }

        /// <summary>By the phone's clock, in milliseconds since 1970, UTC.</summary>
        public long FirstSentMs { get; }
    }

    /// <summary>
    /// Keeps each request on the phone until its answer is there, one file each, so that also a crash or an empty battery between
    /// question and answer loses nothing. The rules are those of server/README.md, "What the app must do".
    /// </summary>
    public sealed class WaitingRequests
    {
        /// <summary>The server knows an id for 7 days. After that a repeat would count as new.</summary>
        public static readonly TimeSpan Longest = TimeSpan.FromDays(1);

        /// <summary>
        /// So far a clock may go back between two tries of a running app and nothing is lost: phones set theirs right all the time, by
        /// seconds. It is safe: a repeat goes out at most this much later than after a day, and the server knows the id for 7. What lies in
        /// a file since the app last ran has no such leave, nobody knows how long that was.
        /// </summary>
        public static readonly TimeSpan ClockSlip = TimeSpan.FromMinutes(10);

        /// <summary>
        /// The answer to the age question waits until the server has it: however old it is, in a newer version of the app too, and also
        /// for another account on this phone. Else closing the app would be a way to another date. A late repeat does no harm: the
        /// server knows for good whether an account has answered.
        /// </summary>
        public const string AgeCall = "/IPrivacyService/AnswerAge";

        private const string Format = "waiting-1";
        private const string Ending = ".request", Gone = ".gone";

        private readonly string _folder;
        private readonly string _appVersion;
        private readonly Func<long> _nowMs;
        private readonly Action<string> _report;
        private readonly Action<string> _remove;
        private readonly HashSet<string> _held = new HashSet<string>();
        private readonly Dictionary<Guid, WaitingRequest> _waiting = new Dictionary<Guid, WaitingRequest>();

        /// <param name="remove">For tests: a phone that does not let go of a file.</param>
        public WaitingRequests(string folder, string appVersion, Func<long> nowMs, Action<string> report, Action<string>? remove = null)
        {
            _folder = folder;
            _appVersion = appVersion;
            _nowMs = nowMs;
            _report = report;
            _remove = remove ?? File.Delete;
            Try("read", () =>
            {
                if (!Directory.Exists(_folder)) return;
                foreach (var file in Directory.GetFiles(_folder))
                {
                    if (file.EndsWith(Gone, StringComparison.Ordinal)) continue;
                    if (File.Exists(file + Gone))
                    {
                        TakeAway(file); // it is over, and only the phone did not let go of it
                        continue;
                    }
                    var request = file.EndsWith(Ending, StringComparison.Ordinal) ? Read(file) : null;
                    if (request != null) _waiting[request.Id] = request;
                    else Try("remove", () => _remove(file));
                }
            });
        }

        /// <summary>Call it before the first try. With an id that waits already it gives back that one: only its bytes may be sent.</summary>
        /// <param name="onPhone">False: only as long as the app runs, for what may not lie on the phone.</param>
        public WaitingRequest Keep(Guid id, Guid player, string call, byte[] bytes, bool onPhone = true)
        {
            if (id == Guid.Empty) throw new ArgumentException(call + " has no request id");
            if (_waiting.TryGetValue(id, out var known))
            {
                if (known.Call != call || !known.Bytes.AsSpan().SequenceEqual(bytes))
                    throw new InvalidOperationException(call + ": a new request needs a new request id");
                var now = _nowMs();
                if (known.Call == AgeCall || !IsTooOld(known.FirstSentMs, Math.Max(now, Math.Min(known.FirstSentMs, now + (long)ClockSlip.TotalMilliseconds)))) return known;
                // The same words as the server's, because the same follows: drop it and ask for the state again.
                Done(known);
                throw new RpcException(new Status(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused));
            }
            var request = new WaitingRequest(id, player, call, bytes, _nowMs());
            _waiting.Add(id, request);
            // A full phone must not stop the game: then it waits only as long as the app runs.
            if (onPhone) Try("keep", () => Write(request));
            return request;
        }

        /// <summary>The answer to the age question that the server has not got yet, or null.</summary>
        public WaitingRequest? Age => _waiting.Values.FirstOrDefault(r => r.Call == AgeCall);

        /// <summary>There is an answer, whatever it says.</summary>
        public void Done(WaitingRequest request)
        {
            _waiting.Remove(request.Id);
            TakeAway(PathOf(request.Id));
        }

        /// <summary>A file that the phone does not let go of gets a mark beside it, and by that no later start sends it. False: not even the mark could be written.</summary>
        private bool TakeAway(string file)
        {
            var mark = file + Gone;
            Try("remove", () => _remove(file));
            if (File.Exists(file)) Try("mark", () => File.WriteAllText(mark, ""));
            else if (File.Exists(mark)) Try("remove", () => File.Delete(mark)); // only after the file: a mark alone does no harm
            var isOver = !File.Exists(file) || File.Exists(mark);
            if (isOver) _held.Remove(file);
            else _held.Add(file);
            return isOver;
        }

        /// <summary>Everything, whoever's it is: the account is gone.</summary>
        /// <param name="butAge">Nobody is sure of that: the answer to the age question stays.</param>
        /// <returns>False: something still lies there as if it waited, and the next start would send it. Try again.</returns>
        public bool Drop(bool butAge = false)
        {
            foreach (var request in _waiting.Values.ToArray())
                if (!butAge || request.Call != AgeCall) Done(request);
            foreach (var file in _held.ToArray()) TakeAway(file);
            return _held.Count == 0;
        }

        /// <summary>What to send again for this player, the oldest first. What may not be sent any more is dropped here.</summary>
        public IReadOnlyList<WaitingRequest> For(Guid player)
        {
            foreach (var request in _waiting.Values.ToArray())
                if (request.Call != AgeCall && (request.Player != player || IsTooOld(request.FirstSentMs, _nowMs()))) Done(request);
            return _waiting.Values.OrderBy(r => r.FirstSentMs).ToArray();
        }

        /// <summary>From the future counts as too old: somebody turned the clock back, so nobody knows how old it is.</summary>
        public static bool IsTooOld(long firstSentMs, long nowMs) =>
            nowMs < firstSentMs || nowMs - firstSentMs > (long)Longest.TotalMilliseconds;

        private string PathOf(Guid id) => Path.Combine(_folder, id.ToString("N") + Ending);

        private void Write(WaitingRequest request)
        {
            Directory.CreateDirectory(_folder);
            var path = PathOf(request.Id);
            // Under another name first: what has the right name is whole.
            using (var file = new FileStream(path + ".new", FileMode.Create))
            {
                using var writer = new BinaryWriter(file);
                writer.Write(Format);
                writer.Write(_appVersion);
                writer.Write(request.Id.ToByteArray());
                writer.Write(request.Player.ToByteArray());
                writer.Write(request.FirstSentMs);
                writer.Write(request.Call);
                writer.Write(request.Bytes.Length);
                writer.Write(request.Bytes);
                writer.Flush();
                file.Flush(true);
            }
            File.Move(path + ".new", path);
        }

        /// <summary>Null: broken, or from another version of the app, whose bytes the server may read differently. The answer to the age question is tried all the same.</summary>
        private WaitingRequest? Read(string path)
        {
            try
            {
                using var file = File.OpenRead(path);
                using var reader = new BinaryReader(file);
                if (reader.ReadString() != Format) return null;
                var version = reader.ReadString();
                var id = new Guid(reader.ReadBytes(16));
                var player = new Guid(reader.ReadBytes(16));
                var sent = reader.ReadInt64();
                var call = reader.ReadString();
                var length = reader.ReadInt32();
                return (version == _appVersion || call == AgeCall) && length == file.Length - file.Position && length >= 0
                    ? new WaitingRequest(id, player, call, reader.ReadBytes(length), sent)
                    : null;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { return null; }
        }

        private void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report($"could not {what} a waiting request: {e.GetType().Name}"); }
        }
    }
}
