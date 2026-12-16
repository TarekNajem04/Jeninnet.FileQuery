//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery;

/// <summary>
/// Optional safety budgets for a query, bounding traversal work on hostile or accidental
/// huge trees. Every budget is unlimited unless set; zero is a valid budget that trips on
/// the first entry that would go through the budgeted path.
/// </summary>
/// <param name="MaxEntries">The maximum number of entries examined (files and directories below the root), or <see langword="null"/> for no limit.</param>
/// <param name="MaxTotalBytes">The maximum cumulative size, in bytes, of matched files yielded, or <see langword="null"/> for no limit.</param>
/// <param name="MaxDuration">The maximum elapsed traversal time, measured from execution start and checked per entry, or <see langword="null"/> for no limit.</param>
public sealed record FileQueryLimits(
    long? MaxEntries = null,
    long? MaxTotalBytes = null,
    TimeSpan? MaxDuration = null
);
