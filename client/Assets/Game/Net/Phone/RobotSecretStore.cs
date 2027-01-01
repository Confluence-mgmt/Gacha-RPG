#if UNITY_STANDALONE_LINUX && GAME_TEST_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using Game.App;

namespace Game.Net
{
    /// <summary>
    /// A STAND-IN for the robot that plays the app on Linux (tools/robot), where there is no Keychain and no Keystore: an open file. The player in it is made up and
    /// his server runs for minutes. The whole file is for a test build on Linux, so no phone has it: PhoneStorageTests.
    /// </summary>
    internal sealed class RobotSecretStore : ISecretStore
    {
        private static string Place => Path.Combine(PhoneFolder.Path, "robot-device-secret.bin");

        public SecretRead Read()
        {
            try { return File.Exists(Place) ? SecretRead.Found(File.ReadAllBytes(Place)) : new SecretRead(SecretState.None); }
            catch (Exception e) { return new SecretRead(SecretState.Later, null, e.GetType().Name); }
        }

        public string? Save(byte[] secret, bool replace)
        {
            try
            {
                if (File.Exists(Place) && !replace) return "there is one already";
                File.WriteAllBytes(Place, secret);
            }
            catch (Exception e) { return e.GetType().Name; }
            return null;
        }

        public string? SetAsideUnreadable()
        {
            try { if (File.Exists(Place)) File.Move(Place, Place + ".unreadable-" + DateTime.UtcNow.Ticks); }
            catch (Exception e) { return e.GetType().Name; }
            return null;
        }
    }
}
#endif
