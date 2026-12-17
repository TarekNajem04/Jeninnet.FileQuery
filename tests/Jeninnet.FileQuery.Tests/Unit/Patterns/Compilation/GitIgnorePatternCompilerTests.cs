//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Unit.Patterns.Compilation;

/// <summary>
/// Tests for GitIgnorePatternCompilerTests.
/// </summary>
[TestClass]
public class GitIgnorePatternCompilerTests {
    /// <summary>
    /// Verifies that Should SetIsNegated When NegatedPatternCompiled.
    /// </summary>
    [TestMethod]
    public void Should_SetIsNegated_When_NegatedPatternCompiled() {
        var compiledPatternSets = CompiledPatternFactory.Compile(PatternKind.GitIgnore, "!bin/");

        compiledPatternSets.Should().HaveCount(1, "because we compiled a single pattern string");
        var compiledPattern = compiledPatternSets[0];

        compiledPattern.IsNegated.Should().BeTrue();
        compiledPattern.DirectoryOnly.Should().BeTrue();
        /*
         * 1- [! + end with /] if(negated && directoryOnly) Prduce segments:
         * [RecursiveWildcard(**)] // PatternToken[] { new RecursiveWildcardToken() }
         * 2- bin produce segments:
         * [Literal(bin)] // PatternToken[] { new LiteralToken() }
         */
        compiledPattern.Segments.Should().HaveCount(2);
    }

    /// <summary>
    /// Verifies that Should ProduceSegments When AnchoredPatternCompiled.
    /// </summary>
    [TestMethod]
    public void Should_ProduceSegments_When_AnchoredPatternCompiled() {
        var compiledPatternSets = CompiledPatternFactory.Compile(PatternKind.GitIgnore, "/obj/**/*.tmp");

        compiledPatternSets.Should().HaveCount(1, "because we compiled a single pattern string");
        var compiledPattern = compiledPatternSets[0];
        compiledPattern.IsNegated.Should().BeFalse();
        compiledPattern.DirectoryOnly.Should().BeFalse();
        // Should produce the segments: "obj", "**", "*.tmp"
        compiledPattern.Segments.Should().HaveCount(3);
    }

    /// <summary>
    /// Verifies that Should ProduceRecursiveToken When DoubleStarCompiled.
    /// </summary>
    [TestMethod]
    public void Should_ProduceRecursiveToken_When_DoubleStarCompiled() {
        var compiledPatternSets = CompiledPatternFactory.Compile(PatternKind.GitIgnore, "**/test");

        compiledPatternSets.Should().HaveCount(1, "because we compiled a single pattern string");
        var compiledPattern = compiledPatternSets[0];

        compiledPattern.Segments[0].Should().ContainSingle(static t => t is RecursiveWildcardToken);
    }

    /// <summary>
    /// Verifies that Should HandleCorrectly When EmptyPatternCompiled.
    /// </summary>
    [TestMethod]
    public void Should_HandleCorrectly_When_EmptyPatternCompiled() {
        var compiledPatternSets = CompiledPatternFactory.Compile(PatternKind.GitIgnore, "");
        compiledPatternSets.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that a negated pattern string is correctly compiled and marked as negated.
    /// </summary>
    [TestMethod]
    public void NegatedPattern_ShouldSetIsNegated() {
        var compiledPatternSets = CompiledPatternFactory.Compile(PatternKind.GitIgnore, "!bin/");

        compiledPatternSets.Should().HaveCount(1, because: "because we compiled a single pattern string");
        var compiledPattern = compiledPatternSets[0];

        compiledPattern.IsNegated.Should().BeTrue();
        compiledPattern.DirectoryOnly.Should().BeTrue();
        /*
         * 1- [! + end with /] if(negated && directoryOnly) Prduce segments:
         * [RecursiveWildcard(**)] // PatternToken[] { new RecursiveWildcardToken() }
         * 2- bin produce segments:
         * [Literal(bin)] // PatternToken[] { new LiteralToken() }
         */
        compiledPattern.Segments.Should().HaveCount(2);
    }

    /// <summary>
    /// Verifies that an anchored pattern is correctly compiled into the expected segments.
    /// </summary>
    [TestMethod]
    public void AnchoredPattern_ShouldProduceSegments() {
        var compiledPatternSets = CompiledPatternFactory.Compile(PatternKind.GitIgnore, "/obj/**/*.tmp");

        compiledPatternSets.Should().HaveCount(1, because: "because we compiled a single pattern string");
        var compiledPattern = compiledPatternSets[0];
        compiledPattern.IsNegated.Should().BeFalse();
        compiledPattern.DirectoryOnly.Should().BeFalse();
        // Should produce the segments: "obj", "**", "*.tmp"
        compiledPattern.Segments.Should().HaveCount(3);
    }

    /// <summary>
    /// Verifies that a double star pattern is correctly compiled into a <see cref="RecursiveWildcardToken"/>.
    /// </summary>
    [TestMethod]
    public void DoubleStar_ShouldProduceRecursiveToken() {
        var compiledPatternSets = CompiledPatternFactory.Compile(PatternKind.GitIgnore, "**/test");

        compiledPatternSets.Should().HaveCount(1, because: "because we compiled a single pattern string");
        var compiledPattern = compiledPatternSets[0];

        compiledPattern.Segments[0].Should().ContainSingle(static t => t is RecursiveWildcardToken);
    }
}
