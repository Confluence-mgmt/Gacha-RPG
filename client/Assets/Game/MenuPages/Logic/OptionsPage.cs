using System;
using System.Collections.Generic;
using Game.Comfort;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    public enum CutInLength { Long, Short, Off }

    /// <summary>How long the player wants the cut-ins. Setting it counts for the next one, and is kept.</summary>
    public interface ICutInChoice
    {
        CutInLength Length { get; set; }
    }

    /// <summary>
    /// How large words are, how long cut-ins, how loud it is, and what helps eyes and battery. All of it belongs to this phone, so nothing goes to
    /// the server, and each counts at once: the page itself is the first to show larger words, and the next cut-in is the first to be shorter.
    /// </summary>
    public sealed class OptionsPage : MenuPage
    {
        private const string Volume = "Volume/", Switch = "Switch/", Letters = "Letters/", CutIn = "CutIn/";

        /// <summary>Those of this phone. Set in MenuPagesFeature, by a test in the test.</summary>
        public static Func<ComfortSettings>? Settings { get; set; }

        /// <summary>The cut-ins of the fights. CutInOptions brings them: fights know nothing of menus, and menus nothing of fights.</summary>
        public static ICutInChoice? CutIns { get; set; }

        /// <summary>Which build this is, for who tests it. BuildInfo brings it, and only to a test build. It stands here and on no other page (T-265): a number over every page says "not finished".</summary>
        public static Func<string?>? Build { get; set; }

        private string? _build;

        private static ICutInChoice Seen => CutIns ?? throw new InvalidOperationException("nobody said where the cut-ins are");

        /// <summary>Only what the app has: there is no music and no voice yet. Whoever brings one adds its line; ComfortSettings has kept the value all the while.</summary>
        private static readonly (string Id, Func<ComfortSettings, int> Get, Action<ComfortSettings, int> Set)[] Volumes =
        {
            ("effects", s => s.EffectsVolume, (s, v) => s.EffectsVolume = v),
        };

        private static readonly (string Id, Func<ComfortSettings, bool> Get, Action<ComfortSettings, bool> Set)[] Switches =
        {
            ("flashes", s => s.ReducedFlashes, (s, v) => s.ReducedFlashes = v),
            ("shake", s => s.ReducedShake, (s, v) => s.ReducedShake = v),
            ("vibration", s => s.Vibration, (s, v) => s.Vibration = v),
            ("shapes", s => s.ElementShapes, (s, v) => s.ElementShapes = v),
            ("battery", s => s.BatterySaver, (s, v) => s.BatterySaver = v),
            ("crackle", s => s.LargeSoundBuffer, (s, v) => s.LargeSoundBuffer = v),
        };

        private static ComfortSettings Now => (Settings ?? throw new InvalidOperationException("nobody said where the settings are"))();

        public override string? Title => Desk.Words.Text(TextIds.Options);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var now = Now;
            foreach (var e in Choice("LetterSize", 563, 52, words.Text(TextIds.LetterSize), words.Text(TextIds.LetterSizeAbout), Letters, TextIds.LetterSizes, now.TextSize)) yield return e;
            foreach (var e in Choice("CutIns", 911, 100, words.Text(TextIds.CutIns), words.Text(TextIds.CutInsAbout, ("count", Desk.Config.Impact?.CutIns.HalfAfter ?? 0)), CutIn, TextIds.CutInModes, Seen.Length)) yield return e;
            yield return Make.Part("Sound", "panel", "list", 60, 1307, 960, 128 + 134 * Volumes.Length, e => e.Text = words.Text(TextIds.Sound));
            for (var i = 0; i < Volumes.Length; i++)
            {
                var (id, get, _) = Volumes[i];
                var y = 1416 + 134 * i;
                yield return Make.Text("Word/" + id, "list", 92, y + 25, 220, 60, words.Text(TextIds.Options + "." + id));
                yield return Make.Part(Volume + id, "slider", "list", 330, y + 5, 520, 100, e => e.Value = get(now) / (float)ComfortSettings.LoudestVolume);
                yield return Make.Text("Now/" + id, "list", 868, y + 25, 120, 60, Written.Number(get(now)), "number", "right");
            }
            for (var i = 0; i < Switches.Length; i++)
            {
                var (id, get, _) = Switches[i];
                var y = 1455 + 134 * Volumes.Length + 156 * i;
                yield return Make.Part("Row/" + id, "panel", "list", 60, y, 960, 140);
                // One line stands in the middle, level with the switch. Several would begin at the top of their place.
                var text = words.Text(TextIds.Options + "." + id);
                var size = Desk.Look.Role("body").Size;
                yield return Make.Text("Word/" + id, "list", 92, y + 20, 660, 100, text, "body", "left", WordRoom.High(text, 660, size) > size * Wrap.Lead + 9);
                yield return Make.Part(Switch + id, "switch", "list", 800, y + 30, 180, 80, e => e.On = get(now));
            }
            _build = Build?.Invoke();
            if (_build != null) yield return Make.Text("Build", "list", 92, 1455 + 134 * Volumes.Length + 156 * Switches.Length, 896, 60, _build, "quiet", "center");
        }

        /// <summary>A box with one line or two about it, and its choices beside each other. The one that counts now has a tick.</summary>
        private IEnumerable<Element> Choice<T>(string id, float top, float words, string title, string about, string tap, string texts, T now) where T : struct, Enum
        {
            yield return Make.Part(id, "panel", "list", 60, top, 960, 276 + words, e => e.Text = title);
            yield return Make.Text(id + "/About", "list", 92, top + 106, 896, words, about, "quiet", "left", true);
            var all = (T[])Enum.GetValues(typeof(T));
            for (var i = 0; i < all.Length; i++)
            {
                var one = all[i];
                yield return Make.Part(tap + one, "tab", "list", 92 + 304 * i, top + 126 + words, 288, 124, e =>
                {
                    e.Text = Desk.Words.Text(texts + one.ToString().ToLowerInvariant());
                    if (one.Equals(now)) e.State = State.Selected;
                });
            }
        }

        /// <summary>The number of the config comes from the server, a moment later than the page.</summary>
        public override void Tick(float milliseconds)
        {
            if (Build?.Invoke() != _build) Show();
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
            if (Chosen<TextSize>(id, Letters) is { } size) Now.TextSize = size;
            if (Chosen<CutInLength>(id, CutIn) is { } length) Seen.Length = length;
            Show();
        }

        private static T? Chosen<T>(string id, string before) where T : struct, Enum =>
            id.StartsWith(before, StringComparison.Ordinal) && Enum.TryParse<T>(id.Substring(before.Length), out var one) ? one : (T?)null;
    }
}
