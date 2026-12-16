//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Export;

/// <summary>
/// Defines how <see cref="FileQueryExport"/> handles an existing destination entry.
/// </summary>
public enum FileQueryCopyPolicy : byte {
    /// <summary>
    /// Fail with an <see cref="IOException"/> when the destination entry already exists.
    /// This is the default.
    /// </summary>
    FailIfExists = 0,

    /// <summary>
    /// Leave an existing destination entry untouched and continue with the next one.
    /// Skipped entries are not counted in the result.
    /// </summary>
    Skip = 1,

    /// <summary>
    /// Replace an existing destination file. An existing directory in place of a file
    /// (or vice versa) still fails, since the two cannot be merged.
    /// </summary>
    Overwrite = 2
}
