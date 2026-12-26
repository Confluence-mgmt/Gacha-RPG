using System;
using System.Globalization;
using System.IO;

namespace Game.BattleOverlay
{
    /// <summary>
    /// How fast the player watches his fights, in one small file on this phone: one number. A file that is not there or cannot be read is
    /// the first speed, and a phone that cannot write forgets it, no more.
    /// </summary>
    public sealed class SavedSpeed
    {
        private readonly string _file;
        private readonly Action<string> _report;
        private int _speed;

        public SavedSpeed(string file, Action<string> report)
        {
            _file = file;
            _report = report;
            try
            {
                var there = File.Exists(file) ? file : NewFile;
                if (File.Exists(there) && int.TryParse(File.ReadAllText(there).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var speed)) _speed = speed;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { report("could not read the speed: " + e.GetType().Name); }
        }

        /// <summary>0: none yet. A new one is written at once, a finger presses that button seldom.</summary>
        public int Speed
        {
            get => _speed;
            set
            {
                if (_speed == value) return;
                _speed = value;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                    // Under another name first, so that at every moment there is a whole one.
                    File.WriteAllText(NewFile, value.ToString(CultureInfo.InvariantCulture));
                    File.Delete(_file);
                    File.Move(NewFile, _file);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("could not save the speed: " + e.GetType().Name); }
            }
        }

        private string NewFile => _file + ".new";
    }
}
