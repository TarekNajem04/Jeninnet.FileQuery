//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Matching.Compiled;

/// <summary>
/// Provides static methods for matching file path segments against tokenized
/// pattern segments, supporting wildcards, character classes (including POSIX
/// named classes), and custom comparison options.
/// </summary>
/// <remarks>
/// All methods are static and thread-safe.
/// </remarks>
internal static class SegmentInstructionMatcher {
    /// <summary>
    /// Matches a single path segment (e.g., <c>"helpers.cs"</c>) against a
    /// tokenized pattern segment.
    /// </summary>
    /// <param name="segment">The path segment to match.</param>
    /// <param name="tokens">The tokenized pattern segment.</param>
    /// <param name="cmp">The string comparison mode.</param>
    /// <returns>
    /// <see langword="true"/> if the entire segment matches the token sequence;
    /// otherwise <see langword="false"/>.
    /// </returns>
    public static bool MatchSegment(
        ReadOnlySpan<char> segment,
        IReadOnlyList<IPatternToken> tokens,
        StringComparison cmp
    ) {
        // Iterative wildcard matching with last-star backtracking (the classic greedy
        // algorithm generalized from single characters to tokens). Only one star is ever
        // revised at a time, so pathological patterns degrade polynomially instead of
        // exponentially, and no call-stack depth is consumed. Every non-star token
        // consumes a fixed amount of text at a given position, which is exactly what
        // makes the single-star restart correct.
        var tokenIndex = 0;
        var textIndex = 0;
        var starTokenIndex = -1;
        var starTextIndex = 0;

        while(textIndex < segment.Length) {
            if(tokenIndex < tokens.Count) {
                var token = tokens[tokenIndex];

                if(token is WildcardToken) {
                    starTokenIndex = tokenIndex++;
                    starTextIndex = textIndex;
                    continue;
                }

                if(TryMatchTokenAt(token, segment, textIndex, cmp, out var consumed)) {
                    tokenIndex++;
                    textIndex += consumed;
                    continue;
                }
            }

            if(starTokenIndex >= 0) {
                // Restart just after the last star, advancing it by one character.
                tokenIndex = starTokenIndex + 1;
                textIndex = ++starTextIndex;
                continue;
            }

            return false;
        }

        while(tokenIndex < tokens.Count && tokens[tokenIndex] is WildcardToken) {
            tokenIndex++;
        }

        return tokenIndex == tokens.Count;
    }

