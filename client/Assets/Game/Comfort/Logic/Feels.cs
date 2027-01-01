using System;

namespace Game.Comfort
{
    /// <summary>
    /// The few moments at which the phone may shake. The later one matters more: of two in one picture only that one is felt. Nothing for a tap, a page or a list:
    /// what comes often is only a nuisance (https://developer.android.com/develop/ui/views/haptics/haptics-principles).
    /// </summary>
    public enum Feel
    {
        /// <summary>The Arts of a hero of this player just became ready. Once, not as long as they are.</summary>
        ArtsReady,

        /// <summary>The great blow of an ability lands, or the boss breaks. Not each hit of a row.</summary>
        HeavyHit,

        /// <summary>The best thing of a chest or of a summon shows itself.</summary>
        RareReward,
    }

    /// <summary>
    /// Whoever lets such a moment happen says it here, once, on the main thread: <c>Feels.Say(Feel.HeavyHit);</c> No more is needed: the switch in the options, the limit and the
    /// phone are behind it (Game/Touch). It is here and not there, so that everybody who knows GameComfort can say it.
    /// </summary>
    public static class Feels
    {
        /// <summary>Null: nobody listens, as in a test.</summary>
        public static Action<Feel>? Listener { get; set; }

        public static void Say(Feel feel) => Listener?.Invoke(feel);
    }
}
