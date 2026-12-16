//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.Text;
using Jeninnet.FileQuery.Enums;
using Jeninnet.FileQuery.Matching;
using Jeninnet.FileQuery.Patterns.Analysis;
using Jeninnet.FileQuery.Patterns.Classification;
using Jeninnet.FileQuery.Patterns.Compilation;
using Jeninnet.FileQuery.Patterns.Exceptions;
using Jeninnet.FileQuery.Patterns.Syntax;
using Jeninnet.FileQuery.Patterns.Syntax.CharacterClasses;
using Jeninnet.FileQuery.Patterns.Tokenization;
using Jeninnet.FileQuery.Patterns.Validation;

namespace Jeninnet.FileQuery.Tooling;

/// <summary>
/// Inspects patterns without executing a query: classification, structural validation, and tokenization.
/// </summary>
/// <remarks>
/// <para>
/// This is the supported surface for build-tool authors (MSBuild tasks, linters, IDE plugins).
/// It is a stable facade over the engine's internal pipeline, so the internals can evolve without
/// breaking consumers. The returned models contain only SDK-defined types.
/// </para>
/// <para>
/// Inspection is read-only and never matches files. Use the engine itself when you need to query a
/// filesystem.
/// </para>
/// </remarks>
public static class PatternInspector {
    /// <summary>
    /// Classifies a raw pattern into a dialect.
    /// </summary>
    /// <param name="pattern">The pattern text.</param>
    /// <returns>
    /// <see cref="PatternKind.GitIgnore"/>, <see cref="PatternKind.Glob"/>,
    /// <see cref="PatternKind.Regex"/>, or <see cref="PatternKind.Unknown"/> when the pattern is malformed.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pattern"/> is <see langword="null"/>.</exception>
    public static PatternKind Classify(string pattern) {
        ArgumentNullException.ThrowIfNull(pattern);
        return PatternClassifier.Classify(pattern);
    }

    /// <summary>
    /// Validates the structural syntax of a raw pattern.
    /// </summary>
    /// <param name="pattern">The pattern text.</param>
    /// <returns>The validation result, including the error message when the pattern is malformed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pattern"/> is <see langword="null"/>.</exception>
    public static PatternValidation Validate(string pattern) {
        ArgumentNullException.ThrowIfNull(pattern);

        var (isMalformed, error, position, segment) = PatternValidator.Validate(pattern.AsSpan());
        return new PatternValidation(!isMalformed, error, position, segment);
    }

    /// <summary>
    /// Validates several raw patterns through the full compilation pipeline, preserving input order.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="Validate(string)"/> (structural only), each entry is also compiled with
    /// automatic dialect classification, so invariant and compiler failures (for example a
    /// misplaced <c>**</c> or a malformed regex) are reported here — the same verdicts the engine,
    /// <c>doctor</c>, and the MSBuild validation task produce. The result list aligns
    /// index-for-index with <paramref name="patterns"/>, so callers can map failures back to their
    /// sources (for example MSBuild items) in one pass.
    /// </remarks>
    /// <param name="patterns">The pattern texts to validate.</param>
    /// <returns>One validation result per input pattern, in input order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="patterns"/> or an element is <see langword="null"/>.</exception>
    public static IReadOnlyList<PatternValidation> ValidateAll(IEnumerable<string> patterns) {
        ArgumentNullException.ThrowIfNull(patterns);

        var results = new List<PatternValidation>();

        foreach(var pattern in patterns) {
            var structural = Validate(pattern);

            if(!structural.IsValid) {
                results.Add(structural);
                continue;
            }

            try {
                _ = FileQueryPatternSet.Compile([pattern]);
                results.Add(structural);
            }
            catch(PatternException exception) {
                results.Add(new PatternValidation(false, exception.Message, exception.Position, exception.Segment));
            }
        }

        return results;
    }

    /// <summary>
    /// Inspects a pattern using its automatically classified dialect.
    /// </summary>
    /// <param name="pattern">The pattern text.</param>
    /// <returns>The full inspection.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pattern"/> is <see langword="null"/>.</exception>
    public static PatternInspection Inspect(string pattern) {
        ArgumentNullException.ThrowIfNull(pattern);
        return InspectCore(pattern, PatternClassifier.Classify(pattern));
    }

    /// <summary>
    /// Inspects a pattern as a specific dialect, bypassing automatic classification.
    /// </summary>
    /// <param name="pattern">The pattern text.</param>
    /// <param name="kind">The dialect to apply. Must not be <see cref="PatternKind.Unknown"/>.</param>
    /// <returns>The full inspection, with <see cref="PatternInspection.Kind"/> set to <paramref name="kind"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pattern"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="kind"/> is <see cref="PatternKind.Unknown"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="kind"/> is not a defined value.</exception>
    /// <remarks>
    /// A regex dialect accepts the expression with or without the <c>r:</c> prefix; the inspector
    /// adds the prefix before tokenization so the reported tokens match compiler behavior. The
    /// command-line tool does the same for <c>--regex</c> input.
    /// </remarks>
    public static PatternInspection Inspect(string pattern, PatternKind kind) {
        ArgumentNullException.ThrowIfNull(pattern);

        if(kind is PatternKind.Unknown) {
            throw new ArgumentException(
                "The pattern kind must be GitIgnore, Glob, or Regex.",
                nameof(kind));
        }

        if(!Enum.IsDefined(kind)) {
            throw new ArgumentOutOfRangeException(
                nameof(kind),
                kind,
                "Unknown pattern kind.");
        }

        return InspectCore(pattern, kind);
    }

