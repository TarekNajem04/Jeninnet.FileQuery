//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Patterns.Compilation;

/// <summary>
/// Tests aggregated pipeline validation: every failure is collected in one pass.
/// </summary>
[TestClass]
public sealed class PatternPipelineValidateAllTests {
    /// <summary>
    /// Multiple invalid patterns produce one error each, in input order, with positions.
    /// </summary>
    [TestMethod]
    public void ValidateAll_CollectsEveryFailure_WithPositions() {
        var pipeline = PatternPipeline.CreateDefault();
        var set = new ClassifiedPatternSet {
            Patterns = [
                new ClassifiedPattern("*.cs", PatternKind.Glob, 0),
                new ClassifiedPattern("**a", PatternKind.Glob, 1),
                new ClassifiedPattern("**/**", PatternKind.GitIgnore, 2),
                new ClassifiedPattern("[a-", PatternKind.Glob, 3),
            ]
        };

        var errors = pipeline.ValidateAll(set);

        errors.Should().HaveCount(3);
        errors[0].Position.HasValue.Should().BeTrue();
        errors[0].Message.Should().Contain("**");
    }

    /// <summary>
    /// A fully valid set produces no errors.
    /// </summary>
    [TestMethod]
    public void ValidateAll_ValidSet_ReturnsEmpty() {
        var pipeline = PatternPipeline.CreateDefault();
        var set = new ClassifiedPatternSet {
            Patterns = [
                new ClassifiedPattern("*.cs", PatternKind.Glob, 0),
                new ClassifiedPattern("!bin/", PatternKind.GitIgnore, 1),
            ]
        };

        pipeline.ValidateAll(set).Should().BeEmpty();
    }

    /// <summary>
    /// Failures are collected across dialects, including a malformed regex.
    /// </summary>
    [TestMethod]
    public void ValidateAll_MixedDialects_CollectsAcrossKinds() {
        var pipeline = PatternPipeline.CreateDefault();
        var set = new ClassifiedPatternSet {
            Patterns = [
                new ClassifiedPattern("r:([", PatternKind.Regex, 0),
                new ClassifiedPattern("**a", PatternKind.Glob, 1),
            ]
        };

        var errors = pipeline.ValidateAll(set);

        errors.Should().HaveCount(2);
    }

    /// <summary>
    /// A null set is rejected.
    /// </summary>
    [TestMethod]
    public void ValidateAll_NullSet_ThrowsArgumentNullException() =>
        FluentActions.Invoking(() => PatternPipeline.CreateDefault().ValidateAll(null!))
                     .Should().ThrowExactly<ArgumentNullException>();

    /// <summary>
    /// An empty set produces no errors.
    /// </summary>
    [TestMethod]
    public void ValidateAll_EmptySet_ReturnsEmpty() {
        var pipeline = PatternPipeline.CreateDefault();
        var set = new ClassifiedPatternSet { Patterns = [] };

        pipeline.ValidateAll(set).Should().BeEmpty();
    }

    /// <summary>
    /// A failing brace expansion contributes its own collected error.
    /// </summary>
    [TestMethod]
    public void ValidateAll_BraceExpansionFailure_IsCollected() {
        var pipeline = PatternPipeline.CreateDefault();
        var set = new ClassifiedPatternSet {
            Patterns = [new ClassifiedPattern("{**a,*.cs}", PatternKind.Glob, 0)]
        };

        var errors = pipeline.ValidateAll(set);

        errors.Should().HaveCount(1);
    }

    /// <summary>
    /// Compiling the same set still fails fast on the first invalid pattern.
    /// </summary>
    [TestMethod]
    public void Compile_StillThrows_OnFirstInvalidPattern() {
        var pipeline = PatternPipeline.CreateDefault();
        var set = new ClassifiedPatternSet {
            Patterns = [
                new ClassifiedPattern("**a", PatternKind.Glob, 0),
                new ClassifiedPattern("[a-", PatternKind.Glob, 1),
            ]
        };

        FluentActions.Invoking(() => pipeline.Compile(set)).Should().ThrowExactly<PatternException>();
    }
}
