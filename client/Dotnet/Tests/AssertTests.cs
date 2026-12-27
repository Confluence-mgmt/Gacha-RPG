using System;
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
            ("the older against the newer", (1, 2), Tuple.Create(1, 2)),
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
                object[] some = { "a", one }, others = { other, 3 };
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
