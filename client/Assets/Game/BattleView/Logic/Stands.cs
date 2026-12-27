using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.BattleView
{
    /// <summary>
    /// Where a team stands in the picture before it goes to fight, in the order of the party. Only here: the sim has its own places
    /// (combat.battle.partyPlaces) and never hears of these. The order is the same as there, who is nearer and who is further ahead, but figures
    /// have weapons and shields, and a tank is 350 pixels wide. FieldTests.NobodyIsCutOff tries every hero in every place.
    /// </summary>
    internal static class Stands
    {
        // On a canvas 1080 wide the back column stands at 834: a scythe or tail of 246 behind its hero ends at the glass. The front one stands at 618.
        private static readonly (float X, float Row)[] Alone = { (8_267, 667), (3_467, 0), (8_267, 2_500), (3_467, 4_000) };

        // Two teams face each other. The front columns stand at 666 and 682, so that 252 are left in the back and 284 in front between the teams.
        private static readonly (float X, float Row)[] Mine = { (7_200, 600), (3_467, 0), (6_844, 2_667), (3_467, 4_000) }, Theirs = { (7_200, 600), (3_467, 0), (6_844, 2_417), (3_467, 4_000) };

        public static void Give(IReadOnlyList<Figure> figures, int fieldWidth)
        {
            // The one enemy team there is: the defenders of the Arena are units of a player.
            var isTeam = figures.Any(f => f.IsEnemy && !f.Id.StartsWith("en_", StringComparison.Ordinal));
            int mine = 0, theirs = 0;
            foreach (var figure in figures)
            {
                if (figure.IsEnemy && !isTeam) continue;
                var place = figure.IsEnemy ? theirs++ : mine++;
                if (place >= Alone.Length) continue;
                var (x, row) = (figure.IsEnemy ? Theirs : isTeam ? Mine : Alone)[place];
                figure.StandAt((figure.IsEnemy ? fieldWidth - x : x, row));
            }
        }
    }
}
