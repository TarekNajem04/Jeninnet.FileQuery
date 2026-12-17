//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Core.FileCollectorSync.Symlinks;

/// <summary>
/// General symlink-policy coverage beyond cycle detection: directory links, file links,
/// and broken links under each <see cref="SymlinkPolicy"/>.
/// </summary>
[TestClass]
public sealed class SymlinkPolicyGeneralTests {
    /// <summary>
    /// Under <see cref="SymlinkPolicy.Ignore"/>, a directory link is not traversed.
    /// </summary>
    [TestMethod]
    public void Execute_ShouldNotTraverseDirectoryLink_WhenPolicyIsIgnore() {
        using var env = new TestEnvironment();
        var realDir = env.CreateDirectory("real");
        env.CreateFile("real/file.txt");
        Directory.CreateSymbolicLink(Path.Combine(env.Root, "link"), realDir);

        var results = Execute(env, SymlinkPolicy.Ignore);

        results.Should().HaveCount(1);
        results[0].Should().EndWith("file.txt");
        results.Should().NotContain(path => path.Contains("link"));
    }

    /// <summary>
    /// Under <see cref="SymlinkPolicy.Follow"/>, a plain directory link is traversed.
    /// </summary>
    [TestMethod]
    public void Execute_ShouldTraverseDirectoryLink_WhenPolicyIsFollow() {
        using var env = new TestEnvironment();
        var realDir = env.CreateDirectory("real");
        env.CreateFile("real/file.txt");
        Directory.CreateSymbolicLink(Path.Combine(env.Root, "link"), realDir);

        var results = Execute(env, SymlinkPolicy.Follow);

        results.Should().HaveCount(2);
        results.Should().Contain(path => path.Contains("link"));
    }

    /// <summary>
    /// Under <see cref="SymlinkPolicy.FollowWithCycleDetection"/>, a directory link whose
    /// target was already visited is not traversed a second time: the file is yielded once.
    /// </summary>
    [TestMethod]
    public void Execute_ShouldNotDuplicateDirectoryLink_WhenPolicyIsFollowWithCycleDetection() {
        using var env = new TestEnvironment();
        var realDir = env.CreateDirectory("real");
        env.CreateFile("real/file.txt");
        Directory.CreateSymbolicLink(Path.Combine(env.Root, "link"), realDir);

        var results = Execute(env, SymlinkPolicy.FollowWithCycleDetection);

        results.Should().HaveCount(1);
        results[0].Should().EndWith("file.txt");
        (results[0].Contains("link") || results[0].Contains("real")).Should().BeTrue();
    }

    /// <summary>
    /// A file link is followed to its target under <see cref="SymlinkPolicy.Follow"/>.
    /// </summary>
    [TestMethod]
    public void Execute_ShouldYieldFileLinkTarget_WhenPolicyIsFollow() {
        using var env = new TestEnvironment();
        var target = env.CreateFile("real.txt");
        File.CreateSymbolicLink(Path.Combine(env.Root, "alias.txt"), target);

        var results = Execute(env, SymlinkPolicy.Follow);

        results.Should().HaveCount(2);
        results.Should().Contain(path => path.EndsWith("alias.txt", StringComparison.Ordinal));
    }

    /// <summary>
    /// A broken directory link does not fail the query under cycle detection.
    /// </summary>
    [TestMethod]
    public void Execute_ShouldTolerateBrokenLink_WhenPolicyIsFollowWithCycleDetection() {
        using var env = new TestEnvironment();
        env.CreateDirectory("real");
        env.CreateFile("real/file.txt");
        Directory.CreateSymbolicLink(
            Path.Combine(env.Root, "broken"),
            Path.Combine(env.Root, "does-not-exist"));

        var results = Execute(env, SymlinkPolicy.FollowWithCycleDetection);

        results.Should().HaveCount(1);
        results[0].Should().EndWith("file.txt");
    }

    private static List<string> Execute(TestEnvironment env, SymlinkPolicy policy) {
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(Patterns: ["**", "!**/*.txt"]),
                RecurseSubdirectories: true,
                IgnoreInaccessible: true,
                Traversal: new TraversalOptions(SymlinkPolicy: policy)));

        return [.. FileQueryRuntime.Create()
                    .Execute(new(env.Root, options), CancellationToken.None)
                    .OrderBy(static path => path, StringComparer.Ordinal)
                ];
    }
}
