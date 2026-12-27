using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Game.Story
{
    /// <summary>
    /// What this phone knows of each player. One small file for each. When it cannot be read or written, the scenes come once more: nothing else hangs on it.
    /// </summary>
    public sealed class StoryMemory
    {
        private readonly string _folder;
        private readonly Func<Guid> _player;
        private readonly Action<string> _report;
        private readonly Dictionary<Guid, PlayerStory> _players = new Dictionary<Guid, PlayerStory>();

        /// <param name="folder">It belongs to the account and goes with it (AccountPlaces).</param>
        public StoryMemory(string folder, Func<Guid> player, Action<string> report) => (_folder, _player, _report) = (folder, player, report);

        /// <summary>Of the one who is signed in now. A scene keeps it from its opening: he has seen it, whoever is there at its end.</summary>
        public PlayerStory Mine()
        {
            var player = _player();
            if (!_players.TryGetValue(player, out var story)) _players[player] = story = new PlayerStory(Path.Combine(_folder, player.ToString("N") + ".txt"), _report);
            return story;
        }
    }

    /// <summary>The scenes that one player has seen, those that come after a fight he has not won yet, and whether he wants none.</summary>
    public sealed class PlayerStory
    {
        private const string All = "skip all", SeenIt = "seen ", Waiting = "waits ";

        private readonly string _file;
        private readonly Action<string> _report;
        private readonly HashSet<string> _lines = new HashSet<string>(StringComparer.Ordinal);

        internal PlayerStory(string file, Action<string> report)
        {
            (_file, _report) = (file, report);
            try
            {
                var there = File.Exists(file) ? file : NewFile; // the app ended between the two steps of Keep
                if (File.Exists(there)) _lines.UnionWith(File.ReadAllLines(there));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("the scenes that were seen cannot be read: " + e.GetType().Name); }
        }

        /// <summary>No scene comes by itself. He can still read them.</summary>
        public bool SkipsAll { get => _lines.Contains(All); set => Keep(All, value); }

        public bool Seen(string scene) => _lines.Contains(SeenIt + scene);

        /// <summary>He has seen it to its end, or skipped it.</summary>
        public void SetSeen(string scene)
        {
            _lines.Remove(Waiting + scene);
            Keep(SeenIt + scene, true);
        }

        /// <summary>It comes as soon as its stage is won.</summary>
        public bool Waits(string scene) => _lines.Contains(Waiting + scene);

        public void SetWaits(string scene, bool waits) => Keep(Waiting + scene, waits);

        private string NewFile => _file + ".new";

        private void Keep(string line, bool there)
        {
            if (!(there ? _lines.Add(line) : _lines.Remove(line))) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                // Under another name first, so that at every moment there is a whole one.
                File.WriteAllLines(NewFile, _lines.OrderBy(l => l, StringComparer.Ordinal));
                File.Delete(_file);
                File.Move(NewFile, _file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("a scene that was seen cannot be written down: " + e.GetType().Name); }
        }
    }
}
