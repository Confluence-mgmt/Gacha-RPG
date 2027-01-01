using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Game.Menu;

namespace Game.Quests
{
    /// <summary>What this feature brings, and the steps from a stage to its fight that every list here shares.</summary>
    public static class QuestPlaces
    {
        public const string Quests = "Quests", World = "World", Exploring = "Exploring";

        /// <summary>Of others. No button as long as nobody brings them. Room gets the id of the stage, Units and Columns the number of the team, Shop the id of the shop.</summary>
        public const string Room = "Room", Units = "Units", Columns = "Columns", Shop = "Shop";

        /// <summary>Told with every picture of the page with Battle and of every list, with null: the scene after a fight may open there. And once when Battle is tapped, with the stage: the one before it. Story sets both. Null: there are none.</summary>
        public static Action<MenuDesk, MenuPage, string?>? Scenes { get; set; }

        /// <summary>Opens the scenes of a stage again. It answers null when that stage has none.</summary>
        public static Func<MenuDesk, string, Action?>? ReadAgain { get; set; }

        private static readonly ConditionalWeakTable<MenuWay, Choice> Choices = new ConditionalWeakTable<MenuWay, Choice>();

        public static IEnumerable<MenuPlace> All()
        {
            yield return new MenuPlace(Quests, ToTheNewest) { Missions = new[] { "stage_won", "story", "boss_won" }, Flag = _ => QuestFight.Result?.Invoke(null) == null ? null : TextIds.ResultWaits };
            yield return new MenuPlace(World, () => new MapPage());
            yield return new MenuPlace(Exploring, () => new ExploringPage());
        }

        /// <summary>The team and the tick that were chosen last, as long as the app runs.</summary>
        public static Choice ChoiceOf(MenuDesk desk) => Choices.GetOrCreateValue(desk.Way);

        /// <summary>A stage was tapped. Alone or together is only asked where both are possible.</summary>
        internal static void Choose(MenuDesk desk, string id, bool together)
        {
            if (!desk.Player.Loaded || !(Stages.Row(desk, id) is { } stage) || IsShut(desk, id)) return;
            if (together && MenuPlaces.Find(Room) != null) desk.Go(new ModePage(id));
            else Prepare(desk, id);
        }

        /// <summary>To the team, or first to the energy. Afterwards the player stands where he stood.</summary>
        internal static void Prepare(MenuDesk desk, string id)
        {
            if (!desk.Player.Loaded || IsShut(desk, id) || IsShort(desk, id)) return;
            desk.Go(new PreparePage(id));
        }

        /// <summary>True: no fight can begin there, and the player was told why.</summary>
        public static bool IsShut(MenuDesk desk, string id)
        {
            if (!(Stages.Row(desk, id) is { } stage)) return true;
            if (!(Stages.WhyNot(desk, stage) is { } why)) return false;
            desk.Open(new MessagePopUp(why.Title, why.Text, desk.Words.Text(Menu.TextIds.Close)));
            return true;
        }

        /// <summary>True: there is not enough energy, and the player sees what helps.</summary>
        public static bool IsShort(MenuDesk desk, string id)
        {
            if (!(Stages.Row(desk, id) is { } stage) || desk.Player.EnergyAt(desk.Now).Points >= Stages.Cost(desk, stage)) return false;
            desk.Open(new EnergyPopUp(id));
            return true;
        }

        /// <summary>First the newest stages, and in front of them the result that the player has not seen. Back leads to their chapter, then to the map.</summary>
        private static void ToTheNewest(MenuDesk desk)
        {
            var spot = new Spot();
            desk.Way.Push(World, new MapPage());
            desk.Way.Push(World, new ChapterPage(spot));
            var list = new StoryListPage(spot);
            if (QuestFight.Result?.Invoke(null) is { } result)
            {
                desk.Way.Push(World, list);
                desk.Go(result);
            }
            else desk.Go(list);
        }

        public sealed class Choice
        {
            /// <summary>0: none yet.</summary>
            public int Team { get; set; }

            public bool Auto { get; set; } = true;

            /// <summary>What was chosen last for fights that follow by themselves: on to the next stage, and how many. 0: no limit.</summary>
            public bool Next { get; set; }
            public int Many { get; set; } = 5;
        }
    }
}
