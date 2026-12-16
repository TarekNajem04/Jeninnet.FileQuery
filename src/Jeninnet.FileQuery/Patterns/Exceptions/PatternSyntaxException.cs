//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
#pragma warning disable RCS1194
namespace Jeninnet.FileQuery.Patterns.Exceptions;

/// <summary>
/// Represents a syntax error in a pattern string. Obsolete and scheduled for removal in the
/// next major version; <see cref="PatternException"/> is thrown by the compiler instead.
/// </summary>
// Obsolete until removal in the next major version; tracked in TASK-PH-08 (S1133 suppressed for this declaration).
#pragma warning disable S1133
[Obsolete("PatternSyntaxException is obsolete and scheduled for removal in the next major version; use PatternException.")]
#pragma warning restore S1133
// S1133: removal tracked in TASK-PH-08 for the next major version.
public sealed class PatternSyntaxException : PatternException {
    /// <summary>The original pattern text that caused the error.</summary>
    public string Pattern { get; }

    /// <summary>
    /// Initializes a new instance with the offending pattern and a message.
    /// </summary>
    /// <param name="pattern">The offending pattern text.</param>
    /// <param name="message">The error message.</param>
    public PatternSyntaxException(string pattern, string message)
        : base(message) => Pattern = pattern;

    /// <summary>
    /// Initializes a new instance with the offending pattern, a message, and an inner exception.
    /// </summary>
    /// <param name="pattern">The offending pattern text.</param>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    public PatternSyntaxException(string pattern, string message, Exception innerException)
        : base(message, innerException) => Pattern = pattern;
}
