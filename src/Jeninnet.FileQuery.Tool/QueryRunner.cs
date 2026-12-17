//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Jeninnet.FileQuery.Export;
using Jeninnet.FileQuery.Tool.Git;
using Jeninnet.FileQuery.Traversal;
using Jeninnet.FileQuery.Watching;

namespace Jeninnet.FileQuery.Tool;

/// <summary>
/// Executes a validated <see cref="QueryRequest"/> and writes its matches.
/// </summary>
internal static class QueryRunner {
    private static readonly Lock WatchOutputLock = new();

    /// <summary>
    /// Runs the query and writes matching paths (or the match count) to <paramref name="output"/>.
    /// </summary>
    /// <param name="request">The validated query request.</param>
    /// <param name="output">The writer that receives the results.</param>
    /// <returns>The process exit code.</returns>
    public static int Run(QueryRequest request, TextWriter output) {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(output);

        if(request.Watch) {
            return RunWatchWithConsoleCancel(request, output);
        }

        if(request.CopyTo is not null) {
            return RunCopy(request, output);
        }

        var query = CreateQuery(
            request,
            ResolveIncludedPaths(request),
            request.Explain
                ? new ImmediateProgress<FileQueryDiagnostic>(diagnostic => WriteDiagnostic(diagnostic, request.JsonOutput, output))
                : null);
        var engine = FileQueryRuntime.Create();

        if(request.Explain) {
            // The diagnostic sink writes each result; enumeration drives the traversal.
            _ = engine.Execute(query).Count();
            output.Flush();
            return CliApplication.EXIT_SUCCESS;
        }

        if(request.JsonOutput) {
            foreach(var entry in engine.ExecuteEntries(query)) {
                WriteEntryJson(entry, output);
            }

            output.Flush();
            return CliApplication.EXIT_SUCCESS;
        }

        var matches = 0L;

        foreach(var path in engine.Execute(query)) {
            matches++;

            if(request.CountOnly) {
                continue;
            }

            var value = request.RelativePaths
                ? Path.GetRelativePath(request.Root, path)
                : path;

            output.Write(value);
            output.Write(request.NullSeparated ? '\0' : '\n');
        }

        if(request.CountOnly) {
            output.WriteLine(matches.ToString(CultureInfo.InvariantCulture));
        }

        output.Flush();

        return CliApplication.EXIT_SUCCESS;
    }

    /// <summary>
    /// Runs watch mode, translating Ctrl+C into cooperative cancellation.
    /// </summary>
    /// <param name="request">The validated query request.</param>
    /// <param name="output">The writer that receives change notifications.</param>
    /// <returns>The process exit code.</returns>
    private static int RunWatchWithConsoleCancel(QueryRequest request, TextWriter output) {
        using var cancellation = new CancellationTokenSource();
        void handler(object? _, ConsoleCancelEventArgs args) {
            args.Cancel = true;
            cancellation.Cancel();
        }

        Console.CancelKeyPress += handler;

        try {
            return RunWatch(request, output, cancellation.Token);
        }
        finally {
            Console.CancelKeyPress -= handler;
        }
    }

    /// <summary>
    /// Watches the query root and reports matched changes until cancellation.
    /// </summary>
    /// <param name="request">The validated query request.</param>
    /// <param name="output">The writer that receives change notifications.</param>
    /// <param name="cancellationToken">The cancellation token that stops watching.</param>
    /// <returns>The process exit code (<see cref="CliApplication.EXIT_SUCCESS"/> on clean cancellation).</returns>
    internal static int RunWatch(QueryRequest request, TextWriter output, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(output);

        var query = CreateQuery(request, ResolveIncludedPaths(request), diagnostics: null);
        using var watcher = new FileQueryWatcher(query, request.WatchDebounce);
        watcher.Changed += (_, change) => WriteWatchChanges(request, output, change);
        watcher.Error += (_, error) => WriteWatchError(output, error);

        watcher.Start();
        lock(WatchOutputLock) {
            output.WriteLine($"watching: {request.Root}");
            output.Flush();
        }

        // Wait without sync-over-async: a handle tripped by the cancellation callback.
        using var completed = new ManualResetEventSlim(false);

        try {
            completed.Wait(cancellationToken);
        }
        catch(OperationCanceledException) {
            // Cancellation (Ctrl+C or the caller's token) ends watching cleanly below.
        }

        watcher.Stop();
        return CliApplication.EXIT_SUCCESS;
    }

    /// <summary>
    /// Writes one line per changed path from a watch notification.
    /// </summary>
    /// <param name="request">The validated query request.</param>
    /// <param name="output">The writer that receives change notifications.</param>
    /// <param name="change">The change notification.</param>
    private static void WriteWatchChanges(QueryRequest request, TextWriter output, WatchChangedEventArgs change) {
        lock(WatchOutputLock) {
            foreach(var path in change.Added) {
                output.WriteLine($"added: {FormatWatchPath(request, path)}");
            }

            foreach(var path in change.Removed) {
                output.WriteLine($"removed: {FormatWatchPath(request, path)}");
            }

            foreach(var path in change.Modified) {
                output.WriteLine($"modified: {FormatWatchPath(request, path)}");
            }

            output.Flush();
        }
    }

