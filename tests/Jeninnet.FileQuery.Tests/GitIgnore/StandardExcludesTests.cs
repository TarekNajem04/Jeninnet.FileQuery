//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.GitIgnore;

/// <summary>
/// Tests the standard-excludes preset: one call excludes well-known junk directories with
/// the lowest precedence, so explicit patterns always win.
/// </summary>
[TestClass]
public sealed class StandardExcludesTests {
    /// <summary>
    /// One file per preset directory, all below the environment root.
    /// </summary>
    private static readonly string[] _junkFiles = [
        ".git/HEAD",
        ".hg/requires",
        ".svn/entries",
        "node_modules/pkg/index.js",
        "sub/node_modules/nested.js",
        "bin/app.dll",
        "obj/app.dll",
        "artifacts/out.zip",
        "TestResults/run.trx",
        "packages/lib.nupkg",
        "dist/bundle.js",
        "build/output.bin",
        "out/result.txt",
        "target/debug/app",
    ];

    /// <summary>
    /// Without the preset, junk directories are matched like any other files.
    /// </summary>
    [TestMethod]
    public void WithoutPreset_JunkDirectoriesAreMatched() {
        using var environment = CreateJunkEnvironment();

        var files = QueryFiles(environment, withPreset: false);

        files.Should().Contain("bin/app.dll");
        files.Should().Contain("node_modules/pkg/index.js");
    }

    /// <summary>
    /// One call excludes every preset directory at every depth.
    /// </summary>
    [TestMethod]
    public void WithStandardExcludes_ExcludesAllPresetDirectories() {
        using var environment = CreateJunkEnvironment();

        var files = QueryFiles(environment, withPreset: true);

        files.Should().Equal("a.txt");
    }

    /// <summary>
    /// An explicit negation re-includes a file below a preset directory.
    /// </summary>
    [TestMethod]
    public void ExplicitNegation_OverridesPreset() {
        using var environment = CreateJunkEnvironment();

        string[] files = [.. FileQuery.From(environment.Root)
            .Where(PatternKind.GitIgnore, ["!node_modules/keep.txt"])
            .WithStandardExcludes()
            .Execute(TestContext.CancellationToken)
            .Select(path => Relative(environment.Root, path))
            .Where(static path => !IsMetadata(path))
            .OrderBy(static path => path, StringComparer.Ordinal)];

        files.Should().Equal("a.txt", "node_modules/keep.txt");
    }

    /// <summary>
    /// The preset composes with explicit ignore-file settings, which are preserved.
    /// </summary>
    [TestMethod]
    public void WithStandardExcludes_PreservesExplicitIgnoreSettings() {
        using var environment = CreateJunkEnvironment();
        environment.CreateFile(".gitignore", "*.log\n");
        environment.CreateFile("note.log", "ignored by file");

        string[] files = [.. FileQuery.From(environment.Root)
            .UseGitIgnoreFiles(new GitIgnoreOptions { IncludeNestedFiles = false })
            .WithStandardExcludes()
            .Execute(TestContext.CancellationToken)
            .Select(path => Relative(environment.Root, path))
            .Where(static path => !IsMetadata(path))
            .OrderBy(static path => path, StringComparer.Ordinal)];

        files.Should().Equal(".gitignore", "a.txt");
    }

    /// <summary>
    /// The preset without any ignore-file call still loads (it implies loading).
    /// </summary>
    [TestMethod]
    public void WithStandardExcludes_ImpliesLoadingWithoutUseGitIgnoreFiles() {
        using var environment = CreateJunkEnvironment();

        var query = FileQuery.From(environment.Root).WithStandardExcludes().Build();

        query.Options.GitIgnoreFiles.Should().NotBeNull();
        query.Options.GitIgnoreFiles!.IncludeStandardExcludes.Should().BeTrue();
    }

    /// <summary>
    /// Creates a tree with a file in every preset directory plus keeper files.
    /// </summary>
    /// <returns>The initialized test environment.</returns>
    private static TestEnvironment CreateJunkEnvironment() {
        var environment = new TestEnvironment();
        environment.CreateFiles(["a.txt", "node_modules/keep.txt", .. _junkFiles]);

        return environment;
    }

    /// <summary>
    /// Runs a query with or without the preset and returns sorted relative paths.
    /// </summary>
    /// <param name="environment">The test environment.</param>
    /// <param name="withPreset">Whether to apply the preset.</param>
    /// <returns>The sorted relative paths.</returns>
    private string[] QueryFiles(TestEnvironment environment, bool withPreset) {
        var builder = FileQuery.From(environment.Root);

        if(withPreset) {
            builder.WithStandardExcludes();
        }

        return [.. builder
            .Execute(TestContext.CancellationToken)
            .Select(path => Relative(environment.Root, path))
            .Where(static path => !IsMetadata(path))
            .OrderBy(static path => path, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Computes the forward-slash relative path of a result.
    /// </summary>
    /// <param name="root">The root the path is relative to.</param>
    /// <param name="path">The absolute result path.</param>
    /// <returns>The relative path.</returns>
    private static string Relative(string root, string path) =>
        Path.GetRelativePath(root, path).Replace('\\', '/');

    /// <summary>
    /// Determines whether a relative path is Git metadata rather than a real result.
    /// </summary>
    /// <param name="path">The repo-relative path.</param>
    /// <returns><see langword="true"/> when the path is Git metadata.</returns>
    private static bool IsMetadata(string path) =>
        string.Equals(path, ".git", StringComparison.Ordinal) ||
        path.StartsWith(".git/", StringComparison.Ordinal);

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;
}
