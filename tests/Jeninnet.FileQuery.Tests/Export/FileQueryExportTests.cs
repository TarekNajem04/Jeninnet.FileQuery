//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Export;

/// <summary>
/// Tests result materialization: copying matched trees with policies, dry runs,
/// cancellation, and multi-root scoping.
/// </summary>
[TestClass]
public sealed class FileQueryExportTests {
    /// <summary>
    /// A nested tree is recreated byte-identical with counts and progress.
    /// </summary>
    [TestMethod]
    public void CopyTo_RecreatesTreeByteIdentical() {
        using var environment = CreateTree();
        using var destination = new TestEnvironment();
        var reported = new List<FileQueryCopyProgress>();
        var progress = new ImmediateProgress<FileQueryCopyProgress>(reported.Add);

        var result = FileQueryExport.CopyTo(
            absolutePaths: FileQuery.From(environment.Root).Execute(TestContext.CancellationToken),
            sourceRoot: environment.Root,
            destination: Path.Combine(destination.Root, "out"),
            options: null,
            progress: progress,
            cancellationToken: TestContext.CancellationToken
        );

        result.DryRun.Should().BeFalse();
        result.FilesCopied.Should().Be(3);
        result.BytesCopied.Should().Be(TotalBytes(environment));
        ReadBytes(destination.Root, "out/a.txt").SequenceEqual(ReadBytes(environment.Root, "a.txt")).Should().BeTrue();
        ReadBytes(destination.Root, "out/sub/b.txt").SequenceEqual(ReadBytes(environment.Root, "sub/b.txt")).Should().BeTrue();
        ReadBytes(destination.Root, "out/sub/deep/c.bin").SequenceEqual(ReadBytes(environment.Root, "sub/deep/c.bin")).Should().BeTrue();
        reported.Should().HaveCount(3);
        reported[^1].FilesCopied.Should().Be(3);
    }

