#if !UNITY_5_3_OR_NEWER // it needs nothing of Unity, and reads a picture file with what only dotnet has: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Game.Motion;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Pictures of the three steps on three phones, to look at, in client/Build/effects/showcase (not in git), as Glass draws them: 30 a second, from the tap into the first blows.
    /// Beside each one a line of words.txt says where its words are. The picture of the steps that have none yet is a stand-in (Paintings.AllThree).
    /// </summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class ShowcaseFilm
    {
        private static string File_ => Path.Combine(Paintings.Folder, "showcase_arts_figure.png");

        /// <summary>GitHub's check has no pictures from Git LFS.</summary>
        private static bool IsFetched => File.ReadAllBytes(File_)[0] == 0x89;

        private static readonly Lazy<(byte[], int)> Hers = new Lazy<(byte[], int)>(() => CameraPictures.Read(File_));
        private static readonly Lazy<Drawings> Body = new Lazy<Drawings>(() => new Drawings(CameraPictures.Read));

        [Test, Combinatorial]
        public void OfEachStep([Values(0, 1, 2)] int phone, [Values(1, 2, 3)] int ability, [Values] bool isTogether)
        {
            if (!IsFetched) Assert.Ignore("the pictures are not fetched: git lfs pull");
            var only = Environment.GetEnvironmentVariable("SHOWCASE_PHONE");
            if (only != null && only != phone.ToString(CultureInfo.InvariantCulture)) return;
            var (tap, action) = SheetStage.Abilities[ability];
            var stage = new SheetStage("u01", phone, isTogether, CutInMode.Full);
            if (isTogether && stage.Fight.Figures.Count(f => !f.IsEnemy) == 1) stage = new SheetStage("u01 u02", phone, true, CutInMode.Full);
            stage.Show.Hang("u01", Paintings.AllThree());
            // The whole length only where somebody looks at a film: a small phone and a tablet, alone.
            var film = Environment.GetEnvironmentVariable("SHOWCASE_FILM") == "1";
            var glass = new Glass(stage.Fight, stage.Layout, film ? .6667f : .25f) { Hers = Body.Value };
            var name = $"{SheetStage.Phones[phone].Name}-{action}{(isTogether ? "-together" : "")}";
            var words = new List<string>();
            stage.Rest(.5f);
            stage.Tap(0, tap);
            var seen = 0;
            for (var picture = 0; picture < (film ? 60 * 3 : 60 * 2); picture++)
            {
                stage.Next();
                if (picture % (film ? 2 : 12) != 0) continue;
                glass.Draw(stage.Show, stage.Effects, bodies: stage.Bodies);
                glass.DrawCutIn(stage.Show, _ => Hers.Value);
                glass.Save(Attacks.Picture($"showcase/{name}/{words.Count:000}.ppm"), false);
                var (word, level) = (stage.Show.Name, stage.Show.LevelWord);
                words.Add(string.Join(" ", new[] { word.X, word.Y, word.Scale, word.Alpha, level.X, level.Y, level.Scale, level.Alpha }.Select(n => n.ToString("0.###", CultureInfo.InvariantCulture))));
                if (stage.Show.Over.Any(p => p.Layer != null && p.Alpha > 0)) seen++;
            }
            File.WriteAllLines(Attacks.Picture($"showcase/{name}/words.txt"), words);
            Assert.Greater(seen, 1, "she is seen");
        }
    }
}
#endif
