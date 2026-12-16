//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Patterns.Compilation;

/// <summary>
/// Dependency-injectable, phase-driven pattern compilation pipeline.
/// </summary>
/// <remarks>
/// <para>
/// The pipeline runs in three phases:
/// <list type="number">
///   <item>
///     <strong>Lexical</strong> — validates the raw pattern text before any
///     scanning occurs. Example: control characters, invalid regex syntax.
///   </item>
///   <item>
///     <strong>Structural</strong> — validates the token stream produced by
///     <see cref="PatternScanner"/>. Example: malformed character classes,
///     parent traversal (<c>..</c>), empty segments.
///   </item>
///   <item>
///     <strong>Semantic</strong> — applies dialect-specific transforms and
///     validates cross-token meaning. Example: inserting the implicit
///     <c>**</c> segment for unanchored GitIgnore patterns.
///   </item>
/// </list>
/// </para>
/// </remarks>
internal sealed class PatternPipeline {
    private readonly PatternInvariantRegistry _invariants;
    private readonly IPatternCompilerRegistry _compilers;

    internal PatternPipeline(
        PatternInvariantRegistry invariants,
        IPatternCompilerRegistry compilers
    ) {
        _invariants = invariants ?? throw new ArgumentNullException(nameof(invariants));
        _compilers = compilers ?? throw new ArgumentNullException(nameof(compilers));
    }

    // ------------------------------------------------------------------
    // Compile single pattern
    // ------------------------------------------------------------------

    /// <summary>
    /// Compiles a single classified pattern through the full pipeline.
    /// </summary>
    /// <param name="pattern">The classified pattern to compile.</param>
    /// <exception cref="PatternException">Thrown when the pattern is invalid.</exception>
    public ICompiledPattern Compile(ClassifiedPattern pattern) {
        ArgumentNullException.ThrowIfNull(pattern);

        // Typed regex patterns do not need the "r:" prefix at the call site; normalize
        // here so UsingRegex()/Where(PatternKind.Regex, ...) cannot silently produce a no-op.
        // Trim first: the scanner trims raw pattern text, so prefixing untrimmed text
        // would leave leading/trailing spaces inside the actual regex expression.
        if(pattern.Type is PatternKind.Regex) {
            var regexText = pattern.Text.Trim();
            pattern = pattern with {
                Text = regexText.StartsWith("r:", StringComparison.Ordinal)
                    ? regexText
                    : "r:" + regexText
            };
        }

        if(pattern.Type is PatternKind.Unknown) {
            var (_, error, position, segment) = PatternValidator.Validate(pattern.Text.AsSpan());
            var message = error is not null
                ? $"Invalid pattern '{pattern.Text}': {error}"
                : $"Pattern '{pattern.Text}' could not be classified.";

            throw new PatternException(message, position, segment);
        }

        var context = new PatternCompilationContext(pattern);
        var syntax = PatternSyntaxProfile.GetProfileForPatternType(pattern.Type);

        // Phase 1 — Lexical invariants (raw text, before scanning).
        _invariants.ValidateLexical(context);

        // Phase 2 — Scan (lex + structural parse).
        PatternScanner.Scan(context, syntax);

        // Phase 3 — Structural invariants (token stream).
        _invariants.ValidateStructural(context);

        // Phase 4 — Semantic invariants (dialect transforms + cross-token validation).
        _invariants.ValidateSemantic(context);

        // Phase 5 — Compile tokens to compiled pattern.
        var compilerResult = _compilers.GetCompiler(pattern.Type);
        if(!compilerResult.IsSuccess) {
            throw new PatternException(compilerResult.Error!);
        }

        return compilerResult.Value.Compile(context);
    }

    // ------------------------------------------------------------------
    // Compile pattern set
    // ------------------------------------------------------------------

