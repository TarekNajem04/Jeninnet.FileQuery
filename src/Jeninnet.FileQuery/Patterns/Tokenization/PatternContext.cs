//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Patterns.Tokenization;

internal readonly record struct PatternContext(
    bool IsNegated,
    bool IsRootAnchored,
    bool IsDirectoryOnly,
    int Start,
    int End
);
