#if !UNITY_5_3_OR_NEWER // it needs nothing of Unity, and reads a picture file with what only dotnet has: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Pictures of the cut-ins of all ten heroes, to look at and for the judges, in client/Build/effects/heroes (not in git). HERO_CUTINS=u02,u05 writes those, all for everybody;
    /// without it nothing is drawn. HERO_MS is a list of moments, HERO_SCALE the pixels for one unit, HERO_PHONE the phone. The words are laid over by art-src/u01/showcase/words.py.
    /// </summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class HeroCutInPictures
    {
        private static readonly Dictionary<ActionSlot, int[]> Moments = new Dictionary<ActionSlot, int[]>
        {
            [ActionSlot.Arts] = new[] { 120, 240, 500, 740 },
            [ActionSlot.TrueArts] = new[] { 130, 260, 700, 1100 },
            [ActionSlot.SuperArts] = new[] { 150, 400, 620, 1300 },
        };

        [Test]
        public void OfEachHero([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit, [Values(ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts)] ActionSlot level)
        {
            var wanted = Environment.GetEnvironmentVariable("HERO_CUTINS") ?? "";
            if (wanted != "all" && !wanted.Split(',').Contains(unit)) return;
            var book = Paintings.Of(unit);
            if (book.Of(level) == null) return;
            var phone = int.Parse(Environment.GetEnvironmentVariable("HERO_PHONE") ?? "0", CultureInfo.InvariantCulture);
            var scale = float.Parse(Environment.GetEnvironmentVariable("HERO_SCALE") ?? ".5", CultureInfo.InvariantCulture);
            var moments = Environment.GetEnvironmentVariable("HERO_MS")?.Split(',').Select(m => int.Parse(m, CultureInfo.InvariantCulture)).ToArray() ?? Moments[level];
            var stage = new SheetStage("u01", phone, hasSheets: false);
            stage.Rest(.3f);
            var hero = Fights.Config.Tables.UnitTable.All.First(u => u.Id == unit);
            var reel = new CutInReel(book, ElementOf(unit), level, Fights.Config.Impact!, Fights.Config.Combat.CutIn, stage.Layout);
            var pictures = book.Files.ToDictionary(f => f, f => CameraPictures.Read(Path.Combine(Paintings.FolderOf(unit), f + ".png")));
            var skill = level == ActionSlot.Arts ? hero.Arts : level == ActionSlot.TrueArts ? hero.TrueArts : hero.SuperArts;
            var ground = new PaintedGlass(Game.BattleView.Place.Of(Fights.Config, "s1_1"), true);
            foreach (var ms in moments)
            {
                var glass = new Glass(stage.Fight, stage.Layout, scale) { IsSmooth = true, Painted = ground };
                glass.Draw(stage.Show, null);
                reel.At(ms);
                var (word, small) = (reel.Name, reel.LevelWord);
                // HERO_BAND: in a fight together, so high over all heads.
                if (Environment.GetEnvironmentVariable("HERO_BAND") is { } band)
                    ShowcaseShow.Draw(reel.Over, ref word, ref small, ms, reel.LengthMs, level, Fights.Config.Impact!.CutIns.Of(level), book.Of(level)!, ImpactRows.TintOf(ElementOf(unit)), ImpactRows.TintOf(ElementOf(unit)), true, true, false, false, false, 1, float.Parse(band, CultureInfo.InvariantCulture), stage.Layout);
                glass.DrawCutIn(reel.Over, layer => pictures[layer.File]);
                var file = Attacks.Picture($"heroes/{unit}-{level}-{SheetStage.Phones[phone].Name}-{ms:0000}.ppm");
                glass.Save(file, false);
                File.WriteAllText(file + ".txt", string.Join(" ", new[] { scale, word.X, word.Y, word.Scale, word.Alpha, small.X, small.Y, small.Scale, small.Alpha }.Select(n => n.ToString("0.###", CultureInfo.InvariantCulture))) + $"\n{skill}\n{level}\n");
            }
        }

        private static Game.Sim.Element ElementOf(string unit) => Enum.Parse<Game.Sim.Element>(Fights.Config.Tables.UnitTable.All.First(u => u.Id == unit).Element.ToString());
    }
}
#endif
