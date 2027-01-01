using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Comfort
{
    /// <summary>No smaller one: Normal is already the smallest that everybody can read. The names stand in the saved file.</summary>
    public enum TextSize
    {
        Normal,
        Large,
        VeryLarge,
    }

    /// <summary>
    /// What the player set for eyes, ears and battery (spec 14.4), in one small file on this phone. Read it from
    /// GameComfort.Settings, on the main thread. Setting a value counts at once, tells everybody in Changed, and is saved soon after.
    /// Nothing that is wrong with the file stops the app: a value that cannot be read is its default.
    /// </summary>
    public sealed class ComfortSettings
    {
        /// <summary>So long nothing may change before the file is written: a slider changes with every frame.</summary>
        public const float RestSeconds = 0.5f;

        public const int LoudestVolume = 100;

        private readonly string _file;
        private readonly Action<string> _report;

        private TextSize _textSize = TextSize.Normal;
        private bool _reducedFlashes;
        private bool _reducedShake;
        private bool _elementShapes;
        private bool _batterySaver;
        private int _musicVolume = LoudestVolume;
        private int _effectsVolume = LoudestVolume;
        private int _voiceVolume = LoudestVolume;
        private bool _vibration = true;
        private bool _largeSoundBuffer;

        private bool _unsaved;
        private float _untilSave;

        public ComfortSettings(string file, Action<string> report)
        {
            _file = file;
            _report = report;
            Load();
        }

        /// <summary>After each change of a value, never for the same value again. Read what you need anew. Let go of it when you are destroyed.</summary>
        public event Action? Changed;

        public TextSize TextSize
        {
            get => _textSize;
            set => Set(ref _textSize, Enum.IsDefined(typeof(TextSize), value) ? value : throw new ArgumentOutOfRangeException(nameof(value)));
        }

        /// <summary>Every text's size times this.</summary>
        public float TextScale => _textSize switch { TextSize.Large => 1.15f, TextSize.VeryLarge => 1.3f, _ => 1f };

        public bool ReducedFlashes { get => _reducedFlashes; set => Set(ref _reducedFlashes, value); }

        public bool ReducedShake { get => _reducedShake; set => Set(ref _reducedShake, value); }

        /// <summary>Show each element by a shape of its own too, not by its color alone.</summary>
        public bool ElementShapes { get => _elementShapes; set => Set(ref _elementShapes, value); }

        /// <summary>30 frames instead of 60. GameComfort takes care of it, nobody else has to.</summary>
        public bool BatterySaver { get => _batterySaver; set => Set(ref _batterySaver, value); }

        /// <summary>0 is silent, 100 the loudest. More or less than that is cut off, for all three.</summary>
        public int MusicVolume { get => _musicVolume; set => Set(ref _musicVolume, Volume(value)); }

        public int EffectsVolume { get => _effectsVolume; set => Set(ref _effectsVolume, Volume(value)); }

        public int VoiceVolume { get => _voiceVolume; set => Set(ref _voiceVolume, Volume(value)); }

        /// <summary>The phone shakes at a few great moments (Feels). Off: never.</summary>
        public bool Vibration { get => _vibration; set => Set(ref _vibration, value); }

        /// <summary>For a phone on which the sound crackles: it then comes a hundredth of a second later. GameComfort takes care of it (SoundDelay).</summary>
        public bool LargeSoundBuffer { get => _largeSoundBuffer; set => Set(ref _largeSoundBuffer, value); }

        /// <summary>Called with every frame.</summary>
        public void Tick(float seconds)
        {
            if (_untilSave <= 0) return;
            _untilSave -= seconds;
            if (_untilSave <= 0) Save();
        }

        /// <summary>Now, if there is something new. If the phone refuses, it stays new, and the next call tries again.</summary>
        public void Save()
        {
            _untilSave = 0;
            if (!_unsaved) return;
            var file = new JObject
            {
                ["textSize"] = _textSize.ToString(),
                ["reducedFlashes"] = _reducedFlashes,
                ["reducedShake"] = _reducedShake,
                ["elementShapes"] = _elementShapes,
                ["batterySaver"] = _batterySaver,
                ["musicVolume"] = _musicVolume,
                ["effectsVolume"] = _effectsVolume,
                ["voiceVolume"] = _voiceVolume,
                ["vibration"] = _vibration,
                ["largeSoundBuffer"] = _largeSoundBuffer,
            };
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                // Under another name first, so that at every moment there is a whole one: Load knows both names.
                using (var stream = new FileStream(NewFile, FileMode.Create))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(file.ToString());
                    writer.Flush();
                    stream.Flush(true);
                }
                File.Delete(_file);
                File.Move(NewFile, _file);
                _unsaved = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("could not save: " + e.GetType().Name); }
        }

        private string NewFile => _file + ".new";

        private void Load()
        {
            JObject file;
            try
            {
                var there = File.Exists(_file) || Directory.Exists(_file) ? _file : NewFile;
                if (there == NewFile && !File.Exists(there)) return;
                file = JObject.Parse(File.ReadAllText(there));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                _report("could not read, so everything is as new: " + e.GetType().Name);
                return;
            }
            // By its exact name: Enum.TryParse would also take "7" and "Normal, Large".
            Read(file, "textSize", ref _textSize, v => v is string s && Enum.GetNames(typeof(TextSize)).Contains(s) ? (TextSize)Enum.Parse(typeof(TextSize), s) : (TextSize?)null);
            Read(file, "reducedFlashes", ref _reducedFlashes, Switch);
            Read(file, "reducedShake", ref _reducedShake, Switch);
            Read(file, "elementShapes", ref _elementShapes, Switch);
            Read(file, "batterySaver", ref _batterySaver, Switch);
            Read(file, "musicVolume", ref _musicVolume, Percent);
            Read(file, "effectsVolume", ref _effectsVolume, Percent);
            Read(file, "voiceVolume", ref _voiceVolume, Percent);
            Read(file, "vibration", ref _vibration, Switch);
            Read(file, "largeSoundBuffer", ref _largeSoundBuffer, Switch);
        }

        private static bool? Switch(object? value) => value as bool?;

        private static int? Percent(object? value) => value is long n && n >= 0 && n <= LoudestVolume ? (int)n : (int?)null;

        /// <summary>Missing is fine: an older app did not know it. Wrong is worth a line in the log. Both leave the default.</summary>
        private void Read<T>(JObject file, string name, ref T setting, Func<object?, T?> understand) where T : struct
        {
            if (!file.TryGetValue(name, StringComparison.Ordinal, out var token)) return;
            var value = understand((token as JValue)?.Value);
            if (value.HasValue) setting = value.Value;
            else _report($"'{name}' cannot be read, so it is as new");
        }

        private static int Volume(int value) => Math.Clamp(value, 0, LoudestVolume);

        private void Set<T>(ref T setting, T value) where T : struct
        {
            if (setting.Equals(value)) return;
            setting = value;
            _unsaved = true;
            _untilSave = RestSeconds;
            // One broken listener must not take the others with it.
            foreach (var listener in Changed?.GetInvocationList() ?? Array.Empty<Delegate>())
            {
                try { ((Action)listener)(); }
                catch (Exception e) { _report("somebody who watches is broken: " + e); }
            }
        }
    }
}
