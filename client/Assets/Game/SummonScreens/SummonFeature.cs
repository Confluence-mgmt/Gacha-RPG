using Game.App;
using Game.Comfort;
using Game.Menu;
using UnityEngine;

namespace Game.SummonScreens
{
    /// <summary>Makes the tab Summon known, and lends the stage the pictures of the units.</summary>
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
            StageFigures.Of = FigureOnStage.Of;
            StageFigures.Free = Game.FramePlayer.UnitLibrary.Clear;
        }
    }
}
