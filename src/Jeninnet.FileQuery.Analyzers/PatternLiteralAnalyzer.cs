//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Jeninnet.FileQuery.Analyzers;

/// <summary>
/// Reports malformed pattern literals passed to <c>FileQueryBuilder.Where</c> and unsafe
/// <c>SymlinkPolicy.Follow</c> selections.
/// </summary>
/// <remarks>
/// <para>
/// The analyzer validates compile-time constant string literals using the same structural
/// rules as <c>PatternInspector.Validate</c> in the Tooling SDK. The rules cannot reference
/// the Tooling assembly directly because Roslyn analyzers must target
/// <c>netstandard2.0</c> while the Tooling SDK targets <c>net10.0</c>.
/// </para>
/// <para>
/// Only literals are analyzed. Values computed at run time are intentionally ignored to avoid
/// false positives. The symlink check follows the same philosophy: it reports direct
/// <c>SymlinkPolicy.Follow</c> references in builder calls, not values routed through variables.
/// </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PatternLiteralAnalyzer : DiagnosticAnalyzer {
    /// <summary>The diagnostic identifier for malformed pattern literals.</summary>
    public const string DiagnosticId = "JNQ1001";

    /// <summary>The diagnostic identifier for unsafe symlink policy selections.</summary>
    public const string UnsafeSymlinkPolicyDiagnosticId = "JNQ1002";

    /// <summary>The diagnostic category used for configuration.</summary>
    public const string Category = "Usage";

    /// <summary>The property key that carries the machine-readable malformation kind.</summary>
    public const string MalformationProperty = "Malformation";

    private const string FILE_QUERY_BUILDER = "Jeninnet.FileQuery.FileQueryBuilder";
    private const string SYMLINK_POLICY = "Jeninnet.FileQuery.Enums.SymlinkPolicy";
    private const string TRAVERSAL_OPTIONS = "Jeninnet.FileQuery.Traversal.TraversalOptions";
    private const string FILE_QUERY_OPTIONS = "Jeninnet.FileQuery.FileQueryOptions";
    private const string FILE_QUERY_OPTIONS_CONFIG = "Jeninnet.FileQuery.FileQueryOptionsConfig";
    private const string WHERE_METHOD = "Where";

    private static readonly DiagnosticDescriptor _rule = new(
        id: DiagnosticId,
        title: "Malformed file query pattern",
        messageFormat: "The pattern '{0}' is malformed: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Pattern literals should be structurally valid before they reach the pattern compiler.",
        helpLinkUri: "https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/docs/guides/roslyn-analyzers.md");

    private static readonly DiagnosticDescriptor _unsafeSymlinkRule = new(
        id: UnsafeSymlinkPolicyDiagnosticId,
        title: "Unsafe symlink policy",
        messageFormat: "SymlinkPolicy.Follow follows symbolic links without cycle detection (a cyclic tree can loop forever). Use FollowWithCycleDetection or WithSafeDefaults().",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Follow has no cycle guard: a symlink cycle makes traversal run indefinitely. FollowWithCycleDetection keeps the same reachability with cycle protection.",
        helpLinkUri: "https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/docs/guides/roslyn-analyzers.md");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [_rule, _unsafeSymlinkRule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context) {
        if(context is null) {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, Microsoft.CodeAnalysis.CSharp.SyntaxKind.InvocationExpression);
        context.RegisterSyntaxNodeAction(AnalyzeObjectCreation, Microsoft.CodeAnalysis.CSharp.SyntaxKind.ObjectCreationExpression);
        context.RegisterSyntaxNodeAction(AnalyzeObjectCreation, Microsoft.CodeAnalysis.CSharp.SyntaxKind.ImplicitObjectCreationExpression);
    }

    /// <summary>
    /// Analyzes a method invocation and reports malformed literal patterns.
    /// </summary>
    /// <param name="context">The syntax node analysis context.</param>
    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context) {
        var invocation = (Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax)context.Node;
        var symbol = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol;

        if(symbol is not IMethodSymbol method) {
            return;
        }

        AnalyzeSymlinkPolicy(context, invocation, method);

        if(!IsWhereMethod(method)) {
            return;
        }

        var arguments = invocation.ArgumentList.Arguments;

        for(var index = 0; index < arguments.Count; index++) {
            var parameter = ResolveParameter(method, index);
            var patterns = PatternLiteralReader.Read(
                invocation,
                index,
                parameter,
                context.SemanticModel,
                context.CancellationToken);

            foreach(var pattern in patterns) {
                var issue = PatternLiteralValidator.Validate(pattern.Value);

                if(issue is null) {
                    continue;
                }

                context.ReportDiagnostic(Diagnostic.Create(
                    _rule,
                    pattern.Location,
                    ImmutableDictionary<string, string?>.Empty.Add(MalformationProperty, issue.Kind),
                    pattern.Value,
                    issue.Message));
            }
        }
    }

    /// <summary>
    /// Determines whether the symbol is <c>FileQueryBuilder.Where</c>.
    /// </summary>
    /// <param name="symbol">The invoked method.</param>
    private static bool IsWhereMethod(IMethodSymbol symbol) =>
        string.Equals(symbol.Name, WHERE_METHOD, StringComparison.Ordinal) &&
        string.Equals(
            symbol.ContainingType?.ToDisplayString() ?? string.Empty,
            FILE_QUERY_BUILDER,
            StringComparison.Ordinal);

    /// <summary>
    /// Reports direct <c>SymlinkPolicy.Follow</c> references in builder calls that accept a
    /// symlink policy (<c>WithSymlinkPolicy</c>, <c>WithTraversal</c>).
    /// </summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="invocation">The invocation being analyzed.</param>
    /// <param name="method">The invoked method.</param>
    private static void AnalyzeSymlinkPolicy(
        SyntaxNodeAnalysisContext context,
        Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax invocation,
        IMethodSymbol method
    ) {
        if(!IsSymlinkPolicyMethod(method)) {
            return;
        }

        ReportFollowReferences(context, invocation.ArgumentList.Arguments, includeBareIdentifiers: false);
    }

    /// <summary>
    /// Reports direct <c>SymlinkPolicy.Follow</c> references in options-object constructions
    /// (<c>TraversalOptions</c>, <c>FileQueryOptions</c>, <c>FileQueryOptionsConfig</c>), including
    /// bare <c>Follow</c> identifiers imported with <c>using static</c>.
    /// </summary>
    /// <param name="context">The syntax node analysis context.</param>
    private static void AnalyzeObjectCreation(SyntaxNodeAnalysisContext context) {
        var creation = (Microsoft.CodeAnalysis.CSharp.Syntax.BaseObjectCreationExpressionSyntax)context.Node;
        var symbol = context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol as IMethodSymbol;

        if(symbol?.ContainingType is null || creation.ArgumentList is null || !IsPolicyOptionsType(symbol.ContainingType.ToDisplayString())) {
            return;
        }

        // Creations already covered by the invocation check (WithTraversal/WithSymlinkPolicy
        // arguments) are reported there; avoid duplicate diagnostics for the same reference.
        if(IsCoveredByInvocationCheck(context, creation)) {
            return;
        }

        ReportFollowReferences(context, creation.ArgumentList.Arguments, includeBareIdentifiers: true);
    }

    /// <summary>
    /// Determines whether an options construction already flows through a builder call that
    /// accepts a symlink policy (<c>WithTraversal</c>/<c>WithSymlinkPolicy</c>).
    /// </summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="creation">The object creation being analyzed.</param>
    /// <returns><see langword="true"/> when the invocation check covers this creation.</returns>
    private static bool IsCoveredByInvocationCheck(
        SyntaxNodeAnalysisContext context,
        Microsoft.CodeAnalysis.CSharp.Syntax.BaseObjectCreationExpressionSyntax creation
    ) =>
        creation.Ancestors().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax>()
            .Any(invocation => context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol invoked
                && IsSymlinkPolicyMethod(invoked));

    /// <summary>
    /// Reports every direct <c>SymlinkPolicy.Follow</c> reference inside the given arguments,
    /// optionally including bare <c>Follow</c> identifiers from <c>using static</c> imports.
    /// </summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="arguments">The argument list to scan.</param>
    /// <param name="includeBareIdentifiers">Whether bare identifiers count as references.</param>
    private static void ReportFollowReferences(
        SyntaxNodeAnalysisContext context,
        Microsoft.CodeAnalysis.SeparatedSyntaxList<Microsoft.CodeAnalysis.CSharp.Syntax.ArgumentSyntax> arguments,
        bool includeBareIdentifiers
    ) {
        foreach(var argument in arguments) {
            ReportMemberAccessReferences(context, argument);

            if(includeBareIdentifiers) {
                ReportBareIdentifierReferences(context, argument);
            }
        }
    }

    /// <summary>
    /// Reports <c>SymlinkPolicy.Follow</c> member accesses inside one argument.
    /// </summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="argument">The argument to scan.</param>
    private static void ReportMemberAccessReferences(
        SyntaxNodeAnalysisContext context,
        Microsoft.CodeAnalysis.CSharp.Syntax.ArgumentSyntax argument
    ) {
        foreach(var memberAccess in argument.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax>()) {
            var symbol = context.SemanticModel.GetSymbolInfo(memberAccess, context.CancellationToken).Symbol;

            if(IsUnsafeFollowSymbol(symbol)) {
                context.ReportDiagnostic(Diagnostic.Create(_unsafeSymlinkRule, memberAccess.GetLocation()));
            }
        }
    }

    /// <summary>
    /// Reports bare <c>Follow</c> identifiers (from <c>using static</c>) inside one argument,
    /// skipping the simple name of member accesses already reported as such.
    /// </summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="argument">The argument to scan.</param>
    private static void ReportBareIdentifierReferences(
        SyntaxNodeAnalysisContext context,
        Microsoft.CodeAnalysis.CSharp.Syntax.ArgumentSyntax argument
    ) {
        foreach(var identifier in argument.DescendantNodesAndSelf().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.IdentifierNameSyntax>()) {
            if(identifier.Parent is Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax) {
                continue;
            }

            var identifierSymbol = context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol;

            if(IsUnsafeFollowSymbol(identifierSymbol)) {
                context.ReportDiagnostic(Diagnostic.Create(_unsafeSymlinkRule, identifier.GetLocation()));
            }
        }
    }

    /// <summary>
    /// Determines whether a symbol is the unsafe <c>SymlinkPolicy.Follow</c> field.
    /// </summary>
    /// <param name="symbol">The resolved symbol, when any.</param>
    private static bool IsUnsafeFollowSymbol(ISymbol? symbol) =>
        symbol is IFieldSymbol { Name: "Follow" } field &&
        string.Equals(
            field.ContainingType?.ToDisplayString() ?? string.Empty,
            SYMLINK_POLICY,
            StringComparison.Ordinal);

    /// <summary>
    /// Determines whether a type display name is an options object that can carry a symlink policy.
    /// </summary>
    /// <param name="displayName">The type display string.</param>
    private static bool IsPolicyOptionsType(string displayName) =>
        string.Equals(displayName, TRAVERSAL_OPTIONS, StringComparison.Ordinal) ||
        string.Equals(displayName, FILE_QUERY_OPTIONS, StringComparison.Ordinal) ||
        string.Equals(displayName, FILE_QUERY_OPTIONS_CONFIG, StringComparison.Ordinal);

    /// <summary>
    /// Determines whether the symbol accepts a symlink policy on <c>FileQueryBuilder</c>.
    /// </summary>
    /// <param name="symbol">The invoked method.</param>
    private static bool IsSymlinkPolicyMethod(IMethodSymbol symbol) =>
        (string.Equals(symbol.Name, "WithSymlinkPolicy", StringComparison.Ordinal) ||
         string.Equals(symbol.Name, "WithTraversal", StringComparison.Ordinal)) &&
        string.Equals(
            symbol.ContainingType?.ToDisplayString() ?? string.Empty,
            FILE_QUERY_BUILDER,
            StringComparison.Ordinal);

    /// <summary>
    /// Resolves the parameter bound to an argument, accounting for <c>params</c>.
    /// </summary>
    /// <param name="method">The invoked method.</param>
    /// <param name="argumentIndex">The zero-based argument index.</param>
    private static IParameterSymbol? ResolveParameter(IMethodSymbol method, int argumentIndex) {
        if(argumentIndex < method.Parameters.Length) {
            return method.Parameters[argumentIndex];
        }

        var last = method.Parameters.Length == 0
            ? null
            : method.Parameters[method.Parameters.Length - 1];
        return last is { IsParams: true } ? last : null;
    }
}
