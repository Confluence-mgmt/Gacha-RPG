using System;
using System.Globalization;
using System.IO;

namespace Game.MoveAccount
{
    /// <summary>
    /// On how many days this account was played on this phone, and whether the player was told once that it is only here. One small file, which goes with the
    /// account.
    /// </summary>
    public sealed class PlayDays
    {
        /// <summary>Whoever comes back on a third day likes the game. Before that nobody is asked for anything.</summary>
        public const int Some = 3;

        private readonly string _file;
        private readonly Action<string> _report;
        private int _days = -1;
        private long _last;
        private bool _told;

        public PlayDays(string folder, Action<string> report) => (_file, _report) = (Path.Combine(folder, "days.txt"), report);

        /// <summary>The player is here, by the time of the server.</summary>
        public void Here(long nowMs)
        {
            Read();
            var day = nowMs / 86_400_000;
            if (day == _last) return;
            (_days, _last) = (_days + 1, day);
            Write();
        }

        /// <summary>Some days are over, and it was not said yet.</summary>
        public bool IsTime
        {
            get
            {
                Read();
                return !_told && _days >= Some;
            }
        }

        /// <summary>Before the player sees it: better never than twice.</summary>
        public void Told()
        {
            Read();
            _told = true;
            Write();
        }

        /// <summary>The account is gone from this phone. The file goes with it.</summary>
        public void Forget() => (_days, _last, _told) = (-1, 0, false);

        private void Read()
        {
            if (_days >= 0) return;
            _days = 0;
            Try(() =>
            {
                var parts = File.Exists(_file) ? File.ReadAllText(_file).Split(' ') : Array.Empty<string>();
                if (parts.Length != 3 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var days) || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var last)) return;
                (_days, _last, _told) = (days, last, parts[2] == "told");
            });
        }

        private void Write() => Try(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, string.Join(" ", _days.ToString(CultureInfo.InvariantCulture), _last.ToString(CultureInfo.InvariantCulture), _told ? "told" : "not"));
        });

        private void Try(Action act)
        {
            try { act(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("the days of play: " + e.GetType().Name); }
        }
    }
}
