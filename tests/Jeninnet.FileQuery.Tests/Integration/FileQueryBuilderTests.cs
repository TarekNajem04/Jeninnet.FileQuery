//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Integration;

/// <summary>
/// Tests for the file query builder configuration and option-setting methods.
/// </summary>
[TestClass]
public sealed class FileQueryBuilderTests : IDisposable {
    private string _tempRoot = string.Empty;
    private TestEnvironment? _env;

    /// <summary>
    /// Verifies that Init.
    /// </summary>
    [TestInitialize]
    public void Init() {
        _env = new TestEnvironment();
        _tempRoot = _env.Root;
    }

    /// <summary>
    /// Verifies that Dispose.
    /// </summary>
    public void Dispose() {
        _env?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Verifies that the Where method adds patterns for the specified pattern kind.
    /// </summary>
    [TestMethod]
    public void Should_AddPatterns_When_WhereCalledWithPatternKindAndList() {
        // Arrange
        var builder = FileQuery.From(_tempRoot);
        var patterns = new List<string> { "*.txt", "*.log" };

        // Act
        builder.Where(PatternKind.Glob, patterns);
        var query = builder.Build();

        // Assert
        query.Options.PatternInput.TypedPatterns.Should().NotBeNull();
        query.Options.PatternInput.TypedPatterns.ContainsKey(PatternKind.Glob).Should().BeTrue();
        query.Options.PatternInput.TypedPatterns[PatternKind.Glob].Should().BeEquivalentTo(patterns);
    }

    /// <summary>
    /// Verifies that UsingHybrid sets the interpretation mode to hybrid.
    /// </summary>
    [TestMethod]
    public void Should_SetMatchingModeToHybrid_When_UsingHybridCalled() {
        // Arrange
        var builder = FileQuery.From(_tempRoot);

        // Act
        builder.UsingHybrid();
        var query = builder.Build();

        // Assert
        query.Options.PatternInput.InterpretationMode.Should().Be(PatternInterpretationMode.Hybrid);
    }

    /// <summary>
    /// Verifies that UsingGitIgnore sets the pattern matching mode to gitignore.
    /// </summary>
    [TestMethod]
    public void Should_SetMatchingModeToGitIgnore_When_UsingGitIgnoreCalled() {
        // Arrange
        var builder = FileQuery.From(_tempRoot);

        // Act
        builder.UsingGitIgnore();
        var query = builder.Build();

        // Assert
        query.Options.PatternMatchingMode.Should().Be(PatternMatchingMode.GitIgnore);
    }

    /// <summary>
    /// Verifies that UsingGlob sets the pattern matching mode to glob.
    /// </summary>
    [TestMethod]
    public void Should_SetMatchingModeToGlob_When_UsingGlobCalled() {
        // Arrange
        var builder = FileQuery.From(_tempRoot);

        // Act
        builder.UsingGlob();
        var query = builder.Build();

        // Assert
        query.Options.PatternMatchingMode.Should().Be(PatternMatchingMode.Glob);
    }

    /// <summary>
    /// Verifies that UsingRegex sets the pattern matching mode to regex.
    /// </summary>
    [TestMethod]
    public void Should_SetMatchingModeToRegex_When_UsingRegexCalled() {
        // Arrange
        var builder = FileQuery.From(_tempRoot);

        // Act
        builder.UsingRegex();
        var query = builder.Build();

        // Assert
        query.Options.PatternMatchingMode.Should().Be(PatternMatchingMode.Regex);
    }

    /// <summary>
    /// Verifies that WithRecursion updates the recurse subdirectories option.
    /// </summary>
    [TestMethod]
    public void Should_UpdateRecurseSubdirectories_When_WithRecursionCalled() {
        // Arrange
        var builder = FileQuery.From(_tempRoot);

        // Act
        builder.WithRecursion(false);
        var query = builder.Build();

        // Assert
        query.Options.RecurseSubdirectories.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that WithoutRecursion sets recurse subdirectories to false.
    /// </summary>
    [TestMethod]
    public void Should_SetRecurseSubdirectoriesToFalse_When_WithoutRecursionCalled() {
        // Arrange
        var builder = FileQuery.From(_tempRoot);

        // Act
        builder.WithoutRecursion();
        var query = builder.Build();

        // Assert
        query.Options.RecurseSubdirectories.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that IgnoreCase updates the case sensitivity option to insensitive.
    /// </summary>
    [TestMethod]
    public void Should_UpdateCaseSensitivity_When_IgnoreCaseCalled() {
        // Arrange
        var builder = FileQuery.From(_tempRoot);

        // Act
        builder.IgnoreCase(true);
        var query = builder.Build();

        // Assert
        query.Options.CaseSensitivity.Should().Be(CaseSensitivity.Insensitive);
    }

    /// <summary>
    /// Verifies that conflicting mode and pattern kind combinations throw an invalid operation exception.
    /// </summary>
    [TestMethod]
    public void Should_ThrowInvalidOperationException_When_ModeAndKindConflict() {
        // Test GitIgnore mode conflicts
        var builder1 = FileQuery.From(_tempRoot).UsingGitIgnore();
        FluentActions.Invoking(() => builder1.Where(PatternKind.Glob, ["*.txt"])).Should().Throw<InvalidOperationException>();

        var builder2 = FileQuery.From(_tempRoot).UsingGitIgnore();
        FluentActions.Invoking(() => builder2.Where(PatternKind.Regex, [".*"])).Should().Throw<InvalidOperationException>();

        // Test Glob mode conflicts
        var builder3 = FileQuery.From(_tempRoot).UsingGlob();
        FluentActions.Invoking(() => builder3.Where(PatternKind.GitIgnore, ["*.txt"])).Should().Throw<InvalidOperationException>();

        var builder4 = FileQuery.From(_tempRoot).UsingGlob();
        FluentActions.Invoking(() => builder4.Where(PatternKind.Regex, [".*"])).Should().Throw<InvalidOperationException>();

        // Test Regex mode conflicts
        var builder5 = FileQuery.From(_tempRoot).UsingRegex();
        FluentActions.Invoking(() => builder5.Where(PatternKind.GitIgnore, ["*.txt"])).Should().Throw<InvalidOperationException>();

        var builder6 = FileQuery.From(_tempRoot).UsingRegex();
        FluentActions.Invoking(() => builder6.Where(PatternKind.Glob, ["*.txt"])).Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// Verifies that hybrid mode accepts all pattern kinds without throwing.
    /// </summary>
    [TestMethod]
#pragma warning disable S2699
    public void Should_HandleAllPatternKinds_When_HybridMode() {
        // Arrange
        var builder = FileQuery.From(_tempRoot);
        builder.UsingHybrid();

        // Act & Assert
        builder.Where(PatternKind.Glob, ["*"]);
        builder.Where(PatternKind.Regex, [".*"]);
        builder.Where(PatternKind.GitIgnore, ["node_modules/"]);
    }
#pragma warning restore S2699

    /// <summary>
    /// Verifies that building a query with a null or empty root path throws an invalid operation exception.
    /// </summary>
    [TestMethod]
    public void Should_Throw_When_RootPathIsNullOrEmpty() {
        var builder = new FileQueryBuilder("   ", FileSystem.Instance);
        FluentActions.Invoking(() => builder.Build()).Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// Verifies that building a query with a non-existent root path throws a directory not found exception.
    /// </summary>
    [TestMethod]
    public void Should_Throw_When_RootPathDoesNotExist() {
        var builder = FileQuery.From(Path.Combine(_tempRoot, "does-not-exist"));
        FluentActions.Invoking(() => builder.Build()).Should().Throw<DirectoryNotFoundException>();
    }

    /// <summary>
    /// Initializes the test environment.
    /// </summary>
    public void Init_Core() {
        _tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempRoot);
    }

    /// <summary>
    /// Cleans up the test environment.
    /// </summary>
    [TestCleanup]
    public void Cleanup() {
        if(Directory.Exists(_tempRoot)) {
            Directory.Delete(_tempRoot, true);
        }
    }

    /// <summary>Tests WithMaxDepth_ShouldUpdateDepth_AndRejectInvalidValues.</summary>
    [TestMethod]
    public void WithMaxDepth_ShouldUpdateDepth_AndRejectInvalidValues() {
        var query = FileQuery.From(_tempRoot)
            .WithMaxDepth(2)
            .Build();

        query.Options.MaxRecursionDepth.Should().Be(2);

        FluentActions.Invoking(() => FileQuery.From(_tempRoot).WithMaxDepth(-2)).Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    /// <summary>Tests WithTraversal_ShouldApplyStrategyAndSymlinkPolicy.</summary>
    [TestMethod]
    public void WithTraversal_ShouldApplyStrategyAndSymlinkPolicy() {
        var traversal = new TraversalOptions(
            Strategy: TraversalStrategy.BreadthFirst,
            SymlinkPolicy: SymlinkPolicy.FollowWithCycleDetection);

        var query = FileQuery.From(_tempRoot)
            .WithTraversal(traversal)
            .Build();

        query.Options.Traversal.Strategy.Should().Be(TraversalStrategy.BreadthFirst);
        query.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.FollowWithCycleDetection);
        FluentActions.Invoking(() => FileQuery.From(_tempRoot).WithTraversal(null!)).Should().ThrowExactly<ArgumentNullException>();
    }

    /// <summary>Tests WithSymlinkPolicy_ShouldPreserveStrategyAndRejectInvalidValues.</summary>
    [TestMethod]
    public void WithSymlinkPolicy_ShouldPreserveStrategyAndRejectInvalidValues() {
        var query = FileQuery.From(_tempRoot)
            .WithTraversal(new TraversalOptions(Strategy: TraversalStrategy.BreadthFirst))
            .WithSymlinkPolicy(SymlinkPolicy.FollowWithCycleDetection)
            .Build();

        query.Options.Traversal.Strategy.Should().Be(TraversalStrategy.BreadthFirst);
        query.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.FollowWithCycleDetection);

        FluentActions.Invoking(() => FileQuery.From(_tempRoot).WithSymlinkPolicy((SymlinkPolicy)200))
            .Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    /// <summary>Tests WithSymlinkPolicy_ShouldComposeWithWithTraversalAndSafeDefaults.</summary>
    [TestMethod]
    public void WithSymlinkPolicy_ShouldComposeWithWithTraversalAndSafeDefaults() {
        var safeAfterPolicy = FileQuery.From(_tempRoot)
            .WithSymlinkPolicy(SymlinkPolicy.Follow)
            .WithSafeDefaults()
            .Build();

        safeAfterPolicy.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.FollowWithCycleDetection);

        var policyAfterSafe = FileQuery.From(_tempRoot)
            .WithSafeDefaults()
            .WithSymlinkPolicy(SymlinkPolicy.Ignore)
            .Build();

        policyAfterSafe.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.Ignore);
        policyAfterSafe.Options.IgnoreInaccessible.Should().BeTrue();

        var traversalAfterPolicy = FileQuery.From(_tempRoot)
            .WithSymlinkPolicy(SymlinkPolicy.FollowWithCycleDetection)
            .WithTraversal(new TraversalOptions(
                Strategy: TraversalStrategy.BreadthFirst,
                SymlinkPolicy: SymlinkPolicy.Ignore))
            .Build();

        traversalAfterPolicy.Options.Traversal.Strategy.Should().Be(TraversalStrategy.BreadthFirst);
        traversalAfterPolicy.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.Ignore);
    }

    /// <summary>Tests IgnoreInaccessible_ShouldUpdateOptionAndDefaultRecovery_WhenDisabled.</summary>
    [TestMethod]
    public void IgnoreInaccessible_ShouldUpdateOptionAndDefaultRecovery_WhenDisabled() {
        var explicitFalse = FileQuery.From(_tempRoot)
            .IgnoreInaccessible(false)
            .Build();

        explicitFalse.Options.IgnoreInaccessible.Should().BeFalse();
        explicitFalse.Options.ErrorRecovery.Action.Should().Be(FileQueryErrorAction.Abort);

        var defaulted = FileQuery.From(_tempRoot).Build();

        defaulted.Options.IgnoreInaccessible.Should().BeTrue();
        defaulted.Options.ErrorRecovery.Action.Should().Be(FileQueryErrorAction.Skip);
    }
}
