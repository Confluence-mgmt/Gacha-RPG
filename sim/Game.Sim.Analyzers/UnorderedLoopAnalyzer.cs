using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Game.Sim.Analyzers
{
    /// <summary>
    /// SIM002: no foreach over a dictionary or a set. BannedApiAnalyzers sees calls and new objects, but not the hidden call
    /// a foreach makes on one that was handed in.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class UnorderedLoopAnalyzer : DiagnosticAnalyzer
    {
        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            "SIM002", "No loop over an unordered collection", "The order of '{0}' is not fixed: use an array by Index or by enum",
            "Determinism", DiagnosticSeverity.Error, true, customTags: WellKnownDiagnosticTags.NotConfigurable);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
            context.RegisterSyntaxNodeAction(Check, SyntaxKind.ForEachStatement, SyntaxKind.ForEachVariableStatement);
        }

        private static void Check(SyntaxNodeAnalysisContext context)
        {
            ExpressionSyntax over = ((CommonForEachStatementSyntax)context.Node).Expression;
            ITypeSymbol? type = context.SemanticModel.GetTypeInfo(over, context.CancellationToken).Type;
            if (type == null || !type.AllInterfaces.Concat(new[] { type }).Any(IsUnordered)) return;
            context.ReportDiagnostic(Diagnostic.Create(Rule, over.GetLocation(), type.ToDisplayString()));
        }

        private static bool IsUnordered(ITypeSymbol type) =>
            type.Name is "IDictionary" or "IReadOnlyDictionary" or "ISet" &&
            type.ContainingNamespace.ToDisplayString().StartsWith("System.Collections", System.StringComparison.Ordinal);
    }
}