    /// <summary>
    /// The default policy fails instead of overwriting an existing destination file.
    /// </summary>
    [TestMethod]
    public void CopyTo_FailsByDefault_WhenDestinationExists() {
        using var environment = CreateTree();
        using var destination = new TestEnvironment();
        var target = Path.Combine(destination.Root, "out", "a.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "stale");

        FluentActions.Invoking(
                () => FileQueryExport.CopyTo(
                    absolutePaths: FileQuery.From(environment.Root).Execute(TestContext.CancellationToken),
                    sourceRoot: environment.Root,
                    destination: Path.Combine(destination.Root, "out"),
                    cancellationToken: TestContext.CancellationToken
                )
            )
            .Should().Throw<IOException>();
    }

    /// <summary>
    /// Skip leaves existing files untouched and excludes them from the counts.
    /// </summary>
    [TestMethod]
    public void CopyTo_SkipsExisting_WhenPolicyIsSkip() {
        using var environment = CreateTree();
        using var destination = new TestEnvironment();
        var target = Path.Combine(destination.Root, "out", "a.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "stale");

        var result = FileQueryExport.CopyTo(
            absolutePaths: FileQuery.From(environment.Root).Execute(TestContext.CancellationToken),
            sourceRoot: environment.Root,
            destination: Path.Combine(destination.Root, "out"),
            options: new FileQueryCopyOptions(Policy: FileQueryCopyPolicy.Skip),
            cancellationToken: TestContext.CancellationToken
        );

        result.FilesCopied.Should().Be(2);
        File.ReadAllText(target).Should().Be("stale");
    }

    /// <summary>
    /// Overwrite replaces existing destination files.
    /// </summary>
    [TestMethod]
    public void CopyTo_ReplacesExisting_WhenPolicyIsOverwrite() {
        using var environment = CreateTree();
        using var destination = new TestEnvironment();
        var target = Path.Combine(destination.Root, "out", "a.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "stale");

        var result = FileQueryExport.CopyTo(
            absolutePaths: FileQuery.From(environment.Root).Execute(TestContext.CancellationToken),
            sourceRoot: environment.Root,
            destination: Path.Combine(destination.Root, "out"),
            options: new FileQueryCopyOptions(Policy: FileQueryCopyPolicy.Overwrite),
            cancellationToken: TestContext.CancellationToken
        );

        result.FilesCopied.Should().Be(3);
        File.ReadAllText(target).Should().Be("alpha");
    }

    /// <summary>
    /// A dry run counts files and bytes without writing anything.
    /// </summary>
    [TestMethod]
    public void CopyTo_DryRun_CountsWithoutWriting() {
        using var environment = CreateTree();
        using var destination = new TestEnvironment();
        var output = Path.Combine(destination.Root, "out");

        var result = FileQueryExport.CopyTo(
            absolutePaths: FileQuery.From(environment.Root).Execute(TestContext.CancellationToken),
            sourceRoot: environment.Root,
            destination: output,
            options: new FileQueryCopyOptions(DryRun: true),
            cancellationToken: TestContext.CancellationToken
        );

        result.DryRun.Should().BeTrue();
        result.FilesCopied.Should().Be(3);
        result.BytesCopied.Should().Be(TotalBytes(environment));
        Directory.Exists(output).Should().BeFalse();
    }

    /// <summary>
    /// Cancellation stops the export without leaving a truncated in-flight file.
    /// </summary>
    [TestMethod]
    public void CopyTo_CancelsWithoutPartialFile() {
        using var environment = CreateTree();
        using var destination = new TestEnvironment();
        var output = Path.Combine(destination.Root, "out");
        using var cancellation = new CancellationTokenSource();
        var gate = new CancelAfterProgress(cancellation, count: 1);

        FluentActions.Invoking(() => FileQueryExport.CopyTo(
                FileQuery.From(environment.Root).Execute(TestContext.CancellationToken),
                environment.Root,
                output,
                progress: gate,
                cancellationToken: cancellation.Token))
            .Should().Throw<OperationCanceledException>();

        Directory.GetFiles(output, "*", SearchOption.AllDirectories).Should().HaveCount(1);
        Directory.GetFiles(output, "*.tmp", SearchOption.AllDirectories).Should().BeEmpty();
    }

    /// <summary>
    /// Multi-root batch entries land below the right subtree via their own roots.
    /// </summary>
    [TestMethod]
    public void CopyTo_ScopesBatchEntriesByRoot() {
        using var first = new TestEnvironment();
        first.CreateFile("one/a.txt", "first");
        using var second = new TestEnvironment();
        second.CreateFile("two/a.txt", "second");
        using var destination = new TestEnvironment();

        var batch = FileQueryBatch.From(FileQuery.From(first.Root), FileQuery.From(second.Root));
        var result = FileQueryExport.CopyTo(
            entries: batch.ExecuteEntries(cancellationToken: TestContext.CancellationToken),
            destination: Path.Combine(destination.Root, "out"),
            cancellationToken: TestContext.CancellationToken
        );

        result.FilesCopied.Should().Be(2);
        File.ReadAllText(Path.Combine(destination.Root, "out", "one", "a.txt")).Should().Be("first");
        File.ReadAllText(Path.Combine(destination.Root, "out", "two", "a.txt")).Should().Be("second");
    }

    /// <summary>
    /// A path outside the source root is rejected instead of escaping the destination.
    /// </summary>
    [TestMethod]
    public void CopyTo_RejectsEscapingPaths() {
        using var environment = CreateTree();
        using var destination = new TestEnvironment();

        FluentActions.Invoking(
                () => FileQueryExport.CopyTo(
                    absolutePaths: [Path.Combine(Path.GetTempPath(), "elsewhere.txt")],
                    sourceRoot: environment.Root,
                    destination: Path.Combine(destination.Root, "out"),
                    cancellationToken: TestContext.CancellationToken
                )
            )
            .Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// Creates a nested tree with text and binary content.
    /// </summary>
    /// <returns>The initialized test environment.</returns>
    private static TestEnvironment CreateTree() {
        var environment = new TestEnvironment();
        environment.CreateFile("a.txt", "alpha");
        environment.CreateFile("sub/b.txt", "beta");
        environment.CreateDirectory("sub/deep");
        File.WriteAllBytes(Path.Combine(environment.Root, "sub", "deep", "c.bin"), [1, 2, 3, 4, 5]);

        return environment;
    }

    /// <summary>
    /// Sums the source bytes of the tree files.
    /// </summary>
    /// <param name="environment">The test environment.</param>
    /// <returns>The total byte count.</returns>
    private static long TotalBytes(TestEnvironment environment) =>
        ReadBytes(environment.Root, "a.txt").Length +
        ReadBytes(environment.Root, "sub/b.txt").Length +
        ReadBytes(environment.Root, "sub/deep/c.bin").Length;

    /// <summary>
    /// Reads a file below an environment root as bytes.
    /// </summary>
    /// <param name="root">The environment root.</param>
    /// <param name="relative">The forward-slash relative path.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] ReadBytes(string root, string relative) =>
        File.ReadAllBytes(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>
    /// Cancels a token source after a fixed number of synchronous progress reports.
    /// </summary>
    /// <param name="source">The token source to cancel.</param>
    /// <param name="count">The report count that triggers cancellation.</param>
    private sealed class CancelAfterProgress(CancellationTokenSource source, int count) : IProgress<FileQueryCopyProgress> {
        private int _seen;

        /// <summary>
        /// Records a report and cancels once the threshold is reached.
        /// </summary>
        /// <param name="value">The progress snapshot.</param>
        public void Report(FileQueryCopyProgress value) {
            _seen++;

            if(_seen >= count) {
                source.Cancel();
            }
        }
    }

    /// <summary>
    /// Reports progress synchronously on the calling thread.
    /// </summary>
    /// <typeparam name="T">The progress payload.</typeparam>
    /// <param name="handler">The handler invoked for every report.</param>
    private sealed class ImmediateProgress<T>(Action<T> handler) : IProgress<T> {
        /// <summary>
        /// Invokes the handler inline.
        /// </summary>
        /// <param name="value">The progress value.</param>
        public void Report(T value) => handler(value);
    }

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;
}
