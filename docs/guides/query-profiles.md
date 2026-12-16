# Reusable Query Profiles

Long command lines cannot be saved, shared, or reviewed. A query profile stores the same
query in a versionable JSON file; explicit command-line flags always win over profile
values, and built-in defaults cover the rest.

```powershell
dotnet-filequery --config queries/csharp-inventory.json
dotnet-filequery --config queries/csharp-inventory.json --depth 1   # CLI wins for depth
```

## Minimal example

```json
{
  "root": "C:/code/repo",
  "patterns": ["**", "!**/*.cs"],
  "ignoreFiles": true
}
```

## Kitchen-sink example

```json
{
  // Whole-repo C# inventory, junk excluded.
  "root": "C:/code/repo",
  "patterns": ["**", "!**/*.cs"],
  "dialect": "hybrid",
  "depth": 5,
  "ignoreCase": false,
  "symlinks": "ignore",
  "relative": true,
  "ignoreFiles": true,
  "standardExcludes": true,
  "safe": true,
  "count": false,
  "jsonOutput": false,
}
```

Comments and trailing commas are allowed. Property names are matched case-insensitively.
Every key from the command line is supported (`patterns`, `gitignore`, `glob`, `regex`,
`dialect`, `root`, `noRecursive`, `depth`, `ignoreCase`, `symlinks`, `relative`,
`nullSeparated`, `count`, `changedSince`, `changedSinceDate`, `noUntracked`, `explain`,
`ignoreFiles`, `globalIgnore`, `repo`, `safe`, `standardExcludes`, `jsonOutput`).

## Precedence

1. An explicitly supplied command-line flag (even `--depth 0`).
2. The profile value.
3. The built-in default (`.` for the root, `hybrid` for the dialect, off for switches).

Typed pattern options (`gitignore`, `glob`, `regex`) cannot be combined with a forced
`--dialect`, exactly as on the command line. Command-line patterns as a group replace the
profile's `patterns` array; they do not merge with it.

## Errors

- A missing file, malformed JSON (with line information), or an unknown key fails with
  exit code 2, so typos hide nothing.
- A profile never changes validation: the same dialect, root, ignore-file, and pattern
  rules apply as if the values had been typed.

## Boundaries

- Profiles contain only query settings — no secrets or credentials — and are safe to
  commit. The schema has no field for anything else.
- The loader uses source-generated JSON metadata, so profiles keep working when the
  global tool is published as Native AOT.
