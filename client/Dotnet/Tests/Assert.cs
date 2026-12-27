using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Game
{
    /// <summary>
    /// Stands before NUnit's own Assert in every test that runs here, because this name is found first. Unity's NUnit is 3.5 and leaves two tuples
    /// to their own Equals: (Step, Age) and (Step, Age?) are never the same there, nor (1, 2) and (1L, 2), nor two lists inside tuples. The newer
    /// one here compares what is in them, so such a test was green here and red after the merge. Both were asked the same 110 questions on
    /// 26 December 2026 (com.unity.ext.nunit 2.0.5 and NUnit 3.14): tuples were the only values that they see differently.
    /// </summary>
    internal abstract class Assert : NUnit.Framework.Assert
    {
        public static new void AreEqual(object? expected, object? actual) => AreEqual(expected, actual, null, null);

        public static new void AreEqual(object? expected, object? actual, string? message, params object?[]? args)
        {
            Tuples.Check(expected, actual);
            NUnit.Framework.Assert.AreEqual(expected, actual, message, args);
        }

        public static new void AreNotEqual(object? expected, object? actual) => AreNotEqual(expected, actual, null, null);

        public static new void AreNotEqual(object? expected, object? actual, string? message, params object?[]? args)
        {
            Tuples.Check(expected, actual);
            NUnit.Framework.Assert.AreNotEqual(expected, actual, message, args);
        }

        public static new void Contains(object? expected, ICollection? actual) => Contains(expected, actual, null, null);

        public static new void Contains(object? expected, ICollection? actual, string? message, params object?[]? args)
        {
            Tuples.CheckEach(new[] { expected }, actual);
            NUnit.Framework.Assert.Contains(expected, actual, message, args);
        }

        public static new void That<T>(T actual, IResolveConstraint expression) => That(actual, expression, null, null);

        public static new void That<T>(T actual, IResolveConstraint expression, string? message, params object?[]? args)
        {
            var constraint = expression.Resolve();
            Tuples.Check(constraint, actual);
            // As an object, what is asked for in "() => value" would be the function itself.
            NUnit.Framework.Assert.That(actual, (IResolveConstraint)constraint, message, args);
        }
    }

    /// <summary>The same for lists: Assert.</summary>
    internal abstract class CollectionAssert : NUnit.Framework.CollectionAssert
    {
        public static new void AreEqual(IEnumerable expected, IEnumerable actual) => AreEqual(expected, actual, null, null);

        public static new void AreEqual(IEnumerable expected, IEnumerable actual, string? message, params object?[]? args)
        {
            Tuples.Check(expected, actual);
            NUnit.Framework.CollectionAssert.AreEqual(expected, actual, message, args);
        }

        public static new void AreNotEqual(IEnumerable expected, IEnumerable actual) => AreNotEqual(expected, actual, null, null);

        public static new void AreNotEqual(IEnumerable expected, IEnumerable actual, string? message, params object?[]? args)
        {
            Tuples.Check(expected, actual);
            NUnit.Framework.CollectionAssert.AreNotEqual(expected, actual, message, args);
        }

        public static new void AreEquivalent(IEnumerable expected, IEnumerable actual) => AreEquivalent(expected, actual, null, null);

        public static new void AreEquivalent(IEnumerable expected, IEnumerable actual, string? message, params object?[]? args)
        {
            Tuples.CheckEach(expected, actual);
            NUnit.Framework.CollectionAssert.AreEquivalent(expected, actual, message, args);
        }

        public static new void AreNotEquivalent(IEnumerable expected, IEnumerable actual) => AreNotEquivalent(expected, actual, null, null);

        public static new void AreNotEquivalent(IEnumerable expected, IEnumerable actual, string? message, params object?[]? args)
        {
            Tuples.CheckEach(expected, actual);
            NUnit.Framework.CollectionAssert.AreNotEquivalent(expected, actual, message, args);
        }

        public static new void Contains(IEnumerable collection, object? actual) => Contains(collection, actual, null, null);

        public static new void Contains(IEnumerable collection, object? actual, string? message, params object?[]? args)
        {
            Tuples.CheckEach(collection, new[] { actual });
            NUnit.Framework.CollectionAssert.Contains(collection, actual, message, args);
        }

        public static new void DoesNotContain(IEnumerable collection, object? actual) => DoesNotContain(collection, actual, null, null);

        public static new void DoesNotContain(IEnumerable collection, object? actual, string? message, params object?[]? args)
        {
            Tuples.CheckEach(collection, new[] { actual });
            NUnit.Framework.CollectionAssert.DoesNotContain(collection, actual, message, args);
        }

        public static new void IsSubsetOf(IEnumerable subset, IEnumerable superset) => IsSubsetOf(subset, superset, null, null);

        public static new void IsSubsetOf(IEnumerable subset, IEnumerable superset, string? message, params object?[]? args)
        {
            Tuples.CheckEach(subset, superset);
            NUnit.Framework.CollectionAssert.IsSubsetOf(subset, superset, message, args);
        }

        public static new void IsSupersetOf(IEnumerable superset, IEnumerable subset) => IsSupersetOf(superset, subset, null, null);

        public static new void IsSupersetOf(IEnumerable superset, IEnumerable subset, string? message, params object?[]? args)
        {
            Tuples.CheckEach(superset, subset);
            NUnit.Framework.CollectionAssert.IsSupersetOf(superset, subset, message, args);
        }
    }

    /// <summary>What Unity's NUnit never finds the same, though it looks the same: a fault also where a test asks that two things differ.</summary>
    internal static class Tuples
    {
        private const string Never = "Unity's NUnit never finds these the same: ";

        /// <summary>One against one, and lists in their order.</summary>
        public static void Check(object? expected, object? actual) => Fail(Different(expected, actual));

        /// <summary>Lists in any order: each against each.</summary>
        public static void CheckEach(IEnumerable? some, IEnumerable? others)
        {
            if (some == null || others == null) return;
            // Mostly there is no tuple in them, and then there is nothing to compare.
            var (left, right) = (some.Cast<object?>().Where(MayHoldTuples).ToArray(), others.Cast<object?>().Where(MayHoldTuples).ToArray());
            Fail(left.SelectMany(a => right.Select(b => Different(a, b))).FirstOrDefault(d => d != null));
        }

        public static void Check(IConstraint constraint, object? actual)
        {
            foreach (var argument in constraint.Arguments)
            {
                if (argument is IConstraint inner)
                {
                    Check(inner, actual);
                    continue;
                }
                // "Has.Member(one)" asks each in the list, "Is.EquivalentTo(several)" each against each.
                Check(argument, actual);
                if (!(actual is IEnumerable list) || actual is string) continue;
                CheckEach(new[] { argument }, list);
                if (argument is IEnumerable several && !(argument is string)) CheckEach(several, list);
            }
        }

        private static void Fail(string? found)
        {
            if (found != null) NUnit.Framework.Assert.Fail(Never + found);
        }

        private static bool MayHoldTuples(object? value) => value is ITuple || value is IEnumerable && !(value is string) || Pair(value) != null;

        private static string? Different(object? a, object? b)
        {
            if (a == null || b == null || ReferenceEquals(a, b)) return null;
            if (a is ITuple left && b is ITuple right)
            {
                if (a.GetType() != b.GetType()) return $"{Name(a.GetType())} {a} and {Name(b.GetType())} {b}. Give both tuples the same types";
                if (a.Equals(b)) return null;
                var none = Tolerance.Default;
                return new NUnitEqualityComparer().AreEqual(a, b, ref none) ? $"{a} and {b}. In a tuple a list is only the same as itself, and a number only as one of its own kind" : null;
            }
            if (a is IDictionary some && b is IDictionary others)
                return some.Keys.Cast<object>().Where(others.Contains).Select(key => Different(some[key], others[key])).FirstOrDefault(d => d != null);
            if (Pair(a) is { } one && Pair(b) is { } other) return Different(one.Key, other.Key) ?? Different(one.Value, other.Value);
            if (a is string || b is string) return null;
            return a is IEnumerable list && b is IEnumerable second ? list.Cast<object?>().Zip(second.Cast<object?>(), Different).FirstOrDefault(d => d != null) : null;
        }

        private static (object? Key, object? Value)? Pair(object? value)
        {
            if (value?.GetType() is not { IsGenericType: true } type || type.GetGenericTypeDefinition() != typeof(KeyValuePair<,>)) return null;
            return (type.GetProperty("Key")!.GetValue(value), type.GetProperty("Value")!.GetValue(value));
        }

        /// <summary>As it stands in the code: (Int32, PlayerAgeBand?).</summary>
        private static string Name(Type type)
        {
            if (Nullable.GetUnderlyingType(type) is { } inner) return Name(inner) + "?";
            if (!type.IsGenericType) return type.Name;
            var parts = string.Join(", ", type.GetGenericArguments().Select(Name));
            return type.Name.StartsWith("ValueTuple", StringComparison.Ordinal) ? $"({parts})" : $"{type.Name.Split('`')[0]}<{parts}>";
        }
    }
}
