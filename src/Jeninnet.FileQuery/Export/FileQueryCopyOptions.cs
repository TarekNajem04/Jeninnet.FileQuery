//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Export;

/// <summary>
/// Controls a <see cref="FileQueryExport"/> export.
/// </summary>
/// <param name="Policy">What to do when a destination entry already exists. Defaults to <see cref="FileQueryCopyPolicy.FailIfExists"/>.</param>
/// <param name="DryRun">When <see langword="true"/>, count files and bytes without writing anything. Defaults to <see langword="false"/>.</param>
public sealed record FileQueryCopyOptions(
    FileQueryCopyPolicy Policy = FileQueryCopyPolicy.FailIfExists,
    bool DryRun = false
);
