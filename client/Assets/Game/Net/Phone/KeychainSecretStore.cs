#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;

namespace Game.Net
{
    /// <summary>iOS: the Keychain, through Net/Plugins/DeviceSecret.mm.</summary>
    internal sealed class KeychainSecretStore : ISecretStore
    {
        private const int Room = 4096; // the keys of all accounts of this phone

        public SecretRead Read()
        {
            var bytes = new byte[Room];
            var status = GameDeviceSecretRead(bytes, Room, out var length);
            // A length that does not fit is a wrong length: DeviceAccount says so.
            var secret = new byte[length <= Room ? length : 0];
            System.Array.Copy(bytes, secret, secret.Length);
            return NativeAnswers.FromKeychain(status, secret);
        }

        public string? Save(byte[] secret, bool replace)
        {
            var status = GameDeviceSecretSave(secret, secret.Length, replace ? 1 : 0);
            return status == 0 ? null : "keychain " + status;
        }

        public string? SetAsideUnreadable()
        {
            var status = GameDeviceSecretSetAside();
            return status == 0 ? null : "keychain " + status;
        }

        [DllImport("__Internal")]
        private static extern int GameDeviceSecretSetAside();

        [DllImport("__Internal")]
        private static extern int GameDeviceSecretRead([Out] byte[] bytes, int room, out int length);

        [DllImport("__Internal")]
        private static extern int GameDeviceSecretSave(byte[] bytes, int length, int replace);
    }
}
#endif
