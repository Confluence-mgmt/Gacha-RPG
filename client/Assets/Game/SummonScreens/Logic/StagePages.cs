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
        public StageMove(string words, string skill, string action, float time, float light) => (Words, Skill, Action, Time, Light) = (words, skill, action, time, light);

        public string Words { get; }
        public string Skill { get; }
        public string Action { get; }

        /// <summary>Milliseconds until the next one, as measured in the recording. Who plays takes as long as his action.</summary>
        public float Time { get; }

        /// <summary>How large the light behind a painting is: the greater the move, the larger.</summary>
        public float Light { get; }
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
                new StageMove("arts", unit.Arts, "arts", 2000, 820),
                new StageMove("true_arts", unit.TrueArts ?? "", "true_arts", 2300, 1000),
                new StageMove("super_arts", unit.SuperArts ?? "", "super_arts", 4900, 1200),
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

    /// <summary>A hero with score sheets who plays on the stage, over the whole of it. Unity brings it (StageGlass); in tests there is none.</summary>
    public interface IStageFigure
    {
        /// <summary>False: his pictures are still on their way. Until then nothing below may be asked.</summary>
        bool IsReady { get; }

        /// <summary>The stage has been drawn with him in it, so his painting may go. Not any more after Hide.</summary>
        bool IsSeen { get; }

        /// <summary>skill, arts, true_arts or super_arts. False: he has no such action.</summary>
        /// <param name="atOnce">A finger asked for it, maybe in the middle of another one.</param>
        bool Play(string action, bool atOnce);

        /// <summary>True when the action is over.</summary>
        bool Advance(double seconds);

        /// <summary>ground: the part that it fills. Another one than before: it goes there.</summary>
        void Draw(string ground);

        /// <summary>Nothing of it is to be seen any more, until it is drawn again.</summary>
        void Hide();
    }

    /// <summary>The place for the cut-in of an Arts (T-217): it comes before the move, over the whole stage, and the fight waits for it.</summary>
    public interface IStageCutIn
    {
        /// <summary>False: this hero has none for this action.</summary>
        bool Begin(string unit, string action);

        /// <summary>True when it is over.</summary>
        bool Advance(double seconds);

        void Draw(string ground);
        void Hide();
    }

    public static class StageFigures
    {
        /// <summary>He has score sheets and nothing is wrong with them, so he will play. Everybody else stands there as his painting. Asked with every picture.</summary>
        public static Func<string, bool> Has { get; set; } = _ => false;

        /// <summary>Asked only for somebody who has. Null: his files are broken, and the painting stays.</summary>
        public static Func<string, IStageFigure?> Of { get; set; } = _ => null;

        /// <summary>Null: no cut-ins here yet, and the moves follow each other.</summary>
        public static IStageCutIn? CutIn { get; set; }

        /// <summary>All pictures may go: the menus are left.</summary>
        public static Action Free { get; set; } = () => { };
    }
}
