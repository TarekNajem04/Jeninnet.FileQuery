//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.CommandLine;
using Jeninnet.FileQuery.CommandLine;

namespace Jeninnet.FileQuery.Tool;

/// <summary>
/// Defines the command-line surface of the <c>dotnet-filequery</c> tool.
/// </summary>
internal sealed class ToolOptions : CommandLinePatternOptions {
    private const string OPTION_NAME_ROOT = "--root";
    private const string OPTION_ALIAS_ROOT = "-r";
    private const string OPTION_NAME_DIALECT = "--dialect";
    private const string OPTION_NAME_NO_RECURSIVE = "--no-recursive";
    private const string OPTION_NAME_DEPTH = "--depth";
    private const string OPTION_NAME_IGNORE_CASE = "--ignore-case";
    private const string OPTION_NAME_SYMLINKS = "--symlinks";
    private const string OPTION_NAME_SAFE = "--safe";
    private const string OPTION_NAME_RELATIVE = "--relative";
    private const string OPTION_NAME_NULL = "--null";
    private const string OPTION_ALIAS_NULL = "-0";
    private const string OPTION_NAME_COUNT = "--count";
    private const string OPTION_NAME_CHANGED_SINCE = "--changed-since";
    private const string OPTION_NAME_CHANGED_SINCE_DATE = "--changed-since-date";
    private const string OPTION_NAME_NO_UNTRACKED = "--no-untracked";
    private const string OPTION_NAME_EXPLAIN = "--explain";
    private const string OPTION_NAME_IGNORE_FILES = "--ignore-files";
    private const string OPTION_NAME_GLOBAL_IGNORE = "--global-ignore";
    private const string OPTION_NAME_STANDARD_EXCLUDES = "--standard-excludes";
    private const string OPTION_NAME_CONFIG = "--config";
    private const string OPTION_NAME_WATCH = "--watch";
    private const string OPTION_NAME_WATCH_DEBOUNCE_MS = "--watch-debounce-ms";
    private const string OPTION_NAME_COPY_TO = "--copy-to";
    private const string OPTION_NAME_COPY_POLICY = "--copy-policy";
    private const string OPTION_NAME_PRESERVE_TIMESTAMPS = "--preserve-timestamps";
    private const string OPTION_NAME_MAX_ENTRIES = "--max-entries";
    private const string OPTION_NAME_MAX_BYTES = "--max-bytes";
    private const string OPTION_NAME_MAX_DURATION_SECONDS = "--max-duration-seconds";
    private const string OPTION_NAME_REPO = "--repo";
    private const string OPTION_NAME_JSON = "--json";

    /// <summary>
    /// Gets the positional patterns to match. Each value may contain multiple semicolon-separated patterns.
    /// </summary>
    public Argument<string[]> PositionalPatterns { get; }

    /// <summary>
    /// Gets the root directory option.
    /// </summary>
    public Option<string?> Root { get; }

    /// <summary>
    /// Gets the dialect option that forces a single pattern language.
    /// </summary>
    public Option<string?> Dialect { get; }

    /// <summary>
    /// Gets the option that disables recursion into subdirectories.
    /// </summary>
    public Option<bool> NoRecursive { get; }

    /// <summary>
    /// Gets the maximum recursion depth option.
    /// </summary>
    public Option<int?> Depth { get; }

    /// <summary>
    /// Gets the case-insensitive matching option.
    /// </summary>
    public Option<bool> IgnoreCase { get; }

    /// <summary>
    /// Gets the symbolic link policy option.
    /// </summary>
    public Option<string?> Symlinks { get; }

    /// <summary>
    /// Gets the option that applies the safe traversal preset (follow symbolic links with
    /// cycle detection, skip inaccessible entries and recoverable errors). An explicit
    /// <c>--symlinks</c> value wins over <c>--safe</c>.
    /// </summary>
    public Option<bool> Safe { get; }

    /// <summary>
    /// Gets the option that emits paths relative to the root directory.
    /// </summary>
    public Option<bool> Relative { get; }

    /// <summary>
    /// Gets the option that separates paths with a NUL character instead of a newline.
    /// </summary>
    public Option<bool> NullSeparated { get; }

    /// <summary>
    /// Gets the option that prints only the number of matching files.
    /// </summary>
    public Option<bool> Count { get; }

    /// <summary>
    /// Gets the option that limits the query to files changed since a Git revision.
    /// </summary>
    public Option<string?> ChangedSince { get; }

    /// <summary>
    /// Gets the option that limits the query to files changed since a timestamp.
    /// </summary>
    public Option<string?> ChangedSinceDate { get; }

    /// <summary>
    /// Gets the option that excludes untracked files from a change-set query.
    /// </summary>
    public Option<bool> NoUntracked { get; }

    /// <summary>
    /// Gets the option that writes per-file include/exclude explanations instead of matches.
    /// </summary>
    public Option<bool> Explain { get; }

