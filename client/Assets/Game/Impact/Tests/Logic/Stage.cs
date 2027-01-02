using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Desk = Game.BattleOverlay.Tests.Desk;

namespace Game.Impact.Tests
{
    internal static class Fights
    {
        /// <summary>
        /// All tests of a class side by side, on as many processors as there are: they look at pictures for minutes, and none changes what another one
        /// sees (T-167). What they keep for each other can be asked by many at once. Not in Unity, whose tests belong to its main thread.
        /// </summary>
#if UNITY_5_3_OR_NEWER
        public const ParallelScope AtOnce = ParallelScope.None;
#else
        public const ParallelScope AtOnce = ParallelScope.Self | ParallelScope.Children;
#endif

        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() =>
        {
            // The desk of the overlay learns each kind of letters when it is asked for it first, and may not be asked by two at once then.
            foreach (var role in Desk.Look.Roles) Desk.Width(" ", role);
            return ConfigLoader.Load(ConfigFiles.FromFolder(Config_()));
        });

        public static GameConfig Config => Shipped.Value;

        public static Fight Start(ulong seed, Func<BattleSetup, BattleSetup>? change = null, bool skip = true)
        {
            var fight = FightOrder.Test(Config, seed).Start(Config);
            if (change != null) fight = new Fight(fight.Rules, change(fight.Setup), seed, fight.Figures.Select(f => f.Id).ToArray(), change == OfTwoPlayers ? Config.Combat.Auto.CoopSpeeds : Config.Combat.Auto.SoloSpeeds);
            if (skip) fight.SkipMoment();
            return fight;
        }

        /// <summary>The last one of the party belongs to somebody else.</summary>
        public static BattleSetup OfTwoPlayers(BattleSetup setup) => setup with
        {
            Players = setup.Players.Select((p, i) => i < 3 ? p : p with { PlayerSlot = 1, UnitSlot = 0 }).ToArray(),
        };

        /// <summary>One unit each.</summary>
        public static BattleSetup OfFourPlayers(BattleSetup setup) => setup with { Players = setup.Players.Select((p, i) => p with { PlayerSlot = i, UnitSlot = 0 }).ToArray() };

