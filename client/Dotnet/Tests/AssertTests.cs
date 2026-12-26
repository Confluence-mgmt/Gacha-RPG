using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>What Unity's older NUnit calls different is different here too: Assert.cs.</summary>
    public sealed class AssertTests
    {
        [Test]
        public void TuplesOfOtherNumbersAreFoundBeforeTheMerge()
        {
            foreach (var (one, other) in new (object, object)[]
            {
                ((1, 2), (1, 2L)), ((1f, "a"), (1, "a")), ((1, (2, 3)), (1, (2, 3.0))), (new[] { (1, 2) }, new[] { (1L, 2) }),
            })
            {
                foreach (var check in new Action[] { () => Assert.AreEqual(one, other), () => Assert.AreEqual(one, other, "words {0}", 1), () => Assert.AreNotEqual(one, other) })
                {
                    using (new NUnit.Framework.Internal.TestExecutionContext.IsolatedContext())
                        StringAssert.Contains("Unity's NUnit never finds these the same", Assert.Throws<AssertionException>(() => check())!.Message);
                }
            }
            Assert.AreEqual((1, "a", 2f), (1, "a", 2f));
            Assert.AreEqual(1, 1L, "outside a tuple both compare the numbers");
            Assert.AreEqual(1.0, 1.05, 0.1);
            Assert.AreNotEqual((1, 2), (1, 3));
        }

        /// <summary>Assert.cs sees the tests that run here and only AreEqual. So tuples go through that one, and no test names NUnit's own.</summary>
        [Test]
        public void NoTestGoesAroundIt()
        {
            var files = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories);
            Assert.IsNotEmpty(files);
            Assert.IsEmpty(files.Where(f => Regex.IsMatch(File.ReadAllText(f), @"\bEqualTo\(\s*\(|NUnit\.Framework\.Assert\b")).Select(Path.GetFileName));
        }
    }
}
