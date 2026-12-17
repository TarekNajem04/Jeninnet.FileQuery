//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.Buffers;

namespace Jeninnet.FileQuery.Export;

/// <summary>
/// Copies matched files to a destination directory, recreating the relative tree.
/// </summary>
/// <remarks>
/// <para>
/// This is the second half of packaging, backup, and publish workflows: run a query, then
/// materialize its results. The export is copy-only — move and delete are deliberately out
/// of scope for a query engine.
/// </para>
/// <para>
/// <strong>Physical filesystems only.</strong> Unlike traversal, which is decoupled through
/// <c>IFileSystem</c>, the export writes through <c>System.IO</c> directly (like watch mode).
/// Queries built against virtual file systems cannot be exported.
/// </para>
/// <para>
/// Each file is streamed to a temporary sibling first and then moved into place, so a
/// cancelled or failed copy never leaves a truncated file behind. Files already copied
/// before a cancellation stay in place; only the in-flight file is removed.
/// </para>
/// </remarks>
public static class FileQueryExport {
    private const int COPY_BUFFER_SIZE = 81920;

    /// <summary>
    /// Copies absolute result paths below a source root into the destination directory.
    /// </summary>
    /// <param name="absolutePaths">The absolute matched paths to copy.</param>
    /// <param name="sourceRoot">The absolute root the paths are relative to.</param>
    /// <param name="destination">The absolute destination directory (created when missing).</param>
    /// <param name="options">The copy options, or <see langword="null"/> for the defaults.</param>
    /// <param name="progress">The optional progress sink.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The copy counts.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when a path escapes the source root.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="options"/> carries an undefined <see cref="FileQueryCopyPolicy"/>.</exception>
    /// <exception cref="IOException">Thrown when a copy fails or the policy forbids overwriting.</exception>
    /// <exception cref="OperationCanceledException">Thrown when cancellation is requested.</exception>
    public static FileQueryCopyResult CopyTo(
        IEnumerable<string> absolutePaths,
        string sourceRoot,
        string destination,
        FileQueryCopyOptions? options = null,
        IProgress<FileQueryCopyProgress>? progress = null,
        CancellationToken cancellationToken = default
    ) {
        ArgumentNullException.ThrowIfNull(absolutePaths);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);

        var plan = PlanCopies(absolutePaths, sourceRoot);

