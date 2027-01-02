using System;
using System.Linq;
using Game.Config;

namespace Game.BattleView
{
    /// <summary>From the back to the front. What lies nearer moves more with the camera.</summary>
    public enum PlaceLayer { Far, Middle, Ground }

    /// <summary>Where a fight takes place: three pictures in Assets/Art/Places, painted by Paint~/places.py.</summary>
    public sealed class Place
    {
        public static readonly Place Dusk = new Place("dusk"), Day = new Place("day");
        public static readonly Place[] All = { Dusk, Day };

        /// <summary>For the arena and every stage that nobody knows: the darker one, before which every effect stands out.</summary>
        public static Place Safe => Dusk;

        /// <summary>How bright one of them can be in a part of the glass that the eye sees as one (LightGate.Places), linear, and the middle between that and black. PlacesTests.ThePlaceIsDarkerThanWhatHappensInIt looks at every spot of the pictures.</summary>
        public const float Brightest = .3f, Middle = .1f;

        private Place(string id) => Id = id;

        public string Id { get; }

        /// <summary>For Resources.Load.</summary>
        public string PictureOf(PlaceLayer layer) => "Places/" + Id + "_" + layer.ToString().ToLowerInvariant();

        /// <summary>The story goes from place to place with its chapters. Everything else goes by an element: that of a daily stage, else that of whoever waits at the end.</summary>
        public static Place Of(GameConfig config, string stage)
        {
            if (config.Tables.StageTable.All.FirstOrDefault(s => s.Id == stage) is not { } row) return Safe;
            if (row.Story is { } story) return story.Chapter % 2 == 0 ? Day : Dusk;
            if (row.Daily is { } daily) return daily.Element == null ? Day : Of(daily.Element.Value);
            var last = row.Waves.LastOrDefault()?.Enemies.LastOrDefault();
            var enemy = last?.Boss == null ? last?.Enemy : config.Tables.BossTable.All.FirstOrDefault(b => b.Id == last.Boss)?.Enemy;
            return config.Tables.EnemyTable.All.FirstOrDefault(e => e.Id == enemy) is { } one ? Of(one.Element) : Safe;
        }

        private static Place Of(Element element) => element == Element.Fire || element == Element.Dark ? Dusk : Day;
    }
}
