//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Patterns.Invariants;

/// <summary>
/// Ensures that <c>**</c> tokens are not redundantly repeated within the
/// same segment or in adjacent segments.
/// </summary>
/// <remarks>
/// <para>
/// <strong>What changed (v1.0 fix):</strong> The previous implementation
/// inspected the raw pattern text (<c>context.Pattern.Text</c>) for the
/// substring <c>"***"</c>. This approach had two problems:
/// <list type="bullet">
///   <item>
///     It missed mixed segments such as <c>**a</c>, which tokenize to
///     <c>[RecursiveWildcardToken, LiteralToken("a")]</c> — structurally
///     invalid but undetected by a raw three-star search.
///   </item>
///   <item>
///     It duplicated token-level knowledge at the text level, making the
///     check fragile in the presence of escaping or whitespace.
///   </item>
/// </list>
/// This invariant now operates on <see cref="PatternCompilationContext.Tokens"/>
/// exclusively, consistent with the principle that invariants validate the
/// intermediate representation, not the source text.
/// </para>
/// <para>
/// Adjacent <c>**</c> segments (<c>**/**</c>) are rejected here as well: this invariant is
/// the single owner of both checks (the former redundancy invariant was merged into it,
/// preserving its messages, positions, and registration order).
/// Mixed segments (<c>**a</c>, <c>a**</c>) are caught by
/// <see cref="RecursiveWildcardInSegmentInvariant"/>.
/// </para>
/// </remarks>
internal sealed class RecursiveWildcardIsolationInvariant : IPatternInvariant {
    /// <inheritdoc/>
    public PatternInvariantPhase Phase => PatternInvariantPhase.Semantic;

    /// <inheritdoc/>
    public PatternKind? AppliesTo => null; // applies to all pattern kinds

    /// <inheritdoc/>
    public PatternInvariantResult Validate(PatternCompilationContext context) {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(context.Tokens);

        var previousWasRecursive = false;

        foreach(var segment in context.Tokens) {
            // Rule 1: more than one ** within the same segment.
            if(segment.Count(static token => token is RecursiveWildcardToken) > 1) {
                return CreateFailure(
                    context,
                    "Recursive wildcard (**) must not appear more than once in the same segment.");
            }

            var currentIsRecursive = segment.Count == 1 && segment[0] is RecursiveWildcardToken;

            // Rule 2: adjacent ** segments are redundant.
            if(previousWasRecursive && currentIsRecursive) {
                return CreateFailure(context, "Redundant recursive wildcard (**/**) detected.");
            }

            previousWasRecursive = currentIsRecursive;
        }

        return PatternInvariantResult.Success;
    }

    /// <summary>
    /// Creates a failure anchored at the second <c>**</c> occurrence in the source text.
    /// </summary>
    /// <param name="context">The compilation context.</param>
    /// <param name="message">The failure message.</param>
    /// <returns>The failure result.</returns>
    private static PatternInvariantResult CreateFailure(PatternCompilationContext context, string message) {
        var span = context.Pattern.Text.AsSpan();
        var first = PatternTextPosition.Find(span, "**");
        var second = first is { } start
            ? PatternTextPosition.FindAfter(span, "**", start + 2)
            : (int?)null;
        var segment = second is { } value ? PatternTextPosition.SegmentAt(span, value) : (int?)null;

        return PatternInvariantResult.Fail(message, second, segment);
    }
}
