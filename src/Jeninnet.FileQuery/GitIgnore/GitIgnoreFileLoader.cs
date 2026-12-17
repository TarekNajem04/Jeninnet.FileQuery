//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using Jeninnet.FileQuery.Patterns.Exceptions;

namespace Jeninnet.FileQuery.GitIgnore;

/// <summary>
/// Loads Git ignore files and rewrites their rules into root-relative GitIgnore patterns.
/// </summary>
/// <remarks>
/// <para>
/// Precedence follows Git: the standard-excludes preset (when enabled), then global
/// excludes, then <c>.git/info/exclude</c>, then the root <c>.gitignore</c>, then nested
/// <c>.gitignore</c> files in parent-before-child order. The engine appends the caller's
/// own patterns after the loaded rules, so explicit query patterns always win.
/// </para>
/// <para>
/// A rule from <c>sub/.gitignore</c> is scoped to <c>sub</c>: rules containing a slash are
/// anchored to that directory, and rules without a slash are allowed at any depth below it.
/// Directory-only and negated rules keep their meaning.
/// </para>
/// </remarks>
internal static class GitIgnoreFileLoader {
    private const string GIT_IGNORE_FILE = ".gitignore";
    private const string GIT_DIRECTORY = ".git";
    private const string INFO_EXCLUDE_RELATIVE_PATH = "info/exclude";

    /// <summary>
    /// Loads all configured ignore files for a query root.
    /// </summary>
    /// <param name="options">The ignore-file loading settings.</param>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="queryRoot">The absolute query root.</param>
    /// <returns>The ordered root-relative GitIgnore patterns.</returns>
    public static IReadOnlyList<string> Load(
        GitIgnoreOptions options,
        IFileSystem fileSystem,
        string queryRoot
    ) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentException.ThrowIfNullOrEmpty(queryRoot);

        var patterns = new List<string>();

        if(options.IncludeStandardExcludes) {
            patterns.AddRange(StandardExcludes.Patterns);
        }

        var globalPath = ResolveGlobalExcludesPath(options, fileSystem, queryRoot);

        if(globalPath is not null) {
            AddFile(globalPath, baseRelativePath: string.Empty, fileSystem, patterns);
        }

        if(options.IncludeInfoExclude) {
            AddRepositoryExcludes(fileSystem, queryRoot, patterns);
        }

        AddAncestorIgnoreFiles(fileSystem, queryRoot, patterns);

        var rootIgnoreFile = Path.Combine(queryRoot, GIT_IGNORE_FILE);

        if(fileSystem.FileExists(rootIgnoreFile)) {
            AddFile(rootIgnoreFile, baseRelativePath: string.Empty, fileSystem, patterns);
        }

        if(options.IncludeNestedFiles) {
            AddNestedFiles(fileSystem, queryRoot, patterns);
        }

