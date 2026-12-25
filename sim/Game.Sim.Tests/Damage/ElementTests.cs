using System;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class ElementTests
    {
        // Attack in the rows, target in the columns, in the order of the enum: Neutral, Fire, Water, Earth, Light, Dark.
        private static readonly string[] Table =
        {
            "======",
            "==-+==",
            "=+=-==",
            "=-+===",
            "=====+",
            "====+=",
        };

        [Fact]
        public void AllPairs()
        {
            int pairs = 0;
            foreach (Element attack in Enum.GetValues<Element>())
            {
                foreach (Element target in Enum.GetValues<Element>())
                {
                    (long damage, HitFlags flags) = Table[(int)attack][(int)target] switch
                    {
                        '+' => (494L, HitFlags.ElementStrong),
                        '-' => (329L, HitFlags.ElementWeak),
                        _ => (411L, HitFlags.None),
                    };

                    // Whatever the element of the unit itself is, only that of the attack counts.
                    foreach (Element own in Enum.GetValues<Element>())
                    {
                        DamageResult hit = new DamageBench(sourceElement: own, targetElement: target)
                            .Uses(ActionSlot.Skill, element: attack).Hit();
                        Assert.Equal((damage, flags), (hit.Amount, hit.Flags));
                    }

                    pairs++;
                }
            }

            Assert.Equal(36, pairs);
        }

        [Fact]
        public void PairsAndFactorsComeFromTheConfig()
        {
            DamageRules rules = DamageTestRules.Spec with
            {
                ElementAdvantageBp = 20_000,
                ElementDisadvantageBp = 5_000,
                ElementNeutralBp = 9_000,
                ElementBeats = new[] { new ElementPair(Element.Fire, Element.Dark) },
            };
            long Damage(Element attack, Element target) =>
                new DamageBench(rules: rules, targetElement: target).Uses(ActionSlot.Skill, element: attack).Damage;
            Assert.Equal(
                new[] { 823L, 205L, 370L },
                new[] { Damage(Element.Fire, Element.Dark), Damage(Element.Dark, Element.Fire), Damage(Element.Fire, Element.Earth) });
        }
    }
}
