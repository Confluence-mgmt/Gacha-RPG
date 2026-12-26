using System.Collections.Generic;
using System.Linq;

namespace Game.UiKit
{
    /// <summary>A whole screen as pieces: what both UI systems, the pictures without Unity and the checks have in common.</summary>
    public static class Composer
    {
        public static IEnumerable<Piece> Pieces(ScreenLayout layout, Placing placing, Look look) =>
            layout.Elements.SelectMany(e => Parts.Build(e, placing.Rect(e), look, e.At == Placing.List ? placing.Window : (Box?)null));
    }
}
