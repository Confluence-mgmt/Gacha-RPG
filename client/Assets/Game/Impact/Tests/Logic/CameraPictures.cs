#if !UNITY_5_3_OR_NEWER // it needs nothing of Unity, and reads a picture file with what only dotnet has: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Game.Motion;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>Pictures of each ability of u01 on three phones, to look at, in client/Build/effects/camera (not in git), as Glass draws them.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class CameraPictures
    {
        private static readonly Lazy<Drawings?> Hers = new Lazy<Drawings?>(() => IsFetched ? new Drawings(Read) : null);

        /// <summary>GitHub's check has no pictures from Git LFS, only a few lines of text in their place. There she is the stand-in, as every other figure.</summary>
        private static bool IsFetched => File.ReadAllBytes(Path.Combine(Fights.Project, "client/Assets/Art/Units/u01/Resources/Motion/u01/motion_drawings_0.png"))[0] == 0x89;

        /// <summary>Sixteen moments of each, evenly from its first picture to its last.</summary>
        [Test, Combinatorial]
        public void OfEachAbility([Values(0, 1, 2)] int phone, [Values(0, 1, 2, 3)] int ability)
        {
            var (tap, action) = SheetStage.Abilities[ability];
            var stage = new SheetStage("u01", phone);
            var glass = new Glass(stage.Fight, stage.Layout, .5f) { Hers = Hers.Value };
            var (next, drawn) = (0.0, 0);
            var name = SheetStage.Phones[phone].Name;
            stage.Rest(.5f);
            stage.Perform(0, tap, action, play =>
            {
                if (play.Seconds < next) return;
                next = play.Seconds + (play.Sheet.Length / 16);
                glass.Draw(stage.Show, stage.Effects, bodies: stage.Bodies);
                glass.Save(Attacks.Picture($"camera/{name}-{action}-{drawn++:00}-{play.Seconds:0.00}.ppm"), false);
            });
            if (Hers.Value == null) TestContext.Out.WriteLine("her drawings are not fetched (git lfs pull): a stand-in");
            Assert.Greater(drawn, 7);
        }

        /// <summary>A PNG with 8 bits for red, green, blue and, if it has one, alpha, not interlaced (W3C, PNG, third edition, parts 9 and 11).</summary>
        internal static (byte[] Pixels, int Wide) Read(string file)
        {
            var bytes = File.ReadAllBytes(file);
            int Number(int at) => (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
            var (wide, high) = (Number(16), Number(20));
            Assert.IsTrue(bytes[24] == 8 && bytes[25] is 2 or 6 && bytes[28] == 0, file);
            var each = bytes[25] == 6 ? 4 : 3;
            using var packed = new MemoryStream();
            for (var at = 8; at < bytes.Length; at += Number(at) + 12)
                if (bytes[at + 4] == 'I' && bytes[at + 5] == 'D') packed.Write(bytes, at + 8, Number(at));
            packed.Position = 0;
            using var open = new MemoryStream();
            using (var zip = new ZLibStream(packed, CompressionMode.Decompress)) zip.CopyTo(open);
            var (rows, pixels, line) = (open.ToArray(), new byte[wide * high * each], wide * each);
            for (var y = 0; y < high; y++)
                for (var x = 0; x < line; x++)
                {
                    int left = x < each ? 0 : pixels[(y * line) + x - each], above = y == 0 ? 0 : pixels[((y - 1) * line) + x], both = x < each || y == 0 ? 0 : pixels[((y - 1) * line) + x - each];
                    int a = Math.Abs(above - both), b = Math.Abs(left - both), c = Math.Abs(left + above - both - both);
                    var guess = rows[y * (line + 1)] switch { 0 => 0, 1 => left, 2 => above, 3 => (left + above) / 2, _ => a <= b && a <= c ? left : b <= c ? above : both };
                    pixels[(y * line) + x] = (byte)(rows[(y * (line + 1)) + 1 + x] + guess);
                }
            if (each == 4) return (pixels, wide);
            var whole = new byte[wide * high * 4];
            for (var i = 0; i < wide * high; i++) (whole[i * 4], whole[(i * 4) + 1], whole[(i * 4) + 2], whole[(i * 4) + 3]) = (pixels[i * 3], pixels[(i * 3) + 1], pixels[(i * 3) + 2], 255);
            return (whole, wide);
        }
    }
}
#endif
