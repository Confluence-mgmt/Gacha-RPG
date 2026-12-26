using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>The Battle scene is loading. Until it is there nothing takes a tap: a second Battle would ask the player to give up the very fight that is coming.</summary>
    internal sealed class LeavingPopUp : MenuPopUp
    {
        public override bool HasClose => false;

        /// <summary>The menus went, and nobody waits for the fight any more.</summary>
        public bool IsGone { get; private set; }

        public override void Left() => IsGone = true;

        public override IEnumerable<Element> Parts()
        {
            yield return Make.Text("Word", "middle", 240, 1140, 600, 60, Desk.Words.Text(Menu.TextIds.Wait), "section", "center");
        }
    }
}
