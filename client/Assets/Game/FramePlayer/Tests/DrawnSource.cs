using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Game.FramePlayer.Tests
{
    /// <summary>The drawn units with atlases of one plain colour: their real pictures are not in the repo, only where each frame lies.</summary>
    public sealed class DrawnSource : IUnitSource
    {
        public IReadOnlyList<string> Names => UnitFolder.All(DrawnUnits.Folder).Select(u => u.Name).ToArray();

        public UnitArt? Load(string unit)
        {
            var folder = UnitFolder.All(DrawnUnits.Folder).FirstOrDefault(u => u.Name == unit);
            return folder == null ? null : UnitArt.From(folder, Atlas);
        }

        public void Free(UnitArt art)
        {
            foreach (var atlas in art.Parts.SelectMany(p => p.Atlases)) Object.Destroy(atlas);
            Object.Destroy(art);
        }

        /// <summary>As large as the animation.json in this folder says.</summary>
        public static Texture2D Atlas(string folder, string file)
        {
            var size = FrameSet.Read(File.ReadAllText(folder + "/" + FrameSet.FileName), folder).Atlases.Single(a => a.File == file);
            var texture = new Texture2D(size.Width, size.Height, TextureFormat.RGBA32, false);
            texture.SetPixels32(Enumerable.Repeat(new Color32(255, 122, 48, 255), size.Width * size.Height).ToArray());
            texture.Apply(false);
            return texture;
        }
    }
}
