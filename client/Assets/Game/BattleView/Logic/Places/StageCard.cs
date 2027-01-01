using System;
using System.Collections.Generic;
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
        private float _left;

        /// <param name="isBehindACard">The card before the fight goes softly and shows the field: then nothing is black in between.</param>
        public StageBlack(bool isBehindACard = false) => _left = isBehindACard ? 0 : 1;

        public float At(double time, bool isHeld) => _left = Math.Min(_left, StageCard.BlackAt(time, isHeld));
    }

    /// <summary>
    /// The card before the fight, while it loads: the place of this fight, slowly moving, who waits there as a dark shape, and then the stars and the name come in. A tap goes on as soon as the fight is
    /// there. Before, it was a name on black, where nothing moved for two seconds (T-266). The pictures: BattleView/Preview~/card.py.
    /// </summary>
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

        /// <summary>A finger anywhere.</summary>
        public const string Anywhere = "Anywhere";

        /// <summary>The place is larger than every glass, so that it can move. It is as its picture is, 1180 x 1888.</summary>
        private const float Wide = 1640, High = Wide * 1888 / 1180;

        /// <summary>Where they stand, in a drawing 2340 high, and how large their pictures are shown.</summary>
        private const float Feet = 1330, FoeSize = .56f, GiantSize = .93f;

        /// <summary>So wide their row is at most, and so much lies between two of them.</summary>
        private const float Row = 1000, Between = 24;

        private const float Quiet = 12;

        /// <summary>In seconds: how long a shape and the words take to come, and when the words begin.</summary>
        private const float Comes = .5f, WordsFrom = .25f, StarEach = .07f;

        /// <summary>The pictures of Preview~/card.py: their sizes.</summary>
        private static readonly Dictionary<string, (float Wide, float High)> Foes = new Dictionary<string, (float, float)>(StringComparer.Ordinal)
        {
            ["card_foe_giant"] = (1080, 1064),
            ["card_foe_hound"] = (839, 419),
            ["card_foe_shield"] = (769, 674),
            ["card_foe_mage"] = (549, 699),
            ["card_foe_knight"] = (704, 659),
        };

        /// <summary>This player wants less movement. MenuPages says it.</summary>
        public static Func<bool> Still { get; set; } = () => false;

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

        /// <summary>Who waits there: a boss alone, or each kind once, at most three, and then those who come last. Of a fight against others nobody knows who, and then the place stands there alone.</summary>
        public static string[] FoesOf(GameConfig config, string stage)
        {
            if (stage == ArenaSetup.StageId || config.Tables.StageTable.All.FirstOrDefault(s => s.Id == stage) is not { } row) return Array.Empty<string>();
            if (row.Waves.Any(w => w.Enemies.Any(e => e.Boss != null))) return new[] { "card_foe_giant" };
            var kinds = row.Waves.SelectMany(w => w.Enemies).Select(e => EnemyFigures.BodyOf(e.Enemy ?? "") switch
            {
                EnemyBody.Hound => "card_foe_hound",
                EnemyBody.Shield => "card_foe_shield",
                EnemyBody.Mage => "card_foe_mage",
                EnemyBody.Knight => "card_foe_knight",
                _ => "",
            }).Where(p => p != "").Distinct().ToArray();
            return kinds.Skip(Math.Max(0, kinds.Length - 3)).ToArray();
        }

        /// <summary>For a KitScreen, on every glass.</summary>
        /// <param name="seconds">As it is then: a picture of it. It is opened as it is at 0, and Moving says how it goes on.</param>
        public static ScreenLayout Make(GameConfig config, StringTable words, string stage, float seconds = 100)
        {
            var card = new ScreenLayout("card", All(config, words, stage, seconds, false).ToArray());
            foreach (var e in card.Elements) e.Held = true; // it comes by Moving, and the place is there with the first picture
            return card;
        }

        /// <summary>Everything, so long after it has begun. The same parts at every time, so that whoever shows them only changes them.</summary>
        public static IEnumerable<UiKit.Element> All(GameConfig config, StringTable words, string stage, float seconds, bool isStill)
        {
            // The place drifts to one side and comes nearer, and never comes to an end: to and fro in twenty seconds.
            var drift = isStill ? 0 : (float)Math.Sin(seconds * Math.PI * 2 / 20);
            var near = isStill ? 1 : 1 + .05f * (1 - (float)Math.Cos(Math.Min(seconds, 10) * Math.PI / 10)) / 2;
            // Whoever wants less movement gets a quiet one: the place alone goes round slowly, 24 wide in 15 seconds. Nothing at all would look broken while a fight loads long.
            var (aslant, down) = isStill ? (Quiet * (float)Math.Cos(seconds * Math.PI * 2 / 15), Quiet * (float)Math.Sin(seconds * Math.PI * 2 / 15)) : (60 * drift, 0);
            yield return Part("Place", "art", 540 - Wide * near / 2 + aslant, 1170 - High * near / 2 + down, Wide * near, High * near, e => e.Art = "card_place_" + Place.Of(config, stage).Id);
            var foes = FoesOf(config, stage);
            // Beside each other, and each to be seen: together they are as wide as the glass at most.
            var room = Math.Min(FoeSize, (Row - Between * (foes.Length - 1)) / foes.Sum(f => Foes[f].Wide));
            var left = 540 - (foes.Sum(f => Foes[f].Wide) * room + Between * (foes.Length - 1)) / 2;
            for (var i = 0; i < foes.Length; i++)
            {
                var (size, (wide, high)) = (foes[i] == "card_foe_giant" ? GiantSize : room, Foes[foes[i]]);
                // They step in from the left, one after the other, and breathe. The place moves behind them, the other way.
                var came = isStill ? 1 : Ease((seconds - .07f * i) / Comes);
                var breath = isStill ? 0 : (float)Math.Sin((seconds + i * .7f) * Math.PI * 2 / 2.6);
                var middle = (foes.Length == 1 ? 520 : left + wide * size / 2) - 25 * drift - 420 * (1 - came);
                left += wide * size + Between;
                var tall = high * size * (1 + .012f * breath);
                yield return Part("Foe/" + (i + 1), "art", middle - wide * size / 2, Feet - tall, wide * size, tall, e => e.Art = foes[i]);
            }
            var stars = StarsOf(config, stage);
            // The lines grow out of the middle, the stars light up one by one, and the name comes in from the side.
            var line = Math.Max(4, 900 * (isStill ? 1 : Ease((seconds - .1f) / Comes)));
            var aside = isStill ? 0 : 1100 * (1 - Ease((seconds - WordsFrom) / Comes));
            yield return Part("Line above", "art", 540 - line / 2, 1480, line, 4, e => (e.Art, e.Tint) = ("line", "star"));
            if (stars > 0) yield return Part("Stars", "star-row", 540 - (stars * 28), 1514, stars * 56, 56, e => (e.Count, e.Max) = (isStill ? stars : Math.Max(0, Math.Min(stars, (int)((seconds - WordsFrom) / StarEach) + 1)), stars));
            yield return Part("Name", "text", 60 + aside, 1590, 960, 96, e => (e.Text, e.Role, e.Align) = (NameOf(config, words, stage), "title", "center"));
            yield return Part("Line below", "art", 540 - line / 2, 1712, line, 4, e => (e.Art, e.Tint) = ("line", "star"));
            yield return Part("Tap", "text", 60, 1750, 960, 64, e => (e.Text, e.Role, e.Align) = (seconds > WordsFrom + Comes ? words.Text(TextIds.CardTap) : "", "label", "center"));
            yield return Part(Anywhere, "art", 540, 1170, 1, 1, e => (e.Art, e.Tint, e.HitNumbers) = ("line", "star", new float[] { -400, -400, 1880, 3140 }));
        }

        private static float Ease(float part)
        {
            var left = 1 - Math.Min(1, Math.Max(0, part));
            return 1 - (left * left * left);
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