    /// <summary>
    /// Gets the option that loads Git ignore files into the query.
    /// </summary>
    public Option<bool> IgnoreFiles { get; }

    /// <summary>
    /// Gets the option that supplies an additional global Git ignore file.
    /// </summary>
    public Option<string?> GlobalIgnore { get; }

    /// <summary>
    /// Gets the option that excludes the curated set of well-known junk directories.
    /// Implies ignore-file loading; composes with every other ignore option.
    /// </summary>
    public Option<bool> StandardExcludes { get; }

    /// <summary>
    /// Gets the option that loads a reusable JSON query profile (command-line flags win).
    /// </summary>
    public Option<string?> Config { get; }

    /// <summary>
    /// Gets the option that watches the root and reports matched changes as they happen.
    /// </summary>
    public Option<bool> Watch { get; }

    /// <summary>
    /// Gets the option that sets the watch debounce interval in milliseconds. Requires <c>--watch</c>.
    /// </summary>
    public Option<int?> WatchDebounceMs { get; }

    /// <summary>
    /// Gets the option that exports matches to a destination directory instead of printing them.
    /// </summary>
    public Option<string?> CopyTo { get; }

    /// <summary>
    /// Gets the option that sets the export overwrite policy. Requires <c>--copy-to</c>.
    /// </summary>
    public Option<string?> CopyPolicy { get; }

    /// <summary>
    /// Gets the option that preserves source timestamps on exported files. Requires <c>--copy-to</c>.
    /// </summary>
    public Option<bool> PreserveTimestamps { get; }

    /// <summary>
    /// Gets the option that bounds the number of entries examined during traversal.
    /// </summary>
    public Option<long?> MaxEntries { get; }

    /// <summary>
    /// Gets the option that bounds the total size of matched files.
    /// </summary>
    public Option<long?> MaxBytes { get; }

    /// <summary>
    /// Gets the option that bounds the traversal duration in seconds.
    /// </summary>
    public Option<int?> MaxDurationSeconds { get; }

    /// <summary>
    /// Gets the option that roots the query at the enclosing Git repository and loads its
    /// ignore files with global-excludes auto-detection.
    /// </summary>
    public Option<bool> Repo { get; }

