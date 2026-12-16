//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.GitIgnore;

/// <summary>
/// The curated directory set excluded by the standard-excludes preset.
/// </summary>
/// <remarks>
/// <para>
/// Every entry is a directory-only GitIgnore rule, so it matches at any depth and prunes
/// whole subtrees. The set is intentionally curated, not exhaustive: version-control
/// metadata, restored dependencies, and well-known build/test output directories. Add
/// project-specific entries with explicit patterns, which always take precedence.
/// </para>
/// </remarks>
internal static class StandardExcludes {
    /// <summary>
    /// Gets the standard directory-only ignore rules in load order.
    /// </summary>
    internal static IReadOnlyList<string> Patterns { get; } = [
        ".git/", // Git metadata (also hard-excluded by the engine; listed for transparency).
        ".hg/", // Mercurial metadata.
        ".svn/", // Subversion metadata.
        "node_modules/", // Restored JavaScript dependencies.
        "bin/", // .NET build output.
        "obj/", // .NET intermediate output.
        "artifacts/", // Build and publish staging.
        "TestResults/", // Test run outputs.
        "packages/", // Restored NuGet packages (legacy layout).
        "dist/", // JavaScript and packaging output.
        "build/", // Generic build output.
        "out/", // Generic build output.
        "target/", // Rust and Java build output.
    ];
}
