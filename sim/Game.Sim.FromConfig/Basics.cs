using System;
using System.Collections.Generic;

namespace System.Runtime.CompilerServices
{
    /// <summary>Lets C# 9 compile "init" on netstandard2.1, where this type is missing. Unity's manual asks for the same.</summary>
    internal static class IsExternalInit { }
}

namespace Game.Sim.FromConfig
{
    /// <summary>The config asks for something the sim cannot do. Better no battle than one that quietly does something else.</summary>
    public sealed class ConfigToSimException : Exception
    {
        public ConfigToSimException(string where, string reason) : base(where + ": " + reason)
        {
            Where = where;
            Reason = reason;
        }

        /// <summary>For example "effect eq_ward": the kind of row and its id. Or a path in the rules, such as "status.effects".</summary>
        public string Where { get; }
        public string Reason { get; }
    }

    internal static class Units
    {
        /// <summary>Points of gauge and field units to thousandths.</summary>
        public const int Milli = SimInfo.Milli;
        private const int MsPerSecond = 1_000;

        public static int ToTicks(int ms) => (int)((long)ms * SimInfo.TicksPerSecond / MsPerSecond);

        /// <summary>What is given for a second, for one tick. Never 0 for something that moves at all.</summary>
        public static int PerTick(int perSecond) => perSecond <= 0 ? 0 : Math.Max(1, perSecond / SimInfo.TicksPerSecond);

        public static TOut[] Map<TIn, TOut>(IReadOnlyList<TIn> from, Func<TIn, TOut> map)
        {
            var result = new TOut[from.Count];
            for (int i = 0; i < result.Length; i++) result[i] = map(from[i]);
            return result;
        }
    }
}
