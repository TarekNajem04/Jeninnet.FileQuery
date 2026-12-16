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
            options.RegularExpression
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

        report.Line("ignore-files: on");
        report.Line($"  root .gitignore: {DescribeRuleFile(Path.Combine(query.Root, ".gitignore"))}");

        var repositoryRoot = GitRepository.TryFindRoot(query.Root);

        if(repositoryRoot is not null) {
            report.Line($"  info/exclude: {DescribeRuleFile(Path.Combine(repositoryRoot, ".git", "info", "exclude"))}");

            var ancestors = CountAncestorIgnoreFiles(query.Root, repositoryRoot);

            if(ancestors > 0) {
                report.Line($"  ancestor .gitignore files: {ancestors} files");
            }
        }

        report.Line($"  nested .gitignore files: {DescribeNested(query.Root)}");
        report.Line($"  global: {DescribeGlobal(query)}");
    }

    /// <summary>
    /// Counts <c>.gitignore</c> files in ancestor directories between the repository root
    /// and the query root (exclusive), mirroring what the loader applies.
    /// </summary>
    /// <param name="queryRoot">The absolute query root.</param>
    /// <param name="repositoryRoot">The absolute repository root.</param>
    /// <returns>The number of ancestor ignore files found.</returns>
    private static int CountAncestorIgnoreFiles(string queryRoot, string repositoryRoot) {
        var relative = Path.GetRelativePath(repositoryRoot, queryRoot).Replace('\\', '/');

        if(relative is "." || Path.IsPathRooted(relative) || relative.StartsWith("../", StringComparison.Ordinal)) {
            return 0;
        }

        var segments = relative.Split('/');
        var current = repositoryRoot;
        var count = 0;

        for(var i = 0; i < segments.Length; i++) {
            if(File.Exists(Path.Combine(current, ".gitignore"))) {
                count++;
            }

            current = Path.Combine(current, segments[i]);
        }

        return count;
    }

    /// <summary>
    /// Describes a single ignore file by existence and approximate rule-line count.
    /// </summary>
    /// <param name="path">The candidate ignore file path.</param>
    /// <returns>A short human-readable description.</returns>
    private static string DescribeRuleFile(string path) {
        string[] lines;

        try {
            lines = File.ReadAllLines(path);
        }
        catch(IOException) {
            return "missing";
        }
        catch(UnauthorizedAccessException) {
            return "unreadable";
        }

        var ruleLines = lines.Count(static line => {
            var trimmed = line.Trim();
            return trimmed.Length > 0 && !trimmed.StartsWith('#');
        });

        return $"{ruleLines} rule lines";
    }

    /// <summary>
    /// Counts nested ignore files without walking more than a bounded prefix of the tree.
    /// </summary>
    /// <param name="root">The absolute query root.</param>
    /// <returns>A short human-readable description.</returns>
    private static string DescribeNested(string root) {
        try {
            var nested = 0;

            foreach(var path in Directory.EnumerateFiles(root, ".gitignore", SearchOption.AllDirectories)) {
                if(!string.Equals(Path.GetDirectoryName(path), root, StringComparison.Ordinal)) {
                    nested++;
                }

                if(nested > MAX_NESTED_SCAN) {
                    return $"more than {MAX_NESTED_SCAN} (scan capped)";
                }
            }

            return nested == 1 ? "1 file" : $"{nested} files";
        }
        catch(IOException) {
            return "unreadable";
        }
        catch(UnauthorizedAccessException) {
            return "unreadable";
        }
    }

    /// <summary>
    /// Describes the effective global excludes configuration.
    /// </summary>
    /// <param name="query">The validated query request.</param>
    /// <returns>A short human-readable description.</returns>
    private static string DescribeGlobal(QueryRequest query) {
        var settings = query.GitIgnoreFiles!;

        if(!string.IsNullOrWhiteSpace(settings.GlobalExcludesFile)) {
            return $"{settings.GlobalExcludesFile} ({DescribeRuleFile(settings.GlobalExcludesFile)})";
        }

        if(!settings.AutoDetectGlobalExcludes) {
            return "none configured";
        }

        var repositoryRoot = GitRepository.TryFindRoot(query.Root);
        var config = repositoryRoot is null ? "no repository" : DescribeRuleFile(Path.Combine(repositoryRoot, ".git", "config"));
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
