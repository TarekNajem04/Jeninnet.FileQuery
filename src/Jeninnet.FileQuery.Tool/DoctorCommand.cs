//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.CommandLine;
using System.CommandLine.Parsing;
using System.Globalization;
using Jeninnet.FileQuery.Enums;
using Jeninnet.FileQuery.Extensions;
using Jeninnet.FileQuery.GitIgnore;
using Jeninnet.FileQuery.Patterns.Exceptions;
using Jeninnet.FileQuery.Tool.Git;

namespace Jeninnet.FileQuery.Tool;

/// <summary>
/// Handles the <c>doctor</c> subcommand: diagnoses why a query matches nothing or excludes a file.
/// </summary>
/// <remarks>
/// <para>
/// The report is written to standard output as greppable <c>section: value</c> lines and ends
/// with <c>verdict:</c> and <c>reason:</c> lines. Exit code 0 means healthy; 2 means invalid
/// command-line usage; 3 means the diagnosis found a problem (the <c>reason:</c> line names it).
/// </para>
/// </remarks>
internal static class DoctorCommand {
    private const int MAX_NESTED_SCAN = 1000;
    private const string GITIGNORE_FILE_NAME = ".gitignore";

    /// <summary>
    /// Creates the <c>doctor</c> subcommand with the diagnostic subset of options.
    /// </summary>
    /// <param name="options">The tool option definitions (a dedicated instance for this subcommand).</param>
    /// <returns>The configured subcommand.</returns>
    internal static Command Create(ToolOptions options) {
        ArgumentNullException.ThrowIfNull(options);

        var doctor = new Command("doctor", "Diagnose why a query matches nothing or excludes a file. Exits 0 when healthy, 3 with a reason otherwise.") {
            options.PositionalPatterns,
            options.Root,
            options.Dialect,
            options.IgnoreFiles,
            options.GlobalIgnore,
            options.Repo,
            options.Config,
            options.Safe,
            options.StandardExcludes,
            options.Depth,
            options.NoRecursive,
            options.Symlinks,
            options.IgnoreCase,
            options.MaxEntries,
            options.MaxBytes,
            options.MaxDurationSeconds,
            options.Patterns,
            options.Gitignore,
            options.Glob,
            options.RegularExpression,
            options.ChangedSince,
            options.ChangedSinceDate,
            options.NoUntracked
        };
        doctor.SetAction(parseResult => Execute(parseResult, options));

        return doctor;
    }

    /// <summary>
    /// Runs the diagnosis described by the parsed command line.
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="options">The tool option definitions.</param>
    /// <returns>The process exit code.</returns>
    internal static int Execute(ParseResult parseResult, ToolOptions options) {
        ArgumentNullException.ThrowIfNull(parseResult);
        ArgumentNullException.ThrowIfNull(options);

        var output = parseResult.InvocationConfiguration.Output;
        var error = parseResult.InvocationConfiguration.Error;

        if(parseResult.Errors.Count > 0) {
            foreach(var parseError in parseResult.Errors) {
                error.WriteLine(parseError.Message);
            }

            return CliApplication.EXIT_USAGE;
        }

        if(parseResult.UnmatchedTokens.Count > 0) {
            foreach(var token in parseResult.UnmatchedTokens) {
                error.WriteLine($"error: Unrecognized command or argument '{token}'.");
            }

            return CliApplication.EXIT_USAGE;
        }

        var unknownOption = CliApplication.FindUnknownOption(parseResult, options.PositionalPatterns);

        if(unknownOption is not null) {
            error.WriteLine($"error: Unrecognized command or argument '{unknownOption}'. Use '--' before patterns that start with '-'.");
            return CliApplication.EXIT_USAGE;
        }

        if(!QueryRequest.TryCreate(parseResult, options, out var request, out var validationError)) {
            error.WriteLine($"error: {validationError}");
            return CliApplication.EXIT_USAGE;
        }

        if(request!.Watch || request.CopyTo is not null) {
            error.WriteLine("error: doctor does not support --watch or --copy-to execution modes.");
            return CliApplication.EXIT_USAGE;
        }

        var report = new Reporter(output);
        var query = request;

        if(!Directory.Exists(query.Root)) {
            report.Line($"root: {query.Root} (missing)");
            return report.Unhealthy("missing-root", $"The root directory does not exist: '{query.Root}'.");
        }

        var repositoryRoot = GitRepository.TryFindRoot(query.Root);
        report.Line($"root: {query.Root} (exists{(repositoryRoot is null ? ", not in a repository" : $", repository {repositoryRoot}")})");

        ReportIgnoreFiles(query, report);

        if(!TryValidatePatterns(query, report, out var invalidReason)) {
            return report.Unhealthy("invalid-pattern", invalidReason);
        }

        ReportPolicy(query, report);

        try {
            return DiagnoseProbe(query, report);
        }
        catch(FileQueryLimitExceededException exception) {
            return report.Unhealthy("limit-exceeded", $"The safety budget stopped the probe: {exception.Message}");
        }
    }

