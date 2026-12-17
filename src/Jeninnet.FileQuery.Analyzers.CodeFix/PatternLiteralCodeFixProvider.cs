//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Jeninnet.FileQuery.Analyzers;

/// <summary>
/// Offers safe rewrites for malformed pattern literals.
/// </summary>
/// <remarks>
/// The fix only edits plain string literals. Raw string literals and interpolated strings are
/// left untouched because changing their delimiters safely requires understanding their exact
/// shape.
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PatternLiteralCodeFixProvider))]
[Shared]
public sealed class PatternLiteralCodeFixProvider : CodeFixProvider {
    private const string DIAGNOSTIC_ID = "JNQ1001";
    private const string UNSAFE_SYMLINK_DIAGNOSTIC_ID = "JNQ1002";
    private const string MALFORMATION_PROPERTY = "Malformation";
    private const string MISSING_CLOSING_BRACKET = "MissingClosingBracket";

    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds => [DIAGNOSTIC_ID, UNSAFE_SYMLINK_DIAGNOSTIC_ID];

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);

        if(root is null) {
            return;
        }

        foreach(var diagnostic in context.Diagnostics) {
            if(string.Equals(diagnostic.Id, UNSAFE_SYMLINK_DIAGNOSTIC_ID, StringComparison.Ordinal)) {
                RegisterUnsafeSymlinkFix(context, root, diagnostic);
            } else {
                RegisterPatternLiteralFix(context, root, diagnostic);
            }
        }
    }

    /// <summary>
    /// Registers the <c>FollowWithCycleDetection</c> rewrite for a JNQ1002 diagnostic, whether
    /// the unsafe reference is a member access or a bare using-static identifier.
    /// </summary>
    /// <param name="context">The code-fix context.</param>
    /// <param name="root">The document syntax root.</param>
    /// <param name="diagnostic">The JNQ1002 diagnostic.</param>
    private static void RegisterUnsafeSymlinkFix(CodeFixContext context, SyntaxNode root, Diagnostic diagnostic) {
        var diagnosticNode = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if(diagnosticNode is MemberAccessExpressionSyntax memberAccess) {
            context.RegisterCodeFix(
                CodeAction.Create(
                    "Use FollowWithCycleDetection",
                    cancellationToken => ApplySymlinkFixAsync(context.Document, memberAccess, cancellationToken),
                    equivalenceKey: $"{UNSAFE_SYMLINK_DIAGNOSTIC_ID}:FollowWithCycleDetection"),
                diagnostic);
        } else if(diagnosticNode is IdentifierNameSyntax identifier) {
            context.RegisterCodeFix(
                CodeAction.Create(
                    "Use FollowWithCycleDetection",
                    cancellationToken => ApplyIdentifierFixAsync(context.Document, identifier, cancellationToken),
                    equivalenceKey: $"{UNSAFE_SYMLINK_DIAGNOSTIC_ID}:FollowWithCycleDetection"),
                diagnostic);
        }
    }

    /// <summary>
    /// Registers the closing-bracket fix for a JNQ1001 diagnostic when its malformation has one.
    /// </summary>
    /// <param name="context">The code-fix context.</param>
    /// <param name="root">The document syntax root.</param>
    /// <param name="diagnostic">The JNQ1001 diagnostic.</param>
    private static void RegisterPatternLiteralFix(CodeFixContext context, SyntaxNode root, Diagnostic diagnostic) {
        if(!diagnostic.Properties.TryGetValue(MALFORMATION_PROPERTY, out var kind) || kind is null) {
            return;
        }

        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        var literal = node.FirstAncestorOrSelf<LiteralExpressionSyntax>();

        if(literal?.IsKind(SyntaxKind.InterpolatedStringExpression) != false || IsRawString(literal)) {
            return;
        }

        var suffix = GetSuffix(kind);

        if(suffix is null || literal.Token.ValueText.EndsWith("[", StringComparison.Ordinal)) {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                GetTitle(kind),
                cancellationToken => ApplyFixAsync(context.Document, literal, suffix, cancellationToken),
                equivalenceKey: $"{DIAGNOSTIC_ID}:{kind}"),
            diagnostic);
    }

    /// <summary>
    /// Applies the textual fix to the literal token.
    /// </summary>
    /// <param name="document">The document containing the literal.</param>
    /// <param name="literal">The literal expression.</param>
    /// <param name="suffix">The source text inserted before the closing quote.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    private static async Task<Document> ApplyFixAsync(
        Document document,
        LiteralExpressionSyntax literal,
        string suffix,
        CancellationToken cancellationToken
    ) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

        if(root is null) {
            return document;
        }

        var token = literal.Token;
        var text = token.Text;

        if(text.Length < 2 || text[text.Length - 1] != '"') {
            return document;
        }

        var updatedText = text.Substring(0, text.Length - 1) + suffix + "\"";
        var updatedToken = SyntaxFactory.ParseToken(updatedText).WithTriviaFrom(token);

        return document.WithSyntaxRoot(root.ReplaceToken(token, updatedToken));
    }

    /// <summary>
    /// Gets the source suffix for a malformation kind.
    /// </summary>
    /// <param name="kind">The malformation kind.</param>
    /// <returns>The source suffix, or <see langword="null"/> when no safe fix exists.</returns>
    private static string? GetSuffix(string kind) =>
        kind switch {
            MISSING_CLOSING_BRACKET => "]",
            _ => null
        };

    /// <summary>
    /// Gets the user-facing title for a malformation kind.
    /// </summary>
    /// <param name="kind">The malformation kind.</param>
    private static string GetTitle(string kind) =>
        kind switch {
            MISSING_CLOSING_BRACKET => "Close the character class with ']'",
            _ => "Fix the pattern literal"
        };

    /// <summary>
    /// Determines whether the literal uses raw string delimiters.
    /// </summary>
    /// <param name="literal">The literal expression.</param>
    private static bool IsRawString(LiteralExpressionSyntax literal) =>
        literal.Token.Text.StartsWith("\"\"\"", StringComparison.Ordinal);

    /// <summary>
    /// Replaces a <c>Follow</c> member access with <c>FollowWithCycleDetection</c>.
    /// </summary>
    /// <param name="document">The document containing the member access.</param>
    /// <param name="memberAccess">The unsafe member access to rewrite.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    private static async Task<Document> ApplySymlinkFixAsync(
        Document document,
        MemberAccessExpressionSyntax memberAccess,
        CancellationToken cancellationToken
    ) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

        if(root is null) {
            return document;
        }

        var replacement = memberAccess.WithName(
            SyntaxFactory.IdentifierName("FollowWithCycleDetection").WithTriviaFrom(memberAccess.Name));

        return document.WithSyntaxRoot(root.ReplaceNode(memberAccess, replacement));
    }

    /// <summary>
    /// Replaces a bare <c>Follow</c> identifier (imported with <c>using static</c>) with
    /// <c>FollowWithCycleDetection</c>.
    /// </summary>
    /// <param name="document">The document containing the identifier.</param>
    /// <param name="identifier">The unsafe identifier to rewrite.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    private static async Task<Document> ApplyIdentifierFixAsync(
        Document document,
        IdentifierNameSyntax identifier,
        CancellationToken cancellationToken
    ) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

        if(root is null) {
            return document;
        }

        var replacement = identifier.WithIdentifier(
            SyntaxFactory.Identifier("FollowWithCycleDetection").WithTriviaFrom(identifier.Identifier));

        return document.WithSyntaxRoot(root.ReplaceNode(identifier, replacement));
    }
}
