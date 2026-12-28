using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Motion
{
    /// <summary>
    /// The motion.json of one unit, as tools/art/post writes it. The format: docs/MOTION.md, "The data of an ability". A file with anything in it
    /// that nobody knows is refused in words, because the picture would silently be another one.
    /// </summary>
    public sealed class MotionSheets
    {
        public const string FileName = "motion.json";

        /// <summary>What an effect can be called.</summary>
        public static readonly IReadOnlyList<string> Effects = new[]
        {
            "slash_a", "slash_b", "burst", "pillar", "comet", "crack", "aura", "gather", "glint", "ring", "rays", "embers", "rocks", "dust", "cone", "crater", "towers", "cut",
        };

        /// <summary>So many seconds an effect that waits for the moment of "gives" may begin before it (docs/MOTION.md).</summary>
        private const double Lead = .07;

        public static readonly IReadOnlyList<string> EnemyPoses = new[] { "stand", "struck", "sink", "hurt", "knee" };

        internal static readonly (string Word, MotionAction Means)[] Actions =
        {
            ("basic", MotionAction.Basic), ("skill", MotionAction.Skill), ("arts", MotionAction.Arts), ("true_arts", MotionAction.TrueArts), ("super_arts", MotionAction.SuperArts),
            ("hit", MotionAction.Hit), ("victory", MotionAction.Victory), ("ko", MotionAction.Ko),
        };

        private static readonly (string, Origin)[] Origins = { ("enemy", Origin.Enemy), ("hero", Origin.Hero), ("weapon", Origin.Weapon), ("field", Origin.Field) };
        private static readonly (string, EffectLayer)[] Layers = { ("back", EffectLayer.Back), ("floor", EffectLayer.Floor), ("under", EffectLayer.Under), ("mid", EffectLayer.Mid), ("over", EffectLayer.Over) };
        private static readonly (string, WeaponState)[] States = { ("whole", WeaponState.Whole), ("breaking", WeaponState.Breaking), ("freed", WeaponState.Freed) };

        private static readonly string[]
            FileKeys = { "unit", "pixel", "drawings", "actions" },
            DrawingKeys = { "pictures", "fps", "breaking", "breaking_fps", "freed", "freed_fps", "guard", "tip" },
            ActionKeys = { "for", "length", "start", "tail", "hits", "gives", "showcase", "body", "effects", "enemy", "lean", "camera", "dark", "flood", "weapon" },
            ShowcaseKeys = { "kind", "layers" },
            BodyKeys = { "at", "pose", "way", "up", "go", "ease", "look", "ghosts", "smear", "mirror", "rot", "punch", "stiff", "swings", "shade", "behind" },
            EffectKeys =
            {
                "at", "hit", "gives", "what", "from", "layer", "x", "y", "x1", "y1", "w", "for", "rot", "flip", "tone", "color", "hot", "alpha", "thin", "slim", "flat", "thick", "tall", "size",
                "grow", "n", "seed", "reach", "up", "wide", "spread", "ang", "g",
            },
            EnemyKeys = { "at", "hit", "pose", "for" },
            LeanKeys = { "at", "hit", "rot", "x", "sink", "for" },
            CameraKeys = { "at", "hit", "zoom", "from", "x", "y", "go", "for", "back" },
            VeilKeys = { "at", "hit", "much", "color", "in", "for", "out" },
            WeaponKeys = { "at", "state" };

        private readonly MotionSheet?[] _sheets;

        private MotionSheets(string unit, float pixel, Dictionary<string, Drawing> drawings, MotionSheet?[] sheets)
        {
            Unit = unit;
            Pixel = pixel;
            Drawings = drawings;
            _sheets = sheets;
        }

        /// <summary>"u01".</summary>
        public string Unit { get; }

        /// <summary>So many screen pixels at 1080 wide is one pixel of the art.</summary>
        public float Pixel { get; }
        public IReadOnlyDictionary<string, Drawing> Drawings { get; }

        /// <summary>Null: it has none.</summary>
        public MotionSheet? Of(MotionAction action) => _sheets[(int)action];

        /// <summary>Throws FormatException with the place and the reason.</summary>
        /// <param name="name">For these words, such as "u01".</param>
        public static MotionSheets Read(string json, string name)
        {
            var file = Row.Of(json, $"{name}/{FileName}");
            file.Knows(FileKeys);
            var drawings = file.Objects("drawings").ToDictionary(d => d.Name, d => ReadDrawing(d.Name, d.Value), StringComparer.Ordinal);
            var sheets = new MotionSheet?[Actions.Length];
            foreach (var (word, row) in file.Objects("actions"))
            {
                var at = Array.FindIndex(Actions, a => a.Word == word);
                if (at < 0) throw file.Fault($"nobody knows the action '{word}'. Known: {string.Join(", ", Actions.Select(a => a.Word))}");
                sheets[at] = ReadSheet(Actions[at].Means, row, drawings);
            }
            if (sheets.All(s => s == null)) throw file.Fault("there is no action in it");
            var pixel = file.Number("pixel");
            return new MotionSheets(file.Text("unit"), pixel > 0 ? (float)pixel : throw file.Fault("'pixel' must be more than 0"), drawings, sheets);
        }

        /// <summary>What does not belong together with the config, each in words. Empty: all of it fits. Read "Against the config" in the README.</summary>
        public IReadOnlyList<string> FaultsAgainst(GameConfig config)
        {
            var faults = new List<string>();
            if (config.Tables.UnitTable.All.All(u => u.Id != Unit)) return new[] { $"{Unit}/{FileName}: the config has no unit '{Unit}'" };
            // As the sim gets it, so that nothing is reckoned here once more. The stage does not matter.
            var setup = SetupFromConfig.Make(config, config.Tables.StageTable.All[0].Id, new[] { new PlayerUnit { UnitId = Unit, MaxHealth = 1, StartX = 0, StartY = 0 } });
            foreach (var sheet in _sheets)
                if (sheet?.Ability != null) ClockOf(sheet, config, setup.Players[0].Unit, faults.Add);
            return faults;
        }

        /// <summary>The clock of a sheet of an ability in the hands of this unit, or null and the reason in words.</summary>
        internal SheetClock? ClockOf(MotionSheet sheet, GameConfig config, UnitConfig unit, Action<string> say)
        {
            var action = unit.Actions.FirstOrDefault(a => ActionOf(a.Slot) == sheet.Action);
            var rows = config.Tables.SkillTable.All;
            var row = action == null || action.Id < 1 || action.Id > rows.Count ? null : rows[action.Id - 1]; // ActionConfig.Id is its place
            string fault;
            if (row?.Id != sheet.Ability) fault = $"it is for '{sheet.Ability}', and in the config {Unit} has {(row == null ? "nothing" : $"'{row.Id}'")} there";
            else
            {
                // An ability without hits has one in the sim all the same when it brings something to an enemy. It has no power, and nobody is told of it.
                var hits = row!.Hits.Count == 0 ? Array.Empty<int>() : action!.Hits.Select(h => h.AtTick).ToArray();
                var ticks = sheet.Gives == null ? hits : new[] { action!.EffectsAtTick };
                if (sheet.Hits.Length != hits.Length) fault = $"the sheet has {(sheet.Hits.Length == 1 ? "1 hit" : $"{sheet.Hits.Length} hits")}, and in the config '{sheet.Ability}' has {hits.Length}";
                else if ((SheetClock.Fault(sheet, ticks) ?? (sheet.HasGifts ? Gifts.Fault(action!, ticks[ticks.Length - 1]) : null)) is { } other) fault = other;
                else return new SheetClock(sheet, ticks);
            }
            say($"{Unit}/{FileName}, {Actions[(int)sheet.Action].Word}: {fault}");
            return null;
        }

        /// <summary>Null: an item, or something only enemies do.</summary>
        internal static MotionAction? ActionOf(ActionSlot slot) => slot switch
        {
            ActionSlot.Basic => MotionAction.Basic,
            ActionSlot.Skill => MotionAction.Skill,
            ActionSlot.Arts => MotionAction.Arts,
            ActionSlot.TrueArts => MotionAction.TrueArts,
            ActionSlot.SuperArts => MotionAction.SuperArts,
            _ => null,
        };

        private static Drawing ReadDrawing(string name, Row row)
        {
            row.Knows(DrawingKeys);
            return new Drawing(name, Pictures("pictures", "fps")!, Pictures("breaking", "breaking_fps"), Pictures("freed", "freed_fps"), Point("guard"), Point("tip"));

            Series? Pictures(string pictures, string speed) => pictures != "pictures" && !row.Has(pictures) ? null
                : new Series(row.Texts(pictures), row.Has(speed) ? (float)row.Number(speed, 0) : 0);

            float[]? Point(string point)
            {
                if (!row.Has(point)) return null;
                var numbers = row.Numbers(point);
                return numbers.Length == 2 ? numbers.Select(n => (float)n).ToArray() : throw row.Fault($"'{point}' must be 2 numbers");
            }
        }

        private static MotionSheet ReadSheet(MotionAction action, Row row, Dictionary<string, Drawing> drawings)
        {
            row.Knows(ActionKeys);
            var isAbility = action <= MotionAction.SuperArts;
            if (isAbility != row.Has("for")) throw row.Fault(isAbility ? "'for' is missing" : "only an ability has a 'for'");
            double start = row.Number("start", 0), length = row.Number("length"), tail = row.Number("tail");
            var hits = row.Numbers("hits");
            if (!isAbility && hits.Length > 0) throw row.Fault("only an ability has hits");
            for (var i = 0; i < hits.Length; i++)
                if (i == 0 ? hits[0] < start : hits[i] <= hits[i - 1]) throw row.Fault($"the hits must follow one another from 'start' on, and hit {i} does not");
            var isGift = isAbility && hits.Length == 0;
            if (isGift != row.Has("gives")) throw row.Fault(isGift ? "it has no hits, so 'gives' must say when it brings what it brings" : "only an ability without hits says when it 'gives'. The others give with their last hit (R92)");
            var gives = isGift ? row.Number("gives", start) : (double?)null;
            if (gives > length) throw row.Fault($"'gives' is {Row.Say(gives.Value)}, and the sheet ends at {Row.Say(length)}");
            var last = gives ?? (hits.Length == 0 ? start : hits[hits.Length - 1]);
            if (tail < last || tail > length || length <= start) throw row.Fault("first comes 'start', then the last hit or 'gives', then 'tail', then 'length'");

            var body = Body(row, drawings);
            if (body.Length == 0 || body[0].At > start) throw row.Fault("no line of 'body' says what is to be seen at 'start'");
            if (body.Zip(body.Skip(1), (a, b) => b.At <= a.At).Contains(true)) throw row.Fault("the lines of 'body' must follow one another");
            var weapon = row.List("weapon").Select(w =>
            {
                w.Knows(WeaponKeys);
                return new WeaponLine(w.Number("at", 0), w.Word("state", States));
            }).ToArray();
            if (weapon.Zip(weapon.Skip(1), (a, b) => b.At <= a.At).Contains(true)) throw row.Fault("the lines of 'weapon' must follow one another");

            var sheet = new MotionSheet(action, row.MaybeText("for"), length, start, tail, hits, gives) { Body = body, Weapon = weapon };
            for (var i = 0; i < body.Length; i++)
                foreach (var at in weapon.Select(w => w.At).Where(at => at > body[i].At && (i + 1 == body.Length || at < body[i + 1].At)).Prepend(body[i].At))
                    if (body[i].Drawing is { } drawing && drawing.Of(sheet.WeaponAt(at)) == null)
                        throw row.Fault($"at {Row.Say(at)} the weapon is {sheet.WeaponAt(at).ToString().ToLowerInvariant()}, and the drawing '{drawing.Name}' has no such pictures");

            sheet.Showcase = !row.Has("showcase") ? null : ReadShowcase(row.Object("showcase"), action);
            sheet.Effects = row.List("effects").Select(e => Effect(e, sheet)).ToArray();
            sheet.Enemy = row.List("enemy").Select(e =>
            {
                e.Knows(EnemyKeys);
                return new EnemyLine(At(e, sheet), HitOf(e, sheet, true), Lasts(e), OneOf(e, "pose", EnemyPoses));
            }).ToArray();
            sheet.Lean = row.List("lean").Select(l =>
            {
                l.Knows(LeanKeys);
                return new LeanLine(At(l, sheet), HitOf(l, sheet, true), Lasts(l), l.Or("rot", 0), l.Or("x", 0), l.Or("sink", 0));
            }).ToArray();
            sheet.Camera = row.List("camera").Select(c =>
            {
                c.Knows(CameraKeys);
                var zoom = c.Number("zoom");
                if (!(zoom > 0)) throw c.Fault("'zoom' must be more than 0");
                return new CameraLine(At(c, sheet), HitOf(c, sheet, false), Lasts(c), c.Number("back", 0), (float)zoom, c.Word("from", Origins), c.Or("x", 0), c.Or("y", 0), (float)c.Number("go", 0));
            }).ToArray();
            sheet.Dark = row.List("dark").Select(v => Veil(v, sheet)).ToArray();
            sheet.Flood = row.List("flood").Select(v => Veil(v, sheet)).ToArray();
            foreach (var line in sheet.Effects.Concat<SheetLine>(sheet.Enemy).Concat(sheet.Lean).Concat(sheet.Camera).Concat(sheet.Dark).Concat(sheet.Flood))
                if (line.Hit >= 0 && line.At + line.Lasts + line.Leaves <= hits[line.Hit])
                    throw row.Fault($"the line at {Row.Say(line.At)} waits for hit {line.Hit} at {Row.Say(hits[line.Hit])} and is over before it, so nobody would see it");
            foreach (var line in sheet.Effects)
                if (line.Gives && line.At + line.Lasts <= gives)
                    throw row.Fault($"the {line.What} at {Row.Say(line.At)} waits for what comes at {Row.Say(gives.Value)} and is over before it, so nobody would see it");
            return sheet;
        }

        private static Showcase ReadShowcase(Row row, MotionAction action)
        {
            row.Knows(ShowcaseKeys);
            var (kind, of) = row.Word("kind", ("arts", ("arts", MotionAction.Arts)), ("true", ("true", MotionAction.TrueArts)), ("super", ("super", MotionAction.SuperArts)));
            return of == action ? new Showcase(kind, row.Texts("layers")) : throw row.Fault($"a showcase '{kind}' does not belong to this action (R88)");
        }

        private static BodyLine[] Body(Row row, Dictionary<string, Drawing> drawings) => row.List("body").Select(b =>
        {
            b.Knows(BodyKeys);
            var pose = b.Text("pose");
            if (!drawings.TryGetValue(pose, out var drawing) && pose != BodyLine.None) throw b.Fault($"there is no drawing '{pose}'");
            return new BodyLine(b.Number("at", 0), pose, drawing)
            {
                Way = b.Or("way", 0),
                Up = b.Or("up", 0),
                Go = b.Has("go") ? (float)b.Number("go", 0) : 0,
                SlowFirst = b.Has("ease") && b.Word("ease", ("in", true), ("out", false)),
                Look = !b.Has("look") ? BodyLook.Plain : b.Word("look", ("plain", BodyLook.Plain), ("tense", BodyLook.Tense), ("fire", BodyLook.Fire)),
                Ghosts = b.Has("ghosts") ? b.Whole("ghosts", 0, 16) : 0,
                Smear = b.Flag("smear"),
                Mirror = b.Flag("mirror"),
                Stiff = b.Flag("stiff"),
                Swings = b.Flag("swings"),
                Behind = b.Flag("behind"),
                Rot = b.Or("rot", 0),
                Punch = b.Maybe("punch"),
                Shade = b.Maybe("shade"),
            };
        }).ToArray();

        private static EffectLine Effect(Row row, MotionSheet sheet)
        {
            row.Knows(EffectKeys);
            var (at, hit, gives) = (At(row, sheet), HitOf(row, sheet, false), row.Flag("gives"));
            if (gives && at < sheet.Gives - Lead - 1e-9) throw row.Fault($"it begins more than {Row.Say(Lead)} s before the ability gives, at {Row.Say(sheet.Gives!.Value)}");
            if (gives && sheet.Gives == null && (hit < 0 || hit != sheet.Hits.Length - 1)) throw row.Fault("what an ability brings besides damage lands with its last hit (R92), so 'gives' needs that 'hit'");
            // Without "for" it lasts as long as it does by itself, at most to the end.
            var line = new EffectLine(at, hit, row.Has("for") ? Lasts(row) : Math.Max(0, sheet.Length - at), OneOf(row, "what", Effects), gives)
            {
                From = row.Word("from", Origins),
                Layer = row.Word("layer", Layers),
                X = row.Or("x", 0),
                Y = row.Or("y", 0),
                ToX = row.Maybe("x1"),
                ToY = row.Maybe("y1"),
                Width = row.Maybe("w"),
                Rot = row.Or("rot", 0),
                Flip = row.Has("flip") && row.Word("flip", ("", false), ("h", true)),
                Tone = !row.Has("tone") ? null : row.Word<string?>("tone", ("", null), ("storm", "storm"), ("deep", "deep")),
                Color = row.Has("color") ? Color(row) : null,
                Hot = row.Maybe("hot"),
                Alpha = row.Maybe("alpha"),
                Thin = row.Maybe("thin"),
                Slim = row.Maybe("slim"),
                Flat = row.Maybe("flat"),
                Thick = row.Maybe("thick"),
                Tall = row.Maybe("tall"),
                Size = row.Maybe("size"),
                Grow = row.Maybe("grow"),
                Count = row.Has("n") ? row.Whole("n", 0, 1000) : (int?)null,
                Seed = row.Has("seed") ? row.Whole("seed", 0, int.MaxValue) : (int?)null,
                Reach = row.Maybe("reach"),
                Up = row.Maybe("up"),
                Wide = row.Maybe("wide"),
                Spread = row.Maybe("spread"),
                Angle = row.Maybe("ang"),
                Gravity = row.Maybe("g"),
            };
            if (line.ToX.HasValue != line.ToY.HasValue || (line.What == "comet" && line.ToX == null)) throw row.Fault("where it flies to needs both, 'x1' and 'y1'");
            var body = sheet.Body[sheet.BodyAt(at)];
            if (line.From == Origin.Weapon && body.Drawing?.Tip == null) throw row.Fault($"it comes from the weapon, and the drawing '{body.Pose}' does not say where its 'tip' is");
            return line;
        }

        private static VeilLine Veil(Row row, MotionSheet sheet)
        {
            row.Knows(VeilKeys);
            var much = row.Number("much", 0);
            if (much > 1) throw row.Fault("'much' is at most 1");
            return new VeilLine(At(row, sheet), HitOf(row, sheet, false), Lasts(row), row.Number("out", 0), (float)much, Color(row), (float)row.Number("in", 0));
        }

        private static double At(Row row, MotionSheet sheet)
        {
            var at = row.Number("at", sheet.Start);
            return at <= sheet.Length ? at : throw row.Fault($"'at' is {Row.Say(at)}, and the sheet ends at {Row.Say(sheet.Length)}");
        }

        private static double Lasts(Row row) => row.Number("for", 0);

        private static int HitOf(Row row, MotionSheet sheet, bool must)
        {
            if (!row.Has("hit")) return !must ? -1 : throw row.Fault("the enemy does nothing without a hit, so 'hit' must say which");
            var hit = row.Number("hit");
            return hit >= 0 && hit < sheet.Hits.Length && hit == Math.Floor(hit) ? (int)hit : throw row.Fault($"it waits for hit {Row.Say(hit)}, and there are {sheet.Hits.Length}, counted from 0");
        }

        private static string OneOf(Row row, string name, IReadOnlyList<string> known) => row.Word(name, known.Select(k => (k, k)).ToArray());

        private static string Color(Row row)
        {
            var color = row.Text("color");
            return color.Length == 7 && color[0] == '#' && color.Skip(1).All(Uri.IsHexDigit) ? color : throw row.Fault($"'{color}' is no color. It must look like #ff8a2c");
        }
    }
}
