using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;

namespace Game.Playtest.Tests;

/// <summary>
/// Who in a program names a type, calls a method or holds a text, read from the compiled code: constructors, parameters, a lookup in the middle of a method, lambdas and async methods alike.
/// The answer is "Class.Method" as it stands in the source.
/// </summary>
internal static class WhoUses
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => (OpCode)field.GetValue(null)!).ToDictionary(code => code.Value);

    /// <summary>Everybody who has something to do with one of these types: takes it, holds it, asks for it or calls it.</summary>
    public static string[] Types(IEnumerable<Type> program, params Type[] wanted) => Find(program, thing => thing switch
    {
        Type type => Names(type, wanted),
        FieldInfo field => Names(field.FieldType, wanted) || Names(field.DeclaringType, wanted),
        MethodBase method => Names(method.DeclaringType, wanted) || method.IsGenericMethod && method.GetGenericArguments().Any(one => Names(one, wanted)),
        _ => false,
    });

    public static string[] Calls(IEnumerable<Type> program, Type owner, string method) => Find(program, thing => thing is MethodBase called && called.Name == method && called.DeclaringType == owner);

    public static string[] Texts(IEnumerable<Type> program, Regex text) => Find(program, thing => thing is string said && text.IsMatch(said));

    private static string[] Find(IEnumerable<Type> program, Func<object, bool> isIt) =>
        [.. program.SelectMany(type => type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All)).Where(method => Things(method).Any(isIt)).Select(NameOf)).Distinct().Order(StringComparer.Ordinal)];

    private static bool Names(Type? type, Type[] wanted) => type != null && (wanted.Contains(type) || type.HasElementType && Names(type.GetElementType(), wanted) || type.IsGenericType && type.GetGenericArguments().Any(one => Names(one, wanted)));

    /// <summary>What the compiler makes of a lambda or an async method lies in types of its own, whose names hold that of the method: "&lt;FinishBattle&gt;d__7".</summary>
    private static string NameOf(MethodBase method)
    {
        var (outer, name) = (method.DeclaringType!, method.Name);
        for (; outer.DeclaringType != null && outer.Name.Contains('<'); outer = outer.DeclaringType)
            if (!Source(name, out _) && Source(outer.Name, out _)) name = outer.Name;
        return $"{outer.Name}.{(Source(name, out var source) ? source : name)}";

        static bool Source(string text, out string source)
        {
            var found = Regex.Match(text, @"<(\w+)>");
            source = found.Groups[1].Value;
            return found.Success;
        }
    }

    private static IEnumerable<object> Things(MethodBase method)
    {
        foreach (var parameter in method.GetParameters()) yield return parameter.ParameterType;
        if (method is MethodInfo { ReturnType: var returns }) yield return returns;
        if (method.GetMethodBody() is not { } body || body.GetILAsByteArray() is not { } code) yield break;
        foreach (var local in body.LocalVariables) yield return local.LocalType;
        var (ofType, ofMethod) = (method.DeclaringType!.IsGenericType ? method.DeclaringType.GetGenericArguments() : null, method.IsGenericMethod ? method.GetGenericArguments() : null);
        for (var at = 0; at < code.Length;)
        {
            var op = Codes[code[at] == 0xFE ? (short)(0xFE00 | code[at + 1]) : code[at]];
            at += op.Size;
            if (op.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok) yield return method.Module.ResolveMember(BitConverter.ToInt32(code, at), ofType, ofMethod)!;
            else if (op.OperandType == OperandType.InlineString) yield return method.Module.ResolveString(BitConverter.ToInt32(code, at));
            at += op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(code, at)),
                _ => 4,
            };
        }
    }
}