        return patterns;
    }

    /// <summary>
    /// Resolves the effective global excludes file: an explicit path always wins, otherwise
    /// auto-detection applies when enabled.
    /// </summary>
    /// <param name="options">The ignore-file loading settings.</param>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="queryRoot">The absolute query root.</param>
    /// <returns>The absolute global excludes path, or <see langword="null"/> when none applies.</returns>
    private static string? ResolveGlobalExcludesPath(GitIgnoreOptions options, IFileSystem fileSystem, string queryRoot) {
        if(!string.IsNullOrWhiteSpace(options.GlobalExcludesFile)) {
            return ResolvePath(options.GlobalExcludesFile, queryRoot, fileSystem);
        }

        if(!options.AutoDetectGlobalExcludes) {
            return null;
        }

        var repository = GitRepositoryDiscovery.FindRepository(fileSystem, queryRoot);

        if(repository is null) {
            return null;
        }

        return GitRepositoryDiscovery.DetectGlobalExcludesFile(fileSystem, repository.Value.GitDirectory);
    }

    /// <summary>
    /// Enumerates subdirectories breadth-first and loads each <c>.gitignore</c>.
    /// </summary>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="queryRoot">The absolute query root.</param>
    /// <param name="patterns">The target pattern list.</param>
    private static void AddNestedFiles(IFileSystem fileSystem, string queryRoot, List<string> patterns) {
        var pending = new Queue<(string Directory, string RelativePath)>();
        var matcher = CompileMatcher(patterns);
        pending.Enqueue((queryRoot, string.Empty));

        while(pending.Count > 0) {
            matcher = LoadNestedDirectory(fileSystem, pending.Dequeue(), patterns, matcher, pending);
        }
    }

    /// <summary>
    /// Loads nested ignore files for one directory and queues its descendants.
    /// </summary>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="directory">The directory and its path relative to the query root.</param>
    /// <param name="patterns">The target pattern list.</param>
    /// <param name="matcher">The compiled matcher for directory pruning.</param>
    /// <param name="pending">The directories still to visit.</param>
    /// <returns>The updated matcher.</returns>
    private static FileQueryPatternSet? LoadNestedDirectory(
        IFileSystem fileSystem,
        (string Directory, string RelativePath) directory,
        List<string> patterns,
        FileQueryPatternSet? matcher,
        Queue<(string Directory, string RelativePath)> pending
    ) {
        foreach(var entry in fileSystem.Enumerate(
            directory.Directory,
            ignoreInaccessible: true,
            FileQueryErrorRecoveryOptions.Skip)) {
            if(!TryResolveNestedDirectory(entry, directory.RelativePath, matcher, out var childRelativePath)) {
                continue;
            }

            var ignoreFile = Path.Combine(entry.FullPath, GIT_IGNORE_FILE);

            if(fileSystem.FileExists(ignoreFile)) {
                var previousCount = patterns.Count;
                AddFile(ignoreFile, childRelativePath, fileSystem, patterns);

                if(patterns.Count != previousCount) {
                    matcher = CompileMatcher(patterns);
                }
            }

            pending.Enqueue((entry.FullPath, childRelativePath));
        }

        return matcher;
    }

    /// <summary>
    /// Determines whether an entry is a directory that should be visited for nested ignore files.
    /// </summary>
    /// <param name="entry">The filesystem entry.</param>
    /// <param name="parentRelativePath">The parent path relative to the query root.</param>
    /// <param name="matcher">The compiled matcher for directory pruning.</param>
    /// <param name="childRelativePath">The child path relative to the query root.</param>
    /// <returns><see langword="true"/> when the directory should be visited.</returns>
    private static bool TryResolveNestedDirectory(
        FileSystemEntry entry,
        string parentRelativePath,
        FileQueryPatternSet? matcher,
        out string childRelativePath
    ) {
        childRelativePath = string.Empty;

        if(!entry.IsDirectory || entry.IsReparsePoint) {
            return false;
        }

        var name = Path.GetFileName(entry.FullPath);

        if(string.Equals(name, GIT_DIRECTORY, StringComparison.Ordinal)) {
            return false;
        }

        childRelativePath = parentRelativePath.Length == 0
            ? name
            : $"{parentRelativePath}/{name}";

        // Git does not read nested ignore files (and does not descend) inside an
        // ignored directory. Evaluating the directory before loading its own rules
        // reproduces that behavior.
        return matcher?.IsMatch($"{childRelativePath}/") != false;
    }

    /// <summary>
    /// Compiles the rules collected so far for directory pruning.
    /// </summary>
    /// <param name="patterns">The GitIgnore patterns collected so far.</param>
    /// <returns>The compiled matcher, or <see langword="null"/> when there are no rules.</returns>
    private static FileQueryPatternSet? CompileMatcher(List<string> patterns) {
        if(patterns.Count == 0) {
            return null;
        }

        var typedPatterns = new Dictionary<PatternKind, IEnumerable<string>> {
            [PatternKind.GitIgnore] = patterns
        };

        return FileQueryPatternSet.Compile(
            new PatternInput(TypedPatterns: typedPatterns),
            PatternMatchingMode.GitIgnore);
    }

    /// <summary>
    /// Loads <c>.git/info/exclude</c> from the containing repository. Rules are
    /// repository-root relative and are rebased onto the query root (see
    /// <see cref="RewriteRepositoryRule"/>), including wildcard ancestor rules.
    /// </summary>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="queryRoot">The absolute query root.</param>
    /// <param name="patterns">The target pattern list.</param>
    private static void AddRepositoryExcludes(IFileSystem fileSystem, string queryRoot, List<string> patterns) {
        var repository = GitRepositoryDiscovery.FindRepository(fileSystem, queryRoot);

        if(repository is null) {
            return;
        }

        var excludeFile = Path.Combine(repository.Value.GitDirectory, INFO_EXCLUDE_RELATIVE_PATH.Replace('/', Path.DirectorySeparatorChar));

        if(!fileSystem.FileExists(excludeFile)) {
            return;
        }

        var relativeRoot = Path.GetRelativePath(repository.Value.WorkingDirectory, queryRoot)
            .Replace('\\', '/');

        if(relativeRoot is ".") {
            relativeRoot = string.Empty;
        }

        if(Path.IsPathRooted(relativeRoot) || relativeRoot.StartsWith("../", StringComparison.Ordinal)) {
            return;
        }

        AddRepositoryFile(excludeFile, relativeRoot, fileSystem, patterns);
    }

    /// <summary>
    /// Loads <c>.gitignore</c> files from ancestor directories between the repository root
    /// and the query root (exclusive), rebasing each file's rules onto the query root.
    /// Git reads every parent <c>.gitignore</c>; without this step a subdirectory query
    /// would miss rules that Git itself applies. Files are appended shallowest first so
    /// deeper files keep the higher precedence, matching Git's last-match-wins order.
    /// The query root's own <c>.gitignore</c> is loaded by the caller as the root file.
    /// </summary>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="queryRoot">The absolute query root.</param>
    /// <param name="patterns">The target pattern list.</param>
    private static void AddAncestorIgnoreFiles(IFileSystem fileSystem, string queryRoot, List<string> patterns) {
        var repository = GitRepositoryDiscovery.FindRepository(fileSystem, queryRoot);

        if(repository is null) {
            return;
        }

        var relativeRoot = Path.GetRelativePath(repository.Value.WorkingDirectory, queryRoot)
            .Replace('\\', '/');

        if(relativeRoot is "." ||
            Path.IsPathRooted(relativeRoot) ||
            relativeRoot.StartsWith("../", StringComparison.Ordinal)) {
            return;
        }

        var segments = relativeRoot.Split('/');
        var current = repository.Value.WorkingDirectory;

        for(var i = 0; i < segments.Length; i++) {
            var ignoreFile = Path.Combine(current, GIT_IGNORE_FILE);

            if(fileSystem.FileExists(ignoreFile)) {
                var rebasedRoot = string.Join("/", segments[i..]);
                AddRepositoryFile(ignoreFile, rebasedRoot, fileSystem, patterns);
            }

            current = Path.Combine(current, segments[i]);
        }
    }

    /// <summary>
    /// Adds a repository-root-relative ignore file, rebasing anchored rules onto the query root.
    /// </summary>
    /// <param name="path">The ignore file path.</param>
    /// <param name="relativeRoot">The query root relative to the repository root.</param>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="patterns">The target pattern list.</param>
    private static void AddRepositoryFile(
        string path,
        string relativeRoot,
        IFileSystem fileSystem,
        List<string> patterns
    ) {
        foreach(var line in ReadPatternLines(path, fileSystem)) {
            var rebased = RewriteRepositoryRule(line, relativeRoot);

            if(rebased is not null) {
                patterns.Add(rebased);
            }
        }
    }

    /// <summary>
    /// Reads and normalizes the meaningful lines of an ignore file.
    /// </summary>
    /// <param name="path">The ignore file path.</param>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <returns>The pattern lines in source order.</returns>
    private static IEnumerable<string> ReadPatternLines(string path, IFileSystem fileSystem) {
        string[] lines;

        try {
            lines = fileSystem.ReadAllLines(path);
        }
        catch(IOException) {
            yield break;
        }
        catch(UnauthorizedAccessException) {
            yield break;
        }

        foreach(var rawLine in lines) {
            var pattern = ParseLine(rawLine);

            if(pattern is not null) {
                yield return pattern;
            }
        }
    }

    /// <summary>
    /// Adds a single ignore file, scoping its rules to <paramref name="baseRelativePath"/>.
    /// </summary>
    /// <param name="path">The ignore file path.</param>
    /// <param name="baseRelativePath">The directory containing the file, relative to the query root.</param>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="patterns">The target pattern list.</param>
    private static void AddFile(
        string path,
        string baseRelativePath,
        IFileSystem fileSystem,
        List<string> patterns
    ) {
        foreach(var line in ReadPatternLines(path, fileSystem)) {
            var scoped = RewriteForBase(line, baseRelativePath);

            if(scoped is not null && IsSupportedRule(scoped)) {
                patterns.Add(scoped);
            }
        }
    }

    /// <summary>
    /// Determines whether a GitIgnore rule can be compiled by the engine.
    /// Ignore files in the wild sometimes contain patterns our stricter validator
    /// rejects; dropping the unsupported line is preferable to failing the whole query.
    /// </summary>
    /// <param name="rule">The root-relative rule.</param>
    /// <returns><see langword="true"/> when the rule compiles.</returns>
    internal static bool IsSupportedRule(string rule) {
        try {
            _ = FileQueryPatternSet.Compile(
                new PatternInput(
                    TypedPatterns: new Dictionary<PatternKind, IEnumerable<string>> {
                        [PatternKind.GitIgnore] = [rule]
                    },
                    InterpretationMode: PatternInterpretationMode.Specific),
                PatternMatchingMode.GitIgnore);

            return true;
        }
        catch(PatternException) {
            return false;
        }
    }

    /// <summary>
    /// Removes comments and insignificant trailing whitespace from a raw ignore-file line.
    /// </summary>
    /// <param name="line">The raw line, without its line ending.</param>
    /// <returns>The pattern, or <see langword="null"/> when the line is blank or a comment.</returns>
    private static string? ParseLine(string line) {
        if(line.Length > 0 && line[0] == '\uFEFF') {
            line = line[1..];
        }

        line = line.TrimEnd('\r');

        if(line.Length == 0 || line[0] == '#') {
            return null;
        }

        var end = line.Length;

        while(end > 0 && line[end - 1] == ' ') {
            var backslashes = 0;

            for(var i = end - 2; i >= 0 && line[i] == '\\'; i--) {
                backslashes++;
            }

            if(backslashes % 2 != 0) {
                break;
            }

            end--;
        }

        return end == 0 ? null : line[..end];
    }

    /// <summary>
    /// Scopes a rule from a nested ignore file to the query root.
    /// </summary>
    /// <param name="pattern">The raw rule.</param>
    /// <param name="baseRelativePath">The directory containing the ignore file, relative to the query root.</param>
    /// <returns>The scoped rule, or <see langword="null"/> when the rule is empty.</returns>
    private static string? RewriteForBase(string pattern, string baseRelativePath) {
        if(baseRelativePath.Length == 0) {
            return pattern;
        }

        var negated = pattern[0] == '!';
        var body = negated ? pattern[1..] : pattern;

        if(body.Length == 0) {
            return null;
        }

        var isDirectoryOnly = body[^1] == '/';
        var wasRootAnchored = body[0] == '/';
        var content = wasRootAnchored ? body[1..] : body;

        if(content.Length == 0) {
            return null;
        }

        var contentWithoutTrailingSlash = isDirectoryOnly ? content[..^1] : content;
        var containsSlash = contentWithoutTrailingSlash.Contains('/', StringComparison.Ordinal);

        var unanchoredSuffix = string.Equals(content, "**", StringComparison.Ordinal)
            ? "**"
            : $"**/{content}";

        var scoped = wasRootAnchored || containsSlash
            ? $"/{baseRelativePath}/{content}"
            : $"/{baseRelativePath}/{unanchoredSuffix}";

        return negated ? $"!{scoped}" : scoped;
    }

    /// <summary>
    /// Determines whether a rule target is a proper ancestor directory of the query root.
    /// </summary>
    /// <param name="candidate">The rule target, without a trailing slash.</param>
    /// <param name="relativeRoot">The query root relative to the repository root.</param>
    /// <param name="comparison">The path comparison mode.</param>
    /// <returns><see langword="true"/> when the rule targets an ancestor of the query root.</returns>
    private static bool IsAncestorRule(
        string candidate,
        string relativeRoot,
        StringComparison comparison
    ) =>
        candidate.Length > 0 &&
        relativeRoot.Length > candidate.Length &&
        relativeRoot.StartsWith(candidate, comparison) &&
        relativeRoot[candidate.Length] == '/';

    /// <summary>
    /// Rebases a repository-root-relative rule onto a query root that may be deeper.
    /// </summary>
    /// <param name="pattern">The repository-relative rule.</param>
    /// <param name="relativeRoot">The query root relative to the repository root.</param>
    /// <returns>The rebased rule, or <see langword="null"/> when it cannot affect the query root.</returns>
    private static string? RewriteRepositoryRule(string pattern, string relativeRoot) {
        if(relativeRoot.Length == 0) {
            return pattern;
        }

        if(!TryParseRepositoryRule(pattern, out var rule)) {
            return null;
        }

        var comparison = OperatingSystem.IsLinux()
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        if(!rule.WasRootAnchored && !rule.ContainsSlash) {
            return RewriteUnanchoredRule(pattern, rule, relativeRoot, comparison);
        }

        if(string.Equals(rule.ContentWithoutTrailingSlash, relativeRoot, comparison)) {
            // The rule targets the query root itself; every entry below it is affected.
            return rule.Negated ? "!/**" : "/**";
        }

        if(IsAncestorRule(rule.ContentWithoutTrailingSlash, relativeRoot, comparison)) {
            // The rule targets an ancestor directory of the query root. Git cannot
            // re-include below an excluded parent, so only a positive rule applies:
            // it excludes the entire query root.
            return rule.Negated ? null : "/**";
        }

        return RebaseRuleContent(rule, relativeRoot, comparison);
    }

    /// <summary>
    /// Rewrites an unanchored single-segment rule for a deeper query root.
    /// </summary>
    /// <param name="pattern">The original rule.</param>
    /// <param name="rule">The parsed rule.</param>
    /// <param name="relativeRoot">The query root relative to the repository root.</param>
    /// <param name="comparison">The path comparison mode.</param>
    /// <returns>The rewritten rule, or <see langword="null"/> when it is a negated ancestor.</returns>
    private static string? RewriteUnanchoredRule(
        string pattern,
        RepositoryRule rule,
        string relativeRoot,
        StringComparison comparison
    ) {
        if(IsAncestorRule(rule.ContentWithoutTrailingSlash, relativeRoot, comparison)) {
            return rule.Negated ? null : "/**";
        }

        // A wildcard directory rule (for example "s*/") can exclude an ancestor directory
        // of the query root even though its text is not a literal prefix of the root path.
        // Negated rules keep their unanchored meaning below the root.
        if(!rule.Negated && MatchesAnyPrefixSegment(rule, relativeRoot, comparison)) {
            return "/**";
        }

        return pattern;
    }

    /// <summary>
    /// Determines whether an unanchored single-segment rule matches any segment of the
    /// repository-relative query root path.
    /// </summary>
    /// <param name="rule">The parsed rule.</param>
    /// <param name="relativeRoot">The query root relative to the repository root.</param>
    /// <param name="comparison">The path comparison mode.</param>
    /// <returns><see langword="true"/> when a prefix segment matches the rule.</returns>
    private static bool MatchesAnyPrefixSegment(RepositoryRule rule, string relativeRoot, StringComparison comparison) {
        var segmentPattern = rule.ContentWithoutTrailingSlash;

        if(!IsWildcardSegment(segmentPattern)) {
            return false;
        }

        return relativeRoot.Split('/')
            .Any(segment => MatchesSegmentPattern(segmentPattern, segment, comparison));
    }

    /// <summary>
    /// Determines whether a path segment contains an unescaped wildcard character
    /// (<c>*</c>, <c>?</c>, or <c>[</c>).
    /// </summary>
    /// <param name="segment">The path segment.</param>
    /// <returns><see langword="true"/> when the segment contains a wildcard.</returns>
    private static bool IsWildcardSegment(string segment) {
        var i = 0;

        while(i < segment.Length) {
            var c = segment[i++];

            if(c == '\\') {
                i++;
                continue;
            }

            if(c is '*' or '?' or '[') {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether a single-segment wildcard pattern matches a literal path segment.
    /// Uses the compiled segment tokens directly: <c>IsMatch</c> on a pattern set answers
    /// the inclusion question (negated by GitIgnore semantics), which is the opposite of
    /// the pattern-match question asked here.
    /// </summary>
    /// <param name="patternSegment">The pattern segment (may contain wildcards).</param>
    /// <param name="pathSegment">The literal path segment.</param>
    /// <param name="comparison">The path comparison mode.</param>
    /// <returns><see langword="true"/> when the pattern matches the segment.</returns>
    private static bool MatchesSegmentPattern(string patternSegment, string pathSegment, StringComparison comparison) {
        try {
            var compiled = CompiledPatternFactory.Compile(PatternKind.GitIgnore, [patternSegment]);

            if(compiled.Count == 0) {
                return false;
            }

            var tokens = compiled[0].Segments[^1];
            var cmp = comparison == StringComparison.OrdinalIgnoreCase
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            return SegmentInstructionMatcher.MatchSegment(pathSegment.AsSpan(), tokens, cmp);
        }
        catch(PatternException) {
            return false;
        }
    }

    /// <summary>
    /// Rebases a root-anchored or multi-segment rule onto the query root by walking the
    /// rule and prefix segment lists together:
    /// literal segments must align exactly, single-segment wildcards consume one prefix
    /// segment when they match it, and a <c>**</c> segment absorbs the remaining prefix
    /// (the rest of the rule then keeps any-depth meaning below the query root).
    /// </summary>
    /// <param name="rule">The parsed rule.</param>
    /// <param name="relativeRoot">The query root relative to the repository root.</param>
    /// <param name="comparison">The path comparison mode.</param>
    /// <returns>The rebased rule, or <see langword="null"/> when it is outside the query root.</returns>
    private static string? RebaseRuleContent(
        RepositoryRule rule,
        string relativeRoot,
        StringComparison comparison
    ) {
        var prefixSegments = relativeRoot.Split('/');
        var ruleSegments = rule.ContentWithoutTrailingSlash.Split('/');
        var prefixIndex = 0;
        var ruleIndex = 0;

        while(prefixIndex < prefixSegments.Length) {
            if(ruleIndex >= ruleSegments.Length) {
                // The rule is exhausted above the query root (equal and literal-ancestor
                // cases are handled by the caller); it cannot affect entries below.
                return null;
            }

            var segment = ruleSegments[ruleIndex];

            if(string.Equals(segment, "**", StringComparison.Ordinal)) {
                // ** absorbs the remaining prefix; the remainder (starting with **)
                // keeps its any-depth meaning below the query root.
                return JoinRemainder(rule, ruleSegments, ruleIndex, anchored: false);
            }

            if(!SegmentMatchesPrefix(segment, prefixSegments[prefixIndex], comparison)) {
                return null;
            }

            prefixIndex++;
            ruleIndex++;
        }

        if(ruleIndex >= ruleSegments.Length) {
            // The rule targets the query root itself (possibly through wildcards).
            return rule.Negated ? "!/**" : "/**";
        }

        return JoinRemainder(rule, ruleSegments, ruleIndex, anchored: true);
    }

    /// <summary>
    /// Determines whether a rule segment matches the corresponding query-root prefix segment,
    /// through wildcard matching for wildcard segments and literal equality otherwise.
    /// </summary>
    /// <param name="segment">The rule segment.</param>
    /// <param name="prefixSegment">The query-root prefix segment.</param>
    /// <param name="comparison">The path comparison mode.</param>
    /// <returns><see langword="true"/> when the segment matches the prefix segment.</returns>
    private static bool SegmentMatchesPrefix(string segment, string prefixSegment, StringComparison comparison) =>
        IsWildcardSegment(segment)
            ? MatchesSegmentPattern(segment, prefixSegment, comparison)
            : string.Equals(segment, prefixSegment, comparison);

    /// <summary>
    /// Joins the unconsumed rule segments back into a rule, restoring negation, the
    /// directory-only marker, and the leading slash for anchored remainders.
    /// </summary>
    /// <param name="rule">The parsed rule.</param>
    /// <param name="ruleSegments">The rule segments.</param>
    /// <param name="fromIndex">The first unconsumed segment index.</param>
    /// <param name="anchored">Whether the remainder is anchored at the query root (leading slash).</param>
    /// <returns>The rebased rule.</returns>
    private static string JoinRemainder(RepositoryRule rule, string[] ruleSegments, int fromIndex, bool anchored) {
        var remainder = string.Join("/", ruleSegments[fromIndex..]);

        if(rule.Content.Length != rule.ContentWithoutTrailingSlash.Length) {
            remainder += "/";
        }

        if(anchored) {
            remainder = $"/{remainder}";
        }

        return rule.Negated ? $"!{remainder}" : remainder;
    }

    /// <summary>
    /// Parses the structural parts of a repository-relative ignore rule.
    /// </summary>
    /// <param name="pattern">The repository-relative rule.</param>
    /// <param name="rule">The parsed rule.</param>
    /// <returns><see langword="true"/> when the rule has a non-empty body.</returns>
    private static bool TryParseRepositoryRule(string pattern, out RepositoryRule rule) {
        rule = default;

        if(pattern.Length == 0) {
            return false;
        }

        var negated = pattern[0] == '!';
        var body = negated ? pattern[1..] : pattern;

        if(body.Length == 0) {
            return false;
        }

        var wasRootAnchored = body[0] == '/';
        var content = wasRootAnchored ? body[1..] : body;
        var contentWithoutTrailingSlash = content.Length > 0 && content[^1] == '/'
            ? content[..^1]
            : content;

        rule = new RepositoryRule(
            negated,
            content,
            wasRootAnchored,
            contentWithoutTrailingSlash,
            contentWithoutTrailingSlash.Contains('/', StringComparison.Ordinal));
        return true;
    }

    /// <summary>
    /// The structural parts of a repository-relative ignore rule.
    /// </summary>
    /// <param name="Negated">Whether the rule starts with <c>!</c>.</param>
    /// <param name="Content">The rule body without the negation and optional leading slash.</param>
    /// <param name="WasRootAnchored">Whether the rule had a leading slash.</param>
    /// <param name="ContentWithoutTrailingSlash">The rule body without a trailing directory slash.</param>
    /// <param name="ContainsSlash">Whether the rule body contains a path separator.</param>
    private readonly record struct RepositoryRule(
        bool Negated,
        string Content,
        bool WasRootAnchored,
        string ContentWithoutTrailingSlash,
        bool ContainsSlash
    );

    /// <summary>
    /// Resolves an optional path against the query root.
    /// </summary>
    /// <param name="path">The configured path.</param>
    /// <param name="queryRoot">The absolute query root.</param>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <returns>The absolute path, or <see langword="null"/> when it cannot be resolved.</returns>
    private static string? ResolvePath(string path, string queryRoot, IFileSystem fileSystem) {
        try {
            return fileSystem.GetFullPath(path, queryRoot);
        }
        catch(ArgumentException) {
            return null;
        }
        catch(NotSupportedException) {
            return null;
        }
    }
}
