//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using Jeninnet.FileQuery.IO;
namespace Jeninnet.FileQuery.Tests.Unit.IO;

/// <summary>
/// Tests for FileSystemGuardsTests.
/// </summary>
[TestClass]
public sealed class FileSystemGuardsTests {
    /// <summary>
    /// Verifies that Should NotThrow When DirectoryIsAccessible.
    /// </summary>
    [TestMethod]
    public void Should_NotThrow_When_DirectoryIsAccessible() {
        using var env = new TestEnvironment();
        FileSystemGuards.EnsureAccessible(env.Root, false);
        // Assert: If we reached here, no exception was thrown, which is correct.
        Directory.Exists(env.Root).Should().BeTrue();
    }

    /// <summary>
    /// Retry is attempted even when inaccessible entries are ignored; the final attempt is skipped.
    /// </summary>
    [TestMethod]
    public void ShouldSkip_RetryWithDefaultIgnore_RetriesBeforeSkipping() {
        var retry = FileQueryErrorRecoveryOptions.Retry(2);

        FileSystemGuards.ShouldSkip(ignoreInaccessible: true, errorRecovery: retry, attempt: 0, attempts: 3).Should().BeFalse();
        FileSystemGuards.ShouldSkip(ignoreInaccessible: true, errorRecovery: retry, attempt: 1, attempts: 3).Should().BeFalse();
        FileSystemGuards.ShouldSkip(ignoreInaccessible: true, errorRecovery: retry, attempt: 2, attempts: 3).Should().BeTrue();
        FileSystemGuards.ShouldSkip(ignoreInaccessible: false, errorRecovery: retry, attempt: 2, attempts: 3).Should().BeFalse();
    }

    /// <summary>Tests EnsureAccessible_ShouldNotThrow_WhenDirectoryIsAccessible.</summary>
    [TestMethod]
    public void EnsureAccessible_ShouldNotThrow_WhenDirectoryIsAccessible() {
        var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.IO.Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        try {
            FileSystemGuards.EnsureAccessible(tempDir, false);
            // Assert: If we reached here, no exception was thrown, which is correct.
            Directory.Exists(tempDir).Should().BeTrue();
        }
        finally {
            Directory.Delete(tempDir);
        }
    }
}
