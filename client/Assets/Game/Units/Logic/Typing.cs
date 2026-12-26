using System;

namespace Game.Units
{
    /// <summary>What a player types, letter by letter: the search of a list. The keyboard of the phone is Unity's, so it comes from outside.</summary>
    public interface ITyping
    {
        string Text { get; }

        /// <summary>False: the keyboard is gone, and Text is what stays.</summary>
        bool Open { get; }

        void Close();
    }

    public static class Typing
    {
        /// <summary>Opens the keyboard with the words that are there already. Set in TouchKeyboard, by a test in the test.</summary>
        public static Func<string, ITyping?> Start { get; set; } = _ => null;
    }
}
