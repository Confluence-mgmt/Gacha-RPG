using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using Game.Strings;
using EffectKind = Game.Sim.EffectKind;
using EffectTarget = Game.Sim.EffectTarget;

namespace Game.BattleOverlay.Tests
{
    /// <summary>Real fights on the shipped config, and the same with a change where the config has no example.</summary>
    internal static class Fights
    {
        public const float Picture = 1f / 60;

        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(InRepo("config"))));

        public static GameConfig Config => Shipped.Value;

        public static StringTable Texts()
        {
            // All files, as the game reads them: one word in two of them is found out here too.
            var repo = InRepo("");
            return WordFiles.LoadAsync(WordFiles.In(repo), f => Task.FromResult(File.ReadAllText(Path.Combine(repo, f))), p => throw new InvalidOperationException(p)).Result;
        }

        /// <param name="change">What this fight has that the shipped one has not.</param>
        /// <param name="rules">The same for the rules.</param>
        public static Fight Start(ulong seed = 1, Func<BattleSetup, BattleSetup>? change = null, Func<BattleConfig, BattleConfig>? rules = null)
        {
            var order = FightOrder.Test(Config, seed).Start(Config);
            var fight = change == null ? order : new Fight(rules?.Invoke(order.Rules) ?? order.Rules, change(order.Setup), seed, order.Figures.Select(f => f.Id).ToArray(), Config.Combat.Auto.SoloSpeeds);
            fight.SkipMoment();
            return fight;
        }

        /// <summary>Nobody uses anything by himself, the battle of the boss is the only one, and the second hero has a state of 20 seconds.</summary>
        public static Fight WithAState()
        {
            var lights = new EffectConfig { Id = 902, Kind = EffectKind.Stance, Target = EffectTarget.Self, DurationTicks = 600 };
            var order = Start(1);
            var last = order.Setup.Waves[^1];
            var setup = WithUnit(WithoutAuto(order.Setup) with { Waves = new[] { last } }, 1, u => u with
            {
                Actions = u.Actions.Select(a => a.Slot == ActionSlot.TrueArts ? a with { Hits = Array.Empty<HitConfig>(), Effects = new[] { lights } } : a).ToArray(),
            });
            var ids = order.Figures.Take(setup.Players.Length).Concat(order.Figures.Skip(order.Figures.Count - last.Enemies.Length)).Select(f => f.Id).ToArray();
            var fight = new Fight(order.Rules, setup, 1, ids, Config.Combat.Auto.SoloSpeeds);
            fight.SkipMoment();
            return fight;
        }

        /// <summary>The first unit's first item heals one ally, whom the player may choose.</summary>
        public static BattleSetup WithADraughtForOne(BattleSetup setup) => WithUnit(setup, 0, unit => unit with
        {
            Actions = unit.Actions.Select(a => a.Slot != ActionSlot.Equip1 ? a : a with
            {
                Hits = Array.Empty<HitConfig>(),
                Effects = new[] { new EffectConfig { Id = 900, Kind = EffectKind.Heal, Target = EffectTarget.LowestHealthAlly, Amount = 700 } },
            }).ToArray(),
        });

        /// <summary>Nobody of the party does anything by itself but the basic attack.</summary>
        public static BattleSetup WithoutAuto(BattleSetup setup) => setup with
        {
            Players = setup.Players.Select(p => p with { Auto = new AutoSetup { Modes = Enumerable.Repeat(AutoMode.Off, AutoState.Slots).ToArray() } }).ToArray(),
        };

        /// <summary>
        /// Everybody saves for true_arts, as a player may choose it. New units did so by themselves until T-237, and the tests that count on such a fight say so with this. What a test finds only in fights
        /// with Arts stands in the pull request of T-237.
        /// </summary>
        public static BattleSetup Saving(BattleSetup setup) => setup with { Players = setup.Players.Select(p => p with { Auto = p.Auto with { Arts = p.Auto.Arts ?? Game.Sim.AutoArts.TrueArts } }).ToArray() };

        public static BattleSetup WithUnit(BattleSetup setup, int slot, Func<UnitConfig, UnitConfig> change) => setup with
        {
            Players = setup.Players.Select((p, i) => i == slot ? p with { Unit = change(p.Unit) } : p).ToArray(),
        };

        public static BattleSetup WithBoss(BattleSetup setup, Func<UnitSetup, UnitSetup> change) => setup with
        {
            Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e.Unit.IsBoss ? change(e) : e).ToArray() }).ToArray(),
        };

        /// <summary>The boss lives long enough to be looked at, whatever the items of the config do to it.</summary>
        public static BattleSetup WithALastingBoss(BattleSetup setup) => WithBoss(setup, b => b with { Unit = b.Unit with { MaxHealth = b.Unit.MaxHealth * 20 } });

        /// <summary>Until something is so, and never longer than a fight can last.</summary>
        public static void PlayUntil(this Fight fight, Func<bool> isSo, Action? eachPicture = null)
        {
            for (var i = 0; i < 1200 * 60; i++)
            {
                if (isSo()) return;
                fight.Pass(Picture);
                eachPicture?.Invoke();
            }
            throw new InvalidOperationException("it never came");
        }

        public static string InRepo(string path)
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "strings"))) folder = folder.Parent;
            return Path.Combine(folder!.FullName, path);
        }
    }
}
