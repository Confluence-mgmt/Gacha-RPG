using System;
using Game.App;

namespace Game.Audio
{
    /// <summary>
    /// Which music plays, and the soft change from one to the next. Two places: one goes out while the other comes in. A third one waits until a place
    /// is silent. A track without a file is silence, and nothing else.
    /// </summary>
    public sealed class MusicMix
    {
        public const float ChangeMs = 1500, LayerMs = 2500;

        /// <summary>Music lies under the effects, so that warnings and Arts are always heard.</summary>
        public const float Under = .55f;

        private readonly Place[] _places = { new Place(), new Place() };
        private readonly Func<float> _volume;
        private bool _upper;

        /// <param name="volume">Of music, 0 to 1. Asked with every picture.</param>
        public MusicMix(Func<float> volume) => _volume = volume;

        public Track? Wanted { get; private set; }

        public void Want(Track track, bool upperLayer = false) => (Wanted, _upper) = (track, upperLayer);

        /// <summary>What lies in this place, 0 or 1. Null: nothing, its file can go.</summary>
        public Track? At(int place) => _places[place].Track;

        /// <summary>0 to 1. Both together are always about as loud as one alone.</summary>
        public float Loud(int place) => _volume() * Under * (float)Math.Sin(Math.PI / 2 * _places[place].Share);

        /// <summary>The second layer, which plays along unheard until it is wanted.</summary>
        public float UpperLoud(int place) => Loud(place) * (float)Math.Sin(Math.PI / 2 * _places[place].Upper);

        /// <summary>These are over when they are over. All others go round.</summary>
        public static bool GoesRound(Track track) => track != Track.Victory && track != Track.Defeat;

        /// <summary>Such as Music/giant_boss, and Music/giant_boss_upper.</summary>
        public static string FileOf(Track track, bool upperLayer = false)
        {
            var name = "";
            foreach (var c in track.ToString()) name += (char.IsUpper(c) || char.IsDigit(c)) && name != "" ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString();
            return "Music/" + name + (upperLayer ? "_upper" : "");
        }

        public void Tick(float milliseconds)
        {
            var at = Array.FindIndex(_places, p => p.Track == Wanted);
            if (at < 0 && Wanted != null && (at = Array.FindIndex(_places, p => p.Track == null)) >= 0) _places[at].Track = Wanted;
            for (var i = 0; i < _places.Length; i++)
            {
                var place = _places[i];
                place.Share = Towards(place.Share, i == at ? 1 : 0, milliseconds / ChangeMs);
                if (i == at) place.Upper = Towards(place.Upper, _upper ? 1 : 0, milliseconds / LayerMs);
                else if (place.Share <= 0) (place.Track, place.Upper) = (null, 0);
            }
        }

        private static float Towards(float now, float to, float step) => now < to ? Math.Min(to, now + step) : Math.Max(to, now - step);

        private sealed class Place
        {
            public Track? Track;
            public float Share, Upper;
        }
    }
}
