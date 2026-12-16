//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.CommandLine;
using System.Text;

namespace Jeninnet.FileQuery.Tool.Tests;

/// <summary>
/// Tests the <c>--watch</c> and <c>--copy-to</c> execution modes added for CLI parity.
/// </summary>
[TestClass]
public sealed class WatchCopyTests {
    /// <summary>
    /// Verifies that <c>--copy-to</c> exports the matched tree and prints a summary.
    /// </summary>
    [TestMethod]
    public void Run_ShouldExportCopiedTree_WhenCopyToIsRequested() {
        using var environment = CreateEnvironment();
        using var destination = new TestEnvironment();
        var output = Path.Combine(destination.Root, "out");

        var result = Run("--root", environment.Root, "--patterns", "**;!*.cs", "--copy-to", output);

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("copied: 2 files");
        File.ReadAllText(Path.Combine(output, "src", "c.cs")).Should().Be("class C1");
        File.ReadAllText(Path.Combine(output, "src", "nested", "d.cs")).Should().Be("class D");
        File.Exists(Path.Combine(output, "a.txt")).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that <c>--copy-to</c> conflicts with one-shot output modes.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenCopyToIsCombinedWithCount() {
        using var environment = CreateEnvironment();

        var result = Run("--root", environment.Root, "--copy-to", Path.Combine(environment.Root, "out"), "--count");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("--copy-to cannot be combined");
    }

    /// <summary>
    /// Verifies that safety budget flags map onto the request limits.
    /// </summary>
    [TestMethod]
    public void Request_ShouldMapSafetyBudgets() {
        var request = ParseRequest("--max-entries", "5", "--max-bytes", "100", "--max-duration-seconds", "30");

        request.Limits.Should().NotBeNull();
        request.Limits!.MaxEntries.Should().Be(5);
        request.Limits.MaxTotalBytes.Should().Be(100);
        request.Limits.MaxDuration.Should().Be(TimeSpan.FromSeconds(30));
    }

    /// <summary>
    /// Verifies that a negative safety budget is a usage error.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenMaxEntriesIsNegative() {
        using var environment = CreateEnvironment();

        var result = Run("--root", environment.Root, "--max-entries", "-1");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
    }

    /// <summary>
    /// Verifies that <c>--copy-policy</c> requires <c>--copy-to</c>.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenCopyPolicyIsUsedAlone() {
        using var environment = CreateEnvironment();

