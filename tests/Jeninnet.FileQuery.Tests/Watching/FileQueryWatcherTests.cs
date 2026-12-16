//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using Jeninnet.FileQuery.Watching;

namespace Jeninnet.FileQuery.Tests.Watching;

/// <summary>
/// Contains tests for the <see cref="FileQueryWatcher"/> class.
/// </summary>
[TestClass]
public class FileQueryWatcherTests {
    private static readonly TimeSpan _stepTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan _debounce = TimeSpan.FromMilliseconds(200);

    private string _tempRoot = string.Empty;

    /// <summary>
    /// Initializes the test environment.
    /// </summary>
    [TestInitialize]
    public void Init() {
        _tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempRoot);
    }

    /// <summary>
    /// Cleans up the test environment.
    /// </summary>
    [TestCleanup]
    public void Cleanup() {
        for(var attempt = 0; attempt < 5 && Directory.Exists(_tempRoot); attempt++) {
            try {
                Directory.Delete(_tempRoot, true);
                break;
            }
            catch(IOException) {
                Thread.Sleep(200);
            }
            catch(UnauthorizedAccessException) {
                Thread.Sleep(200);
            }
        }
    }

    /// <summary>
    /// Tests that a created file matching the query is reported as added, while
    /// files present before Start form the silent baseline.
    /// </summary>
    [TestMethod]
    public void Watch_ShouldReportAdded_WhenMatchingFileCreated() {
        File.WriteAllText(Path.Combine(_tempRoot, "baseline.txt"), "baseline");
        var addedPath = Path.Combine(_tempRoot, "added.txt");
        using var collector = new WatchCollector();
        using var watcher = CreateWatcher(collector);
        watcher.Start();

        File.WriteAllText(addedPath, "new");

        var change = collector.WaitForSingle(static (c, p) => c.Added.Contains(p), addedPath);
        change.Added.Should().HaveCount(1);
        change.Added[0].Should().Be(addedPath);
        change.Removed.Should().BeEmpty();
    }

    /// <summary>
    /// Tests that deleting a matched file is reported as removed.
    /// </summary>
    [TestMethod]
    public void Watch_ShouldReportRemoved_WhenMatchedFileDeleted() {
        var path = Path.Combine(_tempRoot, "victim.txt");
        File.WriteAllText(path, "doomed");
        using var collector = new WatchCollector();
        using var watcher = CreateWatcher(collector);
        watcher.Start();

        File.Delete(path);

        var change = collector.WaitForSingle(static (c, p) => c.Removed.Contains(p), path);
        change.Removed.Should().HaveCount(1);
        change.Removed[0].Should().Be(path);
    }

    /// <summary>
    /// Tests that growing a matched file is reported as modified.
    /// </summary>
    [TestMethod]
    public void Watch_ShouldReportModified_WhenMatchedFileGrows() {
        var path = Path.Combine(_tempRoot, "growing.txt");
        File.WriteAllText(path, "a");
        using var collector = new WatchCollector();
        using var watcher = CreateWatcher(collector);
        watcher.Start();

        File.AppendAllText(path, new string('b', 4096));

        var change = collector.WaitForSingle(static (c, p) => c.Modified.Contains(p), path);
        change.Modified.Should().HaveCount(1);
        change.Modified[0].Should().Be(path);
    }

    /// <summary>
    /// Tests that renaming a matched file surfaces as a remove plus an add.
    /// </summary>
    [TestMethod]
    public void Watch_ShouldReportRemovePlusAdd_WhenMatchedFileRenamed() {
        var oldPath = Path.Combine(_tempRoot, "before.txt");
        var newPath = Path.Combine(_tempRoot, "after.txt");
        File.WriteAllText(oldPath, "rename me");
        using var collector = new WatchCollector();
        using var watcher = CreateWatcher(collector);
        watcher.Start();

        File.Move(oldPath, newPath);

        collector.WaitForAll(_stepTimeout,
            collected => collected.Any(c => c.Removed.Contains(oldPath)) &&
                collected.Any(c => c.Added.Contains(newPath)));
        collector.Snapshot().Should().Contain(c => c.Removed.Contains(oldPath));
        collector.Snapshot().Should().Contain(c => c.Added.Contains(newPath));
    }

    /// <summary>
    /// Tests that starting on a missing directory fails fast.
    /// </summary>
    /// <remarks>
    /// The query is built with <c>CreateUnsafe</c> because the fluent builder already rejects
    /// missing roots; this test targets the watcher's own guard.
    /// </remarks>
    [TestMethod]
    public void Start_ShouldThrowDirectoryNotFound_WhenRootIsMissing() {
        var template = FileQuery.From(_tempRoot)
            .UsingGlob()
            .Where(PatternKind.Glob, ["*.txt"])
            .Build();
        var query = FileQuery.CreateUnsafe(Path.Combine(_tempRoot, "no-such-dir"), template.Options);
        using var watcher = new FileQueryWatcher(query, _debounce);

        FluentActions.Invoking(watcher.Start).Should().Throw<DirectoryNotFoundException>();
        watcher.IsRunning.Should().BeFalse();
    }

    /// <summary>
    /// Tests that Stop and Dispose are safe to repeat and silence further events.
    /// </summary>
    [TestMethod]
    public async Task Stop_ShouldSilenceEvents_WhenCalledAfterStartAsync() {
        using var collector = new WatchCollector();
        using var watcher = CreateWatcher(collector);

        watcher.IsRunning.Should().BeFalse();
        watcher.Start();
        watcher.IsRunning.Should().BeTrue();

        watcher.Stop();
        watcher.Stop();
        watcher.IsRunning.Should().BeFalse();

        await File.WriteAllTextAsync(Path.Combine(_tempRoot, "late.txt"), "too late", TestContext.CancellationToken);
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.CancellationToken);

        collector.Snapshot().Should().BeEmpty();
        watcher.Dispose();
        watcher.Dispose();
    }

    private FileQueryWatcher CreateWatcher(WatchCollector collector) {
        var query = FileQuery.From(_tempRoot)
            .UsingGlob()
            .Where(PatternKind.Glob, ["*.txt"])
            .Build();

        var watcher = new FileQueryWatcher(query, _debounce);
        watcher.Changed += collector.OnChanged;
        return watcher;
    }

    /// <summary>
    /// Collects watcher notifications with signal-based waiting instead of sleeps,
    /// so timing-sensitive assertions stay deterministic without spinning.
    /// </summary>
    private sealed class WatchCollector : IDisposable {
        private readonly ConcurrentQueue<WatchChangedEventArgs> _events = new();
        private readonly ManualResetEventSlim _signal = new(false);
        private bool _disposed;

        public void OnChanged(object? sender, WatchChangedEventArgs change) {
            _events.Enqueue(change);
            _signal.Set();
        }

        public IReadOnlyList<WatchChangedEventArgs> Snapshot() => [.. _events];

        public WatchChangedEventArgs WaitForSingle(Func<WatchChangedEventArgs, string, bool> predicate, string expected) {
            WatchChangedEventArgs? match = null;

            WaitForAll(_stepTimeout, collected => collected.Any(c => {
                if(predicate(c, expected)) {
                    match = c;
                    return true;
                }

                return false;
            }));

            return match!;
        }

        public void WaitForAll(TimeSpan timeout, Func<IReadOnlyList<WatchChangedEventArgs>, bool> predicate) {
            var deadline = DateTime.UtcNow + timeout;

            while(DateTime.UtcNow < deadline) {
                if(predicate(Snapshot())) {
                    return;
                }

                _signal.Wait(TimeSpan.FromMilliseconds(100));
                _signal.Reset();
            }

            if(predicate(Snapshot())) {
                return;
            }

            throw new TimeoutException("Timed out waiting for the expected watch notification.");
        }

        public void Dispose() {
            if(_disposed) {
                return;
            }

            _disposed = true;
            _signal.Dispose();
        }
    }

    /// <summary>
    /// Constructor guards reject a null query and non-positive debounce intervals.
    /// </summary>
    [TestMethod]
    public void Ctor_RejectsNullQueryAndNonPositiveDebounce() {
        var query = FileQuery.From(_tempRoot).Build();

        FluentActions.Invoking(() => _ = new FileQueryWatcher(null!, _debounce))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => _ = new FileQueryWatcher(query, TimeSpan.Zero))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => _ = new FileQueryWatcher(query, TimeSpan.FromMilliseconds(-1)))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>
    /// Event-argument guards reject null members; empty lists mean no changes.
    /// </summary>
    [TestMethod]
    public void EventArgs_RejectNullMembers_AndReportHasChanges() {
        FluentActions.Invoking(() => _ = new WatchChangedEventArgs(null!, [], []))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => _ = new WatchChangedEventArgs([], null!, []))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => _ = new WatchChangedEventArgs([], [], null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => _ = new WatcherErrorEventArgs(null!))
            .Should().Throw<ArgumentNullException>();

        new WatchChangedEventArgs([], [], []).HasChanges.Should().BeFalse();
        new WatchChangedEventArgs(["a.txt"], [], []).HasChanges.Should().BeTrue();
        new WatcherErrorEventArgs(new IOException("boom")).Error.Message.Should().Be("boom");
    }

    /// <summary>
    /// Gets or sets the test context which provides information about and functionality for the current test run.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;
}
