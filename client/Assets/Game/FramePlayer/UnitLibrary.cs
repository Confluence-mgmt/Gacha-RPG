using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.FramePlayer
{
    /// <summary>Where units come from. Tests bring their own.</summary>
    public interface IUnitSource
    {
        IReadOnlyList<string> Names { get; }

        /// <summary>Null when there is no such unit. Throws FormatException when its files are wrong.</summary>
        UnitArt? Load(string unit);
    }

    /// <summary>
    /// Every unit that has art, by the name of its folder. Loads each one once, however many figures show it, and keeps it until
    /// Clear: call that when a battle is over.
    /// </summary>
    public static class UnitLibrary
    {
        /// <summary>In a build: the names, one in each line, and one UnitArt for each.</summary>
        public const string NamesFile = "unit-names", ArtFolder = "Units";

        private static readonly Dictionary<string, UnitPictures> Loaded = new Dictionary<string, UnitPictures>();
        private static IUnitSource? _source;

        public static IReadOnlyList<string> Names => Source.Names;

        private static IUnitSource Source => _source ??= OwnSource();

        /// <summary>
        /// Loads at once, a few hundredths of a second: do it while the screen loads. Null when the unit has no art (yet). Throws when its files are wrong.
        /// </summary>
        public static UnitPictures? Load(string unit)
        {
            if (Loaded.TryGetValue(unit, out var known)) return known;
            var art = Source.Load(unit);
            return art == null ? null : Loaded[unit] = new UnitPictures(unit, art);
        }

        /// <summary>
        /// Lets go of all pictures and their memory. Figures that still show one of them are empty afterwards. What it gives is done
        /// when the memory is free: wait for that before the next units are loaded, if both together are too much.
        /// </summary>
        public static AsyncOperation Clear()
        {
            foreach (var pictures in Loaded.Values) pictures.Dispose();
            Loaded.Clear();
            return Resources.UnloadUnusedAssets();
        }

        /// <summary>For tests. Null: the real one again.</summary>
        public static void Use(IUnitSource? source)
        {
            Clear();
            _source = source;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Loaded.Clear();
            _source = null;
        }

#if UNITY_EDITOR
        private static IUnitSource OwnSource() => new FromTheProject();

        /// <summary>Straight from the folders, so a new unit is there at the next Play.</summary>
        private sealed class FromTheProject : IUnitSource
        {
            public IReadOnlyList<string> Names => UnitFolder.All(UnitFolder.Root).Select(u => u.Name).ToArray();

            public UnitArt? Load(string unit)
            {
                var folder = UnitFolder.All(UnitFolder.Root).FirstOrDefault(u => u.Name == unit);
                return folder == null ? null : UnitArt.From(folder, (place, file) => UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(place + "/" + file));
            }
        }
#else
        private static IUnitSource OwnSource() => new FromTheBuild();
#endif

        /// <summary>What UnitsIntoTheBuild wrote.</summary>
        public sealed class FromTheBuild : IUnitSource
        {
            public IReadOnlyList<string> Names
            {
                get
                {
                    var names = Resources.Load<TextAsset>(NamesFile);
                    return names == null ? Array.Empty<string>() : names.text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                }
            }

            public UnitArt? Load(string unit) => Resources.Load<UnitArt>(ArtFolder + "/" + unit);
        }
    }
}
