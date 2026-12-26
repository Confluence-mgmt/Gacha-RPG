using System;
using System.Globalization;
using System.IO;
using Game.Contracts;

namespace Game.Boot
{
    public enum DeletionKind
    {
        /// <summary>It went out, and its answer never came.</summary>
        Asked,

        /// <summary>It was promised for a day, or went out for that day and nobody heard the answer.</summary>
        Promised,

        /// <summary>The server said that everything is gone.</summary>
        Done,

        /// <summary>No deletion of this phone: the login brought another account. It is there already, so this holds up no start, and is only said.</summary>
        Elsewhere,
    }

    /// <summary>What the phone knows about the deletion of the account.</summary>
    public sealed class DeletionNote
    {
        public DeletionNote(DeletionKind kind, Guid? player = null, long? endsAtMs = null, long leadMs = 0, long seenMs = 0) =>
            (Kind, Player, EndsAtMs, LeadMs, SeenMs) = (kind, player, endsAtMs, leadMs, seenMs);

        public DeletionKind Kind { get; }

        /// <summary>Whose account. Null when it is Done: nothing of it stays.</summary>
        public Guid? Player { get; }

        public long? EndsAtMs { get; }

        /// <summary>So far the server was ahead of the clock of the phone.</summary>
        public long LeadMs { get; }

        /// <summary>The time of the server when this was written. Earlier than that it can never be again.</summary>
        public long SeenMs { get; }
    }

    /// <summary>
    /// What the start of the app has to know from the time before: a deletion, and the age band. It also takes away what else on the
    /// phone belongs to the account when that is gone.
    /// </summary>
    public sealed class PhoneNotes
    {
        private const string Format = "deletion-2", DeletionFile = "deletion.txt", BandFile = "age-band.txt", AnewFile = "new-account.txt", Unfinished = ".new";

        private readonly string? _folder;
        private readonly Action<string> _report;
        private readonly string[] _ofTheAccount;
        private DeletionNote? _deletion;
        private PlayerAgeBand? _band;
        private bool _anew;

        /// <param name="folder">Null: it remembers only as long as the app runs.</param>
        /// <param name="ofTheAccount">Files and folders of other features that belong to the account and not to the phone.</param>
        public PhoneNotes(string? folder, Action<string> report, params string[] ofTheAccount)
        {
            (_folder, _report, _ofTheAccount) = (folder, report, ofTheAccount);
            if (Read(DeletionFile) is { } deletion) _deletion = Parse(deletion);
            _anew = Read(AnewFile) != null;
            // Any other word there is no band that came from the server.
            if (Read(BandFile) is { } band)
                foreach (PlayerAgeBand known in Enum.GetValues(typeof(PlayerAgeBand)))
                    if (known.ToString() == band) _band = known;
        }

        /// <summary>Null: none.</summary>
        public DeletionNote? Deletion
        {
            get => _deletion;
            set
            {
                _deletion = value;
                Write(DeletionFile, value == null ? null : string.Join("\n", Format, value.Kind, value.Player,
                    value.EndsAtMs?.ToString(CultureInfo.InvariantCulture), value.LeadMs.ToString(CultureInfo.InvariantCulture), value.SeenMs.ToString(CultureInfo.InvariantCulture)));
            }
        }

        /// <summary>
        /// The band that the server gave, never the date. Null: this phone knows of no answer. It goes along with the first answer of
        /// another account on this phone, such as after the key was lost, and can only make that one younger.
        /// </summary>
        public PlayerAgeBand? Band
        {
            get => _band;
            set
            {
                if (_band == value) return;
                _band = value;
                Write(BandFile, value?.ToString());
            }
        }

        /// <summary>The key to the old account is lost and the player chose a new one. From before the new key is made until the first login with it is complete.</summary>
        public bool Anew
        {
            get => _anew;
            set
            {
                if (_anew == value) return;
                _anew = value;
                Write(AnewFile, value ? "yes" : null);
            }
        }

        /// <summary>The account is gone, and what belonged to it goes too.</summary>
        /// <param name="band">False: the band stays. Only a deletion takes it away, else a lost key would be a way to another age.</param>
        /// <returns>False: something is still there. Try again.</returns>
        public bool ForgetAccount(bool band = true)
        {
            if (band) Band = null;
            var all = true;
            foreach (var place in _ofTheAccount)
                all &= Try(() =>
                {
                    if (Directory.Exists(place)) Directory.Delete(place, true);
                    else if (File.Exists(place)) File.Delete(place);
                });
            return all;
        }

        /// <summary>One that nobody can read was still a deletion: because of it nobody is signed in before the player says so.</summary>
        private static DeletionNote Parse(string text)
        {
            var lines = text.Split('\n');
            if (lines.Length != 6 || lines[0] != Format || !Enum.TryParse<DeletionKind>(lines[1], out var kind)) return new DeletionNote(DeletionKind.Asked);
            return new DeletionNote(kind, Guid.TryParse(lines[2], out var player) ? player : (Guid?)null,
                Number(lines[3]), Number(lines[4]) ?? 0, Number(lines[5]) ?? 0);

            static long? Number(string line) => long.TryParse(line, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : (long?)null;
        }

        /// <summary>The app may have ended between the two steps of Write: then the new one is there under its other name only.</summary>
        private string? Read(string name)
        {
            if (_folder == null) return null;
            string? text = null;
            Try(() =>
            {
                var file = Path.Combine(_folder, name);
                if (!File.Exists(file)) file += Unfinished;
                if (!File.Exists(file)) return;
                text = ""; // it is there, also when the phone does not give it out now
                text = File.ReadAllText(file);
            });
            return text;
        }

        private void Write(string name, string? text)
        {
            if (_folder == null) return;
            var file = Path.Combine(_folder, name);
            Try(() =>
            {
                Directory.CreateDirectory(_folder);
                if (text != null)
                {
                    // On the phone and not only on its way there: the app may end now.
                    using var whole = new FileStream(file + Unfinished, FileMode.Create);
                    var bytes = System.Text.Encoding.UTF8.GetBytes(text);
                    whole.Write(bytes, 0, bytes.Length);
                    whole.Flush(true);
                }
                else File.Delete(file + Unfinished);
                File.Delete(file);
                if (text != null) File.Move(file + Unfinished, file);
            });
        }

        private bool Try(Action act)
        {
            try
            {
                act();
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _report("the notes of the start: " + e.GetType().Name);
                return false;
            }
        }
    }
}