    /// <summary>
    /// Gets the option that writes newline-delimited JSON objects with entry metadata.
    /// </summary>
    public Option<bool> JsonOutput { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ToolOptions"/> class.
    /// </summary>
    public ToolOptions() {
        PositionalPatterns = new Argument<string[]>("patterns") {
            Description =
                """
                Patterns to match. Each value may contain multiple patterns separated by ';'.
                Defaults to every file when omitted.
                """,
            Arity = ArgumentArity.ZeroOrMore
        };

        Root = new Option<string?>(OPTION_NAME_ROOT, OPTION_ALIAS_ROOT) {
            Description = "Root directory to search. Defaults to the current directory.",
            DefaultValueFactory = static _ => ".",
            Arity = ArgumentArity.ExactlyOne
        };

        Dialect = new Option<string?>(OPTION_NAME_DIALECT) {
            Description = "Force one pattern dialect: hybrid (default), gitignore, glob, or regex.",
            DefaultValueFactory = static _ => "hybrid",
            Arity = ArgumentArity.ExactlyOne
        };

        NoRecursive = new Option<bool>(OPTION_NAME_NO_RECURSIVE) {
            Description = "Search only the root directory; do not descend into subdirectories.",
            Arity = ArgumentArity.Zero
        };

        Depth = new Option<int?>(OPTION_NAME_DEPTH) {
            Description = "Maximum recursion depth. 0 searches the root directory only.",
            Arity = ArgumentArity.ExactlyOne
        };

        IgnoreCase = new Option<bool>(OPTION_NAME_IGNORE_CASE) {
            Description = "Match pattern characters without case sensitivity.",
            Arity = ArgumentArity.Zero
        };

        Symlinks = new Option<string?>(OPTION_NAME_SYMLINKS) {
            Description = "Symbolic link policy: ignore (default), follow, or follow-with-cycle-detection.",
            DefaultValueFactory = static _ => "ignore",
            Arity = ArgumentArity.ExactlyOne
        };

        Safe = new Option<bool>(OPTION_NAME_SAFE) {
            Description = "Use the safe traversal preset: follow symbolic links with cycle detection and skip inaccessible entries. An explicit --symlinks value overrides it.",
            Arity = ArgumentArity.Zero
        };

        Relative = new Option<bool>(OPTION_NAME_RELATIVE) {
            Description = "Write paths relative to the root directory instead of absolute paths.",
            Arity = ArgumentArity.Zero
        };

        NullSeparated = new Option<bool>(OPTION_NAME_NULL, OPTION_ALIAS_NULL) {
            Description = "Separate output paths with a NUL character (for xargs -0 and similar tools).",
            Arity = ArgumentArity.Zero
        };

        Count = new Option<bool>(OPTION_NAME_COUNT) {
            Description = "Write only the number of matching files.",
            Arity = ArgumentArity.Zero
        };

        ChangedSince = new Option<string?>(OPTION_NAME_CHANGED_SINCE) {
            Description = "Limit the query to files changed since a commit, tag, or branch (includes untracked files).",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        ChangedSinceDate = new Option<string?>(OPTION_NAME_CHANGED_SINCE_DATE) {
            Description = "Limit the query to files changed since an ISO 8601 timestamp (uses the last commit before it).",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        NoUntracked = new Option<bool>(OPTION_NAME_NO_UNTRACKED) {
            Description = "Exclude untracked files when a --changed-since baseline is used.",
            Arity = ArgumentArity.Zero
        };

        Explain = new Option<bool>(OPTION_NAME_EXPLAIN) {
            Description = "Write one line per file with its include/exclude outcome and reason instead of matching paths.",
            Arity = ArgumentArity.Zero
        };

        IgnoreFiles = new Option<bool>(OPTION_NAME_IGNORE_FILES) {
            Description = "Load .gitignore files (root and nested), .git/info/exclude, and the optional --global-ignore file.",
            Arity = ArgumentArity.Zero
        };

        StandardExcludes = new Option<bool>(OPTION_NAME_STANDARD_EXCLUDES) {
            Description = "Exclude well-known junk directories (VCS metadata, dependencies, build outputs). Implies ignore-file loading.",
            Arity = ArgumentArity.Zero
        };

        GlobalIgnore = new Option<string?>(OPTION_NAME_GLOBAL_IGNORE) {
            Description = "Additional global Git ignore file to load with --ignore-files. Relative paths are resolved against the root.",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        Repo = new Option<bool>(OPTION_NAME_REPO) {
            Description = "Root the query at the enclosing Git repository and load its ignore files with global-excludes auto-detection.",
            Arity = ArgumentArity.Zero
        };

        Config = new Option<string?>(OPTION_NAME_CONFIG) {
            Description = "Load a reusable JSON query profile. Explicit command-line flags override profile values.",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        Watch = new Option<bool>(OPTION_NAME_WATCH) {
            Description = "Watch the root and print added/removed/modified matches as files change. Runs until Ctrl+C.",
            Arity = ArgumentArity.Zero
        };

        WatchDebounceMs = new Option<int?>(OPTION_NAME_WATCH_DEBOUNCE_MS) {
            Description = "Debounce interval in milliseconds for --watch (default 250).",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        CopyTo = new Option<string?>(OPTION_NAME_COPY_TO) {
            Description = "Export matches to this destination directory (created when missing) instead of printing them.",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        CopyPolicy = new Option<string?>(OPTION_NAME_COPY_POLICY) {
            Description = "Export overwrite policy: fail-if-exists (default), skip, or overwrite. Requires --copy-to.",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        PreserveTimestamps = new Option<bool>(OPTION_NAME_PRESERVE_TIMESTAMPS) {
            Description = "Preserve source timestamps on exported files and recreated directories. Requires --copy-to."
        };

        MaxEntries = new Option<long?>(OPTION_NAME_MAX_ENTRIES) {
            Description = "Maximum number of entries to examine before failing (safety budget).",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        MaxBytes = new Option<long?>(OPTION_NAME_MAX_BYTES) {
            Description = "Maximum total size in bytes of matched files before failing (safety budget).",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        MaxDurationSeconds = new Option<int?>(OPTION_NAME_MAX_DURATION_SECONDS) {
            Description = "Maximum traversal duration in seconds before failing (safety budget).",
            DefaultValueFactory = static _ => default,
            Arity = ArgumentArity.ExactlyOne
        };

        JsonOutput = new Option<bool>(OPTION_NAME_JSON) {
            Description = "Write one JSON object per line with path and metadata; combine with --explain for outcomes and reasons.",
            Arity = ArgumentArity.Zero
        };
    }

    /// <summary>
    /// Returns all supported command-line options, including the inherited pattern options.
    /// </summary>
    /// <returns>The complete list of options accepted by the root command.</returns>
    public override List<Option> GetCommandOptions() =>
        [
            .. base.GetCommandOptions(),
            Root,
            Dialect,
            NoRecursive,
            Depth,
            IgnoreCase,
            Symlinks,
            Safe,
            Relative,
            NullSeparated,
            Count,
            ChangedSince,
            ChangedSinceDate,
            NoUntracked,
            Explain,
            IgnoreFiles,
            GlobalIgnore,
            StandardExcludes,
            Repo,
            Config,
            Watch,
            WatchDebounceMs,
            CopyTo,
            CopyPolicy,
            PreserveTimestamps,
            MaxEntries,
            MaxBytes,
            MaxDurationSeconds,
            JsonOutput,
        ];
}
