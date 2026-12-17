//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using Jeninnet.FileQuery.GitIgnore;

namespace Jeninnet.FileQuery;

/// <summary>
/// Provides a fluent API for configuring file system queries.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="FileQueryBuilder"/> represents a mutable <strong>configuration pipeline</strong>.
/// Each method updates and returns the same builder instance.
/// Call <see cref="Build"/> to produce the immutable <see cref="FileQuery"/> descriptor.
/// </para>
/// <para>
/// <strong>Thread safety:</strong> A single builder instance must not be shared across threads.
/// </para>
/// </remarks>
public sealed class FileQueryBuilder {
    private IFileQueryEngine? _engine;
    private readonly IFileSystem _fileSystem;
    private readonly string _rootPath;
    private readonly Dictionary<PatternKind, List<string>> _patternStorage = [];
    private readonly Dictionary<PatternKind, HashSet<string>> _patternLookup = [];
    private PatternInterpretationMode _interpretationMode = PatternInterpretationMode.Hybrid;
    private PatternMatchingMode _patternMatchingMode = PatternMatchingMode.GitIgnore;
    private CaseSensitivity _caseSensitivity = CaseSensitivity.PlatformDefault;
    private bool _recurse = true;
    private int _maxRecursionDepth = FileQueryOptions.UNLIMITED_RECURSION_DEPTH;
    private TraversalOptions? _traversal;
    private bool _ignoreInaccessible = true;
    private bool _auditMatches;
    private IProgress<FileQueryDiagnostic>? _diagnostics;
    private FileQueryErrorRecoveryOptions? _errorRecovery;
    private FileQueryLimits? _limits;
    private List<string>? _includedPaths;
    private long? _minSize;
    private long? _maxSize;
    private DateTimeOffset? _modifiedAfter;
    private DateTimeOffset? _modifiedBefore;
    private FileAttributes _attributesToSkip = FileAttributes.None;
    private GitIgnoreOptions? _gitIgnoreFiles;
    private bool _standardExcludes;
    private bool _includeDirectories;

    /// <summary>
    /// Initializes a new <see cref="FileQueryBuilder"/> rooted at the specified directory.
    /// </summary>
    /// <param name="rootPath">
    /// The root directory from which traversal begins. Must not be null or empty.
    /// </param>
    /// <param name="fileSystem">
    /// The file system abstraction.
    /// </param>
    /// <param name="engine">
    /// An optional engine instance. When <see langword="null"/>, the default engine is
    /// created lazily by <see cref="Execute()"/> or <see cref="ExecuteAsync(CancellationToken)"/>.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="rootPath"/> is null or empty.
    /// </exception>
    internal FileQueryBuilder(string rootPath, IFileSystem fileSystem, IFileQueryEngine? engine = null) {
        ArgumentException.ThrowIfNullOrEmpty(rootPath);
        ArgumentNullException.ThrowIfNull(fileSystem);

        _rootPath = rootPath;
        _fileSystem = fileSystem;
        _engine = engine;
    }

    /// <summary>
    /// Creates a new <see cref="FileQueryBuilder"/> rooted at the specified directory using
    /// the default <see cref="IFileSystem"/>.
    /// </summary>
    /// <param name="rootPath">The absolute path of the root directory.</param>
    /// <returns>A builder instance used to configure the query.</returns>
    public static FileQueryBuilder From(string rootPath) => new(rootPath, FileSystem.Instance);

    /// <summary>
    /// Creates a new <see cref="FileQueryBuilder"/> rooted at the Git repository that contains
    /// the specified directory, with ignore-file loading enabled and global-excludes
    /// auto-detection turned on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The repository root is found by walking up to the enclosing <c>.git</c> directory or
    /// worktree pointer — the same structural discovery the ignore-file loader uses. The
    /// query then loads global excludes (including an auto-detected
    /// <c>core.excludesFile</c>), <c>.git/info/exclude</c>, and root plus nested
    /// <c>.gitignore</c> files with no further configuration.
    /// </para>
    /// </remarks>
    /// <param name="startDirectory">A directory inside the Git working tree; the query is rooted at the repository root.</param>
    /// <returns>A builder instance used to configure the query.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <paramref name="startDirectory"/> is not inside a Git working tree.</exception>
    public static FileQueryBuilder FromRepository(string startDirectory) {
        var root = GitRepository.TryFindRoot(startDirectory) ?? throw new InvalidOperationException($"'{startDirectory}' is not inside a Git working tree.");
        return new FileQueryBuilder(root, FileSystem.Instance)
            .UseGitIgnoreFiles(new GitIgnoreOptions { AutoDetectGlobalExcludes = true });
    }

