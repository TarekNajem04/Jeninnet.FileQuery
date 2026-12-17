//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
// Justification: construction is library-internal by design (kind + message); the standard
// public exception constructors would misrepresent the Kind invariant.
#pragma warning disable RCS1194
namespace Jeninnet.FileQuery;

/// <summary>
/// Thrown when a query exceeds one of its configured <see cref="FileQueryLimits"/> budgets.
/// The entry that crosses the budget is never yielded; results produced before it remain
/// valid for the caller (enumeration surfaces previously yielded items first).
/// </summary>
public sealed class FileQueryLimitExceededException : InvalidOperationException {
    internal FileQueryLimitExceededException(FileQueryLimitKind kind, string message)
        : base(message) => Kind = kind;

    /// <summary>
    /// Gets the budget that was exceeded.
    /// </summary>
    public FileQueryLimitKind Kind { get; }
}
