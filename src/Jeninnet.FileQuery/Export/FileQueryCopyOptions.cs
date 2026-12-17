//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Export;

/// <summary>
/// Controls a <see cref="FileQueryExport"/> export.
/// </summary>
/// <param name="Policy">What to do when a destination entry already exists. Defaults to <see cref="FileQueryCopyPolicy.FailIfExists"/>.</param>
/// <param name="DryRun">When <see langword="true"/>, count files and bytes without writing anything. Defaults to <see langword="false"/>.</param>
/// <param name="PreserveTimestamps">
/// When <see langword="true"/>, copied files and recreated directories keep the source
/// <c>LastWriteTimeUtc</c> (and creation time where the platform supports setting it).
/// Defaults to <see langword="false"/>, which keeps the historical copy-time timestamps.
/// Timestamp application is best-effort: where a destination does not allow setting times
/// (locked, read-only, or unsupported platform), the copy still succeeds with copy-time
/// stamps instead of failing.
/// </param>
public sealed record FileQueryCopyOptions(
    FileQueryCopyPolicy Policy = FileQueryCopyPolicy.FailIfExists,
    bool DryRun = false,
    bool PreserveTimestamps = false
);
