//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.GitIgnore;

/// <summary>
/// End-to-end tests for repository-aware queries rooted at the enclosing Git repository.
/// </summary>
[TestClass]
public sealed class FromRepositoryTests {
    /// <summary>
    /// Starting in a nested directory roots the query at the repository and applies the
    /// repository ignore files.
    /// </summary>
    [TestMethod]
    public void FromRepository_RootsQueryAtRepository_WhenStartedInSubdirectory() {
        using var environment = CreateRepository();
        var start = Path.Combine(environment.Root, "sub", "deep");

        string[] files = QueryFromRepository(start, environment.Root);

        files.Should().Equal("a.txt", "sub/deep/nested.txt");
    }

    /// <summary>
    /// The <see cref="FileQuery.FromRepository"/> entry point behaves like the builder.
    /// </summary>
    [TestMethod]
    public void FileQueryFromRepository_MatchesBuilder() {
        using var environment = CreateRepository();
        var start = Path.Combine(environment.Root, "sub");

        string[] files = [.. FileQuery.FromRepository(start)
            .Execute(TestContext.CancellationToken)
            .Select(path => Relative(environment.Root, path))
            .Where(static path => !IsMetadata(path))
            .OrderBy(static path => path, StringComparer.Ordinal)];

        files.Should().Equal("a.txt", "sub/deep/nested.txt");
    }

    /// <summary>
    /// A directory outside any repository is reported instead of queried.
    /// </summary>
    [TestMethod]
    public void FromRepository_Throws_WhenNotInsideRepository() {
        using var environment = new TestEnvironment();
        environment.CreateFile("a.txt", "plain");

        FluentActions.Invoking(() => FileQueryBuilder.FromRepository(environment.Root))
            .Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// A linked worktree <c>.git</c> file is followed to its Git directory.
    /// </summary>
    [TestMethod]
    public void FromRepository_SupportsWorktreePointer() {
        using var environment = new TestEnvironment();
        environment.CreateFile(".gitignore", "*.log\n");
        environment.CreateFiles("a.txt", "sub/drop.log", "sub/keep.txt");
        var gitDirectory = Path.Combine(environment.Root, "real-git");
        Directory.CreateDirectory(gitDirectory);
        environment.CreateFile(".git", $"gitdir: {gitDirectory}\n");

        string[] files = QueryFromRepository(Path.Combine(environment.Root, "sub"), environment.Root);

        files.Should().Equal("a.txt", "sub/keep.txt");
    }

    /// <summary>
    /// <c>core.excludesFile</c> from the repository config is honored when auto-detection is on.
    /// </summary>
    [TestMethod]
    public void AutoDetect_LoadsCoreExcludesFile() {
        using var environment = CreateRepository();
        using var global = new TestEnvironment();
        global.CreateFile("global-ignore", "*.tmp\n");
        environment.CreateFile(".git/config", $"[core]\n\texcludesFile = {global.Abs("global-ignore")}\n");
        environment.CreateFiles("scratch.tmp", "sub/nested.tmp");

        string[] files = QueryRepositoryRoot(environment);

        files.Should().Equal("a.txt", "sub/deep/nested.txt");
    }

    /// <summary>
    /// An explicit global excludes path wins over auto-detection.
    /// </summary>
    [TestMethod]
    public void ExplicitGlobalExcludes_WinsOverAutoDetect() {
        using var environment = CreateRepository();
        using var global = new TestEnvironment();
        global.CreateFile("from-config", "*.tmp\n");
        global.CreateFile("explicit", "*.log\n");
        environment.CreateFile(".git/config", $"[core]\n\texcludesFile = {global.Abs("from-config")}\n");
        environment.CreateFiles("scratch.tmp", "note.log");

        string[] files = [.. FileQuery.From(environment.Root)
            .UseGitIgnoreFiles(new GitIgnoreOptions {
                GlobalExcludesFile = global.Abs("explicit"),
                AutoDetectGlobalExcludes = true
            })
            .Execute(TestContext.CancellationToken)
            .Select(path => Relative(environment.Root, path))
            .Where(static path => !IsMetadata(path))
            .OrderBy(static path => path, StringComparer.Ordinal)];

        files.Should().Equal("a.txt", "scratch.tmp", "sub/deep/nested.txt");
    }

    /// <summary>
    /// Without opt-in, a configured global excludes file is ignored (previous behavior).
    /// </summary>
    [TestMethod]
    public void AutoDetect_OffByDefault() {
        using var environment = CreateRepository();
        using var global = new TestEnvironment();
        global.CreateFile("global-ignore", "*.tmp\n");
        environment.CreateFile(".git/config", $"[core]\n\texcludesFile = {global.Abs("global-ignore")}\n");
        environment.CreateFile("scratch.tmp", "visible");

        string[] files = QueryFiles(environment);

        files.Should().Contain("scratch.tmp");
    }

    /// <summary>
    /// Creates a repository tree with a root ignore file and a nested directory.
    /// </summary>
    /// <returns>The initialized test environment.</returns>
    private static TestEnvironment CreateRepository() {
        var environment = new TestEnvironment();
        Directory.CreateDirectory(Path.Combine(environment.Root, ".git"));
        environment.CreateFile(".gitignore", "*.log\n");
        environment.CreateFiles("a.txt", "drop.log", "sub/deep/nested.txt");

        return environment;
    }

    /// <summary>
    /// Runs a repository-aware query and returns sorted repo-relative paths without metadata.
    /// </summary>
    /// <param name="startDirectory">A directory inside the repository to start from.</param>
    /// <param name="repositoryRoot">The expected repository root used for relative paths.</param>
    /// <returns>The sorted relative paths.</returns>
    private static string[] QueryFromRepository(string startDirectory, string repositoryRoot) =>
        [.. FileQueryBuilder.FromRepository(startDirectory)
            .Execute()
            .Select(path => Relative(repositoryRoot, path))
            .Where(static path => !IsMetadata(path))
            .OrderBy(static path => path, StringComparer.Ordinal)];

    /// <summary>
    /// Runs a repository-aware query rooted at the environment root.
    /// </summary>
    /// <param name="environment">The test environment that owns the repository.</param>
    /// <returns>The sorted relative paths.</returns>
    private static string[] QueryRepositoryRoot(TestEnvironment environment) =>
        QueryFromRepository(environment.Root, environment.Root);

    /// <summary>
    /// Runs a plain ignore-aware query at the environment root for default-behavior tests.
    /// </summary>
    /// <param name="environment">The test environment that owns the files.</param>
    /// <returns>The sorted relative paths.</returns>
    private string[] QueryFiles(TestEnvironment environment) =>
        [.. FileQuery.From(environment.Root)
            .UseGitIgnoreFiles()
            .Execute(TestContext.CancellationToken)
            .Select(path => Relative(environment.Root, path))
            .Where(static path => !IsMetadata(path))
            .OrderBy(static path => path, StringComparer.Ordinal)];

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
        path.StartsWith(".git/", StringComparison.Ordinal) ||
        string.Equals(path, ".gitignore", StringComparison.Ordinal) ||
        path.EndsWith("/.gitignore", StringComparison.Ordinal) ||
        string.Equals(path, ".git/config", StringComparison.Ordinal);

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;
}
