using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.MenuPages
{
    /// <summary>The keyboard of the phone, with its own line to write in above the keys. On a computer the real keyboard writes, Enter ends it.</summary>
    internal sealed class PhoneKeyboard : ITyping
    {
        private readonly TouchScreenKeyboard _keys;
        private readonly string _before;

        private PhoneKeyboard(TouchScreenKeyboard keys, string before) => (_keys, _before) = (keys, before);

        public static ITyping? Open(string text, string asks, int most, TypingKind kind)
        {
            if (!TouchScreenKeyboard.isSupported) return Keyboard.current == null ? null : new DeskKeyboard(text, most);
            var type = kind == TypingKind.Number ? TouchScreenKeyboardType.NumberPad : kind == TypingKind.Code ? TouchScreenKeyboardType.ASCIICapable : TouchScreenKeyboardType.Default;
            return new PhoneKeyboard(TouchScreenKeyboard.Open(text, type, false, false, false, false, asks, most), text);
        }

        /// <summary>Whoever goes back out of the keyboard wants what was there before.</summary>
        public string Text => _keys.status == TouchScreenKeyboard.Status.Canceled ? _before : _keys.text;

        bool ITyping.Open => _keys.status == TouchScreenKeyboard.Status.Visible;

        public void Close() => _keys.active = false;

        private sealed class DeskKeyboard : ITyping
        {
            private readonly int _most;

            public DeskKeyboard(string text, int most)
            {
                (Text, _most) = (text, most);
                Keyboard.current.onTextInput += Typed;
            }

            public string Text { get; private set; }
            public bool Open { get; private set; } = true;

            public void Close()
            {
                if (!Open) return;
                Open = false;
                if (Keyboard.current != null) Keyboard.current.onTextInput -= Typed;
            }

            private void Typed(char sign)
            {
                if (sign == '\n' || sign == '\r') Close();
                else if (sign == '\b') Text = Text.Length > 0 ? Text.Substring(0, Text.Length - 1) : "";
                else if (!char.IsControl(sign) && Text.Length < _most) Text += sign;
            }
        }
    }
}
