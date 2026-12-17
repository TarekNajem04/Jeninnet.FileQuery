//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.CommandLine;

/// <summary>
/// Contains unit tests for the <see cref="PatternBuilder"/> class, verifying its ability to correctly build and categorize patterns.
/// </summary>
[TestClass]
public sealed class PatternBuilderTests {
    /// <summary>
    /// Verifies that the <see cref="PatternBuilder.Build(string?, string?, string?, string?)"/> method returns a default pattern when no input is provided.
    /// </summary>
    [TestMethod]
    public void Build_ShouldReturnDefaultPattern_WhenInputIsEmpty() {
        var result = PatternBuilder.Build();

        result.Should().HaveCount(1);
        result.ContainsKey(PatternKind.GitIgnore).Should().BeTrue();
        result[PatternKind.GitIgnore][0].Should().Be("!**");
    }

    /// <summary>
    /// Verifies that the <see cref="PatternBuilder.Build(string?, string?, string?, string?)"/> method correctly categorizes input patterns.
    /// </summary>
    [TestMethod]
    public void Build_ShouldCategorizePatternsCorrectly() {
        const string patterns = "r:.*\\.txt;*.log";
        var result = PatternBuilder.Build(patterns);

        result.ContainsKey(PatternKind.Regex).Should().BeTrue();
        result.ContainsKey(PatternKind.GitIgnore).Should().BeTrue(because: $"Result keys: {string.Join(", ", result.Keys)}");
    }

    /// <summary>
    /// Verifies that the <see cref="PatternBuilder.Build(string?, string?, string?, string?)"/> method merges patterns of the same type.
    /// </summary>
    [TestMethod]
    public void Build_ShouldMergeSameTypePatterns() {
        var result = PatternBuilder.Build("a.txt;b.txt");

        result.ContainsKey(PatternKind.GitIgnore).Should().BeTrue();
        result[PatternKind.GitIgnore].Should().HaveCount(2);
    }

    /// <summary>
    /// Verifies that the <see cref="PatternBuilder.Build(string?, string?, string?, string?)"/> method handles specific inputs for different pattern types.
    /// </summary>
    [TestMethod]
    public void Build_ShouldHandleSpecificInputs() {
        var result = PatternBuilder.Build(
            patterns: "a.txt",
            gitignore: "b.txt",
            glob: "*.c",
            regex: "r:d.txt"
        );

        result.Should().HaveCount(3);
        result.ContainsKey(PatternKind.GitIgnore).Should().BeTrue();
        result.ContainsKey(PatternKind.Glob).Should().BeTrue();
        result.ContainsKey(PatternKind.Regex).Should().BeTrue();
        result[PatternKind.GitIgnore].Should().HaveCount(2);
        result[PatternKind.Glob].Should().HaveCount(1);
        result[PatternKind.Regex].Should().HaveCount(1);
    }

    /// <summary>
    /// Verifies that regex patterns without the dialect prefix are normalized.
    /// </summary>
    [TestMethod]
    public void Build_ShouldAddRegexPrefix_WhenPrefixIsMissing() {
        var result = PatternBuilder.Build(regex: @"d\.txt$");

        result[PatternKind.Regex].Should().HaveCount(1);
        result[PatternKind.Regex][0].Should().Be(@"r:d\.txt$");
    }

    /// <summary>
    /// Verifies that an existing regex dialect prefix is preserved.
    /// </summary>
    [TestMethod]
    public void Build_ShouldPreserveRegexPrefix_WhenPrefixIsPresent() {
        var result = PatternBuilder.Build(regex: @"r:d\.txt$");

        result[PatternKind.Regex].Should().HaveCount(1);
        result[PatternKind.Regex][0].Should().Be(@"r:d\.txt$");
    }

    /// <summary>
    /// Verifies that whitespace-only input in every bucket still yields the fallback pattern.
    /// </summary>
    [TestMethod]
    public void Build_ShouldReturnDefaultPattern_WhenAllInputsAreWhitespaceOnly() {
        var result = PatternBuilder.Build(patterns: "   ", gitignore: " ", glob: string.Empty, regex: "  ");

        result.Should().HaveCount(1);
        result[PatternKind.GitIgnore][0].Should().Be("!**");
    }

    /// <summary>
    /// Verifies that separator-only input yields the fallback pattern instead of empty buckets.
    /// </summary>
    [TestMethod]
    public void Build_ShouldReturnDefaultPattern_WhenOnlySeparatorsSupplied() {
        var result = PatternBuilder.Build(patterns: ";;", gitignore: "; ;", regex: ";;");

        result.Should().HaveCount(1);
        result[PatternKind.GitIgnore][0].Should().Be("!**");
    }

    /// <summary>
    /// Verifies that empty segments between valid patterns are dropped, not kept.
    /// </summary>
    [TestMethod]
    public void Build_ShouldIgnoreEmptySegments_WhenMixedWithValidPatterns() {
        var result = PatternBuilder.Build("*.cs;;*.txt;");

        result[PatternKind.GitIgnore].Should().HaveCount(2);
        result[PatternKind.GitIgnore].Should().NotContain("!**");
    }

    /// <summary>
    /// Verifies that the <see cref="PatternBuilder.Build(ParseResult, CommandLinePatternOptions)"/> method correctly calls the parser.
    /// </summary>
    [TestMethod]
    public void Build_ParseResult_ShouldCallParser() {
        var options = new TestOptions();
        var rootCommand = new RootCommand {
            options.Patterns
        };
        var result = rootCommand.Parse("--patterns p1");

        var parsed = PatternBuilder.Build(result, options);

        parsed.ContainsKey(PatternKind.GitIgnore).Should().BeTrue();
        parsed[PatternKind.GitIgnore][0].Should().Be("p1");
    }

    private sealed class TestOptions : CommandLinePatternOptions {
        public string Param1 { get; set; } = string.Empty;
    }
}
