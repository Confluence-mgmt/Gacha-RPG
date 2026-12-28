using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using Newtonsoft.Json.Linq;
using EffectKind = Game.Sim.EffectKind;
using EffectTarget = Game.Sim.EffectTarget;
using StatusKind = Game.Sim.StatusKind;

namespace Game.Motion.Tests
{
    /// <summary>
    /// u01 alone against one enemy who stands, takes everything and does nothing, in the real sim. The abilities of u01 have the hits of the table in
    /// docs/MOTION.md here, so that a change of the balance moves no number of these tests. SheetTests asks whether the shipped config fits.
    /// </summary>
    internal sealed class Scene
    {
        public const float Picture = 1f / 60;
        public const int Hero = 0, Enemy = 1;

        public static readonly Dictionary<string, (int Lasts, int[] Hits)> Abilities = new Dictionary<string, (int, int[])>
        {
            ["u01_basic"] = (15, new[] { 7 }),
            ["u01_skill"] = (45, new[] { 9, 33 }),
            ["u01_arts"] = (80, new[] { 31, 35, 39, 43, 46, 49, 65 }),
            ["u01_true"] = (80, new[] { 52, 59, 62, 65 }),
            ["u01_super"] = (150, new[] { 17, 87, 103, 106, 109, 112, 115, 117, 120, 122, 129 }),
        };

        public static readonly (ActionSlot Slot, MotionAction Action, InputAction Tap)[] Tapped =
        {
            (ActionSlot.Skill, MotionAction.Skill, InputAction.Skill), (ActionSlot.Arts, MotionAction.Arts, InputAction.Arts),
            (ActionSlot.TrueArts, MotionAction.TrueArts, InputAction.TrueArts), (ActionSlot.SuperArts, MotionAction.SuperArts, InputAction.SuperArts),
        };

        private static readonly Lazy<ConfigFiles> Files = new Lazy<ConfigFiles>(() => ConfigFiles.FromFolder(InRepo("config")));
        private static readonly Lazy<GameConfig> Changed = new Lazy<GameConfig>(() => WithHits(_ => { }));

        public Scene(Fight fight, MotionSheets? sheets = null, GameConfig? config = null, MotionSheets? ofEnemies = null)
        {
            Fight = fight;
            Show = new MotionShow(fight, config ?? Config, id => id == "u01" ? sheets ?? Sheets : id == "en_x" ? ofEnemies : null, Said.Add);
        }

        public static GameConfig Config => Changed.Value;
        public static string Json { get; } = File.ReadAllText(InRepo("client/Assets/Game/Motion/Tests/Sheets~/u01.json"));
        public static MotionSheets Sheets { get; } = MotionSheets.Read(Json, "u01");

        public Fight Fight { get; }
        public MotionShow Show { get; }
        public List<string> Said { get; } = new List<string>();
        public SheetPlay? Now => Show.Of(Hero);
        public UnitState Unit => Fight.Figures[Hero].Unit;

        /// <summary>The shipped config with the hits of the table, and one more change to a row of skills.json.</summary>
        public static GameConfig WithHits(Action<JObject> change)
        {
            var all = JObject.Parse(Files.Value.Text("skills")!);
            foreach (JObject row in all["skills"]!)
            {
                if (!Abilities.TryGetValue((string)row["id"]!, out var ability)) continue;
                var share = 10000 / ability.Hits.Length;
                row["durationTicks"] = ability.Lasts;
                row["hits"] = new JArray(ability.Hits.Select((at, i) => new JObject { ["atTick"] = at, ["shareBp"] = i > 0 ? share : 10000 - (share * (ability.Hits.Length - 1)) }));
                change(row);
            }
            return ConfigLoader.Load(Files.Value.With("skills", all.ToString()));
        }

