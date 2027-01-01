using System.Collections.Generic;
using System.Linq;

namespace Game.UiKit
{
    /// <summary>A whole screen as pieces: what both UI systems, the pictures without Unity and the checks have in common.</summary>
    public static class Composer
    {
        /// <summary>From the back to the front. A list is one thing in Unity, with a window: all its rows lie where its first one does.</summary>
        public static IEnumerable<Element> Order(IReadOnlyList<Element> elements)
        {
            var listed = false;
            foreach (var e in elements)
            {
                if (e.At != Placing.List) yield return e;
                else if (!listed)
                {
                    listed = true;
                    foreach (var row in elements.Where(x => x.At == Placing.List)) yield return row;
                }
            }
        }

        public static IEnumerable<Piece> Pieces(ScreenLayout layout, Placing drawn, Look look)
        {
            var placing = drawn.With(look.LetterScale);
            var (own, jewel) = (look.ForPage(layout.Name), Jewel.Of(layout.Elements));
            var below = new List<IReadOnlyList<Piece>>(); // the nearest first
            var touched = new List<(Piece Piece, bool InList)>();
            foreach (var e in Order(layout.Elements))
            {
                below.Insert(0, Parts.Build(e, placing.Rect(e), own, e.At == Placing.List ? placing.Window : (Box?)null, placing.Taller(e), placing.RoomFor(e), below, e.Id == jewel));
                if (below[0].FirstOrDefault(p => p.Hit != null) is { } piece) touched.Add((piece, e.At == Placing.List));
            }
            var places = Touches.Spread(touched.Select(t => (t.Piece.Hit!.Value, t.InList)).ToArray(), touched.Any(t => t.InList) ? placing.Window : (Box?)null, placing.Safe);
            for (var i = 0; i < places.Length; i++) touched[i].Piece.Hit = places[i];
            return Enumerable.Reverse(below).SelectMany(p => p);
        }
    }
}
