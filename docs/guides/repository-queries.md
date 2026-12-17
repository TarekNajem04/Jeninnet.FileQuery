# Repository Queries

`FileQueryBuilder.FromRepository` roots a query at the enclosing Git repository and loads
its ignore files with one call — the answer to "search my repo" without assembling root
discovery, `info/exclude` loading, and global excludes by hand.

## Quick start

```csharp
using Jeninnet.FileQuery;
using Jeninnet.FileQuery.Enums;

// Started anywhere inside the working tree; the query runs at the repository root.
var files = FileQueryBuilder.FromRepository(@"C:\code\my-repo\src")
    .Where(PatternKind.GitIgnore, ["**/*.cs"])
    .Execute();
```

The call finds the repository by walking up to the enclosing `.git` directory (or a linked
worktree's `gitdir:` pointer), roots the query there, and enables ignore-file loading with
global-excludes auto-detection. Everything else — patterns, depth, output — works exactly
like a `FileQuery.From` query.

## What is loaded, and in which order

1. **Global excludes.** An explicit `GitIgnoreOptions.GlobalExcludesFile` wins; otherwise,
   when auto-detection is on, `core.excludesFile` from the repository config, then the XDG
   default (`~/.config/git/ignore`).
2. **`.git/info/exclude`**, rebased onto the query root as usual.
3. **Root and nested `.gitignore` files**, parents before children.

Explicit query patterns still win over every loaded rule.

## CLI

```powershell
# From anywhere inside the repo: search the whole repository.
dotnet-filequery --repo "**/*.cs"

# --repo implies ignore-file loading; an explicit file still wins.
dotnet-filequery --repo --global-ignore C:\shared\global-ignore "**/*.cs"
```

`--repo` resolves the `--root` value (default: current directory) to its repository root and
fails with a usage error outside a working tree.

## Boundaries

- **Working trees only.** Bare repositories have no working tree and are not detected;
  `FromRepository` throws `InvalidOperationException` outside a working tree.
- **Auto-detection is opt-in.** Plain `UseGitIgnoreFiles()` never reads Git configuration,
  preserving previous behavior; only `FromRepository` (and `--repo`) turn it on.
- **No `include.path` chains.** Only the direct `core.excludesFile` value is read.
- **Wildcard-ancestor rebasing.** Positive parent rules with bare wildcards that match a
  query-root path segment (for example `s*/` above a `sub` root) are rebased to `/**` so
  they still exclude the subtree below the deeper root; negated and non-matching unanchored
  rules keep their any-depth meaning.
