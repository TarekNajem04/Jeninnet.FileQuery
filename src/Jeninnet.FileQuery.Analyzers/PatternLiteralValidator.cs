//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System;
using System.Text.RegularExpressions;

namespace Jeninnet.FileQuery.Analyzers;

/// <summary>
/// Structural validation rules shared by the analyzer and the code fix.
/// </summary>
/// <remarks>
/// The rules mirror <c>PatternInspector.Validate</c> from the Tooling SDK. They are copied
/// into the analyzer because the analyzer targets <c>netstandard2.0</c> and cannot load a
/// <c>net10.0</c> library in the compiler process.
/// </remarks>
internal static class PatternLiteralValidator {
    /// <summary>The malformation kind for a trailing unescaped backslash.</summary>
    public const string TRAILING_BACKSLASH = "TrailingBackslash";

    /// <summary>The malformation kind for an opening bracket without a closing bracket.</summary>
    public const string MISSING_CLOSING_BRACKET = "MissingClosingBracket";

    /// <summary>The malformation kind for an empty bracket expression.</summary>
    public const string EMPTY_BRACKET = "EmptyBracket";

    /// <summary>The malformation kind for nested brackets.</summary>
    public const string NESTED_BRACKETS = "NestedBrackets";

    /// <summary>The malformation kind for invalid range syntax.</summary>
    public const string INVALID_RANGE = "InvalidRange";

    /// <summary>The malformation kind for a range without a left operand.</summary>
    public const string MISSING_RANGE_OPERAND = "MissingRangeOperand";

    /// <summary>The malformation kind for a nonsensical double-dash sequence.</summary>
    public const string NONSENSE_DASH = "NonsenseDash";

    /// <summary>The malformation kind for an opening brace without a closing brace.</summary>
    public const string UNMATCHED_OPEN_BRACE = "UnmatchedOpenBrace";

    /// <summary>The malformation kind for a closing brace without an opening brace.</summary>
    public const string UNMATCHED_CLOSE_BRACE = "UnmatchedCloseBrace";

    private static readonly Regex _nestedBrackets = new(
        @"\[[^\]]*\[(?!:)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex _invalidRange = new(
        @"\[[^\]]*-\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex _missingRangeOperand = new(
        @"\[\-[A-Za-z]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex _nonsenseDash = new(
        @"\[\-\-",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>
    /// Validates a pattern literal.
    /// </summary>
    /// <param name="pattern">The pattern value.</param>
    /// <returns>The issue, or <see langword="null"/> when the pattern is structurally valid.</returns>
    public static PatternIssue? Validate(string pattern) {
        if(pattern.Length == 0) {
            return null;
        }

        // Regex syntax is exempt, exactly as in the core PatternValidator: braces and
        // brackets are literal regex characters once the r: dialect prefix is present.
        if(pattern.StartsWith("r:", StringComparison.Ordinal)) {
            return null;
        }

        if(EndsWithUnescapedBackslash(pattern)) {
            return new PatternIssue(
                TRAILING_BACKSLASH,
                "the pattern ends with an unescaped backslash.");
        }

        var braceIssue = ValidateBraces(pattern);

        if(braceIssue is not null) {
            return braceIssue;
        }

        var masked = MaskEscapedCharacters(pattern);

        if(masked.IndexOf('[') < 0) {
            return null;
        }

        if(masked.IndexOf(']') < 0) {
            return new PatternIssue(
                MISSING_CLOSING_BRACKET,
                "missing closing bracket ']' for an opening bracket '['.");
        }

        if(masked.IndexOf("[]", System.StringComparison.Ordinal) >= 0) {
            return new PatternIssue(
                EMPTY_BRACKET,
                "empty bracket expression '[]' is not allowed.");
        }

        if(_nestedBrackets.IsMatch(masked)) {
            return new PatternIssue(
                NESTED_BRACKETS,
                "nested brackets are not supported (e.g. '[[a-z]]').");
        }

        if(_invalidRange.IsMatch(masked)) {
            return new PatternIssue(
                INVALID_RANGE,
                "invalid range syntax detected (e.g. '[a-]').");
        }

        if(_missingRangeOperand.IsMatch(masked)) {
            return new PatternIssue(
                MISSING_RANGE_OPERAND,
                "range missing left operand (e.g. '[-z]').");
        }

        if(_nonsenseDash.IsMatch(masked)) {
            return new PatternIssue(
                NONSENSE_DASH,
                "nonsensical double-dash sequence detected (e.g. '[--]').");
        }

        return null;
    }

    /// <summary>
    /// Validates brace pairing outside character classes and escapes, mirroring the
    /// core validator: a closing brace at depth zero, or an unclosed opening brace,
    /// is malformed.
    /// </summary>
    /// <param name="pattern">The pattern text.</param>
    /// <returns>The brace issue, or <see langword="null"/> when braces are balanced.</returns>
    private static PatternIssue? ValidateBraces(string pattern) {
        var depth = 0;
        var i = 0;

        while(i < pattern.Length) {
            var c = pattern[i];

            if(c == '\\') {
                i += 2;
                continue;
            }

            if(c == '[') {
                i = SkipCharacterClass(pattern, i);
                continue;
            }

            if(c == '{') {
                depth++;
            } else if(c == '}') {
                if(depth == 0) {
                    return new PatternIssue(
                        UNMATCHED_CLOSE_BRACE,
                        "closing brace '}' has no matching opening brace '{'.");
                }

                depth--;
            }

            i++;
        }

        return depth > 0
            ? new PatternIssue(
                UNMATCHED_OPEN_BRACE,
                "opening brace '{' has no matching closing brace '}'.")
            : null;
    }

    /// <summary>
    /// Returns the index immediately after a character class that starts at <paramref name="start"/>.
    /// </summary>
    /// <param name="pattern">The pattern text.</param>
    /// <param name="start">The index of the opening bracket.</param>
    /// <returns>The index after the closing bracket, or the pattern length when unterminated.</returns>
    private static int SkipCharacterClass(string pattern, int start) {
        var i = start + 1;

        while(i < pattern.Length) {
            if(pattern[i] == '\\') {
                i += 2;
                continue;
            }

            if(pattern[i] == ']') {
                return i + 1;
            }

            i++;
        }

        return pattern.Length;
    }

    private static bool EndsWithUnescapedBackslash(string pattern) {
        var count = 0;

        for(var i = pattern.Length - 1; i >= 0 && pattern[i] == '\\'; i--) {
            count++;
        }

        return count % 2 != 0;
    }

    private static string MaskEscapedCharacters(string pattern) {
        var chars = pattern.ToCharArray();
        var i = 0;

        while(i < chars.Length) {
            if(chars[i] != '\\') {
                i++;
                continue;
            }

            chars[i] = ' ';

            if(i + 1 < chars.Length) {
                chars[i + 1] = ' ';
                i += 2;
            } else {
                i++;
            }
        }

        return new string(chars);
    }
}

/// <summary>
/// Describes a structural pattern issue.
/// </summary>
/// <param name="kind">The machine-readable malformation kind.</param>
/// <param name="message">The human-readable explanation.</param>
internal sealed class PatternIssue(string kind, string message) {

    /// <summary>
    /// Gets the machine-readable malformation kind.
    /// </summary>
    public string Kind { get; } = kind;

    /// <summary>
    /// Gets the human-readable explanation.
    /// </summary>
    public string Message { get; } = message;
}
