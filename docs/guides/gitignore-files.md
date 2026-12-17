# Git Ignore Files

`UseGitIgnoreFiles()` loads the ignore files Git would use for a query root:

- the root `.gitignore`;
- nested `.gitignore` files (parent before child);
- ancestor `.gitignore` files between the repository root and the query root, when the
  query root is inside a Git working tree (rebased onto the query root, wildcards included);
- `.git/info/exclude` when the query root is inside a Git working tree;
- an optional global excludes file.

Rules are converted into root-relative GitIgnore patterns and evaluated by the normal matching
pipeline. No Git executable is required.

---

## Library usage

```csharp
var query = FileQuery.From(repositoryRoot)
    .UseGitIgnoreFiles()
    .Build();

foreach (var file in FileQueryRuntime.Create().Execute(query))
{
    Console.WriteLine(file);
}
```

Optional settings:

```csharp
var options = new GitIgnoreOptions
{
    IncludeNestedFiles = true,
    IncludeInfoExclude = true,
    GlobalExcludesFile = Path.Combine(home, ".config", "git", "ignore")
};

var query = FileQuery.From(root).UseGitIgnoreFiles(options);
```

Relative global-ignore paths are resolved against the query root. The loader does not read Git
configuration; pass the resolved `core.excludesFile` value explicitly when you need the user's
global ignore file.

---

## Precedence

Precedence follows Git's last-match-wins model:

1. global excludes;
2. `.git/info/exclude`;
3. ancestor `.gitignore` files (repository root toward the query root), then the root
   `.gitignore`;
4. nested `.gitignore` files, parents before children;
5. the query's own explicit patterns.

Because the query's patterns come last, an explicit `Where(...)` rule can override an ignore file.
A rule in a deeper ignore file overrides a parent rule. Directory-only rules (`build/`) prune the
subtree, and `!` negation re-includes entries when a later rule matches.

A nested ignore file is scoped to its directory. For example, `*.tmp` in `src/.gitignore` affects
`src/a.tmp` and `src/deep/b.tmp`, but not `other/c.tmp`.

---

## CLI opt-in

```bash
dotnet-filequery --root ./repo --ignore-files
dotnet-filequery --root ./repo --ignore-files --global-ignore ~/.config/git/ignore
```

`--global-ignore` requires `--ignore-files`. When no patterns are supplied, the CLI removes its
implicit include-all fallback so the loaded ignore rules can exclude files.

## Standard excludes

`WithStandardExcludes()` (or `--standard-excludes`) excludes one curated set of well-known
junk directories with a single call and the lowest precedence, so explicit patterns and
ignore files always win:

```csharp
var files = FileQuery.From(root)
    .WithStandardExcludes()
    .Execute();
```

```bash
dotnet-filequery --root ./repo --standard-excludes
dotnet-filequery --root ./repo --standard-excludes --ignore-files --patterns "!dist/keep.txt"
```

| Directory | Rationale |
|---|---|
| `.git/` | Git metadata (also hard-excluded by the engine; listed for transparency) |
| `.hg/` | Mercurial metadata |
| `.svn/` | Subversion metadata |
| `node_modules/` | Restored JavaScript dependencies |
| `bin/` | .NET build output |
| `obj/` | .NET intermediate output |
| `artifacts/` | Build and publish staging |
| `TestResults/` | Test run outputs |
| `packages/` | Restored NuGet packages (legacy layout) |
| `dist/` | JavaScript and packaging output |
| `build/` | Generic build output |
| `out/` | Generic build output |
| `target/` | Rust and Java build output |

The set is curated, not exhaustive. Every entry is directory-only, so it matches at any
depth and prunes whole subtrees. A negation re-includes below a preset directory
(`!node_modules/keep/` still yields `keep/`). The flag implies ignore-file loading and
composes with `--ignore-files`, `--global-ignore`, and `--repo`.

---

## Limits

- Ignore files are read when the query plan is built; changes made during enumeration are not
  observed.
- A query rooted inside a repository rebases `.git/info/exclude` and ancestor `.gitignore`
  rules segment by segment: literal segments must align, single-segment wildcards consume
  one prefix segment when they match it, and `**` absorbs the remaining prefix. Rules that
  cannot affect the query root are dropped; unanchored rules still apply below it.
- The engine's negation traversal is intentionally more permissive than Git for in-memory
  patterns such as `**` combined with `!file.txt`. File ingestion avoids reading nested ignore
  files inside an ignored directory, but the general matching semantics remain the engine's
  documented last-match-wins behavior.
- `core.excludesFile` is discovered automatically only by repository-aware queries (see
  [Repository queries](repository-queries.md)); otherwise supply the path explicitly via
  `GlobalExcludesFile` / `--global-ignore`.
