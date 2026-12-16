//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Matchers;

/// <summary>
/// Provides unit tests for the <see cref="GlobInstructionMatcher"/> class.
/// </summary>
[TestClass]
public class GlobMatcherTests {
    private static GlobInstructionMatcher CreateMatcher() => new();

    private static ICompiledPatternSet Compile(IEnumerable<string> patterns) => CompiledPatternFactory.Compile(PatternKind.Glob, patterns);

    private static PathMatchContext CreateFileContext(ReadOnlySpan<char> path, CaseSensitivity caseSensitivity = CaseSensitivity.Sensitive) => new(path, PathKind.File, caseSensitivity);

    /// <summary>Tests AnchoredMatch_ShouldNotBeUnanchored.</summary>
    [TestMethod]
    public void AnchoredMatch_ShouldNotBeUnanchored() {
        // Glob is implicitly anchored to the root unless '**/'' is used.
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["src/*.cs"]);

        // Matches from root
        matcher.Match(patterns, CreateFileContext(path: "src/File.cs", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        // Does NOT match if nested (no implicit unanchored check)
        matcher.Match(patterns, CreateFileContext(path: "other/src/File.cs", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse();
    }

    /// <summary>Tests RecursiveWildcard_ShouldMatchDeeply_WhenAnchoredToRoot.</summary>
    [TestMethod]
    public void RecursiveWildcard_ShouldMatchDeeply_WhenAnchoredToRoot() {
        // Pattern `**/` at the start provides the unanchored-like behavior
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["**/config.json"]);

        matcher.Match(patterns, CreateFileContext(path: "config.json", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "src/config.json", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "src/main/config.json", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
    }

    /// <summary>Tests ComplexGlobbing.</summary>
    [TestMethod]
    public void ComplexGlobbing() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["data/??.log"]);

        matcher.Match(patterns, CreateFileContext(path: "data/01.log", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "data/abc.log", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse(because: "?? only matches two characters.");
        matcher.Match(patterns, CreateFileContext(path: "other/data/01.log", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse(because: "Not anchored.");
    }

    /// <summary>Tests Wildcard_CharacterSet_Digits.</summary>
    [TestMethod]
    public void Wildcard_CharacterSet_Digits() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["example.[0-9]"]);

        matcher.Match(patterns, CreateFileContext(path: "example.0", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.5", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.b", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse(because: "The category includes only digits, therefore it does not include the letter b.");
    }

    /// <summary>Tests Wildcard_CharacterSet_Characters.</summary>
    [TestMethod]
    public void Wildcard_CharacterSet_Characters() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["example.[abc]"]);

        matcher.Match(patterns, CreateFileContext(path: "example.a", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.b", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.c", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.h", caseSensitivity: CaseSensitivity.Insensitive)).IsSuccess().Should().BeFalse(because: "The category includes only letters a, b, and c.");
    }

    /// <summary>Tests Wildcard_CharacterSet_Complex_2.</summary>
    [TestMethod]
    public void Wildcard_CharacterSet_Complex_2() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["example.[CB]at"]);

        matcher.Match(patterns, CreateFileContext(path: "example.Cat")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.Bat")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.BAT")).IsSuccess().Should().BeFalse(because: "The category includes only letters C and B, followed by 'at'.");
        matcher.Match(patterns, CreateFileContext(path: "example.rat")).IsSuccess().Should().BeFalse(because: "The category includes only letters C and B, followed by 'at'.");
    }

    /// <summary>Tests Wildcard_CharacterSet_Negate.</summary>
    [TestMethod]
    public void Wildcard_CharacterSet_Negate() {
        var matcher = CreateMatcher();
        var patterns = Compile(patterns: ["example.[!0-9]"]);

        matcher.Match(patterns, CreateFileContext(path: "example.a")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.t")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "example.9")).IsSuccess().Should().BeFalse(because: "The category excludes digits.");
    }

    /// <summary>Tests Wildcard_CharacterSet_Asterix.</summary>
    [TestMethod]
    public void Wildcard_CharacterSet_Asterix() {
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

    /// <summary>Tests MultiPattern_SecondPatternShouldMatch.</summary>
    [TestMethod]
    public void MultiPattern_SecondPatternShouldMatch() {
        var matcher = CreateMatcher();
        var patterns = Compile(["src/*.cs", "test/*.cs"]);
        var ctx = CreateFileContext(path: "test/helpers.cs");

        matcher.Match(patterns, ctx).Should().Be(MatchOutcome.Include);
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

        matcher.Match(patterns, CreateFileContext(path: text)).IsSuccess().Should().BeFalse();
    }

    /// <summary>Tests ManyStars_PathologicalMatch_CompletesWithTrue.</summary>
    [TestMethod]
    public void ManyStars_PathologicalMatch_CompletesWithTrue() {
        var matcher = CreateMatcher();
        var patterns = Compile(["*a*a*a*a*a*a*b"]);
        var text = new string('a', 200) + "b";

        matcher.Match(patterns, CreateFileContext(path: text)).IsSuccess().Should().BeTrue();
    }

    /// <summary>Tests ManyStars_LiteralBlocks_NoMatchAndMatch.</summary>
    [TestMethod]
    public void ManyStars_LiteralBlocks_NoMatchAndMatch() {
        var matcher = CreateMatcher();
        var patterns = Compile(["*ab*ab*ab*c"]);
        var repeated = string.Concat(Enumerable.Repeat("ab", 100));

        matcher.Match(patterns, CreateFileContext(path: repeated)).IsSuccess().Should().BeFalse();
        matcher.Match(patterns, CreateFileContext(path: repeated + "c")).IsSuccess().Should().BeTrue();
    }

    /// <summary>Tests StarSemantics_EmptyAndSuffix.</summary>
    [TestMethod]
    public void StarSemantics_EmptyAndSuffix() {
        var matcher = CreateMatcher();
        var patterns = Compile(["a*c", "*.txt"]);

        matcher.Match(patterns, CreateFileContext(path: "ac")).IsSuccess().Should().BeTrue(because: "'*' may match empty text.");
        matcher.Match(patterns, CreateFileContext(path: "abbbc")).IsSuccess().Should().BeTrue();
        matcher.Match(patterns, CreateFileContext(path: "a.txt.bak")).IsSuccess().Should().BeFalse(because: "the whole segment must match.");
    }
}
