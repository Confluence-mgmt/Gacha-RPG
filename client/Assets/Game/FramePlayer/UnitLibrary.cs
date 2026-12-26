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

        /// <summary>
        /// Frees what Load gave, at once: called once for each, when its sprites are gone. What was made is destroyed, what a player read
        /// from Resources goes with Resources.UnloadAsset, and an asset of the project stays, because it belongs to the editor.
        /// </summary>
        void Free(UnitArt art);
    }

    /// <summary>
    /// Every unit that has art, by the name of its folder. Loads each one once, however many figures show it, and keeps it until
    /// Clear: call that when a battle is over.
    /// </summary>
    public static class UnitLibrary
    {
        /// <summary>In a build: the names, one in each line, and one UnitArt for each.</summary>
        public const string NamesFile = "unit-names", ArtFolder = "Units";

        private static readonly Dictionary<string, (UnitPictures Pictures, UnitArt Art)> Loaded = new Dictionary<string, (UnitPictures, UnitArt)>();
        private static IUnitSource? _source;

        public static IReadOnlyList<string> Names => Source.Names;

        private static IUnitSource Source => _source ??= OwnSource();

        /// <summary>
        /// Loads at once, a few hundredths of a second: do it while the screen loads. Null when the unit has no art (yet). Throws when its files are wrong.
        /// </summary>
        public static UnitPictures? Load(string unit)
        {
            if (Loaded.TryGetValue(unit, out var known)) return known.Pictures;
            var art = Source.Load(unit);
            if (art == null) return null;
            try
            {
                var pictures = new UnitPictures(unit, art);
                Loaded[unit] = (pictures, art);
                return pictures;
            }
            catch
            {
                Source.Free(art);
                throw;
            }
        }

        /// <summary>
        /// Frees exactly what Load loaded, at once. Figures that still show it are empty afterwards. Right at any time: in OnDestroy, while
        /// scenes change, twice, and with a Load behind it. It never calls Resources.UnloadUnusedAssets: that looks through everything there
        /// is, goes on in later frames, and Unity knows cases where the app stands still when a scene goes away in the meantime.
        /// </summary>
        public static void Clear()
        {
            var all = Loaded.Values.ToArray();
            Loaded.Clear();
            foreach (var (pictures, art) in all)
            {
                pictures.Dispose();
                Source.Free(art);
            }
        }

        /// <summary>For what was made here, never for an asset. In play mode it is gone at the end of the frame.</summary>
        internal static void Unmake(UnityEngine.Object made)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(made);
            else UnityEngine.Object.DestroyImmediate(made);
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

            public void Free(UnitArt art) => Unmake(art);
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

            public void Free(UnitArt art)
            {
#if !UNITY_EDITOR
                foreach (var atlas in art.Parts.SelectMany(p => p.Atlases)) Resources.UnloadAsset(atlas);
                // This too: one that stays would point at the atlases that are gone, and the next Load would give it again.
                Resources.UnloadAsset(art);
#endif
            }
        }
    }
}
