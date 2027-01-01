using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Menu;
using Element = Game.Config.Element;

namespace Game.Quests
{
    /// <summary>One kind of enemy in a battle, and how many of it.</summary>
    public sealed class Foe
    {
        internal Foe(string id, string nameId, Element element, bool isBoss, bool isStrong, int count) =>
            (Id, NameId, Element, IsBoss, IsStrong, Count) = (id, nameId, element, isBoss, isStrong, count);

        /// <summary>Of his row in config/enemies.json.</summary>
        public string Id { get; }
        public string NameId { get; }
        public Element Element { get; }
        public bool IsBoss { get; }

        /// <summary>No boss, but more than one of many.</summary>
        public bool IsStrong { get; }
        public int Count { get; }

        /// <summary>fire, as the look calls it.</summary>
        public string Sign => Foes.SignOf(Element);
    }

    /// <summary>Who waits in a stage and what they are weak to. All of it is read from the config.</summary>
    public static class Foes
    {
        /// <summary>Those of one battle, from 0, in the order of the config. Several with one name and element are one line.</summary>
        public static Foe[] Of(MenuDesk desk, Stage stage, int wave) => stage.Waves[wave].Enemies
            .Select(s => (IsBoss: s.Boss != null, Row: desk.Config.Tables.EnemyTable.FindById(s.Boss == null ? s.Enemy! : desk.Config.Tables.BossTable.FindById(s.Boss).Enemy)))
            .GroupBy(s => (Name: NameOf(s.Row.Id), s.Row.Element, s.IsBoss))
            .Select(g => new Foe(g.First().Row.Id, g.Key.Name, g.Key.Element, g.Key.IsBoss, g.First().Row.Kind != EnemyKind.Mob, g.Count())).ToArray();

        public static Foe[] Last(MenuDesk desk, Stage stage) => Of(desk, stage, stage.Waves.Count - 1);

        /// <summary>Whom the stage is about: the boss of its last battle, or the one strong enemy there. Null: they are all alike.</summary>
        public static Foe? ChiefOf(MenuDesk desk, Stage stage)
        {
            var last = Last(desk, stage);
            return last.FirstOrDefault(f => f.IsBoss) ?? (last.Count(f => f.IsStrong) == 1 && last.Single(f => f.IsStrong) is { Count: 1 } strong ? strong : null);
        }

        /// <summary>What hurts the chief more, by the same table as the fight. Without a chief: what hurts all of the last battle. Empty: nothing does.</summary>
        public static Element[] WeakTo(MenuDesk desk, Stage stage)
        {
            var who = ChiefOf(desk, stage) is { } chief ? new[] { chief } : Last(desk, stage);
            var beats = desk.Config.Combat.Elements.Beats;
            return beats.Select(b => b.Attacker).Distinct().Where(a => who.All(f => beats.Any(b => b.Attacker == a && b.Target == f.Element))).ToArray();
        }

        /// <summary>
        /// His picture, or null: then the sign of his element stands there. Every boss is the painted giant, as in the fight (PaintedGiant). All others stand there as in the fight too, out of the same
        /// drawings (Preview~/foes.py): the knight of a fifth stage is the captain.
        /// </summary>
        public static string? Face(MenuDesk desk, Stage stage, Foe foe)
        {
            if (foe.IsBoss) return "boss";
            if (!(EnemyFigures.BodyOf(foe.Id) is { } body)) return null;
            if (body == EnemyBody.Knight && EnemyFigures.HasCaptain(desk.Config, stage.Id)) body = EnemyBody.Captain;
            return EnemyFigures.PictureOf(body, (Sim.Element)Enum.Parse(typeof(Sim.Element), foe.Element.ToString())) is { } sheet ? "foe_" + sheet.Substring(sheet.IndexOf('/') + 1) : null;
        }

        public static string SignOf(Element element) => element.ToString().ToLowerInvariant();

        /// <summary>en_tide_hound_l20 is called as en_tide_hound: one name for all levels (BattleOverlay, FightWords).</summary>
        private static string NameOf(string id)
        {
            var level = id.LastIndexOf("_l", StringComparison.Ordinal);
            return "enemy." + (level > 0 && id.Length > level + 2 && id.Skip(level + 2).All(char.IsDigit) ? id.Substring(0, level) : id);
        }
    }
}
