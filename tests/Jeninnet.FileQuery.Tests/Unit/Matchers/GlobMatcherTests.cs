//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Unit.Matchers;

/// <summary>
/// Tests for the Glob instruction matcher, validating anchoring, recursive wildcards,
/// character sets, negated sets, and multi-pattern matching.
/// </summary>
[TestClass]
public class GlobMatcherTests {
    private static GlobInstructionMatcher CreateMatcher() => new();

    private static ICompiledPatternSet Compile(IEnumerable<string> patterns) => CompiledPatternFactory.Compile(PatternKind.Glob, patterns);

    private static PathMatchContext CreateFileContext(ReadOnlySpan<char> path, CaseSensitivity caseSensitivity = CaseSensitivity.Sensitive) => new(path, PathKind.File, caseSensitivity);

    /// <summary>
    /// Verifies that a glob pattern without '**/' is implicitly anchored to the root and does not match nested paths.
    /// </summary>
    [TestMethod]
    public void Should_NotBeUnanchored_When_AnchoredMatchUsed() {
        // Glob is implicitly anchored to the root unless '**/'' is used.
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["src/*.cs"]);

        // Matches from root
        matcher.Match(patterns, CreateFileContext(path: "src/File.cs", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        // Does NOT match if nested (no implicit unanchored check)
        matcher.Match(patterns, CreateFileContext(path: "other/src/File.cs", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a glob pattern prefixed with '**/' matches files at any depth in the directory tree.
    /// </summary>
    [TestMethod]
    public void Should_MatchDeeply_When_AnchoredRecursiveWildcardUsed() {
        // Pattern `**/` at the start provides the unanchored-like behavior
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["**/config.json"]);

        matcher.Match(patterns, CreateFileContext(path: "config.json", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "src/config.json", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "src/main/config.json", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
    }

    /// <summary>
    /// Verifies that complex glob patterns with '?' wildcards match exactly the specified number of characters.
    /// </summary>
    [TestMethod]
    public void Should_MatchComplexPatterns_When_Globbing() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["data/??.log"]);

        matcher.Match(patterns, CreateFileContext(path: "data/01.log", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "data/abc.log", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse(because: "?? only matches two characters.");
        matcher.Match(patterns, CreateFileContext(path: "other/data/01.log", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse(because: "Not anchored.");
    }

    /// <summary>
    /// Verifies that a digit character set '[0-9]' only matches numeric characters.
    /// </summary>
    [TestMethod]
    public void Should_MatchDigits_When_CharacterSetUsed() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["example.[0-9]"]);

        matcher.Match(patterns, CreateFileContext(path: "example.0", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.5", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.b", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse(because: "The category includes only digits, therefore it does not include the letter b.");
    }

    /// <summary>
    /// Verifies that a character set '[abc]' only matches the specified characters.
    /// </summary>
    [TestMethod]
    public void Should_MatchCharacters_When_CharacterSetUsed() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["example.[abc]"]);

        matcher.Match(patterns, CreateFileContext(path: "example.a", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.b", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.c", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.h", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse(because: "The category includes only letters a, b, and c.");
    }

    /// <summary>
    /// Verifies that a character set combined with literal characters matches correctly.
    /// </summary>
    [TestMethod]
    public void Should_MatchComplexSet_When_CharacterSetUsed() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["example.[CB]at"]);

        matcher.Match(patterns, CreateFileContext(path: "example.Cat")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.Bat")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.BAT")).IsSuccess().Should().BeFalse(because: "The category includes only letters C and B, followed by 'at'.");
        matcher.Match(patterns, CreateFileContext(path: "example.rat")).IsSuccess().Should().BeFalse(because: "The category includes only letters C and B, followed by 'at'.");
    }

    /// <summary>
    /// Verifies that a negated character set '[!0-9]' excludes the specified characters.
    /// </summary>
    [TestMethod]
    public void Should_NegateSet_When_NegatedCharacterSetUsed() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["example.[!0-9]"]);

        matcher.Match(patterns, CreateFileContext(path: "example.a")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.t")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.9")).IsSuccess().Should().BeFalse(because: "The category excludes digits.");
    }

    /// <summary>
    /// Verifies that the asterisk wildcard matches zero or more characters after a literal prefix.
    /// </summary>
    [TestMethod]
    public void Should_MatchAsterisk_When_CharacterSetUsed() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["example.Law*"]);

