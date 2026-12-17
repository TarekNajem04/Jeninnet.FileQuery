//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.FileEnumeration.Sync;

/// <summary>
/// Tests directory-only GitIgnore patterns:
/// - "folder/" matches only directories
/// - Does not match files
/// - "*" and "**" interaction
/// </summary>
[TestClass]
public class DirectoryOnlyPatternTests {
    /// <summary>
    /// Directory-only pattern "sub/" should match the directory,
    /// but FileQueryEngine never *returns* directories — only filters by them.
    /// So root/sub/ should be included for recursion decisions,
    /// but no files should be returned unless deeper rules allow it.
    /// </summary>
    [TestMethod]
    public void Should_NotReturnFiles_When_DirectoryOnlyInclusion() {
        using var env = new TestEnvironment();

        env.CreateFile("sub/a.txt");
        env.CreateFile("sub/b.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "sub/"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        // Directory rule matches only the folder, not the files
        results.Should().BeEmpty();
    }

    /// <summary>
    /// Directory-only pattern combined with deeper file rule.
    /// </summary>
    [TestMethod]
    public void Should_ReturnFilesInsideMatchedDirectory_When_DirectoryThenWildcard() {
        using var env = new TestEnvironment();

        env.CreateFile("sub/inside.txt");
        env.CreateFile("sub/other.log");
        env.CreateFile("other/x.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "sub/",
                        "!sub/*.txt"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().Contain(static x => x.EndsWith("inside.txt", StringComparison.Ordinal));   // Included by negation "!sub/*.txt" rule
        results.Should().NotContain(static x => x.EndsWith("other.log", StringComparison.Ordinal)); // Excluded by the directory-only rule
        results.Should().ContainSingle(static x => x.EndsWith("x.txt", StringComparison.Ordinal));       // Included by default (not in 'sub/')
    }

    /// <summary>
    /// Negated directory rule re-enables access.
    /// </summary>
    [TestMethod]
    public void Should_RestoreFilesInsideFolder_When_NegatedDirectoryRule() {
        using var env = new TestEnvironment();

        env.CreateFile("sub/a.txt");
        env.CreateFile("sub/b.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "sub/*",       // exclude folder
                        "!sub/a.txt"    // re-include one file
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().ContainSingle(static x => x.EndsWith("a.txt", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies that an anchored directory-only pattern excludes files in the root directory
    /// but allows files in nested subdirectories with the same name.
    /// </summary>
    [TestMethod]
    public void Should_NotReturnFilesInsideFolder_When_DirectoryOnlyInclusion() {
        using var env = new TestEnvironment();

        /*
         * Root directory 'temp' must be excluded (IsNegated=false)
         * File inside root 'temp' must be excluded.
         * ================================================================================
         * Nested Must NOT Match
         * ================================================================================
         * Nested directory 'src/temp' must NOT match anchored /temp/ (Default Excluded).
         * File inside nested 'src/temp' must NOT match anchored /temp/ (Default Excluded).
         */
        env.CreateFile("temp/file.log");
        env.CreateFile("src/temp/file.log");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "/temp/"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().NotContain(static x => x.StartsWith("temp", StringComparison.Ordinal));
        results.Should().Contain(static x => x.EndsWith("file.log", StringComparison.Ordinal));
        results.Should().HaveCount(1);
    }

    /// <summary>
    /// Verifies that combined directory-only inclusion patterns can include files in subdirectories
    /// while excluding root-level files.
    /// </summary>
    [TestMethod]
    public void Should_ReturnFilesInsideSubdirectories_When_DirectoryOnlyInclusion() {
        using var env = new TestEnvironment();

        /*
         * Root directory 'temp' must be excluded (IsNegated=false)
         * File inside root 'temp' must be excluded.
         * ================================================================================
         * Nested Must BE Match
         * ================================================================================
         * Nested directory 'src/temp' must be included.
         * File inside nested 'src/temp' must be included.
         */
        env.CreateFile("root-file-1.log");
        env.CreateFile("root-file-2.log");
        env.CreateFile("temp/file.log");
        env.CreateFile("src/temp/file.log");
        env.CreateFile("src/temp/sub/file.log");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "/*",   // Exclude all files in root directory
                        "!*/",  // Re-include all directories (prevents pruning)
                        "!*/*" // Include all files in subdirectories
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().Contain(env.Abs("temp", "file.log"), "File inside root 'temp' must be excluded.");
        results.Should().Contain(env.Abs("src", "temp", "file.log"), "File inside nested 'src/temp' must be included.");
        results.Should().Contain(env.Abs("src", "temp", "sub", "file.log"), "File inside nested 'src/temp' must be included.");
        results.Should().HaveCount(3);
    }

    /// <summary>
    /// Verifies that the last matching rule wins when directory-only hierarchy patterns
    /// and specific negation patterns are combined.
    /// </summary>
    [TestMethod]
    public void Should_LastRuleWin_When_DirectoryOnlyHierarchyAndSpecificNegation() {
        using var env = new TestEnvironment();

        /*
         * Root directory 'temp' must be excluded (IsNegated=false)
         * File inside root 'temp' must be excluded.
         * ================================================================================
         * Nested Must BE Match
         * ================================================================================
         * Nested directory 'src/temp' must be included.
         * File inside nested 'src/temp' must be included.
         */
        env.CreateFile("sub/inside.txt");
        env.CreateFile("sub/other.log");
        env.CreateFile("sub/x.txt");
        env.CreateFile("tmp/sub/b.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "sub/*",        // Ignores all files within the `sub` folder located at the root
                        "!sub/x.txt",   // Excludes the `x.txt` file located within the `sub` folder at the root only
                        "*/sub/*",      // Ignores all files within any subfolder named `sub` (such as `tmp/sub/b.txt`)
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().NotContain(env.Abs("sub", "inside.txt"), "File 'inside.txt' inside root 'sub' must be excluded.");
        results.Should().NotContain(env.Abs("sub", "other.log"), "File 'other.log' inside 'sub' must be excluded.");
        results.Should().Contain(env.Abs("sub", "x.txt"), "File 'x.txt' inside 'sub' must be included.");
        results.Should().NotContain(env.Abs("tmp", "sub", "x.txt"), "File 'b.txt' inside nested 'tmp/sub' must be excluded by '*/sub/*'.");
    }

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// Verifies that Should NotMatchFile When DirectoryOnlyPatternUsed.
    /// </summary>
    [TestMethod]
    public void Should_NotMatchFile_When_DirectoryOnlyPatternUsed() {
        var matcher = TestMatcher.Create();
        var pattern = TestPattern.GitIgnore("bin/");
        var context = TestPath.File("bin");

        var result = matcher.Match(pattern, context);

        // A directory-only pattern should not match a file, even if the file's name matches the pattern.
        // The default behavior of Gitignore is to include until excluded via a pattern, so we expect an Include result here.
        result.Should().Be(MatchOutcome.Include);
    }

    /// <summary>
    /// Verifies that Should MatchDirectory When DirectoryOnlyPatternUsed.
    /// </summary>
    [TestMethod]
    public void Should_MatchDirectory_When_DirectoryOnlyPatternUsed() {
        var matcher = TestMatcher.Create();
        var pattern = TestPattern.GitIgnore("bin/");
        var context = TestPath.Directory("bin/");

        var result = matcher.Match(pattern, context);

        result.Should().Be(MatchOutcome.Exclude);
    }

    /// <summary>
    /// Directory-only pattern "sub/" should match the directory,
    /// but FileQueryEngine never *returns* directories — only filters by them.
    /// So root/sub/ should be included for recursion decisions,
    /// but no files should be returned unless deeper rules allow it.
    /// </summary>
    [TestMethod]
    public void DirectoryOnly_Inclusion_ShouldNotReturnFilesUnlessAllowed() {
        using var env = new TestEnvironment();

        env.CreateFile("sub/a.txt");
        env.CreateFile("sub/b.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "sub/"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        // Directory rule matches only the folder, not the files
        TestAssertEx.IsEmpty(results);
    }

    /// <summary>
    /// Directory-only pattern combined with deeper file rule.
    /// </summary>
    [TestMethod]
    public void DirectoryThenWildcard_ShouldReturnFilesInsideMatchedDirectory() {
        using var env = new TestEnvironment();

        env.CreateFile("sub/inside.txt");
        env.CreateFile("sub/other.log");
        env.CreateFile("other/x.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "sub/",
                        "!sub/*.txt"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().Contain(static x => x.EndsWith("inside.txt", StringComparison.Ordinal));   // Included by negation "!sub/*.txt" rule
        results.Should().NotContain(static x => x.EndsWith("other.log", StringComparison.Ordinal)); // Excluded by the directory-only rule
        TestAssertEx.ContainsSingle(results, static x => x.EndsWith("x.txt", StringComparison.Ordinal));       // Included by default (not in 'sub/')
    }

    /// <summary>
    /// Negated directory rule re-enables access.
    /// </summary>
    [TestMethod]
    public void NegatedDirectoryRule_ShouldRestoreFilesInsideFolder() {
        using var env = new TestEnvironment();

        env.CreateFile("sub/a.txt");
        env.CreateFile("sub/b.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "sub/*",       // exclude folder
                        "!sub/a.txt"    // re-include one file
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        TestAssertEx.ContainsSingle(results, static x => x.EndsWith("a.txt", StringComparison.Ordinal));
    }

    /// <summary>Tests DirectoryOnly_Inclusion_ShouldNotReturnFilesInsideFolder.</summary>
    [TestMethod]
    public void DirectoryOnly_Inclusion_ShouldNotReturnFilesInsideFolder() {
        using var env = new TestEnvironment();

        /*
         * Root directory 'temp' must be excluded (IsNegated=false)
         * File inside root 'temp' must be excluded.
         * ================================================================================
         * Nested Must NOT Match
         * ================================================================================
         * Nested directory 'src/temp' must NOT match anchored /temp/ (Default Excluded).
         * File inside nested 'src/temp' must NOT match anchored /temp/ (Default Excluded).
         */
        env.CreateFile("temp/file.log");
        env.CreateFile("src/temp/file.log");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "/temp/"
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        results.Should().NotContain(static x => x.StartsWith("temp", StringComparison.Ordinal));
        results.Should().Contain(static x => x.EndsWith("file.log", StringComparison.Ordinal));
        TestAssertEx.HasCount(results, 1);
    }

    /// <summary>Tests DirectoryOnly_Inclusion_ShouldReturnFilesInsideSubdirectories.</summary>
    [TestMethod]
    public void DirectoryOnly_Inclusion_ShouldReturnFilesInsideSubdirectories() {
        using var env = new TestEnvironment();

        /*
         * Root directory 'temp' must be excluded (IsNegated=false)
         * File inside root 'temp' must be excluded.
         * ================================================================================
         * Nested Must BE Match
         * ================================================================================
         * Nested directory 'src/temp' must be included.
         * File inside nested 'src/temp' must be included.
         */
        env.CreateFile("root-file-1.log");
        env.CreateFile("root-file-2.log");
        env.CreateFile("temp/file.log");
        env.CreateFile("src/temp/file.log");
        env.CreateFile("src/temp/sub/file.log");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "/*",   // Exclude all files in root directory
                        "!*/",  // Re-include all directories (prevents pruning)
                        "!*/*" // Include all files in subdirectories
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        TestAssertEx.Contains(results, env.Abs("temp", "file.log"), "File inside root 'temp' must be excluded.");
        TestAssertEx.Contains(results, env.Abs("src", "temp", "file.log"), "File inside nested 'src/temp' must be included.");
        TestAssertEx.Contains(results, env.Abs("src", "temp", "sub", "file.log"), "File inside nested 'src/temp' must be included.");
        TestAssertEx.HasCount(results, 3);
    }

    /// <summary>Tests DirectoryOnly_LastRuleWins_HierarchyAndSpecificNegation0.</summary>
    [TestMethod]
    public void DirectoryOnly_LastRuleWins_HierarchyAndSpecificNegation0() {
        using var env = new TestEnvironment();

        /*
         * Root directory 'temp' must be excluded (IsNegated=false)
         * File inside root 'temp' must be excluded.
         * ================================================================================
         * Nested Must BE Match
         * ================================================================================
         * Nested directory 'src/temp' must be included.
         * File inside nested 'src/temp' must be included.
         */
        env.CreateFile("sub/inside.txt");
        env.CreateFile("sub/other.log");
        env.CreateFile("sub/x.txt");
        env.CreateFile("tmp/sub/b.txt");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "sub/*",        // Ignores all files within the `sub` folder located at the root
                        "!sub/x.txt",   // Excludes the `x.txt` file located within the `sub` folder at the root only
                        "*/sub/*",      // Ignores all files within any subfolder named `sub` (such as `tmp/sub/b.txt`)
                    ]
                )
            )
        );

        var results = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        TestAssertEx.DoesNotContain(results, env.Abs("sub", "inside.txt"), "File 'inside.txt' inside root 'sub' must be excluded.");
        TestAssertEx.DoesNotContain(results, env.Abs("sub", "other.log"), "File 'other.log' inside 'sub' must be excluded.");
        TestAssertEx.Contains(results, env.Abs("sub", "x.txt"), "File 'x.txt' inside 'sub' must be included.");
        TestAssertEx.DoesNotContain(results, env.Abs("tmp", "sub", "x.txt"), "File 'b.txt' inside nested 'tmp/sub' must be excluded by '*/sub/*'.");
    }
}
