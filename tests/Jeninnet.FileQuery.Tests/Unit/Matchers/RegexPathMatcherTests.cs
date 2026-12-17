//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Unit.Matchers;

/// <summary>
/// Tests for the regex path matcher, validating regex pattern matching, case sensitivity,
/// multiple patterns, directory-agnostic matching, and negation handling.
/// </summary>
[TestClass]
public class RegexPathMatcherTests {
    private static RegexInstructionMatcher CreateMatcher() => new();

    private static ICompiledPatternSet Compile(IEnumerable<string> patterns) => CompiledPatternFactory.Compile(PatternKind.Regex, patterns);

    private static PathMatchContext CreateFileContext(ReadOnlySpan<char> path, CaseSensitivity caseSensitivity = CaseSensitivity.Sensitive) => new(path, PathKind.File, caseSensitivity);

    private static PathMatchContext CreateDirectoryContext(ReadOnlySpan<char> path, CaseSensitivity caseSensitivity = CaseSensitivity.Sensitive) => new(path, PathKind.Directory, caseSensitivity);

    /// <summary>
    /// Verifies that a basic regex pattern with start and end anchors matches only the expected paths.
    /// </summary>
    [TestMethod]
    public void Should_MatchBasicRegexPattern() {
        // Arrange: Matches paths starting with 'src/' and ending with '.cs'
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: [@"r:^src\/.*\.cs$"]);

