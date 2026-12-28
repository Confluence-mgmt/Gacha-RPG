#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Android;

namespace Game.Net
{
    /// <summary>
    /// Android: a key in the Keystore, through Net/Plugins/DeviceSecretStore.java. The class is called by its name: whoever turns
    /// on Minify in the player settings keeps com.game.net.** in the ProGuard file.
    /// </summary>
    internal sealed class KeystoreSecretStore : ISecretStore
    {
        private const string Java = "com.game.net.DeviceSecretStore";

        public SecretRead Read()
        {
            try
            {
                using var store = new AndroidJavaClass(Java);
                return NativeAnswers.FromKeystore(store.CallStatic<string>("read", AndroidApplication.currentContext));
            }
            catch (Exception e) { return new SecretRead(SecretState.Later, null, e.GetType().Name); }
        }

        public string? Save(byte[] secret, bool replace)
        {
            try
            {
                using var store = new AndroidJavaClass(Java);
                return store.CallStatic<string>("save", AndroidApplication.currentContext, Convert.ToBase64String(secret), replace);
            }
            catch (Exception e) { return e.GetType().Name; }
        }

        public string? SetAsideUnreadable()
        {
            try
            {
                using var store = new AndroidJavaClass(Java);
                return store.CallStatic<string>("setAside", AndroidApplication.currentContext);
            }
            catch (Exception e) { return e.GetType().Name; }
        }
    }
}
#endif