    /// <summary>
    /// Adds one or more untyped patterns to the query.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Patterns are classified automatically using <see cref="PatternClassifier"/>
    /// when the query is executed in <see cref="PatternInterpretationMode.Hybrid"/> mode.
    /// </para>
    /// <para>
    /// Duplicate patterns (those already present in the builder) are ignored.
    /// </para>
    /// </remarks>
    /// <param name="patterns">
    /// A sequence of pattern strings. May include GitIgnore, Glob, or Regex prefixed patterns.
    /// </param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="patterns"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="patterns"/> contains empty or whitespace-only entries.
    /// </exception>
    public FileQueryBuilder Where(params IEnumerable<string> patterns) {
        ArgumentNullException.ThrowIfNull(patterns);

        foreach(var pattern in patterns) {
            if(string.IsNullOrWhiteSpace(pattern)) {
                throw new ArgumentException(
                    "Patterns cannot contain empty or whitespace-only entries.",
                    nameof(patterns));
            }

            // In Specific mode every untyped pattern is interpreted with the forced
            // dialect. Classifying it would silently produce a mismatched bucket,
            // which pattern validation rejects at Build time.
            var kind = _interpretationMode is PatternInterpretationMode.Hybrid
                ? PatternClassifier.Classify(pattern)
                : GetSpecificPatternKind();

            MergeIntoTypedBucket(kind, [pattern]);
        }

        return this;
    }

    /// <summary>
    /// Adds one or more patterns explicitly associated with a specific <see cref="PatternKind"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This overload bypasses automatic pattern classification and forces explicit semantics.
    /// Use this when you know the pattern dialect ahead of time and want to avoid classification overhead.
    /// </para>
    /// <para>
    /// Duplicate patterns within the same <paramref name="patternKind"/> bucket are ignored.
    /// </para>
    /// </remarks>
    /// <param name="patternKind">The semantic type of the supplied patterns. Must not be <see cref="PatternKind.Unknown"/>.</param>
    /// <param name="patterns">A sequence of pattern strings.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="patterns"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="patternKind"/> is <see cref="PatternKind.Unknown"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when <paramref name="patternKind"/> is incompatible with the current <see cref="PatternMatchingMode"/>.
    /// </exception>
    public FileQueryBuilder Where(PatternKind patternKind, IEnumerable<string> patterns) {
        ArgumentNullException.ThrowIfNull(patterns);

        if(patternKind is PatternKind.Unknown) {
            throw new ArgumentException(
                "Pattern type cannot be Unknown when adding typed patterns.",
                nameof(patternKind));
        }

        ValidatePatternType(patternKind);
        MergeIntoTypedBucket(patternKind, patterns);
        return this;
    }

    /// <summary>
    /// Adds multiple patterns grouped by pattern type to the query.
    /// </summary>
    /// <remarks>
    /// <para>
    /// All entries in <paramref name="typedPattern"/> are processed.
    /// For each key that already exists in the builder, new patterns are appended
    /// (duplicates within that bucket are skipped).
    /// </para>
    /// <para>
    /// Every dictionary entry is processed. Duplicate patterns within an existing bucket
    /// are skipped by the builder's merge logic.
    /// </para>
    /// </remarks>
    /// <param name="typedPattern">
    /// A dictionary mapping each <see cref="PatternKind"/> to the patterns for that dialect.
    /// No entry may use <see cref="PatternKind.Unknown"/> as a key.
    /// </param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="typedPattern"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when any key is <see cref="PatternKind.Unknown"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when any key is incompatible with the current <see cref="PatternMatchingMode"/>.
    /// </exception>
    public FileQueryBuilder Where(Dictionary<PatternKind, List<string>> typedPattern) {
        ArgumentNullException.ThrowIfNull(typedPattern);

        foreach(var (patternKind, patterns) in typedPattern) {
            if(patternKind is PatternKind.Unknown) {
                throw new ArgumentException(
                    "Pattern type cannot be Unknown when adding typed patterns.",
                    nameof(typedPattern));
            }

            ValidatePatternType(patternKind);

            // Add only missing items
            MergeIntoTypedBucket(patternKind, patterns);
        }

        return this;
    }