    /// <summary>
    /// Reports which ignore files apply and how many rule lines each contributes.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <param name="report">The report writer.</param>
    private static void ReportIgnoreFiles(QueryRequest query, Reporter report) {
        if(query.GitIgnoreFiles is null) {
            report.Line("ignore-files: off (hint: --ignore-files or --repo)");
            return;
        }

        var stats = new IgnoreFileStats();

        report.Line("ignore-files: on");

        if(query.GitIgnoreFiles.IncludeStandardExcludes) {
            report.Line("  standard-excludes: on (curated directory preset, lowest precedence)");
        }

        report.Line($"  root .gitignore: {DescribeRuleFile(Path.Combine(query.Root, GITIGNORE_FILE_NAME), stats, countInvalid: true)}");

        var repositoryRoot = GitRepository.TryFindRoot(query.Root);

        if(repositoryRoot is not null) {
            report.Line($"  info/exclude: {DescribeInfoExclude(repositoryRoot, stats)}");

            var ancestors = CountAncestorIgnoreFiles(query.Root, repositoryRoot, stats);

            if(ancestors > 0) {
                report.Line($"  ancestor .gitignore files: {ancestors} files");
            }
        }

        report.Line($"  nested .gitignore files: {DescribeNested(query, stats)}");
        report.Line($"  global: {DescribeGlobal(query, stats)}");

        if(stats.Unreadable > 0 || stats.InvalidRules > 0) {
            var parts = new List<string>();

            if(stats.Unreadable > 0) {
                parts.Add($"{stats.Unreadable} unreadable ignore source(s) were skipped");
            }

            if(stats.InvalidRules > 0) {
                parts.Add($"{stats.InvalidRules} invalid rule line(s) were dropped by the loader");
            }

            report.Line($"  warnings: {string.Join("; ", parts)}");
        }
    }

    /// <summary>
    /// Counts <c>.gitignore</c> files in ancestor directories between the repository root
    /// and the query root (exclusive), mirroring what the loader applies.
    /// </summary>
    /// <param name="queryRoot">The absolute query root.</param>
    /// <param name="repositoryRoot">The absolute repository root.</param>
    /// <param name="stats">The running unreadable/invalid tallies.</param>
    /// <returns>The number of ancestor ignore files found.</returns>
    private static int CountAncestorIgnoreFiles(string queryRoot, string repositoryRoot, IgnoreFileStats stats) {
        var relative = Path.GetRelativePath(repositoryRoot, queryRoot).Replace('\\', '/');

        if(relative is "." || Path.IsPathRooted(relative) || relative.StartsWith("../", StringComparison.Ordinal)) {
            return 0;
        }

        var segments = relative.Split('/');
        var current = repositoryRoot;
        var count = 0;

        for(var i = 0; i < segments.Length; i++) {
            var candidate = Path.Combine(current, GITIGNORE_FILE_NAME);

            if(File.Exists(candidate)) {
                count++;
                _ = DescribeRuleFile(candidate, stats, countInvalid: true);
            }

            current = Path.Combine(current, segments[i]);
        }

        return count;
    }

