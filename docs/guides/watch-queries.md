# Watch Queries

`FileQueryWatcher` (`Jeninnet.FileQuery.Watching`) re-runs a query when the filesystem changes
and reports which *matched* files were added, removed, or modified. It is the incremental
answer to "tell me when my results change" without polling.

## Quick start

```csharp
using Jeninnet.FileQuery;
using Jeninnet.FileQuery.Enums;
using Jeninnet.FileQuery.Watching;

var query = FileQuery.From(root)
    .UsingGlob()
    .Where(PatternKind.Glob, ["**/*.cs"])
    .Build();

using var watcher = new FileQueryWatcher(query);
watcher.Changed += (_, change) => {
    foreach(var path in change.Added) {
        Console.WriteLine($"added:    {path}");
    }

    foreach(var path in change.Removed) {
        Console.WriteLine($"removed:  {path}");
    }

    foreach(var path in change.Modified) {
        Console.WriteLine($"modified: {path}");
    }
};
watcher.Start();

// ... later:
watcher.Stop();
```

## Semantics

- **Baseline, not history.** `Start()` snapshots the current matches silently. Only changes
  detected *after* `Start()` raise `Changed`.
- **Matched set only.** Filesystem activity on files the query does not match is observed but
  never reported. A rescan that leaves the matched set unchanged raises no event.
- **Debounced.** Bursts of filesystem notifications collapse into one rescan after the
  debounce interval (default 250 ms; configurable via the constructor; the CLI requires a
  value of at least 1 ms). A buffer overflow likewise collapses into a single full rescan.
- **Diff-aware baselines freeze at start.** With `--changed-since`/`--changed-since-date`,
  the Git allow-list is resolved once when watching begins; files that become "changed
  since" later do not join the watched set.
- **Rename surfaces as remove + add.** A rename reports the old path in `Removed` and the new
  path in `Added`; the watcher does not pair them.
- **Modify means size or timestamp changed.** Directories themselves are not tracked as
  results; only matched files are compared.
- **Rescan failures raise `Error` and keep watching.** If the root is deleted, for example,
  the failed rescan surfaces through `Error` and the next filesystem notification retries.
  `Start()` itself throws `DirectoryNotFoundException` when the root does not exist.

## Boundaries

- **Physical filesystems only.** The root is watched on the local disk with
  `FileSystemWatcher`. Queries built against virtual file systems (`IFileProvider`) are not
  supported.
- **Threading.** Events fire on a thread-pool timer thread; handlers must return quickly and
  must not throw, and must not call `Start()` re-entrantly. `Stop()` and `Dispose()` never
  invoke handlers, so calling them from inside a handler does not deadlock. Calling `Start()`
  after `Dispose()` throws `ObjectDisposedException`.
- **No push streaming.** The watcher polls by re-running the query after quiet periods; it
  does not stream per-event deltas and does not guarantee delivery of every intermediate
  state — only that the matched set converges to the latest scan.

## API

| Member | Purpose |
|---|---|
| `FileQueryWatcher(query, debounceInterval?, engine?)` | Binds a query; optional custom debounce and engine (tests). |
| `Changed` | Fires with `Added` / `Removed` / `Modified` absolute paths (`WatchChangedEventArgs`). |
| `WatchChangedEventArgs.HasChanges` | Whether any of the three lists is non-empty. |
| `Error` | Fires with a `WatcherErrorEventArgs` carrying the rescan exception (`Error`); watching continues. |
| `Start()` / `Stop()` | Begin/end watching; `Start` snapshots silently (and throws `ObjectDisposedException` after disposal), `Stop` is idempotent. |
| `IsRunning` | Whether the watcher is active. |
| `Dispose()` | Stops watching and releases the watcher and timer; idempotent. |
