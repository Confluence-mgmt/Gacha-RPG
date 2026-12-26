using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Units
{
    /// <summary>The keyboard of the phone. In the editor there is none, so there the one of the desk writes.</summary>
    internal static class Keys
    {
        private const int Most = 40;

        public static ITyping? Open(string text)
        {
            if (TouchScreenKeyboard.isSupported) return new Phone(TouchScreenKeyboard.Open(text, TouchScreenKeyboardType.Default, false, false, false, false, "", Most));
            return Keyboard.current is { } keyboard ? new Desk(keyboard, text) : null;
        }

        private sealed class Phone : ITyping
        {
            private readonly TouchScreenKeyboard _keyboard;

            public Phone(TouchScreenKeyboard keyboard) => _keyboard = keyboard;

            public string Text => _keyboard.text;
            public bool Open => _keyboard.status == TouchScreenKeyboard.Status.Visible;
            public void Close() => _keyboard.active = false;
        }

        private sealed class Desk : ITyping
        {
            private readonly Keyboard _keyboard;

            public Desk(Keyboard keyboard, string text)
            {
                (_keyboard, Text) = (keyboard, text);
                keyboard.onTextInput += Typed;
            }

            public string Text { get; private set; }
            public bool Open { get; private set; } = true;

            public void Close()
            {
                if (!Open) return;
                Open = false;
                _keyboard.onTextInput -= Typed;
            }

            private void Typed(char key)
            {
                if (key == '\n' || key == '\r') Close();
                else if (key == '\b') Text = Text.Length == 0 ? "" : Text.Substring(0, Text.Length - 1);
                else if (!char.IsControl(key) && Text.Length < Most) Text += key;
            }
        }
    }
}
