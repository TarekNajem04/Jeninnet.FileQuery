//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tooling.Tests;

/// <summary>
/// Pins <see cref="PatternInspector.Validate"/> (the structural validator) against the shared corpus.
/// </summary>
/// <remarks>
/// The same corpus drives the analyzer tests against the analyzer's validator copy;
/// drift between the two implementations fails both suites. Full-pipeline aggregation
/// semantics of <see cref="PatternInspector.ValidateAll"/> are pinned separately in
/// <see cref="PatternInspectorTests"/>.
/// </remarks>
[TestClass]
public sealed class StructuralCorpusToolingTests {
    /// <summary>
    /// Every corpus vector gets the agreed structural verdict from <see cref="PatternInspector.Validate"/>.
    /// </summary>
    [TestMethod]
    public void Validate_AgreesWithSharedCorpus_OnEveryVector() {
        foreach(var (pattern, isValid) in StructuralPatternCorpus.Vectors) {
            var result = PatternInspector.Validate(pattern);

            if(isValid) {
                result.IsValid.Should().BeTrue(because: $"corpus pattern '{pattern}'");
            } else {
                result.IsValid.Should().BeFalse(because: $"corpus pattern '{pattern}'");
            }
        }
    }
}
