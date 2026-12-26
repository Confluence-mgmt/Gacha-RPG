using System;
using System.Collections.Generic;
using Game.Comfort;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>Sound, letters, flashes and battery. They belong to this phone, so nothing goes to the server, and each counts at once.</summary>
    public sealed class OptionsPage : MenuPage
    {
        private const string Volume = "Volume/", Letters = "Letters/", Switch = "Switch/";

        /// <summary>Those of this phone. Set in MenuPagesFeature, by a test in the test.</summary>
        public static Func<ComfortSettings>? Settings { get; set; }

        private static readonly (string Id, Func<ComfortSettings, int> Get, Action<ComfortSettings, int> Set)[] Volumes =
        {
            ("music", s => s.MusicVolume, (s, v) => s.MusicVolume = v),
            ("effects", s => s.EffectsVolume, (s, v) => s.EffectsVolume = v),
            ("voices", s => s.VoiceVolume, (s, v) => s.VoiceVolume = v),
        };

        private static readonly (string Id, Func<ComfortSettings, bool> Get, Action<ComfortSettings, bool> Set)[] Switches =
        {
            ("flashes", s => s.ReducedFlashes, (s, v) => s.ReducedFlashes = v),
            ("shake", s => s.ReducedShake, (s, v) => s.ReducedShake = v),
            ("shapes", s => s.ElementShapes, (s, v) => s.ElementShapes = v),
            ("battery", s => s.BatterySaver, (s, v) => s.BatterySaver = v),
        };

        private static ComfortSettings Now => (Settings ?? throw new InvalidOperationException("nobody said where the settings are"))();

        public override string? Title => Desk.Words.Text(TextIds.Options);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var now = Now;
            yield return Make.Part("Sound", "panel", "list", 60, 563, 960, 530, e => e.Text = words.Text(TextIds.Sound));
            for (var i = 0; i < Volumes.Length; i++)
            {
                var (id, get, _) = Volumes[i];
                var y = 672 + 134 * i;
                yield return Make.Text("Word/" + id, "list", 92, y + 25, 220, 60, words.Text(TextIds.Options + "." + id));
                yield return Make.Part(Volume + id, "slider", "list", 330, y + 5, 520, 100, e => e.Value = get(now) / (float)ComfortSettings.LoudestVolume);
                yield return Make.Text("Now/" + id, "list", 868, y + 25, 120, 60, Written.Number(get(now)), "number", "right");
            }
            yield return Make.Part("Size", "panel", "list", 60, 1113, 960, 260, e => e.Text = words.Text(TextIds.LetterSize));
            var sizes = (TextSize[])Enum.GetValues(typeof(TextSize));
            for (var i = 0; i < sizes.Length; i++)
            {
                var size = sizes[i];
                yield return Make.Part(Letters + size, "tab", "list", 92 + 302 * i, 1226, 290, 124, e =>
                {
                    e.Text = words.Text(TextIds.LetterSize + "." + size.ToString().ToLowerInvariant());
                    if (size == now.TextSize) e.State = State.Selected;
                });
            }
            for (var i = 0; i < Switches.Length; i++)
            {
                var (id, get, _) = Switches[i];
                var y = 1393 + 156 * i;
                yield return Make.Part("Row/" + id, "panel", "list", 60, y, 960, 140);
                yield return Make.Text("Word/" + id, "list", 92, y + 20, 660, 100, words.Text(TextIds.Options + "." + id), "body", "left", true);
                yield return Make.Part(Switch + id, "switch", "list", 800, y + 30, 180, 80, e => e.On = get(now));
            }
        }

        public override void Slid(string id, float value)
        {
            foreach (var (name, _, set) in Volumes)
                if (id == Volume + name) set(Now, (int)Math.Round(value * ComfortSettings.LoudestVolume));
            Show();
        }

        public override void Tapped(string id)
        {
            foreach (var (name, get, set) in Switches)
                if (id == Switch + name) set(Now, !get(Now));
            if (id.StartsWith(Letters, StringComparison.Ordinal)) Now.TextSize = (TextSize)Enum.Parse(typeof(TextSize), id.Substring(Letters.Length));
            Show();
        }
    }
}
