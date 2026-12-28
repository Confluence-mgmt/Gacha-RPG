using System;
using System.Collections.Generic;

namespace Game.Menu
{
    /// <summary>
    /// Which painted picture a hero has. Each wears his own and nobody else's (T-215): who has none yet stands there as a shadow without a face.
    /// The pictures: client/Assets/Art/Heroes, made by the two programs in Paint~ there. A new hero needs his four pictures and his id here.
    /// </summary>
    public static class HeroArt
    {
        /// <summary>Whole; head and shoulders on a ground of the color of his element; the same closer; the head alone with cut corners.</summary>
        public const string Figure = "figure", Face = "face", Bust = "bust", Head = "head";

        /// <summary>The shadow, in the same four pictures. The one under a hood is somebody else: who will not be shown in a ranking.</summary>
        public const string Nobody = "nobody";

        /// <summary>Not painted yet either, but the first session already shows her own shadow, whole and close up (FirstSession/Preview~/figures.py).</summary>
        private const string Tamsin = "u06";

        private static readonly HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal) { "u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" };

        public static IReadOnlyCollection<string> Painted => Known;

        /// <param name="kind">Figure, Face, Bust or Head.</param>
        public static string Of(string kind, string unit) => unit == Tamsin && kind == Figure ? "hero_" + unit : unit == Tamsin && kind == Face ? "face_" + unit : kind + "_" + (Known.Contains(unit) ? unit : Nobody);
    }
}
