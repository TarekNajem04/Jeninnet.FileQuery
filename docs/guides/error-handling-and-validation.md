# Error Handling and Validation

This page covers the errors a caller can observe, how to configure recovery, and how to report
pattern problems to users.

---

## Pattern validation

Malformed patterns fail during compilation — which happens when the query is executed
(plan building), not inside `Build()`. `PatternException` carries the validator's reason and,
when known, the offending character position and slash-separated segment:

```csharp
var query = FileQuery.From(root)
    .UsingGlob()
    .Where(PatternKind.Glob, ["src/[abc"])
    .Build();

try
{
    var files = query.Execute().ToList();
}
catch(PatternException ex)
{
    Console.WriteLine(ex.Message);     // Invalid pattern 'src/[abc': Missing closing bracket ...
    Console.WriteLine(ex.Position);    // 4
    Console.WriteLine(ex.Segment);     // 1
}
```

The same checks are available without executing a query through the Tooling SDK:

```csharp
var validation = PatternInspector.Validate("src/[abc");

if(!validation.IsValid)
{
    Console.WriteLine($"{validation.Error} at {validation.Position}");
}
```

## Regex timeouts

Regex patterns are compiled with a one-second match timeout. If an expression exceeds it, the
matcher throws `PatternException` with the source pattern and the inner
`RegexMatchTimeoutException`. Keep expressions simple; catastrophic backtracking is still a
performance risk even with a timeout.

## Inaccessible entries

By default, inaccessible files and directories are skipped:

```csharp
var files = FileQuery.From(root).Execute();
```

To surface access failures instead:

```csharp
var files = FileQuery.From(root)
    .IgnoreInaccessible(false)
    .Execute();
```

Disabling `IgnoreInaccessible` selects the `Abort` recovery policy unless you call
`WithErrorRecovery(...)`.

## Error recovery policies

```csharp
var files = FileQuery.From(root)
    .WithErrorRecovery(FileQueryErrorRecoveryOptions.Retry(2))
    .Execute();
```

| Policy | Behavior |
|---|---|
| `Skip` | Log nothing and continue with the next entry/directory |
| `Retry(n)` | Re-attempt the failed directory enumeration up to `n` times |
| `Abort` | Rethrow the recoverable IO exception |

Recoverable errors are `UnauthorizedAccessException`, `IOException`, and
`DirectoryNotFoundException`.

## Cancellation

Cancellation is cooperative and checked between entries:

```csharp
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

await foreach (var file in FileQuery.From(root).ExecuteAsync(cts.Token))
{
    // ...
}
```

Cancellation surfaces as `OperationCanceledException`. The synchronous overloads accept the same
token.

## Argument and state errors

| Situation | Exception |
|---|---|
| Null root (entry points) | `ArgumentNullException` |
| Empty root | `ArgumentException` |
| Whitespace-only root reaching `Build()`, or null options inside the validator | `InvalidOperationException` (current contract; normalization to argument exceptions is planned for the next major version) |
| Invalid path characters, over-long path, malformed UNC path | `ArgumentException` |
| Root does not exist | `DirectoryNotFoundException` at `Build()` |
| Typed pattern conflicts with the selected matching mode | `InvalidOperationException` |
| Invalid size/date range | `ArgumentOutOfRangeException` or `ArgumentException` |
| Safety budget exceeded (`WithLimits`) | `FileQueryLimitExceededException` with `Kind` = `Entries`/`Bytes`/`Duration` |
| Pattern cannot be classified or compiled | `PatternException` |

## Provider-specific failures

An `IFileProvider` may throw during directory enumeration. The adapter applies the same
`Skip`/`Retry`/`Abort` policy to provider failures that map to the recoverable exceptions above.

## Symlinks

`SymlinkPolicy.Follow` performs no cycle detection. A symlink cycle can make traversal run
indefinitely; use `FollowWithCycleDetection` for trees that may contain cycles, or the
one-call `FileQueryBuilder.WithSafeDefaults()` preset (CLI: `--safe`). See
[Traversal model](../runtime/traversal-model.md).

---

## Diagnosing empty results

When a query returns nothing and no exception explains why, run the same query through
`dotnet-filequery doctor`: it validates every pattern with positions, lists the ignore
files that apply, shows the resolved policy, and names the most likely cause
(`zero-matches-patterns`, `zero-matches-ignored`, `root-empty`, ...). See
[Diagnosing Queries with doctor](doctor.md).

---

## Related

- [Observability and diagnostics](observability-and-diagnostics.md)
- [Pattern validation with the Tooling SDK](tooling-sdk.md)
- [MSBuild validation and SARIF](msbuild-validation.md)
- [Traversal model](../runtime/traversal-model.md)