    /// <summary>
    /// Writes a watcher error (for example a deleted root) without stopping the watch.
    /// </summary>
    /// <param name="output">The writer that receives change notifications.</param>
    /// <param name="error">The error notification.</param>
    private static void WriteWatchError(TextWriter output, WatcherErrorEventArgs error) {
        lock(WatchOutputLock) {
            output.WriteLine($"error: {error.Error.Message}");
            output.Flush();
        }
    }

    private static string FormatWatchPath(QueryRequest request, string path) =>
        request.RelativePaths ? Path.GetRelativePath(request.Root, path) : path;

    /// <summary>
    /// Exports the query matches to the destination directory and prints a one-line summary.
    /// </summary>
    /// <param name="request">The validated query request.</param>
    /// <param name="output">The writer that receives the summary.</param>
    /// <returns>The process exit code.</returns>
    private static int RunCopy(QueryRequest request, TextWriter output) {
        var query = CreateQuery(request, ResolveIncludedPaths(request), diagnostics: null);
        var engine = FileQueryRuntime.Create();
        var options = new FileQueryCopyOptions(Policy: request.CopyPolicy, PreserveTimestamps: request.PreserveTimestamps);

        var result = FileQueryExport.CopyTo(
            engine.Execute(query),
            sourceRoot: request.Root,
            destination: request.CopyTo!,
            options: options);

        output.WriteLine($"copied: {result.FilesCopied} files, {result.BytesCopied} bytes to {request.CopyTo}");
        output.Flush();
        return CliApplication.EXIT_SUCCESS;
    }

    /// <summary>
    /// Creates the immutable engine query from the validated request, without diagnostics.
    /// </summary>
    /// <param name="request">The validated query request.</param>
    /// <param name="includedPaths">The optional allow-list of root-relative paths.</param>
    /// <returns>The query descriptor passed to the engine.</returns>
    internal static FileQuery CreateQuery(
        QueryRequest request,
        IReadOnlyCollection<string>? includedPaths
    ) => CreateQuery(request, includedPaths, diagnostics: null);

    /// <summary>
    /// Creates the immutable engine query from the validated request.
    /// </summary>
    /// <param name="request">The validated query request.</param>
    /// <param name="includedPaths">The optional allow-list of root-relative paths.</param>
    /// <param name="diagnostics">The optional diagnostic sink used by explain mode.</param>
    /// <returns>The query descriptor passed to the engine.</returns>
    private static FileQuery CreateQuery(
        QueryRequest request,
        IReadOnlyCollection<string>? includedPaths,
        IProgress<FileQueryDiagnostic>? diagnostics
    ) {
        var patternInput = new PatternInput(
            TypedPatterns: request.TypedPatterns,
            InterpretationMode: request.InterpretationMode);

        var options = new FileQueryOptions(new FileQueryOptionsConfig(
            PatternInput: patternInput,
            RecurseSubdirectories: request.RecurseSubdirectories,
            MaxRecursionDepth: request.MaxRecursionDepth,
            IgnoreInaccessible: true,
            PatternMatchingMode: request.MatchingMode,
            CaseSensitivity: request.CaseSensitivity,
            Traversal: new TraversalOptions(SymlinkPolicy: request.SymlinkPolicy),
            AuditMatches: diagnostics is not null,
            Diagnostics: diagnostics,
            GitIgnoreFiles: request.GitIgnoreFiles,
            Limits: request.Limits) {
            IncludedPaths = includedPaths
        });

        return new FileQuery(request.Root, options);
    }

    /// <summary>
    /// Writes an explanation in text or JSON form.
    /// </summary>
    /// <param name="diagnostic">The diagnostic reported by the engine.</param>
    /// <param name="json">Whether to write JSON.</param>
    /// <param name="output">The writer that receives the result.</param>
    private static void WriteDiagnostic(FileQueryDiagnostic diagnostic, bool json, TextWriter output) {
        if(!string.Equals(diagnostic.EntryKind, "File", StringComparison.Ordinal)) {
            return;
        }

        if(json) {
            WriteDiagnosticJson(diagnostic, output);
            return;
        }

        WriteExplanation(diagnostic, output);
    }

    /// <summary>
    /// Writes one tab-separated explanation line for a file.
    /// </summary>
    /// <param name="diagnostic">The diagnostic reported by the engine.</param>
    /// <param name="output">The writer that receives the line.</param>
    private static void WriteExplanation(FileQueryDiagnostic diagnostic, TextWriter output) {
        var outcome = string.Equals(diagnostic.Outcome, "Include", StringComparison.Ordinal)
            ? "include"
            : "exclude";
        var reason = diagnostic.Reason
            .Replace('\t', ' ')
            .Replace('\r', ' ')
            .Replace('\n', ' ');

        output.Write(outcome);
        output.Write('\t');
        output.Write(diagnostic.RelativePath);
        output.Write('\t');
        output.WriteLine(reason);
    }

