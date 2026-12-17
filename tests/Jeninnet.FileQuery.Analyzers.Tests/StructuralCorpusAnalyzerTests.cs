//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Analyzers.Tests;

/// <summary>
/// Pins the analyzer's structural validator against the shared corpus.
/// </summary>
/// <remarks>
/// The same corpus drives the Tooling tests against the core validator; drift between
/// the analyzer copy and the core rules fails both suites.
/// </remarks>
[TestClass]
public sealed class StructuralCorpusAnalyzerTests {
    /// <summary>
    /// Every corpus vector gets the agreed verdict from <see cref="PatternLiteralValidator"/>.
    /// </summary>
    [TestMethod]
    public void Validator_AgreesWithSharedCorpus_OnEveryVector() {
        foreach(var (pattern, isValid) in StructuralPatternCorpus.Vectors) {
            var issue = PatternLiteralValidator.Validate(pattern);

            if(isValid) {
                (issue is null).Should().BeTrue(because: $"corpus pattern '{pattern}'");
            } else {
                (issue is null).Should().BeFalse(because: $"corpus pattern '{pattern}'");
            }
        }
    }
}
