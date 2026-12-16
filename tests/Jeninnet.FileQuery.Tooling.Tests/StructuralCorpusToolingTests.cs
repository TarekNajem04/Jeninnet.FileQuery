//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tooling.Tests;

/// <summary>
/// Pins <see cref="PatternInspector.Validate"/> against the shared corpus.
/// </summary>
/// <remarks>
/// The same corpus drives the analyzer tests against the analyzer's validator copy;
/// drift between the two implementations fails both suites.
/// </remarks>
[TestClass]
public sealed class StructuralCorpusToolingTests {
    /// <summary>
    /// Every corpus vector gets the agreed verdict from <see cref="PatternInspector.ValidateAll"/>.
    /// </summary>
    [TestMethod]
    public void ValidateAll_AgreesWithSharedCorpus_OnEveryVector() {
        var results = PatternInspector.ValidateAll(StructuralPatternCorpus.Patterns);

        results.Should().HaveCount(StructuralPatternCorpus.Vectors.Count);

        for(var i = 0; i < StructuralPatternCorpus.Vectors.Count; i++) {
            var (pattern, isValid) = StructuralPatternCorpus.Vectors[i];

            if(isValid) {
                results[i].IsValid.Should().BeTrue(because: $"corpus pattern '{pattern}'");
            } else {
                results[i].IsValid.Should().BeFalse(because: $"corpus pattern '{pattern}'");
            }
        }
    }
}
