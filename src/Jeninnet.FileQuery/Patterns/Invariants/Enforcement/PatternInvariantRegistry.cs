//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Patterns.Invariants.Enforcement;

/// <summary>
/// Executes pattern invariants grouped by compilation phase.
/// </summary>
internal sealed class PatternInvariantRegistry {
    private readonly IPatternInvariant[] _lexical;
    private readonly IPatternInvariant[] _structural;
    private readonly IPatternInvariant[] _semantic;

    public PatternInvariantRegistry(IEnumerable<IPatternInvariant> invariants) {
        var grouped = invariants.GroupBy(static i => i.Phase);

        _lexical = grouped.FirstOrDefault(static g => g.Key == PatternInvariantPhase.Lexical)?.ToArray() ?? [];
        _structural = grouped.FirstOrDefault(static g => g.Key == PatternInvariantPhase.Structural)?.ToArray() ?? [];
        _semantic = grouped.FirstOrDefault(static g => g.Key == PatternInvariantPhase.Semantic)?.ToArray() ?? [];
    }

    /// <summary>
    /// Creates the default registry with the standard invariant set for every phase.
    /// </summary>
    /// <returns>The default invariant registry.</returns>
    public static PatternInvariantRegistry CreateDefault() => new([

        // ---- Lexical phase ----
        new LiteralNormalizationInvariant(),
        new RegexSyntaxInvariant(),             // fixed: strips r: prefix
        new EmptyPatternInvariant(),
        new GlobPathSeparatorInvariant(),        // rejects Windows-style path separators

        // ---- Structural phase ----
        new CharacterClassRangeInvariant(),
        new CharacterClassStructureInvariant(),
        new CurrentDirectoryInvariant(),
        new ParentTraversalInvariant(),
        new RecursiveWildcardInSegmentInvariant(), // new: catches **a, a**
        new RecursiveWildcardIsolationInvariant(), // token-based; also rejects adjacent **/**

        // ---- Semantic phase ----
        // GitIgnoreImplicitRecursiveInvariant replaces both:
        //   - the removed PatternScanner.ApplyImplicitRecursiveWildcard
        //   - the removed GitIgnoreNegationImplicitRecursiveInvariant
        new GitIgnoreImplicitRecursiveInvariant(),
        new GitIgnorePatternInvariant(),
        new GlobPatternInvariant(),
    ]);

    public void ValidateLexical(PatternCompilationContext context) => Validate(_lexical, context);

    public void ValidateStructural(PatternCompilationContext context) => Validate(_structural, context);

    public void ValidateSemantic(PatternCompilationContext context) => Validate(_semantic, context);

    private static void Validate(IPatternInvariant[] invariants, PatternCompilationContext context) {
        foreach(var invariant in invariants) {
            if(!AppliesTo(invariant, context)) {
                continue;
            }

            var result = invariant.Validate(context);
            if(!result.IsSuccess) {
                throw new PatternException(result.Message!, result.Position, result.Segment);
            }
        }
    }

    private static bool AppliesTo(IPatternInvariant invariant, PatternCompilationContext context) =>
        invariant.AppliesTo is null ||
        invariant.AppliesTo == context.Pattern.Type;
}
