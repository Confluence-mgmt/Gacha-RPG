using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;

namespace Game.BattleView
{
    /// <summary>
    /// Where a team stands in the picture before it goes to fight, in the order of the party. Only here: the sim has its own places
    /// (combat.battle.partyPlaces) and never hears of these. The order is the same as there, who is nearer and who is further ahead, but figures
    /// have weapons and shields, and a tank is 350 pixels wide. FieldTests.NobodyIsCutOff tries every hero in every place.
    /// </summary>
    internal static class Stands
    {
        // On a canvas 1080 wide the back column stands at 834: a scythe or tail of 246 behind its hero ends at the glass. The front one stands at 618. The nearest one
        // stands a step ahead, at 780, because the Auto button is right behind him (FieldTests.AutoLiesOnNobody).
        private static readonly (float X, float Row)[] Alone = { (8_267, 667), (3_467, 0), (8_267, 2_500), (4_200, 4_000) };

        // Two teams face each other on 1080 units, 350 for a tank. So they do not mirror each other: where one team has somebody ahead, the other has
        // a gap. One of mine and one of theirs stand in the middle, the rest at the edges. Found by a search over all ten heroes in every place.
        private static readonly (float X, float Row)[] Mine = { (8_301, 604), (3_689, 0), (3_557, 2_308), (3_790, 4_000) }, Theirs = { (3_467, 1_845), (3_622, 0), (8_282, 2_643), (3_467, 4_000) };

        public static void Give(IReadOnlyList<Figure> figures, int fieldWidth)
        {
            // The one enemy team there is: the defenders of the Arena are units of a player.
            var isTeam = figures.Any(f => f.IsEnemy && !f.Id.StartsWith("en_", StringComparison.Ordinal));
            Give(figures.Where(f => !f.IsEnemy), isTeam ? Mine : Alone, isTeam ? 0 : -1, x => x);
            if (isTeam) Give(figures.Where(f => f.IsEnemy), Theirs, 2, x => fieldWidth - x);
        }

        /// <param name="middle">The stand in the middle, 3,300 ahead of its place. No other one is so far away. -1: there is none.</param>
        private static void Give(IEnumerable<Figure> side, (float X, float Row)[] stands, int middle, Func<float, float> across)
        {
            var team = side.Take(stands.Length).ToList();
            var who = middle >= 0 && middle < team.Count ? InTheMiddle(team, middle) : middle;
            for (var i = 0; i < team.Count; i++)
            {
                var (x, row) = stands[i == who ? middle : i == middle ? who : i];
                team[i].StandAt((across(x), row));
            }
        }

        /// <summary>
        /// Who changes places with the one in the middle. Whoever strikes from afar begins at once and does not walk, so from there she would have to
        /// glide back in her first blow, before those who run at her (SidesTests.WhoeverStrikesKeepsHisGround). One who goes to the enemies stands there: the
        /// nearest one, else who is fast. Every hero fits in every stand (FieldTests.TwoTeamsFaceEachOther).
        /// </summary>
        private static int InTheMiddle(List<Figure> team, int middle)
        {
            bool Goes(int i) => StyleOf(i) is MovementStyle.Melee or MovementStyle.Dash;
            MovementStyle StyleOf(int i) => team[i].Unit.Config.Movement.Style;
            if (Goes(middle)) return middle;
            float Ahead(Figure f) => f.IsEnemy ? -f.XAt(1) : f.XAt(1);
            var first = team.Max(Ahead);
            return Enumerable.Range(0, team.Count).Where(Goes).OrderBy(i => Ahead(team[i]) >= first ? 0 : StyleOf(i) == MovementStyle.Dash ? 1 : 2).DefaultIfEmpty(middle).First();
        }
    }
}
