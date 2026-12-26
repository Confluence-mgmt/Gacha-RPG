using System;
using System.IO;
using System.Threading.Tasks;

namespace Game.HandOver
{
    /// <summary>
    /// Gives a file to the player: it is written into the private folder, the phone's own window asks where to put it, and as soon as
    /// that is over, however it ends, the folder is gone. Make one at the start of the app: what an app that was ended left behind goes
    /// then. One file at a time. From the main thread.
    /// </summary>
    public sealed class FileHandOver
    {
        private readonly IPhoneWindow _phone;
        private readonly Func<Guid?> _player;
        private readonly Action<string> _report;
        private bool _open;
        private Guid? _whose;
        private TaskCompletionSource<WindowSays>? _end;

        /// <param name="player">Who is signed in. Null: nobody.</param>
        /// <param name="report">For the log: what went wrong, never what is in the file.</param>
        public FileHandOver(IPhoneWindow phone, Func<Guid?> player, Action<string> report)
        {
            (_phone, _player, _report) = (phone, player, report);
            // Android ended the app while the player chose, and is just writing the file without us. It takes it away itself, and then we look again.
            _open = phone.Says == WindowSays.Open;
            if (!_open) Sweep();
        }

        /// <summary>Whoever is signed in now. Remember it before the file is loaded, and say it in GiveAsync.</summary>
        public Guid? Player => _player();

        public bool IsOpen => _open;

        /// <summary>
        /// Never throws. Kept: the player has it. Cancelled also when somebody else is signed in by now, or when a window is open or a file is written already.
        /// </summary>
        /// <param name="name">What the player sees, without a folder.</param>
        /// <param name="whose">Whose data it is.</param>
        public Task<WindowSays> GiveAsync(string name, byte[] content, Guid? whose)
        {
            // The phone may still write the file of the player before into a slow place. It would take ours away with it.
            if (_open || _phone.Says == WindowSays.Open || _player() != whose) return Task.FromResult(WindowSays.Cancelled);
            try
            {
                Sweep();
                Directory.CreateDirectory(_phone.Folder);
                var file = Path.Combine(_phone.Folder, Path.GetFileName(name));
                File.WriteAllBytes(file, content);
                _phone.Open(file);
            }
            catch (Exception e)
            {
                _report("hand over: " + e.GetType().Name);
                Sweep();
                return Task.FromResult(e is IOException ? WindowSays.NoRoom : WindowSays.Failed);
            }
            (_open, _whose, _end) = (true, whose, new TaskCompletionSource<WindowSays>());
            return _end.Task;
        }

        /// <summary>With every picture, in every scene.</summary>
        public void Tick()
        {
            if (!_open) return;
            var says = _phone.Says;
            // Without an end it is the one from before the start: whose it was is forgotten with the app.
            if (says == WindowSays.Open && _end != null && _player() != _whose)
            {
                _phone.Close();
                says = WindowSays.Cancelled;
            }
            if (says == WindowSays.Open) return;
            Sweep();
            var end = _end;
            (_open, _whose, _end) = (false, null, null);
            end?.SetResult(says == WindowSays.Nothing ? WindowSays.Cancelled : says);
        }

        /// <summary>What does not go now goes at the next file or the next start.</summary>
        private void Sweep()
        {
            try { if (Directory.Exists(_phone.Folder)) Directory.Delete(_phone.Folder, true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("hand over: a file stays for now, " + e.GetType().Name); }
        }
    }
}
