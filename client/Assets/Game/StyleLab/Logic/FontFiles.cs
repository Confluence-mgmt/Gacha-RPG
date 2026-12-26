using System;

namespace Game.StyleLab
{
    /// <summary>Which file holds a face. A heading face has one weight, the two for the text have two.</summary>
    public static class FontFiles
    {
        public static string Of(string face, int weight)
        {
            switch (face)
            {
                case "Grenze Gotisch": return "GrenzeGotisch-ExtraBold";
                case "Almendra": return "Almendra-Bold";
                case "Galindo": return "Galindo-Regular";
                case "Barlow Semi Condensed": return "BarlowSemiCondensed-" + (weight >= 700 ? "Bold" : "SemiBold");
                case "Saira Condensed": return "SairaCondensed-" + (weight >= 700 ? "Bold" : "SemiBold");
                default: throw new FormatException("no file holds the face " + face);
            }
        }
    }
}
