//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Shared;

/// <summary>
/// The single structural corpus shared by the analyzer tests and the Tooling tests.
/// </summary>
/// <remarks>
/// Both <c>PatternLiteralValidator</c> (Roslyn analyzer, netstandard2.0 copy) and the core
/// <c>PatternValidator</c> (surfaced through <c>PatternInspector.Validate</c>) must agree on
/// every vector here; any drift between the two implementations fails both test suites.
/// </remarks>
public static class StructuralPatternCorpus {
    /// <summary>
    /// Gets the corpus vectors as (pattern, expected-valid) pairs.
    /// </summary>
    public static IReadOnlyList<(string Pattern, bool IsValid)> Vectors { get; } =
    [
        // Structurally valid patterns.
        ("", true),
        ("*.cs", true),
        ("**/*.txt", true),
        ("!bin/**", true),
        ("[abc].txt", true),
        ("[a-z].txt", true),
        ("[!a-c].txt", true),
        ("[[:digit:]].txt", true),
        ("[a[:upper:]].txt", true),
        ("src/[a-z]/file?.cs", true),
        ("a{1,2}.txt", true),
        ("{a,b}.txt", true),
        (@"\[escaped\].txt", true),
        ("a\\\\", true),
        ("[{].txt", true),
        ("r:^a}$", true),
        ("r:[abc", true),
        (@"r:trailing\", true),

        // Structurally malformed patterns.
        (@"a\", false),
        ("[abc", false),
        ("[]", false),
        ("[[a-z]]", false),
        ("[a-]", false),
        ("[-z]", false),
        ("[--]", false),
        ("{a,b", false),
        ("a}b", false),
        ("a{b}}c", false),
        ("[a-", false),
        ("src/[a-].txt", false),
    ];

    /// <summary>
    /// Gets just the pattern texts, in corpus order.
    /// </summary>
    public static string[] Patterns => [.. Vectors.Select(static vector => vector.Pattern)];
}
