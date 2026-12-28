using System;

namespace Game.MenuPages
{
    public enum TypingKind { Words, Code, Number }

    /// <summary>What a player types, letter by letter. The keyboard is the phone's, so it comes from outside.</summary>
    public interface ITyping
    {
        string Text { get; }

        /// <summary>False: the keyboard is gone, and Text is what stays.</summary>
        bool Open { get; }

        void Close();
    }

    public static class Typing
    {
        /// <summary>Opens the keyboard with what is there already: text, what is asked for, how many signs at most. Set in PhoneKeyboard, by a test in the test.</summary>
        public static Func<string, string, int, TypingKind, ITyping?> Start { get; set; } = (_, _, _, _) => null;
    }

    /// <summary>One place to write in. The page asks it with every picture whether there is something new.</summary>
    public sealed class Field
    {
        private readonly int _most;
        private readonly TypingKind _kind;
        private ITyping? _typing;

        public Field(int most, TypingKind kind) => (_most, _kind) = (most, kind);

        public string Text { get; private set; } = "";
        public bool IsOpen => _typing != null;

        public void Set(string text) => Text = text;

        public void Begin(string asks)
        {
            if (_typing == null) _typing = Typing.Start(Text, asks, _most, _kind);
        }

        /// <summary>True: it says something else now, or the keyboard has gone.</summary>
        public bool Tick()
        {
            if (_typing == null) return false;
            var text = _typing.Text;
            if (text.Length > _most) text = text.Substring(0, _most > 0 && char.IsHighSurrogate(text[_most - 1]) ? _most - 1 : _most); // never half a sign
            var open = _typing.Open;
            if (open && text == Text) return false;
            Text = text;
            if (!open) _typing = null;
            return true;
        }

        public void End()
        {
            _typing?.Close();
            _typing = null;
        }
    }
}
