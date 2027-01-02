using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// A tap that was meant for the picture before (T-281). A finger taps twice where once was enough, or is on its way already when something else comes to lie under it: a window, the next page, another word
    /// on the button. Nobody can have read that, so it does nothing: no sound, no light, no harm. Whoever looks first never notices: every time here is shorter than it takes to see and to decide.
    /// One for all layers of the menus, for a second tap does not care in which of them it lands.
    /// </summary>
    internal sealed class Haste
    {
        /// <summary>Two taps of one finger that is in a hurry come closer together than this.</summary>
        public const float TwiceMs = 350;

        /// <summary>So long nobody has seen yet what came by itself, or what a button says now.</summary>
        public const float UnseenMs = 300;

        /// <summary>And not even who taps with care can have aimed at what has only just come.</summary>
        public const float JustMs = 120;

        /// <summary>What comes within this time after a tap came because of it: a page needs about 250 until the one before has left.</summary>
        private const float BecauseMs = 600;

        private float _now, _tapped = float.NegativeInfinity, _counted = float.NegativeInfinity, _uncovered = float.NegativeInfinity;

        /// <summary>The finger that came down last was heard.</summary>
        private bool _isWork;

        public float Now => _now;

        public void Tick(float milliseconds) => _now += milliseconds;

        /// <summary>A window has gone, and what lay under it can be tapped again.</summary>
        public void Uncovered() => _uncovered = _now;

        /// <summary>
        /// A finger came down on a button, or lifted from it, whether it counts or not: who hammers on goes on being in a hurry. A button does what it does when the finger lifts, so what comes because of it comes
        /// then, however long it was pressed.
        /// </summary>
        /// <param name="counts">This button takes a finger now.</param>
        public void Tapped(Touching what, bool counts)
        {
            _tapped = _now;
            if (what == Touching.Down) _isWork = counts;
            if (_isWork && counts) _counted = _now;
        }

        /// <param name="came">When this button came to stand there.</param>
        /// <param name="changed">When it began to say what it says now.</param>
        public bool IsTooSoon(float came, float changed)
        {
            if (_uncovered > came) came = _uncovered;
            var sees = came - _tapped < BecauseMs && changed < came ? JustMs : UnseenMs;
            if (changed > came) came = changed;
            if (_counted > came) return false; // he is at work here already
            return _now - came < sees || _now - _tapped < TwiceMs && _now - came < BecauseMs;
        }

        /// <summary>Still the same button for a finger that taps it again and again: a card that counts up, a switch, an arrow. Not one that has another word now, or takes something else.</summary>
        public static bool IsTheSame(Element now, Element before) =>
            now.Means == before.Means && (now.Text == before.Text || now.Means != null && Element.IsAPlace(now.Id)) || now.Follows != null && now.Follows == before.Follows;
    }
}
