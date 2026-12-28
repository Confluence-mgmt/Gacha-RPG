using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Game.Purchases
{
    public enum WaitStep
    {
        /// <summary>The server has not answered yet whether it holds the start.</summary>
        Unsaid = 0,
        /// <summary>It waits at the server too, and that knows when it ends.</summary>
        Held = 1,
        /// <summary>The start was over by then. The store may still take the money, so the app alone keeps the pack closed until the time is over.</summary>
        OnlyHere = 2,
    }

    /// <summary>A purchase that was begun on this phone and waits for cash or for a parent.</summary>
    public sealed class WaitNote
    {
        public WaitNote(Guid player, string offer, Guid purchaseId, long untilMs) => (Player, Offer, PurchaseId, UntilMs) = (player, offer, purchaseId, untilMs);

        public Guid Player { get; }
        public string Offer { get; }
        public Guid PurchaseId { get; }

        /// <summary>By the clock of the server.</summary>
        public long UntilMs { get; set; }

        public WaitStep Step { get; set; }

        /// <summary>For SayPurchaseWaits. The same until an answer came, so that a repeat hears when the waiting began.</summary>
        public Guid SayId { get; set; } = Guid.NewGuid();

        /// <summary>Which question to the server was the last before this step. An answer to an older one says nothing about it.</summary>
        internal int After { get; set; }
    }

    /// <summary>
    /// What the phone keeps about purchases: only which pack waits, and until when, because the server does not say the time and Apple says nothing at all when
    /// a parent declines. Our purchase id has no meaning. No token, no signature, no country. Written as Boot's PhoneNotes writes.
    /// </summary>
    public sealed class WaitNotes
    {
        private const string Format = "waits-1", FileName = "waits", Unfinished = ".new";

        private readonly string _folder;
        private readonly Action<string> _report;
        private readonly List<WaitNote> _all = new List<WaitNote>();

        /// <param name="folder">It belongs to the account and goes with it (AccountPlaces).</param>
        public WaitNotes(string folder, Action<string> report)
        {
            (_folder, _report) = (folder, report);
            Load();
        }

        /// <summary>From the phone, for whoever signs in now: with a deleted account its notes are gone there, and so they go here.</summary>
        public void Load()
        {
            _all.Clear();
            Try(() =>
            {
                var file = Path.Combine(_folder, FileName);
                if (!File.Exists(file)) file += Unfinished; // the app ended between the two steps of Save
                if (!File.Exists(file)) return;
                var lines = File.ReadAllText(file).Split('\n');
                if (lines[0] != Format) return;
                _all.AddRange(lines.Skip(1).Select(Read).Where(n => n != null)!);
            });
        }

        public IEnumerable<WaitNote> Of(Guid player) => _all.Where(n => n.Player == player).ToArray();

        public WaitNote? Find(Guid player, string offer) => _all.FirstOrDefault(n => n.Player == player && n.Offer == offer);

        public bool Has(WaitNote note) => _all.Contains(note);

        public void Add(WaitNote note)
        {
            _all.RemoveAll(n => n.Player == note.Player && n.Offer == note.Offer);
            _all.Add(note);
            Save();
        }

        public void Remove(Predicate<WaitNote> which)
        {
            if (_all.RemoveAll(which) > 0) Save();
        }

        public void Save() => Try(() =>
        {
            Directory.CreateDirectory(_folder);
            var file = Path.Combine(_folder, FileName);
            using (var whole = new FileStream(file + Unfinished, FileMode.Create))
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(string.Join("\n", _all.Select(Line).Prepend(Format)));
                whole.Write(bytes, 0, bytes.Length);
                whole.Flush(true);
            }
            File.Delete(file);
            File.Move(file + Unfinished, file);
        });

        private static string Line(WaitNote n) => string.Join(" ", n.Player.ToString("N"), n.Offer, n.PurchaseId.ToString("N"), n.SayId.ToString("N"), n.UntilMs.ToString(CultureInfo.InvariantCulture), (int)n.Step);

        private static WaitNote? Read(string line)
        {
            var words = line.Split(' ');
            return words.Length == 6 && Guid.TryParse(words[0], out var player) && Guid.TryParse(words[2], out var id) && Guid.TryParse(words[3], out var say)
                && long.TryParse(words[4], NumberStyles.None, CultureInfo.InvariantCulture, out var until) && int.TryParse(words[5], NumberStyles.None, CultureInfo.InvariantCulture, out var step) && step <= 2
                ? new WaitNote(player, words[1], id, until) { SayId = say, Step = (WaitStep)step }
                : null;
        }

        /// <summary>A full phone stops nothing: then the notes live as long as the app runs.</summary>
        private void Try(Action act)
        {
            try { act(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("the notes about waiting purchases: " + e.GetType().Name); }
        }
    }
}
