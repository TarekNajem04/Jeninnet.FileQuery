//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.CommandLine;
using System.Globalization;
using Jeninnet.FileQuery.CommandLine;
using Jeninnet.FileQuery.Enums;
using Jeninnet.FileQuery.Export;

namespace Jeninnet.FileQuery.Tool;

/// <summary>
/// Immutable description of a single command-line query, validated and ready to execute.
/// </summary>
/// <param name="Root">The absolute root directory.</param>
/// <param name="TypedPatterns">The patterns grouped by dialect.</param>
/// <param name="InterpretationMode">Whether patterns are classified automatically or forced to one dialect.</param>
/// <param name="MatchingMode">The dialect used when <paramref name="InterpretationMode"/> is <see cref="PatternInterpretationMode.Specific"/>.</param>
/// <param name="RecurseSubdirectories">Whether traversal descends into subdirectories.</param>
/// <param name="MaxRecursionDepth">The maximum recursion depth, or -1 for unlimited.</param>
/// <param name="CaseSensitivity">The case-sensitivity behaviour used for matching.</param>
/// <param name="SymlinkPolicy">The symbolic link policy used during traversal.</param>
/// <param name="RelativePaths">Whether output paths are relative to <paramref name="Root"/>.</param>
/// <param name="NullSeparated">Whether output paths are separated by a NUL character.</param>
/// <param name="CountOnly">Whether only the match count is written.</param>
/// <param name="ChangedSince">The Git revision baseline, or <see langword="null"/> when the query is not diff-aware.</param>
/// <param name="ChangedSinceDate">The timestamp baseline, or <see langword="null"/> when not used.</param>
/// <param name="IncludeUntracked">Whether untracked files are included in a change-set query.</param>
/// <param name="Explain">Whether per-file include/exclude explanations replace the normal output.</param>
/// <param name="GitIgnoreFiles">The optional Git ignore-file loading settings.</param>
/// <param name="JsonOutput">Whether results are written as one JSON object per line.</param>
/// <param name="Watch">Whether the query watches the root and reports changes until cancelled.</param>
/// <param name="WatchDebounce">The watch debounce interval.</param>
/// <param name="CopyTo">The absolute export destination, or <see langword="null"/> when not exporting.</param>
/// <param name="CopyPolicy">The export overwrite policy.</param>
/// <param name="PreserveTimestamps">Whether exported files keep source timestamps.</param>
/// <param name="Limits">The optional traversal safety budgets, or <see langword="null"/> when unbounded.</param>
internal sealed record QueryRequest(
    string Root,
    IReadOnlyDictionary<PatternKind, IEnumerable<string>> TypedPatterns,
    PatternInterpretationMode InterpretationMode,
    PatternMatchingMode MatchingMode,
    bool RecurseSubdirectories,
    int MaxRecursionDepth,
    CaseSensitivity CaseSensitivity,
    SymlinkPolicy SymlinkPolicy,
    bool RelativePaths,
    bool NullSeparated,
    bool CountOnly,
    string? ChangedSince,
    DateTimeOffset? ChangedSinceDate,
    bool IncludeUntracked,
    bool Explain,
    GitIgnoreOptions? GitIgnoreFiles,
    bool JsonOutput,
    bool Watch,
    TimeSpan WatchDebounce,
    string? CopyTo,
    FileQueryCopyPolicy CopyPolicy,
    bool PreserveTimestamps,
    FileQueryLimits? Limits
) {
    private const string DIALECT_HYBRID = "hybrid";
    private const string DIALECT_GITIGNORE = "gitignore";
    private const string DIALECT_GLOB = "glob";
    private const string DIALECT_REGEX = "regex";
    private const string SYMLINKS_IGNORE = "ignore";
    private const string SYMLINKS_FOLLOW = "follow";
    private const string SYMLINKS_FOLLOW_WITH_CYCLE_DETECTION = "follow-with-cycle-detection";
    private const string COPY_POLICY_FAIL_IF_EXISTS = "fail-if-exists";
    private const string COPY_POLICY_SKIP = "skip";
    private const string COPY_POLICY_OVERWRITE = "overwrite";
    private const int DEFAULT_WATCH_DEBOUNCE_MS = 250;
    private const string INCLUDE_ALL_GITIGNORE = "!**";
    private const string INCLUDE_ALL_GLOB = "**";
    private const string INCLUDE_ALL_REGEX = ".*";

    /// <summary>
    /// Validates the parsed command line and creates the corresponding query request.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="request">The created request when validation succeeds; otherwise <see langword="null"/>.</param>
    /// <param name="error">The validation message when it fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the request is valid; otherwise <see langword="false"/>.</returns>
    public static bool TryCreate(
        ParseResult parseResult,
        ToolOptions options,
        out QueryRequest? request,
        out string? error
    ) {
        ArgumentNullException.ThrowIfNull(parseResult);
        ArgumentNullException.ThrowIfNull(options);

        request = null;
        error = null;

        if(!TryReadCoreOptions(parseResult, options, out var core, out error)) {
            return false;
        }

        var coreOptions = core!;
        var profile = coreOptions.Profile;
        var dialect = coreOptions.Dialect;
        var symlinkPolicy = coreOptions.SymlinkPolicy;
        var noRecursive = coreOptions.NoRecursive;
        var depth = coreOptions.Depth;
        var changedSince = coreOptions.ChangedSince;
        var changedSinceDate = coreOptions.ChangedSinceDate;
        var explain = coreOptions.Explain;
        var jsonOutput = coreOptions.JsonOutput;

        if(!TryReadIgnoreOptions(
            parseResult,
            options,
            profile,
            dialect,
            out var ignoreFiles,
            out var gitIgnoreOptions,
            out error)) {
            return false;
        }

        if(!TryResolveRoot(parseResult, options, profile, out var root, out error)) {
            return false;
        }

        var repoMode = EffectiveFlag(parseResult, options.Repo, profile?.Repo);

        if(repoMode && !TryResolveRepositoryRoot(root, out root, out error)) {
            return false;
        }

        if(!TryReadWatchAndCopy(
            parseResult,
            options,
            coreOptions,
            out var watchCopy,
            out error)) {
            return false;
        }

        var watch = watchCopy!.Watch;
        var watchDebounce = watchCopy.WatchDebounce;
        var copyDestination = watchCopy.CopyDestination;
        var copyPolicy = watchCopy.CopyPolicy;
        var preserveTimestamps = watchCopy.PreserveTimestamps;

        if(!TryReadLimits(parseResult, options, profile, out var limits, out error)) {
            return false;
        }

        var typedPatterns = dialect is null
            ? BuildHybridPatterns(parseResult, options, profile)
            : BuildSpecificPatterns(parseResult, options, dialect, profile);

        if(ignoreFiles && !HasExplicitPatterns(parseResult, options)) {
            RemoveFallbackIncludeAll(typedPatterns);
        }

        var ignoreCase = EffectiveFlag(parseResult, options.IgnoreCase, profile?.IgnoreCase);
        var relative = EffectiveFlag(parseResult, options.Relative, profile?.Relative);
        var nullSeparated = EffectiveFlag(parseResult, options.NullSeparated, profile?.NullSeparated);
        var countOnly = EffectiveFlag(parseResult, options.Count, profile?.Count);
        var includeUntracked = !EffectiveFlag(parseResult, options.NoUntracked, profile?.NoUntracked);

        request = new QueryRequest(
            Root: root,
            TypedPatterns: typedPatterns,
            InterpretationMode: dialect is null ? PatternInterpretationMode.Hybrid : PatternInterpretationMode.Specific,
            MatchingMode: dialect?.MatchingMode ?? PatternMatchingMode.GitIgnore,
            RecurseSubdirectories: !noRecursive,
            MaxRecursionDepth: depth ?? FileQueryOptions.UNLIMITED_RECURSION_DEPTH,
            CaseSensitivity: ignoreCase ? CaseSensitivity.Insensitive : CaseSensitivity.PlatformDefault,
            SymlinkPolicy: symlinkPolicy,
            RelativePaths: relative,
            NullSeparated: nullSeparated,
            CountOnly: countOnly,
            ChangedSince: string.IsNullOrWhiteSpace(changedSince) ? null : changedSince.Trim(),
            ChangedSinceDate: changedSinceDate,
            IncludeUntracked: includeUntracked,
            Explain: explain,
            GitIgnoreFiles: gitIgnoreOptions,
            JsonOutput: jsonOutput,
            Watch: watch,
            WatchDebounce: watchDebounce,
            CopyTo: copyDestination,
            CopyPolicy: copyPolicy,
            PreserveTimestamps: preserveTimestamps,
            Limits: limits
        );

        return true;
    }

    /// <summary>
    /// The core option group read first by <see cref="TryCreate"/>: profile, dialect,
    /// symlink policy, traversal bounds, change baseline, and output modes.
    /// </summary>
    /// <param name="Profile">The loaded profile, when any.</param>
    /// <param name="Dialect">The forced dialect, when any.</param>
    /// <param name="SymlinkPolicy">The resolved symlink policy.</param>
    /// <param name="NoRecursive">Whether recursion is disabled.</param>
    /// <param name="Depth">The maximum depth, when supplied.</param>
    /// <param name="ChangedSince">The change-baseline revision, when any.</param>
    /// <param name="ChangedSinceDate">The change-baseline timestamp, when any.</param>
    /// <param name="Explain">Whether explain output is enabled.</param>
    /// <param name="JsonOutput">Whether JSON output is enabled.</param>
    private sealed record CoreOptions(
        QueryProfile? Profile,
        Dialect? Dialect,
        SymlinkPolicy SymlinkPolicy,
        bool NoRecursive,
        int? Depth,
        string? ChangedSince,
        DateTimeOffset? ChangedSinceDate,
        bool Explain,
        bool JsonOutput
    );

    /// <summary>
    /// Reads the core option group in validation order.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="core">The composed core options when validation succeeds.</param>
    /// <param name="error">The validation message when it fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when every core option is valid; otherwise <see langword="false"/>.</returns>
    private static bool TryReadCoreOptions(
        ParseResult parseResult,
        ToolOptions options,
        out CoreOptions? core,
        out string? error
    ) {
        core = null;

        if(!TryReadProfile(parseResult, options, out var profile, out error)) {
            return false;
        }

        if(!TryReadDialect(parseResult, options, profile, out var dialect, out error)) {
            return false;
        }

        if(!TryReadSymlinkPolicy(parseResult, options, profile, out var symlinkPolicy, out error)) {
            return false;
        }

        if(!TryReadTraversal(parseResult, options, profile, out var noRecursive, out var depth, out error)) {
            return false;
        }

        if(!TryReadChangeBaseline(parseResult, options, profile, out var changedSince, out var changedSinceDate, out error)) {
            return false;
        }

        if(!TryReadOutputModes(parseResult, options, profile, out var explain, out var jsonOutput, out error)) {
            return false;
        }

        core = new CoreOptions(profile, dialect, symlinkPolicy, noRecursive, depth, changedSince, changedSinceDate, explain, jsonOutput);
        return true;
    }

    /// <summary>
    /// Resolves an effective flag: an explicitly supplied command-line switch wins, then the
    /// profile value, otherwise <see langword="false"/>.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="option">The option definition.</param>
    /// <param name="profileValue">The profile value, when any.</param>
    /// <returns>The effective value.</returns>
    private static bool EffectiveFlag(ParseResult parseResult, Option<bool> option, bool? profileValue) =>
        parseResult.GetResult(option) is { Implicit: false } ? parseResult.GetValue(option) : profileValue ?? false;

    /// <summary>
    /// Resolves an effective text value: an explicitly supplied command-line option wins, then
    /// the profile value, otherwise <see langword="null"/>.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="option">The option definition.</param>
    /// <param name="profileValue">The profile value, when any.</param>
    /// <returns>The effective value, or <see langword="null"/>.</returns>
    private static string? EffectiveText(ParseResult parseResult, Option<string?> option, string? profileValue) =>
        parseResult.GetResult(option) is { Implicit: false } ? parseResult.GetValue(option) : profileValue;

    /// <summary>
    /// Resolves an effective integer value: an explicitly supplied command-line option wins,
    /// then the profile value, otherwise <see langword="null"/>.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="option">The option definition.</param>
    /// <param name="profileValue">The profile value, when any.</param>
    /// <returns>The effective value, or <see langword="null"/>.</returns>
    private static int? EffectiveInt(ParseResult parseResult, Option<int?> option, int? profileValue) =>
        parseResult.GetResult(option) is { Implicit: false } ? parseResult.GetValue(option) : profileValue;

    /// <summary>
    /// Resolves an effective long value: an explicitly supplied command-line option wins,
    /// then the profile value, otherwise <see langword="null"/>.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="option">The option definition.</param>
    /// <param name="profileValue">The profile value, when any.</param>
    /// <returns>The effective value, or <see langword="null"/>.</returns>
    private static long? EffectiveLong(ParseResult parseResult, Option<long?> option, long? profileValue) =>
        parseResult.GetResult(option) is { Implicit: false } ? parseResult.GetValue(option) : profileValue;

    /// <summary>
    /// Reads and validates the optional safety budgets.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <param name="limits">The composed budgets, or <see langword="null"/> when none were supplied.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the values are valid.</returns>
    private static bool TryReadLimits(
        ParseResult parseResult,
        ToolOptions options,
        QueryProfile? profile,
        out FileQueryLimits? limits,
        out string? error
    ) {
        limits = null;
        var maxEntries = EffectiveLong(parseResult, options.MaxEntries, profile?.MaxEntries);
        var maxBytes = EffectiveLong(parseResult, options.MaxBytes, profile?.MaxBytes);
        var maxDurationSeconds = EffectiveInt(parseResult, options.MaxDurationSeconds, profile?.MaxDurationSeconds);

        if(maxEntries is < 0) {
            error = "--max-entries must be zero or greater.";
            return false;
        }

        if(maxBytes is < 0) {
            error = "--max-bytes must be zero or greater.";
            return false;
        }

        if(maxDurationSeconds is < 0) {
            error = "--max-duration-seconds must be zero or greater.";
            return false;
        }

        if(maxEntries is not null || maxBytes is not null || maxDurationSeconds is not null) {
            limits = new FileQueryLimits(
                MaxEntries: maxEntries,
                MaxTotalBytes: maxBytes,
                MaxDuration: maxDurationSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null);
        }

        error = null;
        return true;
    }

    /// <summary>
    /// Reads and validates the <c>--config</c> query profile.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/> when no profile was supplied.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the profile is valid or absent.</returns>
    private static bool TryReadProfile(
        ParseResult parseResult,
        ToolOptions options,
        out QueryProfile? profile,
        out string? error
    ) {
        profile = null;
        var path = parseResult.GetValue(options.Config);

        if(string.IsNullOrWhiteSpace(path)) {
            error = null;
            return true;
        }

        return QueryProfile.TryLoad(path.Trim(), out profile, out error);
    }

    /// <summary>
    /// Reads and validates the forced dialect option.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <param name="dialect">The parsed dialect, or <see langword="null"/> for Hybrid mode.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the value is valid.</returns>
    private static bool TryReadDialect(
        ParseResult parseResult,
        ToolOptions options,
        QueryProfile? profile,
        out Dialect? dialect,
        out string? error
    ) {
        var value = EffectiveText(parseResult, options.Dialect, profile?.Dialect) ?? DIALECT_HYBRID;

        if(TryParseDialect(value, out dialect)) {
            error = null;
            return true;
        }

        error = $"Invalid --dialect value '{value}'. Use hybrid, gitignore, glob, or regex.";
        return false;
    }

    /// <summary>
    /// Reads and validates the symlink policy option. The <c>--safe</c> preset applies
    /// cycle detection unless <c>--symlinks</c> was supplied explicitly.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <param name="policy">The parsed policy.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the value is valid.</returns>
    private static bool TryReadSymlinkPolicy(
        ParseResult parseResult,
        ToolOptions options,
        QueryProfile? profile,
        out SymlinkPolicy policy,
        out string? error
    ) {
        var value = EffectiveText(parseResult, options.Symlinks, profile?.Symlinks) ?? SYMLINKS_IGNORE;

        if(!TryParseSymlinkPolicy(value, out policy)) {
            error = $"Invalid --symlinks value '{value}'. Use ignore, follow, or follow-with-cycle-detection.";
            return false;
        }

        var safe = EffectiveFlag(parseResult, options.Safe, profile?.Safe);

        // An explicit symlinks value wins over --safe whether it came from the CLI
        // or from the profile; only the default falls through to the safe preset.
        var symlinksExplicit = parseResult.GetResult(options.Symlinks) is { Tokens.Count: > 0 }
            || !string.IsNullOrWhiteSpace(profile?.Symlinks);

        if(safe && !symlinksExplicit) {
            policy = SymlinkPolicy.FollowWithCycleDetection;
        }

        error = null;
        return true;
    }

    /// <summary>
    /// Reads and validates the recursion options.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <param name="noRecursive">Whether recursion is disabled.</param>
    /// <param name="depth">The maximum depth, when supplied.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the values are valid.</returns>
    private static bool TryReadTraversal(
        ParseResult parseResult,
        ToolOptions options,
        QueryProfile? profile,
        out bool noRecursive,
        out int? depth,
        out string? error
    ) {
        noRecursive = EffectiveFlag(parseResult, options.NoRecursive, profile?.NoRecursive);
        depth = parseResult.GetResult(options.Depth) is { Implicit: false } ? parseResult.GetValue(options.Depth) : profile?.Depth;

        if(noRecursive && depth.HasValue) {
            error = "Use either --no-recursive or --depth, not both.";
            return false;
        }

        if(depth is < 0) {
            error = "--depth must be zero or greater.";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>
    /// Reads and validates the Git change baseline options.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <param name="changedSince">The commit baseline, when supplied.</param>
    /// <param name="changedSinceDate">The timestamp baseline, when supplied.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the values are valid.</returns>
    private static bool TryReadChangeBaseline(
        ParseResult parseResult,
        ToolOptions options,
        QueryProfile? profile,
        out string? changedSince,
        out DateTimeOffset? changedSinceDate,
        out string? error
    ) {
        changedSince = EffectiveText(parseResult, options.ChangedSince, profile?.ChangedSince);
        var changedSinceDateValue = EffectiveText(parseResult, options.ChangedSinceDate, profile?.ChangedSinceDate);
        changedSinceDate = null;

        if(!string.IsNullOrWhiteSpace(changedSince) && !string.IsNullOrWhiteSpace(changedSinceDateValue)) {
            error = "Use either --changed-since or --changed-since-date, not both.";
            return false;
        }

        if(!string.IsNullOrWhiteSpace(changedSinceDateValue)) {
            if(!DateTimeOffset.TryParse(
                changedSinceDateValue,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out var parsedTimestamp)) {
                error = $"Invalid --changed-since-date value '{changedSinceDateValue}'. Use an ISO 8601 timestamp.";
                return false;
            }

            changedSinceDate = parsedTimestamp;
        }

        error = null;
        return true;
    }

    /// <summary>
    /// Reads and validates the output mode options.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <param name="explain">Whether explain output is enabled.</param>
    /// <param name="jsonOutput">Whether JSON output is enabled.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the values are valid.</returns>
    private static bool TryReadOutputModes(
        ParseResult parseResult,
        ToolOptions options,
        QueryProfile? profile,
        out bool explain,
        out bool jsonOutput,
        out string? error
    ) {
        explain = EffectiveFlag(parseResult, options.Explain, profile?.Explain);
        jsonOutput = EffectiveFlag(parseResult, options.JsonOutput, profile?.JsonOutput);
        // The conflict check must see the same effective values the request resolves
        // below, so profile-supplied modes conflict exactly like CLI-supplied ones.
        error = GetOutputConflict(
            explain,
            jsonOutput,
            EffectiveFlag(parseResult, options.Count, profile?.Count),
            EffectiveFlag(parseResult, options.NullSeparated, profile?.NullSeparated));

        return error is null;
    }

    /// <summary>
    /// Returns the validation error for incompatible output modes.
    /// </summary>
    /// <param name="explain">Whether explain output is enabled.</param>
    /// <param name="jsonOutput">Whether JSON output is enabled.</param>
    /// <param name="countOnly">Whether count-only output is enabled.</param>
    /// <param name="nullSeparated">Whether NUL-separated output is enabled.</param>
    /// <returns>The conflict message, or <see langword="null"/> when the modes are compatible.</returns>
    private static string? GetOutputConflict(bool explain, bool jsonOutput, bool countOnly, bool nullSeparated) {
        if(explain && countOnly) {
            return "--explain cannot be combined with --count.";
        }

        if(explain && nullSeparated) {
            return "--explain cannot be combined with --null.";
        }

        if(jsonOutput && countOnly) {
            return "--json cannot be combined with --count.";
        }

        if(jsonOutput && nullSeparated) {
            return "--json cannot be combined with --null.";
        }

        return null;
    }

    /// <summary>
    /// Reads and validates the Git ignore-file options. Repository mode implies ignore-file
    /// loading with global-excludes auto-detection.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <param name="dialect">The forced dialect, or <see langword="null"/> for Hybrid mode.</param>
    /// <param name="ignoreFiles">Whether ignore-file loading is enabled.</param>
    /// <param name="gitIgnoreOptions">The ignore-file options, when enabled.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the values are valid.</returns>
    private static bool TryReadIgnoreOptions(
        ParseResult parseResult,
        ToolOptions options,
        QueryProfile? profile,
        Dialect? dialect,
        out bool ignoreFiles,
        out GitIgnoreOptions? gitIgnoreOptions,
        out string? error
    ) {
        var repoMode = EffectiveFlag(parseResult, options.Repo, profile?.Repo);
        var standardExcludes = EffectiveFlag(parseResult, options.StandardExcludes, profile?.StandardExcludes);
        ignoreFiles = EffectiveFlag(parseResult, options.IgnoreFiles, profile?.IgnoreFiles) || repoMode || standardExcludes;
        var globalIgnore = EffectiveText(parseResult, options.GlobalIgnore, profile?.GlobalIgnore);
        gitIgnoreOptions = null;

        if(!ignoreFiles && !string.IsNullOrWhiteSpace(globalIgnore)) {
            error = "--global-ignore requires --ignore-files or --repo.";
            return false;
        }

        if(ignoreFiles && dialect is not null && dialect.MatchingMode is not PatternMatchingMode.GitIgnore) {
            error = "--ignore-files requires GitIgnore semantics (--repo implies ignore-file loading). Remove the forced --dialect or use --dialect gitignore.";
            return false;
        }

        if(dialect is not null && HasTypedPatternOption(
            EffectiveText(parseResult, options.Gitignore, profile?.Gitignore),
            EffectiveText(parseResult, options.Glob, profile?.Glob),
            EffectiveText(parseResult, options.RegularExpression, profile?.Regex))) {
            error = "The --gitignore, --glob, and --regex options cannot be combined with a forced --dialect.";
            return false;
        }

        if(ignoreFiles) {
            gitIgnoreOptions = new GitIgnoreOptions {
                GlobalExcludesFile = string.IsNullOrWhiteSpace(globalIgnore) ? null : globalIgnore.Trim(),
                AutoDetectGlobalExcludes = repoMode && string.IsNullOrWhiteSpace(globalIgnore),
                IncludeStandardExcludes = standardExcludes
            };
        }

        error = null;
        return true;
    }

    /// <summary>
    /// Resolves and validates the query root.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <param name="root">The absolute query root.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the root is valid.</returns>
    private static bool TryResolveRoot(
        ParseResult parseResult,
        ToolOptions options,
        QueryProfile? profile,
        out string root,
        out string? error
    ) {
        var rootValue = EffectiveText(parseResult, options.Root, profile?.Root) ?? ".";
        root = string.Empty;

        try {
            root = Path.GetFullPath(rootValue);
        }
        catch(Exception exception) when(exception is ArgumentException or NotSupportedException or PathTooLongException) {
            error = $"Invalid --root value '{rootValue}': {exception.Message}";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>
    /// Resolves the enclosing Git repository root for repository mode.
    /// </summary>
    /// <param name="root">The absolute start directory; replaced by the repository root.</param>
    /// <param name="repositoryRoot">The absolute repository root.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the directory is inside a Git working tree.</returns>
    private static bool TryResolveRepositoryRoot(string root, out string repositoryRoot, out string? error) {
        repositoryRoot = GitRepository.TryFindRoot(root) ?? string.Empty;

        if(repositoryRoot.Length == 0) {
            error = $"--repo requires a Git working tree: '{root}' is not inside one.";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>
    /// Reads and validates the watch and export options, including their conflicts with the
    /// one-shot output modes.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="core">The core options (profile and one-shot output modes).</param>
    /// <param name="watchCopy">The composed watch/export options when validation succeeds.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the values are valid.</returns>
    private static bool TryReadWatchAndCopy(
        ParseResult parseResult,
        ToolOptions options,
        CoreOptions core,
        out WatchCopyOptions? watchCopy,
        out string? error
    ) {
        watchCopy = null;
        var profile = core.Profile;

        var watch = EffectiveFlag(parseResult, options.Watch, profile?.Watch);
        TimeSpan watchDebounce;
        string? copyDestination = null;
        var copyPolicy = FileQueryCopyPolicy.FailIfExists;
        var preserveTimestamps = EffectiveFlag(parseResult, options.PreserveTimestamps, profile?.PreserveTimestamps);

        var debounceMs = EffectiveInt(parseResult, options.WatchDebounceMs, profile?.WatchDebounceMs)
            ?? DEFAULT_WATCH_DEBOUNCE_MS;
        var debounceExplicit = parseResult.GetResult(options.WatchDebounceMs) is { Implicit: false } ||
            profile?.WatchDebounceMs is not null;
        var copyToValue = EffectiveText(parseResult, options.CopyTo, profile?.CopyTo);
        var policyExplicit = parseResult.GetResult(options.CopyPolicy) is { Implicit: false } ||
            profile?.CopyPolicy is not null;
        var policyValue = EffectiveText(parseResult, options.CopyPolicy, profile?.CopyPolicy);

        var countOnly = EffectiveFlag(parseResult, options.Count, profile?.Count);
        var nullSeparated = EffectiveFlag(parseResult, options.NullSeparated, profile?.NullSeparated);
        var oneShotOutput = countOnly || nullSeparated || core.Explain || core.JsonOutput;

        error = GetWatchCopyConflict(watch, debounceMs, debounceExplicit, policyExplicit, preserveTimestamps, copyToValue, oneShotOutput);

        if(error is not null) {
            return false;
        }

        watchDebounce = TimeSpan.FromMilliseconds(debounceMs);

        if(copyToValue is not null) {
            if(!TryResolveCopyDestination(copyToValue, out copyDestination, out error)) {
                return false;
            }

            if(!TryParseCopyPolicy(policyValue ?? COPY_POLICY_FAIL_IF_EXISTS, out copyPolicy)) {
                error = $"Invalid --copy-policy value '{policyValue}'. Use fail-if-exists, skip, or overwrite.";
                return false;
            }
        }

        watchCopy = new WatchCopyOptions(watch, watchDebounce, copyDestination, copyPolicy, preserveTimestamps);
        error = null;
        return true;
    }

    /// <summary>
    /// The composed watch/export options read by <see cref="TryReadWatchAndCopy"/>.
    /// </summary>
    /// <param name="Watch">Whether watch mode is enabled.</param>
    /// <param name="WatchDebounce">The watch debounce interval.</param>
    /// <param name="CopyDestination">The absolute export destination, when exporting.</param>
    /// <param name="CopyPolicy">The export overwrite policy.</param>
    /// <param name="PreserveTimestamps">Whether exported files keep source timestamps.</param>
    private sealed record WatchCopyOptions(
        bool Watch,
        TimeSpan WatchDebounce,
        string? CopyDestination,
        FileQueryCopyPolicy CopyPolicy,
        bool PreserveTimestamps
    );

    /// <summary>
    /// Validates watch/copy option combinations and their conflicts with one-shot output modes.
    /// </summary>
    /// <param name="watch">Whether watch mode is enabled.</param>
    /// <param name="debounceMs">The resolved debounce interval in milliseconds.</param>
    /// <param name="debounceExplicit">Whether a debounce value was supplied explicitly.</param>
    /// <param name="policyExplicit">Whether a copy policy was supplied explicitly.</param>
    /// <param name="preserveTimestamps">Whether timestamp preservation is enabled.</param>
    /// <param name="copyToValue">The raw export destination, when any.</param>
    /// <param name="oneShotOutput">Whether any one-shot output mode is enabled.</param>
    /// <returns>The validation error, or <see langword="null"/> when the combination is valid.</returns>
    private static string? GetWatchCopyConflict(
        bool watch,
        int debounceMs,
        bool debounceExplicit,
        bool policyExplicit,
        bool preserveTimestamps,
        string? copyToValue,
        bool oneShotOutput
    ) {
        if(debounceMs <= 0) {
            return "--watch-debounce-ms must be greater than zero.";
        }

        if(debounceExplicit && !watch) {
            return "--watch-debounce-ms requires --watch.";
        }

        if(policyExplicit && string.IsNullOrWhiteSpace(copyToValue)) {
            return "--copy-policy requires --copy-to.";
        }

        if(preserveTimestamps && string.IsNullOrWhiteSpace(copyToValue)) {
            return "--preserve-timestamps requires --copy-to.";
        }

        if(watch && copyToValue is not null) {
            return "--watch cannot be combined with --copy-to.";
        }

        if(watch && oneShotOutput) {
            return "--watch cannot be combined with --count, --null, --json, or --explain.";
        }

        return copyToValue is not null && oneShotOutput
            ? "--copy-to cannot be combined with --count, --null, --json, or --explain."
            : null;
    }

    /// <summary>
    /// Resolves and validates the export destination directory.
    /// </summary>
    /// <param name="value">The raw destination value.</param>
    /// <param name="destination">The absolute destination directory.</param>
    /// <param name="error">The validation error, when any.</param>
    /// <returns><see langword="true"/> when the destination is valid.</returns>
    private static bool TryResolveCopyDestination(string value, out string destination, out string? error) {
        destination = string.Empty;

        try {
            destination = Path.GetFullPath(value);
        }
        catch(Exception exception) when(exception is ArgumentException or NotSupportedException or PathTooLongException) {
            error = $"Invalid --copy-to value '{value}': {exception.Message}";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>
    /// Parses the export overwrite policy name.
    /// </summary>
    /// <param name="value">The raw option value.</param>
    /// <param name="policy">The parsed policy.</param>
    /// <returns><see langword="true"/> when the value is a known policy.</returns>
    private static bool TryParseCopyPolicy(string value, out FileQueryCopyPolicy policy) {
        if(Matches(value, COPY_POLICY_FAIL_IF_EXISTS)) {
            policy = FileQueryCopyPolicy.FailIfExists;
            return true;
        }

        if(Matches(value, COPY_POLICY_SKIP)) {
            policy = FileQueryCopyPolicy.Skip;
            return true;
        }

        if(Matches(value, COPY_POLICY_OVERWRITE)) {
            policy = FileQueryCopyPolicy.Overwrite;
            return true;
        }

        policy = FileQueryCopyPolicy.FailIfExists;
        return false;
    }

    /// <summary>
    /// Determines whether the caller supplied any pattern explicitly.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <returns><see langword="true"/> when at least one pattern source is present.</returns>
    private static bool HasExplicitPatterns(ParseResult parseResult, ToolOptions options) =>
        (parseResult.GetValue(options.PositionalPatterns)?.Length ?? 0) > 0 ||
        !string.IsNullOrWhiteSpace(parseResult.GetValue(options.Patterns)) ||
        HasTypedPatternOption(
            parseResult.GetValue(options.Gitignore),
            parseResult.GetValue(options.Glob),
            parseResult.GetValue(options.RegularExpression));

    /// <summary>
    /// Removes the CLI's implicit include-all fallback so that loaded ignore rules can exclude files.
    /// </summary>
    /// <param name="typedPatterns">The pattern buckets built from the command line.</param>
    /// <remarks>
    /// <c>PatternBuilder</c> supplies <c>!**</c> when no pattern is given, which would otherwise
    /// be the last rule and re-include every file ignored by a <c>.gitignore</c> file.
    /// </remarks>
    private static void RemoveFallbackIncludeAll(Dictionary<PatternKind, IEnumerable<string>> typedPatterns) {
        if(typedPatterns.Count != 1 ||
            !typedPatterns.TryGetValue(PatternKind.GitIgnore, out var patterns)) {
            return;
        }

        var values = patterns as IReadOnlyCollection<string> ?? [.. patterns];

        if(values.Count == 1 && string.Equals(values.First(), "!**", StringComparison.Ordinal)) {
            typedPatterns.Clear();
        }
    }

    /// <summary>
    /// Builds the typed pattern dictionary for Hybrid mode, where each pattern is classified automatically.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <returns>The typed patterns.</returns>
    private static Dictionary<PatternKind, IEnumerable<string>> BuildHybridPatterns(
        ParseResult parseResult,
        ToolOptions options,
        QueryProfile? profile
    ) {
        var untyped = string.Join(
            PatternSplitter.DEFAULT_PATTERN_SEPARATOR,
            CollectUntypedPatterns(parseResult, options, profile));

        var patterns = PatternBuilder.Build(
            patterns: untyped,
            gitignore: EffectiveText(parseResult, options.Gitignore, profile?.Gitignore),
            glob: EffectiveText(parseResult, options.Glob, profile?.Glob),
            regex: EffectiveText(parseResult, options.RegularExpression, profile?.Regex));

        return patterns.ToDictionary(
            static pair => pair.Key,
            static pair => (IEnumerable<string>)pair.Value);
    }

    /// <summary>
    /// Builds the typed pattern dictionary for a forced dialect.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="dialect">The forced dialect.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <returns>The typed patterns.</returns>
    private static Dictionary<PatternKind, IEnumerable<string>> BuildSpecificPatterns(
        ParseResult parseResult,
        ToolOptions options,
        Dialect dialect,
        QueryProfile? profile
    ) {
        var patterns = CollectUntypedPatterns(parseResult, options, profile);

        if(patterns.Count == 0) {
            patterns = [dialect.IncludeAllPattern];
        }

        if(dialect.PatternKind is PatternKind.Regex) {
            // Reuse the shared builder so patterns receive the required 'r:' dialect prefix.
            patterns = PatternBuilder.Build(regex: string.Join(PatternSplitter.DEFAULT_PATTERN_SEPARATOR, patterns))[PatternKind.Regex];
        }

        return new Dictionary<PatternKind, IEnumerable<string>> {
            [dialect.PatternKind] = patterns
        };
    }

    /// <summary>
    /// Collects positional and <c>--patterns</c> values as individual patterns.
    /// Command-line sources win as a group; otherwise the profile patterns apply.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <param name="profile">The loaded profile, or <see langword="null"/>.</param>
    /// <returns>The individual patterns in command-line order.</returns>
    private static List<string> CollectUntypedPatterns(ParseResult parseResult, ToolOptions options, QueryProfile? profile) {
        var patterns = new List<string>();

        if(parseResult.GetResult(options.PositionalPatterns) is not { Implicit: false }
            && parseResult.GetResult(options.Patterns) is not { Implicit: false }
            && profile?.Patterns is not null) {
            foreach(var value in profile.Patterns) {
                patterns.AddRange(PatternSplitter.Split(value));
            }

            return patterns;
        }

        foreach(var value in parseResult.GetValue(options.PositionalPatterns) ?? []) {
            patterns.AddRange(PatternSplitter.Split(value));
        }

        var delimited = parseResult.GetValue(options.Patterns);
        if(!string.IsNullOrWhiteSpace(delimited)) {
            patterns.AddRange(PatternSplitter.Split(delimited));
        }

        return patterns;
    }

    /// <summary>
    /// Determines whether any dialect-specific pattern option was supplied.
    /// </summary>
    /// <param name="gitignore">The GitIgnore option value.</param>
    /// <param name="glob">The Glob option value.</param>
    /// <param name="regex">The Regex option value.</param>
    /// <returns><see langword="true"/> when at least one typed option has a value.</returns>
    private static bool HasTypedPatternOption(string? gitignore, string? glob, string? regex) =>
        !string.IsNullOrWhiteSpace(gitignore) ||
        !string.IsNullOrWhiteSpace(glob) ||
        !string.IsNullOrWhiteSpace(regex);

    /// <summary>
    /// Parses the dialect name.
    /// </summary>
    /// <param name="value">The raw option value.</param>
    /// <param name="dialect">The parsed dialect, or <see langword="null"/> for Hybrid mode.</param>
    /// <returns><see langword="true"/> when the value is a known dialect.</returns>
    private static bool TryParseDialect(string value, out Dialect? dialect) {
        if(Matches(value, DIALECT_HYBRID)) {
            dialect = null;
            return true;
        }

        if(Matches(value, DIALECT_GITIGNORE)) {
            dialect = new Dialect(PatternKind.GitIgnore, PatternMatchingMode.GitIgnore, INCLUDE_ALL_GITIGNORE);
            return true;
        }

        if(Matches(value, DIALECT_GLOB)) {
            dialect = new Dialect(PatternKind.Glob, PatternMatchingMode.Glob, INCLUDE_ALL_GLOB);
            return true;
        }

        if(Matches(value, DIALECT_REGEX)) {
            dialect = new Dialect(PatternKind.Regex, PatternMatchingMode.Regex, INCLUDE_ALL_REGEX);
            return true;
        }

        dialect = null;
        return false;
    }

    /// <summary>
    /// Parses the symbolic link policy name.
    /// </summary>
    /// <param name="value">The raw option value.</param>
    /// <param name="policy">The parsed policy.</param>
    /// <returns><see langword="true"/> when the value is a known policy.</returns>
    private static bool TryParseSymlinkPolicy(string value, out SymlinkPolicy policy) {
        if(Matches(value, SYMLINKS_IGNORE)) {
            policy = SymlinkPolicy.Ignore;
            return true;
        }

        if(Matches(value, SYMLINKS_FOLLOW)) {
            policy = SymlinkPolicy.Follow;
            return true;
        }

        if(Matches(value, SYMLINKS_FOLLOW_WITH_CYCLE_DETECTION)) {
            policy = SymlinkPolicy.FollowWithCycleDetection;
            return true;
        }

        policy = SymlinkPolicy.Ignore;
        return false;
    }

    /// <summary>
    /// Compares a raw option value with a supported name, ignoring case.
    /// </summary>
    /// <param name="value">The raw option value.</param>
    /// <param name="candidate">The supported name.</param>
    /// <returns><see langword="true"/> when the values are equal ignoring case.</returns>
    private static bool Matches(string value, string candidate) =>
        string.Equals(value, candidate, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A forced pattern dialect and its corresponding engine settings.
    /// </summary>
    /// <param name="PatternKind">The pattern kind accepted by the engine.</param>
    /// <param name="MatchingMode">The matching mode accepted by the engine.</param>
    /// <param name="IncludeAllPattern">The pattern that matches every file in this dialect.</param>
    private sealed record Dialect(
        PatternKind PatternKind,
        PatternMatchingMode MatchingMode,
        string IncludeAllPattern
    );
}
