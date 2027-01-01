using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Motion;
using Game.Sim;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>
    /// The party of the test fight against its boss, or against his hounds, who live for ever and do nothing. Heroes with a score sheet play it, with all that Impact makes of it, on three phones.
    /// </summary>
    internal sealed class SheetStage
    {
        public const float Picture = Stage.Picture;

        /// <summary>Name, width and height of the canvas, and what the home bar takes. The last one is a tablet.</summary>
        public static readonly (string Name, float Width, float Height, float Bottom)[] Phones = { ("small", 1080, 1920, 0), ("tall", 1080, 2340, 71), ("tablet", 1440, 1920, 24) };

        public static readonly (InputAction Tap, MotionAction Action)[] Abilities =
        {
            (InputAction.Skill, MotionAction.Skill), (InputAction.Arts, MotionAction.Arts), (InputAction.TrueArts, MotionAction.TrueArts), (InputAction.SuperArts, MotionAction.SuperArts),
        };

        private static readonly Lazy<MotionSheets> Hers = new Lazy<MotionSheets>(() => MotionSheets.Read(File.ReadAllText(Path.Combine(Fights.Project, "client/Assets/Art/Units/u01/Resources/Motion/u01/motion.json")), "u01"));

        /// <param name="ids">Who fights. u01 has the shipped sheets.</param>
        /// <param name="element">Of everybody in the party, for whoever looks at the cut-in of a hero who is not in it. Null: their own.</param>
        /// <param name="isTogether">Each belongs to another player. This phone is the first one's.</param>
        public SheetStage(string ids = "u01", int phone = 0, bool isTogether = false, CutInMode mode = CutInMode.Off, bool hasBoss = true, bool hasSheets = true, bool isAwake = false, Game.Config.ImpactRules? rules = null, MotionSheets? sheets = null, Element? element = null)
        {
            var whole = Fights.Start(2);
            var party = ids.Split(' ');
            var from = whole.Figures.Take(4).ToDictionary(f => f.Id, f => f.Unit.Index);
            var players = party.Select((id, i) =>
            {
                var one = whole.Setup.Players[from[id]];
                return one with
                {
                    PlayerSlot = isTogether ? i : 0,
                    UnitSlot = isTogether ? 0 : i,
                    Unit = one.Unit with { Element = element ?? one.Unit.Element, MaxHealth = 1_000_000_000, Passives = Array.Empty<EffectConfig>(), Actions = one.Unit.Actions.Where(a => a.Slot != ActionSlot.Basic || isAwake).Select(a => a with { GaugeCostMilli = 0, CooldownTicks = a.Slot == ActionSlot.Basic ? a.CooldownTicks : 0 }).ToArray() },
                    Auto = new AutoSetup { Modes = Enumerable.Repeat(AutoMode.Off, AutoState.Slots).ToArray() },
                };
            }).ToArray();
            var wave = whole.Setup.Waves.First(w => w.Enemies.Any(e => e.Unit.IsBoss) == hasBoss);
            var before = whole.Setup.Players.Length + whole.Setup.Waves.TakeWhile(w => w != wave).Sum(w => w.Enemies.Length);
            var enemies = wave.Enemies.Select(e => e with { Unit = e.Unit with { MaxHealth = 1_000_000_000_000, Passives = Array.Empty<EffectConfig>(), Actions = isAwake ? e.Unit.Actions : Array.Empty<ActionConfig>() } }).ToArray();
            var setup = whole.Setup with { Players = players, Waves = new[] { new WaveSetup { Enemies = enemies } } };
            Fight = new Fight(whole.Rules, setup, 1, party.Concat(enemies.Select((_, i) => whole.Figures[before + i].Id)).ToArray(), Fights.Config.Combat.Auto.SoloSpeeds);
            Layout = LayoutOf(phone);
            MotionSheets? Of(string id) => !hasSheets || id != "u01" ? null : sheets ?? Hers.Value;
            Motion = new MotionShow(Fight, Fights.Config, Of, text => throw new InvalidOperationException(text));
            Bodies = new BodyShow(Fight, Motion, Of);
            Bodies.Fit(Layout, 1);
            Effects = Attacks.Of(Fight);
            Show = new ImpactShow(Fight, rules ?? Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = mode }, effects: Effects);
            Show.Follow(Motion, Bodies);
            Show.Fit(Layout);
            Fight.SkipMoment();
        }

        public Fight Fight { get; }
        public FieldLayout Layout { get; private set; }
        public MotionShow Motion { get; }
        public BodyShow Bodies { get; }
        public EffectShow Effects { get; }
        public ImpactShow Show { get; }
        public Figure Enemy => Fight.Figures.First(f => f.IsEnemy && f.Unit.Present);

        /// <summary>The dark behind the figures, as it is laid on the glass.</summary>
        public Piece Dark => Show.Field[0];

        /// <summary>Her sheets with another camera in one ability.</summary>
        public static MotionSheets WithCamera(string action, params (double At, double Zoom, double X, double Y)[] lines)
        {
            var all = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(Fights.Project, "client/Assets/Art/Units/u01/Resources/Motion/u01/motion.json")));
            all["actions"]![action]!["camera"] = new Newtonsoft.Json.Linq.JArray(lines.Select(l => new Newtonsoft.Json.Linq.JObject { ["at"] = l.At, ["zoom"] = l.Zoom, ["from"] = "enemy", ["x"] = l.X, ["y"] = l.Y, ["go"] = .1, ["for"] = 1.5, ["back"] = .1 }));
            return MotionSheets.Read(all.ToString(), "u01");
        }

        public static MotionSheets? SheetsOf(string id) => id == "u01" ? Hers.Value : null;

        public FieldLayout LayoutOf(int phone) => new FieldLayout(Phones[phone].Width, Phones[phone].Height, Phones[phone].Bottom, Fight.Rules.Movement.FieldWidthMilli, Fight.Rules.Movement.FieldDepthMilli);

        public void Turn(int phone)
        {
            Layout = LayoutOf(phone);
            Bodies.Fit(Layout, 1);
            Show.Fit(Layout);
        }

        public void Tap(int hero, InputAction action)
        {
            var setup = Fight.Figures[hero].Unit.Setup;
            Fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, action));
        }

        public void Next(float seconds = Picture)
        {
            Fight.Pass(seconds);
            Show.Draw(seconds);
            while (Show.TakeSound(out _)) { }
        }

        public void Rest(float seconds)
        {
            for (var t = 0f; t < seconds; t += Picture) Next();
        }

        public void Until(Func<bool> isSo)
        {
            for (var i = 0; i < 60 * 60; i++)
            {
                if (isSo()) return;
                Next();
            }
            throw new InvalidOperationException("it never came");
        }

        /// <summary>One ability from its first picture to its last.</summary>
        public void Perform(int hero, InputAction tap, MotionAction action, Action<SheetPlay> look)
        {
            Tap(hero, tap);
            Until(() => Motion.Of(hero)?.Action == action);
            for (var i = 0; i < 60 * 30 && Motion.Of(hero) is { } play && play.Action == action; i++)
            {
                look(play);
                Next();
            }
        }
    }

    /// <summary>The drawings of u01, read from the picture that goes into a build. Only for looking at.</summary>
    internal sealed class Drawings
    {
        private readonly MotionParts _parts;
        private readonly byte[] _pixels;
        private readonly int _wide;

        /// <param name="read">The picture of a file: red, green, blue and alpha of each pixel from the top left, and how wide it is.</param>
        public Drawings(Func<string, (byte[] Pixels, int Wide)> read)
        {
            var folder = Path.Combine(Fights.Project, "client/Assets/Art/Units/u01/Resources/Motion/u01");
            _parts = MotionParts.Read(File.ReadAllText(Path.Combine(folder, MotionParts.FileName)), SheetStage.SheetsOf("u01")!, "u01");
            (_pixels, _wide) = read(Path.Combine(folder, _parts.Atlases[0].Name + ".png"));
        }

        public void Put(Glass glass, Figure figure, BodyShot shot)
        {
            if (shot.Picture == null) return;
            var part = _parts.Of(shot.Picture);
            var (feetX, feetY) = part.FeetOf(figure.Body);
            var turn = shot.Rot * (float)Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), wide = shot.Columns / (float)part.Frame, high = shot.Rows / (float)part.Frame;
            glass.Put((right, up) =>
            {
                float x = (right * cos) - (up * sin), y = (right * sin) + (up * cos);
                if (shot.LooksRight) x = -x;
                int column = feetX + (int)Math.Floor(x / FieldLayout.ArtPixel / wide), row = feetY - 1 - (int)Math.Floor(y / FieldLayout.ArtPixel / high);
                if (column < part.X || column >= part.X + part.Width || row < part.Y || row >= part.Y + part.Height) return default;
                var at = ((row * _wide) + column) * 4;
                return (BodyLight.Light(_pixels[at] / 255f), BodyLight.Light(_pixels[at + 1] / 255f), BodyLight.Light(_pixels[at + 2] / 255f), _pixels[at + 3] / 255f);
            }, shot.X, shot.Y, 512, figure.Unit.Index);
        }
    }
}
