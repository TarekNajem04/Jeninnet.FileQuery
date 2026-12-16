//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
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