    /// <summary>
    /// Describes <c>info/exclude</c> for a repository root, resolving worktree pointers and
    /// surfacing a pointer that cannot be read or parsed instead of a misleading "missing".
    /// </summary>
    /// <param name="repositoryRoot">The working-tree root.</param>
    /// <param name="stats">The running unreadable/invalid tallies.</param>
    /// <returns>A short human-readable description.</returns>
    private static string DescribeInfoExclude(string repositoryRoot, IgnoreFileStats stats) {
        var dotGit = Path.Combine(repositoryRoot, ".git");

        if(File.Exists(dotGit)) {
            var gitDirectory = ResolveGitDirectory(repositoryRoot);

            if(gitDirectory is null) {
                stats.Unreadable++;
                return "unreadable (.git pointer)";
            }

            return DescribeRuleFile(Path.Combine(gitDirectory, "info", "exclude"), stats, countInvalid: true);
        }

        return DescribeRuleFile(Path.Combine(dotGit, "info", "exclude"), stats, countInvalid: true);
    }

    /// <summary>
    /// Describes a single ignore file by existence and approximate rule-line count, tallying
    /// unreadable sources and (optionally) rule lines the loader would drop as unsupported.
    /// </summary>
    /// <param name="path">The candidate ignore file path.</param>
    /// <param name="stats">The running unreadable/invalid tallies.</param>
    /// <param name="countInvalid">Whether to compile-check rule lines for loader support.</param>
    /// <returns>A short human-readable description.</returns>
    private static string DescribeRuleFile(string path, IgnoreFileStats stats, bool countInvalid) {
        string[] lines;

        try {
            lines = File.ReadAllLines(path);
        }
        catch(FileNotFoundException) {
            return "missing";
        }
        catch(DirectoryNotFoundException) {
            return "missing";
        }
        catch(IOException) {
            stats.Unreadable++;
            return "unreadable";
        }
        catch(UnauthorizedAccessException) {
            stats.Unreadable++;
            return "unreadable";
        }

        var ruleLines = 0;

        foreach(var rawLine in lines) {
            var rule = rawLine.TrimEnd('\r');

            if(rule.Length == 0 || rule[0] == '#') {
                continue;
            }

            rule = rule.TrimEnd(' ');

            if(rule.Length == 0) {
                continue;
            }

            ruleLines++;

            if(countInvalid && IsUnsupportedRule(rule)) {
                stats.InvalidRules++;
            }
        }

        return $"{ruleLines} rule lines";
    }

    /// <summary>
    /// Determines whether the loader would drop a rule, using the loader's own support
    /// check so the diagnosis can never drift from loading behavior.
    /// </summary>
    /// <param name="rule">The normalized rule line.</param>
    /// <returns><see langword="true"/> when the loader would drop the rule.</returns>
    private static bool IsUnsupportedRule(string rule) =>
        !GitIgnoreFileLoader.IsSupportedRule(rule);

    /// <summary>
    /// Running tallies of ignore sources the loader skips silently, surfaced as one
    /// <c>warnings:</c> line so divergence from Git's semantics is visible.
    /// </summary>
    private sealed class IgnoreFileStats {
        /// <summary>Gets or sets the number of unreadable ignore sources skipped.</summary>
        public int Unreadable { get; set; }

        /// <summary>Gets or sets the number of rule lines dropped as unsupported.</summary>
        public int InvalidRules { get; set; }
    }

