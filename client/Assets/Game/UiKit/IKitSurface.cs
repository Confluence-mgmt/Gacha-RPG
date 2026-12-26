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

    /// <summary>What a finger does on a part. x and y are on the canvas, from the top left.</summary>
    internal sealed class Touch
    {
        public Touch(Action<float> down, Action<float> move, Action<bool> up)
        {
            Down = down;
            Move = move;
            Up = up;
        }

        public Action<float> Down { get; }
        public Action<float> Move { get; }

        /// <summary>True when the finger is still on the part and did not start to move the list.</summary>
        public Action<bool> Up { get; }
    }

    /// <summary>
    /// The few things a screen needs from a UI system. Boxes are on the whole canvas, from its top left. A part keeps its place in
    /// the order when it is put up again.
    /// </summary>
    internal interface IKitSurface : IDisposable
    {
        /// <summary>The window of a list that a finger can move, and how high all of the list is.</summary>
        void List(Box window, float height);

        void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList);
        void Touch(string part, Box place, Touch touch);
        void Pose(string part, Pose pose);

        /// <summary>The boxes of the ink of a piece with words, on the canvas (tools/ui).</summary>
        IReadOnlyList<Box> InkOf(Piece piece);

        /// <summary>For bare.png: the letters go, their places stay.</summary>
        void ShowWords(bool on);
    }
}