    /// <summary>
    /// Compiles all patterns in <paramref name="set"/> and returns an ordered
    /// compiled set.
    /// </summary>
    /// <param name="set">The classified pattern set.</param>
    public ICompiledPatternSet Compile(ClassifiedPatternSet set) {
        ArgumentNullException.ThrowIfNull(set);

        if(set.Patterns.Count == 0) {
            return CompiledPatternSet.Empty;
        }

        var compiled = new List<ICompiledPattern>(set.Patterns.Count);

        foreach(var pattern in set.Patterns) {
            if(pattern.Type is PatternKind.Regex) {
                compiled.Add(Compile(pattern));
                continue;
            }

            var expansions = BraceExpander.Expand(pattern.Text);

            if(expansions.Count == 1 && string.Equals(expansions[0], pattern.Text, StringComparison.Ordinal)) {
                compiled.Add(Compile(pattern));
                continue;
            }

            foreach(var expansion in expansions) {
                compiled.Add(Compile(new ClassifiedPattern(expansion, pattern.Type, pattern.SourceIndex)));
            }
        }

        return new CompiledPatternSet(compiled);
    }

    /// <summary>
    /// Validates every pattern in <paramref name="set"/> through the full pipeline without
    /// executing a query, collecting one <see cref="PatternException"/> per failure instead
    /// of stopping at the first.
    /// </summary>
    /// <remarks>
    /// Brace expansion is applied exactly as in <see cref="Compile(ClassifiedPatternSet)"/>;
    /// an expansion that fails contributes its own error. Execution semantics are unchanged:
    /// compiling the set still throws on the first invalid pattern.
    /// </remarks>
    /// <param name="set">The classified pattern set to validate.</param>
    /// <returns>Every validation failure, in input order; empty when all patterns are valid.</returns>
    public IReadOnlyList<PatternException> ValidateAll(ClassifiedPatternSet set) {
        ArgumentNullException.ThrowIfNull(set);

        var errors = new List<PatternException>();

        foreach(var pattern in set.Patterns) {
            try {
                if(pattern.Type is PatternKind.Regex) {
                    Compile(pattern);
                    continue;
                }

                var expansions = BraceExpander.Expand(pattern.Text);

                if(expansions.Count == 1 && string.Equals(expansions[0], pattern.Text, StringComparison.Ordinal)) {
                    Compile(pattern);
                    continue;
                }

                foreach(var expansion in expansions) {
                    try {
                        Compile(new ClassifiedPattern(expansion, pattern.Type, pattern.SourceIndex));
                    }
                    catch(PatternException exception) {
                        errors.Add(exception);
                    }
                }
            }
            catch(PatternException exception) {
                errors.Add(exception);
            }
        }

        return errors;
    }

    // ------------------------------------------------------------------
    // Default pipeline wiring
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates the default pipeline with the standard invariant and compiler sets.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <strong>Invariant changes from the previous wiring:</strong>
    /// <list type="bullet">
    ///   <item>
    ///     <see cref="GitIgnoreImplicitRecursiveInvariant"/>
    ///     replaces both, handling all non-root-anchored GitIgnore patterns in
    ///     one place at the correct (Semantic) phase.
    ///   </item>
    ///   <item>
    ///     <see cref="RecursiveWildcardIsolationInvariant"/> now
    ///     inspects tokens instead of the raw pattern text.
    ///   </item>
    ///   <item>
    ///     <see cref="RecursiveWildcardInSegmentInvariant"/> is new —
    ///     catches mixed segments such as <c>**a</c> for all pattern kinds.
    ///   </item>
    ///   <item>
    ///     <see cref="RegexSyntaxInvariant"/> now strips the
    ///     <c>r:</c> prefix before compiling the expression.
    ///   </item>
    ///   <item>
    ///     <see cref="GitIgnorePatternInvariant"/> now also
    ///     rejects a bare <c>"/"</c> (root-anchored with empty body).
    ///   </item>
    /// </list>
    /// </para>
    /// </remarks>
    public static PatternPipeline CreateDefault() =>
        new(PatternInvariantRegistry.CreateDefault(), new PatternCompilerRegistry());
}
