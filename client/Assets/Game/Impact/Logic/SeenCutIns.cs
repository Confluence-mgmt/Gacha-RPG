using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    /// <summary>How the player wants his cut-ins. The names stand in the saved file.</summary>
    public enum CutInMode { Full, Short, Off }

    /// <summary>
    /// How often this player has seen each cut-in, and how he wants them, in one small file on this phone. A file that is not there or cannot
    /// be read is a new player's, and a phone that cannot write forgets it, no more.
    /// </summary>
    public sealed class SeenCutIns
    {
        private const string ModeKey = "mode", HalfKey = "halfAfterTen", TimesKey = "times";

        private readonly string? _file;
        private readonly Action<string> _report;
        private readonly Dictionary<(string Unit, ActionSlot Level), int> _times = new Dictionary<(string, ActionSlot), int>();
        private CutInMode _mode;
        private bool _halfAfterTen = true, _isNew;

        /// <param name="file">Null: nothing is kept.</param>
        public SeenCutIns(string? file, Action<string> report)
        {
            _file = file;
            _report = report;
            if (file == null) return;
            try
            {
                var there = File.Exists(file) ? file : file + ".new";
                if (!File.Exists(there)) return;
                var saved = JObject.Parse(File.ReadAllText(there));
                if ((saved[ModeKey] as JValue)?.Value is string mode && Array.IndexOf(Enum.GetNames(typeof(CutInMode)), mode) is var place && place >= 0) _mode = (CutInMode)place;
                if ((saved[HalfKey] as JValue)?.Value is bool half) _halfAfterTen = half;
                if (!(saved[TimesKey] is JObject times)) return;
                foreach (var one in times)
                    foreach (var level in new[] { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts })
                        if (one.Key.EndsWith("/" + level, StringComparison.Ordinal) && (one.Value as JValue)?.Value is long count && count > 0 && count < int.MaxValue)
                            _times[(one.Key.Substring(0, one.Key.Length - level.ToString().Length - 1), level)] = (int)count;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException) { report("could not read the cut-ins: " + e.GetType().Name); }
        }

        public CutInMode Mode { get => _mode; set => (_mode, _isNew) = (value, _isNew || value != _mode); }

        /// <summary>One that was seen ten times is short. Without it all stay as long as they are.</summary>
        public bool HalfAfterTen { get => _halfAfterTen; set => (_halfAfterTen, _isNew) = (value, _isNew || value != _halfAfterTen); }

        /// <summary>One more. How many it are with it.</summary>
        public int Count(string unit, ActionSlot level)
        {
            _times.TryGetValue((unit, level), out var before);
            _isNew = true;
            return _times[(unit, level)] = before + 1;
        }

        /// <summary>When the fight stands or is over, never while it runs.</summary>
        public void Save()
        {
            if (!_isNew || _file == null) return;
            var times = new JObject();
            foreach (var one in _times) times[one.Key.Unit + "/" + one.Key.Level] = one.Value;
            var file = new JObject { [ModeKey] = _mode.ToString(), [HalfKey] = _halfAfterTen, [TimesKey] = times };
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                // Under another name first, so that at every moment there is a whole one.
                File.WriteAllText(_file + ".new", file.ToString());
                File.Delete(_file);
                File.Move(_file + ".new", _file);
                _isNew = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("could not save the cut-ins: " + e.GetType().Name); }
        }
    }
}
