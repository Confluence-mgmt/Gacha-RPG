using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Game.FirstSession
{
    /// <summary>What this phone knows of the first session of each player, one small file for each. Where a player stands says the server, never this.</summary>
    public sealed class SessionMemory
    {
        private readonly string _folder;
        private readonly Func<Guid> _player;
        private readonly Action<string> _report;
        private readonly Dictionary<Guid, PlayerSession> _players = new Dictionary<Guid, PlayerSession>();

        /// <param name="folder">It belongs to the account and goes with it (AccountPlaces).</param>
        public SessionMemory(string folder, Func<Guid> player, Action<string> report) => (_folder, _player, _report) = (folder, player, report);

        /// <summary>Of the one who is signed in now.</summary>
        public PlayerSession Mine()
        {
            var player = _player();
            if (!_players.TryGetValue(player, out var mine)) _players[player] = mine = new PlayerSession(Path.Combine(_folder, player.ToString("N") + ".txt"), _report);
            return mine;
        }
    }

    /// <summary>When it cannot be read, the worst is that something is shown once more. When it cannot be written, it lives as long as the app.</summary>
    public sealed class PlayerSession
    {
        private const string Through = "through", Won = "opening", Roll = "roll ", Gear = "gear ", Auto = "auto";

        private readonly string _file;
        private readonly Action<string> _report;
        private readonly HashSet<string> _lines = new HashSet<string>(StringComparer.Ordinal);

        internal PlayerSession(string file, Action<string> report)
        {
            (_file, _report) = (file, report);
            try
            {
                var there = File.Exists(file) ? file : NewFile; // the app ended between the two steps of Keep
                if (File.Exists(there)) _lines.UnionWith(File.ReadAllLines(there));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("the first session cannot be read: " + e.GetType().Name); }
        }

        /// <summary>The whole session is over: Home needs not wait for the server to say so. It never begins again.</summary>
        public bool IsThrough => _lines.Contains(Through);

        /// <summary>The first fight is over, and the server may not know it yet.</summary>
        public bool OpeningWasWon => _lines.Contains(Won);

        /// <summary>He has read what Auto does.</summary>
        public bool KnowsAuto => _lines.Contains(Auto);
        public void HasReadAuto() => Keep(Auto);

        /// <summary>It was opened since the app runs. Not kept: who closed the app in it finds it begin again.</summary>
        public bool OpeningHasBegun { get; set; }

        /// <summary>He has asked to go to his first hero at once: then the scene before it does not come either. Not kept.</summary>
        public bool SkipsStory { get; set; }

        /// <summary>FreeSummonInfo.Roll of the last draw that was seen to its end. 0: none.</summary>
        public int SeenRoll => (int)Last(Roll);

        /// <summary>The newest item for which the glowing button has led to Auto equip. 0: never. For the same one it does so once.</summary>
        public long SeenGear => Last(Gear);

        private long Last(string what) => _lines.Where(l => l.StartsWith(what, StringComparison.Ordinal)).Select(l => long.TryParse(l.Substring(what.Length), out var number) ? number : 0).DefaultIfEmpty(0).Max();

        public void IsOver() => Keep(Through);
        public void OpeningIsOver() => Keep(Won);

        public void HasSeen(int roll)
        {
            if (roll > SeenRoll) KeepLast(Roll, roll);
        }

        public void HasSeenGear(long item)
        {
            if (item > SeenGear) KeepLast(Gear, item);
        }

        private void KeepLast(string what, long number)
        {
            _lines.RemoveWhere(l => l.StartsWith(what, StringComparison.Ordinal));
            Keep(what + number.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private string NewFile => _file + ".new";

        private void Keep(string line)
        {
            if (!_lines.Add(line)) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                // Under another name first, so that at every moment there is a whole one.
                File.WriteAllLines(NewFile, _lines.OrderBy(l => l, StringComparer.Ordinal));
                File.Delete(_file);
                File.Move(NewFile, _file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("the first session cannot be written down: " + e.GetType().Name); }
        }
    }
}
