//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Patterns.Syntax;

/// <summary>
/// Specifies the types of tokens that can appear in a pattern expression, such as those used for file path or string
/// matching.
/// </summary>
/// <remarks>
/// Use this enumeration to identify and process different pattern elements, including literals, wildcards, character sets, and regular expressions.
/// The specific meaning of each token type depends on the pattern syntax supported by the consuming API.
/// </remarks>
/// <remarks>
/// This enumeration is obsolete and scheduled for removal in the next major version; the
/// compiler pipeline works directly with token types (<see cref="IPatternToken"/>).
/// </remarks>
// Obsolete until removal in the next major version; tracked in TASK-PH-08 (S1133 suppressed for this declaration).
#pragma warning disable S1133
[Obsolete("TokenKind is obsolete and scheduled for removal in the next major version.")]
#pragma warning restore S1133
// S1133: removal tracked in TASK-PH-08 for the next major version.
public enum TokenKind {
    /// <summary>
    /// Represents a constant value in an expression or syntax tree.
    /// </summary>
    Literal = 0,

    /// <summary>
    /// Represents a wildcard pattern that can be used to match multiple values or strings according to specific matching rules.
    /// </summary>
    /// <remarks>
    /// Use this type to define patterns that match a range of values, such as file names or identifiers, where exact matches are not required.
    /// The specific matching behavior depends on the implementation and may support characters like '*'.
    /// </remarks>
    Wildcard = 1,           // *

    /// <summary>
    /// Indicates whether the operation or process should be performed recursively.
    /// </summary>
    RecursiveWildcard = 2,  // **

    /// <summary>
    /// Represents a value that encapsulates a single character.
    /// </summary>
    SingleChar = 3,         // ?

    /// <summary>
    /// Represents a set of characters used for encoding or validation operations.
    /// </summary>
    CharacterSet = 4,       // [a-z]

    /// <summary>
    /// Represents a regular expression pattern used for matching and validating text.
    /// </summary>
    RegularExpression = 5,  // r:regex

    /// <summary>
    /// Represents a directory separator (e.g. forward slash or backslash).
    /// </summary>
    DirectorySeparator = 6,  // / or \

    /// <summary>
    /// Represents a segment separator character.
    /// </summary>
    Separator = 7,         // /

    /// <summary>
    /// Represents an escape character prefix.
    /// </summary>
    Escape = 8,

    /// <summary>
    /// Represents the starting bracket of a character class range.
    /// </summary>
    RangeStart = 9,        // [

    /// <summary>
    /// Represents the ending bracket of a character class range.
    /// </summary>
    RangeEnd = 10,          // ]

    /// <summary>
    /// Represents a pattern negation character (e.g. <c>!</c>).
    /// </summary>
    Negation = 11,          // !

    /// <summary>
    /// Represents a pattern comment symbol (e.g. <c>#</c>).
    /// </summary>
    Comment = 12,           // #
}