    /// <summary>
    /// Parses and adds multiple patterns from a single delimited string.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This overload is intended for simple scenarios such as CLI argument parsing.
    /// Splitting uses a fixed separator and applies <see cref="StringSplitOptions.RemoveEmptyEntries"/>.
    /// </para>
    /// <para>
    /// For advanced parsing (escaping, quoting, user input), split the string externally
    /// and call <see cref="Where(IEnumerable{string})"/> directly.
    /// </para>
    /// </remarks>
    /// <param name="delimitedPatterns">A semicolon-delimited (or custom-separated) pattern string. Must not be null or empty.</param>
    /// <param name="separator">The separator character. Defaults to <c>';'</c>.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="delimitedPatterns"/> is null or empty.</exception>
    public FileQueryBuilder Where(string delimitedPatterns, char separator = ';') {
        ArgumentException.ThrowIfNullOrEmpty(delimitedPatterns);
        return Where(
            delimitedPatterns
                .Split(separator, StringSplitOptions.RemoveEmptyEntries)
                .Select(static p => p.Trim())
        );
    }

    /// <summary>
    /// Configures the query to interpret patterns using <c>Hybrid</c> semantics
    /// (auto-detect GitIgnore, Glob, and Regex patterns).
    /// </summary>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder UsingHybrid() {
        _interpretationMode = PatternInterpretationMode.Hybrid;
        return this;
    }

    /// <summary>
    /// Configures the query to interpret all patterns using <c>GitIgnore</c> semantics.
    /// </summary>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder UsingGitIgnore() {
        _interpretationMode = PatternInterpretationMode.Specific;
        _patternMatchingMode = PatternMatchingMode.GitIgnore;
        return this;
    }

    /// <summary>
    /// Configures the query to interpret all patterns using <c>Glob</c> semantics.
    /// </summary>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder UsingGlob() {
        _interpretationMode = PatternInterpretationMode.Specific;
        _patternMatchingMode = PatternMatchingMode.Glob;
        return this;
    }

    /// <summary>
    /// Configures the query to interpret all patterns using <c>Regex</c> semantics.
    /// </summary>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder UsingRegex() {
        _interpretationMode = PatternInterpretationMode.Specific;
        _patternMatchingMode = PatternMatchingMode.Regex;
        return this;
    }

    /// <summary>
    /// Restricts the query to an explicit allow-list of root-relative file paths.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is intended for incremental scans: pass the files reported by a version-control
    /// diff and the engine skips every other file, pruning directories that cannot contain a
    /// listed path. Paths use forward slashes and are relative to the query root; absolute
    /// paths, parent segments (<c>..</c>), empty entries, and directory entries are rejected
    /// when <see cref="Build"/> runs.
    /// </para>
    /// <para>
    /// An empty sequence matches no files. Calling this method replaces any previously supplied
    /// allow-list.
    /// </para>
    /// </remarks>
    /// <param name="relativePaths">The root-relative file paths to include.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="relativePaths"/> is <see langword="null"/>.</exception>
    public FileQueryBuilder RestrictToPaths(IEnumerable<string> relativePaths) {
        ArgumentNullException.ThrowIfNull(relativePaths);

        _includedPaths = [.. relativePaths];
        return this;
    }

    // =====Traversal configuration =====

    /// <summary>
    /// Controls whether subdirectories are traversed during execution.
    /// </summary>
    /// <param name="recurse">
    /// <see langword="true"/> to recurse into subdirectories (default); <see langword="false"/> to restrict to the root only.
    /// </param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder WithRecursion(bool recurse = true) {
        _recurse = recurse;
        return this;
    }

    /// <summary>
    /// Restricts traversal to the root directory only. Equivalent to <c>WithRecursion(false)</c>.
    /// </summary>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder WithoutRecursion() {
        _recurse = false;
        return this;
    }

    /// <summary>
    /// Limits directory traversal to the specified depth below the root.
    /// </summary>
    /// <param name="maxDepth">
    /// The maximum depth. <c>0</c> visits the root only; <c>-1</c>
    /// (<see cref="FileQueryOptions.UNLIMITED_RECURSION_DEPTH"/>) allows unlimited depth.
    /// </param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="maxDepth"/> is less than <c>-1</c>.
    /// </exception>
    public FileQueryBuilder WithMaxDepth(int maxDepth) {
        ArgumentOutOfRangeException.ThrowIfLessThan(
            maxDepth,
            FileQueryOptions.UNLIMITED_RECURSION_DEPTH);

        _maxRecursionDepth = maxDepth;
        return this;
    }

    /// <summary>
    /// Configures traversal strategy and symbolic-link behavior.
    /// </summary>
    /// <param name="traversal">The traversal options to apply.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="traversal"/> is <see langword="null"/>.
    /// </exception>
    public FileQueryBuilder WithTraversal(TraversalOptions traversal) {
        ArgumentNullException.ThrowIfNull(traversal);

        _traversal = traversal;
        return this;
    }

    /// <summary>
    /// Configures only the symbolic-link policy, preserving the configured traversal strategy.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Unlike <see cref="WithTraversal(TraversalOptions)"/>, which replaces the whole options
    /// object, this setter changes just <see cref="SymlinkPolicy"/>. Assignment is
    /// last-writer-wins per option against <see cref="WithTraversal(TraversalOptions)"/> and
    /// <see cref="WithSafeDefaults"/>.
    /// </para>
    /// </remarks>
    /// <param name="policy">The symbolic-link policy to apply.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="policy"/> is not a defined <see cref="SymlinkPolicy"/> value.</exception>
    public FileQueryBuilder WithSymlinkPolicy(SymlinkPolicy policy) {
        if(!Enum.IsDefined(policy)) {
            throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown symbolic-link policy.");
        }

        var current = _traversal ?? new TraversalOptions();
        _traversal = new TraversalOptions(
            Strategy: current.Strategy,
            SymlinkPolicy: policy,
            UseAsync: current.UseAsync);
        return this;
    }

    /// <summary>
    /// Controls how character casing is handled during pattern matching.
    /// </summary>
    /// <param name="ignoreCase">
    /// <see langword="true"/> to use case-insensitive matching;
    /// <see langword="false"/> for case-sensitive matching.
    /// </param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder IgnoreCase(bool ignoreCase = true) {
        _caseSensitivity = ignoreCase
            ? CaseSensitivity.Insensitive
            : CaseSensitivity.Sensitive;
        return this;
    }

    /// <summary>
    /// Controls whether inaccessible files and directories are skipped during traversal.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Enabled by default. When disabled, recoverable IO failures follow
    /// <see cref="WithErrorRecovery"/> instead of being skipped; the default abort policy then
    /// surfaces the failure to the caller.
    /// </para>
    /// </remarks>
    /// <param name="ignoreInaccessible">
    /// <see langword="true"/> to skip inaccessible entries (default); <see langword="false"/> to
    /// treat them as recoverable errors.
    /// </param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder IgnoreInaccessible(bool ignoreInaccessible = true) {
        _ignoreInaccessible = ignoreInaccessible;
        return this;
    }

    /// <summary>
    /// Enables optional match diagnostics for each evaluated filesystem entry.
    /// </summary>
    /// <param name="diagnostics">The diagnostic sink that receives audit entries.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder WithDiagnostics(IProgress<FileQueryDiagnostic> diagnostics) {
        ArgumentNullException.ThrowIfNull(diagnostics);

        _auditMatches = true;
        _diagnostics = diagnostics;
        return this;
    }

    /// <summary>
    /// Configures how traversal recovers from IO errors.
    /// </summary>
    /// <param name="errorRecovery">The IO error recovery policy.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder WithErrorRecovery(FileQueryErrorRecoveryOptions errorRecovery) {
        ArgumentNullException.ThrowIfNull(errorRecovery);

        _errorRecovery = errorRecovery;
        return this;
    }

    /// <summary>
    /// Configures optional traversal safety budgets (entries scanned, matched bytes, duration).
    /// </summary>
    /// <remarks>
    /// Budgets are opt-in guardrails for untrusted or unexpectedly huge trees. Exceeding a
    /// budget throws <see cref="FileQueryLimitExceededException"/> instead of silently
    /// truncating results; entries yielded before the crossing entry remain valid.
    /// </remarks>
    /// <param name="limits">The safety budgets to apply.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="limits"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown by <see cref="Build"/> when a budget is negative.</exception>
    public FileQueryBuilder WithLimits(FileQueryLimits limits) {
        ArgumentNullException.ThrowIfNull(limits);

        _limits = limits;
        return this;
    }

    /// <summary>
    /// Applies the safe traversal preset: follow symbolic links with cycle detection, skip
    /// inaccessible entries, and skip recoverable IO errors.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is the pit of success for trees that may contain symbolic links. It sets
    /// <see cref="SymlinkPolicy.FollowWithCycleDetection"/> (preserving the configured
    /// traversal strategy), <c>IgnoreInaccessible(true)</c>, and the
    /// <see cref="FileQueryErrorRecoveryOptions.Skip"/> policy.
    /// </para>
    /// <para>
    /// The preset only assigns the three options above; every other configured option is left
    /// untouched. Assignment is per-option last-writer-wins: an explicit setter called after
    /// <see cref="WithSafeDefaults"/> overrides that option, and calling
    /// <see cref="WithSafeDefaults"/> after an explicit setter overrides it back.
    /// </para>
    /// </remarks>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder WithSafeDefaults() {
        WithSymlinkPolicy(SymlinkPolicy.FollowWithCycleDetection);
        _ignoreInaccessible = true;
        _errorRecovery = FileQueryErrorRecoveryOptions.Skip;
        return this;
    }

    // =====Metadata filters =====

    /// <summary>
    /// Restricts files to a minimum size, inclusive.
    /// </summary>
    /// <remarks>
    /// Size filters use the size already reported by the directory enumeration and are applied
    /// before pattern matching. Directories are never rejected by a size filter.
    /// </remarks>
    /// <param name="bytes">The minimum size in bytes. Must be zero or greater.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="bytes"/> is negative.</exception>
    public FileQueryBuilder MinSize(long bytes) {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);

        _minSize = bytes;
        return this;
    }

    /// <summary>
    /// Restricts files to a maximum size, inclusive.
    /// </summary>
    /// <remarks>
    /// Size filters use the size already reported by the directory enumeration and are applied
    /// before pattern matching. Directories are never rejected by a size filter.
    /// </remarks>
    /// <param name="bytes">The maximum size in bytes. Must be zero or greater.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="bytes"/> is negative.</exception>
    public FileQueryBuilder MaxSize(long bytes) {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);

        _maxSize = bytes;
        return this;
    }

    /// <summary>
    /// Restricts files to those last written strictly after a timestamp.
    /// </summary>
    /// <remarks>
    /// The timestamp is compared against the last-write time reported by the enumeration.
    /// Directories are never rejected by a time filter.
    /// </remarks>
    /// <param name="timestamp">The exclusive lower last-write boundary.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder ModifiedAfter(DateTimeOffset timestamp) {
        _modifiedAfter = timestamp;
        return this;
    }

    /// <summary>
    /// Restricts files to those last written strictly before a timestamp.
    /// </summary>
    /// <remarks>
    /// The timestamp is compared against the last-write time reported by the enumeration.
    /// Directories are never rejected by a time filter.
    /// </remarks>
    /// <param name="timestamp">The exclusive upper last-write boundary.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder ModifiedBefore(DateTimeOffset timestamp) {
        _modifiedBefore = timestamp;
        return this;
    }

    /// <summary>
    /// Skips files and directories that carry any of the specified attributes.
    /// </summary>
    /// <remarks>
    /// A matching directory is pruned, so its contents are not traversed. This mirrors the
    /// attribute-skipping behavior of the operating-system enumeration while keeping all
    /// metadata available to the result APIs.
    /// </remarks>
    /// <param name="attributes">The attribute flags that exclude an entry.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder AttributesToSkip(FileAttributes attributes) {
        _attributesToSkip = attributes;
        return this;
    }

    /// <summary>
    /// Loads Git ignore files into the query: the root <c>.gitignore</c>, nested
    /// <c>.gitignore</c> files, <c>.git/info/exclude</c>, and an optional global excludes file.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Loaded rules are appended before the query's own GitIgnore patterns, so explicit patterns
    /// always take precedence. Deeper ignore files are appended after their parents, preserving
    /// Git's last-match-wins behavior.
    /// </para>
    /// <para>
    /// Nested ignore files are scoped to their directory. A query using a forced Glob or Regex
    /// dialect cannot load ignore files; use hybrid interpretation or <see cref="UsingGitIgnore"/>.
    /// </para>
    /// </remarks>
    /// <param name="options">The loading options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder UseGitIgnoreFiles(GitIgnoreOptions? options = null) {
        _gitIgnoreFiles = options ?? new GitIgnoreOptions();
        return this;
    }

    /// <summary>
    /// Excludes the curated set of well-known junk directories (version-control metadata,
    /// restored dependencies, and build/test outputs) with the lowest precedence, so explicit
    /// patterns and ignore files always override it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is shorthand for loading the standard-excludes preset through
    /// <see cref="UseGitIgnoreFiles(GitIgnoreOptions)"/>; it can be combined with explicit
    /// ignore-file settings, which are preserved. See the Git ignore guide for the full
    /// directory list and per-entry rationale.
    /// </para>
    /// </remarks>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder WithStandardExcludes() {
        _standardExcludes = true;
        return this;
    }

    /// <summary>
    /// Includes matching directories in the result stream in addition to files.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Disabled by default. When enabled, the traversal yields a directory after evaluating the
    /// same match outcome used to decide whether to descend. Directory-only rules such as
    /// <c>bin/</c> and negations such as <c>!keep/</c> therefore apply directly to directory
    /// results, and an excluded directory is still pruned unless a negated rule could re-include
    /// content below it.
    /// </para>
    /// <para>
    /// No second traversal is performed; directory results come from the existing walk. Entry
    /// results expose <see cref="FileQueryEntry.IsDirectory"/> for callers that need to separate
    /// directories from files.
    /// </para>
    /// </remarks>
    /// <param name="includeDirectories">
    /// <see langword="true"/> to yield included directories; <see langword="false"/> to return files only.
    /// </param>
    /// <returns>The current <see cref="FileQueryBuilder"/> instance for method chaining.</returns>
    public FileQueryBuilder IncludeDirectories(bool includeDirectories = true) {
        _includeDirectories = includeDirectories;
        return this;
    }

    // =====Terminal operations =====

    /// <summary>
    /// Executes the query synchronously using the configured or default engine.
    /// </summary>
    /// <returns>A lazy enumerable of matching absolute file paths.</returns>
    public IEnumerable<string> Execute() => GetEngine().Execute(Build());

    /// <summary>
    /// Executes the query synchronously and observes cancellation.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the sync enumeration.</param>
    /// <returns>A lazy enumerable of matching absolute file paths.</returns>
    public IEnumerable<string> Execute(CancellationToken cancellationToken) => GetEngine().Execute(Build(), cancellationToken);

    /// <summary>
    /// Executes the query synchronously and reports traversal progress using the same snapshot shape as the async API.
    /// </summary>
    /// <param name="progress">The progress sink that receives traversal snapshots.</param>
    /// <param name="cancellationToken">A token to cancel the sync enumeration.</param>
    /// <returns>A lazy enumerable of matching absolute file paths.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="progress"/> is <see langword="null"/>.</exception>
    public IEnumerable<string> Execute(
        IProgress<FileQueryProgress> progress,
        CancellationToken cancellationToken = default
    ) {
        ArgumentNullException.ThrowIfNull(progress);

        return GetEngine().Execute(Build(), progress, cancellationToken);
    }

    /// <summary>
    /// Executes the query asynchronously using the configured or default engine.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the async enumeration.</param>
    /// <returns>An async enumerable of matching absolute file paths.</returns>
    public IAsyncEnumerable<string> ExecuteAsync(CancellationToken cancellationToken = default) => GetEngine().ExecuteAsync(Build(), cancellationToken);

    /// <summary>
    /// Executes the query asynchronously using the configured or default engine and reports traversal progress.
    /// </summary>
    /// <param name="progress">The progress sink that receives traversal snapshots.</param>
    /// <param name="cancellationToken">A token to cancel the async enumeration.</param>
    /// <returns>An async enumerable of matching absolute file paths.</returns>
    public IAsyncEnumerable<string> ExecuteAsync(
        IProgress<FileQueryProgress> progress,
        CancellationToken cancellationToken = default
    ) {
        ArgumentNullException.ThrowIfNull(progress);

        return GetEngine().ExecuteAsync(Build(), progress, cancellationToken);
    }

    /// <summary>
    /// Executes the query synchronously and returns matching entries with metadata.
    /// </summary>
    /// <returns>A lazy enumerable of matching entries.</returns>
    public IEnumerable<FileQueryEntry> ExecuteEntries() => GetEngine().ExecuteEntries(Build());

    /// <summary>
    /// Executes the query synchronously and returns matching entries while observing cancellation.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the sync enumeration.</param>
    /// <returns>A lazy enumerable of matching entries.</returns>
    public IEnumerable<FileQueryEntry> ExecuteEntries(CancellationToken cancellationToken) =>
        GetEngine().ExecuteEntries(Build(), cancellationToken);

    /// <summary>
    /// Executes the query synchronously and returns matching entries with progress reporting.
    /// </summary>
    /// <param name="progress">The progress sink that receives traversal snapshots.</param>
    /// <param name="cancellationToken">A token to cancel the sync enumeration.</param>
    /// <returns>A lazy enumerable of matching entries.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="progress"/> is <see langword="null"/>.</exception>
    public IEnumerable<FileQueryEntry> ExecuteEntries(
        IProgress<FileQueryProgress> progress,
        CancellationToken cancellationToken = default
    ) {
        ArgumentNullException.ThrowIfNull(progress);

        return GetEngine().ExecuteEntries(Build(), progress, cancellationToken);
    }

    /// <summary>
    /// Executes the query asynchronously and returns matching entries with metadata.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the async enumeration.</param>
    /// <returns>An async enumerable of matching entries.</returns>
    public IAsyncEnumerable<FileQueryEntry> ExecuteEntriesAsync(CancellationToken cancellationToken = default) =>
        GetEngine().ExecuteEntriesAsync(Build(), cancellationToken);

    /// <summary>
    /// Executes the query asynchronously and returns matching entries with metadata,
    /// reporting traversal progress.
    /// </summary>
    /// <param name="progress">The progress sink that receives traversal snapshots.</param>
    /// <param name="cancellationToken">A token to cancel the async enumeration.</param>
    /// <returns>An async enumerable of matching entries.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="progress"/> is <see langword="null"/>.</exception>
    public IAsyncEnumerable<FileQueryEntry> ExecuteEntriesAsync(
        IProgress<FileQueryProgress> progress,
        CancellationToken cancellationToken = default
    ) {
        ArgumentNullException.ThrowIfNull(progress);

        return GetEngine().ExecuteEntriesAsync(Build(), progress, cancellationToken);
    }

    /// <summary>
    /// Builds the immutable <see cref="FileQuery"/> descriptor from the current configuration.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This method validates the configuration and throws if it is inconsistent.
    /// The returned <see cref="FileQuery"/> instance contains no execution logic — it
    /// is a pure data object passed to <see cref="IFileQueryEngine.Execute(FileQuery)"/>.
    /// </para>
    /// </remarks>
    /// <returns>An immutable <see cref="FileQuery"/> ready for execution.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the root path is null or whitespace.
    /// </exception>
    public FileQuery Build() {
        var options = GetOptions();

        // Use centralized validation pipeline
        FileQueryValidator.ValidateExecution(_fileSystem, _rootPath, options);

        if(_includedPaths is not null) {
            // Validate eagerly so malformed allow-lists fail at Build instead of first execution.
            _ = RelativePathFilter.Create(_includedPaths, _caseSensitivity.Resolve());
        }

        return new FileQuery(_rootPath, options);
    }

    private FileQueryOptions GetOptions() {
        var patternInput = new PatternInput(
            Patterns: [],
            TypedPatterns: _patternStorage.ToDictionary(
                static kvp => kvp.Key,
                static kvp => (IEnumerable<string>)kvp.Value),
            InterpretationMode: _interpretationMode
        );

        return new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: patternInput,
                RecurseSubdirectories: _recurse,
                MaxRecursionDepth: _maxRecursionDepth,
                IgnoreInaccessible: _ignoreInaccessible,
                PatternMatchingMode: _patternMatchingMode,
                CaseSensitivity: _caseSensitivity,
                Traversal: _traversal,
                AuditMatches: _auditMatches,
                Diagnostics: _diagnostics,
                ErrorRecovery: _errorRecovery,
                MinSize: _minSize,
                MaxSize: _maxSize,
                ModifiedAfter: _modifiedAfter,
                ModifiedBefore: _modifiedBefore,
                AttributesToSkip: _attributesToSkip,
                GitIgnoreFiles: _standardExcludes
                    ? (_gitIgnoreFiles ?? new GitIgnoreOptions()) with { IncludeStandardExcludes = true }
                    : _gitIgnoreFiles,
                IncludeDirectories: _includeDirectories,
                Limits: _limits
            ) {
                IncludedPaths = _includedPaths
            }
        );
    }

    // ===== Private helpers =====

    private IFileQueryEngine GetEngine() => _engine ??= DefaultEngineBuilder.Create(_fileSystem);

    /// <summary>
    /// Merges <paramref name="patterns"/> into the typed bucket for <paramref name="patternKind"/>,
    /// skipping duplicates that are already present.
    /// </summary>
    /// <param name="patternKind">The semantic type of the pattern.</param>
    /// <param name="patterns">A sequence of patterns to merge.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="patterns"/> contains empty or whitespace-only entries.
    /// </exception>
    private void MergeIntoTypedBucket(PatternKind patternKind, IEnumerable<string> patterns) {
        if(!_patternStorage.TryGetValue(patternKind, out var bucket)) {
            bucket = [];
            _patternStorage[patternKind] = bucket;
            _patternLookup[patternKind] = new HashSet<string>(StringComparer.Ordinal);
        }

        var lookup = _patternLookup[patternKind];

        foreach(var pattern in patterns) {
            if(string.IsNullOrWhiteSpace(pattern)) {
                throw new ArgumentException(
                    "Patterns cannot contain empty or whitespace-only entries.",
                    nameof(patterns));
            }

            if(lookup.Add(pattern)) {
                bucket.Add(pattern);
            }
        }
    }

    /// <summary>
    /// Gets the pattern kind selected by <see cref="PatternMatchingMode"/> for
    /// <see cref="PatternInterpretationMode.Specific"/> interpretation.
    /// </summary>
    private PatternKind GetSpecificPatternKind() => _patternMatchingMode switch {
        PatternMatchingMode.Glob => PatternKind.Glob,
        PatternMatchingMode.Regex => PatternKind.Regex,
        _ => PatternKind.GitIgnore
    };

    /// <summary>
    /// Validates that <paramref name="patternKind"/> is compatible with the current
    /// <see cref="PatternMatchingMode"/> when <see cref="PatternInterpretationMode.Specific"/> is active.
    /// </summary>
    /// <param name="patternKind">The pattern type to validate.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the combination of <paramref name="patternKind"/> and
    /// <see cref="_patternMatchingMode"/> is invalid.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="patternKind"/> is not a defined value of <see cref="PatternKind"/>.
    /// </exception>
    private void ValidatePatternType(PatternKind patternKind) {
        if(!Enum.IsDefined(patternKind)) {
            throw new ArgumentOutOfRangeException(
                nameof(patternKind),
                patternKind,
                "Unknown pattern kind.");
        }

        if(_interpretationMode != PatternInterpretationMode.Specific) {
            return;
        }

        var conflict = (_patternMatchingMode, patternKind) switch {
            (PatternMatchingMode.Glob, PatternKind.GitIgnore) => true,
            (PatternMatchingMode.Glob, PatternKind.Regex) => true,
            (PatternMatchingMode.GitIgnore, PatternKind.Glob) => true,
            (PatternMatchingMode.GitIgnore, PatternKind.Regex) => true,
            (PatternMatchingMode.Regex, PatternKind.GitIgnore) => true,
            (PatternMatchingMode.Regex, PatternKind.Glob) => true,
            _ => false
        };

        if(conflict) {
            throw new InvalidOperationException(
                $"Cannot add '{patternKind}' patterns when 'PatternMatchingMode' is set to '{_patternMatchingMode}'.");
        }
    }
}
