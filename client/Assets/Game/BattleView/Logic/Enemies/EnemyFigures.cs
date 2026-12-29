using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Config;
using Element = Game.Sim.Element;

namespace Game.BattleView
{
    /// <summary>The bodies we have drawings of. The captain is the knight with a crest.</summary>
    public enum EnemyBody { Hound, Shield, Mage, Knight, Captain }

    /// <summary>The drawings of a body, in the order in which they lie in its picture. Breath is the first one a moment later.</summary>
    public enum EnemyPose { Stand, Breath, Windup, Strike, Struck, Down }

    /// <summary>
    /// Which body in which colors stands for a row of config/enemies.json. The ids keep their old last words, the figures follow docs/CAMPAIGN.md, part 4: a "crab" is the one behind the shield, a "moth" the mage who floats.
    /// </summary>
    public static class EnemyFigures
    {
        /// <summary>One picture holds three drawings beside each other and two rows of them, each on ground of this size. art-src/worlds/pack.py has the same numbers: change both.</summary>
        public const int CellWide = 240, CellHigh = 192, Across = 3, Rows = 2, FeetX = 120, FeetY = 180;

        /// <summary>In every chapter the fifth stage has the captain in the place of the knight.</summary>
        private const int CaptainStage = 5;

        private static readonly Regex Last = new Regex(@"_(hound|crab|moth|knight)(_first|_l\d+)?\z");

        /// <summary>Null: there are no drawings of this one.</summary>
        public static EnemyBody? BodyOf(string id) => Last.Match(id).Groups[1].Value switch
        {
            "hound" => EnemyBody.Hound,
            "crab" => EnemyBody.Shield,
            "moth" => EnemyBody.Mage,
            "knight" => EnemyBody.Knight,
            _ => (EnemyBody?)null,
        };

        /// <summary>How many rows of pixels, from the highest of the body to the ground. A usual hero has 104. A weapon above the head is not counted, the comb of the captain and the air under the mage are.</summary>
        public static int RowsOf(EnemyBody body) => body switch { EnemyBody.Hound => 78, EnemyBody.Shield => 127, EnemyBody.Mage => 118, EnemyBody.Captain => 144, _ => 126 };

        /// <summary>
        /// How far a drawing reaches from the middle of his feet, in pixels of the art: behind him, and before him, where he looks. A mace, a staff and a slanted blade are not counted, the shield is.
        /// art-src/worlds/pack.py measures it, and EnemyFigureTests holds these numbers against that.
        /// </summary>
        public static (int Back, int Front) EdgesOf(EnemyBody body, EnemyPose pose) => body switch
        {
            EnemyBody.Shield => pose switch { EnemyPose.Windup => (54, 84), EnemyPose.Strike => (55, 102), EnemyPose.Struck => (57, 90), EnemyPose.Down => (89, 89), _ => (41, 73) },
            EnemyBody.Mage => pose switch { EnemyPose.Windup => (49, 41), EnemyPose.Strike => (76, 25), EnemyPose.Struck => (84, 26), EnemyPose.Down => (79, 79), _ => (57, 35) },
            EnemyBody.Knight or EnemyBody.Captain => pose switch { EnemyPose.Windup => (44, 55), EnemyPose.Strike => (59, 56), EnemyPose.Struck => (27, 71), EnemyPose.Down => (45, 62), _ => (59, 40) },
            _ => pose switch { EnemyPose.Windup => (80, 80), EnemyPose.Strike => (97, 96), EnemyPose.Struck => (78, 77), EnemyPose.Down => (85, 85), _ => (82, 81) },
        };

        /// <summary>The picture in Resources, or null when nobody drew this body in the colors of this element.</summary>
        public static string? PictureOf(EnemyBody body, Element element) => element == Element.Neutral ? null : $"Enemies/{body}_{element}".ToLowerInvariant().Replace("enemies/", "Enemies/");

        /// <summary>Where a drawing lies in the picture, from its top left.</summary>
        public static (int X, int Y) CellOf(EnemyPose pose) => ((int)pose % Across * CellWide, (int)pose / Across * CellHigh);

        /// <summary>Is the knight of this stage the captain? Asked by the place in the story, for he has no row of his own in the config.</summary>
        public static bool HasCaptain(GameConfig config, string stage) => config.Tables.StageTable.All.FirstOrDefault(s => s.Id == stage)?.Story?.Number == CaptainStage;

        /// <summary>Everybody who can be asked for: what the config has, and the captain of each of its knights.</summary>
        public static IEnumerable<(EnemyBody Body, Element Element)> Needed(IEnumerable<(string Id, Element Element)> enemies) => enemies.Where(e => BodyOf(e.Id) != null)
            .SelectMany(e => BodyOf(e.Id) == EnemyBody.Knight ? new[] { (EnemyBody.Knight, e.Element), (EnemyBody.Captain, e.Element) } : new[] { (BodyOf(e.Id)!.Value, e.Element) }).Distinct();
    }
}
