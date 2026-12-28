using System;
using System.Collections.Generic;
using System.IO;
using Game.App;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    /// <summary>How the player wants his cut-ins. The names stand in the saved file.</summary>
    public enum CutInMode { Full, Short, Off }

    /// <summary>
    /// How often this player has seen each cut-in, and how he wants them, in two small files on this phone. The counts belong to the account
    /// and go with it, how he wants them stays. A file that is not there or cannot be read is a new player's, and a phone that cannot write
    /// forgets it, no more.
    /// </summary>
    public sealed class SeenCutIns
    {
        private const string ModeKey = "mode", HalfKey = "halfAfterTen";

        private readonly string? _file, _timesFile;
        private readonly Action<string> _report;
        private readonly Dictionary<(string Unit, ActionSlot Level), int> _times = new Dictionary<(string, ActionSlot), int>();
        private CutInMode _mode;
        private bool _halfAfterTen = true, _isNew, _isCounted;

        /// <param name="file">For how he wants them. The counts lie beside it, in the folder cut-ins, which Boot takes away with the account. Null: nothing is kept.</param>
        public SeenCutIns(string? file, Action<string> report)
        {
            _file = file;
            _report = report;
            if (file == null) return;
            _timesFile = Path.Combine(Path.GetDirectoryName(file)!, "cut-ins", "times.json");
            AccountPlaces.AddMemory("Impact", ForgetTimes);
            if (Read(file) is { } saved)
            {
                if ((saved[ModeKey] as JValue)?.Value is string mode && Array.IndexOf(Enum.GetNames(typeof(CutInMode)), mode) is var place && place >= 0) _mode = (CutInMode)place;
                if ((saved[HalfKey] as JValue)?.Value is bool half) _halfAfterTen = half;
                // An app from before kept the counts here, where Boot does not take them away.
                _isNew = saved["times"] != null;
                Save();
            }
            if (!(Read(_timesFile) is { } times)) return;
            foreach (var one in times)
                foreach (var level in new[] { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts })
                    if (one.Key.EndsWith("/" + level, StringComparison.Ordinal) && (one.Value as JValue)?.Value is long count && count > 0 && count < int.MaxValue)
                        _times[(one.Key.Substring(0, one.Key.Length - level.ToString().Length - 1), level)] = (int)count;
        }

        public CutInMode Mode { get => _mode; set => (_mode, _isNew) = (value, _isNew || value != _mode); }

        /// <summary>One that was seen ten times is short. Without it all stay as long as they are.</summary>
        public bool HalfAfterTen { get => _halfAfterTen; set => (_halfAfterTen, _isNew) = (value, _isNew || value != _halfAfterTen); }

        /// <summary>One more. How many it are with it.</summary>
        public int Count(string unit, ActionSlot level)
        {
            _times.TryGetValue((unit, level), out var before);
            _isCounted = true;
            return _times[(unit, level)] = before + 1;
        }

        /// <summary>The account is gone. What was not saved yet must not come back with the next Save.</summary>
        private void ForgetTimes()
        {
            _times.Clear();
            _isCounted = false;
        }

        /// <summary>When the fight stands or is over, never while it runs.</summary>
        public void Save()
        {
            if (_isNew && _file != null) _isNew = !Write(_file, new JObject { [ModeKey] = _mode.ToString(), [HalfKey] = _halfAfterTen });
            if (!_isCounted || _timesFile == null) return;
            var times = new JObject();
            foreach (var one in _times) times[one.Key.Unit + "/" + one.Key.Level] = one.Value;
            _isCounted = !Write(_timesFile, times);
        }

        private JObject? Read(string file)
        {
            try
            {
                var there = File.Exists(file) ? file : file + ".new";
                return File.Exists(there) ? JObject.Parse(File.ReadAllText(there)) : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                _report("could not read the cut-ins: " + e.GetType().Name);
                return null;
            }
        }

        private bool Write(string file, JObject what)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                // Under another name first, so that at every moment there is a whole one.
                File.WriteAllText(file + ".new", what.ToString());
                File.Delete(file);
                File.Move(file + ".new", file);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _report("could not save the cut-ins: " + e.GetType().Name);
                return false;
            }
        }
    }
}
