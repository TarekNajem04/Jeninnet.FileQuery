//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Export;

/// <summary>
/// Progress snapshot reported while <see cref="FileQueryExport"/> copies a tree.
/// </summary>
/// <param name="FilesCopied">The number of files fully copied so far.</param>
/// <param name="BytesCopied">The total file bytes copied so far.</param>
/// <param name="DirectoriesCreated">The number of directories created so far.</param>
/// <param name="CurrentRelativePath">The repository-relative path currently being copied.</param>
public sealed record FileQueryCopyProgress(
    long FilesCopied,
    long BytesCopied,
    long DirectoriesCreated,
    string CurrentRelativePath
);