    /// <summary>
    /// Counts nested ignore files with a budget-bounded walk: enumeration stops at the
    /// configured entry budget (or a generous default cap), never walks <c>.git</c>, and
    /// stops after the reporting cap — so a huge tree cannot hang the diagnosis before the
    /// budgeted probe runs.
    /// </summary>
    /// <param name="query">The validated query request (root + safety budgets).</param>
    /// <param name="stats">The running unreadable/invalid tallies.</param>
    /// <returns>A short human-readable description.</returns>
    private static string DescribeNested(QueryRequest query, IgnoreFileStats stats) {
        var state = new NestedScanState(query.Root, query.Limits?.MaxEntries ?? 100_000, stats);

        while(state.Pending.Count > 0) {
            var directory = state.Pending.Pop();

            if(!TryReadDirectoryEntries(directory, out var entries)) {
                if(string.Equals(directory, state.Root, StringComparison.Ordinal)) {
                    return "unreadable";
                }

                continue;
            }

            var capped = ProcessNestedEntries(entries, directory, state);

            if(capped is not null) {
                return capped;
            }
        }

        return state.Nested == 1 ? "1 file" : $"{state.Nested} files";
    }

    /// <summary>
    /// Reads one directory's entries, reporting failure without throwing.
    /// </summary>
    /// <param name="directory">The directory to enumerate.</param>
    /// <param name="entries">The entries when read succeeds; otherwise an empty array.</param>
    /// <returns><see langword="true"/> when the directory was read.</returns>
    private static bool TryReadDirectoryEntries(string directory, out string[] entries) {
        try {
            entries = Directory.GetFileSystemEntries(directory);
            return true;
        }
        catch(IOException) {
            entries = [];
            return false;
        }
        catch(UnauthorizedAccessException) {
            entries = [];
            return false;
        }
    }

