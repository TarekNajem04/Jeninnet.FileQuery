//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
global using System.Collections.Concurrent;
global using System.CommandLine;
global using System.Globalization;
global using System.Linq;
global using System.Reflection;
global using System.Runtime.CompilerServices;
global using System.Runtime.InteropServices;
global using System.Text.RegularExpressions;
global using Jeninnet.Assertions;
global using Jeninnet.Assertions.Extensions;
global using Jeninnet.Assertions.IO;
global using Jeninnet.Assertions.Utilities;
global using Jeninnet.FileQuery.CommandLine;
global using Jeninnet.FileQuery.Composition;
global using Jeninnet.FileQuery.DependencyInjection.Extensions;
global using Jeninnet.FileQuery.Engine;
global using Jeninnet.FileQuery.Enums;
global using Jeninnet.FileQuery.Export;
global using Jeninnet.FileQuery.Extensions;
global using Jeninnet.FileQuery.Internal;
global using Jeninnet.FileQuery.IO;
global using Jeninnet.FileQuery.Matching;
global using Jeninnet.FileQuery.Matching.Compiled;
global using Jeninnet.FileQuery.Patterns;
global using Jeninnet.FileQuery.Patterns.Analysis;
global using Jeninnet.FileQuery.Patterns.Canonical;
global using Jeninnet.FileQuery.Patterns.Classification;
global using Jeninnet.FileQuery.Patterns.Compilation;
global using Jeninnet.FileQuery.Patterns.Compilation.Intent;
global using Jeninnet.FileQuery.Patterns.Compiled;
global using Jeninnet.FileQuery.Patterns.Exceptions;
global using Jeninnet.FileQuery.Patterns.Invariants;
global using Jeninnet.FileQuery.Patterns.Invariants.Dialects;
global using Jeninnet.FileQuery.Patterns.Invariants.Enforcement;
global using Jeninnet.FileQuery.Patterns.Results;
global using Jeninnet.FileQuery.Patterns.Syntax;
global using Jeninnet.FileQuery.Patterns.Syntax.CharacterClasses;
global using Jeninnet.FileQuery.Patterns.Tokenization;
global using Jeninnet.FileQuery.Patterns.Validation;
global using Jeninnet.FileQuery.Resources;
global using Jeninnet.FileQuery.Tests.Shared;
global using Jeninnet.FileQuery.Traversal;
global using Jeninnet.FileQuery.Validation;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.VisualStudio.TestTools.UnitTesting;
global using Moq;
