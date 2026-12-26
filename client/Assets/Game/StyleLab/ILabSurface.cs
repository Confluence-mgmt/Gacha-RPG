using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.StyleLab
{
    /// <summary>Something on the screen that can move. Angles in degrees, clockwise.</summary>
    internal interface ILabNode
    {
        void Pose(float scaleX, float scaleY, float degrees = 0, float moveY = 0);
        void Dark(float share);
        void Alpha(float alpha);
    }

    /// <summary>Which part of a picture shows when its place has another shape. 0 is the top, 1 the bottom.</summary>
    internal enum Fit
    {
        Stretch,
        Cover,
        CoverFromBelow,
    }

    /// <summary>
    /// The few things a screen is made of. Two of them exist: UI Toolkit for the menus and uGUI for the battle (C5). All boxes are
    /// on the whole canvas, from the top left. The pivot is a share of the box, from the top left too.
    /// </summary>
    internal interface ILabSurface : IDisposable
    {
        ILabNode Group(string id, Box box, float pivotX, float pivotY);
        ILabNode Picture(ILabNode? parent, string id, Box box, Texture2D picture, Color tint, Fit fit);
        ILabNode Block(ILabNode? parent, string id, Box box, Color color);
        ILabNode Word(ILabNode? parent, Element element, Box box, Role role, LabArt art);
        void Touch(string id, Box box, Action down, Action up);

        /// <summary>The boxes of the ink of a word, on the canvas (tools/ui).</summary>
        IReadOnlyList<Box> InkOf(string id);

        /// <summary>For bare.png: the letters go, their places stay.</summary>
        void ShowWords(bool on);
    }
}
