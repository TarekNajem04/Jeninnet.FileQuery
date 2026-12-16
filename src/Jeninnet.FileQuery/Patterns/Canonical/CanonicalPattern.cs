//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Patterns.Canonical;

/// <summary>
/// Represents a normalized, explicit pattern.
/// </summary>
/// <param name="Text">The pattern text.</param>
/// <param name="ExplicitType">The optional explicit type of the pattern.</param>
/// <remarks>
/// This type is obsolete and scheduled for removal in the next major version; the compiler
/// pipeline no longer consumes canonical patterns.
/// </remarks>
// Obsolete until removal in the next major version; tracked in TASK-PH-08 (S1133 suppressed for this declaration).
#pragma warning disable S1133
[Obsolete("CanonicalPattern is obsolete and scheduled for removal in the next major version.")]
#pragma warning restore S1133
// S1133: removal tracked in TASK-PH-08 for the next major version.
public sealed record CanonicalPattern(string Text, PatternKind? ExplicitType);
