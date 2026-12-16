//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery;

/// <summary>
/// Identifies which safety budget a <see cref="FileQueryLimitExceededException"/> tripped.
/// </summary>
public enum FileQueryLimitKind : byte {
    /// <summary>The maximum number of scanned entries was exceeded.</summary>
    Entries = 0,

    /// <summary>The maximum total size of matched files was exceeded.</summary>
    Bytes = 1,

    /// <summary>The maximum traversal duration was exceeded.</summary>
    Duration = 2
}
