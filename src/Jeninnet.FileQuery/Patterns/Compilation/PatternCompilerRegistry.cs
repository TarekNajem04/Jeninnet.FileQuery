//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Patterns.Compilation;

/// <inheritdoc/>
internal sealed class PatternCompilerRegistry : IPatternCompilerRegistry {
    private readonly Dictionary<PatternKind, IPatternCompiler> _registry;

    /// <summary>
    /// Initializes a new instance of the <see cref="PatternCompilerRegistry"/> class with the
    /// default dialect compilers. Public so Microsoft DI can activate the registration (the
    /// class itself stays internal).
    /// </summary>
    public PatternCompilerRegistry() =>
        _registry = new Dictionary<PatternKind, IPatternCompiler> {
            [PatternKind.GitIgnore] = new GitIgnorePatternCompiler(),
            [PatternKind.Glob] = new GlobPatternCompiler(),
            [PatternKind.Regex] = new RegexPatternCompiler()
        };

    /// <inheritdoc/>
    public PatternResult<IPatternCompiler> GetCompiler(PatternKind type) {
        if(!_registry.TryGetValue(type, out var compiler)) {
            return PatternResult<IPatternCompiler>.Fail($"No compiler registered for pattern type '{type}'. Ensure the pattern kind is valid and supported by the current runtime configuration.");
        }

        return PatternResult<IPatternCompiler>.Success(compiler);
    }
}
