using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Element = Game.Sim.Element;

namespace Game.Impact
{
    /// <summary>
    /// The files of the blows: Resources/Blows/(family)_(number).wav. A person who makes better ones puts them there under the same names. How many there are of each stands here, and
    /// BlowFileTests is red when that is not true.
    /// </summary>
    public static class BlowSounds
    {
        public const string Folder = "Blows/";

        /// <summary>How long before a heavy blow it begins to swell, in seconds.</summary>
        public const float RiseSeconds = 1.6f;

        /// <summary>And how long before it everything is still.</summary>
        public const float HushSeconds = .07f;

        private static readonly Element[] Elements = (Element[])Enum.GetValues(typeof(Element));

        private static readonly string[] Skills = Of("skill"), Heavy = Of("arts"), Rises = Of("rise");

        private static readonly Dictionary<string, int> Counts = new Dictionary<string, int>
        {
            ["hit_steel"] = 6,
            ["hit_magic"] = 6,
            ["hit_body"] = 4,
            ["critical"] = 4,
            ["break"] = 2,
            ["last"] = 1,
            ["cutin"] = 4,
            ["slam"] = 4,
            ["tear"] = 4,
            ["portal"] = 1,
            ["portal_short"] = 4,
        };

        private static readonly string[] All = Counts.Keys.Concat(Skills).Concat(Heavy).Concat(Rises).ToArray();

        /// <summary>Every family, in a fixed order.</summary>
        public static IReadOnlyList<string> Families => All;

        public static int CountOf(string family) => Counts.TryGetValue(family, out var count) ? count : family.StartsWith("skill", StringComparison.Ordinal) ? 4 : family.StartsWith("arts", StringComparison.Ordinal) ? 2 : 1;

        public static int NumberOf(string family) => Array.IndexOf(All, family);

        /// <summary>Such as Blows/skill_fire_1. The first one is 1.</summary>
        public static string FileOf(string family, int version) => Folder + family + "_" + (version + 1);

        public static string RiseOf(Element element) => Rises[(int)element];

        public static string FamilyOf(Sound sound, Element element, Touch touch) => sound switch
        {
            Sound.Basic => touch == Touch.Body ? "hit_body" : touch == Touch.Magic ? "hit_magic" : "hit_steel",
            Sound.Skill => touch == Touch.Body ? "hit_body" : Skills[(int)element],
            Sound.Critical => "critical",
            Sound.Arts => Heavy[(int)element],
            Sound.Break => "break",
            Sound.Victory => "last",
            Sound.CutIn => "cutin",
            Sound.Rush => "slam",
            Sound.Tear => "tear",
            Sound.Portal => "portal",
            Sound.PortalShort => "portal_short",
            _ => throw new ArgumentOutOfRangeException(nameof(sound)),
        };

        /// <summary>When there are not enough voices: more is more.</summary>
        public static int Matters(Sound sound) => sound switch
        {
            Sound.Basic => 1,
            Sound.Skill => 2,
            Sound.Critical => 3,
            Sound.Tear => 3,
            Sound.Rush => 4,
            Sound.CutIn => 5,
            Sound.Arts => 8,
            _ => 9,
        };

        public static Bus BusOf(Sound sound) => Matters(sound) < 4 ? Bus.Blows : Bus.Arts;

        /// <summary>Who has to step back for it. Null: nobody.</summary>
        public static Room? RoomOf(Sound sound) => sound switch
        {
            Sound.CutIn => Room.CutIn,
            Sound.Arts => Room.HeavyBlow,
            Sound.Break => Room.Break,
            Sound.Victory => Room.Break,
            Sound.Portal => Room.Portal,
            Sound.PortalShort => Room.Moment,
            _ => null,
        };

        private static string[] Of(string what) => Array.ConvertAll(Elements, e => what + "_" + e.ToString().ToLowerInvariant());
    }

    /// <summary>
    /// Between what a fight says and the voices that play it: which voice, how loud now, and who steps back. Without Unity, so that a test can play a whole fight through it.
    /// </summary>
    public sealed class BlowDesk
    {
        public const int Voices = 12;

        private readonly VoicePool _pool = new VoicePool(Voices);
        private readonly Mix _mix;
        private readonly Func<string, int, float> _lasts;
        private readonly (float Loud, Bus Bus)[] _plays = new (float, Bus)[Voices];
        private double _now;
        private float _volume;
        private bool _isQuiet;

        /// <param name="lasts">How long this version is, in seconds. 0: it is not there (yet).</param>
        public BlowDesk(Mix mix, Func<string, int, float> lasts) => (_mix, _lasts) = (mix, lasts);

        /// <summary>What stands still from here on: the silence before a Break. The voices are at zero already, so nothing clicks.</summary>
        public bool StopsAll { get; private set; }

        /// <summary>Once for each picture, before the sounds of it are taken.</summary>
        /// <param name="volume">What the player has set, 0 to 1. At 0 nothing plays, so nobody makes room for it.</param>
        public void Begin(ImpactShow show, float seconds, float volume)
        {
            _volume = volume;
            _now += Math.Max(0, seconds) * 1000;
            StopsAll = _isQuiet; // one picture after they went to zero
            if (_isQuiet) _pool.Empty();
            _isQuiet = show.IsQuiet;
            if (_isQuiet)
                for (var i = 0; i < Voices; i++) _plays[i].Loud = 0;
            if (show.Rise.IsHush && _volume > 0) _mix.Make(Room.Hush);
        }

        /// <summary>The next one that is played, and by which voice. False: that was all.</summary>
        public bool Take(ImpactShow show, out SoundAsk ask, out int voice)
        {
            voice = -1;
            while (show.TakeSound(out ask))
            {
                if (!(_volume > 0)) continue;
                var lasts = _lasts(ask.Family, ask.Version);
                if (!(lasts > 0)) continue;
                voice = _pool.Take(BlowSounds.Matters(ask.Sound), BlowSounds.NumberOf(ask.Family), _now, lasts / ask.Pitch * 1000);
                if (voice < 0) continue;
                _plays[voice] = (ask.Loud, BlowSounds.BusOf(ask.Sound));
                if (BlowSounds.RoomOf(ask.Sound) is { } room) _mix.Make(room);
                return true;
            }
            return false;
        }

        /// <summary>0 to 1, with what the player has set.</summary>
        public float Loud(int voice) => _plays[voice].Loud * _mix.Loud(_plays[voice].Bus) * _volume;

        public float LoudOfTheRise(ImpactShow show) => _isQuiet ? 0 : show.Rise.Loud * _mix.Loud(Bus.Arts) * _volume;
    }
}
