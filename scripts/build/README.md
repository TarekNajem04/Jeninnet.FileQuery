# Build Gates

Shared MSBuild policy checks that run in CI and locally.

## Run

```powershell
pwsh scripts/build/check-runtime-tfms.ps1
```

## Checks

| Script | Purpose |
|---|---|
| `check-runtime-tfms.ps1` | Verifies `Directory.Build.props` defines `RuntimeTargetFrameworks`, sources the global `TargetFrameworks` default from it, and rejects any project that hardcodes the standard runtime set instead of using the property (or inheriting the default). Explicit exception lists such as `netstandard2.0` for the Roslyn host are allowed. |

## Rules

- Standard projects declare no TFM list; they inherit the global default.
- Exceptions keep an explicit TFM list with a comment explaining why they do not follow `RuntimeTargetFrameworks`.
- Do not hardcode the standard set (for example `<TargetFrameworks>net10.0</TargetFrameworks>`) in any `.csproj`.
