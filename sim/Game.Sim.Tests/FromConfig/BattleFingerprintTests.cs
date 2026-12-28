using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Game.Sim.FromConfig;
using Xunit;

namespace Game.Sim.Tests
{
    public class BattleFingerprintTests
    {
        private const string WhatToDo =
            "These do not change BattleFingerprint.Of. If you have just added one of them, add it to sim/Game.Sim.FromConfig/BattleFingerprint.cs, "
            + "in the Add of its type. Without it, an app and a server with different numbers there would begin different fights and notice only at the end.";

        [Fact]
        public void EveryPropertyOfRulesAndSetupCounts()
        {
            // Built here from the types themselves, so that a property nobody has heard of is there too.
            var rules = (BattleConfig)Filled(typeof(BattleConfig));
            var setup = (BattleSetup)Filled(typeof(BattleSetup));
            var (missing, tried) = (new List<string>(), 0);
            ulong Now() => BattleFingerprint.Of(rules, setup, 7);
            Visit(rules, "BattleConfig", Now, missing, ref tried);
            Visit(setup, "BattleSetup", Now, missing, ref tried);

            Assert.True(missing.Count == 0, WhatToDo + "\n" + string.Join("\n", missing));
            Assert.True(tried > 200, $"only {tried} properties were tried");
        }

        [Fact]
        public void TheSeedCountsAndTheSameFightHasTheSameNumber()
        {
            static ulong Of(ulong seed) => BattleFingerprint.Of((BattleConfig)Filled(typeof(BattleConfig)), (BattleSetup)Filled(typeof(BattleSetup)), seed);
            Assert.Equal(Of(7), Of(7));
            Assert.NotEqual(Of(7), Of(8));
        }

        /// <summary>
        /// The number from before StatusRules.HealingBp was there: an app that knows nothing of it still begins the same battles. If a
        /// new property turns this red, battles that are open during that update get another number. Add it like HealingBp, or mean it.
        /// </summary>
        [Fact]
        public void AFightThatHealsAllKeepsItsNumber()
        {
            var (rules, setup) = (new BattleConfig(), new BattleSetup());
            Assert.Equal(11813106534898098604UL, BattleFingerprint.Of(rules, setup, 7));
            Assert.NotEqual(BattleFingerprint.Of(rules, setup, 7), BattleFingerprint.Of(rules with { Status = rules.Status with { HealingBp = 7_000 } }, setup, 7));
        }

        /// <summary>What is only there sometimes says what it is: "no ailment" is not "stage 2".</summary>
        [Fact]
        public void AQuestionIsNoStage()
        {
            static ulong Of(EffectConfig passive) => BattleFingerprint.Of(new BattleConfig(), new BattleSetup { Players = new[] { new UnitSetup { Unit = new UnitConfig { Passives = new[] { passive } } } } }, 7);
            var numbers = new HashSet<ulong> { Of(new EffectConfig()) };
            foreach (int stage in new[] { 1, 2 }) Assert.True(numbers.Add(Of(new EffectConfig { Stage = stage })));
            foreach (ConditionKind kind in Enum.GetValues<ConditionKind>()) Assert.True(numbers.Add(Of(new EffectConfig { OnlyIf = new EffectCondition { Kind = kind } })), kind.ToString());
        }

        private static FieldInfo[] FieldsOf(Type type) => type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static string NameOf(FieldInfo field) => field.Name.Split('<', '>') is { Length: 3 } parts ? parts[1] : field.Name;

        /// <summary>Each array gets one element, each object its parts, each value that may be missing is there.</summary>
        private static object Filled(Type type)
        {
            if (type.IsArray)
            {
                var array = Array.CreateInstance(type.GetElementType()!, 1);
                array.SetValue(Filled(type.GetElementType()!), 0);
                return array;
            }
            if (Nullable.GetUnderlyingType(type) is { } inner) return Filled(inner);
            object made = type.IsValueType ? RuntimeHelpers.GetUninitializedObject(type) : Activator.CreateInstance(type)!;
            if (IsPlain(type)) return made;
            foreach (FieldInfo field in FieldsOf(type)) field.SetValue(made, Filled(field.FieldType));
            return made;
        }

        private static bool IsPlain(Type type) => type.IsPrimitive || type.IsEnum;

        private static void Visit(object owner, string path, Func<ulong> now, List<string> missing, ref int tried)
        {
            foreach (FieldInfo field in FieldsOf(owner.GetType()))
            {
                string name = $"{path}.{NameOf(field)}";
                object value = field.GetValue(owner)!;
                Type type = Nullable.GetUnderlyingType(field.FieldType) ?? field.FieldType;
                if (IsPlain(type))
                {
                    Try(name, () => field.SetValue(owner, Other(value)), () => field.SetValue(owner, value), now, missing, ref tried);
                    if (type != field.FieldType) Try(name + " = null", () => field.SetValue(owner, null), () => field.SetValue(owner, value), now, missing, ref tried);
                }
                else if (value is Array array)
                {
                    Try(name + ".Length", () => field.SetValue(owner, Array.CreateInstance(type.GetElementType()!, 0)), () => field.SetValue(owner, array), now, missing, ref tried);
                    object item = array.GetValue(0)!;
                    if (IsPlain(item.GetType())) Try(name + "[0]", () => array.SetValue(Other(item), 0), () => array.SetValue(item, 0), now, missing, ref tried);
                    else if (!item.GetType().IsValueType) Visit(item, name + "[0]", now, missing, ref tried);
                    else
                    {
                        // A struct in an array is a copy: each change has to be put back into it.
                        foreach (FieldInfo part in FieldsOf(item.GetType()))
                        {
                            object changed = array.GetValue(0)!;
                            part.SetValue(changed, Other(part.GetValue(changed)!));
                            Try($"{name}[0].{NameOf(part)}", () => array.SetValue(changed, 0), () => array.SetValue(item, 0), now, missing, ref tried);
                        }
                    }
                }
                else Visit(value, name, now, missing, ref tried);
            }
        }

        private static void Try(string name, Action change, Action back, Func<ulong> now, List<string> missing, ref int tried)
        {
            ulong before = now();
            change();
            if (now() == before) missing.Add(name);
            back();
            Assert.Equal(before, now());
            tried++;
        }

        private static object Other(object value) => value switch
        {
            bool b => !b,
            Enum e => Enum.ToObject(e.GetType(), Convert.ToInt64(e, null) + 1),
            _ => Convert.ChangeType(Convert.ToInt64(value, null) + 1, value.GetType(), null),
        };
    }
}