    /// <summary>
    /// Shared inspection pipeline.
    /// </summary>
    /// <param name="pattern">The pattern text.</param>
    /// <param name="kind">The dialect used for tokenization.</param>
    /// <returns>The full inspection.</returns>
    private static PatternInspection InspectCore(string pattern, PatternKind kind) {
        var validation = Validate(pattern);
        var analysis = new PatternAnalyzer().Analyze(pattern.AsSpan());

        var profile = kind is PatternKind.Unknown
            ? PatternSyntaxProfile.Default
            : PatternSyntaxProfile.GetProfileForPatternType(kind);

        // Mirror the compiler: a type-pinned Regex pattern does not need the "r:"
        // prefix at the call site. Inspect the effective text so tooling sees the
        // same tokens the matcher will use.
        var regexText = kind is PatternKind.Regex ? pattern.Trim() : pattern;
        var effectivePattern = kind is PatternKind.Regex &&
            !regexText.StartsWith("r:", StringComparison.Ordinal)
            ? "r:" + regexText
            : regexText;

        var context = new PatternCompilationContext(new ClassifiedPattern(effectivePattern, kind));
        PatternScanner.Scan(context, profile);

        var state = context.State;
        var segments = effectivePattern.Trim().Length == 0 ? [] : MapSegments(context.Tokens);

        return new PatternInspection(
            Pattern: pattern,
            Kind: kind,
            IsRegex: kind is PatternKind.Regex || analysis.IsRegex,
            IsNegated: state.IsNegated,
            IsRootAnchored: state.IsRootAnchored,
            IsDirectoryOnly: state.IsDirectoryOnly,
            HasGitIgnoreSyntax: analysis.HasGitIgnoreSyntax,
            HasWildcard: analysis.HasWildcard,
            HasRecursiveWildcard: analysis.HasRecursiveWildcard,
            HasCharacterClass: analysis.HasBracket,
            HasEscapedCharacters: analysis.HasEscapedCharacters,
            HasBraceAlternation: analysis.HasBraceAlternation,
            SegmentCount: analysis.SegmentCount,
            Validation: validation,
            Segments: segments);
    }

    /// <summary>
    /// Maps the tokenizer's segment lists to SDK models.
    /// </summary>
    /// <param name="tokens">The tokenized segments.</param>
    /// <returns>The mapped segments.</returns>
    private static List<PatternSegmentInfo> MapSegments(List<List<IPatternToken>>? tokens) {
        if(tokens is null || tokens.Count == 0) {
            return [];
        }

        var segments = new List<PatternSegmentInfo>(tokens.Count);

        foreach(var segment in tokens) {
            var mapped = new List<PatternTokenInfo>(segment.Count);

            foreach(var token in segment) {
                mapped.Add(MapToken(token));
            }

            segments.Add(new PatternSegmentInfo(mapped));
        }

        return segments;
    }

    /// <summary>
    /// Maps one internal token to its SDK representation.
    /// </summary>
    /// <param name="token">The internal token.</param>
    /// <returns>The SDK token.</returns>
    private static PatternTokenInfo MapToken(IPatternToken token) => token switch {
        LiteralToken literal => new PatternTokenInfo(PatternTokenKind.Literal, literal.Text),
        WildcardToken => new PatternTokenInfo(PatternTokenKind.Wildcard, "*"),
        RecursiveWildcardToken => new PatternTokenInfo(PatternTokenKind.RecursiveWildcard, "**"),
        SingleCharToken => new PatternTokenInfo(PatternTokenKind.SingleCharacterWildcard, "?"),
        CharacterClassToken characterClass => new PatternTokenInfo(
            PatternTokenKind.CharacterClass,
            FormatCharacterClass(characterClass.Value)),
        RegularExpressionToken regex => new PatternTokenInfo(PatternTokenKind.RegularExpression, regex.Pattern),
        EscapeToken escape => new PatternTokenInfo(PatternTokenKind.EscapedCharacter, escape.Escaped.ToString()),
        _ => new PatternTokenInfo(PatternTokenKind.Unknown, token.ToString() ?? string.Empty)
    };

    /// <summary>
    /// Renders a parsed character class back to bracket syntax.
    /// </summary>
    /// <param name="characterClass">The parsed character class.</param>
    /// <returns>The rendered expression.</returns>
    private static string FormatCharacterClass(CharacterClass characterClass) {
        var builder = new StringBuilder("[");

        if(characterClass.IsNegated) {
            builder.Append('!');
        }

        foreach(var element in characterClass.Elements) {
            switch(element) {
                case CharLiteral literal:
                    builder.Append(literal.Value);
                    break;
                case CharRange range:
                    builder.Append(range.Start).Append('-').Append(range.End);
                    break;
                case PosixClass posix:
                    builder.Append("[:").Append(posix.Name).Append(":]");
                    break;
                case CharacterClassParseError parseError:
                    builder.Append("<invalid:").Append(parseError.Message).Append('>');
                    break;
            }
        }

        return builder.Append(']').ToString();
    }
}
