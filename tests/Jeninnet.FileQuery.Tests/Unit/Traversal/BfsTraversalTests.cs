//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Unit.Traversal;

/// <summary>
/// Tests for breadth-first traversal strategy.
/// </summary>
[TestClass]
public sealed class BfsTraversalTests {
    /// <summary>
    /// Verifies that BFS traversal returns the same set of files as DFS traversal for the same query options.
    /// </summary>
    [TestMethod]
    public void Should_ReturnAllFilesIdenticalToDfs_When_BfsTraversalUsed() {
        using var env = new TestEnvironment();
        env.CreateFiles(
            "root.txt",
            "sub1/a.txt",
            "sub2/b.txt",
            "sub1/deep/c.txt"
        );

        var engine = FileQueryRuntime.Create();

        var bfsOptions = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(Patterns: ["**", "!**/*.txt"]),
                RecurseSubdirectories: true,
                Traversal: new TraversalOptions(Strategy: TraversalStrategy.BreadthFirst)
            )
        );

        var dfsOptions = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: bfsOptions.PatternInput,
                RecurseSubdirectories: bfsOptions.RecurseSubdirectories,
                MaxRecursionDepth: bfsOptions.MaxRecursionDepth,
                IgnoreInaccessible: bfsOptions.IgnoreInaccessible,
                PatternMatchingMode: bfsOptions.PatternMatchingMode,
                CaseSensitivity: bfsOptions.CaseSensitivity,
                Traversal: new TraversalOptions(Strategy: TraversalStrategy.DepthFirst)
            )
        );

        var bfsResults = engine.Execute(new(env.Root, bfsOptions), TestContext.CancellationToken).ToList();
        var dfsResults = engine.Execute(new(env.Root, dfsOptions), TestContext.CancellationToken).ToList();

        bfsResults.Should().BeEquivalentTo(dfsResults, because: "BFS and DFS must return the same set of files.");

        bfsResults.Should().HaveCount(4);
    }

    /// <summary>
    /// Verifies that Should AppearRootFilesBeforeDeep When BfsTraversalUsed.
    /// </summary>
    [TestMethod]
    public void Should_AppearRootFilesBeforeDeep_When_BfsTraversalUsed() {
        using var env = new TestEnvironment();
        env.CreateFile("root.txt");
        env.CreateFile("sub/nested/deep.txt");

        var engine = FileQueryRuntime.Create();

        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(Patterns: ["**", "!**/*.txt"]),
                RecurseSubdirectories: true,
                Traversal: new TraversalOptions(Strategy: TraversalStrategy.BreadthFirst)
            )
        );

        var results = engine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().HaveCount(2);

        var rootIndex = results.FindIndex(static p => p.EndsWith("root.txt", StringComparison.Ordinal));
        var deepIndex = results.FindIndex(static p => p.EndsWith("deep.txt", StringComparison.Ordinal));

        rootIndex.Should().BeLessThan(deepIndex, because: $"BFS must return 'root.txt' (index {rootIndex}) before 'deep.txt' (index {deepIndex}).");
    }

    /// <summary>
    /// Verifies that Should RespectMaxRecursionDepth When BfsTraversalUsed.
    /// </summary>
    [TestMethod]
    public void Should_RespectMaxRecursionDepth_When_BfsTraversalUsed() {
        using var env = new TestEnvironment();
        env.CreateFile("root.txt");
        env.CreateFile("level1/a.txt");
        env.CreateFile("level1/level2/b.txt");

        var engine = FileQueryRuntime.Create();

        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(Patterns: ["**", "!**/*.txt"]),
                RecurseSubdirectories: true,
                MaxRecursionDepth: 1,
                Traversal: new TraversalOptions(Strategy: TraversalStrategy.BreadthFirst)
            )
        );

        var results = engine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().HaveCount(2, because: "MaxRecursionDepth = 1 must include depth 0 and 1 only.");

        results.Should().Contain(static p => p.EndsWith("root.txt", StringComparison.Ordinal), "root.txt at depth 0 must be included.");
        results.Should().Contain(static p => p.EndsWith("a.txt", StringComparison.Ordinal), "a.txt at depth 1 must be included.");
        results.Should().NotContain(static p => p.EndsWith("b.txt", StringComparison.Ordinal), "b.txt at depth 2 must be excluded.");
    }

    /// <summary>
    /// Verifies that asynchronous BFS traversal produces the same results as synchronous BFS traversal.
    /// </summary>
    [TestMethod]
    public async Task BfsTraversal_AsyncMatchesSyncAsync() {
        using var env = new TestEnvironment();
        env.CreateFiles("a.txt", "sub/b.txt", "sub/deep/c.txt");

        var engine = FileQueryRuntime.Create();

        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(Patterns: ["**", "!**/*.txt"]),
                RecurseSubdirectories: true,
                Traversal: new TraversalOptions(Strategy: TraversalStrategy.BreadthFirst)
            )
        );

        var syncResults = engine.Execute(new(env.Root, options), TestContext.CancellationToken).Order().ToList();
        var asyncResults = await engine
            .ExecuteAsync(new(env.Root, options), TestContext.CancellationToken)
            .ToListAsync(TestContext.CancellationToken);
        asyncResults.Sort();

        asyncResults.Should().Equal(syncResults, because: "BFS async must match BFS sync when both results are sorted.");
    }

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test execution.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// BFS must honour <see cref="FileQueryOptions.MaxRecursionDepth"/> in the same
    /// way DFS does.
    /// </summary>
    [TestMethod]
    public void BfsTraversal_RespectsMaxRecursionDepth() {
        using var env = new TestEnvironment();
        env.CreateFile("root.txt");
        env.CreateFile("level1/a.txt");
        env.CreateFile("level1/level2/b.txt");

        var engine = FileQueryRuntime.Create();

        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(Patterns: ["**", "!**/*.txt"]),
                RecurseSubdirectories: true,
                MaxRecursionDepth: 1,
                Traversal: new TraversalOptions(Strategy: TraversalStrategy.BreadthFirst)
            )
        );

        var results = engine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().HaveCount(2, because: "MaxRecursionDepth = 1 must include depth 0 and 1 only.");

        results.Should().Contain(static p => p.EndsWith("root.txt", StringComparison.Ordinal), because: "root.txt at depth 0 must be included.");
        results.Should().Contain(static p => p.EndsWith("a.txt", StringComparison.Ordinal), because: "a.txt at depth 1 must be included.");
        results.Should().NotContain(static p => p.EndsWith("b.txt", StringComparison.Ordinal), because: "b.txt at depth 2 must be excluded.");
    }
}

