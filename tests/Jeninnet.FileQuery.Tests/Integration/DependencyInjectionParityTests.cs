//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Integration;

/// <summary>
/// Contains tests verifying parity between dependency injection and default runtime.
/// </summary>
[TestClass]
public sealed class DependencyInjectionParityTests {
    /// <summary>
    /// Tests that AddFileQuery resolves a singleton engine equivalent to the default runtime.
    /// </summary>
    [TestMethod]
    public void AddFileQuery_ShouldResolveSingletonEngineEquivalentToDefaultRuntime() {
        using var env = new TestEnvironment();
        env.CreateFiles(
            "keep/root.txt",
            "keep/nested/source.cs",
            "skip/root.log",
            "skip/nested/source.cs"
        );

        using var provider = CreateProvider();
        var diEngine = provider.GetRequiredService<IFileQueryEngine>();
        var secondResolvedEngine = provider.GetRequiredService<IFileQueryEngine>();
        var defaultEngine = FileQueryRuntime.Create();
        var query = CreateParityQuery(env.Root);

        var expected = defaultEngine.Execute(query, TestContext.CancellationToken).Order().ToArray();
        var actual = diEngine.Execute(query, TestContext.CancellationToken).Order().ToArray();

        secondResolvedEngine.Should().BeSameAs(diEngine);
        actual.Should().Equal(expected);
    }

    /// <summary>
    /// Tests that AddFileQuery resolves an async engine equivalent to the default runtime.
    /// </summary>
    [TestMethod]
    public async Task AddFileQuery_ShouldResolveAsyncEngineEquivalentToDefaultRuntimeAsync() {
        using var env = new TestEnvironment();
        env.CreateFiles(
            "keep/root.txt",
            "keep/nested/source.cs",
            "skip/root.log",
            "skip/nested/source.cs"
        );

        await using var provider = CreateProvider();
        var diEngine = provider.GetRequiredService<IFileQueryEngine>();
        var defaultEngine = FileQueryRuntime.Create();
        var query = CreateParityQuery(env.Root);

        var expected = (await defaultEngine.ExecuteAsync(query, TestContext.CancellationToken)
                                           .ToListAsync(TestContext.CancellationToken))
            .Order()
            .ToArray();
        var actual = (await diEngine.ExecuteAsync(query, TestContext.CancellationToken)
                                    .ToListAsync(TestContext.CancellationToken))
            .Order()
            .ToArray();

        actual.Should().Equal(expected);
    }

    /// <summary>
    /// Tests that the DI-resolved default pipeline rejects invariant violations through the engine.
    /// </summary>
    [TestMethod]
    public void AddFileQuery_DefaultPipeline_RejectsAdjacentRecursiveWildcard() {
        using var env = new TestEnvironment();
        env.CreateFile("a.txt", "x");

        using var provider = CreateProvider();
        var engine = provider.GetRequiredService<IFileQueryEngine>();
        var query = FileQuery.From(env.Root).Where("**/**").Build();

        // Adjacent ** segments violate the default invariant set; compilation happens
        // inside the plan builder, so the failure surfaces at Execute time.
        FluentActions.Invoking(() => engine.Execute(query, TestContext.CancellationToken))
            .Should().ThrowExactly<PatternException>();
    }

    /// <summary>
    /// Tests that a consumer-supplied pipeline registered before AddFileQuery is the
    /// instance the engine compiles with.
    /// </summary>
    [TestMethod]
    public void AddFileQuery_CustomPipeline_IsUsedByEngine() {
        using var env = new TestEnvironment();
        env.CreateFile("a.txt", "x");

        // Empty invariant registry: pattern compilation succeeds where the default
        // pipeline rejects the adjacent-** pattern (both ** rules exclude everything,
        // so the result is legitimately empty rather than an exception).
        var customPipeline = new PatternPipeline(
            new PatternInvariantRegistry([]),
            new PatternCompilerRegistry());

        var services = new ServiceCollection();
        services.AddSingleton(customPipeline);
        services.AddFileQuery();

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<PatternPipeline>().Should().BeSameAs(customPipeline);

        var engine = provider.GetRequiredService<IFileQueryEngine>();
        var query = FileQuery.From(env.Root).Where("**/**").Build();

        var results = engine.Execute(query, TestContext.CancellationToken).ToList();
        results.Should().BeEmpty();
    }

    /// <summary>
    /// Tests that calling AddFileQuery twice keeps TryAdd singleton semantics.
    /// </summary>
    [TestMethod]
    public void AddFileQuery_CalledTwice_KeepsSingletonEngine() {
        var services = new ServiceCollection();
        services.AddFileQuery();
        services.AddFileQuery();

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IFileQueryEngine>()
            .Should().BeSameAs(provider.GetRequiredService<IFileQueryEngine>());
        provider.GetRequiredService<PatternPipeline>().Should().NotBeNull();
    }

    /// <summary>
    /// Tests that a consumer-supplied pipeline is also used on the async engine path.
    /// </summary>
    [TestMethod]
    public async Task AddFileQuery_CustomPipeline_IsUsedOnAsyncPathAsync() {
        using var env = new TestEnvironment();
        env.CreateFile("a.txt", "x");

        var customPipeline = new PatternPipeline(
            new PatternInvariantRegistry([]),
            new PatternCompilerRegistry());

        var services = new ServiceCollection();
        services.AddSingleton(customPipeline);
        services.AddFileQuery();

        await using var provider = services.BuildServiceProvider();
        var engine = provider.GetRequiredService<IFileQueryEngine>();
        var query = FileQuery.From(env.Root).Where("**/**").Build();

        var results = await engine.ExecuteAsync(query, TestContext.CancellationToken)
            .ToListAsync(TestContext.CancellationToken);
        results.Should().BeEmpty();
    }

    /// <summary>
    /// Gets or sets the test context.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// Creates a service provider for testing dependency injection.
    /// </summary>
    private static ServiceProvider CreateProvider() {
        var services = new ServiceCollection();
        services.AddFileQuery();

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Creates a parity query for testing.
    /// </summary>
    /// <param name="root">The root path.</param>
    /// <returns>A new <see cref="FileQuery"/> instance.</returns>
    private static FileQuery CreateParityQuery(string root) {
        var options = new FileQueryOptions(
            new FileQueryOptionsConfig(
                PatternInput: new(
                    Patterns: [
                        "**",
                        "!keep/**/*.txt",
                        "!keep/**/*.cs"
                    ]
                ),
                RecurseSubdirectories: true,
                CaseSensitivity: CaseSensitivity.Insensitive
            )
        );

        return new(root, options);
    }
}
