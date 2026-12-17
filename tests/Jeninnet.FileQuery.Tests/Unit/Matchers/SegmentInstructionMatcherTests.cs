//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Unit.Matchers;

/// <summary>
/// Tests for the segment instruction matcher, validating POSIX character classes, unknown classes,
/// and negated character class matching.
/// </summary>
[TestClass]
public class SegmentInstructionMatcherTests {
    /// <summary>
    /// Verifies that a POSIX digit character class matches numeric characters and rejects non-numeric characters.
    /// </summary>
    [TestMethod]
    public void Should_Match_When_PosixDigitClassUsed() {
        var tokens = new List<IPatternToken>
        {
            new CharacterClassToken(new CharacterClass(false, [new PosixClass("digit")]))
        };
        SegmentInstructionMatcher.MatchSegment("1", tokens, StringComparison.Ordinal).Should().BeTrue();
        SegmentInstructionMatcher.MatchSegment("a", tokens, StringComparison.Ordinal).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that an unknown POSIX character class fails to match any character.
    /// </summary>
    [TestMethod]
    public void Should_NotMatch_When_UnknownPosixClassUsed() {
        var tokens = new List<IPatternToken>
        {
            new CharacterClassToken(new CharacterClass(false, [new PosixClass("unknown")]))
        };
        SegmentInstructionMatcher.MatchSegment("a", tokens, StringComparison.Ordinal).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a negated character class matches any character not in the class.
    /// </summary>
    [TestMethod]
    public void Should_Match_When_NegatedCharacterClassUsed() {
        var tokens = new List<IPatternToken>
        {
            new CharacterClassToken(new CharacterClass(true, [new CharLiteral('a')]))
        };
        SegmentInstructionMatcher.MatchSegment("b", tokens, StringComparison.Ordinal).Should().BeTrue();
        SegmentInstructionMatcher.MatchSegment("a", tokens, StringComparison.Ordinal).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a range is folded when the comparison ignores case.
    /// </summary>
    [TestMethod]
    public void MatchSegment_CharacterRange_IgnoreCase_MatchesOppositeCase() {
        var lowerRange = new List<IPatternToken>
        {
            new CharacterClassToken(new CharacterClass(false, [new CharRange('a', 'z')]))
        };
        var upperRange = new List<IPatternToken>
        {
            new CharacterClassToken(new CharacterClass(false, [new CharRange('A', 'Z')]))
        };

        SegmentInstructionMatcher.MatchSegment("A", lowerRange, StringComparison.OrdinalIgnoreCase).Should().BeTrue();
        SegmentInstructionMatcher.MatchSegment("a", upperRange, StringComparison.OrdinalIgnoreCase).Should().BeTrue();
        SegmentInstructionMatcher.MatchSegment("A", lowerRange, StringComparison.Ordinal).Should().BeFalse();
        SegmentInstructionMatcher.MatchSegment("a", upperRange, StringComparison.Ordinal).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a literal inside a character class is folded when the comparison ignores case.
    /// </summary>
    [TestMethod]
    public void MatchSegment_CharacterClassLiteral_IgnoreCase_MatchesOppositeCase() {
        var tokens = new List<IPatternToken>
        {
            new CharacterClassToken(new CharacterClass(false, [new CharLiteral('a')]))
        };

        SegmentInstructionMatcher.MatchSegment("A", tokens, StringComparison.OrdinalIgnoreCase).Should().BeTrue();
        SegmentInstructionMatcher.MatchSegment("A", tokens, StringComparison.Ordinal).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that negation is applied after case folding.
    /// </summary>
    [TestMethod]
    public void MatchSegment_CharacterClass_Negated_IgnoreCase_FoldsBeforeNegation() {
        var tokens = new List<IPatternToken>
        {
            new CharacterClassToken(new CharacterClass(true, [new CharRange('a', 'z')]))
        };

        SegmentInstructionMatcher.MatchSegment("A", tokens, StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        SegmentInstructionMatcher.MatchSegment("1", tokens, StringComparison.OrdinalIgnoreCase).Should().BeTrue();
    }

    /// <summary>
    /// Verifies that POSIX categories keep their category semantics under ignore-case comparisons.
    /// </summary>
    [TestMethod]
    public void MatchSegment_PosixUpper_IgnoreCase_RemainsCategoryBased() {
        var tokens = new List<IPatternToken>
        {
            new CharacterClassToken(new CharacterClass(false, [new PosixClass("upper")]))
        };

        SegmentInstructionMatcher.MatchSegment("A", tokens, StringComparison.OrdinalIgnoreCase).Should().BeTrue();
        SegmentInstructionMatcher.MatchSegment("a", tokens, StringComparison.OrdinalIgnoreCase).Should().BeFalse();
    }
}
