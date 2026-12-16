//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Export;

/// <summary>
/// Describes the outcome of a <see cref="FileQueryExport"/> export.
/// </summary>
/// <param name="FilesCopied">The number of files written (or that would be written for a dry run).</param>
/// <param name="BytesCopied">The total file bytes written (or that would be written for a dry run).</param>
/// <param name="DirectoriesCreated">The number of directories created (or that would be created for a dry run).</param>
/// <param name="DryRun">Whether the export was a dry run (nothing was written).</param>
public sealed record FileQueryCopyResult(
    long FilesCopied,
    long BytesCopied,
    long DirectoriesCreated,
    bool DryRun
);
