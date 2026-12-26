using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;

namespace Game.SummonScreens
{
    /// <summary>One move of a unit on the stage: its kind in words, the id of its skill, and what its action is called in the art.</summary>
    internal sealed class StageMove
    {
        public StageMove(string words, string skill, string action, float time, float x) => (Words, Skill, Action, Time, X) = (words, skill, action, time, x);

        public string Words { get; }
        public string Skill { get; }
        public string Action { get; }

        /// <summary>Milliseconds until the next one, as measured in the recording. A unit with art takes as long as its action.</summary>
        public float Time { get; }

        /// <summary>Where the unit stands: the largest move needs the most room in front of it.</summary>
        public float X { get; }
    }

    /// <summary>One page of the stage of a banner.</summary>
    internal abstract class StagePage
    {
        /// <summary>
        /// In the order of the recording: the poster, then for each new unit its moves live and then its values. The units that a banner is
        /// about come first, a banner about nobody shows the best it has. At most three.
        /// </summary>
        public static List<StagePage> Of(GameConfig config, BannerPage page)
        {
            var pages = new List<StagePage> { new PosterPage() };
            var best = page.Info.Next.Tiers.OrderByDescending(t => t.Tier).FirstOrDefault()?.Items ?? Array.Empty<ItemChance>();
            var ids = best.Where(i => i.Featured).Select(i => i.Id).ToArray();
            if (page.Info.Featured is { } about) ids = ids.Prepend(about).Distinct().ToArray();
            if (ids.Length == 0) ids = best.Select(i => i.Id).ToArray();
            foreach (var id in ids.Take(3))
            {
                // One that this app does not know yet has only its name.
                if (config.Tables.UnitTable.TryFindById(id, out var unit))
                {
                    pages.Add(new MovesPage(unit));
                    pages.Add(new ValuesPage(id, unit, null));
                }
                else pages.Add(new ValuesPage(id, null, config.Tables.EquipmentTable.TryFindById(id, out var item) ? item : null));
            }
            return pages;
        }
    }

    internal sealed class PosterPage : StagePage { }

    internal sealed class MovesPage : StagePage
    {
        public MovesPage(Unit unit)
        {
            Unit = unit;
            Moves = new[]
            {
                new StageMove(TextIds.Skill, unit.Skill, "skill", 2700, 620),
                new StageMove("arts", unit.Arts, "arts", 2000, 660),
                new StageMove("true_arts", unit.TrueArts ?? "", "true_arts", 2300, 660),
                new StageMove("super_arts", unit.SuperArts ?? "", "super_arts", 4900, 850),
            }.Where(m => m.Skill != "").ToArray();
        }

        public Unit Unit { get; }
        public StageMove[] Moves { get; }
    }

    internal sealed class ValuesPage : StagePage
    {
        public ValuesPage(string id, Unit? unit, Equipment? item) => (Id, Unit, Item) = (id, unit, item);

        public string Id { get; }
        public Unit? Unit { get; }
        public Equipment? Item { get; }
    }

    /// <summary>
    /// A unit with its own pictures on the stage, drawn frame by frame over the floor. Unity brings it (FigureOnStage); without art, and
    /// in tests, there is none and a figure of the look makes the move.
    /// </summary>
    public interface IStageFigure
    {
        /// <summary>False: it has no such action.</summary>
        bool Play(string action);

        /// <summary>True when the action is over.</summary>
        bool Advance(double seconds);

        /// <summary>ground: the part it stands on. x and up: its feet, from the left and from the bottom of that part.</summary>
        void Draw(string ground, float x, float up);

        /// <summary>Nothing of it is to be seen any more.</summary>
        void Hide();
    }

    public static class StageFigures
    {
        /// <summary>Null: this unit has no pictures yet.</summary>
        public static Func<string, IStageFigure?> Of { get; set; } = _ => null;

        /// <summary>All pictures may go: the menus are left.</summary>
        public static Action Free { get; set; } = () => { };
    }
}
