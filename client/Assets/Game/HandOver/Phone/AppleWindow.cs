#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;

namespace Game.HandOver
{
    /// <summary>iOS: Plugins/HandOver/HandOver.mm.</summary>
    internal sealed class AppleWindow : IPhoneWindow
    {
        public string Folder { get; } = GameHandOverFolder();

        public WindowSays Says => PhoneAnswers.FromApple(GameHandOverState());

        public void Open(string file) => GameHandOverOpen(file);

        public void Close() => GameHandOverClose();

        [DllImport("__Internal")]
        private static extern string GameHandOverFolder();

        [DllImport("__Internal")]
        private static extern void GameHandOverOpen([MarshalAs(UnmanagedType.LPUTF8Str)] string file);

        [DllImport("__Internal")]
        private static extern int GameHandOverState();

        [DllImport("__Internal")]
        private static extern void GameHandOverClose();
    }
}
#endif
