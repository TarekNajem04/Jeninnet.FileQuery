//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.CommandLine;
using Jeninnet.FileQuery.Enums;

namespace Jeninnet.FileQuery.Tool.Tests;

/// <summary>
/// Tests the reusable JSON query profiles loaded by <c>--config</c>.
/// </summary>
[TestClass]
public sealed class QueryProfileTests {
    /// <summary>
    /// A profile reproducing command-line flags produces identical output.
    /// </summary>
    [TestMethod]
    public void Run_ShouldMatchCliFlags_WhenProfileReproducesThem() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"root": "__ROOT__","patterns": ["**;!*.cs"],"ignoreFiles": true}""");

        var fromFlags = Run("--root", environment.Root, "--ignore-files", "**;!*.cs");
        var fromProfile = Run("--config", profile);

        fromProfile.ExitCode.Should().Be(0);
        fromProfile.Output.Should().Be(fromFlags.Output);
        SplitLines(fromProfile.Output).Should().BeEquivalentTo(
            Path.Combine(environment.Root, "src", "c.cs"),
            Path.Combine(environment.Root, "src", "nested", "d.cs"));
    }

    /// <summary>
    /// An explicit command-line flag wins over a profile value.
    /// </summary>
    [TestMethod]
    public void Request_ShouldPreferCliFlag_OverProfile() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"root": "__ROOT__","depth": 5}""");

        var cliWins = ParseRequest("--config", profile, "--depth", "0");
        var profileApplies = ParseRequest("--config", profile);

        cliWins.MaxRecursionDepth.Should().Be(0);
        profileApplies.MaxRecursionDepth.Should().Be(5);
    }

    /// <summary>
    /// A profile-only run honors depth and ignore settings from the file.
    /// </summary>
    [TestMethod]
    public void Run_ShouldHonorProfileDepth_WhenNoCliOverride() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"root": "__ROOT__","patterns": ["!**"],"depth": 0}""");

        var result = Run("--config", profile);

        result.ExitCode.Should().Be(0);
        SplitLines(result.Output).Should().BeEquivalentTo(Path.Combine(environment.Root, "a.txt"), Path.Combine(environment.Root, "b.log"));
    }

    /// <summary>
    /// Malformed JSON fails with a usage error naming the problem.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenProfileIsMalformed() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"root": "__ROOT__", "patterns": [}""");

        var result = Run("--config", profile);

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("Invalid --config");
    }

    /// <summary>
    /// Unknown keys fail instead of hiding typos.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenProfileHasUnknownKey() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"root": "__ROOT__","bogusOption": true}""");

        var result = Run("--config", profile);

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("bogusOption");
    }

    /// <summary>
    /// A missing profile file fails with a usage error.
    /// </summary>
    [TestMethod]
    public void Run_ShouldReturnUsageError_WhenProfileIsMissing() {
        using var environment = CreateEnvironment();

        var result = Run("--config", Path.Combine(environment.Root, "no-such-profile.json"));

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("--config");
    }

    /// <summary>
    /// Executes the documented minimal example.
    /// </summary>
    [TestMethod]
    public void Run_ShouldExecuteDocumentedMinimalExample() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"root": "__ROOT__","patterns": ["**", "!**/*.cs"],"ignoreFiles": true}""");

        var result = Run("--config", profile);

        result.ExitCode.Should().Be(0);
        SplitLines(result.Output).Should().BeEquivalentTo(Path.Combine(environment.Root, "src", "c.cs"), Path.Combine(environment.Root, "src", "nested", "d.cs"));
    }

    /// <summary>
    /// Executes the documented kitchen-sink example.
    /// </summary>
    [TestMethod]
    public void Run_ShouldExecuteDocumentedKitchenSinkExample() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """
            {
              // Whole-repo C# inventory, junk excluded.
              "root": "__ROOT__",
              "patterns": ["**", "!**/*.cs"],
              "dialect": "hybrid",
              "depth": 5,
              "ignoreCase": false,
              "symlinks": "ignore",
              "relative": true,
              "ignoreFiles": true,
              "standardExcludes": true,
              "safe": true,
              "count": false,
              "jsonOutput": false,
            }
            """);

        var result = Run("--config", profile);

        result.ExitCode.Should().Be(0);
        SplitLines(result.Output).Should().BeEquivalentTo(Path.Combine("src", "c.cs"), Path.Combine("src", "nested", "d.cs"));
    }

    /// <summary>
    /// Profile-supplied limits and export settings reach the request.
    /// </summary>
    [TestMethod]
    public void Request_ShouldMapProfileLimitsAndCopySettings() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"root": "__ROOT__","patterns": ["!**"],"maxEntries": 7,"copyTo": "__ROOT__/out","preserveTimestamps": true}""");

        var request = ParseRequest("--config", profile);

        request.Limits.Should().NotBeNull();
        request.Limits!.MaxEntries.Should().Be(7);
        request.CopyTo.Should().NotBeNull();
        request.PreserveTimestamps.Should().BeTrue();
    }

    /// <summary>
    /// A profile-supplied output mode conflicts with a CLI mode exactly like CLI-vs-CLI.
    /// </summary>
    [TestMethod]
    public void Run_ShouldRejectProfileCountWithCliExplain() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"root": "__ROOT__","count": true}""");

        var result = Run("--config", profile, "--explain");

        result.ExitCode.Should().Be(CliApplication.EXIT_USAGE);
        result.Error.Should().Contain("--explain cannot be combined with --count");
    }

    /// <summary>
    /// An explicit profile <c>symlinks</c> value wins over profile <c>safe</c>, like the CLI pair.
    /// </summary>
    [TestMethod]
    public void Request_ShouldLetProfileSymlinksWinOverSafe() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"root": "__ROOT__","safe": true,"symlinks": "ignore"}""");

        var request = ParseRequest("--config", profile);

        request.SymlinkPolicy.Should().Be(SymlinkPolicy.Ignore);
    }

    /// <summary>
    /// Profile property names are case-insensitive.
    /// </summary>
    [TestMethod]
    public void Request_ShouldAcceptCaseInsensitiveProfileKeys() {
        using var environment = CreateEnvironment();
        using var profiles = new TestEnvironment();
        var profile = WriteProfile(environment, profiles, """{"ROOT": "__ROOT__","MAXENTRIES": 3}""");

        var request = ParseRequest("--config", profile);

        request.Limits.Should().NotBeNull();
        request.Limits!.MaxEntries.Should().Be(3);
    }

    /// <summary>
    /// Creates the file tree used by the profile tests.
    /// </summary>
    /// <returns>The initialized test environment.</returns>
    private static TestEnvironment CreateEnvironment() {
        var environment = new TestEnvironment();
        environment.CreateFiles("a.txt", "b.log", "src/c.cs", "src/nested/d.cs", "bin/e.txt");

        return environment;
    }

    /// <summary>
    /// Writes a profile file with the environment root substituted.
    /// The profile lives outside the queried tree so it never appears in results.
    /// </summary>
    /// <param name="environment">The test environment that is queried.</param>
    /// <param name="profiles">The test environment that owns the profile file.</param>
    /// <param name="template">The JSON template with a __ROOT__ placeholder.</param>
    /// <returns>The absolute profile path.</returns>
    private static string WriteProfile(TestEnvironment environment, TestEnvironment profiles, string template) {
        var escaped = environment.Root.Replace("\\", "\\\\", StringComparison.Ordinal);
        var path = Path.Combine(profiles.Root, "query.filequery.json");
        File.WriteAllText(path, template.Replace("__ROOT__", escaped, StringComparison.Ordinal));

        return path;
    }

    /// <summary>
    /// Parses a request without running a query.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The validated query request.</returns>
    private static QueryRequest ParseRequest(params string[] args) {
        var options = new ToolOptions();
        var command = new RootCommand();

        foreach(var option in options.GetCommandOptions()) {
            command.Add(option);
        }

        var parseResult = command.Parse(args);
        QueryRequest.TryCreate(parseResult, options, out var request, out _).Should().BeTrue();

        return request!;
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
    /// Splits captured output into trimmed lines.
    /// </summary>
    /// <param name="output">The captured standard output.</param>
    /// <returns>The individual lines.</returns>
    private static List<string> SplitLines(string output) =>
        [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(static line => line.TrimEnd('\r'))];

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