        /// <param name="hero">What is different about him.</param>
        /// <param name="enemy">What is different about each enemy.</param>
        /// <param name="enemies">So many in each battle. The last one stands nearest.</param>
        /// <param name="hasFriend">Then the fight goes on when he falls. The friend is number 1.</param>
        public static Fight Make(Func<UnitConfig, UnitConfig>? hero = null, Func<UnitConfig, UnitConfig>? enemy = null, int[]? enemies = null, Func<BattleConfig, BattleConfig>? rules = null, IFightSource? source = null, bool hasFriend = false, GameConfig? config = null)
        {
            var whole = FightOrder.Test(config ?? Config, 1).Start(config ?? Config);
            var first = whole.Setup.Players[0];
            var free = first.Unit with { Passives = Array.Empty<EffectConfig>(), Actions = first.Unit.Actions.Select(a => a with { GaugeCostMilli = 0, CooldownTicks = a.Slot == ActionSlot.Basic ? a.CooldownTicks : 0 }).ToArray() };
            var one = whole.Setup.Waves[0].Enemies[0];
            var calm = one.Unit with { MaxHealth = 1_000_000_000_000, Passives = Array.Empty<EffectConfig>(), Actions = Array.Empty<ActionConfig>() };
            var waves = (enemies ?? new[] { 1 }).Select(count => new WaveSetup
            {
                Enemies = Enumerable.Range(0, count).Select(i => one with { Unit = enemy == null ? calm : enemy(calm), StartX = one.StartX - (i * 300) }).ToArray(),
            }).ToArray();
            var party = new List<UnitSetup> { first with { Unit = hero == null ? free : hero(free), Auto = new AutoSetup { Modes = Enumerable.Repeat(AutoMode.Off, AutoState.Slots).ToArray() } } };
            if (hasFriend) party.Add(whole.Setup.Players[1] with { Unit = calm });
            var setup = whole.Setup with
            {
                Players = party.ToArray(),
                Waves = waves,
            };
            var ids = party.Select((_, i) => i == 0 ? "u01" : "u_x").Concat(waves.SelectMany(w => w.Enemies).Select(_ => "en_x")).ToArray();
            var fight = new Fight(rules == null ? whole.Rules : rules(whole.Rules), setup, 1, ids, new[] { 1, 2 }, source);
            fight.SkipMoment();
            return fight;
        }

        /// <summary>Without a basic attack nothing comes that nobody tapped.</summary>
        public static UnitConfig OnlyTaps(UnitConfig unit) => unit with { Actions = unit.Actions.Where(a => a.Slot != ActionSlot.Basic).ToArray() };

        /// <summary>The same, and he strikes from afar: so he walks neither there nor home, and plays each sheet to its end.</summary>
        public static UnitConfig FromAfar(UnitConfig unit) => OnlyTaps(unit) with { Movement = unit.Movement with { Style = MovementStyle.Ranged } };

        public static UnitConfig With(UnitConfig unit, ActionSlot slot, Func<ActionConfig, ActionConfig> change) => unit with { Actions = unit.Actions.Select(a => a.Slot == slot ? change(a) : a).ToArray() };

        public static EffectConfig Ailment(StatusKind kind, EffectTarget target, int ticks, int chanceBp = 1_000_000) =>
            new EffectConfig { Id = 900 + (int)kind, Kind = EffectKind.Ailment, StatusKind = kind, Target = target, DurationTicks = ticks, ChanceBp = chanceBp, Level = 1 };

        public void Tap(InputAction action) => Fight.Press(new BattleInput(0, 0, 0, action));

        /// <summary>Taps and waits until it is performed.</summary>
        public void Perform(InputAction action, MotionAction kind)
        {
            Tap(action);
            Until(() => Now?.Action == kind);
        }

        /// <summary>Picture after picture, until something is so.</summary>
        public void Until(Func<bool> isSo, float picture = Picture)
        {
            for (var i = 0; i < 20_000; i++)
            {
                if (isSo()) return;
                Fight.Pass(picture);
            }
            throw new InvalidOperationException("it never came");
        }

        public void Pictures(int count, float picture = Picture)
        {
            for (var i = 0; i < count; i++) Fight.Pass(picture);
        }

        /// <summary>Everything painted that is to be seen of this one.</summary>
        public static SheetLine[] Seen(SheetPlay? play) => play == null ? Array.Empty<SheetLine>() : LinesOf(play.Sheet).Where(l => play.Shows(l, out _)).ToArray();

        public static IEnumerable<SheetLine> LinesOf(MotionSheet sheet) =>
            sheet.Effects.Concat<SheetLine>(sheet.Enemy).Concat(sheet.Lean).Concat(sheet.Camera).Concat(sheet.Dark).Concat(sheet.Flood);

        public static string InRepo(string path)
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "strings"))) folder = folder.Parent;
            return Path.Combine(folder!.FullName, path);
        }
    }
}
