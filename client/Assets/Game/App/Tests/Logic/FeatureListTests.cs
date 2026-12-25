using System;
using System.Linq;
using NUnit.Framework;

namespace Game.App.Tests
{
    public sealed class FeatureListTests
    {
        [Test]
        public void TheOrderNeverDependsOnWhoCameFirst()
        {
            var parts = new Part[] { new Part("Zeta", 0), new Part("Alpha", 5), new Part("Beta", 0), new Part("alpha", 5) };
            var one = new FeatureList<Part>();
            foreach (var part in parts) one.Add(part);
            var two = new FeatureList<Part>();
            foreach (var part in parts.Reverse()) two.Add(part);

            Assert.AreEqual(new[] { "Beta", "Zeta", "Alpha", "alpha" }, one.All.Select(f => f.Id).ToArray());
            Assert.AreEqual(one.All, two.All);
        }

        [Test]
        public void TheSameFeatureTwiceCountsOnce()
        {
            var list = new FeatureList<Part>();
            var second = new Part("Comfort", 1);
            list.Add(new Part("Comfort", 1));
            list.Add(second);
            Assert.AreEqual(1, list.All.Count);
            Assert.AreSame(second, list.All[0]);
        }

        [Test]
        public void TwoFeaturesWithOneNameAreRefused()
        {
            var list = new FeatureList<Part>();
            list.Add(new Part("Comfort", 0));
            Assert.Throws<ArgumentException>(() => list.Add(new OtherPart("Comfort", 0)));
            Assert.Throws<ArgumentException>(() => list.Add(new Part(" ", 0)));
            Assert.AreEqual(1, list.All.Count);
        }

        private class Part : IFeatureInfo
        {
            public Part(string id, int order)
            {
                Id = id;
                Order = order;
            }

            public string Id { get; }
            public int Order { get; }
        }

        private sealed class OtherPart : Part
        {
            public OtherPart(string id, int order) : base(id, order) { }
        }
    }
}
