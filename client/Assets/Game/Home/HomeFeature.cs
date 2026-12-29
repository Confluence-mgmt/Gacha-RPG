using System.IO;
using Game.App;
using Game.Comfort;
using Game.Menu;
using UnityEngine;

namespace Game.Home
{
    /// <summary>Makes the places of Home known. The scene itself belongs to Menu.</summary>
    internal static class HomeFeature
    {
        /// <summary>It belongs to the account, and Boot takes it away with it (AccountPlaces).</summary>
        private static string Folder => Path.Combine(PhoneFolder.Path, "home");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            AccountPlaces.Add("Home", () => Folder);
            LoginPopUp.Notes = new LoginNotes(Folder, problem => Debug.LogWarning("Home: " + problem));
            HomePage.Still = () => GameComfort.Settings.ReducedShake;
            foreach (var place in HomePlaces.All()) MenuPlaces.Add(place);
        }
    }
}
