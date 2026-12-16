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
/// </param>
public sealed record FileQueryCopyOptions(
    FileQueryCopyPolicy Policy = FileQueryCopyPolicy.FailIfExists,
    bool DryRun = false,
    bool PreserveTimestamps = false
);
