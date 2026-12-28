using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Sim;
using ActionSlot = Game.Sim.ActionSlot;
using Desk = Game.BattleOverlay.Tests.Desk;

namespace Game.Impact.Tests
{
    /// <summary>The effects as the game has them, with the lists and shapes that go into a build.</summary>
    internal static class Attacks
    {
        public static readonly Element[] Elements = { Element.Fire, Element.Water, Element.Earth, Element.Light, Element.Dark };

        private static readonly Lazy<byte[]> Painted = new Lazy<byte[]>(EffectAtlas.Paint);

        public static byte[] Atlas => Painted.Value;

        private static readonly ConcurrentDictionary<Element, string> StandIns = new ConcurrentDictionary<Element, string>();

        /// <summary>Read once: each stage of a test asks for all five.</summary>
        public static string StandIn(Element element) => StandIns.GetOrAdd(element, _ => File.ReadAllText(Path.Combine(Fights.Project, "client/Assets/Art/Effects/Resources/StandInEffects", element.ToString().ToLowerInvariant(), "animation.json")));

        /// <summary>Not in git.</summary>
        public static string Picture(string name) => Path.Combine(Fights.Project, "client/Build/effects", name);

        public static EffectBook Book(Fight fight) => new EffectBook(fight, _ => null, element => element == Element.Neutral ? null : StandIn(element), text => throw new InvalidOperationException(text));

        public static EffectShow Of(Fight fight) => new EffectShow(fight, Book(fight));

        /// <summary>How much of this one is here, and how hot. From its middle, in units of the canvas, y up.</summary>
        public static (float There, float Hot) At(in EffectQuad quad, float right, float up)
        {
            var turn = -quad.Turn * (float)Math.PI / 180;
            return At(quad, right, up, (float)Math.Cos(turn), (float)Math.Sin(turn));
        }

        /// <summary>The same for many places of one quad: with its turn, backwards.</summary>
        public static (float There, float Hot) At(in EffectQuad quad, float right, float up, float cos, float sin)
        {
            float u = (((right * cos) - (up * sin)) / quad.Width) + .5f, v = (((right * sin) + (up * cos)) / quad.Height) + .5f;
            if (!(u >= 0) || u >= 1 || !(v >= 0) || v >= 1) return default;
            if (quad.IsMirrored) u = 1 - u;
            var (x, y, size) = EffectAtlas.PlaceOf(quad.Cell);
            var at = (((y + (int)(v * size)) * EffectAtlas.Width) + x + Math.Min(size - 1, (int)(u * size))) * 2;
            return (Atlas[at] / 255f, Atlas[at + 1] / 255f);
        }

        /// <summary>The party with other elements, so that all five of them have their turn.</summary>
        public static Func<BattleSetup, BattleSetup> With(params Element[] elements) => setup => setup with
        {
            Players = setup.Players.Select((p, i) => p with { Unit = p.Unit with { Element = elements[i % elements.Length] } }).ToArray(),
        };

        /// <summary>Both sides have this one, so that a picture shows nothing else.</summary>
        public static BattleSetup All(BattleSetup setup, Element element)
        {
            return setup with
            {
                Players = setup.Players.Select(p => p with { Unit = Turned(p.Unit) }).ToArray(),
                Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = Turned(e.Unit) }).ToArray() }).ToArray(),
            };

            UnitConfig Turned(UnitConfig unit) => unit with { Element = element, Actions = unit.Actions.Select(a => a with { Element = element }).ToArray() };
        }

        /// <summary>Taps the Arts of whoever can, one after the other, as fast as a finger does it.</summary>
        public static Action Tapping(Fight fight, int player = 0)
        {
            var (next, wait) = (0, 0);
            return () =>
            {
                if (--wait > 0 || fight.IsOver) return;
                for (var i = 0; i < 4; i++)
                {
                    var figure = fight.Figures[(next + i) % 4];
                    var setup = figure.Unit.Setup;
                    if (setup.PlayerSlot != player || !figure.Unit.Alive || figure.Unit.Action.Phase != ActionPhase.None) continue;
                    foreach (var level in new[] { InputAction.SuperArts, InputAction.TrueArts, InputAction.Arts })
                        fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, level));
                    (next, wait) = ((next + i + 1) % 4, 12);
                    return;
                }
            };
        }

        /// <summary>Arts cost nothing and are ready at once, and whoever is hit lives long: the worst that a finger can do.</summary>
        public static BattleSetup Endless(BattleSetup setup) => setup with
        {
            Players = setup.Players.Select(p => p with { Unit = Free(p.Unit) }).ToArray(),
            Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = e.Unit with { MaxHealth = e.Unit.MaxHealth * 200 } }).ToArray() }).ToArray(),
        };

        /// <summary>The test fight without the battles before its last one.</summary>
        public static Fight AgainstTheBoss(ulong seed, Func<BattleSetup, BattleSetup> change)
        {
            var whole = Fights.Start(seed);
            var setup = change(whole.Setup);
            var others = setup.Waves.TakeWhile(w => !w.Enemies.Any(e => e.Unit.IsBoss)).ToArray();
            var ids = whole.Figures.Select(f => f.Id).ToList();
            ids.RemoveRange(setup.Players.Length, others.Sum(w => w.Enemies.Length));
            var wave = setup.Waves[others.Length];
            ids.RemoveRange(setup.Players.Length + wave.Enemies.Length, ids.Count - setup.Players.Length - wave.Enemies.Length);
            var fight = new Fight(whole.Rules, setup with { Waves = new[] { wave } }, seed, ids.ToArray(), Fights.Config.Combat.Auto.SoloSpeeds);
            fight.SkipMoment();
            return fight;
        }

        /// <summary>Only the first one of the party has more than his basic attack: his Arts, every few seconds.</summary>
        public static BattleSetup OnlyOneArts(BattleSetup setup) => setup with
        {
            Players = setup.Players.Select((p, i) => p with { Unit = Plain(p.Unit, i == 0) }).ToArray(),
            Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = Plain(e.Unit, false) }).ToArray() }).ToArray(),
        };

        private static UnitConfig Plain(UnitConfig unit, bool hasArts) => unit with { Actions = unit.Actions.Where(a => a.Slot == ActionSlot.Basic || (hasArts && a.Slot == ActionSlot.Arts)).Select(a => a.Slot == ActionSlot.Arts ? a with { CooldownTicks = 120 } : a).ToArray() };

        private static UnitConfig Free(UnitConfig unit) => unit with
        {
            MaxHealth = unit.MaxHealth * 200,
            Actions = unit.Actions.Select(a => ImpactRows.IsArts(a.Slot) ? a with { GaugeCostMilli = 0, CooldownTicks = 0 } : a).ToArray(),
        };
    }
}
