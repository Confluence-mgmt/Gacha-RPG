using System;
using System.Linq;
using Game.Config;
using Game.Sim.FromConfig;
using Game.Strings;
using Game.UiKit;

namespace Game.BattleView
{
    /// <summary>The black in which a fight begins, over its first ticks. It only goes: whoever pauses in the middle of it and goes on does not see it go black a second time.</summary>
    public sealed class StageBlack
    {
        private float _left = 1;

        public float At(double time, bool isHeld) => _left = Math.Min(_left, StageCard.BlackAt(time, isHeld));
    }

    /// <summary>The black card before the fight (docs/REFERENCE_TOUR.md, "Before the fight"): the stars and the name of the stage between two lines, while it loads.</summary>
    public static class StageCard
    {
        /// <summary>So long it stands at least, so that it can be read. A fight that the server runs waits for nobody: there it stands only while it loads.</summary>
        public const float LeastSeconds = 2;

        /// <summary>The same for a fight that follows by itself: the player has read it with the first one, and waits for nothing but the change of the scene.</summary>
        public const float AgainSeconds = .5f;

        /// <summary>The black goes in the first ticks of the fight, while the party is not there yet. One single change from dark to light, before any effect: no flash.</summary>
        public const float GoesInTicks = 8;

        /// <summary>How long this one stands at least. Only where a player chose a stage has he something to read, and only a fight of his own can wait for him. Null: the test fight.</summary>
        public static float SecondsFor(FightOrder? order) => order == null || order.Together != null ? 0 : order.FollowsByItself ? AgainSeconds : LeastSeconds;

        private const int MostStars = 10;

        /// <summary>It stands in the words of the arena, strings/text/arena.en.json, and not among those of this screen.</summary>
        private const string Arena = "arena.title";

        /// <summary>How black it is, on the clock of the fight. A fight that is held is to be seen: the player paused it, or it waits for a picture.</summary>
        public static float BlackAt(double time, bool isHeld) => isHeld ? 0 : Math.Min(1, Math.Max(0, 1 - ((float)time / GoesInTicks)));

        /// <summary>One for each ten levels of the party that it is made for, as in the lists of the menus (Quests, Stages.Stars). 0: nobody knows this stage, or it is the arena.</summary>
        public static int StarsOf(GameConfig config, string stage) =>
            config.Tables.StageTable.All.FirstOrDefault(s => s.Id == stage) is { } row ? Math.Max(1, Math.Min(MostStars, ((row.Level ?? 1) + 9) / 10)) : 0;

        /// <summary>As the fight itself calls it (BattleOverlay, FightWords.NameOfStage). Nothing when nobody knows it: then the card has only its stars.</summary>
        public static string NameOf(GameConfig config, StringTable words, string stage)
        {
            if (stage == ArenaSetup.StageId) return words.Text(Arena);
            if (config.Tables.StageTable.All.FirstOrDefault(s => s.Id == stage) is not { } row) return "";
            if (row.Story?.HardOf is { } normal) return words.Text(TextIds.Hard, ("stage", Known(words, "stage." + normal)));
            if (row.Story != null || row.Daily != null) return Known(words, "stage." + stage);
            var last = row.Waves[row.Waves.Count - 1].Enemies[0];
            var enemy = last.Enemy ?? config.Tables.BossTable.All.First(b => b.Id == last.Boss).Enemy;
            var level = enemy.LastIndexOf("_l", StringComparison.Ordinal);
            return Known(words, "enemy." + (level > 0 && enemy.Skip(level + 2).All(char.IsDigit) ? enemy.Substring(0, level) : enemy));
        }

        /// <summary>For a KitScreen, in the middle of every glass.</summary>
        public static ScreenLayout Make(GameConfig config, StringTable words, string stage)
        {
            var stars = StarsOf(config, stage);
            return new ScreenLayout("card", new[]
            {
                Part("Line above", "art", 90, 1046, 900, 4, e => (e.Art, e.Tint) = ("line", "star")),
                Part("Stars", "star-row", 540 - (stars * 28), 1088, Math.Max(1, stars) * 56, 56, e => e.Count = e.Max = stars),
                Part("Name", "text", 60, 1168, 960, 96, e => (e.Text, e.Role, e.Align) = (NameOf(config, words, stage), "title", "center")),
                Part("Line below", "art", 90, 1302, 900, 4, e => (e.Art, e.Tint) = ("line", "star")),
            }.Where(e => stars > 0 || e.Id != "Stars").ToArray());
        }

        private static string Known(StringTable words, string id) => words.HasName(id) ? words.Name(id) : "";

        private static UiKit.Element Part(string id, string part, float x, float y, float wide, float high, Action<UiKit.Element> more)
        {
            var made = new UiKit.Element { Id = id, Part = part, Numbers = new[] { x, y, wide, high }, At = "middle" };
            more(made);
            return made;
        }
    }
}
