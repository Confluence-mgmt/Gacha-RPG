using System;
using System.Collections.Generic;

namespace Game.Strings
{
    /// <summary>Not written yet: the tests come first.</summary>
    public sealed class StringTable
    {
        public static StringTable Load(string namesJson, string textJson, Action<string>? onProblem = null) => new StringTable();
        public IEnumerable<string> TextIds => Array.Empty<string>();
        public string Name(string id) => "";
        public string Text(string id, params (string Key, object? Value)[] values) => "";
    }
}
