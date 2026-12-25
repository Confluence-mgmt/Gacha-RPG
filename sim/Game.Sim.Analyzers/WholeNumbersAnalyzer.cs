using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Game.Sim.Analyzers
{
    /// <summary>
    /// SIM001: no float, double or decimal in Game.Sim, because their results can differ between devices.
    /// BannedSymbols.txt cannot say this: BannedApiAnalyzers looks at calls and new objects, not at the type of a number.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class WholeNumbersAnalyzer : DiagnosticAnalyzer
    {
        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            "SIM001", "Whole numbers only", "'{0}' is not allowed in the sim: use int or long, basis points and 1/1000 units",
            "Determinism", DiagnosticSeverity.Error, true, customTags: WellKnownDiagnosticTags.NotConfigurable);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
            // Every expression and every type name, however it is written: "double", "Double", "var", "1.5", "a / 2f".
            context.RegisterSyntaxNodeAction(
                Check, SyntaxKind.PredefinedType, SyntaxKind.IdentifierName, SyntaxKind.NumericLiteralExpression,
                SyntaxKind.InvocationExpression, SyntaxKind.SimpleMemberAccessExpression);
        }

        private static void Check(SyntaxNodeAnalysisContext context)
        {
            TypeInfo info = context.SemanticModel.GetTypeInfo(context.Node, context.CancellationToken);
            ITypeSymbol? found = Banned(info.Type) ?? Banned(info.ConvertedType);
            if (found != null) context.ReportDiagnostic(Diagnostic.Create(Rule, context.Node.GetLocation(), found.ToDisplayString()));
        }

        private static ITypeSymbol? Banned(ITypeSymbol? type) =>
            type?.SpecialType is SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal ? type : null;
    }
}
