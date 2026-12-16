//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.DependencyInjection.Extensions;

/// <summary>
/// Provides extension methods for registering the <see cref="FileQueryRuntime"/> subsystem
/// with a dependency injection container.
/// </summary>
public static class ServiceCollectionExtensions {
    /// <summary>
    /// Adds <see cref="FileQueryRuntime"/> services to the DI container.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to register services into.</param>
    /// <returns>The updated <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection AddFileQuery(this IServiceCollection services) {
        services.AddTraversal();
        services.AddPatternCompilation();

        services.TryAddSingleton<IFileQueryEngine, Engine.FileQueryEngine>();
        return services;
    }

    private static void AddTraversal(this IServiceCollection services) {
        services.TryAddSingleton<IFileSystem>(FileSystem.Instance);
        services.TryAddSingleton<ITraversalExecutor, TraversalExecutor>();

        // The plan builder receives the container's pipeline (registered by
        // AddPatternCompilation), so pattern compilation runs through the DI-resolved
        // instance instead of a static default. GetService (not Required) keeps this
        // registration usable standalone: a missing pipeline falls back to the shared
        // default inside the builder.
        services.TryAddSingleton<ITraversalPlanBuilder>(sp => new TraversalPlanBuilder(
            sp.GetRequiredService<IFileSystem>(),
            sp.GetService<PatternPipeline>()));
    }

    private static void AddPatternCompilation(this IServiceCollection services) {
        // Seed the registries with the standard sets and compose the pipeline from them:
        // the instance the engine uses is the instance consumers resolve (and may replace
        // beforehand via TryAdd semantics).
        services.TryAddSingleton<PatternInvariantRegistry>(_ => PatternInvariantRegistry.CreateDefault());
        services.TryAddSingleton<IPatternCompilerRegistry, PatternCompilerRegistry>();
        services.TryAddSingleton<PatternPipeline>(sp => new PatternPipeline(
            sp.GetRequiredService<PatternInvariantRegistry>(),
            sp.GetRequiredService<IPatternCompilerRegistry>()));
    }
}
