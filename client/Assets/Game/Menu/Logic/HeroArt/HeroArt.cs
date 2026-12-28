using System;
using System.Collections.Generic;

namespace Game.Menu
{
    /// <summary>
    /// Which painted picture a hero has. Each wears his own and nobody else's (T-215): who has none yet stands there under a hood.
    /// The pictures: client/Assets/Art/Heroes, made by the two programs in Paint~ there. A new hero needs his four pictures and his id here.
    /// </summary>
    public static class HeroArt
    {
        /// <summary>Whole; head and shoulders on a ground of the color of his element; the same closer; the head alone with cut corners.</summary>
        public const string Figure = "figure", Face = "face", Bust = "bust", Head = "head";

        /// <summary>Somebody whom nobody knows: whole, and close up. The second one also hides who will not be shown in a ranking.</summary>
        public const string NobodyWhole = "figure_nobody", Nobody = "icon_hooded";

        private static readonly HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal) { "u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" };

        public static IReadOnlyCollection<string> Painted => Known;

        /// <param name="kind">Figure, Face, Bust or Head.</param>
        public static string Of(string kind, string unit) => Known.Contains(unit) ? kind + "_" + unit : kind == Figure ? NobodyWhole : Nobody;
    }
}
