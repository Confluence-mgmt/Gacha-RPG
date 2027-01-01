using System;
using System.Collections.Generic;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// Something small that stands in front of all there is in the menus, also of a pop-up and of the sheet that waits for an answer: what must work whatever goes wrong below. There is one at most, and
    /// each desk makes its own (MenuPlaces.Corner). It has no page under it that could have failed, so it asks nobody but the desk.
    /// </summary>
    public abstract class MenuCorner
    {
        internal MenuDesk? On { get; set; }

        protected MenuDesk Desk => On ?? throw new InvalidOperationException(GetType().Name + " is not open yet");

        /// <summary>With every picture. True: its parts are others now.</summary>
        public abstract bool Tick(float milliseconds);

        /// <summary>None: nothing stands there.</summary>
        public abstract IEnumerable<Element> Parts();

        public abstract void Tapped(string id);

        /// <summary>The back gesture of the phone. True: it was for this one.</summary>
        public virtual bool GoesBack() => false;
    }
}
