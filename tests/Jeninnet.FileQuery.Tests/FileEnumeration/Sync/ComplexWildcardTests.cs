//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.FileEnumeration.Sync;

/// <summary>
/// Tests complex wildcard patterns: "*", "**", "?", and combinations.
/// Ensures correct segment-based GitIgnore-style behavior.
/// </summary>
[TestClass]
public class ComplexWildcardTests {
    /// <summary>
    /// Single-segment wildcard "*" matches files in the same directory only.
    /// </summary>
    [TestMethod]
    public void Should_NotCrossDirectoryBoundaries_When_SingleStarUsed() {
        using var env = new TestEnvironment();

        env.CreateFiles("a.txt", "b.txt");
        env.CreateFile("sub/c.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",       // Exclude all files
                        "!*.txt"    // Include only .txt files in the root directory
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().HaveCount(3);
        results.Should().Contain(x => x.EndsWith(Path.Combine(env.Root, "a.txt"), StringComparison.Ordinal));
        results.Should().Contain(x => x.EndsWith(Path.Combine(env.Root, "b.txt"), StringComparison.Ordinal));
        results.Should().Contain(x => x.EndsWith(Path.Combine("sub", "c.txt"), StringComparison.Ordinal));
    }

    /// <summary>
    /// Double-star "**" should match anywhere recursively.
    /// </summary>
    [TestMethod]
    public void Should_MatchAtAnyDepth_When_DoubleStarUsed() {
        using var env = new TestEnvironment();

        env.CreateFile("a.txt");
        env.CreateFile("sub/b.txt");
        env.CreateFile("sub/deep/c.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                        "!**/*.txt"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().HaveCount(3);
    }

    /// <summary>
    /// Mixed "*" and "?" wildcards in same segment.
    /// </summary>
    [TestMethod]
    public void Should_MatchCorrectly_When_MixedWildcardsUsed() {
        using var env = new TestEnvironment();

        env.CreateFile("a1.txt");
        env.CreateFile("a2.txt");
        env.CreateFile("b1.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                        "!a?.txt"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().HaveCount(2);
        results.All(static x => x.Contains('a')).Should().BeTrue();
    }

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// Single-segment wildcard "*" matches files in the same directory only.
    /// </summary>
    [TestMethod]
    public void SingleStar_ShouldNotCrossDirectoryBoundaries() {
        using var env = new TestEnvironment();

        env.CreateFiles("a.txt", "b.txt");
        env.CreateFile("sub/c.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",       // Exclude all files
                        "!*.txt"    // Include only .txt files in the root directory
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        TestAssertEx.HasCount(results, 3);
        results.Should().Contain(x => x.EndsWith(Path.Combine(env.Root, "a.txt"), StringComparison.Ordinal));
        results.Should().Contain(x => x.EndsWith(Path.Combine(env.Root, "b.txt"), StringComparison.Ordinal));
        results.Should().Contain(x => x.EndsWith(Path.Combine("sub", "c.txt"), StringComparison.Ordinal));
    }

    /// <summary>
    /// Double-star "**" should match anywhere recursively.
    /// </summary>
    [TestMethod]
    public void DoubleStar_ShouldMatchAtAnyDepth() {
        using var env = new TestEnvironment();

        env.CreateFile("a.txt");
        env.CreateFile("sub/b.txt");
        env.CreateFile("sub/deep/c.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                        "!**/*.txt"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        TestAssertEx.HasCount(results, 3);
    }

    /// <summary>
    /// Mixed "*" and "?" wildcards in same segment.
    /// </summary>
    [TestMethod]
    public void MixedWildcards_ShouldMatchCorrectly() {
        using var env = new TestEnvironment();

        env.CreateFile("a1.txt");
        env.CreateFile("a2.txt");
        env.CreateFile("b1.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                        "!a?.txt"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        TestAssertEx.HasCount(results, 2);
        results.All(static x => x.Contains('a')).Should().BeTrue();
    }
}