        // Act & Assert
        matcher.Match(patterns, CreateFileContext(path: "src/file.cs")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "src/sub/app.cs")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "src/file.txt")).IsSuccess().Should().BeFalse();
        matcher.Match(patterns, CreateFileContext(path: "root/src/file.cs")).IsSuccess().Should().BeFalse(because: "because of ^ anchoring");
    }

    /// <summary>
    /// Verifies that a non-matching regex pattern returns a failed match result.
    /// </summary>
    [TestMethod]
    public void Should_ReturnFail_When_NoMatch() {
        // Arrange
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: [@"r:^a-non-existent-file\.txt$"]);

        // Act & Assert
        matcher.Match(patterns, CreateFileContext(path: "some/random/path.log")).IsSuccess().Should().BeFalse();
    }

    /// <summary>
    /// Verifies that regex syntax such as quantifiers and character classes are handled correctly.
    /// </summary>
    [TestMethod]
    public void Should_HandleRegexSyntaxCorrectly() {
        // Arrange: Regex matches any path containing 'data' followed by 1 or more digits.
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: [@"r:.*data\d+$"]);

        // Act & Assert
        matcher.Match(patterns, CreateFileContext(path: "project/data1")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "data007")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "data")).IsSuccess().Should().BeFalse(because: "Regex requires at least one digit");
    }

    /// <summary>
    /// Verifies that regex matching is case-sensitive by default.
    /// </summary>
    [TestMethod]
    public void Should_BeCaseSensitive_ByDefault() {
        // Arrange
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: [@"r:^FILE\.TXT$"]);

        // Act & Assert
        matcher.Match(patterns, CreateFileContext(path: "FILE.TXT")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "file.txt")).IsUnmatched().Should().BeTrue();
    }

    /// <summary>
    /// Verifies that regex matching can be made case-insensitive when explicitly requested.
    /// </summary>
    [TestMethod]
    public void Should_BeCaseInsensitive_When_Requested() {
        // Arrange
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: [@"r:^FILE\.TXT$"]);

        // Act & Assert
        matcher.Match(patterns, CreateFileContext(path: "FILE.TXT", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "file.txt", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
    }

    /// <summary>
    /// Verifies that a file matching any pattern in the list is included.
    /// </summary>
    [TestMethod]
    public void Should_MatchFirstPatternInList() {
        // Arrange
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: [
            @"r:.*\.log$", // Match 1
            @"r:.*\.tmp$"  // Match 2
        ]);

        // Act & Assert
        matcher.Match(patterns, CreateFileContext(path: "app.log")).IsSuccess().Should().BeTrue(because: "should match first pattern");
        matcher.Match(patterns, CreateFileContext(path: "cache.tmp")).IsSuccess().Should().BeTrue(because: "should match second pattern");
        matcher.Match(patterns, CreateFileContext(path: "no.match")).IsSuccess().Should().BeFalse();
    }

    /// <summary>
    /// Verifies that regex matching ignores whether the path represents a file or directory.
    /// </summary>
    [TestMethod]
    public void Should_IgnoreDirectoryStatus() {
        // Arrange: Flat matchers are designed to match the full string, ignoring file system type.
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: [@"r:^project\/data$"]);

        // Act & Assert
        // Should match regardless of whether the path represents a file or directory
        matcher.Match(patterns, CreateFileContext(path: "project/data")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateDirectoryContext(path: "project/data")).IsSuccess().Should().BeTrue();
    }

    /// <summary>
    /// Verifies that the regex matcher always returns IsIncluded=true, ignoring the pattern's negation status.
    /// </summary>
    [TestMethod]
    public void Should_AlwaysReturnIsIncludedTrue_When_NegationIgnored() {
        // Arrange
        // Create a pattern that is logically 'negated' in its structure (if it were GitIgnore)
        const string patternString = "r:data\\.secret";

        // Compile the pattern (it will have IsNegated=false because FlatPatternCompiler sets it that way)
        var compiledPatternSets = CompiledPatternFactory.Compile(PatternKind.Regex, patternString);

        compiledPatternSets.Should().HaveCount(1, "because we compiled a single pattern string");
        var pattern = compiledPatternSets[0];
        // Manually create a compiled pattern with IsNegated=True to test if the Matcher respects it.
        // It shouldn't, as IsIncluded is hardcoded to 'true' in RegexPathMatcher.IsMatch.
        var compiledNegated = new CompiledPattern(new CompiledPatternConfig(
            IsNegated: true,
            DirectoryOnly: pattern.DirectoryOnly,
            AnchoredToRoot: pattern.AnchoredToRoot,
            Segments: pattern.Segments,
            PatternKind: pattern.PatternKind,
            Intent: CompiledMatchIntent.FromNegation(pattern.IsNegated),
            ConcretePathAnchor: pattern.ConcretePathAnchor,
            RegexText: @"data\.secret"
        ));

        var matcher = CreateMatcher();
        // Act
        var result = matcher.Match(compiledNegated, CreateFileContext(path: "data.secret"));

        // Assert
        // RegexPathMatcher hardcodes IsIncluded = true, ignoring the pattern's negation status.
        result.IsSuccess().Should().BeTrue(because: "because RegexPathMatcher hardcodes IsIncluded=true and ignores the pattern's IsNegated property.");
    }

    /// <summary>
    /// Verifies that the regex matcher always returns true for IsIncluded, ignoring pattern negation.
    /// </summary>
    [TestMethod]
    public void IsMatch_ShouldAlwaysReturnIsIncludedTrue_IgnoringNegation() {
        // Arrange
        // Create a pattern that is logically 'negated' in its structure (if it were GitIgnore)
        const string patternString = "r:data\\.secret";

        // Compile the pattern (it will have IsNegated=false because FlatPatternCompiler sets it that way)
        var compiledPatternSets = CompiledPatternFactory.Compile(PatternKind.Regex, patternString);

        compiledPatternSets.Should().HaveCount(1, because: "because we compiled a single pattern string");
        var pattern = compiledPatternSets[0];
        // Manually create a compiled pattern with IsNegated=True to test if the Matcher respects it.
        // It shouldn't, as IsIncluded is hardcoded to 'true' in RegexPathMatcher.IsMatch.
        var compiledNegated = new CompiledPattern(new CompiledPatternConfig(
            IsNegated: true,
            DirectoryOnly: pattern.DirectoryOnly,
            AnchoredToRoot: pattern.AnchoredToRoot,
            Segments: pattern.Segments,
            PatternKind: pattern.PatternKind,
            Intent: CompiledMatchIntent.FromNegation(pattern.IsNegated),
            ConcretePathAnchor: pattern.ConcretePathAnchor,
            RegexText: @"data\.secret"
        ));

        var matcher = CreateMatcher();
        // Act
        var result = matcher.Match(compiledNegated, CreateFileContext(path: "data.secret"));

        // Assert
        // RegexPathMatcher hardcodes IsIncluded = true, ignoring the pattern's negation status.
        result.IsSuccess().Should().BeTrue(because: "because RegexPathMatcher hardcodes IsIncluded=true and ignores the pattern's IsNegated property.");
    }

    /// <summary>
    /// A regex match timeout is surfaced as a pattern exception with the source pattern.
    /// </summary>
    [TestMethod]
    public void IsMatch_RegexTimeout_ThrowsPatternException() {
        var regex = new Regex("(a+)+$", RegexOptions.Compiled, TimeSpan.FromMilliseconds(1));
        var path = new string('a', 64) + "b";

        var exception = FluentActions.Invoking(() => RegexInstructionMatcher.MatchWithTimeout(regex, path.AsSpan(), "(a+)+$")).Should().ThrowExactly<PatternException>().Which;

        exception.Message.Should().Contain("match timeout");
        exception.InnerException.Should().BeAssignableTo<RegexMatchTimeoutException>();
    }
}
