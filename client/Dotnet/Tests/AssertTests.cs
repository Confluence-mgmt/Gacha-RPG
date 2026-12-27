using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>What Unity's older NUnit calls different is different here too: Assert.cs.</summary>
    public sealed class AssertTests
    {
        private const string Never = "Unity's NUnit never finds these the same";

        /// <summary>Unity's NUnit 3.5 calls each of these two different, seen with com.unity.ext.nunit 2.0.5 itself.</summary>
        private static readonly (string Name, object One, object Other)[] Pairs =
        {
            ("another number", (1, 2), (1, 2L)),
            ("one may be missing", (Age.Child, Age.Child), (Age.Child, (Age?)Age.Child)),
            ("deep inside", (1, (2, 3)), (1, (2, 3.0))),
            ("behind an object", (1, (object)(2, 3)), (1, (object)(2, 3.0))),
            ("a number behind an object", (1, (object)2), (1, (object)2L)),
            ("only the type of an object", ((object)"a", 1), ("a", 1)),
            ("the older tuple", Tuple.Create(1), Tuple.Create(1L)),
            ("a list inside", (1, new[] { 1 }), (1, new[] { 1 })),
            ("in a list", new[] { (1, 2) }, new List<(long, int)> { (1, 2) }),
            ("in a list made on the way", Enumerable.Range(1, 1).Select(i => (i, 2)), new[] { (1, 2L) }),
            ("in a dictionary", new Dictionary<string, (int, int)> { ["b"] = (3, 4), ["a"] = (1, 2) }, new Dictionary<string, (int, long)> { ["a"] = (1, 2), ["b"] = (3, 4) }),
            ("in a pair of a dictionary", new KeyValuePair<string, (int, int)>("a", (1, 2)), new KeyValuePair<string, (int, long)>("a", (1, 2))),
        };

        private enum Age { Child }

        private static void IsCaught(string name, params Action[] checks)
        {
            for (var i = 0; i < checks.Length; i++)
            {
                using (new NUnit.Framework.Internal.TestExecutionContext.IsolatedContext())
                    StringAssert.Contains(Never, Assert.Throws<AssertionException>(() => checks[i](), $"{name}, check {i}")!.Message);
            }
        }

        [Test]
        public void TuplesOfOtherKindsAreFoundBeforeTheMerge()
        {
            foreach (var (name, one, other) in Pairs)
            {
                IsCaught(name, () => Assert.AreEqual(one, other), () => Assert.AreEqual(one, other, "words {0}", 1), () => Assert.AreNotEqual(one, other),
                    () => Assert.That(other, Is.EqualTo(one)), () => Assert.That(other, Is.Not.EqualTo(one).And.Not.Null));
                object[] some = { "a", one }, others = { other, "a" };
                IsCaught(name + " in lists", () => CollectionAssert.AreEqual(new[] { one }, new[] { other }), () => CollectionAssert.AreNotEqual(new[] { one }, new[] { other }),
                    () => CollectionAssert.AreEquivalent(some, others), () => CollectionAssert.AreNotEquivalent(some, others),
                    () => CollectionAssert.Contains(some, other), () => CollectionAssert.DoesNotContain(some, other), () => Assert.Contains(other, some),
                    () => CollectionAssert.IsSubsetOf(some, others), () => CollectionAssert.IsSupersetOf(some, others),
                    () => Assert.That(some, Has.Member(other)), () => Assert.That(some, Is.EquivalentTo(others)));
            }
        }

        /// <summary>And nothing else is: Unity's NUnit calls these the same as well.</summary>
        [Test]
        public void WhatBothCallTheSameStaysGreen()
        {
            Assert.AreEqual((1, "a", 2f, (int?)null), (1, "a", 2f, (int?)null));
            Assert.AreEqual(1, 1L, "outside a tuple both compare the numbers");
            Assert.AreEqual(1.0, 1.05, 0.1);
            Assert.AreNotEqual((1, 2), (1, 3));
            Assert.AreNotEqual((1, 2), null);
            Assert.AreNotEqual((1, new[] { 1 }), (1, new[] { 2 }));
            Assert.AreEqual(new Dictionary<string, int[]> { ["a"] = new[] { 1 } }, new Dictionary<string, int[]> { ["a"] = new[] { 1 } });
            Assert.That(() => 3, Is.EqualTo(3));
            Assert.That("abc", Does.Contain("b"));
            Assert.That(new[] { (1, 2), (3, 4) }, Has.Member((3, 4)).And.Not.Member((5, 6)));
            CollectionAssert.AreEqual(new[] { 1 }, new List<long> { 1 });
            CollectionAssert.AreEquivalent(new[] { (1, "a"), (2, "b") }, new List<(int, string)> { (2, "b"), (1, "a") });
        }

        /// <summary>Unity's NUnit says the same as the newer one, although two tuples of other kinds lie in them: nothing is refused.</summary>
        [Test]
        public void RightTestsAreNotRefused()
        {
            object[] mixed = { (1L, 2), (1, 2), "a" };
            CollectionAssert.Contains(mixed, (1, 2));
            Assert.Contains((1, 2), mixed);
            CollectionAssert.AreEquivalent(mixed, new object[] { "a", (1L, 2), (1, 2) });
            CollectionAssert.IsSubsetOf(new object[] { (1, 2) }, mixed);
            CollectionAssert.IsSupersetOf(mixed, new object[] { (1L, 2) });
            CollectionAssert.DoesNotContain(mixed, (1, 3L));
            Assert.That(mixed, Has.Member((1, 2)));

            Assert.AreNotEqual((1, 2), (1, 2, 3));
            Assert.AreNotEqual((1, 2), (1L, 3));
            Assert.AreNotEqual((1, 2), ("a", "b"));
            Assert.AreNotEqual((1, 2), Tuple.Create(1, 2), "both call these two different");

            Assert.AreEqual(new[] { (1, 2), (3, 4) }, Once((1, 2), (3, 4)));
            CollectionAssert.AreEqual(Once((1, 2), (3, 4)), Once((1, 2), (3, 4)));
            CollectionAssert.AreEquivalent(new[] { (3, 4), (1, 2) }, Once((1, 2), (3, 4)));
            CollectionAssert.Contains(Once((1, 2), (3, 4)), (3, 4));
            CollectionAssert.IsSubsetOf(Once((1, 2)), Once((1, 2), (3, 4)));
            Assert.That(Once((1, 2)), Is.EqualTo(Once((1, 2))));

            Assert.That((1, 2), Is.EqualTo((object)(1L, 2)).Using((IEqualityComparer)new Same()));
            Assert.That(new[] { (1, 2) }, Is.EquivalentTo(new[] { (1L, 2) }).Using((IEqualityComparer)new Same()));
        }

        /// <summary>A list that can be read only once: another time it is a fault.</summary>
        private static IEnumerable<T> Once<T>(params T[] values)
        {
            var left = new Queue<T>(values);
            IEnumerable<T> All()
            {
                if (left.Count == 0) throw new InvalidOperationException("read twice");
                while (left.Count > 0) yield return left.Dequeue();
            }
            return All();
        }

        private sealed class Same : IEqualityComparer
        {
            bool IEqualityComparer.Equals(object? a, object? b) => a!.ToString() == b!.ToString();
            int IEqualityComparer.GetHashCode(object value) => 0;
        }

        /// <summary>Assert.cs sees only the tests that run here, and no test names NUnit's own.</summary>
        [Test]
        public void NoTestGoesAroundIt()
        {
            var files = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories);
            Assert.IsNotEmpty(files);
            Assert.IsEmpty(files.Where(f => Regex.IsMatch(File.ReadAllText(f), @"\bEqualTo\(\s*\(|NUnit\.Framework\.(Collection)?Assert\b")).Select(Path.GetFileName));
        }
    }
}