/// <summary>
/// Tests for UNC path normalization in <see cref="PathUtilities"/>.
/// </summary>
/// <remarks>
/// UNC paths have the form <c>\\server\share\path</c> on Windows.
/// After normalization they must produce <c>//server/share/path</c>.
/// The leading double-slash must be preserved; collapsing it to a single slash
/// produces an invalid path that matchers cannot evaluate correctly.
/// </remarks>
[TestClass]
public sealed class PathUtilitiesUncTests {

    // ======================================================================
    // IsUncRoot structural cases
    // (documented in PathUtilities.IsUncRoot XML remarks)
    // ======================================================================

    /// <summary>
    /// A UNC path without a trailing slash is normalized with forward slashes
    /// and the leading double-slash is preserved.
    /// </summary>
    [TestMethod]
    public void Normalize_UncPath_NoTrailingSlash_LeadingDoubleSlashPreserved() {
        const string input = @"\\server\share\file.txt";
        const string expected = "//server/share/file.txt";

        PathUtilities.Normalize(input).Replace('\\', '/').Should().Be(expected, because: "Backslashes must become forward slashes and '//' must not be collapsed to '/'.");
    }

    /// <summary>
    /// A UNC root path with a trailing slash (<c>\\server\share\</c>) must preserve
    /// that trailing slash after normalization, because it identifies the root of the
    /// share — not a redundant separator.
    /// </summary>
    /// <remarks>
    /// <strong>Regression guard:</strong> the previous <c>IsUncRoot</c> implementation
    /// counted total slashes (== 3). <c>"//server/share/"</c> has 4 slashes, so
    /// <c>IsUncRoot</c> returned <see langword="false"/> and <c>TrimTrailingSlash</c>
    /// removed the final slash. This test failed before the structural-parsing fix.
    /// </remarks>
    /// <summary>Tests Normalize_UncRoot_WithTrailingSlash_SlashPreserved.</summary>
    [TestMethod]
    public void Normalize_UncRoot_WithTrailingSlash_SlashPreserved() {
        const string input = @"\\server\share\";
        const string expected = "//server/share/";

        PathUtilities.Normalize(input).Should().Be(expected, because: "A UNC root path's trailing slash must be preserved.");
    }

    /// <summary>
    /// A UNC root path without a trailing slash must not have one added.
    /// </summary>
    [TestMethod]
    public void Normalize_UncRoot_WithoutTrailingSlash_NoSlashAdded() {
        const string input = @"\\server\share";
        const string expected = "//server/share";

        PathUtilities.Normalize(input).Should().Be(expected);
    }

