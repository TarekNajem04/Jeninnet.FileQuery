//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Traversal;

/// <summary>
/// Tests the safe traversal preset: cycle-safe links, skipped inaccessible entries,
/// and skipped recoverable errors — without touching any other configured option.
/// </summary>
[TestClass]
public sealed class SafeDefaultsTests {
    /// <summary>
    /// The preset assigns exactly the three safe options.
    /// </summary>
    [TestMethod]
    public void WithSafeDefaults_AssignsSafeOptions() {
        using var environment = new TestEnvironment();
        var query = FileQueryBuilder.From(environment.Root)
            .WithSafeDefaults()
            .Build();

        query.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.FollowWithCycleDetection);
        query.Options.IgnoreInaccessible.Should().BeTrue();
        query.Options.ErrorRecovery.Should().Be(FileQueryErrorRecoveryOptions.Skip);
    }

    /// <summary>
    /// The preset preserves the traversal strategy and every other configured option.
    /// </summary>
    [TestMethod]
    public void WithSafeDefaults_PreservesOtherOptions() {
        using var environment = new TestEnvironment();
        var query = FileQueryBuilder.From(environment.Root)
            .Where(PatternKind.Glob, ["**/*.txt"])
            .WithMaxDepth(2)
            .WithTraversal(new TraversalOptions(Strategy: TraversalStrategy.BreadthFirst))
            .WithSafeDefaults()
            .Build();

        query.Options.Traversal.Strategy.Should().Be(TraversalStrategy.BreadthFirst);
        query.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.FollowWithCycleDetection);
        query.Options.MaxRecursionDepth.Should().Be(2);
        query.Options.PatternInput.TypedPatterns.Should().ContainKey(PatternKind.Glob);
    }

    /// <summary>
    /// Assignment is per-option last-writer-wins in both orders.
    /// </summary>
    [TestMethod]
    public void WithSafeDefaults_LastWriterWins() {
        using var first = new TestEnvironment();
        var explicitAfter = FileQueryBuilder.From(first.Root)
            .WithSafeDefaults()
            .WithTraversal(new TraversalOptions(SymlinkPolicy: SymlinkPolicy.Ignore))
            .Build();

        explicitAfter.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.Ignore);
        explicitAfter.Options.IgnoreInaccessible.Should().BeTrue();

        using var second = new TestEnvironment();
        var presetAfter = FileQueryBuilder.From(second.Root)
            .IgnoreInaccessible(false)
            .WithTraversal(new TraversalOptions(SymlinkPolicy: SymlinkPolicy.Follow))
            .WithSafeDefaults()
            .Build();

        presetAfter.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.FollowWithCycleDetection);
        presetAfter.Options.IgnoreInaccessible.Should().BeTrue();
    }

    /// <summary>
    /// Applying the preset twice is identical to applying it once.
    /// </summary>
    [TestMethod]
    public void WithSafeDefaults_IsIdempotent() {
        using var environment = new TestEnvironment();
        var once = FileQueryBuilder.From(environment.Root).WithSafeDefaults().Build();
        var twice = FileQueryBuilder.From(environment.Root).WithSafeDefaults().WithSafeDefaults().Build();

        twice.Options.Traversal.Should().Be(once.Options.Traversal);
        twice.Options.IgnoreInaccessible.Should().BeTrue();
        twice.Options.ErrorRecovery.Should().Be(once.Options.ErrorRecovery);
    }

    /// <summary>
    /// A cyclic symlink tree terminates through the preset with each file reported once.
    /// </summary>
    [TestMethod]
    public void WithSafeDefaults_TerminatesOnCyclicTree() {
        using var environment = new TestEnvironment();
        var dirA = environment.CreateDirectory("a");
        environment.CreateFile("a/file1.txt");
        Directory.CreateSymbolicLink(Path.Combine(dirA, "link_to_a"), dirA);

        var results = FileQueryBuilder.From(environment.Root)
            .WithSafeDefaults()
            .Execute(TestContext.CancellationToken)
            .ToList();

        results.Should().HaveCount(1);
        results[0].Should().EndWith("file1.txt");
    }

    /// <summary>
    /// The preset applies on the async path: a cyclic tree terminates with each file once.
    /// </summary>
    [TestMethod]
    public async Task WithSafeDefaults_Async_TerminatesOnCyclicTreeAsync() {
        using var environment = new TestEnvironment();
        var dirA = environment.CreateDirectory("a");
        environment.CreateFile("a/file1.txt");
        Directory.CreateSymbolicLink(Path.Combine(dirA, "link_to_a"), dirA);
        var results = new List<string>();

        await foreach(var result in FileQueryBuilder.From(environment.Root)
                           .WithSafeDefaults()
                           .ExecuteAsync(TestContext.CancellationToken)
                           .ConfigureAwait(false)) {
            results.Add(result);
        }

        results.Should().HaveCount(1);
        results[0].Should().EndWith("file1.txt");
    }

    /// <summary>
    /// The preset and the policy setter preserve an explicitly configured <c>UseAsync</c> flag.
    /// </summary>
    [TestMethod]
    public void PolicySetters_PreserveUseAsyncFlag() {
        using var environment = new TestEnvironment();

        var preset = FileQueryBuilder.From(environment.Root)
            .WithTraversal(new TraversalOptions(UseAsync: false))
            .WithSafeDefaults()
            .Build();
        var setter = FileQueryBuilder.From(environment.Root)
            .WithTraversal(new TraversalOptions(UseAsync: false))
            .WithSymlinkPolicy(SymlinkPolicy.Ignore)
            .Build();

        preset.Options.Traversal.UseAsync.Should().BeFalse();
        setter.Options.Traversal.UseAsync.Should().BeFalse();
        setter.Options.Traversal.SymlinkPolicy.Should().Be(SymlinkPolicy.Ignore);
    }

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;
}
