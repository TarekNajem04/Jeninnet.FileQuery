//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tool.Tests;

/// <summary>
/// Shared command-line test host: runs the application with captured output streams.
/// </summary>
internal static class CliTestHost {
    /// <summary>
    /// Runs the application with captured output streams.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code and captured streams.</returns>
    public static CliResult Run(params string[] args) {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(args, output, error);

        return new CliResult(exitCode, output.ToString(), error.ToString());
    }
}

/// <summary>
/// Captures the result of a command-line invocation.
/// </summary>
/// <param name="ExitCode">The process exit code.</param>
/// <param name="Output">The captured standard output.</param>
/// <param name="Error">The captured standard error.</param>
internal sealed record CliResult(int ExitCode, string Output, string Error);
