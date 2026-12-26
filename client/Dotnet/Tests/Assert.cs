using System;
using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Game
{
    /// <summary>
    /// Stands before NUnit's own Assert in every test that runs here, because this name is found first. Unity's NUnit is 3.5: (1, 2) and
    /// (1L, 2) are never the same there. The newer one here compares the numbers, so such a test was green here and red after the merge.
    /// </summary>
    internal abstract class Assert : NUnit.Framework.Assert
    {
        public static new void AreEqual(object? expected, object? actual) => AreEqual(expected, actual, null, null);

        public static new void AreEqual(object? expected, object? actual, string? message, params object?[]? args)
        {
            SameKinds(expected, actual);
            NUnit.Framework.Assert.AreEqual(expected, actual, message, args);
        }

        public static new void AreNotEqual(object? expected, object? actual) => AreNotEqual(expected, actual, null, null);

        public static new void AreNotEqual(object? expected, object? actual, string? message, params object?[]? args)
        {
            SameKinds(expected, actual);
            NUnit.Framework.Assert.AreNotEqual(expected, actual, message, args);
        }

        private static void SameKinds(object? expected, object? actual)
        {
            if (Different(expected, actual, false) is { } found) Fail($"Unity's NUnit never finds these the same: {found}. Give both tuples the same kind of number");
        }

        private static string? Different(object? a, object? b, bool inTuple)
        {
            if (a is ITuple left && b is ITuple right && left.Length == right.Length)
                return Enumerable.Range(0, left.Length).Select(i => Different(left[i], right[i], true)).FirstOrDefault(d => d != null);
            // In a tuple a list is never the same as another list, in neither of the two.
            if (!inTuple && a is ICollection some && b is ICollection others)
                return some.Cast<object?>().Zip(others.Cast<object?>(), (x, y) => Different(x, y, false)).FirstOrDefault(d => d != null);
            return inTuple && IsNumber(a) && IsNumber(b) && a!.GetType() != b!.GetType() ? $"{a.GetType().Name} {a} and {b.GetType().Name} {b}" : null;
        }

        private static bool IsNumber(object? value) => value != null && !value.GetType().IsEnum && Type.GetTypeCode(value.GetType()) is >= TypeCode.SByte and <= TypeCode.Decimal;
    }
}
