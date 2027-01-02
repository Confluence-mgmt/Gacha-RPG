using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleOverlay.Tests;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// The large words stand in the sky (ruling R120, T-274): "Victory" hid a hero completely. So each of them is held against each face in its fight, in every picture in which it stands, on every glass: for
    /// every hero, for every giant and for the people of every last battle.
    /// </summary>
    public sealed class SkyTests
    {
        /// <summary>What a letter covers of its size, over and under the middle of the large ones (Grenze): half of a large one, and what a small one goes higher and a y goes lower.</summary>
        private const float Up = .305f + .06f, Down = .305f, Hangs = .2f;

        private static IEnumerable<string> Teams()
        {
            var ids = Fights.Config.Tables.UnitTable.All.Select(u => u.Id).ToArray();
            for (var i = 0; i < ids.Length; i += 2) yield return string.Join(" ", Enumerable.Range(0, 4).Select(k => ids[(i + k) % ids.Length]));
        }

        /// <summary>One stage for each kind of last battle.</summary>
        private static IEnumerable<string> Stages() => Kinds(true);
        private static IEnumerable<string> Singles() => Kinds(false);

        private static IEnumerable<string> Kinds(bool hasMore)
        {
            var seen = new HashSet<string>();
            foreach (var stage in Fights.Config.Tables.StageTable.All.Where(s => s.Waves.Count > 1 == hasMore))
                if (seen.Add(System.Text.RegularExpressions.Regex.Replace(string.Join(",", stage.Waves.Last().Enemies.Select(e => e.Boss ?? e.Enemy)), "_(l[0-9]+|first|easy|advanced|hard|expert)", ""))) yield return stage.Id;
        }

        [Test]
        public void EveryTeamUnderTheWords([ValueSource(nameof(Teams))] string team) => Play(team, "s1_5");

        [Test]
        public void EveryLastBattleUnderTheWords([ValueSource(nameof(Stages))] string stage) => Play("u01 u02 u04 u07", stage);

        /// <summary>1-1 and the raids have one battle only, so nothing says that it is the last. The two giants of the raids are seen nowhere else.</summary>
        [Test]
        public void EverySingleBattleUnderTheWords([ValueSource(nameof(Singles))] string stage) => Play("u01 u02 u04 u07", stage, false);

        private static void Play(string team, string stage, bool hasLast = true)
        {
            var seen = new HashSet<string>();
            var faults = new List<string>();
            foreach (var wins in new[] { true, false })
            {
                // Whoever shall win stands long enough: those of 1-1 fall at the first blow.
                var fight = RealFights.Start(team, stage, 3, false, false, setup => wins ? setup : setup with { Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = e.Unit with { MaxHealth = e.Unit.MaxHealth * 50 } }).ToArray() }).ToArray() });
                var desks = Enumerable.Range(0, Desk.Glasses.Length).Select(i => new Desk(fight, i)).ToArray();
                for (var i = 0; i < 60 * 300 && desks[0].Overlay.End.Phase <= EndPhase.Word; i++)
                {
                    // Nobody falls before the last battle, and there one side soon does.
                    foreach (var unit in fight.State.Units.Where(u => u.Present && u.Alive))
                    {
                        var isMine = unit.Setup.PlayerSlot >= 0 && fight.Figures[unit.Index].IsEnemy == false;
                        var isLast = fight.State.Wave == fight.State.WaveCount - 1 && fight.Moment.Kind == MomentKind.None && (hasLast ? seen.Contains((wins ? "won" : "lost") + " Last gone") : i > 120);
                        if (isMine) unit.Health = isLast && !wins ? Math.Min(unit.Health, 1) : unit.MaxHealth;
                        else if (wins || !isLast) unit.Health = Math.Min(unit.Health, !isLast && fight.State.Wave == fight.State.WaveCount - 1 ? unit.Health : 1);
                    }
                    fight.Pass(1 / 60f);
                    foreach (var desk in desks) desk.Overlay.Draw(1 / 60f);
                    for (var g = 0; g < desks.Length; g++) Look(desks[g], Desk.Glasses[g].Name, wins, seen, faults);
                }
            }
            CollectionAssert.IsEmpty(faults.Distinct().Take(20));
            CollectionAssert.IsSupersetOf(seen, hasLast ? new[] { "Last", "Victory", "Defeat" } : new[] { "Victory", "Defeat" });
        }

        private static void Look(Desk desk, string glass, bool wins, HashSet<string> seen, List<string> faults)
        {
            foreach (var word in new[] { "Last", "Victory", "Defeat" })
            {
                // As it stands: all its letters are there, and as large as they stay.
                var letters = desk.Overlay.Sheet.Groups.Where(g => g.On && g.Marks[0].Kind == UiKit.PieceKind.Word && g.Id.StartsWith(word + "/", StringComparison.Ordinal)).ToArray();
                if (letters.Length == 0 && word == "Last" && seen.Contains("Last")) seen.Add((wins ? "won" : "lost") + " Last gone");
                if (letters.Length == 0 || letters.Any(l => l.Alpha < 1)) continue;
                seen.Add(word);
                if (letters.Min(l => l.Scale) < letters.Max(l => l.Scale) * .8f) continue;
                var size = Desk.Look.Role(letters[0][""].Role).Size;
                float top = letters.Min(l => l.Box.MiddleY + l.Y - size * l.Scale * Up), foot = letters.Max(l => l.Box.MiddleY + l.Y + size * l.Scale * (Down + (l[""].Text == "y" ? Hangs : 0)));
                if (desk.Group(word + "/Band") is { On: true, Alpha: > 0 } band) (top, foot) = (Math.Min(top, band.Marks[0].Box.Y + band.Y), Math.Max(foot, band.Marks[0].Box.Bottom + band.Y));
                // A letter that lands swells for a moment: a little over the edge that a phone keeps for itself, and never near that of the glass.
                if (top < desk.Glass.Above - 16) faults.Add($"{word} on {glass}: it goes out of the glass, {top:0}");
                if (letters[0].Scale * size * .61f < 70) faults.Add($"{word} on {glass}: its letters are only {letters[0].Scale * size * .61f:0} high");
                foreach (var button in new[] { "Menu", "Speed" })
                    if (desk.Group(button) is { On: true } b && b.Alpha > .05f && b.Box.Bottom > top && b.Box.Y < foot && letters.Min(l => l.Alpha) >= 1 && desk.Overlay.End.Since > .2f && word != "Last") faults.Add($"{word} on {glass}: {button} shines through it");
                foreach (var figure in desk.Fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive))
                {
                    var head = desk.Fight.PlaceOnGlass(desk.Field, figure).HeadY;
                    if (foot > head) faults.Add($"{word} on {glass} ends at {foot:0}, and the face of {figure.Id} begins at {head:0}");
                }
            }
        }
    }
}
