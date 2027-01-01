using Game.App;
using Game.Comfort;
using Game.Menu;
using UnityEngine;

namespace Game.SummonScreens
{
    /// <summary>Makes the tab Summon known, and lets the heroes with score sheets play on the stage.</summary>
    internal static class SummonFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            var memory = new PullMemory(SummonPlaces.Folder(PhoneFolder.Path), Debug.LogWarning);
            foreach (var place in SummonPlaces.All(memory)) MenuPlaces.Add(place);
            RevealPopUp.Still = () => GameComfort.Settings.ReducedShake;
            RevealPopUp.Calm = () => GameComfort.Settings.ReducedFlashes;
            RevealPopUp.Opened = PortalSound.Play;
            StageFigures.Has = StageGlass.Has;
            StageFigures.Of = StageGlass.Of;
            StageFigures.Free = StageGlass.Free;
        }
    }
}
