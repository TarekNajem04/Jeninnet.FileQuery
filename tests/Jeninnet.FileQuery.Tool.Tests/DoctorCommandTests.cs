//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tool.Tests;

/// <summary>
/// Tests the <c>doctor</c> diagnostics subcommand across healthy and failing trees.
/// </summary>
[TestClass]
public sealed class DoctorCommandTests {
    /// <summary>
    /// A tree with matches reports a healthy verdict and exit code 0.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReportHealthy_WhenQueryMatches() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root);

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("verdict: healthy");
        result.Output.Should().Contain("reason: none");
    }

    /// <summary>
    /// A missing root reports the missing-root reason with the diagnosis exit code.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReportMissingRoot_WhenRootDoesNotExist() {
        using var environment = CreateEnvironment();
        var missing = Path.Combine(environment.Root, "no-such-dir");

        var result = Run("doctor", "--root", missing);

        result.ExitCode.Should().Be(CliApplication.EXIT_DIAGNOSIS);
        result.Output.Should().Contain("reason: missing-root");
    }

    /// <summary>
    /// A malformed pattern reports its position instead of a bare "no results".
    /// </summary>
    [TestMethod]
    public void Run_ShouldReportPosition_WhenPatternIsInvalid() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--gitignore", "[abc");

        result.ExitCode.Should().Be(CliApplication.EXIT_DIAGNOSIS);
        result.Output.Should().Contain("reason: invalid-pattern");
        result.Output.Should().Contain("position");
    }

    /// <summary>
    /// A tree pruned entirely by ignore rules names the ignore cause with a next step.
    /// </summary>
    [TestMethod]
    public void Run_ShouldBlameIgnoreRules_WhenEverythingIsExcluded() {
        using var environment = CreateEnvironment();
        environment.CreateFile(".gitignore", "*\n");

        var result = Run("doctor", "--root", environment.Root, "--ignore-files");

        result.ExitCode.Should().Be(CliApplication.EXIT_DIAGNOSIS);
        result.Output.Should().Contain("reason: zero-matches-ignored");
        result.Output.Should().Contain("ignore-files");
    }

    /// <summary>
    /// A root without files reports the root-empty reason.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReportRootEmpty_WhenTreeHasNoFiles() {
        using var environment = new TestEnvironment();

        var result = Run("doctor", "--root", environment.Root);

        result.ExitCode.Should().Be(CliApplication.EXIT_DIAGNOSIS);
        result.Output.Should().Contain("reason: root-empty");
    }

    /// <summary>
    /// Option validation still applies: ignore-file loading needs GitIgnore semantics.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenDoctorUsesForcedDialect() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--ignore-files", "--dialect", "glob");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
    }

    /// <summary>
    /// Verifies that an unknown flag is rejected instead of becoming a silent pattern.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenDoctorGetsUnknownFlag() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--bogusflag");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("Unrecognized command or argument '--bogusflag'");
    }

    /// <summary>
    /// Verifies that doctor reports a missing profile file instead of ignoring it.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenDoctorConfigIsMissing() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--config", Path.Combine(environment.Root, "no-such-profile.json"));

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("Cannot read --config file");
    }

    /// <summary>
    /// Verifies that doctor honors a valid profile file.
    /// </summary>
    [TestMethod]
    public void Run_ShouldHonorConfig_WhenDoctorGetsValidProfile() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteDoctorProfile(environment, profiles);

        var result = Run("doctor", "--config", profile);

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("verdict: healthy");
    }

    /// <summary>
    /// Writes a minimal profile for the doctor tests.
    /// </summary>
    /// <param name="environment">The test environment that is queried.</param>
    /// <param name="profiles">The test environment that owns the profile file.</param>
    /// <returns>The absolute profile path.</returns>
    private static string WriteDoctorProfile(TestEnvironment environment, TestEnvironment profiles) {
        var escaped = environment.Root.Replace("\\", "\\\\", StringComparison.Ordinal);
        var path = Path.Combine(profiles.Root, "doctor.filequery.json");
        File.WriteAllText(path, $$"""{"root": "{{escaped}}","patterns": ["**", "!**/*.txt"]}""");

        return path;
    }

    /// <summary>
    /// Verifies that doctor accepts the query-side options directly (--safe/--depth).
    /// </summary>
    [TestMethod]
    public void Run_ShouldAcceptSafeAndDepthOptions_WhenDoctorIsRun() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--safe", "--depth", "0");

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("verdict: healthy");
        result.Output.Should().Contain("symlinks=follow-with-cycle-detection");
    }

    /// <summary>
    /// Verifies that execution-mode flags are rejected by doctor instead of diagnosed.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenDoctorGetsCopyTo() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--copy-to", Path.Combine(environment.Root, "out"));

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
    }

    /// <summary>
    /// Verifies that a tripped safety budget is reported as a diagnosis, not a crash.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReportLimitExceeded_WhenMaxEntriesTripsProbe() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--max-entries", "0");

        result.ExitCode.Should().Be(CliApplication.EXIT_DIAGNOSIS);
        result.Output.Should().Contain("reason: limit-exceeded");
        result.Output.Should().Contain("limits: entries=0");
    }

    /// <summary>
    /// Verifies that doctor reports every invalid pattern in one pass.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReportEveryInvalidPattern_WhenSeveralAreMalformed() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--gitignore", "[a-", "--glob", "a\\");

        result.ExitCode.Should().Be(CliApplication.EXIT_DIAGNOSIS);
        result.Output.Should().Contain("reason: invalid-pattern");
        result.Output.Should().Contain("[a-");
        result.Output.Should().Contain("a\\");
        result.Output.Should().Contain("2 patterns are invalid");
    }

    /// <summary>
    /// Verifies that doctor reports ancestor ignore files for a subdirectory query.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReportAncestorIgnoreFiles_WhenQueryingSubdirectory() {
        using var environment = CreateEnvironment();
        Directory.CreateDirectory(Path.Combine(environment.Root, ".git"));
        environment.CreateFile(".gitignore", "*.log\n");

        var result = Run("doctor", "--root", Path.Combine(environment.Root, "sub"), "--ignore-files");

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("ancestor .gitignore files: 1 files");
    }

    /// <summary>
    /// Patterns that match nothing (while the tree has files) name the pattern cause.
    /// </summary>
    [TestMethod]
    public void Run_ShouldBlamePatterns_WhenPatternsMatchNothing() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--patterns", "*.txt");

        result.ExitCode.Should().Be(CliApplication.EXIT_DIAGNOSIS);
        result.Output.Should().Contain("reason: zero-matches-patterns");
    }

    /// <summary>
    /// The standard-excludes preset is surfaced in the ignore-files section.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReportStandardExcludes_WhenPresetIsEnabled() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--standard-excludes");

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("standard-excludes: on");
    }

    /// <summary>
    /// In a linked worktree (.git file), doctor resolves info/exclude through the gitdir pointer.
    /// </summary>
    [TestMethod]
    public void Run_ShouldResolveWorktreeInfoExclude_WhenGitIsAFile() {
        using var environment = CreateEnvironment();
        using var gitHome = new TestEnvironment();
        var gitDirectory = Path.Combine(gitHome.Root, "main.git");
        Directory.CreateDirectory(Path.Combine(gitDirectory, "info"));
        File.WriteAllText(Path.Combine(gitDirectory, "info", "exclude"), "*.log\n!important.log\n");
        File.WriteAllText(
            Path.Combine(environment.Root, ".git"),
            $"gitdir: {gitDirectory}\n");

        var result = Run("doctor", "--root", environment.Root, "--ignore-files");

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("info/exclude: 2 rule lines");
    }

    /// <summary>
    /// The change-baseline options are accepted on the doctor command line.
    /// </summary>
    [TestMethod]
    public void Run_ShouldAcceptChangedSince_WhenPassedToDoctor() {
        using var environment = CreateEnvironment();

        var result = Run("doctor", "--root", environment.Root, "--changed-since", "HEAD~1");

        result.Error.Should().NotContain("Unrecognized");
        result.ExitCode.Should().NotBe(CliApplication.EXIT_USAGE);
    }

    /// <summary>
    /// An unreadable root ignore file is reported explicitly instead of treated as absent.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReportUnreadableRootIgnoreFile() {
        using var environment = CreateEnvironment();
        environment.CreateDirectory(".gitignore");

        var result = Run("doctor", "--root", environment.Root, "--ignore-files");

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("root .gitignore: unreadable");
        result.Output.Should().Contain("warnings:");
        result.Output.Should().Contain("unreadable ignore source(s) were skipped");
    }

    /// <summary>
    /// Rule lines the loader cannot compile are counted in the warnings line.
    /// </summary>
    [TestMethod]
    public void Run_ShouldCountInvalidRules_WhenIgnoreFileHasUnsupportedLines() {
        using var environment = CreateEnvironment();
        environment.CreateFile(".gitignore", "*.log\n**a\n{a,b\n");

        var result = Run("doctor", "--root", environment.Root, "--ignore-files");

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("root .gitignore: 3 rule lines");
        result.Output.Should().Contain("2 invalid rule line(s) were dropped");
    }

    /// <summary>
    /// A directory where a nested ignore file belongs counts as an unreadable source.
    /// </summary>
    [TestMethod]
    public void Run_ShouldCountUnreadableNestedIgnoreFile() {
        using var environment = CreateEnvironment();
        environment.CreateDirectory("sub/.gitignore");

        var result = Run("doctor", "--root", environment.Root, "--ignore-files");

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("warnings:");
        result.Output.Should().Contain("1 unreadable ignore source(s) were skipped");
    }

    /// <summary>
    /// Creates the file tree used by the doctor tests.
    /// </summary>
    /// <returns>The initialized test environment.</returns>
    private static TestEnvironment CreateEnvironment() {
        var environment = new TestEnvironment();
        environment.CreateFiles("a.txt", "sub/keep.txt");

        return environment;
    }

    /// <summary>
    /// Runs the application with captured output streams.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code and captured streams.</returns>
    private static CliResult Run(params string[] args) {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(args, output, error);

        return new CliResult(exitCode, output.ToString(), error.ToString());
    }

    /// <summary>
    /// Captures the result of a command-line invocation.
    /// </summary>
    /// <param name="ExitCode">The process exit code.</param>
    /// <param name="Output">The captured standard output.</param>
    /// <param name="Error">The captured standard error.</param>
    private sealed record CliResult(int ExitCode, string Output, string Error);

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;
}
