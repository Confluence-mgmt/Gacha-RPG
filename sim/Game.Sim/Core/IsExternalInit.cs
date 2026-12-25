namespace System.Runtime.CompilerServices
{
    /// <summary>Lets C# 9 compile "init" on netstandard2.1, where this type is missing. Unity's manual asks for the same.</summary>
    internal static class IsExternalInit { }
}
