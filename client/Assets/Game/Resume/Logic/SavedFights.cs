using System;
using System.IO;
using System.Linq;
using Game.BattleView;

namespace Game.Resume
{
    /// <summary>The files of the taps, one for each fight, in a folder of their own. No player has more than one: the server has one open battle for him.</summary>
    public sealed class SavedFights
    {
        private const string Ending = ".taps";

        /// <summary>A fight can be ended for twenty minutes. The file of another player on this phone goes when it is older than this.</summary>
        public static readonly TimeSpan KeepsOthers = TimeSpan.FromDays(1);

        private readonly string _folder;
        private readonly Action<string> _report;
        private volatile TapWriter? _last;
        private string? _lastPath;

        /// <param name="folder">It belongs to the account and goes with it (BootFeature.Make).</param>
        public SavedFights(string folder, Action<string> report) => (_folder, _report) = (folder, report);

        /// <summary>For tests: a disk that is slow, or full.</summary>
        public Func<string, bool, Stream> OpenFile { get; set; } = (path, isNew) => new FileStream(path, isNew ? FileMode.Create : FileMode.Open, FileAccess.Write, FileShare.Read);

        public void Report(Exception e) => _report("the taps of a fight cannot be played: " + e.GetType().Name);

        /// <summary>The fight was left, and the disk is so slow that its writer has not let go of the file yet. Not every system refuses a second one, and two would break it.</summary>
        public bool IsHeld(FightName name) => _last is { IsDone: false } && _lastPath == PathOf(name.Player, name.Token);

        /// <summary>False: this phone has nothing of that fight. True without a fight: there is a file that nobody can use.</summary>
        /// <param name="isBusy">It cannot be read now. That says nothing about what is in it.</param>
        public bool TryRead(FightName name, out SavedFight? saved, out bool isBusy)
        {
            saved = null;
            isBusy = IsHeld(name);
            if (isBusy) return true;
            try
            {
                var path = PathOf(name.Player, name.Token);
                if (!File.Exists(path)) return false;
                saved = SavedFight.Read(File.ReadAllBytes(path));
                if (saved != null && !saved.Name.Equals(name)) saved = null;
            }
            catch (Exception e)
            {
                isBusy = true;
                _report("the taps of a fight cannot be read: " + e.GetType().Name);
            }
            return true;
        }

        /// <param name="saved">Null: the fight begins, and every older one of this player goes.</param>
        public FightRecorder Record(Fight fight, FightName name, SavedFight? saved) => new FightRecorder(fight, Writer(name, saved, fight.Hash));

        public TapWriter Writer(FightName name, SavedFight? saved, ulong startHash)
        {
            var path = PathOf(name.Player, name.Token);
            var writer = new TapWriter(isNew =>
            {
                if (isNew)
                {
                    Directory.CreateDirectory(_folder);
                    Sweep(name.Player, name.Token);
                }
                return OpenFile(path, isNew);
            }, () => File.Delete(path), name, saved, startHash, _report);
            _lastPath = path; // before _last: IsHeld is asked on another thread
            _last = writer;
            return writer;
        }

        /// <summary>The server knows how it ended.</summary>
        public void Forget(Guid player, Guid token) => Try(() => File.Delete(PathOf(player, token)));

        private void Sweep(Guid player, Guid token)
        {
            var (mine, now) = (player.ToString("N"), DateTime.UtcNow);
            foreach (var path in Directory.GetFiles(_folder).Where(p => p != PathOf(player, token)))
                if (Path.GetFileName(path).StartsWith(mine, StringComparison.Ordinal) || (now - File.GetLastWriteTimeUtc(path)).Duration() > KeepsOthers) Try(() => File.Delete(path));
        }

        private string PathOf(Guid player, Guid token) => Path.Combine(_folder, player.ToString("N") + "-" + token.ToString("N") + Ending);

        private void Try(Action act)
        {
            try { act(); }
            catch (DirectoryNotFoundException) { } // there never was one
            catch (Exception e) { _report("an old file of taps stays: " + e.GetType().Name); }
        }
    }
}