    /// <summary>
    /// Writes one newline-delimited JSON object for a matched entry.
    /// </summary>
    /// <param name="entry">The matched entry.</param>
    /// <param name="output">The writer that receives the line.</param>
    private static void WriteEntryJson(FileQueryEntry entry, TextWriter output) {
        var line = SerializeJson(writer => {
            writer.WriteString("path", entry.FullPath);
            writer.WriteString("relativePath", entry.RelativePath);
            writer.WriteNumber("length", entry.Length);
            writer.WriteString("createdUtc", entry.CreationTimeUtc);
            writer.WriteString("modifiedUtc", entry.LastWriteTimeUtc);
            WriteAttributes(writer, entry.Attributes);
            writer.WriteBoolean("isDirectory", entry.IsDirectory);
        });

        output.WriteLine(line);
    }

    /// <summary>
    /// Writes one newline-delimited JSON object for an explanation.
    /// </summary>
    /// <param name="diagnostic">The diagnostic reported by the engine.</param>
    /// <param name="output">The writer that receives the line.</param>
    private static void WriteDiagnosticJson(FileQueryDiagnostic diagnostic, TextWriter output) {
        var line = SerializeJson(writer => {
            writer.WriteString("path", diagnostic.Path);
            writer.WriteString("relativePath", diagnostic.RelativePath);
            writer.WriteString("entryKind", diagnostic.EntryKind);
            writer.WriteString("outcome", ToJsonOutcome(diagnostic.Outcome));
            writer.WriteString("reason", diagnostic.Reason);

            if(diagnostic.Length is { } length) {
                writer.WriteNumber("length", length);
            }

            if(diagnostic.CreationTimeUtc is { } createdUtc) {
                writer.WriteString("createdUtc", createdUtc);
            }

            if(diagnostic.LastWriteTimeUtc is { } lastWriteUtc) {
                writer.WriteString("modifiedUtc", lastWriteUtc);
            }

            if(diagnostic.Attributes is { } attributes) {
                WriteAttributes(writer, attributes);
            }

            if(diagnostic.IsDirectory is { } isDirectory) {
                writer.WriteBoolean("isDirectory", isDirectory);
            }

            writer.WriteString("patternKind", diagnostic.PatternKind?.ToString());
            writer.WriteString("pattern", diagnostic.Pattern);

            if(diagnostic.PatternIndex is { } patternIndex) {
                writer.WriteNumber("patternIndex", patternIndex);
            } else {
                writer.WriteNull("patternIndex");
            }
        });

        output.WriteLine(line);
    }

    /// <summary>
    /// Writes an attribute array with stable flag names.
    /// </summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="attributes">The attribute flags.</param>
    private static void WriteAttributes(Utf8JsonWriter writer, FileAttributes attributes) {
        writer.WriteStartArray("attributes");

        foreach(var value in Enum.GetValues<FileAttributes>()) {
            if(value is not FileAttributes.None && (attributes & value) == value) {
                writer.WriteStringValue(value.ToString());
            }
        }

        writer.WriteEndArray();
    }

    /// <summary>
    /// Serializes a JSON object into a single line.
    /// </summary>
    /// <param name="writeProperties">The callback that writes the object properties.</param>
    /// <returns>The JSON text without a trailing newline.</returns>
    private static string SerializeJson(Action<Utf8JsonWriter> writeProperties) {
        var buffer = new ArrayBufferWriter<byte>();
        using(var writer = new Utf8JsonWriter(buffer)) {
            writer.WriteStartObject();
            writeProperties(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>
    /// Maps the engine outcome to the stable lowercase JSON value.
    /// </summary>
    /// <param name="outcome">The engine outcome.</param>
    private static string ToJsonOutcome(string outcome) =>
        outcome switch {
            "Include" => "include",
            "Exclude" => "exclude",
            _ => "nomatch"
        };

    /// <summary>
    /// Resolves the allow-list for a diff-aware query.
    /// </summary>
    /// <param name="request">The validated query request.</param>
    /// <returns>The allowed root-relative paths, or <see langword="null"/> when the query is not diff-aware.</returns>
    internal static IReadOnlyCollection<string>? ResolveIncludedPaths(QueryRequest request) {
        if(request.ChangedSince is null && request.ChangedSinceDate is null) {
            return null;
        }

        var changeSet = GitChangeReader.Read(
            request.Root,
            request.ChangedSince,
            request.ChangedSinceDate,
            request.IncludeUntracked);

        return RebaseToRoot(changeSet);
    }

    /// <summary>
    /// Rebases repository-relative change paths onto the query root.
    /// </summary>
    /// <param name="changeSet">The change set reported by Git.</param>
    /// <returns>The paths relative to the queried directory.</returns>
    private static IReadOnlyList<string> RebaseToRoot(GitChangeSet changeSet) {
        var prefix = changeSet.RootPrefix;

        if(prefix.Length == 0) {
            return changeSet.ExistingPaths;
        }

        // Windows and macOS filesystems are case-insensitive; Git reports the on-disk casing.
        var comparison = OperatingSystem.IsLinux()
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        return [.. changeSet.ExistingPaths
            .Where(path => path.StartsWith(prefix, comparison))
            .Select(path => path[prefix.Length..])];
    }
}
