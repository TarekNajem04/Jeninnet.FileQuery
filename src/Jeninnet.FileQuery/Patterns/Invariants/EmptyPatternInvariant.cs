//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Patterns.Invariants;

internal sealed class EmptyPatternInvariant : IPatternInvariant {
    public PatternInvariantPhase Phase => PatternInvariantPhase.Lexical;

    public PatternKind? AppliesTo { get; }

    public PatternInvariantResult Validate(PatternCompilationContext context) =>
        string.IsNullOrWhiteSpace(context.Pattern.Text)
            ? PatternInvariantResult.Fail("Pattern cannot be empty.", 0, 0)
            : PatternInvariantResult.Success;
}
