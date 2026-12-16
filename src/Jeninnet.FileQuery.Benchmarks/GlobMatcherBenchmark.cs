//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Benchmarks;

/*
 * ==========================================================
 * Purpose:
 *  Evaluate performance of Glob rule evaluation.
 *  ==========================================================
 */

/// <summary>
/// Measures the performance of the Glob matcher.
/// </summary>
[MemoryDiagnoser]
public class GlobMatcherBenchmark {
    private GlobInstructionMatcher _matcher = default!;
    private ICompiledPatternSet _patterns = default!;
    private ICompiledPatternSet _hostilePatterns = default!;
    private readonly string _path = "src/core/filequeryengine.cs";
    private readonly string _hostileNoMatch = new string('a', 200);
    private readonly string _hostileMatch = new string('a', 200) + "b";

    /// <summary>
    /// Sets up the benchmark environment.
    /// </summary>
    [GlobalSetup]
    public void Setup() {
        _matcher = CreateMatcher();
        _patterns = Compile(
            patterns: [
                    "**/*.cs"
                ]
            );
        // Pathological for naive recursive backtracking (six stars, long non-matching run).
        _hostilePatterns = Compile(
            patterns: [
                    "*a*a*a*a*a*a*b"
                ]
            );
    }

    /// <summary>
    /// Measures the performance of the Glob matcher.
    /// </summary>
    /// <returns>True if the path matches the patterns, false otherwise.</returns>
    [Benchmark]
    public bool Match() {
        var matchOutcome = _matcher.Match(_patterns, CreateFileContext(path: _path));

        return matchOutcome is MatchOutcome.Include;
    }

    /// <summary>
    /// Measures the pathological no-match case (six stars against 200 non-matching characters).
    /// </summary>
    /// <returns>True if the path matches the patterns, false otherwise.</returns>
    [Benchmark]
    public bool MatchHostileNoMatch() {
        var matchOutcome = _matcher.Match(_hostilePatterns, CreateFileContext(path: _hostileNoMatch));

        return matchOutcome is MatchOutcome.Include;
    }

    /// <summary>
    /// Measures the pathological matching case (the same run of characters plus the terminator).
    /// </summary>
    /// <returns>True if the path matches the patterns, false otherwise.</returns>
    [Benchmark]
    public bool MatchHostileMatch() {
        var matchOutcome = _matcher.Match(_hostilePatterns, CreateFileContext(path: _hostileMatch));

        return matchOutcome is MatchOutcome.Include;
    }

    private static GlobInstructionMatcher CreateMatcher() => new();

    private static ICompiledPatternSet Compile(IEnumerable<string> patterns) => CompiledPatternFactory.Compile(PatternKind.Glob, patterns);

    private static PathMatchContext CreateFileContext(ReadOnlySpan<char> path, CaseSensitivity caseSensitivity = CaseSensitivity.Sensitive) => new(path, PathKind.File, caseSensitivity);
}
