//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Watching;

/// <summary>
/// Reports the matched files that changed between two consecutive scans.
/// </summary>
/// <param name="Added">Absolute paths that newly match the query.</param>
/// <param name="Removed">Absolute paths that no longer match the query.</param>
/// <param name="Modified">Absolute paths that still match but whose size or last-write time changed.</param>
/// <remarks>
/// A rename surfaces as a <see cref="Removed"/> entry for the old path plus an
/// <see cref="Added"/> entry for the new path; the watcher does not pair renames.
/// </remarks>
public sealed class WatchChangedEventArgs(
    IReadOnlyList<string> Added,
    IReadOnlyList<string> Removed,
    IReadOnlyList<string> Modified
) : EventArgs {
    /// <summary>Gets the absolute paths that newly match the query.</summary>
    public IReadOnlyList<string> Added { get; } = Added ?? throw new ArgumentNullException(nameof(Added));

    /// <summary>Gets the absolute paths that no longer match the query.</summary>
    public IReadOnlyList<string> Removed { get; } = Removed ?? throw new ArgumentNullException(nameof(Removed));

    /// <summary>Gets the absolute paths that still match but whose size or last-write time changed.</summary>
    public IReadOnlyList<string> Modified { get; } = Modified ?? throw new ArgumentNullException(nameof(Modified));

    /// <summary>Gets whether the scan produced any change.</summary>
    public bool HasChanges => Added.Count > 0 || Removed.Count > 0 || Modified.Count > 0;
}

/// <summary>
/// Reports a failure observed while watching a query.
/// </summary>
/// <param name="error">The exception thrown by a rescan.</param>
public sealed class WatcherErrorEventArgs(Exception error) : EventArgs {
    /// <summary>Gets the exception thrown by a rescan.</summary>
    public Exception Error { get; } = error ?? throw new ArgumentNullException(nameof(error));
}

/// <summary>
/// Watches a file query on a physical filesystem and reports matched-file changes.
/// </summary>
/// <remarks>
/// <para>
/// The watcher takes an initial snapshot when <see cref="Start"/> is called (pre-existing matches
/// are the baseline and are never reported), then re-runs the query after filesystem activity
/// settles. Only changes to the <em>matched set</em> raise <see cref="Changed"/>: activity on
/// files the query does not match is observed but reported as silence.
/// </para>
/// <para>
/// Notifications are coalesced: bursts of filesystem events produce a single rescan after the
/// debounce interval. A <see cref="FileSystemWatcher"/> buffer overflow likewise collapses into
/// one full rescan, so individual changes inside an overflow window may surface as add/remove
/// pairs instead of precise modifications.
/// </para>
/// <para>
/// Physical filesystems only. The query root is watched on the local disk; queries built against
/// virtual file systems (<c>IFileProvider</c>) are not supported. Event handlers run on a
/// thread-pool thread: they must return promptly, must not throw, and must not call
/// <see cref="Start"/> re-entrantly. <see cref="Stop"/> and <see cref="Dispose"/> never invoke
/// handlers, so calling them from inside a handler returns without deadlock.
/// </para>
/// </remarks>
public sealed class FileQueryWatcher : IDisposable {
    private static readonly TimeSpan DefaultDebounceInterval = TimeSpan.FromMilliseconds(250);

    private readonly FileQuery _query;
    private readonly IFileQueryEngine _engine;
    private readonly TimeSpan _debounceInterval;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (long Length, DateTime ModifiedUtc)> _last =
        new(StringComparer.Ordinal);

    private FileSystemWatcher? _watcher;
    private Timer? _timer;
    private long _generation;
    private bool _pending;
    private bool _running;
    private bool _disposed;

    /// <summary>
    /// Initializes a watcher for the specified query.
    /// </summary>
    /// <param name="query">The query whose matched files are watched. The root must be a physical directory on the local disk.</param>
    /// <param name="debounceInterval">How long to wait after the last filesystem notification before rescanning. Defaults to 250 milliseconds.</param>
    /// <param name="engine">The engine used for rescans. Defaults to <see cref="FileQueryRuntime.Create"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="query"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="debounceInterval"/> is zero or negative.</exception>
    public FileQueryWatcher(FileQuery query, TimeSpan? debounceInterval = null, IFileQueryEngine? engine = null) {
        ArgumentNullException.ThrowIfNull(query);

        var interval = debounceInterval ?? DefaultDebounceInterval;

        if(interval <= TimeSpan.Zero) {
            throw new ArgumentOutOfRangeException(nameof(debounceInterval), "The debounce interval must be positive.");
        }

        _query = query;
        _debounceInterval = interval;
        _engine = engine ?? FileQueryRuntime.Create();
    }

    /// <summary>
    /// Raised when a rescan finds added, removed, or modified matches. Handlers run on a
    /// thread-pool thread; a handler must return promptly and must not throw.
    /// </summary>
    public event EventHandler<WatchChangedEventArgs>? Changed;

    /// <summary>
    /// Raised when a rescan fails (for example, the root was deleted). Watching continues;
    /// the next filesystem notification retries the rescan.
    /// </summary>
    public event EventHandler<WatcherErrorEventArgs>? Error;

    /// <summary>
    /// Gets whether the watcher is currently running.
    /// </summary>
    public bool IsRunning {
        get {
            lock(_gate) {
                return _running;
            }
        }
    }