        /// <summary>
        /// The health of the enemies on the day this was written, whatever the balance makes of it later (T-147). For a test that needs a fight which comes to
        /// a certain moment, and not how strong anybody is.
        /// </summary>
        public static BattleSetup WithSetHealth(BattleSetup setup) => setup with
        {
            Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = e.Unit with { MaxHealth = e.Unit.IsBoss ? 561_600 : w.Enemies.Length == 1 ? 140_400 : 24_960 } }).ToArray() }).ToArray(),
        };

        /// <summary>One whose Break bar is empty soon.</summary>
        public static BattleSetup WithAWeakBoss(BattleSetup setup) => setup with
        {
            Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => !e.Unit.IsBoss ? e : e with { Unit = e.Unit with { MaxHealth = e.Unit.MaxHealth * 4, Break = e.Unit.Break with { BarMax = 50 } } }).ToArray() }).ToArray(),
        };

        /// <summary>One that strikes with all its might every few seconds.</summary>
        public static BattleSetup WithAnAngryBoss(BattleSetup setup) => setup with
        {
            Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => !e.Unit.IsBoss ? e : e with { Unit = e.Unit with { MaxHealth = e.Unit.MaxHealth * 4, Break = e.Unit.Break with { OrbTicks = 15 } } }).ToArray() }).ToArray(),
        };

        /// <summary>Each Arts of the party hits three times, half a second apart.</summary>
        public static BattleSetup WithLongArts(BattleSetup setup) => setup with
        {
            Players = setup.Players.Select(p => p with
            {
                Unit = p.Unit with
                {
                    Actions = p.Unit.Actions.Select(a => !ImpactRows.IsArts(a.Slot) || a.Hits.Length == 0 ? a : a with
                    {
                        DurationTicks = a.DurationTicks + 30,
                        Hits = new[] { 0, 15, 30 }.Select(later => a.Hits[0] with { AtTick = a.Hits[0].AtTick + later }).ToArray(),
                    }).ToArray(),
                },
            }).ToArray(),
        };

        public static void PlayUntil(Fight fight, Func<bool> isSo)
        {
            for (var i = 0; i < 1200 * 60 && !isSo(); i++) fight.Pass(Stage.Picture);
        }

        /// <summary>The folder of the whole project.</summary>
        public static string Project => Path.GetDirectoryName(Config_())!;

        private static string Config_()
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "strings"))) folder = folder.Parent;
            return Path.Combine(folder!.FullName, "config");
        }
    }

    /// <summary>A fight and what is shown of it, picture by picture, without a glass.</summary>
    internal sealed class Stage
    {
        public const float Picture = 1f / 60;

        private double _now;

        private Stage(Fight fight, SeenCutIns? seen, ImpactRules? rules = null, int player = 0)
        {
            Fight = fight;
            Layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            Show = new ImpactShow(fight, rules ?? Fights.Config.Impact!, Fights.Config.Combat.CutIn, seen ?? new SeenCutIns(null, _ => { }), player);
            Show.Fit(Layout);
        }

        public static Stage Of(Fight fight, SeenCutIns? seen = null, int player = 0) => new Stage(fight, seen, null, player);

        /// <summary>The party still comes in: time passes, and nobody hits anybody.</summary>
        /// <param name="rules">Null: the shipped ones.</param>
        public static Stage Quiet(ImpactRules? rules = null, Func<BattleSetup, BattleSetup>? change = null) => new Stage(Fights.Start(1, change, false), null, rules);

        public Fight Fight { get; }
        public FieldLayout Layout { get; }
        public ImpactShow Show { get; }
        public Figure Enemy => Fight.Figures.FirstOrDefault(f => f.IsEnemy && f.Unit.Present && f.Unit.Alive) ?? Fight.Figures.Last();
        public List<(Sound Sound, float Pitch, float Loud, double At)> Heard { get; } = new List<(Sound, float, float, double)>();

        /// <summary>How long the clock was held since the last cut-in began.</summary>
        public float Held { get; private set; }

        public void Next()
        {
            Fight.Pass(Picture);
            var isHeld = Fight.Clock.IsHeld;
            if (isHeld) Held += Picture;
            Show.Draw(Picture);
            _now += Picture;
            while (Show.TakeSound(out var sound)) Heard.Add((sound.Sound, sound.Pitch, sound.Loud, _now));
        }

        public void Rest(float seconds)
        {
            for (var t = 0f; t < seconds; t += Picture) Next();
        }

        public void Until(Func<bool> isSo, Action? eachPicture = null)
        {
            for (var i = 0; i < 1200 * 60; i++)
            {
                if (isSo()) return;
                Next();
                eachPicture?.Invoke();
            }
            throw new InvalidOperationException("it never came");
        }

        /// <summary>Until the next one begins. Null: of any kind. One of a level that this fight does not have is called.</summary>
        public void UntilCutIn(ActionSlot? level = null)
        {
            Until(() => !Show.CutIn.IsOn && !Fight.Clock.IsHeld);
            Heard.Clear();
            if (level is { } wanted)
            {
                Rest(1);
                Until(() => !Show.CutIn.IsOn && !Fight.Clock.IsHeld);
                Heard.Clear();
                Show.Call(1, wanted);
                Held = 0;
                Next();
                return;
            }
            Until(() =>
            {
                Held = 0;
                return Show.CutIn.IsOn;
            });
        }

        public int Count(ImpactPicture picture) => Show.Field.Concat(Show.Over).Count(p => p.Picture == picture && p.Alpha > 0 && !p.IsGhost);
        public Piece One(ImpactPicture picture) => Show.Over.Single(p => p.Picture == picture && p.Alpha > 0 && !p.IsGhost);

        /// <summary>What covers at least half of the field, but the figure: counted from what is drawn, not from what the code says about itself.</summary>
        public int Layers => Show.Field.Concat(Show.Over).Count(p => p.Alpha > 0 && Covers(p) && p.Picture != ImpactPicture.FigureBack && p.Picture != ImpactPicture.FigureBody && p.Picture != ImpactPicture.FigureFront)
            + (Fight.Moment.DarkAtTime(Fight.Clock.Time) > 0 ? 2 : 0);

        /// <summary>The light of a heavy blow. Since T-264 it lies round the blow and fades, and is no even sheet over the whole field.</summary>
        public float ScreenLight => Show.Field[HitShow.ScreenAt].Alpha;
        public float Dark => Show.Field.Where(p => p.Picture == ImpactPicture.Square && p.Tint == Night).Sum(p => p.Alpha);
        public int Shards => Show.Over.Count(p => p.Picture == ImpactPicture.Shard && p.Alpha > 0);

        /// <summary>The strongest light that is there now: on a target, over the field, round its edge, or a bright cut-in.</summary>
        public float Light => Show.Field.Concat(Show.Over).Where(p => p.Alpha > 0 && p.Tint != Night && !p.IsGhost
            && (p.Picture is ImpactPicture.Burst or ImpactPicture.Edge or ImpactPicture.Disc || (Covers(p) && p.Picture is ImpactPicture.Square or ImpactPicture.Panel)))
            .Select(p => p.Alpha).DefaultIfEmpty(0).Max();

        private const string Night = "night";

        private bool Covers(Piece p) => p.Width * p.Height > Layout.Width * Layout.FieldHeight / 2;
    }
}
