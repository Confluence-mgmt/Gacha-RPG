using Game.App;
using Game.Comfort;
using Game.HandOver;
using Game.Menu;
using Game.Net;
using Game.UiKit;
using UnityEngine;

namespace Game.MenuPages
{
    /// <summary>Makes the pages of the last tab known, gives them what only Unity has, and says to the server that the player is here.</summary>
    public sealed class MenuPagesFeature : IFeature
    {
        public string Id => "MenuPages";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Home) frame.gameObject.AddComponent<HereKeeper>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            foreach (var place in MenuPagesPlaces.All()) MenuPlaces.Add(place);
            OptionsPage.Settings = () => GameComfort.Settings;
            OptionsPage.Build = () => ShownBuild.Line?.Invoke();
            (KitScreen.LetterScale, KitScreen.ElementShapes) = (() => GameComfort.Settings.TextScale, () => GameComfort.Settings.ElementShapes);
            MenuDesk.Still = UiKit.Bridge.Still = BattleView.StageCard.Still = () => GameComfort.Settings.ReducedShake;
            LicencesPage.Read = path => (Resources.Load<TextAsset>(path) ?? throw new System.InvalidOperationException("there is no text " + path)).text;
            SupportPage.Copy = words => GUIUtility.systemCopyBuffer = words;
            PersonalDataPage.HandOver = () => HandOverFeature.Files;
            Typing.Start = PhoneKeyboard.Open;
            HereKeeper.Forget();
            Features.Add(new MenuPagesFeature());
        }

    }

    /// <summary>Lives with the Home scene. What it knows outlives the scene, so a fight does not make it speak too often.</summary>
    [DisallowMultipleComponent]
    internal sealed class HereKeeper : MonoBehaviour
    {
        private static Here _here = new Here();

        internal static void Forget()
        {
            Here.Forget();
            _here = new Here();
        }

        private void Update()
        {
            if (SignIn.IsIn) _here.Tick(GameTime.Delta * 1000, SignIn.Player, GameNet.Server);
        }
    }
}
