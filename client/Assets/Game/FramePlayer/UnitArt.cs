using System;
using System.Linq;
using UnityEngine;

namespace Game.FramePlayer
{
    /// <summary>
    /// The art of one unit, ready to load: the texts of the packer and its atlases. In the editor it is made from the folder each
    /// time, for a build UnitsIntoTheBuild writes one file for each unit. Nobody makes or commits one by hand.
    /// </summary>
    public sealed class UnitArt : ScriptableObject
    {
        [Serializable]
        public sealed class PartArt
        {
            public string Set = "";
            public string Json = "";
            public Texture2D[] Atlases = Array.Empty<Texture2D>();
        }

        /// <summary>Empty for a unit in one piece.</summary>
        public string PartsJson = "";

        public PartArt[] Parts = Array.Empty<PartArt>();

        /// <summary>Throws FormatException with the place and the reason.</summary>
        public Figure ReadFigure(string unit) => Figure.Read(unit, PartsJson.Length > 0 ? PartsJson : null, set => Parts.Single(p => p.Set == set).Json);

        /// <summary>
        /// texture: gives an atlas by its folder and file name, or null. Throws FormatException when the unit is wrong, also when an
        /// atlas has another size than animation.json says: a build must not find that out on the phone.
        /// </summary>
        public static UnitArt From(UnitFolder folder, Func<string, string, Texture2D?> texture)
        {
            var figure = folder.Read();
            var parts = figure.Parts.Select(part =>
            {
                var place = folder.FolderOf(part.Set.Name);
                return new PartArt
                {
                    Set = part.Set.Name,
                    Json = folder.SetJson(part.Set.Name),
                    Atlases = part.Set.Atlases.Select(a =>
                    {
                        var found = texture(place, a.File);
                        if (found == null) throw new FormatException($"{place}/{a.File} is missing, or Unity could not read it");
                        return a.Fault(found.width, found.height) is { } fault ? throw new FormatException($"{place}: {fault}") : found;
                    }).ToArray(),
                };
            }).ToArray();
            var art = CreateInstance<UnitArt>();
            art.name = folder.Name;
            art.PartsJson = folder.PartsJson() ?? "";
            art.Parts = parts;
            return art;
        }
    }
}
