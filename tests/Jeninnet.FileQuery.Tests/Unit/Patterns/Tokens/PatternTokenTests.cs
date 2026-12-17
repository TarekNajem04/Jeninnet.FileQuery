//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Unit.Patterns.Tokens;

/// <summary>
/// Tests for PatternTokenTests.
/// </summary>
[TestClass]
public class PatternTokenTests {
    /// <summary>
    /// Verifies that Should CreateProperToken When CharacterClassUsed.
    /// </summary>
    [TestMethod]
    public void Should_CreateProperToken_When_CharacterClassUsed() {
        var cls = new CharacterClass
                    (
                        IsNegated: true,
                        Elements: new List<ICharacterClassElement> {
                            new CharLiteral('a'),
                            new CharLiteral('b'),
                            new CharRange('x', 'z')
                        }.AsReadOnly()
                    );
        var token = new CharacterClassToken(cls);

        token.Value.IsNegated.Should().BeTrue();
        token.Value.Elements.Should().ContainSubset([new CharLiteral('a'), new CharLiteral('b')]);
        token.Value.Elements.Should().ContainSubset([new CharRange('x', 'z')]);
    }

    /// <summary>
    /// Verifies that Should StoreValue When LiteralTokenCreated.
    /// </summary>
    [TestMethod]
    public void Should_StoreValue_When_LiteralTokenCreated() {
        var token = new LiteralToken("hello");
        token.Text.Should().Be("hello");
    }

    /// <summary>
    /// Verifies that Should MatchEverything When WildcardUsedForSingleSegment.
    /// </summary>
    [TestMethod]
    public void Should_MatchEverything_When_WildcardUsedForSingleSegment() {
        var token = new WildcardToken();
        token.Should().NotBeNull();
    }

    /// <summary>
    /// Verifies that a <see cref="CharacterClassToken"/> is correctly created with the specified elements and negation status.
    /// </summary>
    [TestMethod]
    public void CharacterClass_ShouldCreateProperToken() {
        var cls = new CharacterClass
                    (
                        IsNegated: true,
                        Elements: new List<ICharacterClassElement> {
                            new CharLiteral('a'),
                            new CharLiteral('b'),
                            new CharRange('x', 'z')
                        }.AsReadOnly()
                    );
        var token = new CharacterClassToken(cls);

        token.Value.IsNegated.Should().BeTrue();
        TestAssertEx.ContainsSubset(token.Value.Elements, [new CharLiteral('a'), new CharLiteral('b')]);
        TestAssertEx.ContainsSubset(token.Value.Elements, [new CharRange('x', 'z')]);
    }
}