        matcher.Match(patterns, CreateFileContext(path: "example.Law")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.Lawyer")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.GrokLaw")).IsSuccess().Should().BeFalse(because: "Asterix only matches suffixes after 'Law'.");
        var matcher1 = CreateMatcher();
        var patterns1 = Compile(patterns: ["example.*Law*"]);

        matcher1.Match(patterns1, CreateFileContext(path: "example.Law")).IsSuccess().Should().BeTrue();
        matcher1.Match(patterns1, CreateFileContext(path: "example.Lawyer")).IsSuccess().Should().BeTrue();
        matcher1.Match(patterns1, CreateFileContext(path: "example.GrokLaw5")).IsSuccess().Should().BeTrue();
        matcher1.Match(patterns1, CreateFileContext(path: "example.law")).IsSuccess().Should().BeFalse(because: "Asterix only matches letters after 'Law' with exact casing.");
        matcher1.Match(patterns1, CreateFileContext(path: "example.aw")).IsSuccess().Should().BeFalse(because: "Asterix only matches letters before 'Law' and after 'Law'.");
    }

    /// <summary>
    /// Verifies that when multiple glob patterns are compiled, a file matching any of them is included.
    /// </summary>
    [TestMethod]
    public void Should_MatchSecondPattern_When_MultiplePatternsUsed() {
        var matcher = CreateMatcher();
        var patterns = Compile(["src/*.cs", "test/*.cs"]);
        var ctx = CreateFileContext(path: "test/helpers.cs");

        matcher.Match(patterns, ctx).Should().Be(MatchOutcome.Include);
    }

    private static PathMatchContext CreateFileContext_Legacy(ReadOnlySpan<char> path, CaseSensitivity caseSensitivity = CaseSensitivity.Sensitive) => new(path, PathKind.File, caseSensitivity);

    /// <summary>Tests AnchoredMatch_ShouldNotBeUnanchored.</summary>
    [TestMethod]
    public void AnchoredMatch_ShouldNotBeUnanchored() {
        // Glob is implicitly anchored to the root unless '**/'' is used.
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["src/*.cs"]);

        // Matches from root
        matcher.Match(patterns, CreateFileContext_Legacy(path: "src/File.cs", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        // Does NOT match if nested (no implicit unanchored check)
        matcher.Match(patterns, CreateFileContext_Legacy(path: "other/src/File.cs", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse();
    }

    /// <summary>Tests ManyStars_PathologicalNoMatch_CompletesWithFalse.</summary>
    [TestMethod]
    public void ManyStars_PathologicalNoMatch_CompletesWithFalse() {
        // Classic exponential-blowup shape for naive recursive glob matchers:
        // six stars against a long run of 'a' with no trailing 'b'. With the former
        // recursive backtracking this does not finish in reasonable time; the iterative
        // matcher answers immediately. Completion within the test timeout is the bound proof.
        var matcher = CreateMatcher();
        var patterns = Compile(["*a*a*a*a*a*a*b"]);
        var text = new string('a', 200);

        matcher.Match(patterns, CreateFileContext_Legacy(path: text)).IsSuccess().Should().BeFalse();
    }

    /// <summary>Tests ManyStars_PathologicalMatch_CompletesWithTrue.</summary>
    [TestMethod]
    public void ManyStars_PathologicalMatch_CompletesWithTrue() {
        var matcher = CreateMatcher();
        var patterns = Compile(["*a*a*a*a*a*a*b"]);
        var text = new string('a', 200) + "b";

        matcher.Match(patterns, CreateFileContext_Legacy(path: text)).IsSuccess().Should().BeTrue();
    }

    /// <summary>Tests ManyStars_LiteralBlocks_NoMatchAndMatch.</summary>
    [TestMethod]
    public void ManyStars_LiteralBlocks_NoMatchAndMatch() {
        var matcher = CreateMatcher();
        var patterns = Compile(["*ab*ab*ab*c"]);
        var repeated = string.Concat(Enumerable.Repeat("ab", 100));

        matcher.Match(patterns, CreateFileContext_Legacy(path: repeated)).IsSuccess().Should().BeFalse();
        matcher.Match(patterns, CreateFileContext_Legacy(path: repeated + "c")).IsSuccess().Should().BeTrue();
    }

    /// <summary>Tests StarSemantics_EmptyAndSuffix.</summary>
    [TestMethod]
    public void StarSemantics_EmptyAndSuffix() {
        var matcher = CreateMatcher();
        var patterns = Compile(["a*c", "*.txt"]);

        matcher.Match(patterns, CreateFileContext_Legacy(path: "ac")).IsSuccess().Should().BeTrue(because: "'*' may match empty text.");
        matcher.Match(patterns, CreateFileContext_Legacy(path: "abbbc")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext_Legacy(path: "a.txt.bak")).IsSuccess().Should().BeFalse(because: "the whole segment must match.");
    }
}
