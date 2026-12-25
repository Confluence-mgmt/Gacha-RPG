using MasterMemory;

[assembly: MasterMemoryGeneratorOptions(Namespace = "Game.Config")]

namespace System.Runtime.CompilerServices
{
    // Lets C# 9 "init" compile on netstandard2.1 and in Unity.
    internal sealed class IsExternalInit { }
}
