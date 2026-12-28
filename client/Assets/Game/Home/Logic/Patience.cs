using Game.Menu;

namespace Game.Home
{
    /// <summary>
    /// For a page that has nothing to show until the server answers. The desk says when there is no line, and the player may close that instead of
    /// trying again. Then nothing is on its way any more, and the page would stay empty for ever: so it gets a button that asks again.
    /// </summary>
    public sealed class Patience
    {
        /// <summary>So long after the message is gone, in milliseconds. Try again brings its answer before, and no button is seen.</summary>
        public const float Waits = 1200;

        private bool _told;
        private float _since;

        /// <summary>The button is there.</summary>
        public bool IsOver { get; private set; }

        /// <summary>With every picture on which the page has nothing. True: it is over just now, and the page has to be drawn.</summary>
        public bool Tick(MenuDesk desk, float milliseconds)
        {
            if (desk.PopUp != null) (_told, _since) = (true, 0);
            else if (_told && !IsOver && (_since += milliseconds) >= Waits) return IsOver = true;
            return false;
        }

        /// <summary>He has tapped it, or the page has what it needs.</summary>
        public void Again() => (_told, _since, IsOver) = (false, 0, false);
    }
}
