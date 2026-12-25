using System.Linq;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Game.Sim.Analyzers
{
    /// <summary>
    /// SIM003: calls whose answer differs between devices or starts, whatever overload is used: every GetHashCode, every Sort
    /// that may swap equal items, and text that follows the language of the device. BannedSymbols.txt would need a line for
    /// each overload and each type.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class UnstableCallAnalyzer : DiagnosticAnalyzer
    {
        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            "SIM003", "Not the same on every device", "{0}", "Determinism", DiagnosticSeverity.Error, true,
            customTags: WellKnownDiagnosticTags.NotConfigurable);

        private const string Hash = "GetHashCode differs between devices and starts: use StateHasher";
        private const string Sort = "Sort may put equal items in another order on another runtime: insert in order";
        private const string Text = "This text follows the language of the device: use FormattableString.Invariant or an Ordinal comparison";

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
            // The name of a method, called or handed on.
            context.RegisterSyntaxNodeAction(CheckName, SyntaxKind.IdentifierName, SyntaxKind.GenericName);
            context.RegisterSyntaxNodeAction(CheckInterpolation, SyntaxKind.InterpolatedStringExpression);
            context.RegisterSyntaxNodeAction(CheckJoin, SyntaxKind.AddExpression, SyntaxKind.AddAssignmentExpression);
        }

        private static void CheckName(SyntaxNodeAnalysisContext context)
        {
            if (context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol is not IMethodSymbol method) return;
            INamedTypeSymbol? type = method.ContainingType;
            string? problem =
                method.Name == "GetHashCode" ? Hash
                : method.Name == "Sort" && type?.ContainingNamespace.ToDisplayString().StartsWith("System", System.StringComparison.Ordinal) == true ? Sort
                : IsLocalText(method, type) ? Text : null;
            if (problem != null) Report(context, problem);
        }

        private static bool IsLocalText(IMethodSymbol method, INamedTypeSymbol? type)
        {
            if (type == null) return false;
            // Whoever says how to compare or format has thought about it. Naming a culture is banned in BannedSymbols.txt.
            if (method.Parameters.Any(p => p.Type.Name is "StringComparison" or "IFormatProvider" or "CultureInfo")) return false;
            if (type.SpecialType >= SpecialType.System_SByte && type.SpecialType <= SpecialType.System_UInt64)
                return method.Name is "ToString" or "Parse" or "TryParse";
            if (type.SpecialType != SpecialType.System_String) return false;
            return method.Name switch
            {
                "Compare" or "CompareTo" or "ToUpper" or "ToLower" or "Format" => true,
                "StartsWith" or "EndsWith" or "IndexOf" or "LastIndexOf" => method.Parameters[0].Type.SpecialType != SpecialType.System_Char,
                "Concat" or "Join" => method.Parameters.Any(p => (p.Type as IArrayTypeSymbol)?.ElementType.SpecialType == SpecialType.System_Object
                    || p.Type.SpecialType == SpecialType.System_Object || method.IsGenericMethod),
                _ => false,
            };
        }

        private static void CheckInterpolation(SyntaxNodeAnalysisContext context)
        {
            // Turned into a FormattableString it is not text yet.
            if (context.SemanticModel.GetTypeInfo(context.Node, context.CancellationToken).ConvertedType?.SpecialType != SpecialType.System_String) return;
            foreach (InterpolationSyntax part in ((InterpolatedStringExpressionSyntax)context.Node).Contents.OfType<InterpolationSyntax>())
                if (!IsPlain(context, part.Expression)) { Report(context, Text); return; }
        }

        private static void CheckJoin(SyntaxNodeAnalysisContext context)
        {
            (ExpressionSyntax left, ExpressionSyntax right) = context.Node is BinaryExpressionSyntax add
                ? (add.Left, add.Right)
                : (((AssignmentExpressionSyntax)context.Node).Left, ((AssignmentExpressionSyntax)context.Node).Right);
            if (context.SemanticModel.GetTypeInfo(context.Node, context.CancellationToken).Type?.SpecialType != SpecialType.System_String) return;
            if (!IsPlain(context, left) || !IsPlain(context, right)) Report(context, Text);
        }

        private static bool IsPlain(SyntaxNodeAnalysisContext context, ExpressionSyntax expression)
        {
            ITypeSymbol? type = context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type;
            return type == null || type.TypeKind == TypeKind.Enum || type.SpecialType is SpecialType.System_String or SpecialType.System_Char or SpecialType.System_Boolean;
        }

        private static void Report(SyntaxNodeAnalysisContext context, string problem) =>
            context.ReportDiagnostic(Diagnostic.Create(Rule, context.Node.GetLocation(), problem));
    }
}
