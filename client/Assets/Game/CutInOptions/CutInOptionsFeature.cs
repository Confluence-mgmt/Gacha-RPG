using Game.Impact;
using Game.MenuPages;
using UnityEngine;

namespace Game.CutInOptions
{
    /// <summary>
    /// Brings the cut-ins of the fights to the page of the options. An assembly of its own: with it in MenuPages, everybody who uses a page of the menus
    /// would have to name all of the fight.
    /// </summary>
    internal static class CutInOptionsFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => OptionsPage.CutIns = new CutInChoice(() => ImpactFeature.CutIns);
    }
}
