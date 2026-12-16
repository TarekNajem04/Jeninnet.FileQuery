//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using Jeninnet.FileQuery.GitIgnore;

namespace Jeninnet.FileQuery;

/// <summary>
/// Locates the Git repository that contains a directory, without spawning processes.
/// </summary>
/// <remarks>
/// <para>
/// Detection is purely structural through the default <see cref="IFileSystem"/>: a
/// <c>.git</c> directory marks a working tree and a <c>.git</c> file with a
/// <c>gitdir:</c> pointer marks a linked worktree. Bare repositories have no working
/// tree and are not reported.
/// </para>
/// </remarks>
public static class GitRepository {
    /// <summary>
    /// Finds the repository root for a directory inside a Git working tree.
    /// </summary>
    /// <param name="startDirectory">The directory to start searching from.</param>
    /// <returns>The absolute repository root, or <see langword="null"/> when the directory is not inside a Git working tree.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="startDirectory"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="startDirectory"/> is empty or whitespace.</exception>
    public static string? TryFindRoot(string startDirectory) {
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);

        // Path resolution flows through the IFileSystem abstraction (architecture rule:
        // production code outside IO/ must not call Path.GetFullPath directly).
        var absoluteStart = FileSystem.Instance.GetFullPath(startDirectory);
        var repository = GitRepositoryDiscovery.FindRepository(FileSystem.Instance, absoluteStart);

        return repository?.WorkingDirectory;
    }
}
