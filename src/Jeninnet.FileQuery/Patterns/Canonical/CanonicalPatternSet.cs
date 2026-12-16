//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Patterns.Canonical;

/// <summary>
/// Represents the fully canonicalized pattern input.
/// </summary>
/// <remarks>
/// This is the only input accepted by the classifier.
/// This type is obsolete and scheduled for removal in the next major version; the compiler
/// pipeline no longer consumes canonical patterns.
/// </remarks>
// Obsolete until removal in the next major version; tracked in TASK-PH-08 (S1133 suppressed for this declaration).
#pragma warning disable S1133
[Obsolete("CanonicalPatternSet is obsolete and scheduled for removal in the next major version.")]
#pragma warning restore S1133
// S1133: removal tracked in TASK-PH-08 for the next major version.
public sealed record CanonicalPatternSet {
    /// <summary>
    /// Gets the list of canonical patterns.
    /// </summary>
    public IReadOnlyList<CanonicalPattern> Patterns { get; init; } = [];
}
