using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Impact;
using Game.Motion;
using Game.Sim;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Effects.Tests
{
    /// <summary>A party that all plays the shipped sheets of u01, against the real boss, with everything that shines: hits, effects, limits and the last gate.</summary>
    internal sealed class PaintedStage
    {
        /// <summary>All tests of a class side by side, as Fights.AtOnce of the tests of Impact (T-167): none changes what another one sees. Not in Unity, whose tests belong to its main thread.</summary>
#if UNITY_5_3_OR_NEWER
        public const ParallelScope AtOnce = ParallelScope.None;
#else
        public const ParallelScope AtOnce = ParallelScope.Self | ParallelScope.Children;
#endif

        public const float Picture = 1f / 60;

        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(InRepo("config"))));
        private static readonly Lazy<MotionSheets> Sheets = new Lazy<MotionSheets>(() => MotionSheets.Read(File.ReadAllText(InRepo("client/Assets/Art/Units/u01/Resources/Motion/u01/motion.json")), "u01"));
        private static readonly Lazy<FoeOutline> Film = new Lazy<FoeOutline>(() =>
        {
            var film = JObject.Parse(File.ReadAllText(InRepo("client/Assets/Game/Effects/Tests/Logic/film7_giant.json")));
            float Of(string side) => (float)film[side]! * BodyShow.Width;
            return new FoeOutline(Of("left"), Of("right"), Of("top"), Of("bottom"), film["rows"]!.SelectMany(row => (string)row!).Select(c => (c - '0') / 9f).ToArray());
        });
        private static readonly Lazy<PaintedBook> Read = new Lazy<PaintedBook>(() => PaintedBook.Read(File.ReadAllText(Folder + "painted.json")));

        /// <param name="party">The elements of the heroes. Each has the abilities of u01, for nothing.</param>
        /// <param name="isPainted">Else only the small shapes are there, as without a sheet.</param>
        /// <param name="isCalm">Fewer flashes.</param>
        /// <param name="enemyHealth">0: he never falls.</param>
        /// <param name="isRested">As in the film: nobody strikes in the second before an ability.</param>
        /// <param name="phoneOf">Each hero belongs to another player, and this is the phone of that one. Null: all of them are one player's.</param>
        public PaintedStage(Element[] party, bool isPainted = true, bool isCalm = false, bool hasBoss = true, float height = 1871, int enemyHealth = 0, bool isRested = false, int? phoneOf = null)
        {
            _isRoom = phoneOf != null;
            _isRested = isRested;
            var whole = FightOrder.Test(Config, 2).Start(Config);
            var hero = whole.Setup.Players[0];
            var players = party.Select((element, i) => whole.Setup.Players[i] with
            {
                PlayerSlot = _isRoom ? i : whole.Setup.Players[i].PlayerSlot,
                UnitSlot = _isRoom ? 0 : whole.Setup.Players[i].UnitSlot,
                Unit = hero.Unit with { Element = element, MaxHealth = 1_000_000_000, Passives = Array.Empty<EffectConfig>(), Actions = hero.Unit.Actions.Select(a => a with { Element = element, GaugeCostMilli = 0, CooldownTicks = a.Slot != ActionSlot.Basic ? 0 : isRested ? 100_000 : a.CooldownTicks }).ToArray() },
                Auto = new AutoSetup { Modes = Enumerable.Repeat(AutoMode.Off, AutoState.Slots).ToArray() },
            }).ToArray();
            var enemy = whole.Setup.Waves.SelectMany(w => w.Enemies).First(e => e.Unit.IsBoss == hasBoss);
            var place = whole.Setup.Players.Length + whole.Setup.Waves.SelectMany(w => w.Enemies).ToList().IndexOf(enemy);
            var setup = whole.Setup with { Players = players, Waves = new[] { new WaveSetup { Enemies = new[] { enemy with { Unit = enemy.Unit with { MaxHealth = enemyHealth > 0 ? enemyHealth : 1_000_000_000_000, Passives = Array.Empty<EffectConfig>(), Actions = Array.Empty<ActionConfig>() } } } } } };
            Fight = new Fight(whole.Rules, setup, 1, party.Select(_ => "u01").Append(whole.Figures[place].Id).ToArray(), Config.Combat.Auto.SoloSpeeds);
            Layout = new FieldLayout(1080, height, 0, Fight.Rules.Movement.FieldWidthMilli, Fight.Rules.Movement.FieldDepthMilli);
            Motion = new MotionShow(Fight, Config, id => id == "u01" ? Sheets.Value : null, Said.Add);
            Bodies = new BodyShow(Fight, Motion, id => id == "u01" ? Sheets.Value : null);
            Bodies.Fit(Layout, 1);
            Effects = new EffectShow(Fight, new EffectBook(Fight, _ => null, element => element == Element.Neutral ? null : File.ReadAllText(InRepo($"client/Assets/Art/Effects/Resources/StandInEffects/{element.ToString().ToLowerInvariant()}/animation.json")), Said.Add));
            if (isPainted) Effects.Painted = Painted = new PaintedShow(Fight, Motion, Bodies, Book, phoneOf ?? 0);
            Show = new ImpactShow(Fight, Config.Impact!, Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, phoneOf ?? 0, Effects) { ReducedFlashes = isCalm };
            Show.Follow(Motion, Bodies);
            Show.Fit(Layout);
            Fight.SkipMoment();
        }

        private readonly bool _isRested, _isRoom;

        public static GameConfig Config => Shipped.Value;
        /// <summary>His shape and size in film 7 (ruling R105), measured by tools/motion/check.py.</summary>
        public static FoeOutline GiantOfTheFilm => Film.Value;
        public static PaintedBook Book => Read.Value;
        public static string Folder => InRepo("client/Assets/Art/Effects/Resources/PaintedEffects/fire/");

        public Fight Fight { get; }
        public FieldLayout Layout { get; }
        public MotionShow Motion { get; }
        public BodyShow Bodies { get; }
        public EffectShow Effects { get; }
        public PaintedShow Painted { get; } = null!;
        public ImpactShow Show { get; }
        public List<string> Said { get; } = new List<string>();
        public Figure Enemy => Fight.Figures[Fight.Figures.Count - 1];

        public void Tap(int hero, InputAction action) => Fight.Press(_isRoom ? new BattleInput(0, hero, 0, action) : new BattleInput(0, 0, hero, action));

        public void Next()
        {
            Fight.Pass(Picture);
            Show.Draw(Picture);
            while (Show.TakeSound(out _)) { }
        }

        /// <summary>One ability of the first hero, from its first picture to its last. Null: his basic attack comes by itself.</summary>
        /// <param name="look">In each picture, with what he plays.</param>
        public void Perform(InputAction? tap, MotionAction action, Action<SheetPlay> look)
        {
            for (var i = 0; i < (_isRested && tap != null ? 180 : 30); i++) Next();
            if (tap is { } one) Tap(0, one);
            var began = false;
            for (var i = 0; i < 1200; i++)
            {
                Next();
                var play = Motion.Of(0);
                if (play?.Action == action) (began, _) = (true, 0);
                else if (began) return;
                if (began) look(play!);
            }
            throw new InvalidOperationException($"{action} {(began ? "never ended" : "never came")}: {string.Join("; ", Said)}");
        }

        public IEnumerable<EffectQuad> Quads => Effects.Under.Quads.Take(Effects.Under.Count).Concat(Effects.Over.Quads.Take(Effects.Over.Count));

        public static string InRepo(string path)
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "strings"))) folder = folder.Parent;
            return Path.Combine(folder!.FullName, path);
        }
    }
}
