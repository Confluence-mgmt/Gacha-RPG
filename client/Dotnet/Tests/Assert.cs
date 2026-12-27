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
    /// What it does not see: client/README.md.
    /// </summary>
    internal abstract class Assert : NUnit.Framework.Assert
    {
        public static new void AreEqual(object? expected, object? actual) => AreEqual(expected, actual, null, null);

        public static new void AreEqual(object? expected, object? actual, string? message, params object?[]? args) => Tuples.Ask(actual, new EqualConstraint(expected), message, args);

        public static new void AreNotEqual(object? expected, object? actual) => AreNotEqual(expected, actual, null, null);

        public static new void AreNotEqual(object? expected, object? actual, string? message, params object?[]? args) =>
            Tuples.Ask(actual, new NotConstraint(new EqualConstraint(expected)), message, args);

        public static new void Contains(object? expected, ICollection? actual) => Contains(expected, actual, null, null);

        public static new void Contains(object? expected, ICollection? actual, string? message, params object?[]? args) => Tuples.Ask(actual, new SomeItemsConstraint(new EqualConstraint(expected)), message, args);

        public static new void That<T>(T actual, IResolveConstraint expression) => That(actual, expression, null, null);

        public static new void That<T>(T actual, IResolveConstraint expression, string? message, params object?[]? args) => Tuples.Ask(actual, expression.Resolve(), message, args);
    }

    /// <summary>The same for lists: Assert.</summary>
    internal abstract class CollectionAssert : NUnit.Framework.CollectionAssert
    {
        public static new void AreEqual(IEnumerable expected, IEnumerable actual) => AreEqual(expected, actual, null, null);

        public static new void AreEqual(IEnumerable expected, IEnumerable actual, string? message, params object?[]? args) =>
            Tuples.Ask(actual, new EqualConstraint(expected).AsCollection, message, args);

        public static new void AreNotEqual(IEnumerable expected, IEnumerable actual) => AreNotEqual(expected, actual, null, null);

        public static new void AreNotEqual(IEnumerable expected, IEnumerable actual, string? message, params object?[]? args) =>
            Tuples.Ask(actual, new NotConstraint(new EqualConstraint(expected).AsCollection), message, args);

        public static new void AreEquivalent(IEnumerable expected, IEnumerable actual) => AreEquivalent(expected, actual, null, null);

        public static new void AreEquivalent(IEnumerable expected, IEnumerable actual, string? message, params object?[]? args) =>
            Tuples.Ask(actual, new CollectionEquivalentConstraint(expected), message, args);

        public static new void AreNotEquivalent(IEnumerable expected, IEnumerable actual) => AreNotEquivalent(expected, actual, null, null);

        public static new void AreNotEquivalent(IEnumerable expected, IEnumerable actual, string? message, params object?[]? args) =>
            Tuples.Ask(actual, new NotConstraint(new CollectionEquivalentConstraint(expected)), message, args);

        public static new void Contains(IEnumerable collection, object? actual) => Contains(collection, actual, null, null);

        public static new void Contains(IEnumerable collection, object? actual, string? message, params object?[]? args) =>
            Tuples.Ask(collection, new SomeItemsConstraint(new EqualConstraint(actual)), message, args);

        public static new void DoesNotContain(IEnumerable collection, object? actual) => DoesNotContain(collection, actual, null, null);

        public static new void DoesNotContain(IEnumerable collection, object? actual, string? message, params object?[]? args) =>
            Tuples.Ask(collection, new NotConstraint(new SomeItemsConstraint(new EqualConstraint(actual))), message, args);

        public static new void IsSubsetOf(IEnumerable subset, IEnumerable superset) => IsSubsetOf(subset, superset, null, null);

        public static new void IsSubsetOf(IEnumerable subset, IEnumerable superset, string? message, params object?[]? args) =>
            Tuples.Ask(subset, new CollectionSubsetConstraint(superset), message, args);

        public static new void IsSupersetOf(IEnumerable superset, IEnumerable subset) => IsSupersetOf(superset, subset, null, null);

        public static new void IsSupersetOf(IEnumerable superset, IEnumerable subset, string? message, params object?[]? args) =>
            Tuples.Ask(superset, new CollectionSupersetConstraint(subset), message, args);
    }

    /// <summary>
    /// Compares two tuples as Unity's NUnit does, in every place where a constraint compares anything. So a test is green here only when it is green
    /// there. One that is green there only because of such tuples, "these two differ", says nothing: it is a fault as well.
    /// </summary>
    internal sealed class Tuples : IEqualityComparer<ITuple>
    {
        private string? _found;
        private bool _asTheNewerOne;

        public static void Ask<T>(T actual, IConstraint constraint, string? message, object?[]? args)
        {
            var tuples = new Tuples();
            tuples.Join(constraint);
            // Asked once: there are lists that can be read only once. Another time only after such tuples were met.
            var answer = constraint.ApplyTo(actual);
            if (tuples._found is { } found)
            {
                tuples._asTheNewerOne = true;
                if (constraint.ApplyTo(actual).IsSuccess != answer.IsSuccess) NUnit.Framework.Assert.Fail("Unity's NUnit never finds these the same: " + found);
            }
            NUnit.Framework.Assert.That(actual, new Answered(constraint, answer), message, args);
        }

        public bool Equals(ITuple? a, ITuple? b)
        {
            if (Equals(a, (object?)b)) return true;
            var none = Tolerance.Default;
            if (a == null || b == null || !new NUnitEqualityComparer().AreEqual(a, b, ref none)) return false;
            _found ??= a.GetType() == b.GetType()
                ? $"{a} and {b}. In a tuple a list is only the same as itself, and a number only as one of its own kind"
                : $"{Name(a.GetType())} {a} and {Name(b.GetType())} {b}. Give both tuples the same types";
            return _asTheNewerOne;
        }

        public int GetHashCode(ITuple value) => 0;

        /// <summary>Behind a comparer that the test brings along itself: that one is asked first.</summary>
        private void Join(IConstraint constraint)
        {
            if (constraint is EqualConstraint equal) equal.Using(this);
            else if (constraint is CollectionItemsEqualConstraint items) items.Using(this);
            foreach (var inner in constraint.Arguments.OfType<IConstraint>()) Join(inner);
        }

        /// <summary>As it stands in the code: (Int32, PlayerAgeBand?).</summary>
        private static string Name(Type type)
        {
            if (Nullable.GetUnderlyingType(type) is { } inner) return Name(inner) + "?";
            if (!type.IsGenericType) return type.Name;
            var parts = string.Join(", ", type.GetGenericArguments().Select(Name));
            return type.Name.StartsWith("ValueTuple", StringComparison.Ordinal) ? $"({parts})" : $"{type.Name.Split('`')[0]}<{parts}>";
        }

        /// <summary>Hands NUnit what is known already, so that it says it in its own words and asks nothing again.</summary>
        private sealed class Answered : IConstraint
        {
            private readonly IConstraint _asked;
            private readonly ConstraintResult _answer;

            public Answered(IConstraint asked, ConstraintResult answer) => (_asked, _answer) = (asked, answer);

            public string DisplayName => _asked.DisplayName;
            public string Description => _asked.Description;
            public object[] Arguments => _asked.Arguments;
            public ConstraintBuilder? Builder { get => _asked.Builder; set => _asked.Builder = value; }
            public ConstraintResult ApplyTo<T>(T actual) => _answer;
            public ConstraintResult ApplyTo<T>(ActualValueDelegate<T> del) => _answer;
            public ConstraintResult ApplyTo<T>(ref T actual) => _answer;
            public IConstraint Resolve() => this;
        }
    }
}
