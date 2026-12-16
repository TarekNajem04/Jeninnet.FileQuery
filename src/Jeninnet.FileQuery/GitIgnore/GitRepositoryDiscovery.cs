//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.GitIgnore;

/// <summary>
/// Discovers the Git repository that contains a directory and reads repository-level
/// configuration through the filesystem abstraction (no processes, no reflection).
/// </summary>
/// <remarks>
/// <para>
/// Detection is purely structural: a <c>.git</c> directory marks a working tree, and a
/// <c>.git</c> file with a <c>gitdir:</c> pointer marks a linked worktree. Bare
/// repositories have no working tree and are not reported.
/// </para>
/// <para>
/// Global-ignore discovery reads <c>[core] excludesFile</c> from the repository config
/// and falls back to the XDG default (<c>~/.config/git/ignore</c>). Git <c>include.path</c>
/// chains are intentionally not followed; that limitation is documented on
/// <see cref="GitIgnoreOptions.AutoDetectGlobalExcludes"/>.
/// </para>
/// </remarks>
internal static class GitRepositoryDiscovery {
    private const string GIT_DIRECTORY = ".git";
    private const string GIT_CONFIG_RELATIVE_PATH = "config";
    private const string XDG_DEFAULT_IGNORE = ".config/git/ignore";

    /// <summary>
    /// Finds the Git working tree that contains the start directory.
    /// </summary>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="startDirectory">The absolute directory to start from.</param>
    /// <returns>The working directory and Git directory, or <see langword="null"/> when not in a repository.</returns>
    internal static (string WorkingDirectory, string GitDirectory)? FindRepository(IFileSystem fileSystem, string startDirectory) {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);

        var current = startDirectory;

        while(!string.IsNullOrEmpty(current)) {
            var gitPath = Path.Combine(current, GIT_DIRECTORY);

            if(fileSystem.DirectoryExists(gitPath)) {
                return (current, gitPath);
            }

            if(fileSystem.FileExists(gitPath)) {
                var gitDirectory = ReadWorktreeGitDirectory(gameFile: gitPath, workingDirectory: current, fileSystem);

                if(gitDirectory is not null) {
                    return (current, gitDirectory);
                }
            }

            var parent = Path.GetDirectoryName(current);

            if(string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.Ordinal)) {
                break;
            }

            current = parent;
        }

        return null;
    }

    /// <summary>
    /// Resolves the effective global excludes file for a repository.
    /// </summary>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="gitDirectory">The absolute Git directory.</param>
    /// <returns>The absolute global excludes path, or <see langword="null"/> when none is configured or present.</returns>
    internal static string? DetectGlobalExcludesFile(IFileSystem fileSystem, string gitDirectory) {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentException.ThrowIfNullOrWhiteSpace(gitDirectory);

        var configured = TryReadCoreExcludesFile(fileSystem, gitDirectory);

        if(configured is not null && fileSystem.FileExists(configured)) {
            return configured;
        }

        var fallback = GetUserDefaultIgnoreFile();

        if(fallback is not null && fileSystem.FileExists(fallback)) {
            return fallback;
        }

        return null;
    }

    /// <summary>
    /// Reads the <c>core.excludesFile</c> value from the repository config.
    /// </summary>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <param name="gitDirectory">The absolute Git directory.</param>
    /// <returns>The resolved absolute path, or <see langword="null"/> when absent or unreadable.</returns>
    private static string? TryReadCoreExcludesFile(IFileSystem fileSystem, string gitDirectory) {
        string[] lines;

        try {
            lines = fileSystem.ReadAllLines(Path.Combine(gitDirectory, GIT_CONFIG_RELATIVE_PATH));
        }
        catch(IOException) {
            return null;
        }
        catch(UnauthorizedAccessException) {
            return null;
        }

        var inCoreSection = false;

        foreach(var rawLine in lines) {
            var line = rawLine.Trim();

            if(line.StartsWith('[')) {
                inCoreSection = string.Equals(line, "[core]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if(!inCoreSection) {
                continue;
            }

            var separator = line.IndexOf('=');

            if(separator <= 0) {
                continue;
            }

            var key = line[..separator].Trim();

            if(!string.Equals(key, "excludesfile", StringComparison.OrdinalIgnoreCase)) {
                continue;
            }

            var value = Unquote(line[(separator + 1)..].Trim());

            if(value.Length == 0) {
                return null;
            }

            return ExpandHomeDirectory(value);
        }

        return null;
    }

    /// <summary>
    /// Returns the XDG default global ignore path for the current user.
    /// </summary>
    /// <returns>The absolute candidate path, or <see langword="null"/> when the home directory is unknown.</returns>
    private static string? GetUserDefaultIgnoreFile() {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if(string.IsNullOrWhiteSpace(home)) {
            return null;
        }

        return Path.Combine(home, XDG_DEFAULT_IGNORE);
    }

    /// <summary>
    /// Expands a leading <c>~</c> to the current user profile directory.
    /// </summary>
    /// <param name="path">The configured path.</param>
    /// <returns>The expanded path, or the input when no home directory is known.</returns>
    private static string ExpandHomeDirectory(string path) {
        if(!path.StartsWith('~')) {
            return path;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if(string.IsNullOrWhiteSpace(home)) {
            return path;
        }

        if(path.Length == 1) {
            return home;
        }

        var remainder = path[1..].TrimStart('/', '\\');
        return Path.Combine(home, remainder);
    }

    /// <summary>
    /// Removes one layer of surrounding single or double quotes.
    /// </summary>
    /// <param name="value">The raw configured value.</param>
    /// <returns>The unquoted value.</returns>
    private static string Unquote(string value) {
        if(value.Length >= 2 &&
            ((value.StartsWith('"') && value.EndsWith('"')) ||
            (value.StartsWith('\'') && value.EndsWith('\'')))) {
            return value[1..^1];
        }

        return value;
    }

    /// <summary>
    /// Resolves the <c>gitdir:</c> pointer used by Git worktrees.
    /// </summary>
    /// <param name="gameFile">The path of the <c>.git</c> file.</param>
    /// <param name="workingDirectory">The directory containing the <c>.git</c> file.</param>
    /// <param name="fileSystem">The filesystem abstraction.</param>
    /// <returns>The absolute Git directory, or <see langword="null"/> when the pointer is missing.</returns>
    private static string? ReadWorktreeGitDirectory(string gameFile, string workingDirectory, IFileSystem fileSystem) {
        string[] lines;

        try {
            lines = fileSystem.ReadAllLines(gameFile);
        }
        catch(IOException) {
            return null;
        }
        catch(UnauthorizedAccessException) {
            return null;
        }

        if(lines.Length == 0) {
            return null;
        }

        const string prefix = "gitdir:";

        if(!lines[0].StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) {
            return null;
        }

        var target = lines[0][prefix.Length..].Trim();

        if(target.Length == 0) {
            return null;
        }

        try {
            return Path.IsPathRooted(target)
                ? target
                : fileSystem.GetFullPath(target, workingDirectory);
        }
        catch(ArgumentException) {
            return null;
        }
    }
}
