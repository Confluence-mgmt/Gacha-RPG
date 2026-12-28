using Game.App;
using Game.Menu;
using Game.Purchases;
using UnityEngine;

namespace Game.MoneyPages
{
    /// <summary>Makes the pages about money known and gives them what only Unity has.</summary>
    public static class MoneyPagesFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            foreach (var place in MoneyPlaces.All()) MenuPlaces.Add(place);
            MoneyPlaces.Flow = () => PurchasesFeature.Flow;
            MoneyPlaces.OpenAddress = Application.OpenURL;
        }
    }
}