    /// <summary>
    /// Starts watching. Takes the baseline snapshot; pre-existing matches are not reported.
    /// Calling <see cref="Start"/> while running is a no-op.
    /// </summary>
    /// <exception cref="DirectoryNotFoundException">Thrown when the query root is not an existing local directory.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the watcher is disposed.</exception>
    public void Start() {
        lock(_gate) {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if(_running) {
                return;
            }

            if(!Directory.Exists(_query.RootPath)) {
                throw new DirectoryNotFoundException($"The watch root does not exist: '{_query.RootPath}'. Watching requires a physical directory on the local disk.");
            }

            _last.Clear();

            foreach(var (path, current) in Scan()) {
                _last[path] = current;
            }

            _watcher = new FileSystemWatcher(_query.RootPath) {
                IncludeSubdirectories = _query.Options.RecurseSubdirectories,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
            };
            _watcher.Created += OnFileSystemEvent;
            _watcher.Changed += OnFileSystemEvent;
            _watcher.Deleted += OnFileSystemEvent;
            _watcher.Renamed += OnFileSystemEvent;
            _watcher.Error += OnWatcherError;
            _watcher.EnableRaisingEvents = true;

            _timer = new Timer(OnDebounceElapsed, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _running = true;
        }
    }

    /// <summary>
    /// Stops watching. Safe to call when already stopped. No further events are raised after
    /// <see cref="Stop"/> returns, except for a rescan that is already invoking handlers.
    /// </summary>
    public void Stop() {
        lock(_gate) {
            if(!_running) {
                return;
            }

            _running = false;
            _pending = false;
            DetachWatcher();
        }
    }

    /// <inheritdoc/>
    public void Dispose() {
        lock(_gate) {
            if(_disposed) {
                return;
            }

            _disposed = true;
            _running = false;
            _pending = false;
            DetachWatcher();
        }

        GC.SuppressFinalize(this);
    }

    private void DetachWatcher() {
        var watcher = _watcher;
        _watcher = null;

        // NOTE: event unsubscription cannot use conditional access (the -= operator cannot be
        // combined with ?.), so the explicit null check is intentional.
#pragma warning disable RCS1146 // https://josefpihrt.github.io/docs/roslynator/analyzers/RCS1146
        if(watcher is not null) {
            watcher.EnableRaisingEvents = false;
            watcher.Created -= OnFileSystemEvent;
            watcher.Changed -= OnFileSystemEvent;
            watcher.Deleted -= OnFileSystemEvent;
            watcher.Renamed -= OnFileSystemEvent;
            watcher.Error -= OnWatcherError;
            watcher.Dispose();
        }
#pragma warning restore RCS1146

        _timer?.Dispose();
        _timer = null;
    }

    private void OnFileSystemEvent(object sender, FileSystemEventArgs e) => ScheduleRescan(_debounceInterval);

    private void OnWatcherError(object sender, ErrorEventArgs e) {
        // Buffer overflow: collapse into an immediate full rescan. Individual changes inside
        // the overflow window may surface as add/remove pairs instead of precise modifications.
        ScheduleRescan(TimeSpan.Zero);
    }

    private void ScheduleRescan(TimeSpan delay) {
        lock(_gate) {
            if(_disposed || !_running || _timer is null) {
                return;
            }

            _pending = true;
            _timer.Change(delay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnDebounceElapsed(object? state) {
        long generation;

        lock(_gate) {
            if(_disposed || !_running) {
                return;
            }

            generation = ++_generation;
        }

        Dictionary<string, (long Length, DateTime ModifiedUtc)> snapshot;

        try {
            snapshot = Scan();
        }
        catch(Exception exception) {
            Error?.Invoke(this, new WatcherErrorEventArgs(exception));
            return;
        }

        WatchChangedEventArgs? changes = null;

        lock(_gate) {
            if(_disposed || !_running || generation != _generation) {
                return;
            }

            changes = DiffAndSwap(snapshot);

            if(_pending) {
                _pending = false;
                _timer?.Change(_debounceInterval, Timeout.InfiniteTimeSpan);
            }
        }

        if(changes?.HasChanges == true) {
            Changed?.Invoke(this, changes);
        }
    }

    private WatchChangedEventArgs DiffAndSwap(Dictionary<string, (long Length, DateTime ModifiedUtc)> snapshot) {
        var added = new List<string>();
        var removed = new List<string>();
        var modified = new List<string>();

        foreach(var (path, current) in snapshot) {
            if(!_last.TryGetValue(path, out var previous)) {
                added.Add(path);
            } else if(previous.Length != current.Length || previous.ModifiedUtc != current.ModifiedUtc) {
                modified.Add(path);
            }
        }

        removed.AddRange(_last.Keys.Where(path => !snapshot.ContainsKey(path)));

        _last.Clear();

        foreach(var (path, current) in snapshot) {
            _last[path] = current;
        }

        return new WatchChangedEventArgs(added, removed, modified);
    }

    private Dictionary<string, (long Length, DateTime ModifiedUtc)> Scan() {
        var snapshot = new Dictionary<string, (long Length, DateTime ModifiedUtc)>(StringComparer.Ordinal);

        foreach(var entry in _engine.ExecuteEntries(_query)) {
            if(!entry.IsDirectory) {
                snapshot[entry.FullPath] = (entry.Length, entry.LastWriteTimeUtc);
            }
        }

        return snapshot;
    }
}