        var result = Run("--root", environment.Root, "--copy-policy", "skip");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("--copy-policy requires --copy-to");
    }

    /// <summary>
    /// Verifies that <c>--watch</c> and <c>--copy-to</c> are mutually exclusive.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenWatchIsCombinedWithCopyTo() {
        using var environment = CreateEnvironment();

        var result = Run("--root", environment.Root, "--watch", "--copy-to", Path.Combine(environment.Root, "out"));

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("--watch cannot be combined with --copy-to");
    }

    /// <summary>
    /// Verifies that <c>--watch-debounce-ms</c> requires <c>--watch</c>.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenDebounceIsUsedWithoutWatch() {
        using var environment = CreateEnvironment();

        var result = Run("--root", environment.Root, "--watch-debounce-ms", "100");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("--watch-debounce-ms requires --watch");
    }

    /// <summary>
    /// Verifies that watch mode reports a newly created matching file and stops cleanly.
    /// </summary>
    [TestMethod]
    public async Task Watch_ReportsAddedFile_AndStopsOnCancellationAsync() {
        using var environment = CreateEnvironment();
        var request = ParseRequest("--root", environment.Root, "--watch", "**;!*.cs");
        var output = new LockedWriter();
        using var cancellation = new CancellationTokenSource();

        var runTask = Task.Run(
            () => QueryRunner.RunWatch(request, output, cancellation.Token),
            TestContext.CancellationToken);

        try {
            await WaitForOutputAsync(output, "watching:", TestContext.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(environment.Root, "new.cs"), "class New", TestContext.CancellationToken);
            await WaitForOutputAsync(output, "added:", TestContext.CancellationToken);
        }
        finally {
            await cancellation.CancelAsync();
        }

        var exitCode = await runTask.ConfigureAwait(false);
        exitCode.Should().Be(0);
        output.ToString().Should().Contain("new.cs");
    }

    /// <summary>
    /// Verifies that <c>--copy-policy skip</c> leaves existing destination files untouched.
    /// </summary>
    [TestMethod]
    public void Run_ShouldSkipExistingCopies_WhenCopyPolicyIsSkip() {
        using var environment = CreateEnvironment();
        using var destination = new TestEnvironment();
        var output = Path.Combine(destination.Root, "out");
        var target = Path.Combine(output, "src", "c.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "stale");

        var result = Run("--root", environment.Root, "--patterns", "**;!*.cs", "--copy-to", output, "--copy-policy", "skip");

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("copied: 1 files");
        File.ReadAllText(target).Should().Be("stale");
    }

    /// <summary>
    /// Verifies that <c>--copy-policy overwrite</c> replaces existing destination files.
    /// </summary>
    [TestMethod]
    public void Run_ShouldOverwriteExistingCopies_WhenCopyPolicyIsOverwrite() {
        using var environment = CreateEnvironment();
        using var destination = new TestEnvironment();
        var output = Path.Combine(destination.Root, "out");
        var target = Path.Combine(output, "src", "c.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "stale");

        var result = Run("--root", environment.Root, "--patterns", "**;!*.cs", "--copy-to", output, "--copy-policy", "overwrite");

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("copied: 2 files");
        File.ReadAllText(target).Should().Be("class C1");
    }

    /// <summary>
    /// Verifies that an unknown <c>--copy-policy</c> value is a usage error.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenCopyPolicyIsInvalid() {
        using var environment = CreateEnvironment();

        var result = Run("--root", environment.Root, "--copy-to", Path.Combine(environment.Root, "out"), "--copy-policy", "bogus");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("Invalid --copy-policy value");
    }

    /// <summary>
    /// Verifies that <c>--copy-to</c> conflicts with <c>--json</c> as well as <c>--count</c>.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenCopyToIsCombinedWithJson() {
        using var environment = CreateEnvironment();

        var result = Run("--root", environment.Root, "--copy-to", Path.Combine(environment.Root, "out"), "--json");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("--copy-to cannot be combined");
    }

    /// <summary>
    /// Verifies that a zero watch debounce is a usage error, not a runtime failure.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenDebounceIsZero() {
        using var environment = CreateEnvironment();

        var result = Run("--root", environment.Root, "--watch", "--watch-debounce-ms", "0");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("greater than zero");
    }

    /// <summary>
    /// Verifies that a valid watch debounce reaches the request.
    /// </summary>
    [TestMethod]
    public void Request_ShouldMapWatchDebounce() {
        var request = ParseRequest("--watch", "--watch-debounce-ms", "42");

        request.Watch.Should().BeTrue();
        request.WatchDebounce.Should().Be(TimeSpan.FromMilliseconds(42));
    }

    /// <summary>
    /// Verifies that <c>--preserve-timestamps</c> keeps source modification times on copies.
    /// </summary>
    [TestMethod]
    public void Run_ShouldPreserveTimestamps_WhenFlagIsUsed() {
        using var environment = CreateEnvironment();
        using var destination = new TestEnvironment();
        var output = Path.Combine(destination.Root, "out");
        var stamp = new DateTime(2020, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Path.Combine(environment.Root, "src", "c.cs"), stamp);

        var result = Run("--root", environment.Root, "--patterns", "**;!*.cs", "--copy-to", output, "--preserve-timestamps");

        result.ExitCode.Should().Be(0);
        File.GetLastWriteTimeUtc(Path.Combine(output, "src", "c.cs")).Should().Be(stamp);
    }

    /// <summary>
    /// Verifies that <c>--preserve-timestamps</c> requires <c>--copy-to</c>.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenPreserveTimestampsIsUsedAlone() {
        using var environment = CreateEnvironment();

        var result = Run("--root", environment.Root, "--preserve-timestamps");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("--preserve-timestamps requires --copy-to");
    }

    /// <summary>
    /// Creates the file tree used by the watch/copy tests.
    /// </summary>
    /// <returns>The initialized test environment.</returns>
    private static TestEnvironment CreateEnvironment() {
        var environment = new TestEnvironment();
        environment.CreateFile("a.txt", "alpha");
        environment.CreateFile("src/c.cs", "class C1");
        environment.CreateFile("src/nested/d.cs", "class D");

        return environment;
    }

    /// <summary>
    /// Parses a request without running a query.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The validated query request.</returns>
    private static QueryRequest ParseRequest(params string[] args) {
        var options = new ToolOptions();
        var command = new RootCommand();

        foreach(var option in options.GetCommandOptions()) {
            command.Add(option);
        }

        var parseResult = command.Parse(args);
        QueryRequest.TryCreate(parseResult, options, out var request, out _).Should().BeTrue();

        return request!;
    }

    /// <summary>
    /// Polls the captured output until the expected text appears (bounded).
    /// </summary>
    /// <param name="output">The locked output writer.</param>
    /// <param name="expected">The expected substring.</param>
    /// <param name="cancellationToken">The test cancellation token.</param>
    private static async Task WaitForOutputAsync(LockedWriter output, string expected, CancellationToken cancellationToken) {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));

        while(!output.ToString().Contains(expected, StringComparison.Ordinal)) {
            await Task.Delay(100, timeout.Token).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Runs the application with captured output streams.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code and captured streams.</returns>
    private static CliResult Run(params string[] args) {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(args, output, error);

        return new CliResult(exitCode, output.ToString(), error.ToString());
    }

    /// <summary>
    /// Captures the result of a command-line invocation.
    /// </summary>
    /// <param name="ExitCode">The process exit code.</param>
    /// <param name="Output">The captured standard output.</param>
    /// <param name="Error">The captured standard error.</param>
    private sealed record CliResult(int ExitCode, string Output, string Error);

    /// <summary>
    /// A thread-safe writer for output produced on watcher threads.
    /// </summary>
    private sealed class LockedWriter : TextWriter {
        private readonly StringBuilder _buffer = new();

        /// <inheritdoc/>
        public override Encoding Encoding => Encoding.UTF8;

        /// <inheritdoc/>
        public override void Write(char[] buffer, int index, int count) {
            lock(_buffer) {
                _buffer.Append(buffer, index, count);
            }
        }

        /// <inheritdoc/>
        public override string ToString() {
            lock(_buffer) {
                return _buffer.ToString();
            }
        }
    }

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;
}
