using System;
using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.Story
{
    /// <summary>
    /// A moment after a scene in which the page is dark and takes no tap. "Tap anywhere" lies over its buttons too, and who taps quickly taps once more
    /// than there are lines: that one must not begin a fight.
    /// </summary>
    internal sealed class BreathPopUp : MenuPopUp
    {
        public const float Long = 600;

        private float _since;

        /// <summary>It closes itself.</summary>
        public override bool HasClose => false;

        public override IEnumerable<Element> Parts() => Array.Empty<Element>();

        public override void Tick(float milliseconds)
        {
            _since += milliseconds;
            if (_since >= Long) Desk.Close(this);
        }
    }
}
