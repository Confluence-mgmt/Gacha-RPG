#if UNITY_EDITOR
using System;
using System.IO;

namespace Game.Net
{
    /// <summary>
    /// A STAND-IN for the editor on a computer, where there is no Keychain and no Keystore: an open file in Library, which is
    /// never committed. The whole file is inside #if UNITY_EDITOR, so it cannot get into an app.
    /// </summary>
    internal sealed class EditorOnlySecretStore : ISecretStore
    {
        private const string Place = "Library/EditorOnlyDeviceSecret.bin";

        public SecretRead Read()
        {
            try { return File.Exists(Place) ? SecretRead.Found(File.ReadAllBytes(Place)) : new SecretRead(SecretState.None); }
            catch (Exception e) { return new SecretRead(SecretState.Later, null, e.GetType().Name); }
        }

        public string? Save(byte[] secret, bool replace)
        {
            if (File.Exists(Place) && !replace) return "there is one already";
            try { File.WriteAllBytes(Place, secret); }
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