        return RunPlan(plan, destination, options ?? new FileQueryCopyOptions(), progress, cancellationToken);
    }

    /// <summary>
    /// Copies result entries into the destination directory, scoping each entry by its
    /// <c>RootPath</c> so multi-root batches land below the right subtree.
    /// </summary>
    /// <param name="entries">The matched entries to copy.</param>
    /// <param name="destination">The absolute destination directory (created when missing).</param>
    /// <param name="options">The copy options, or <see langword="null"/> for the defaults.</param>
    /// <param name="progress">The optional progress sink.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The copy counts.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when an entry has no root or a path escapes it.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="options"/> carries an undefined <see cref="FileQueryCopyPolicy"/>.</exception>
    /// <exception cref="IOException">Thrown when a copy fails or the policy forbids overwriting.</exception>
    /// <exception cref="OperationCanceledException">Thrown when cancellation is requested.</exception>
    public static FileQueryCopyResult CopyTo(
        IEnumerable<FileQueryEntry> entries,
        string destination,
        FileQueryCopyOptions? options = null,
        IProgress<FileQueryCopyProgress>? progress = null,
        CancellationToken cancellationToken = default
    ) {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);

        var plan = PlanEntryCopies(entries);

        return RunPlan(plan, destination, options ?? new FileQueryCopyOptions(), progress, cancellationToken);
    }

    /// <summary>
    /// Asynchronously copies absolute result paths below a source root into the destination
    /// directory, with the same policy, dry-run, progress, and cancellation semantics as
    /// <see cref="CopyTo(IEnumerable{string}, string, string, FileQueryCopyOptions, IProgress{FileQueryCopyProgress}, CancellationToken)"/>.
    /// </summary>
    /// <param name="absolutePaths">The absolute matched paths to copy.</param>
    /// <param name="sourceRoot">The absolute root the paths are relative to.</param>
    /// <param name="destination">The absolute destination directory (created when missing).</param>
    /// <param name="options">The copy options, or <see langword="null"/> for the defaults.</param>
    /// <param name="progress">The optional progress sink.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task producing the copy counts.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when a path escapes the source root.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="options"/> carries an undefined <see cref="FileQueryCopyPolicy"/>.</exception>
    /// <exception cref="IOException">Thrown when a copy fails or the policy forbids overwriting.</exception>
    /// <exception cref="OperationCanceledException">Thrown when cancellation is requested.</exception>
    public static Task<FileQueryCopyResult> CopyToAsync(
        IEnumerable<string> absolutePaths,
        string sourceRoot,
        string destination,
        FileQueryCopyOptions? options = null,
        IProgress<FileQueryCopyProgress>? progress = null,
        CancellationToken cancellationToken = default
    ) {
        ArgumentNullException.ThrowIfNull(absolutePaths);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);

        var plan = PlanCopies(absolutePaths, sourceRoot);

        return RunPlanAsync(plan, destination, options ?? new FileQueryCopyOptions(), progress, cancellationToken);
    }

    /// <summary>
    /// Asynchronously copies result entries into the destination directory, scoping each entry
    /// by its <c>RootPath</c>; mirrors <see cref="CopyTo(IEnumerable{FileQueryEntry}, string, FileQueryCopyOptions, IProgress{FileQueryCopyProgress}, CancellationToken)"/>.
    /// </summary>
    /// <param name="entries">The matched entries to copy.</param>
    /// <param name="destination">The absolute destination directory (created when missing).</param>
    /// <param name="options">The copy options, or <see langword="null"/> for the defaults.</param>
    /// <param name="progress">The optional progress sink.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task producing the copy counts.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when an entry has no root or a path escapes it.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="options"/> carries an undefined <see cref="FileQueryCopyPolicy"/>.</exception>
    /// <exception cref="IOException">Thrown when a copy fails or the policy forbids overwriting.</exception>
    /// <exception cref="OperationCanceledException">Thrown when cancellation is requested.</exception>
    public static Task<FileQueryCopyResult> CopyToAsync(
        IEnumerable<FileQueryEntry> entries,
        string destination,
        FileQueryCopyOptions? options = null,
        IProgress<FileQueryCopyProgress>? progress = null,
        CancellationToken cancellationToken = default
    ) {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);

        var plan = PlanEntryCopies(entries);

        return RunPlanAsync(plan, destination, options ?? new FileQueryCopyOptions(), progress, cancellationToken);
    }

    /// <summary>
    /// Resolves absolute paths against the source root into copy operations.
    /// </summary>
    /// <param name="absolutePaths">The absolute matched paths.</param>
    /// <param name="sourceRoot">The absolute root the paths are relative to.</param>
    /// <returns>The planned copy operations in input order.</returns>
    /// <exception cref="ArgumentException">Thrown when a path is empty or escapes the source root.</exception>
    private static List<CopyOperation> PlanCopies(IEnumerable<string> absolutePaths, string sourceRoot) {
        var plan = new List<CopyOperation>();

        foreach(var absolute in absolutePaths) {
            ArgumentException.ThrowIfNullOrWhiteSpace(absolute);
            plan.Add(new CopyOperation(sourceRoot, absolute, Relativize(sourceRoot, absolute), Directory.Exists(absolute)));
        }

        return plan;
    }

    /// <summary>
    /// Resolves entries against their own roots into copy operations.
    /// </summary>
    /// <param name="entries">The matched entries.</param>
    /// <returns>The planned copy operations in input order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an entry is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when an entry has no root or a path escapes it.</exception>
    private static List<CopyOperation> PlanEntryCopies(IEnumerable<FileQueryEntry> entries) {
        var plan = new List<CopyOperation>();

        foreach(var entry in entries) {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.RootPath);
            plan.Add(new CopyOperation(entry.RootPath, entry.FullPath, Relativize(entry.RootPath, entry.FullPath), entry.IsDirectory));
        }

        return plan;
    }

    /// <summary>
    /// Computes the source-relative path and rejects paths that escape the source root.
    /// </summary>
    /// <param name="sourceRoot">The absolute source root.</param>
    /// <param name="absolutePath">The absolute path to relativize.</param>
    /// <returns>The forward-slash relative path.</returns>
    /// <exception cref="ArgumentException">Thrown when the path escapes the source root.</exception>
    private static string Relativize(string sourceRoot, string absolutePath) {
        var relative = Path.GetRelativePath(sourceRoot, absolutePath).Replace('\\', '/');

        if(Path.IsPathRooted(relative)
            || string.Equals(relative, "..", StringComparison.Ordinal)
            || relative.StartsWith("../", StringComparison.Ordinal)) {
            throw new ArgumentException($"The path '{absolutePath}' escapes the source root '{sourceRoot}'.", nameof(absolutePath));
        }

        return relative;
    }

    /// <summary>
    /// Executes a copy plan against the destination directory.
    /// </summary>
    /// <param name="plan">The planned copy operations.</param>
    /// <param name="destination">The absolute destination directory.</param>
    /// <param name="options">The copy options.</param>
    /// <param name="progress">The optional progress sink.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The copy counts.</returns>
    /// <exception cref="IOException">Thrown when a copy fails or the policy forbids overwriting.</exception>
    /// <exception cref="OperationCanceledException">Thrown when cancellation is requested.</exception>
    private static FileQueryCopyResult RunPlan(
        List<CopyOperation> plan,
        string destination,
        FileQueryCopyOptions options,
        IProgress<FileQueryCopyProgress>? progress,
        CancellationToken cancellationToken
    ) {
        ValidatePolicy(options);

        if(!options.DryRun) {
            Directory.CreateDirectory(destination);
        }

        var state = new CopyRunState();

        foreach(var operation in plan) {
            cancellationToken.ThrowIfCancellationRequested();

            var target = Path.Combine(destination, operation.RelativePath);

            if(operation.IsDirectory) {
                if(ProcessDirectoryOperation(state, operation, target, options)) {
                    Report(progress, state.Files, state.Bytes, state.Directories, operation.RelativePath);
                }

                continue;
            }

            var outcome = CopyFile(operation.Source, target, options, cancellationToken);

            if(outcome is not null) {
                RecordCopiedFile(state, operation, destination, options, outcome.Value);
                Report(progress, state.Files, state.Bytes, state.Directories, operation.RelativePath);
            }
        }

        ApplyDirectoryStamps(state.Stamps);

        return new FileQueryCopyResult(state.Files, state.Bytes, state.Directories, options.DryRun);
    }

    /// <summary>
    /// Asynchronously executes a copy plan against the destination directory.
    /// </summary>
    /// <param name="plan">The planned copy operations.</param>
    /// <param name="destination">The absolute destination directory.</param>
    /// <param name="options">The copy options.</param>
    /// <param name="progress">The optional progress sink.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task producing the copy counts.</returns>
    /// <exception cref="IOException">Thrown when a copy fails or the policy forbids overwriting.</exception>
    /// <exception cref="OperationCanceledException">Thrown when cancellation is requested.</exception>
    private static async Task<FileQueryCopyResult> RunPlanAsync(
        List<CopyOperation> plan,
        string destination,
        FileQueryCopyOptions options,
        IProgress<FileQueryCopyProgress>? progress,
        CancellationToken cancellationToken
    ) {
        ValidatePolicy(options);

        if(!options.DryRun) {
            Directory.CreateDirectory(destination);
        }

        var state = new CopyRunState();

        foreach(var operation in plan) {
            cancellationToken.ThrowIfCancellationRequested();

            var target = Path.Combine(destination, operation.RelativePath);

            if(operation.IsDirectory) {
                if(ProcessDirectoryOperation(state, operation, target, options)) {
                    Report(progress, state.Files, state.Bytes, state.Directories, operation.RelativePath);
                }

                continue;
            }

            var outcome = await CopyFileAsync(operation.Source, target, options, cancellationToken).ConfigureAwait(false);

            if(outcome is not null) {
                RecordCopiedFile(state, operation, destination, options, outcome.Value);
                Report(progress, state.Files, state.Bytes, state.Directories, operation.RelativePath);
            }
        }

        ApplyDirectoryStamps(state.Stamps);

        return new FileQueryCopyResult(state.Files, state.Bytes, state.Directories, options.DryRun);
    }

    /// <summary>
    /// Handles one directory operation, counting it and queuing its timestamp stamp when counted.
    /// </summary>
    /// <param name="state">The run state.</param>
    /// <param name="operation">The directory operation.</param>
    /// <param name="target">The absolute destination directory.</param>
    /// <param name="options">The copy options.</param>
    /// <returns><see langword="true"/> when the directory was counted.</returns>
    private static bool ProcessDirectoryOperation(CopyRunState state, CopyOperation operation, string target, FileQueryCopyOptions options) {
        if(!HandleExistingDirectory(target, options.Policy, options.DryRun)) {
            return false;
        }

        state.Directories++;

        if(options.PreserveTimestamps && !options.DryRun) {
            state.Stamps.Add(new DirectoryStamp(operation.Source, target, operation.RelativePath));
        }

        return true;
    }

    /// <summary>
    /// Counts one copied file and queues ancestor directory stamps when timestamps are preserved.
    /// </summary>
    /// <param name="state">The run state.</param>
    /// <param name="operation">The file operation.</param>
    /// <param name="destination">The absolute destination directory.</param>
    /// <param name="options">The copy options.</param>
    /// <param name="bytesWritten">The bytes written for the file.</param>
    private static void RecordCopiedFile(CopyRunState state, CopyOperation operation, string destination, FileQueryCopyOptions options, long bytesWritten) {
        state.Files++;
        state.Bytes += bytesWritten;

        if(options.PreserveTimestamps && !options.DryRun) {
            RecordAncestorStamps(state.Stamps, operation.SourceRoot, destination, operation.RelativePath);
        }
    }

    /// <summary>
    /// Mutable counters and pending directory stamps shared by the sync and async plan loops.
    /// </summary>
    private sealed class CopyRunState {
        /// <summary>Gets or sets the files copied so far.</summary>
        public long Files { get; set; }

        /// <summary>Gets or sets the bytes copied so far.</summary>
        public long Bytes { get; set; }

        /// <summary>Gets or sets the directories created so far.</summary>
        public long Directories { get; set; }

        /// <summary>Gets the pending directory timestamp stamps.</summary>
        public List<DirectoryStamp> Stamps { get; } = [];
    }

    /// <summary>
    /// Rejects undefined policy values instead of letting them fall through to
    /// overwrite-like behavior in the per-file and per-directory policy checks.
    /// </summary>
    /// <param name="options">The copy options.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the policy is not a defined <see cref="FileQueryCopyPolicy"/> value.</exception>
    private static void ValidatePolicy(FileQueryCopyOptions options) {
        if(options.Policy is not (FileQueryCopyPolicy.FailIfExists or FileQueryCopyPolicy.Skip or FileQueryCopyPolicy.Overwrite)) {
            throw new ArgumentOutOfRangeException(nameof(options), options.Policy, "Unknown copy policy.");
        }
    }

    /// <summary>
    /// Ensures a destination directory exists according to the overwrite policy.
    /// </summary>
    /// <param name="target">The destination directory path.</param>
    /// <param name="policy">The overwrite policy.</param>
    /// <param name="dryRun">When <see langword="true"/>, predict the outcome without creating anything.</param>
    /// <returns><see langword="true"/> when the directory was created, already existed, or (dry run) would be created.</returns>
    /// <exception cref="IOException">Thrown when a file blocks the directory or the policy forbids overwriting.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="policy"/> is not a defined <see cref="FileQueryCopyPolicy"/> value.</exception>
    private static bool HandleExistingDirectory(string target, FileQueryCopyPolicy policy, bool dryRun) {
        if(File.Exists(target)) {
            throw new IOException($"Cannot create directory '{target}': a file already exists at that path.");
        }

        if(Directory.Exists(target)) {
            return policy switch {
                FileQueryCopyPolicy.FailIfExists => throw new IOException($"The destination directory already exists: '{target}'."),
                FileQueryCopyPolicy.Skip => false,
                FileQueryCopyPolicy.Overwrite => true,
                _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown copy policy.")
            };
        }

        if(!dryRun) {
            Directory.CreateDirectory(target);
        }

        return true;
    }

    /// <summary>
    /// Copies one file through a temporary sibling so failures never leave a truncated file.
    /// </summary>
    /// <param name="source">The absolute source file.</param>
    /// <param name="target">The absolute destination file.</param>
    /// <param name="options">The copy options.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The bytes written, or <see langword="null"/> when the file was skipped.</returns>
    /// <exception cref="IOException">Thrown when the copy fails or the policy forbids overwriting.</exception>
    /// <exception cref="OperationCanceledException">Thrown when cancellation is requested.</exception>
    private static long? CopyFile(string source, string target, FileQueryCopyOptions options, CancellationToken cancellationToken) {
        if(!ShouldCopyFile(target, options.Policy)) {
            return null;
        }

        if(options.DryRun) {
            using var probe = File.OpenRead(source);
            return probe.Length;
        }

        var parent = Path.GetDirectoryName(target);

        if(!string.IsNullOrEmpty(parent)) {
            Directory.CreateDirectory(parent);
        }

        // Captured before the copy so a source touched mid-copy does not skew the stamp.
        var lastWriteUtc = options.PreserveTimestamps ? File.GetLastWriteTimeUtc(source) : default;
        var creationUtc = options.PreserveTimestamps ? File.GetCreationTimeUtc(source) : default;

        // A random sibling name avoids clashing with concurrent exports of the same tree.
        var staging = $"{target}.filequery-{Guid.NewGuid:N}.tmp";

        try {
            var written = StreamCopy(source, staging, cancellationToken);
            File.Move(staging, target, overwrite: true);

            if(options.PreserveTimestamps) {
                ApplyTimestamps(target, lastWriteUtc, creationUtc);
            }

            return written;
        }
        catch {
            TryDelete(staging);
            throw;
        }
    }

    /// <summary>
    /// Asynchronously copies one file through a temporary sibling so failures never leave
    /// a truncated file; mirrors <see cref="CopyFile"/>.
    /// </summary>
    /// <param name="source">The absolute source file.</param>
    /// <param name="target">The absolute destination file.</param>
    /// <param name="options">The copy options.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task producing the bytes written, or <see langword="null"/> when the file was skipped.</returns>
    /// <exception cref="IOException">Thrown when the copy fails or the policy forbids overwriting.</exception>
    /// <exception cref="OperationCanceledException">Thrown when cancellation is requested.</exception>
    private static async Task<long?> CopyFileAsync(string source, string target, FileQueryCopyOptions options, CancellationToken cancellationToken) {
        if(!ShouldCopyFile(target, options.Policy)) {
            return null;
        }

        if(options.DryRun) {
            await using var probe = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, COPY_BUFFER_SIZE, useAsync: true);
            return probe.Length;
        }

        var parent = Path.GetDirectoryName(target);

        if(!string.IsNullOrEmpty(parent)) {
            Directory.CreateDirectory(parent);
        }

        var lastWriteUtc = options.PreserveTimestamps ? File.GetLastWriteTimeUtc(source) : default;
        var creationUtc = options.PreserveTimestamps ? File.GetCreationTimeUtc(source) : default;

        var staging = $"{target}.filequery-{Guid.NewGuid:N}.tmp";

        try {
            var written = await StreamCopyAsync(source, staging, cancellationToken).ConfigureAwait(false);
            File.Move(staging, target, overwrite: true);

            if(options.PreserveTimestamps) {
                ApplyTimestamps(target, lastWriteUtc, creationUtc);
            }

            return written;
        }
        catch {
            TryDelete(staging);
            throw;
        }
    }

    /// <summary>
    /// Applies the overwrite policy to an existing destination file target.
    /// </summary>
    /// <param name="target">The absolute destination file.</param>
    /// <param name="policy">The overwrite policy.</param>
    /// <returns><see langword="true"/> when the copy should proceed.</returns>
    /// <exception cref="IOException">Thrown when the policy forbids overwriting or a directory blocks the file.</exception>
    private static bool ShouldCopyFile(string target, FileQueryCopyPolicy policy) {
        if(File.Exists(target) || Directory.Exists(target)) {
            if(policy is FileQueryCopyPolicy.FailIfExists) {
                throw new IOException($"The destination file already exists: '{target}'.");
            }

            if(policy is FileQueryCopyPolicy.Skip) {
                return false;
            }

            if(Directory.Exists(target)) {
                throw new IOException($"Cannot overwrite directory '{target}' with a file.");
            }
        }

        return true;
    }

    /// <summary>
    /// Streams a file with a pooled buffer, counting bytes and honoring cancellation.
    /// </summary>
    /// <param name="source">The absolute source file.</param>
    /// <param name="staging">The absolute staging file.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The bytes written.</returns>
    private static long StreamCopy(string source, string staging, CancellationToken cancellationToken) {
        var buffer = ArrayPool<byte>.Shared.Rent(COPY_BUFFER_SIZE);

        try {
            using var input = File.OpenRead(source);
            using var output = new FileStream(staging, FileMode.Create, FileAccess.Write, FileShare.None);
            long written = 0;
            int read;

            while((read = input.Read(buffer, 0, buffer.Length)) > 0) {
                cancellationToken.ThrowIfCancellationRequested();
                output.Write(buffer, 0, read);
                written += read;
            }

            return written;
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Asynchronously streams a file with a pooled buffer, counting bytes and honoring cancellation.
    /// </summary>
    /// <param name="source">The absolute source file.</param>
    /// <param name="staging">The absolute staging file.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task producing the bytes written.</returns>
    /// <exception cref="OperationCanceledException">Thrown when cancellation is requested.</exception>
    private static async Task<long> StreamCopyAsync(string source, string staging, CancellationToken cancellationToken) {
        var buffer = ArrayPool<byte>.Shared.Rent(COPY_BUFFER_SIZE);

        try {
            await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, COPY_BUFFER_SIZE, useAsync: true);
            await using var output = new FileStream(staging, FileMode.Create, FileAccess.Write, FileShare.None, COPY_BUFFER_SIZE, useAsync: true);
            long written = 0;
            int read;

            while((read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0) {
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                written += read;
            }

            return written;
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Queues a timestamp stamp for every ancestor directory of a copied file, so implicitly
    /// created parent directories also reflect their source counterparts.
    /// </summary>
    /// <param name="stamps">The pending stamps.</param>
    /// <param name="sourceRoot">The root the source path is relative to.</param>
    /// <param name="destination">The absolute destination directory.</param>
    /// <param name="relativePath">The destination-relative file path.</param>
    private static void RecordAncestorStamps(List<DirectoryStamp> stamps, string sourceRoot, string destination, string relativePath) {
        var segments = relativePath.Split('/');
        var current = string.Empty;

        for(var i = 0; i < segments.Length - 1; i++) {
            current = current.Length == 0 ? segments[i] : $"{current}/{segments[i]}";
            var native = current.Replace('/', Path.DirectorySeparatorChar);
            stamps.Add(new DirectoryStamp(Path.Combine(sourceRoot, native), Path.Combine(destination, native), current));
        }
    }

    /// <summary>
    /// Applies queued directory stamps deepest-first, after all files are in place, so
    /// creating children cannot overwrite a parent stamp with its own creation time.
    /// </summary>
    /// <param name="stamps">The pending stamps.</param>
    private static void ApplyDirectoryStamps(List<DirectoryStamp> stamps) {
        var ready = stamps
            .Distinct()
            .Where(static s => Directory.Exists(s.Source) && Directory.Exists(s.Target))
            .OrderByDescending(static s => s.RelativePath.Count(static c => c == '/'));

        foreach(var stamp in ready) {
            ApplyTimestamps(stamp.Target, Directory.GetLastWriteTimeUtc(stamp.Source), Directory.GetCreationTimeUtc(stamp.Source));
        }
    }

    /// <summary>
    /// Best-effort timestamp application: last-write time always; creation time only where
    /// the platform supports setting it. Failures never fail the copy itself.
    /// </summary>
    /// <param name="target">The destination file or directory.</param>
    /// <param name="lastWriteUtc">The source last-write time (UTC).</param>
    /// <param name="creationUtc">The source creation time (UTC).</param>
    private static void ApplyTimestamps(string target, DateTime lastWriteUtc, DateTime creationUtc) {
        var isDirectory = Directory.Exists(target);

        try {
            if(isDirectory) {
                Directory.SetCreationTimeUtc(target, creationUtc);
            } else {
                File.SetCreationTimeUtc(target, creationUtc);
            }
        }
        catch(PlatformNotSupportedException) {
            // Creation time cannot be set on this platform; last-write time still applies.
        }
        catch(IOException) {
            // Best effort: timestamps are metadata polish, not copy correctness.
        }
        catch(UnauthorizedAccessException) {
            // Best effort: timestamps are metadata polish, not copy correctness.
        }

        try {
            if(isDirectory) {
                Directory.SetLastWriteTimeUtc(target, lastWriteUtc);
            } else {
                File.SetLastWriteTimeUtc(target, lastWriteUtc);
            }
        }
        catch(IOException) {
            // Best effort: timestamps are metadata polish, not copy correctness.
        }
        catch(UnauthorizedAccessException) {
            // Best effort: timestamps are metadata polish, not copy correctness.
        }
    }

    /// <summary>
    /// Deletes a staging file without masking the original failure.
    /// </summary>
    /// <param name="path">The staging file path.</param>
    private static void TryDelete(string path) {
        try {
            File.Delete(path);
        }
        catch(IOException) {
            // Best effort: the original copy failure matters, not this cleanup.
        }
        catch(UnauthorizedAccessException) {
            // Best effort: the original copy failure matters, not this cleanup.
        }
    }

    /// <summary>
    /// Reports progress when a sink is attached.
    /// </summary>
    /// <param name="progress">The optional progress sink.</param>
    /// <param name="files">The files copied so far.</param>
    /// <param name="bytes">The bytes copied so far.</param>
    /// <param name="directories">The directories created so far.</param>
    /// <param name="current">The current relative path.</param>
    private static void Report(
        IProgress<FileQueryCopyProgress>? progress,
        long files,
        long bytes,
        long directories,
        string current
    ) => progress?.Report(new FileQueryCopyProgress(files, bytes, directories, current));

    /// <summary>
    /// A single validated source-to-relative-path copy step.
    /// </summary>
    /// <param name="SourceRoot">The root the source path is relative to.</param>
    /// <param name="Source">The absolute source path.</param>
    /// <param name="RelativePath">The destination-relative path.</param>
    /// <param name="IsDirectory">Whether the source is a directory.</param>
    private sealed record CopyOperation(string SourceRoot, string Source, string RelativePath, bool IsDirectory);

    /// <summary>
    /// A recreated directory pending a timestamp stamp from its source counterpart.
    /// </summary>
    /// <param name="Source">The absolute source directory.</param>
    /// <param name="Target">The absolute destination directory.</param>
    /// <param name="RelativePath">The destination-relative path (drives deepest-first ordering).</param>
    private sealed record DirectoryStamp(string Source, string Target, string RelativePath);
}
