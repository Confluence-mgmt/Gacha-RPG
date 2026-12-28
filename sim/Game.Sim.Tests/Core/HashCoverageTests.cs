using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>
    /// Guards the state types for every module: a field that can change but is missing in AddTo is found here, and so is a
    /// module that remembers something outside the state.
    /// </summary>
    public class HashCoverageTests
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [Fact]
        public void EveryFieldOfTheStateIsInTheHash()
        {
            BattleState state = Kit.Context().State;
            int count = 0;
            Visit(state, state, "BattleState", ref count);
            Assert.True(count > 60, $"only {count} fields were tried");
        }

        /// <summary>Two fights that differ only in a "once" that is spent, or in a blow that has paid, are two fights. The test above found the fields.</summary>
        [Fact]
        public void OnceIsInTheHash()
        {
            BattleState state = Kit.Context().State;
            var seen = new HashSet<ulong> { StateHasher.Of(state) };
            foreach (UnitState unit in state.Units)
            {
                for (int i = 0; i < MomentState.Most; i++)
                {
                    unit.Moments.Spent = 1L << i;
                    Assert.True(seen.Add(StateHasher.Of(state)), $"unit {unit.Index}, moment {i}");
                }

                unit.Moments.Spent = 0;
                unit.Moments.HitBy.Add(7);
                Assert.True(seen.Add(StateHasher.Of(state)));
                unit.Moments.HitBy.Clear();
            }

            Assert.Contains(StateHasher.Of(state), seen);
        }

        [Fact]
        public void ModulesRememberNothing()
        {
            Type[] logic = typeof(Battle).Assembly.GetTypes().Where(type => !type.IsInterface && type.GetInterfaces().Any(i =>
                i == typeof(IBattleModule) || i == typeof(IActions) || i == typeof(IEffects) || i.Name.EndsWith("Step", StringComparison.Ordinal))).ToArray();
            Assert.True(logic.Length > 12);
            // A readonly list is allowed as scratch space that is emptied before each use.
            Assert.Empty(logic.SelectMany(type => type.GetFields(Fields).Where(field => !field.IsInitOnly).Select(field => $"{type.Name}.{field.Name}")));
        }

        // Changes each field in turn, looks whether the hash of the whole state moved, and puts it back.
        private static void Visit(BattleState state, object owner, string path, ref int count)
        {
            foreach (FieldInfo field in owner.GetType().GetFields(Fields))
            {
                string name = $"{path}.{field.Name}";
                object? value = field.GetValue(owner);
                Type type = field.FieldType;
                if (Other(type, value) is { } other)
                {
                    if (field.IsInitOnly) continue; // fixed for the whole battle
                    Try(state, name, () => field.SetValue(owner, other), () => field.SetValue(owner, value), ref count);
                }
                else if (value is Array array)
                {
                    // Every unit has the same fields, so one unit is enough.
                    int length = type == typeof(UnitState[]) ? 1 : array.Length;
                    for (int i = 0; i < length; i++) VisitElement(state, array, i, $"{name}[{i}]", ref count);
                }
                else if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(RefList<>))
                {
                    object item = Activator.CreateInstance(type.GetGenericArguments()[0])!;
                    int last = (int)type.GetProperty("Count")!.GetValue(value)!;
                    void Add() => type.GetMethod("Add")!.Invoke(value, new[] { item });
                    void Remove() => type.GetMethod("RemoveAt")!.Invoke(value, new object[] { last });
                    Try(state, name, Add, Remove, ref count);
                    Add();
                    VisitElement(state, (Array)type.GetField("_items", Fields)!.GetValue(value)!, last, $"{name}[]", ref count);
                    Remove();
                }
                else if (type.IsValueType && typeof(IHashed).IsAssignableFrom(type))
                {
                    foreach (FieldInfo inner in type.GetFields(Fields))
                    {
                        object changed = field.GetValue(owner)!;
                        inner.SetValue(changed, Other(inner.FieldType, inner.GetValue(changed)));
                        Try(state, $"{name}.{inner.Name}", () => field.SetValue(owner, changed), () => field.SetValue(owner, value), ref count);
                    }
                }
                else if (value is IHashed)
                {
                    Visit(state, value, name, ref count);
                }
                else
                {
                    // Both are fixed for the whole battle.
                    Assert.True(value is UnitSetup || value is ActionTable, $"{name}: this test does not know {type.Name}. Use whole numbers, bool, enums, RefList or IHashed");
                }
            }
        }

        private static void VisitElement(BattleState state, Array array, int index, string name, ref int count)
        {
            object element = array.GetValue(index)!;
            Type type = element.GetType();
            if (Other(type, element) is { } other)
            {
                Try(state, name, () => array.SetValue(other, index), () => array.SetValue(element, index), ref count);
            }
            else if (type.IsValueType)
            {
                foreach (FieldInfo field in type.GetFields(Fields))
                {
                    object? changed = Other(field.FieldType, field.GetValue(element));
                    Assert.True(changed != null, $"{name}.{field.Name}: this test does not know {field.FieldType.Name}");
                    object copy = array.GetValue(index)!;
                    field.SetValue(copy, changed);
                    Try(state, $"{name}.{field.Name}", () => array.SetValue(copy, index), () => array.SetValue(element, index), ref count);
                }
            }
            else
            {
                Visit(state, element, name, ref count);
            }
        }

        private static void Try(BattleState state, string name, Action change, Action undo, ref int count)
        {
            ulong before = StateHasher.Of(state);
            change();
            Assert.True(before != StateHasher.Of(state), $"{name} is not in the hash: add it to AddTo");
            undo();
            Assert.Equal(before, StateHasher.Of(state));
            count++;
        }

        /// <summary>Another value of the same type, or null for types that are not one simple value.</summary>
        private static object? Other(Type type, object? value)
        {
            if (type == typeof(int)) return (int)value! + 1;
            if (type == typeof(long)) return (long)value! + 1;
            if (type == typeof(ulong)) return (ulong)value! + 2;
            if (type == typeof(bool)) return !(bool)value!;
            if (type.IsEnum) return Enum.ToObject(type, Convert.ToInt32(value) + 1);
            // Config objects are hashed by their id.
            if (type == typeof(EffectConfig)) return new EffectConfig { Id = ((value as EffectConfig)?.Id ?? 0) + 1 };
            if (type == typeof(ActionConfig)) return new ActionConfig { Id = ((value as ActionConfig)?.Id ?? 0) + 1 };
            return null;
        }
    }
}
