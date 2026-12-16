//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jeninnet.FileQuery.Tool;

/// <summary>
/// A versionable query profile loaded from a JSON file by <c>--config</c>.
/// </summary>
/// <remarks>
/// <para>
/// Every property is optional: command-line flags supplied explicitly always win, profile
/// values fill the gaps, and built-in defaults cover the rest. Property names are matched
/// case-insensitively; unknown properties fail the load so typos cannot hide.
/// </para>
/// <para>
/// The profile contains no secrets or credentials — only the same query settings the
/// command line accepts — so it is safe to commit to version control.
/// </para>
/// </remarks>
/// <param name="Patterns">The positional/--patterns values.</param>
/// <param name="Gitignore">The --gitignore value.</param>
/// <param name="Glob">The --glob value.</param>
/// <param name="Regex">The --regex value.</param>
/// <param name="Dialect">The --dialect value.</param>
/// <param name="Root">The --root value.</param>
/// <param name="NoRecursive">The --no-recursive value.</param>
/// <param name="Depth">The --depth value.</param>
/// <param name="IgnoreCase">The --ignore-case value.</param>
/// <param name="Symlinks">The --symlinks value.</param>
/// <param name="Relative">The --relative value.</param>
/// <param name="NullSeparated">The --null value.</param>
/// <param name="Count">The --count value.</param>
/// <param name="ChangedSince">The --changed-since value.</param>
/// <param name="ChangedSinceDate">The --changed-since-date value.</param>
/// <param name="NoUntracked">The --no-untracked value.</param>
/// <param name="Explain">The --explain value.</param>
/// <param name="IgnoreFiles">The --ignore-files value.</param>
/// <param name="GlobalIgnore">The --global-ignore value.</param>
/// <param name="Repo">The --repo value.</param>
/// <param name="Safe">The --safe value.</param>
/// <param name="StandardExcludes">The --standard-excludes value.</param>
/// <param name="Watch">The --watch value.</param>
/// <param name="WatchDebounceMs">The --watch-debounce-ms value.</param>
/// <param name="CopyTo">The --copy-to value.</param>
/// <param name="CopyPolicy">The --copy-policy value.</param>
/// <param name="PreserveTimestamps">The --preserve-timestamps value.</param>
/// <param name="MaxEntries">The --max-entries value.</param>
/// <param name="MaxBytes">The --max-bytes value.</param>
/// <param name="MaxDurationSeconds">The --max-duration-seconds value.</param>
/// <param name="JsonOutput">The --json value.</param>
internal sealed record QueryProfile(
    string[]? Patterns = null,
    string? Gitignore = null,
    string? Glob = null,
    string? Regex = null,
    string? Dialect = null,
    string? Root = null,
    bool? NoRecursive = null,
    int? Depth = null,
    bool? IgnoreCase = null,
    string? Symlinks = null,
    bool? Relative = null,
    bool? NullSeparated = null,
    bool? Count = null,
    string? ChangedSince = null,
    string? ChangedSinceDate = null,
    bool? NoUntracked = null,
    bool? Explain = null,
    bool? IgnoreFiles = null,
    string? GlobalIgnore = null,
    bool? Repo = null,
    bool? Safe = null,
    bool? StandardExcludes = null,
    bool? Watch = null,
    int? WatchDebounceMs = null,
    string? CopyTo = null,
    string? CopyPolicy = null,
    bool? PreserveTimestamps = null,
    long? MaxEntries = null,
    long? MaxBytes = null,
    int? MaxDurationSeconds = null,
    bool? JsonOutput = null
) {
    /// <summary>
    /// Reads and validates a profile file.
    /// </summary>
    /// <param name="path">The absolute or relative profile path.</param>
    /// <param name="profile">The parsed profile.</param>
    /// <param name="error">The validation message when loading fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the profile is valid; otherwise <see langword="false"/>.</returns>
    internal static bool TryLoad(string path, out QueryProfile? profile, out string? error) {
        profile = null;

        string json;

        try {
            json = File.ReadAllText(path);
        }
        catch(Exception exception) when(exception is IOException or UnauthorizedAccessException or NotSupportedException) {
            error = $"Cannot read --config file '{path}': {exception.Message}";
            return false;
        }

        var context = new QueryProfileJsonContext(new JsonSerializerOptions {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        });

        try {
            profile = JsonSerializer.Deserialize(json, context.QueryProfile) ?? new QueryProfile();
        }
        catch(JsonException exception) {
            error = $"Invalid --config file '{path}': {exception.Message}";
            return false;
        }

        error = null;
        return true;
    }
}

/// <summary>
/// Source-generated JSON metadata for <see cref="QueryProfile"/>, keeping profile loading
/// trim-safe for Native AOT consumers of the global tool.
/// </summary>
[JsonSerializable(typeof(QueryProfile))]
internal sealed partial class QueryProfileJsonContext : JsonSerializerContext;