    /// <summary>
    /// A path below the UNC root (<c>//server/share/folder/</c>) must have its
    /// trailing slash trimmed — it is a non-root path.
    /// </summary>
    [TestMethod]
    public void Normalize_UncPath_BelowRoot_TrailingSlashTrimmed() {
        const string input = "//server/share/folder/";
        const string expected = "//server/share/folder";

        PathUtilities.Normalize(input).Should().Be(expected, because: "Trailing slash on a non-root UNC path must be trimmed.");
    }

    /// <summary>
    /// A deep UNC path (<c>//server/share/folder/file.txt</c>) must have
    /// all separators normalized and the double-slash preserved.
    /// </summary>
    [TestMethod]
    public void Normalize_DeepUncPath_NormalizedCorrectly() {
        const string input = @"\\server\share\project\src\Program.cs";
        const string expected = "//server/share/project/src/Program.cs";

        PathUtilities.Normalize(input).Should().Be(expected);
    }

    // ======================================================================
    // Duplicate internal slashes inside UNC paths
    // ======================================================================

    /// <summary>
    /// Internal duplicate slashes inside a UNC path must be collapsed while the
    /// leading <c>//</c> is preserved.
    /// </summary>
    [TestMethod]
    public void Normalize_UncPath_InternalDuplicateSlashes_Collapsed() {
        const string input = "//server//share//file.txt";
        const string expected = "//server/share/file.txt";

        PathUtilities.Normalize(input).Should().Be(expected, because: "Internal consecutive slashes must be collapsed; leading '//' must survive.");
    }

    /// <summary>
    /// When <c>trimTrailingSlash: false</c> is passed, a trailing slash on a
    /// non-root local path must be preserved.
    /// </summary>
    [TestMethod]
    public void Normalize_LocalPath_TrimTrailingSlashFalse_SlashPreserved() {
        const string input = @"C:\Users\Test\";
        const string expected = "C:/Users/Test/";

        PathUtilities.Normalize(input, trimTrailingSlash: false).Should().Be(expected, because: "trimTrailingSlash: false must preserve a trailing slash on non-root paths.");
    }

    /// <summary>
    /// When <c>trimTrailingSlash: false</c> is passed, a trailing slash on a
    /// non-root UNC path must be preserved.
    /// </summary>
    [TestMethod]
    public void Normalize_UncNonRootPath_TrimTrailingSlashFalse_SlashPreserved() {
        const string input = @"\\server\share\folder\";
        const string expected = "//server/share/folder/";

        PathUtilities.Normalize(input, trimTrailingSlash: false).Should().Be(expected, because: "trimTrailingSlash: false must preserve trailing slash on non-root UNC paths.");
    }

    /// <summary>
    /// The default value of <c>trimTrailingSlash</c> is <see langword="true"/>,
    /// so calling <c>Normalize</c> without the argument must trim trailing slashes
    /// from non-root paths — exactly as before the parameter was added.
    /// </summary>
    [TestMethod]
    public void Normalize_DefaultBehavior_TrimTrailingSlashIsTrue() {
        const string input = @"C:\Users\Test\";
        const string expected = "C:/Users/Test";

        PathUtilities.Normalize(input).Should().Be(expected, because: "Default behavior (trimTrailingSlash: true) must not be altered by adding the optional parameter.");
    }

    /// <summary>Tests Normalize_WindowsPath_BackslashesToForwardSlashes.</summary>
    [TestMethod]
    public void Normalize_WindowsPath_BackslashesToForwardSlashes() =>
        PathUtilities.Normalize(@"C:\Users\Test\file.txt").Should().Be("C:/Users/Test/file.txt");

    /// <summary>Tests Normalize_LocalPath_DuplicateSlashesCollapsed.</summary>
    [TestMethod]
    public void Normalize_LocalPath_DuplicateSlashesCollapsed() =>
        PathUtilities.Normalize(@"C:\\Users//Test\\file.txt").Should().Be("C:/Users/Test/file.txt");

    /// <summary>Tests Normalize_DriveRoot_TrailingSlashPreserved.</summary>
    [TestMethod]
    public void Normalize_DriveRoot_TrailingSlashPreserved() =>
        PathUtilities.Normalize("C:/").Should().Be("C:/");

    /// <summary>Tests Normalize_NullOrEmpty_ThrowsArgumentException.</summary>
    [TestMethod]
    public void Normalize_NullOrEmpty_ThrowsArgumentException() {
        FluentActions.Invoking(static () => PathUtilities.Normalize(null)).Should().ThrowExactly<ArgumentNullException>();
        FluentActions.Invoking(static () => PathUtilities.Normalize("")).Should().ThrowExactly<ArgumentException>();
    }
}
