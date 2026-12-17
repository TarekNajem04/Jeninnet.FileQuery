# Exporting Results

`FileQueryExport.CopyTo` materializes query results into a destination directory, recreating
the relative tree. It is the second half of packaging, backup, and publish workflows: run a
query, then export its matches.

```csharp
using Jeninnet.FileQuery;
using Jeninnet.FileQuery.Enums;
using Jeninnet.FileQuery.Export;

var result = FileQueryExport.CopyTo(
    FileQuery.From(root).Where(PatternKind.Glob, ["**/*.cs"]).Execute(),
    sourceRoot: root,
    destination: @"C:\staging\drop");

Console.WriteLine($"{result.FilesCopied} files, {result.BytesCopied} bytes");
```

Multi-root batches scope each entry by its own root, so identical relative paths below
different roots land in the right subtree:

```csharp
var batch = FileQueryBatch.From(FileQuery.From(rootA), FileQuery.From(rootB));

var result = FileQueryExport.CopyTo(
    batch.ExecuteEntries(),
    destination: @"C:\staging\drop");
```

## Options

```csharp
var result = FileQueryExport.CopyTo(
    paths,
    sourceRoot: root,
    destination: dest,
    options: new FileQueryCopyOptions(Policy: FileQueryCopyPolicy.Skip, DryRun: true),
    progress: new Progress<FileQueryCopyProgress>(p =>
        Console.WriteLine($"{p.FilesCopied} files ({p.BytesCopied} bytes) — {p.CurrentRelativePath}")));
```

| Option | Behavior |
|---|---|
| `FailIfExists` (default) | Fail with an `IOException` instead of overwriting anything |
| `Skip` | Leave existing destination entries untouched; skipped entries are not counted |
| `Overwrite` | Replace existing destination files (a directory in place of a file, or vice versa, still fails) |
| `DryRun` | Count files and bytes without writing anything — not even the destination root |
| `PreserveTimestamps` | Keep each source file's `LastWriteTimeUtc` (and creation time where the platform allows) on the copy, and stamp recreated directories from their source counterparts. Off by default; timestamps are best-effort and never fail the copy |

### Async exports

`CopyToAsync` mirrors `CopyTo` for both overloads — same policy, dry-run, progress, and
cancellation (a cancelled export still leaves no truncated in-flight file), without blocking
async hosts on synchronous IO. The overloads take materialized paths/entries, so collect the
query results first:

```csharp
var paths = FileQuery.From(root).Execute().ToList();

var result = await FileQueryExport.CopyToAsync(
    paths,
    sourceRoot: root,
    destination: dest,
    options: new FileQueryCopyOptions(PreserveTimestamps: true),
    cancellationToken: token);
```

The CLI exposes the same export without the async surface: `--copy-to` with `--copy-policy`
and `--preserve-timestamps`.

Cancellation is honored between files. Each file streams through a temporary sibling file
that is moved into place, so a cancelled or failed copy never leaves a truncated file
behind. Files already copied before a cancellation stay in place.

## Boundaries

- **Copy only.** Move and delete are deliberately out of scope for a query engine.
- **Physical filesystems only.** The export writes through `System.IO` directly (like watch
  mode). Queries built against virtual file systems cannot be exported.
- **Identical relative paths collide.** Two entries that map to the same destination path
  follow the overwrite policy — with the default, the second one fails loudly instead of
  silently replacing the first.
- **Escaping paths are rejected.** A path outside the source root fails with an
  `ArgumentException` instead of writing outside the destination.