    /// <summary>
    /// Tries to match a single non-wildcard token at a text position.
    /// </summary>
    /// <param name="token">The token to match.</param>
    /// <param name="text">The segment text.</param>
    /// <param name="pos">The position to match at.</param>
    /// <param name="cmp">The string comparison mode.</param>
    /// <param name="consumed">The number of characters consumed when the match succeeds.</param>
    /// <returns><see langword="true"/> when the token matches at <paramref name="pos"/>.</returns>
    private static bool TryMatchTokenAt(
        IPatternToken token,
        ReadOnlySpan<char> text,
        int pos,
        StringComparison cmp,
        out int consumed
    ) {
        switch(token) {
            case LiteralToken literal:
                if(pos + literal.Text.Length <= text.Length &&
                    text[pos..].StartsWith(literal.Text.AsSpan(), cmp)) {
                    consumed = literal.Text.Length;
                    return true;
                }

                break;
            case SingleCharToken:
                consumed = 1;
                return true;
            case CharacterClassToken cls:
                var c = text[pos];

                if(!IsSegmentSeparator(c) && CharacterClassMatches(cls.Value, c, cmp)) {
                    consumed = 1;
                    return true;
                }

                break;
        }

        consumed = 0;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsSegmentSeparator(char c) => c == '/' || c == Path.DirectorySeparatorChar;

    /// <summary>
    /// Returns <see langword="true"/> when character <paramref name="c"/>
    /// satisfies the <see cref="CharacterClass"/> definition.
    /// </summary>
    /// <param name="cls">The character class definition.</param>
    /// <param name="c">The character to test.</param>
    /// <param name="cmp">The string comparison mode; ignore-case modes make literals and ranges case-insensitive.</param>
    /// <remarks>
    /// <para>
    /// <strong>Allocation fix:</strong> The previous implementation used
    /// <c>cls.Elements.Any(element => MatchesElement(element, c))</c>.
    /// The lambda captures the local variable <paramref name="c"/>
    /// (a <c>char</c>), which causes the C# compiler to hoist <paramref name="c"/>
    /// into a heap-allocated display class (closure object) on every call.
    /// Replaced with a manual <c>for</c> loop that calls
    /// <see cref="MatchesElement"/> directly — no closure, no LINQ overhead,
    /// and an early <c>break</c> as soon as a matching element is found.
    /// </para>
    /// <para>
    /// POSIX categories such as <c>[:upper:]</c> and <c>[:lower:]</c> keep their
    /// category semantics under ignore-case comparisons; only literals and ranges
    /// are folded.
    /// </para>
    /// </remarks>
    private static bool CharacterClassMatches(CharacterClass cls, char c, StringComparison cmp) {
        var elements = cls.Elements;
        var ignoreCase = IsIgnoreCase(cmp);
        var inSet = false;

        // MANUAL LOOP — eliminates the display-class allocation that
        // Any(element => MatchesElement(element, c)) would create per call.
        for(var i = 0; i < elements.Count; i++) {
            if(MatchesElement(elements[i], c, ignoreCase)) {
                inSet = true;
                break; // short-circuit: no need to evaluate remaining elements
            }
        }

        return cls.IsNegated ? !inSet : inSet;
    }

    /// <summary>
    /// Determines whether a <see cref="StringComparison"/> folds character casing.
    /// </summary>
    /// <param name="cmp">The comparison mode.</param>
    /// <returns><see langword="true"/> for an ignore-case comparison.</returns>
    private static bool IsIgnoreCase(StringComparison cmp) =>
        cmp is StringComparison.OrdinalIgnoreCase
            or StringComparison.InvariantCultureIgnoreCase
            or StringComparison.CurrentCultureIgnoreCase;

    /// <summary>
    /// Pattern-matches a single <see cref="ICharacterClassElement"/> against
    /// character <paramref name="c"/>.
    /// </summary>
    /// <param name="element">The character class element.</param>
    /// <param name="c">The character to test.</param>
    /// <param name="ignoreCase">Whether literals and ranges should fold casing.</param>
    private static bool MatchesElement(ICharacterClassElement element, char c, bool ignoreCase) =>
        element switch {
            CharLiteral literal => MatchesLiteral(literal.Value, c, ignoreCase),
            CharRange range => MatchesRange(range, c, ignoreCase),
            PosixClass posix => MatchesPosixClass(posix.Name, c),
            CharacterClassParseError _ => false, // sentinel; never matches at runtime
            _ => false
        };

    /// <summary>
    /// Matches a literal character, optionally folding casing.
    /// </summary>
    /// <param name="pattern">The literal pattern character.</param>
    /// <param name="c">The input character.</param>
    /// <param name="ignoreCase">Whether to compare case-insensitively.</param>
    private static bool MatchesLiteral(char pattern, char c, bool ignoreCase) =>
        pattern == c ||
        (ignoreCase && char.ToUpperInvariant(pattern) == char.ToUpperInvariant(c));

    /// <summary>
    /// Matches an inclusive range, optionally folding the input character.
    /// </summary>
    /// <param name="range">The inclusive range.</param>
    /// <param name="c">The input character.</param>
    /// <param name="ignoreCase">Whether to test both case variants of <paramref name="c"/>.</param>
    private static bool MatchesRange(CharRange range, char c, bool ignoreCase) =>
        IsInRange(range, c) ||
        (ignoreCase && (IsInRange(range, char.ToUpperInvariant(c)) || IsInRange(range, char.ToLowerInvariant(c))));

    /// <summary>
    /// Tests whether <paramref name="c"/> falls inside an inclusive range.
    /// </summary>
    /// <param name="range">The inclusive range.</param>
    /// <param name="c">The input character.</param>
    private static bool IsInRange(CharRange range, char c) => c >= range.Start && c <= range.End;

    /// <summary>
    /// Evaluates whether <paramref name="c"/> belongs to the POSIX named class
    /// <paramref name="name"/>.
    /// </summary>
    /// <param name="name">The name of the POSIX class.</param>
    /// <param name="c">The character to test.</param>
    /// <remarks>
    /// Unknown POSIX class names return <see langword="false"/> (safe default).
    /// </remarks>
    private static bool MatchesPosixClass(string name, char c) =>
        name switch {
            "digit" => char.IsDigit(c),
            "alpha" => char.IsLetter(c),
            "alnum" => char.IsLetterOrDigit(c),
            "space" => char.IsWhiteSpace(c),
            "blank" => c is ' ' or '\t',
            "upper" => char.IsUpper(c),
            "lower" => char.IsLower(c),
            "print" => !char.IsControl(c),
            "graph" => !char.IsControl(c) && c != ' ',
            "punct" => char.IsPunctuation(c) || char.IsSymbol(c),
            "cntrl" => char.IsControl(c),
            "xdigit" => Uri.IsHexDigit(c),
            _ => false
        };
}
