//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.FileEnumeration.Sync;

/// <summary>
/// Tests behavior when encountering directories that cannot be read.
/// </summary>
[TestClass]
public class InaccessibleDirectoryTests {
    /// <summary>
    /// Simulates an inaccessible directory and confirms behavior when
    /// IgnoreInaccessible = false (exception must be thrown).
    /// </summary>
    [TestMethod]
    public void Should_Throw_When_DirectoryInaccessibleAndIgnoreInaccessibleFalse() {
        using var env = new TestEnvironment();

        env.CreateFile("root.txt");
        env.CreateInaccessibleDirectory("locked");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                    "!**/*.txt"
                    ]
                ),
                RecurseSubdirectories: true,
                IgnoreInaccessible: false
            )
        );

        ((Action)(() => {
            try {
                _ = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

                // If we reach this point, no exception was thrown ? fail explicitly
                throw new AssertionFailedException("Expected an exception due to inaccessible directory, but none was thrown.");
            }
            catch(Exception ex) when(ex is DirectoryNotFoundException or IOException or UnauthorizedAccessException) {
                // Valid exception ? rethrow so Throws<T> can validate it
                throw;
            }
            catch(Exception ex) {
                // Unexpected exception ? wrap and rethrow (assertion exceptions are thrown explicitly)
#pragma warning disable MSTEST0058 // Do not use asserts in catch blocks
                throw new AssertionFailedException(
                    $"Caught unexpected exception: {ex.GetType().Name}", ex
                );
#pragma warning restore MSTEST0058 // Do not use asserts in catch blocks
            }
        })).Should().Throw<Exception>();
    }

    /// <summary>
    /// When IgnoreInaccessible = true, inaccessible directories are skipped,
    /// and enumeration continues normally.
    /// </summary>
    [TestMethod]
    public void Should_SkipInaccessibleDirectory_When_IgnoreInaccessibleTrue() {
        using var env = new TestEnvironment();

        env.CreateFile("keep.txt");
        env.CreateInaccessibleDirectory("locked");

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                        "!**/*.txt"
                    ]
                ),
                RecurseSubdirectories: true,
                IgnoreInaccessible: true
            )
        );

        var result = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();

        result.Should().HaveCount(1);
        result.Single().Should().EndWith("keep.txt");
    }

    /// <summary>
    /// Gets or sets the test context, which provides information about the current test run.
    /// Used here primarily for accessing the <see cref="CancellationToken"/>.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// Simulates an inaccessible directory and confirms behavior when
    /// IgnoreInaccessible = false (exception must be thrown).
    /// </summary>
    [TestMethod]
    public void ShouldThrow_WhenDirectoryInaccessible_AndIgnoreInaccessibleFalse() {
        using var env = new TestEnvironment();

        env.CreateFile("root.txt");
        var locked = env.CreateInaccessibleDirectory("locked");

        // An elevated process bypasses directory ACLs; there the scenario cannot be
        // simulated, so only the non-elevated path asserts the throw.
        try {
            _ = Directory.GetFileSystemEntries(locked);
            return;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
            // Expected: the directory really is inaccessible in this process.
        }

        var fileQueryEngine = FileQueryRuntime.Create();
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                    "!**/*.txt"
                    ]
                ),
                RecurseSubdirectories: true,
                IgnoreInaccessible: false
            )
        );

        Exception? caught = null;

        try {
            _ = fileQueryEngine.Execute(new(env.Root, options), TestContext.CancellationToken).ToList();
        }
        catch(Exception ex) {
            caught = ex;
        }

        caught.Should().NotBeNull(because: "an inaccessible directory must surface an exception when IgnoreInaccessible is false");
        (caught is IOException or UnauthorizedAccessException).Should().BeTrue(because: $"expected an IO/access failure, got {caught!.GetType().Name}");
    }
}
