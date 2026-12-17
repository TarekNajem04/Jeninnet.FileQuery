//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.FileEnumeration.Sync;

/// <summary>
/// Tests synchronous file query engine behavior including file enumeration,
/// accessibility settings, and max depth constraints.
/// </summary>
[TestClass]
public class FileQueryEngineSyncTests {
    private readonly IFileQueryEngine _fileQueryEngine = FileQueryRuntime.Create();

    /// <summary>
    /// Verifies that the file query engine enumerates files matching the specified patterns.
    /// </summary>
    [TestMethod]
    public void Should_EnumerateMatchingFiles() {
        using var env = new TestEnvironment();
        env.CreateFile("file1.txt", "data");
        env.CreateFile("file2.txt", "data");
        env.CreateFile("ignore.me", "data");

        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                        "!*.txt"
                    ]
                ),
                RecurseSubdirectories: false,
                CaseSensitivity: Enums.CaseSensitivity.Insensitive
            )
        );
        var files = _fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken)
                                    .ToList();

        files.Should().HaveCount(2);
        files.Should().Contain(Path.Combine(env.Root, "file1.txt"));
        files.Should().Contain(Path.Combine(env.Root, "file2.txt"));
    }

    /// <summary>
    /// Verifies that accessible files are enumerated when IgnoreInaccessible is false.
    /// </summary>
    [TestMethod]
    public void Should_EnumerateAccessibleFiles_When_IgnoreInaccessibleFalse() {
        using var env = new TestEnvironment();
        env.CreateFile("file1.txt", "data");
        env.CreateFile("file2.txt", "data");

        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                        "!*.txt"
                    ]
                ),
                RecurseSubdirectories: false,
                IgnoreInaccessible: false
            )
        );

        var files = _fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        files.Should().HaveCount(2);
        files.Should().Contain(Path.Combine(env.Root, "file1.txt"));
        files.Should().Contain(Path.Combine(env.Root, "file2.txt"));
    }

    /// <summary>
    /// Verifies that the file query engine respects the max recursion depth setting.
    /// </summary>
    [TestMethod]
    public void Should_RespectMaxDepth() {
        using var env = new TestEnvironment();
        env.CreateDirectory("sub");
        env.CreateFile("root.txt", "data");
        env.CreateFile("sub/subfile.txt", "data");

        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                        "!*.txt"
                    ]
                ),
                RecurseSubdirectories: true,
                MaxRecursionDepth: 0, // only include root files
                CaseSensitivity: Enums.CaseSensitivity.Insensitive
            )
        );

        var files = _fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken)
                                    .Select(PathUtilities.Normalize)
                                    .ToList();

        files.Should().ContainSingle();
        files.Should().Contain(PathUtilities.Normalize(Path.Combine(env.Root, "root.txt")));
    }

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// Creates a temporary test directory and allows population.
    /// Cleans up after use.
    /// </summary>
    /// <param name="populate">An action to populate the temporary directory.</param>
    private static string CreateTempDir(Action<string> populate) {
        var tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        populate(tempDir);
        return tempDir;
    }

    /// <summary>
    /// Verifies that the engine correctly enumerates files based on provided patterns.
    /// </summary>
    [TestMethod]
    public void ShouldEnumerateMatchingFiles() {
        var tempDir = CreateTempDir(static dir => {
            File.WriteAllText(Path.Combine(dir, "file1.txt"), "data");
            File.WriteAllText(Path.Combine(dir, "file2.txt"), "data");
            File.WriteAllText(Path.Combine(dir, "ignore.me"), "data");
        });

        try {
            var options = new FileQueryOptions(
                new FileQueryOptionsConfig(
                    PatternInput: new(
                        Patterns: [
                            "**",
                            "!*.txt"
                        ]
                    ),
                    RecurseSubdirectories: false,
                    CaseSensitivity: Enums.CaseSensitivity.Insensitive
                )
            );
            var files = _fileQueryEngine.Execute(new(tempDir, options), TestContext.CancellationToken)
                                        .ToList()
                                        ;

            TestAssertEx.HasCount(files, 2);
            TestAssertEx.Contains(files, Path.Combine(tempDir, "file1.txt"));
            TestAssertEx.Contains(files, Path.Combine(tempDir, "file2.txt"));
        }
        finally {
            Directory.Delete(tempDir, true);
        }
    }

    /// <summary>
    /// Verifies that when IgnoreInaccessible is false, the engine enumerates accessible files.
    /// </summary>
    [TestMethod]
    public void IgnoreInaccessibleFalse_ShouldEnumerateAccessibleFiles() {
        var tempDir = CreateTempDir(static dir => {
            File.WriteAllText(Path.Combine(dir, "file1.txt"), "data");
            File.WriteAllText(Path.Combine(dir, "file2.txt"), "data");
        });

        try {
            var options = new FileQueryOptions(
                new FileQueryOptionsConfig(
                    PatternInput: new(
                        Patterns: [
                            "**",
                            "!*.txt"
                        ]
                    ),
                    RecurseSubdirectories: false,
                    IgnoreInaccessible: false
                )
            );

            var files = _fileQueryEngine.Execute(new(tempDir, options), TestContext.CancellationToken).ToList();

            TestAssertEx.HasCount(files, 2);
            TestAssertEx.Contains(files, Path.Combine(tempDir, "file1.txt"));
            TestAssertEx.Contains(files, Path.Combine(tempDir, "file2.txt"));
        }
        finally {
            Directory.Delete(tempDir, true);
        }
    }

    /// <summary>
    /// Verifies that the engine respects the configured maximum recursion depth.
    /// </summary>
    [TestMethod]
    public void RespectMaxDepth() {
        var tempDir = CreateTempDir(static dir => {
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            File.WriteAllText(Path.Combine(dir, "root.txt"), "data");
            File.WriteAllText(Path.Combine(dir, "sub", "subfile.txt"), "data");
        });

        try {
            var options = new FileQueryOptions(
                new FileQueryOptionsConfig(
                    PatternInput: new(
                        Patterns: [
                            "**",
                            "!*.txt"
                        ]
                    ),
                    RecurseSubdirectories: true,
                    MaxRecursionDepth: 0, // only include root files
                    CaseSensitivity: Enums.CaseSensitivity.Insensitive
                )
            );

            var files = _fileQueryEngine.Execute(new(tempDir, options), TestContext.CancellationToken)
                                        .Select(PathUtilities.Normalize)
                                        .ToList();

            TestAssertEx.ContainsSingle(files);
            TestAssertEx.Contains(files, PathUtilities.Normalize(Path.Combine(tempDir, "root.txt")));
        }
        finally {
            Directory.Delete(tempDir, true);
        }
    }
}
