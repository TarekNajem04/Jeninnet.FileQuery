//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Traversal;

/// <summary>
/// Tests the optional traversal safety budgets: boundary semantics, kinds, and validation.
/// </summary>
[TestClass]
public sealed class SafetyBudgetTests {
    /// <summary>
    /// Negative budgets are rejected at Build time.
    /// </summary>
    [TestMethod]
    public void WithLimits_RejectsNegativeBudgets() {
        using var environment = new TestEnvironment();

        FluentActions.Invoking(() => FileQuery.From(environment.Root)
                .WithLimits(new FileQueryLimits(MaxEntries: -1))
                .Build())
            .Should().ThrowExactly<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => FileQuery.From(environment.Root)
                .WithLimits(new FileQueryLimits(MaxTotalBytes: -1))
                .Build())
            .Should().ThrowExactly<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => FileQuery.From(environment.Root)
                .WithLimits(new FileQueryLimits(MaxDuration: TimeSpan.FromSeconds(-1)))
                .Build())
            .Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    /// <summary>
    /// Exactly at the entry limit succeeds; one past it throws with the Entries kind.
    /// </summary>
    [TestMethod]
    public void MaxEntries_AtLimitSucceeds_OverLimitThrows() {
        using var environment = new TestEnvironment();
        environment.CreateFiles("a.txt", "b.txt", "c.txt");

        var atLimit = FileQuery.From(environment.Root)
            .WithLimits(new FileQueryLimits(MaxEntries: 3))
            .Execute(TestContext.CancellationToken)
            .ToList();
        atLimit.Should().HaveCount(3);

        var exception = FluentActions.Invoking(
            () => _ = FileQuery.From(environment.Root)
                               .WithLimits(new FileQueryLimits(MaxEntries: 2))
                               .Execute(TestContext.CancellationToken)
                               .ToList()
            )
            .Should().ThrowExactly<FileQueryLimitExceededException>();
        exception.Which.Kind.Should().Be(FileQueryLimitKind.Entries);
    }

    /// <summary>
    /// Exactly at the byte limit succeeds; one byte past it throws with the Bytes kind.
    /// </summary>
    [TestMethod]
    public void MaxTotalBytes_AtLimitSucceeds_OverLimitThrows() {
        using var environment = new TestEnvironment();
        environment.CreateFile("a.txt", "12345");
        environment.CreateFile("b.txt", "67890");

        var atLimit = FileQuery.From(environment.Root)
            .WithLimits(new FileQueryLimits(MaxTotalBytes: 10))
            .Execute(TestContext.CancellationToken)
            .ToList();
        atLimit.Should().HaveCount(2);

        var exception = FluentActions.Invoking(
            () => _ = FileQuery.From(environment.Root)
                               .WithLimits(new FileQueryLimits(MaxTotalBytes: 9))
                               .Execute(TestContext.CancellationToken)
                               .ToList()
            )
            .Should().ThrowExactly<FileQueryLimitExceededException>();
        exception.Which.Kind.Should().Be(FileQueryLimitKind.Bytes);
    }

    /// <summary>
    /// A one-tick duration budget trips on the first examined entry.
    /// </summary>
    [TestMethod]
    public void MaxDuration_TinyBudget_ThrowsWithDurationKind() {
        using var environment = new TestEnvironment();

        for(var i = 0; i < 50; i++) {
            environment.CreateFile($"f{i}.txt", "x");
        }

        var exception = FluentActions.Invoking(
                () => _ = FileQuery.From(environment.Root)
                                   .WithLimits(new FileQueryLimits(MaxDuration: TimeSpan.FromTicks(1)))
                                   .Execute(TestContext.CancellationToken)
                                   .ToList()
            )
            .Should().ThrowExactly<FileQueryLimitExceededException>();
        exception.Which.Kind.Should().Be(FileQueryLimitKind.Duration);
    }

    /// <summary>
    /// Budgets are enforced on the async path as well.
    /// </summary>
    [TestMethod]
    public async Task MaxEntries_AppliesOnAsyncPathAsync() {
        using var environment = new TestEnvironment();
        environment.CreateFiles("a.txt", "b.txt", "c.txt");

        FileQueryLimitExceededException? caught = null;
        var seen = 0;

        try {
            await foreach(var result in FileQuery.From(environment.Root)
                               .WithLimits(new FileQueryLimits(MaxEntries: 1))
                               .ExecuteAsync(TestContext.CancellationToken)
                               .ConfigureAwait(false)) {
                _ = result;
                seen++;
            }
        }
        catch(FileQueryLimitExceededException exception) {
            caught = exception;
        }

        seen.Should().Be(1);
        caught.Should().NotBeNull();
        caught!.Kind.Should().Be(FileQueryLimitKind.Entries);
    }

    /// <summary>
    /// A null limits argument is rejected by the setter.
    /// </summary>
    [TestMethod]
    public void WithLimits_Null_ThrowsArgumentNullException() {
        using var environment = new TestEnvironment();

        FluentActions.Invoking(() => FileQuery.From(environment.Root).WithLimits(null!))
            .Should().ThrowExactly<ArgumentNullException>();
    }

    /// <summary>
    /// A zero entry budget trips before the first entry is yielded.
    /// </summary>
    [TestMethod]
    public void MaxEntries_Zero_TripsBeforeFirstYield() {
        using var environment = new TestEnvironment();
        environment.CreateFile("a.txt", "x");
        var seen = 0;
        FileQueryLimitExceededException? caught = null;

        try {
            foreach(var _ in FileQuery.From(environment.Root)
                         .WithLimits(new FileQueryLimits(MaxEntries: 0))
                         .Execute(TestContext.CancellationToken)) {
                seen++;
            }
        }
        catch(FileQueryLimitExceededException exception) {
            caught = exception;
        }

        seen.Should().Be(0);
        caught.Should().NotBeNull();
        caught!.Kind.Should().Be(FileQueryLimitKind.Entries);
    }

    /// <summary>
    /// The byte budget trips on the async path with the Bytes kind.
    /// </summary>
    [TestMethod]
    public async Task MaxTotalBytes_AppliesOnAsyncPathAsync() {
        using var environment = new TestEnvironment();
        environment.CreateFile("a.txt", "12345");
        environment.CreateFile("b.txt", "67890");
        FileQueryLimitExceededException? caught = null;
        var seen = 0;

        try {
            await foreach(var _ in FileQuery.From(environment.Root)
                                 .WithLimits(new FileQueryLimits(MaxTotalBytes: 6))
                                 .ExecuteAsync(TestContext.CancellationToken)
                                 .ConfigureAwait(false)) {
                seen++;
            }
        }
        catch(FileQueryLimitExceededException exception) {
            caught = exception;
        }

        seen.Should().Be(1);
        caught.Should().NotBeNull();
        caught!.Kind.Should().Be(FileQueryLimitKind.Bytes);
    }

    /// <summary>
    /// The duration budget trips on the async path with the Duration kind.
    /// </summary>
    [TestMethod]
    public async Task MaxDuration_AppliesOnAsyncPathAsync() {
        using var environment = new TestEnvironment();

        for(var i = 0; i < 50; i++) {
            environment.CreateFile($"f{i}.txt", "x");
        }

        FileQueryLimitExceededException? caught = null;
        var seen = 0;

        try {
            await foreach(var _ in FileQuery.From(environment.Root)
                                 .WithLimits(new FileQueryLimits(MaxDuration: TimeSpan.FromTicks(1)))
                                 .ExecuteAsync(TestContext.CancellationToken)
                                 .ConfigureAwait(false)) {
                seen++;
            }
        }
        catch(FileQueryLimitExceededException exception) {
            caught = exception;
        }

        _ = seen;
        caught.Should().NotBeNull();
        caught!.Kind.Should().Be(FileQueryLimitKind.Duration);
    }

    /// <summary>
    /// Budgets also bound the entries API.
    /// </summary>
    [TestMethod]
    public void MaxEntries_AppliesToExecuteEntries() {
        using var environment = new TestEnvironment();
        environment.CreateFiles("a.txt", "b.txt", "c.txt");

        var exception = FluentActions.Invoking(() => _ = FileQuery.From(environment.Root)
                .WithLimits(new FileQueryLimits(MaxEntries: 2))
                .ExecuteEntries(TestContext.CancellationToken)
                .ToList())
            .Should().ThrowExactly<FileQueryLimitExceededException>();
        exception.Which.Kind.Should().Be(FileQueryLimitKind.Entries);
    }

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;
}
