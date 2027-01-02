using System;
using System.Collections.Generic;

namespace Game.UiKit
{
    /// <summary>Which of Unity's two UI systems draws a screen (C5): the menus use UI Toolkit, the battle uGUI.</summary>
    public enum KitSystem
    {
        Menu,
        Battle,
    }

    /// <summary>
    /// The few things a screen needs from a UI system. Boxes are on the whole canvas, from its top left. What is put up later lies
    /// over what came before. A part keeps its place in that order when it is put up again.
    /// </summary>
    public interface IKitSurface : IDisposable
    {
        /// <summary>The window of a list that a finger can move, and how high all of the list is. It takes its place in the order now.</summary>
        void List(Box window, float height);

        /// <summary>How far the list is pushed up now. 0: at its top, or there is none.</summary>
        float ListAt { get; set; }

        void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList);

        /// <summary>A part, with all its pieces and where a finger presses it, stands somewhere else now. It is as large as before.</summary>
        void Move(string part, Box box);

        /// <summary>One piece of a part has another text, share, place, picture or tint. Nothing else about it is new, and nothing is built.</summary>
        void Alter(string part, Piece piece);

        void Touch(string part, Box place, Hand hand);
        void Pose(string part, Pose pose);

        /// <summary>The finger that is down on a part of the surface before is down on this one here, and stays with it until it lifts. Its Hand is told by whoever calls this.</summary>
        void Hold(string part, IKitSurface before, string was);

        /// <summary>No part takes a finger any more, and none of them keeps one from what lies behind this screen.</summary>
        void LetThrough();

        /// <summary>
        /// It has faded, and nothing of it may be seen again before it is taken away. In uGUI a part is only as thin as its group says, and while Unity takes the screen apart the groups go before what
        /// they hold: the whole card stood there once more, for one picture (T-275). It still keeps fingers away, if it did.
        /// </summary>
        void Vanish();

        /// <summary>Where the ring of light of the next tap comes up.</summary>
        void Light(string part, Box place);

        /// <summary>The boxes of the ink of a piece with words, on the canvas (tools/ui).</summary>
        IReadOnlyList<Box> InkOf(Piece piece);

        /// <summary>For bare.png: the letters go, their places stay.</summary>
        void ShowWords(bool on);
    }
}
