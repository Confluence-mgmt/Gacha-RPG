using System;

namespace Game.App
{
    /// <summary>
    /// What can be heard outside of a blow. The later one in this list matters more: when several happen in one picture only that one is heard,
    /// so a tap that opens a page is a page and not a tap and a page.
    /// </summary>
    public enum Cue
    {
        /// <summary>One step of a number that runs up.</summary>
        Count,

        /// <summary>A gold ball is in the card of its hero, and feeds his Arts.</summary>
        GoldBall,
        Tap,

        /// <summary>One page back, or a box that closes.</summary>
        Back,

        /// <summary>A box opens over the page.</summary>
        Open,
        Page,

        /// <summary>It does not go now, and why stands there.</summary>
        Refused,

        /// <summary>What was claimed is at its counter.</summary>
        Coin,

        /// <summary>A closed chest lands.</summary>
        Chest,
        Claim,
        ChestOpen,

        /// <summary>Heroes get much health back.</summary>
        Heal,

        /// <summary>Heroes are stronger for a while.</summary>
        Strengthen,

        /// <summary>One of ours calls his skill.</summary>
        SkillCalled,

        /// <summary>A hero can use his Arts from now on.</summary>
        ArtsReady,

        /// <summary>An enemy falls.</summary>
        EnemyFalls,
        HeroFalls,

        /// <summary>The finger leaves the glass upwards, and the Arts is ordered. In that very picture.</summary>
        Swipe,

        /// <summary>The material goes into what grows.</summary>
        Grow,

        /// <summary>The light on the figure, before the word.</summary>
        Flash,

        /// <summary>The large word over the values.</summary>
        GrowWord,

        /// <summary>One level, one step or one rank up.</summary>
        LevelUp,
        Defeat,

        /// <summary>The boss raises his fist: the great blow comes.</summary>
        Warning,

        /// <summary>A boss stands before the party, and the fight begins.</summary>
        Roar,
    }

    /// <summary>The music of spec 16. Its file is Resources/Music/(the name in small letters, with _ between the words). Which ones are there: client/Assets/Game/Sound/README.md.</summary>
    public enum Track { Title, Home, StoryCalm, StoryTense, Battle1, Battle2, Battle3, GiantBoss, WeeklyRaid, Summon, Victory, Defeat }

    /// <summary>
    /// Whoever lets something happen says it here, once, on the main thread: <c>Cues.Say(Cue.Claim)</c>. Whether it is heard, how loud and when it
    /// would be too much is decided behind it (SoundBoard, MusicMix). Taps, pages, boxes, refusals, claims and running numbers are said by the kit and
    /// the desk of the menus already: a page does nothing for them.
    /// </summary>
    public static class Cues
    {
        /// <summary>Null: nobody listens, as in a test.</summary>
        public static Action<Cue>? Listener { get; set; }

        /// <summary>The same for music. The second one: also its upper layer, as for a giant at less than half his health.</summary>
        public static Action<Track, bool>? MusicListener { get; set; }

        public static void Say(Cue cue) => Listener?.Invoke(cue);

        /// <summary>From now on this plays. Say it as often as you like.</summary>
        public static void Play(Track track, bool upperLayer = false) => MusicListener?.Invoke(track, upperLayer);
    }
}
