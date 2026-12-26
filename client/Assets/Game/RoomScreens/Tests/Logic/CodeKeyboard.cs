using System;
using Game.MenuPages;

namespace Game.RoomScreens.Tests
{
    /// <summary>The keyboard of the phone, on which a test types a code. Its own, because the one of MenuPages.Tests brings the tests of the shop along.</summary>
    internal sealed class CodeKeyboard : ITyping, IDisposable
    {
        private readonly Func<string, string, int, TypingKind, ITyping?> _before = Typing.Start;

        public CodeKeyboard() => Typing.Start = (text, _, _, kind) =>
        {
            (Text, Kind, Open) = (text, kind, true);
            return this;
        };

        public string Text { get; private set; } = "";
        public TypingKind Kind { get; private set; }
        public bool Open { get; private set; }

        public void Close() => Open = false;

        public void Type(string text)
        {
            if (!Open) throw new InvalidOperationException("no keyboard is open");
            (Text, Open) = (text, false);
        }

        public void Dispose() => Typing.Start = _before;
    }
}
