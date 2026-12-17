//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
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

        var files = QueryFromRepository(start, environment.Root);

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

        var files = QueryFromRepository(Path.Combine(environment.Root, "sub"), environment.Root);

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

        var files = QueryRepositoryRoot(environment);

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

        var files = QueryFiles(environment);

        files.Should().Contain("scratch.tmp");
    }

    /// <summary>
    /// <see cref="GitRepository.TryFindRoot"/> rejects null and whitespace start directories.
    /// </summary>
    [TestMethod]
    public void TryFindRoot_RejectsNullAndWhitespace() {
        FluentActions.Invoking(() => GitRepository.TryFindRoot(null!))
            .Should().ThrowExactly<ArgumentNullException>();
        FluentActions.Invoking(() => GitRepository.TryFindRoot("   "))
            .Should().ThrowExactly<ArgumentException>();
    }

    /// <summary>
    /// A relative worktree <c>gitdir:</c> target resolves against the working-tree root.
    /// </summary>
    [TestMethod]
    public void FromRepository_SupportsRelativeWorktreePointer() {
        using var environment = new TestEnvironment();
        environment.CreateFile(".gitignore", "*.log\n");
        environment.CreateFiles("a.txt", "sub/drop.log", "sub/keep.txt");
        Directory.CreateDirectory(Path.Combine(environment.Root, "real-git"));
        environment.CreateFile(".git", "gitdir: real-git\n");

        var files = QueryFromRepository(Path.Combine(environment.Root, "sub"), environment.Root);

        files.Should().Equal("a.txt", "sub/keep.txt");
    }

    /// <summary>
    /// A malformed worktree pointer does not stop discovery from continuing upward.
    /// </summary>
    [TestMethod]
    public void FromRepository_MalformedPointer_ContinuesUpward() {
        using var environment = CreateRepository();
        environment.CreateFile("sub/.git", "not-a-pointer\n");
        environment.CreateFile("sub/inner.txt", "inner");

        var files = QueryFromRepository(Path.Combine(environment.Root, "sub"), environment.Root);

        files.Should().Equal("a.txt", "sub/deep/nested.txt", "sub/inner.txt");
    }

    /// <summary>
    /// A quoted <c>core.excludesFile</c> value is unquoted before loading.
    /// </summary>
    [TestMethod]
    public void AutoDetect_LoadsQuotedCoreExcludesFile() {
        using var environment = CreateRepository();
        using var global = new TestEnvironment();
        global.CreateFile("global-ignore", "*.tmp\n");
        environment.CreateFile(".git/config", $"[core]\n\texcludesFile = \"{global.Abs("global-ignore")}\"\n");
        environment.CreateFiles("scratch.tmp", "sub/nested.tmp");

        var files = QueryRepositoryRoot(environment);

        files.Should().Equal("a.txt", "sub/deep/nested.txt");
    }

    /// <summary>
    /// A configured-but-missing global excludes file falls through without failing the query.
    /// </summary>
    [TestMethod]
    public void AutoDetect_MissingConfiguredFile_FallsThrough() {
        using var environment = CreateRepository();
        using var global = new TestEnvironment();
        environment.CreateFile(".git/config", $"[core]\n\texcludesFile = {global.Abs("no-such-file")}\n");
        environment.CreateFile("scratch.tmp", "visible");

        var files = QueryRepositoryRoot(environment);

        files.Should().Contain("scratch.tmp");
        files.Should().Contain("a.txt");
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
        path.EndsWith("/.git", StringComparison.Ordinal) ||
        string.Equals(path, ".gitignore", StringComparison.Ordinal) ||
        path.EndsWith("/.gitignore", StringComparison.Ordinal) ||
        string.Equals(path, ".git/config", StringComparison.Ordinal);

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;
}
