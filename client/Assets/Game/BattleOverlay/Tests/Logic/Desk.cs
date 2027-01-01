using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;

namespace Game.BattleOverlay.Tests
{
    /// <summary>A whole overlay on a glass, without a glass: the real layout, look, words and letters of the game.</summary>
    internal sealed class Desk
    {
        public static readonly (string Name, Glass Glass)[] Glasses =
        {
            ("tall", new Glass(1080, 2340, 140, 100)),
            ("small", new Glass(1080, 1920, 48, 24)),
            ("tablet", new Glass(1440, 1920, 48, 24)),
        };

        private static readonly Lazy<Look> Plain = new Lazy<Look>(() =>
        {
            var look = Look.Parse(Look.Plain, File.ReadAllText(LookFile("look.json")));
            // It remembers a role when it is first asked for. Tests that run side by side share it, so all are asked for here, once.
            foreach (var role in look.Roles.ToArray()) look.Role(role);
            return look;
        });
        private static readonly Dictionary<string, Letters> Fonts = new Dictionary<string, Letters>();

        public Desk(Fight fight, int glass = 0, int player = 0, bool isFitted = true)
        {
            Fight = fight;
            Glass = Glasses[glass].Glass;
            Words = new FightWords(Fights.Texts(), Fights.Config);
            Overlay = new Overlay(fight, Words, Page("fight"), Plain.Value, Width, Words.NameOfStage(FightOrder.TestStage), player);
            if (isFitted) Fit(); // in Unity only its first picture does that, and a fight of the server has gone on by then
        }

        public Fight Fight { get; }
        public Glass Glass { get; }
        public FightWords Words { get; }
        public Overlay Overlay { get; }
        public FieldLayout Field => new FieldLayout(Glass.Width, Glass.Height, Glass.Below, Fight.Rules.Movement.FieldWidthMilli, Fight.Rules.Movement.FieldDepthMilli);

        public static Look Look => Plain.Value;

        public ScreenLayout Page(string name) => ScreenLayout.Parse(File.ReadAllText(Fights.InRepo("client/Assets/Game/BattleOverlay/Resources/BattleOverlay/" + name + ".layout.json")), Words.Say);

        /// <summary>At the start, and again when the glass was turned.</summary>
        public void Fit() => Overlay.Fit(Glass, Field);

        public void Picture(float seconds = Fights.Picture)
        {
            Fight.Pass(seconds);
            Overlay.Draw(seconds);
        }

        public void Rest(float seconds)
        {
            for (var t = 0f; t < seconds; t += Fights.Picture) Picture();
        }

        public void Until(Func<bool> isSo)
        {
            for (var i = 0; i < 1200 * 60; i++)
            {
                if (isSo()) return;
                Picture();
            }
            throw new InvalidOperationException("it never came");
        }

        /// <summary>Nothing works on anybody any more, also not what is there for the whole fight.</summary>
        public void TakeAllAway()
        {
            foreach (var unit in Fight.State.Units)
            {
                while (unit.Status.Running.Count > 0) unit.Status.Running.RemoveAt(0);
                while (unit.Gauge.Generators.Count > 0) unit.Gauge.Generators.RemoveAt(0);
            }
        }

        /// <summary>As the sim gives it, by its own module. Then a picture without time.</summary>
        public void Give(UnitState from, UnitState to, EffectConfig effect)
        {
            if (!to.Targetable) throw new InvalidOperationException("whoever has fallen gets nothing");
            var status = new StatusModule();
            status.Apply(new BattleContext(Fight.Rules, Fight.Setup, Fight.State, new BattleModules { Status = status }), from, to, effect);
            Overlay.Draw(0);
        }

        public Group Group(string id) => Overlay.Sheet.Groups.Single(g => g.Id == id);
        public Box BoxOf(string id) => Group(id).Box;

        public static string LookFile(string name) => Fights.InRepo("client/Assets/Art/UiKit/Resources/Looks/Plain/" + name);

        private static readonly ConcurrentDictionary<(string Text, string Role), float> Widths = new ConcurrentDictionary<(string Text, string Role), float>();

        /// <summary>As KitArt.Width does it in Unity: how far the pen goes. Kept, because the same words are measured with every picture.</summary>
        public static float Width(string text, string roleName) => Widths.TryGetValue((text, roleName), out var wide) ? wide : Widths[(text, roleName)] = Measured(text, roleName);

        private static float Measured(string text, string roleName)
        {
            var role = Look.Role(roleName);
            Letters font;
            lock (Fonts) // tests that draw pictures run side by side
                if (!Fonts.TryGetValue(role.FontFile, out font!)) Fonts.Add(role.FontFile, font = new Letters(File.ReadAllBytes(LookFile(role.FontFile + ".ttf"))));
            return font.Width(text) * role.Size;
        }

        /// <summary>Only the widths out of a font file: tables cmap (format 4), hhea and hmtx of the OpenType format.</summary>
        private sealed class Letters
        {
            private readonly byte[] _file;
            private readonly int _cmap, _hmtx, _wide;
            private readonly float _em;

            public Letters(byte[] file)
            {
                _file = file;
                _em = Short(Table("head") + 18);
                _wide = Short(Table("hhea") + 34);
                _hmtx = Table("hmtx");
                var cmap = Table("cmap");
                for (var i = 0; i < Short(cmap + 2); i++)
                {
                    var at = cmap + Long(cmap + 4 + i * 8 + 4);
                    if (Short(at) == 4) _cmap = at;
                }
                if (_cmap == 0) throw new FormatException("no letters that this can read");
            }

            public float Width(string text) => text.Sum(c => Short(_hmtx + Math.Min(Glyph(c), _wide - 1) * 4)) / _em;

            private int Glyph(char c)
            {
                var segments = Short(_cmap + 6);
                int ends = _cmap + 14, starts = ends + segments + 2, deltas = starts + segments, ranges = deltas + segments;
                for (var i = 0; i < segments; i += 2)
                {
                    if (c > Short(ends + i)) continue;
                    if (c < Short(starts + i)) return 0;
                    var range = Short(ranges + i);
                    var glyph = range == 0 ? c : Short(ranges + i + range + (c - Short(starts + i)) * 2);
                    return glyph == 0 ? 0 : (glyph + Short(deltas + i)) & 0xFFFF;
                }
                return 0;
            }

            private int Table(string name)
            {
                for (var i = 0; i < Short(4); i++)
                    if (name == "" + (char)_file[12 + i * 16] + (char)_file[13 + i * 16] + (char)_file[14 + i * 16] + (char)_file[15 + i * 16]) return Long(12 + i * 16 + 8);
                throw new FormatException("no table " + name);
            }

            private int Short(int at) => _file[at] << 8 | _file[at + 1];
            private int Long(int at) => Short(at) << 16 | Short(at + 2);
        }
    }
}
