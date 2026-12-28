using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Game.News
{
    /// <summary>
    /// What this phone has told one player already: the news that were read, and what was said to be open. A small file for each player, which goes
    /// with the account. One that is broken or not whole counts as none.
    /// </summary>
    public sealed class SeenNotes
    {
        private const string Whole = "whole";

        private readonly string _folder;
        private readonly Action<string> _report;
        private Guid _player;
        private HashSet<string> _read = new HashSet<string>(StringComparer.Ordinal);
        private HashSet<string>? _opened;

        public SeenNotes(string folder, Action<string> report) => (_folder, _report) = (folder, report);

        /// <summary>What was open when this phone last looked. Null: it has never looked for this player.</summary>
        public IReadOnlyCollection<string>? Opened(Guid player)
        {
            Of(player);
            return _opened;
        }

        public bool IsRead(Guid player, string news)
        {
            Of(player);
            return _read.Contains(news);
        }

        /// <param name="there">All news there are now. Marks of others are of no use any more: an id never comes again.</param>
        public void Read(Guid player, IEnumerable<string> news, IReadOnlyCollection<string> there)
        {
            Of(player);
            var read = new HashSet<string>(_read.Concat(news).Where(there.Contains), StringComparer.Ordinal);
            if (read.SetEquals(_read)) return;
            _read = read;
            Write();
        }

        /// <summary>True: it is on the disk. False: it could not be written, so the next start of the app will not know.</summary>
        public bool Open(Guid player, IEnumerable<string> what)
        {
            Of(player);
            _opened = new HashSet<string>((_opened ?? Enumerable.Empty<string>()).Concat(what), StringComparer.Ordinal);
            return Write();
        }

        /// <summary>The account is gone from this phone. The files go with it.</summary>
        public void Forget() => (_player, _read, _opened) = (Guid.Empty, new HashSet<string>(StringComparer.Ordinal), null);

        private string PathOf(Guid player) => Path.Combine(_folder, "seen-" + player.ToString("N") + ".txt");

        private void Of(Guid player)
        {
            if (_player == player) return;
            Forget();
            _player = player;
            Try(() =>
            {
                if (!File.Exists(PathOf(player))) return;
                var lines = File.ReadAllText(PathOf(player)).Split('\n');
                if (lines.Length != 3 || lines[2] != Whole) return;
                _read = new HashSet<string>(Words(lines[0]), StringComparer.Ordinal);
                if (lines[1] != "-") _opened = new HashSet<string>(Words(lines[1]), StringComparer.Ordinal);
            });
        }

        private static string[] Words(string line) => line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        private bool Write() => Try(() =>
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(PathOf(_player), string.Join("\n", string.Join(" ", _read), _opened == null ? "-" : string.Join(" ", _opened), Whole));
        });

        private bool Try(Action act)
        {
            try
            {
                act();
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _report("what was seen of the news: " + e.GetType().Name);
                return false;
            }
        }
    }
}