    /// <summary>
    /// Processes one directory's entries during the nested scan, queuing subdirectories,
    /// tallying nested ignore files, and stopping at either reporting cap.
    /// </summary>
    /// <param name="entries">The directory entries.</param>
    /// <param name="directory">The directory being processed.</param>
    /// <param name="state">The scan state.</param>
    /// <returns>The cap description when a cap trips; otherwise <see langword="null"/>.</returns>
    private static string? ProcessNestedEntries(string[] entries, string directory, NestedScanState state) {
        foreach(var entry in entries) {
            if(++state.Visited > state.EntryCap) {
                return $"scan capped at {state.EntryCap} entries (budget)";
            }

            if(Directory.Exists(entry)) {
                if(string.Equals(Path.GetFileName(entry), GITIGNORE_FILE_NAME, StringComparison.OrdinalIgnoreCase)) {
                    // A directory where an ignore file belongs: the loader skips it silently.
                    state.Stats.Unreadable++;
                } else if(!string.Equals(Path.GetFileName(entry), ".git", StringComparison.OrdinalIgnoreCase)) {
                    state.Pending.Push(entry);
                }
            } else if(!string.Equals(directory, state.Root, StringComparison.Ordinal)
                && string.Equals(Path.GetFileName(entry), GITIGNORE_FILE_NAME, StringComparison.OrdinalIgnoreCase)) {
                state.Nested++;
                _ = DescribeRuleFile(entry, state.Stats, countInvalid: true);

                if(state.Nested > MAX_NESTED_SCAN) {
                    return $"more than {MAX_NESTED_SCAN} (scan capped)";
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Mutable state for the budget-bounded nested ignore-file scan.
    /// </summary>
    /// <param name="root">The scan root.</param>
    /// <param name="entryCap">The maximum entries to visit before capping.</param>
    /// <param name="stats">The shared unreadable/invalid tallies.</param>
    private sealed class NestedScanState(string root, long entryCap, IgnoreFileStats stats) {
        /// <summary>Gets the scan root.</summary>
        public string Root { get; } = root;

        /// <summary>Gets the entry cap.</summary>
        public long EntryCap { get; } = entryCap;

        /// <summary>Gets the shared tallies.</summary>
        public IgnoreFileStats Stats { get; } = stats;

        /// <summary>Gets the pending directories.</summary>
        public Stack<string> Pending { get; } = new([root]);

        /// <summary>Gets or sets the nested ignore files found.</summary>
        public int Nested { get; set; }

        /// <summary>Gets or sets the entries visited.</summary>
        public long Visited { get; set; }
    }

    /// <summary>
    /// Resolves the Git directory for a repository root, following the <c>gitdir:</c>
    /// pointer file used by linked worktrees (where <c>.git</c> is a file, not a directory).
    /// </summary>
    /// <param name="repositoryRoot">The working-tree root.</param>
    /// <returns>The Git directory, or <see langword="null"/> when none can be resolved.</returns>
    private static string? ResolveGitDirectory(string repositoryRoot) {
        var dotGit = Path.Combine(repositoryRoot, ".git");

        if(Directory.Exists(dotGit)) {
            return dotGit;
        }

        if(!File.Exists(dotGit)) {
            return null;
        }

        try {
            var pointer = File.ReadLines(dotGit).FirstOrDefault()?.Trim();

            if(pointer?.StartsWith("gitdir:", StringComparison.OrdinalIgnoreCase) != true) {
                return null;
            }

            var target = pointer["gitdir:".Length..].Trim();

            if(target.Length == 0) {
                return null;
            }

            return Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Combine(repositoryRoot, target));
        }
        catch(IOException) {
            return null;
        }
        catch(UnauthorizedAccessException) {
            return null;
        }
    }

    /// <summary>
    /// Resolves the repository config path, following a worktree's <c>commondir</c> pointer
    /// to the shared Git directory where <c>config</c> actually lives.
    /// </summary>
    /// <param name="repositoryRoot">The working-tree root.</param>
    /// <returns>The config path, or <see langword="null"/> when no Git directory resolves.</returns>
    private static string? ResolveGitConfigPath(string repositoryRoot) {
        var gitDirectory = ResolveGitDirectory(repositoryRoot);

        if(gitDirectory is null) {
            return null;
        }

        var commondir = Path.Combine(gitDirectory, "commondir");

        try {
            if(File.Exists(commondir)) {
                var target = File.ReadLines(commondir).FirstOrDefault()?.Trim();

                if(!string.IsNullOrWhiteSpace(target)) {
                    var common = Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Combine(gitDirectory, target));
                    return Path.Combine(common, "config");
                }
            }
        }
        catch(IOException) {
            // Fall through to the per-worktree config path below.
        }
        catch(UnauthorizedAccessException) {
            // Fall through to the per-worktree config path below.
        }

        return Path.Combine(gitDirectory, "config");
    }

    /// <summary>
    /// Resolves the global excludes file the loader would effectively use: the configured
    /// <c>core.excludesFile</c> when it exists, otherwise the XDG default when present.
    /// Display-only mirror of the loader precedence.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <returns>The effective global excludes path, or <see langword="null"/>.</returns>
    private static string? ResolveEffectiveGlobalExcludes(QueryRequest query) {
        var repositoryRoot = GitRepository.TryFindRoot(query.Root);
        var configured = repositoryRoot is null ? null : ReadConfiguredExcludesFile(ResolveGitConfigPath(repositoryRoot));

        if(!string.IsNullOrWhiteSpace(configured) && File.Exists(configured)) {
            return configured;
        }

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var xdg = Path.Combine(userProfile, ".config", "git", "ignore");
        return File.Exists(xdg) ? xdg : null;
    }

    /// <summary>
    /// Reads <c>core.excludesFile</c> from a Git config file (case-insensitive section and
    /// key, quoted values unquoted, <c>~/</c> expanded against the user profile).
    /// </summary>
    /// <param name="configPath">The config file path, or <see langword="null"/>.</param>
    /// <returns>The configured excludes path, or <see langword="null"/>.</returns>
    private static string? ReadConfiguredExcludesFile(string? configPath) {
        if(configPath is null || !File.Exists(configPath)) {
            return null;
        }

        try {
            var inCore = false;

            foreach(var rawLine in File.ReadLines(configPath)) {
                var line = rawLine.Trim();

                if(line.StartsWith('[')) {
                    inCore = line.StartsWith("[core]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                if(TryReadExcludesValue(line, inCore, out var value)) {
                    return value;
                }
            }
        }
        catch(IOException) {
            return null;
        }
        catch(UnauthorizedAccessException) {
            return null;
        }

        return null;
    }

    /// <summary>
    /// Reads the <c>excludesFile</c> value from one config line inside the <c>[core]</c> section.
    /// </summary>
    /// <param name="line">The trimmed config line.</param>
    /// <param name="inCore">Whether the line is inside the <c>[core]</c> section.</param>
    /// <param name="value">The expanded configured path when found; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the line carries the setting.</returns>
    private static bool TryReadExcludesValue(string line, bool inCore, out string? value) {
        value = null;

        if(!inCore) {
            return false;
        }

        var separator = line.IndexOf('=');

        if(separator <= 0 || !string.Equals(line[..separator].Trim(), "excludesFile", StringComparison.OrdinalIgnoreCase)) {
            return false;
        }

        var expanded = ExpandConfigValue(line[(separator + 1)..].Trim());
        value = expanded.Length == 0 ? null : expanded;
        return true;
    }

    /// <summary>
    /// Unquotes a config value and expands a leading <c>~/</c> against the user profile.
    /// </summary>
    /// <param name="value">The raw config value.</param>
    /// <returns>The unquoted, expanded value.</returns>
    private static string ExpandConfigValue(string value) {
        if(value.Length >= 2 && value[0] == '"' && value[^1] == '"') {
            value = value[1..^1];
        }

        if(value.StartsWith("~/", StringComparison.Ordinal) || value.StartsWith("~\\", StringComparison.Ordinal)) {
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            value = Path.Combine(profile, value[2..]);
        }

        return value;
    }

    /// <summary>
    /// Describes the effective global excludes configuration.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <param name="stats">The running unreadable/invalid tallies.</param>
    /// <returns>A short human-readable description.</returns>
    private static string DescribeGlobal(QueryRequest query, IgnoreFileStats stats) {
        var settings = query.GitIgnoreFiles!;

        if(!string.IsNullOrWhiteSpace(settings.GlobalExcludesFile)) {
            return $"{settings.GlobalExcludesFile} ({DescribeRuleFile(settings.GlobalExcludesFile, stats, countInvalid: true)})";
        }

        if(!settings.AutoDetectGlobalExcludes) {
            return "none configured";
        }

        var effective = ResolveEffectiveGlobalExcludes(query);

        if(effective is not null) {
            return $"auto-detect on (effective: {effective} ({DescribeRuleFile(effective, stats, countInvalid: true)}))";
        }

        var repositoryRoot = GitRepository.TryFindRoot(query.Root);
        var configPath = repositoryRoot is null ? null : ResolveGitConfigPath(repositoryRoot);
        var config = configPath is null ? "no repository" : DescribeRuleFile(configPath, stats, countInvalid: false);
        return $"auto-detect on (repository config: {config}; XDG fallback applies when configured)";
    }

    /// <summary>
    /// Validates every effective pattern through the same compiler the engine uses.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <param name="report">The report writer.</param>
    /// <param name="reason">The machine-readable failure reason, when invalid.</param>
    /// <returns><see langword="true"/> when every pattern compiles; otherwise <see langword="false"/>.</returns>
    private static bool TryValidatePatterns(QueryRequest query, Reporter report, out string reason) {
        var index = 0;
        var failures = 0;
        string? firstFailure = null;

        foreach(var (kind, patterns) in query.TypedPatterns) {
            foreach(var pattern in patterns) {
                index++;

                try {
                    _ = query.InterpretationMode is PatternInterpretationMode.Hybrid
                        ? FileQueryPatternSet.Compile([pattern], query.CaseSensitivity)
                        : FileQueryPatternSet.Compile(
                            new PatternInput(
                                TypedPatterns: new Dictionary<PatternKind, IEnumerable<string>> { [kind] = [pattern] },
                                InterpretationMode: PatternInterpretationMode.Specific),
                            query.MatchingMode,
                            query.CaseSensitivity);
                }
                catch(PatternException exception) {
                    var position = exception.Position?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unknown";
                    var segment = exception.Segment?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unknown";
                    report.Line($"patterns: invalid pattern #{index} '{pattern}': {exception.Message} (position {position}, segment {segment})");
                    failures++;
                    firstFailure ??= $"Pattern #{index} is invalid at position {position}.";
                }
            }
        }

        if(failures > 0) {
            report.Line("hint: fix the marked positions or quote the patterns so the shell passes them literally");
            reason = failures == 1 ? firstFailure! : $"{failures} patterns are invalid (first at {firstFailure}).";
            return false;
        }

        report.Line(index == 0 ? "patterns: default (match all)" : $"patterns: {index} valid");
        reason = string.Empty;
        return true;
    }

    /// <summary>
    /// Reports the resolved matching policy so platform defaults are visible.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <param name="report">The report writer.</param>
    private static void ReportPolicy(QueryRequest query, Reporter report) {
        var depth = query.MaxRecursionDepth < 0 ? "unlimited" : query.MaxRecursionDepth.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var dialect = query.InterpretationMode is PatternInterpretationMode.Hybrid ? "hybrid" : query.MatchingMode.ToString().ToLowerInvariant();
        report.Line($"policy: case={query.CaseSensitivity.Resolve().ToString().ToLowerInvariant()}, symlinks={ToPolicyName(query.SymlinkPolicy)}, depth={depth}, dialect={dialect}, recurse={(query.RecurseSubdirectories ? "on" : "off")}");

        if(query.Limits is { } limits) {
            report.Line($"limits: entries={FormatLimit(limits.MaxEntries)}, bytes={FormatLimit(limits.MaxTotalBytes)}, duration={limits.MaxDuration?.ToString() ?? "unlimited"}");
        }
    }

    /// <summary>
    /// Formats an optional numeric budget for the policy line.
    /// </summary>
    /// <param name="value">The budget value, or <see langword="null"/> for unlimited.</param>
    /// <returns>The formatted value.</returns>
    private static string FormatLimit(long? value) =>
        value?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unlimited";

    /// <summary>
    /// Converts a symlink policy to its command-line name.
    /// </summary>
    /// <param name="policy">The symlink policy.</param>
    /// <returns>The command-line name.</returns>
    private static string ToPolicyName(SymlinkPolicy policy) =>
        policy switch {
            SymlinkPolicy.Ignore => "ignore",
            SymlinkPolicy.Follow => "follow",
            _ => "follow-with-cycle-detection"
        };

    /// <summary>
    /// Runs bounded probes to distinguish a healthy query from each zero-match cause.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <param name="report">The report writer.</param>
    /// <returns>The process exit code.</returns>
    private static int DiagnoseProbe(QueryRequest query, Reporter report) {
        string? first;

        try {
            first = ProbeFirst(query, query.TypedPatterns, query.GitIgnoreFiles, includedPaths: ResolveIncludedPaths(query));
        }
        catch(Exception exception) when(exception is IOException or UnauthorizedAccessException or GitException) {
            return report.Unhealthy("probe-error", $"The probe query failed: {exception.Message}");
        }

        if(first is not null) {
            report.Line($"probe: match (first: {first})");
            report.Line("verdict: healthy");
            report.Line("reason: none");
            return CliApplication.EXIT_SUCCESS;
        }

        report.Line("probe: no match");

        var includedPaths = ResolveIncludedPathsSafe(query);

        if(ProbeFirst(query, EmptyPatterns(), query.GitIgnoreFiles, includedPaths) is not null) {
            report.Line("cause: the patterns match nothing (the same tree without patterns finds files)");
            report.Line("hint: check the patterns section above, or run with --explain to see per-file outcomes");
            return report.Unhealthy("zero-matches-patterns", "The patterns match nothing under the current ignore rules.");
        }

        if(ProbeFirst(query, EmptyPatterns(), gitIgnoreFiles: null, includedPaths) is not null) {
            report.Line("cause: ignore rules exclude everything (match-all without ignore files finds files)");
            report.Line("hint: review the ignore-files section, or re-include with a '!pattern' rule");
            return report.Unhealthy("zero-matches-ignored", "Ignore rules exclude every file; no pattern can match.");
        }

        if(includedPaths is not null && ProbeFirst(query, EmptyPatterns(), gitIgnoreFiles: null, includedPaths: null) is not null) {
            report.Line("cause: the change baseline selects nothing (no changed files under the root)");
            report.Line("hint: verify --changed-since/--changed-since-date, or drop the baseline");
            return report.Unhealthy("zero-matches-baseline", "The change baseline selects no files under the root.");
        }

        report.Line("cause: the root contains no files");
        report.Line("hint: verify --root points at the intended directory");
        return report.Unhealthy("root-empty", "The root directory contains no files to match.");
    }

    /// <summary>
    /// Resolves the diff-aware allow-list, tolerating repositories Git cannot read.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <returns>The allow-list, <see langword="null"/> when not diff-aware, or empty when resolution fails.</returns>
    private static IReadOnlyCollection<string>? ResolveIncludedPathsSafe(QueryRequest query) {
        try {
            return QueryRunner.ResolveIncludedPaths(query);
        }
        catch(Exception exception) when(exception is IOException or UnauthorizedAccessException or GitException) {
            return [];
        }
    }

    /// <summary>
    /// Resolves the diff-aware allow-list for probes that must match query behavior.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <returns>The allow-list, or <see langword="null"/> when the query is not diff-aware.</returns>
    private static IReadOnlyCollection<string>? ResolveIncludedPaths(QueryRequest query) => QueryRunner.ResolveIncludedPaths(query);

    /// <summary>
    /// Creates an empty pattern set (match-all semantics).
    /// </summary>
    /// <returns>An empty typed-pattern dictionary.</returns>
    private static Dictionary<PatternKind, IEnumerable<string>> EmptyPatterns() => [];

    /// <summary>
    /// Returns the first match of a probe query, or <see langword="null"/> when it matches nothing.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <param name="typedPatterns">The probe pattern set.</param>
    /// <param name="gitIgnoreFiles">The probe ignore settings.</param>
    /// <param name="includedPaths">The probe allow-list.</param>
    /// <returns>The first match, or <see langword="null"/>.</returns>
    private static string? ProbeFirst(
        QueryRequest query,
        IReadOnlyDictionary<PatternKind, IEnumerable<string>> typedPatterns,
        GitIgnoreOptions? gitIgnoreFiles,
        IReadOnlyCollection<string>? includedPaths
    ) {
        var probe = query with { TypedPatterns = typedPatterns, GitIgnoreFiles = gitIgnoreFiles };
        var engine = FileQueryRuntime.Create();
        using var enumerator = engine.Execute(QueryRunner.CreateQuery(probe, includedPaths)).Take(1).GetEnumerator();

        return enumerator.MoveNext() ? enumerator.Current : null;
    }

    /// <summary>
    /// Writes greppable report lines.
    /// </summary>
    /// <param name="output">The writer that receives the report.</param>
    private sealed class Reporter(TextWriter output) {
        /// <summary>
        /// Writes a report line and finishes an unhealthy diagnosis.
        /// </summary>
        /// <param name="reason">The machine-readable reason token.</param>
        /// <param name="message">The human-readable message.</param>
        /// <returns>The diagnosis exit code.</returns>
        internal int Unhealthy(string reason, string message) {
            output.WriteLine($"verdict: unhealthy ({message})");
            output.WriteLine($"reason: {reason}");
            output.Flush();
            return CliApplication.EXIT_DIAGNOSIS;
        }

        /// <summary>
        /// Writes a single report line.
        /// </summary>
        /// <param name="line">The line to write.</param>
        internal void Line(string line) => output.WriteLine(line);
    }
}
