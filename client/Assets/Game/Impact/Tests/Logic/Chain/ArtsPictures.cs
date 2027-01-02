#if !UNITY_5_3_OR_NEWER // it needs nothing of Unity, and reads picture files with what only dotnet has: UnityJobTests.WhatUnityLeavesOutRunsHere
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
    /// A played fight as the glass shows it, with everything that is drawn: place, figures, effects, cut-ins with their paintings. For people and the judges, in client/Build/effects/arts (not in git).
    /// ARTS_MS is a list of moments, or from-to-step, after the first finger; without it nothing is drawn. ARTS_STAGE, ARTS_AUTO=1, ARTS_SCALE, ARTS_ORDER (the heroes in the order of the fingers),
    /// ARTS_SPEED (2), ARTS_HIGH (0:3, the first hero alone with his superArts),
    /// ARTS_EACH (pictures from one finger to the next), ARTS_PARTY (u02,u05,…), ARTS_HEIGHT (of the glass, 1920), ARTS_FALL=1 (on Auto: the enemies fall, and all have their Arts at every moment), ARTS_OUT (the folder).
    /// </summary>
    public sealed class ArtsPictures
    {
        [Test]
        public void OfAFight()
        {
            if (Get("ARTS_MS", "") is not { Length: > 0 } wanted) return;
            var place = Get("ARTS_STAGE", ArtsStage.Giant);
            var isAuto = Get("ARTS_AUTO", "0") == "1";
            var order = Get("ARTS_ORDER", "3,1,2,0").Split(',').Select(Whole).ToArray();
            var party = Get("ARTS_PARTY", "") is { Length: > 0 } ids ? ids.Split(',') : null;
            var (scale, each, folder) = (float.Parse(Get("ARTS_SCALE", ".5"), CultureInfo.InvariantCulture), Whole(Get("ARTS_EACH", "15")), Get("ARTS_OUT", Attacks.Picture("arts")));
            var stage = new ArtsStage(place, 2, isAuto, party: party, enemiesFall: Get("ARTS_FALL", "0") == "1", height: Whole(Get("ARTS_HEIGHT", "1920")));
            while (stage.Fight.Clock.Speed != Whole(Get("ARTS_SPEED", "1"))) stage.Fight.Clock.NextSpeed();
            var paintings = new Dictionary<string, Dictionary<string, (byte[], int)>>();
            foreach (var unit in stage.Fight.Figures.Where(f => !f.IsEnemy).Select(f => f.Id).Distinct().Where(Paintings.Heroes.Contains))
            {
                var book = Paintings.Of(unit);
                paintings[unit] = book.Files.ToDictionary(f => f, f => CameraPictures.Read(Path.Combine(Paintings.FolderOf(unit), f + ".png")));
                stage.Show.Hang(unit, book);
            }
            var played = new PlayedGlass(stage, place);
            var glass = new Glass(stage.Fight, stage.Layout, scale) { IsSmooth = true, HasOrderOfBlows = true, Hers = new Drawings(CameraPictures.Read), Painted = played, ShadowOf = played.ShadowOf, Pages = new PaintedPages() };
            for (var k = 0; k < (Get("ARTS_FALL", "0") == "1" ? 0 : isAuto ? 300 : 274); k++) stage.Next();
            if (!isAuto) for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
            // One finger that asks for more than an Arts: "0:3" is the first hero with his superArts.
            var high = Get("ARTS_HIGH", "") is { Length: > 0 } asked ? asked.Split(':').Select(Whole).ToArray() : null;
            if (high != null) stage.Fill(high[0], high[1] * 100_000);
            var start = stage.Now;
            var moments = new Queue<int>(wanted.Contains('-') ? Range(wanted.Split('-').Select(Whole).ToArray()) : wanted.Split(',').Select(Whole));
            for (var k = 0; moments.Count > 0; k++)
            {
                for (var i = 0; i < order.Length && !isAuto; i++) if (k == i * each && high == null) stage.Flick(order[i]);
                if (k == 0 && high != null) stage.Fight.Press(new Game.Sim.BattleInput(0, 0, high[0], Game.Sim.InputAction.Arts + (high[1] - 1)));
                for (var i = 0; i < 4 && isAuto && Get("ARTS_FALL", "0") == "1"; i++) stage.Fill(i, 100_000);
                stage.Next();
                if ((stage.Now - start) * 1000 < moments.Peek()) continue;
                glass.Draw(stage.Show, stage.Effects, bodies: stage.Bodies);
                glass.DrawCutIn(stage.Show, layer => paintings[stage.Fight.Figures[stage.Show.OnTheGlass.Unit].Id][layer.File]);
                var file = Path.Combine(folder, $"{moments.Dequeue():00000}.ppm");
                glass.Save(file, false);
                var id = stage.Fight.Figures[stage.Show.OnTheGlass.Unit].Id;
                var unit = Fights.Config.Tables.UnitTable.All.First(u => u.Id == id);
                var who = stage.Show.OnTheGlass.Level switch { ActionSlot.Arts => unit.Arts, ActionSlot.TrueArts => unit.TrueArts, _ => unit.SuperArts };
                var (name, level) = (stage.Show.Name, stage.Show.LevelWord);
                File.WriteAllText(file + ".txt", FormattableString.Invariant($"{scale} {name.X} {name.Y} {name.Scale} {name.Alpha} {level.X} {level.Y} {level.Scale} {level.Alpha}\n{who}\n{stage.Show.OnTheGlass.Level}\n"));
            }

            static IEnumerable<int> Range(int[] n) => Enumerable.Range(0, ((n[1] - n[0]) / n[2]) + 1).Select(i => n[0] + (i * n[2]));
            static int Whole(string text) => int.Parse(text, CultureInfo.InvariantCulture);
            static string Get(string name, string usual) => Environment.GetEnvironmentVariable(name) ?? usual;
        }
    }
}
#endif
