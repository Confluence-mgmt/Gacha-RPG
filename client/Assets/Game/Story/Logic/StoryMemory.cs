using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Game.Story
{
    /// <summary>
    /// What this phone knows of each player: the scenes he has seen, those that come after a fight he has not won yet, and whether he wants none. One small file for each
    /// player. When it cannot be read or written, the scenes come once more: nothing else hangs on it.
    /// </summary>
    public sealed class StoryMemory
    {
        private const string All = "skip all", SeenIt = "seen ", Waiting = "waits ";

        private readonly string _folder;
        private readonly Func<Guid> _player;
        private readonly Action<string> _report;
        private HashSet<string> _lines = new HashSet<string>(StringComparer.Ordinal);
        private Guid? _whose;

        /// <param name="folder">It belongs to the account and goes with it (AccountPlaces).</param>
        public StoryMemory(string folder, Func<Guid> player, Action<string> report) => (_folder, _player, _report) = (folder, player, report);

        /// <summary>No scene comes by itself. He can still read them.</summary>
        public bool SkipsAll { get => Mine().Contains(All); set => Keep(All, value); }

        public bool Seen(string scene) => Mine().Contains(SeenIt + scene);

        /// <summary>He has seen it to its end, or skipped it.</summary>
        public void SetSeen(string scene)
        {
            Mine().Remove(Waiting + scene);
            Keep(SeenIt + scene, true);
        }

        /// <summary>It comes as soon as its stage is won.</summary>
        public bool Waits(string scene) => Mine().Contains(Waiting + scene);

        public void SetWaits(string scene, bool waits) => Keep(Waiting + scene, waits);

        private HashSet<string> Mine()
        {
            var player = _player();
            if (_whose == player) return _lines;
            (_whose, _lines) = (player, new HashSet<string>(StringComparer.Ordinal));
            var file = PathOf(player);
            try
            {
                var there = File.Exists(file) ? file : file + ".new"; // the app ended between the two steps of Keep
                if (File.Exists(there)) _lines.UnionWith(File.ReadAllLines(there));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("the scenes that were seen cannot be read: " + e.GetType().Name); }
            return _lines;
        }

        private void Keep(string line, bool there)
        {
            if (!(there ? Mine().Add(line) : Mine().Remove(line))) return;
            var file = PathOf(_whose!.Value);
            try
            {
                Directory.CreateDirectory(_folder);
                // Under another name first, so that at every moment there is a whole one.
                File.WriteAllLines(file + ".new", _lines.OrderBy(l => l, StringComparer.Ordinal));
                File.Delete(file);
                File.Move(file + ".new", file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("a scene that was seen cannot be written down: " + e.GetType().Name); }
        }

        private string PathOf(Guid player) => Path.Combine(_folder, player.ToString("N") + ".txt");
    }
}
